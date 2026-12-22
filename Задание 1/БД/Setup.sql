USE master;
GO
IF DB_ID('BulkiMarket') IS NULL CREATE DATABASE BulkiMarket;
GO
USE BulkiMarket;
GO
SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID('dbo.RawOrders','U') IS NULL
BEGIN

CREATE TABLE RawOrders (
    Id int PRIMARY KEY,
    Pickup nvarchar(16) NOT NULL,
    ClientId int NOT NULL,
    ClientName nvarchar(60) NOT NULL,
    Phones nvarchar(500) NOT NULL,
    Payment nvarchar(20) NOT NULL,
    Goods nvarchar(4000) NOT NULL
);

CREATE TABLE Customers (
    Id int PRIMARY KEY,
    FullName nvarchar(60) NOT NULL
);

CREATE TABLE Phones (
    CustomerId int NOT NULL REFERENCES Customers(Id),
    Phone nvarchar(24) NOT NULL,
    PRIMARY KEY(CustomerId,Phone)
);

CREATE TABLE Payments (
    Method nvarchar(20) PRIMARY KEY
);

CREATE TABLE Stages (
    Stage nvarchar(24) PRIMARY KEY
);

CREATE TABLE Categories (
    Category nvarchar(40) PRIMARY KEY
);

CREATE TABLE Products (
    Id int PRIMARY KEY,
    Title nvarchar(60) NOT NULL UNIQUE,
    Category nvarchar(40) NOT NULL REFERENCES Categories(Category),
    Price int NOT NULL CHECK(Price BETWEEN 1 AND 100000),
    Grams int NOT NULL CHECK(Grams BETWEEN 1 AND 9999)
);

CREATE TABLE Accounts (
    Login nvarchar(50) PRIMARY KEY,
    Digest nvarchar(500) NOT NULL,
    AccessRole nvarchar(24) NOT NULL,
    CustomerId int NULL REFERENCES Customers(Id)
);

CREATE TABLE Orders (
    Id int PRIMARY KEY,
    CustomerId int NOT NULL REFERENCES Customers(Id),
    Pickup nvarchar(16) NOT NULL UNIQUE,
    Method nvarchar(20) NOT NULL REFERENCES Payments(Method),
    Stage nvarchar(24) NOT NULL REFERENCES Stages(Stage)
);

CREATE TABLE OrderLines (
    OrderId int NOT NULL REFERENCES Orders(Id),
    ProductId int NOT NULL REFERENCES Products(Id),
    Qty int NOT NULL CHECK(Qty BETWEEN 1 AND 99),
    UnitPrice int NOT NULL CHECK(UnitPrice>0),
    PRIMARY KEY(OrderId,ProductId)
);

INSERT INTO RawOrders VALUES
(101,N'2026-02-01T10:00',1,N'Анна',N'["+70000000001", "+70000000004"]',N'Карта',N'[{"id": 1, "title": "Круассан", "category": "Слойки", "price": 145, "grams": 90, "qty": 1}, {"id": 2, "title": "Бриошь", "category": "Сдоба", "price": 110, "grams": 120, "qty": 2}]'),
(102,N'2026-02-02T10:00',2,N'Иван',N'["+70000000002"]',N'Наличные',N'[{"id": 3, "title": "Багет", "category": "Хлеб", "price": 135, "grams": 320, "qty": 1}, {"id": 4, "title": "Синнабон", "category": "Сдоба", "price": 195, "grams": 150, "qty": 2}]'),
(103,N'2026-02-03T10:00',3,N'Юлия',N'["+70000000003"]',N'Карта',N'[{"id": 5, "title": "Деревенский", "category": "Хлеб", "price": 245, "grams": 520, "qty": 1}, {"id": 6, "title": "Улитка с изюмом", "category": "Слойки", "price": 155, "grams": 130, "qty": 2}]'),
(104,N'2026-02-04T10:00',1,N'Анна',N'["+70000000001", "+70000000004"]',N'Наличные',N'[{"id": 1, "title": "Круассан", "category": "Слойки", "price": 145, "grams": 90, "qty": 1}, {"id": 3, "title": "Багет", "category": "Хлеб", "price": 135, "grams": 320, "qty": 2}]');

INSERT INTO Customers
SELECT DISTINCT ClientId,ClientName
FROM RawOrders;

INSERT INTO Phones
SELECT DISTINCT ClientId,j.value
FROM RawOrders
CROSS APPLY OPENJSON(Phones) j;

INSERT INTO Payments
SELECT DISTINCT Payment
FROM RawOrders;

INSERT INTO Stages VALUES(N'Новый'),(N'В работе'),(N'Готов'),(N'Выдан');

INSERT INTO Categories
SELECT DISTINCT JSON_VALUE(j.value,'$.category')
FROM RawOrders
CROSS APPLY OPENJSON(Goods) j;

INSERT INTO Products
SELECT DISTINCT JSON_VALUE(j.value,'$.id'),JSON_VALUE(j.value,'$.title'),JSON_VALUE(j.value,'$.category'),JSON_VALUE(j.value,'$.price'),JSON_VALUE(j.value,'$.grams')
FROM RawOrders
CROSS APPLY OPENJSON(Goods) j;

INSERT INTO Orders
SELECT Id,ClientId,Pickup,Payment,N'Выдан'
FROM RawOrders;

INSERT INTO OrderLines
SELECT r.Id,JSON_VALUE(j.value,'$.id'),JSON_VALUE(j.value,'$.qty'),JSON_VALUE(j.value,'$.price')
FROM RawOrders r
CROSS APPLY OPENJSON(Goods) j;
IF (SELECT COUNT(*) FROM OrderLines) <> 8 THROW 51000, N'Ошибка переноса', 1;
END;
COMMIT;
GO
SELECT * FROM RawOrders;
SELECT o.Id, c.FullName, p.Title,l.Qty,l.UnitPrice,l.Qty*l.UnitPrice AS Amount FROM Orders o JOIN Customers c ON c.Id=o.CustomerId JOIN OrderLines l ON o.Id=l.OrderId JOIN Products p ON p.Id=l.ProductId ORDER BY o.Id,p.Id;
