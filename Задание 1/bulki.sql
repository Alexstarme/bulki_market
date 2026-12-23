CREATE DATABASE Bulochnaya;
GO

USE Bulochnaya;
GO


CREATE TABLE Roles (
    RoleID INT IDENTITY(1,1) PRIMARY KEY,
    RoleName NVARCHAR(50) NOT NULL UNIQUE
);


CREATE TABLE Employees (
    EmployeeID INT IDENTITY(1,1) PRIMARY KEY,
    FullName NVARCHAR(100) NOT NULL,
    RoleID INT NOT NULL FOREIGN KEY REFERENCES Roles(RoleID)
);


CREATE TABLE Clients (
    ClientID INT IDENTITY(1,1) PRIMARY KEY,
    FullName NVARCHAR(100) NOT NULL,
    DefaultAddress NVARCHAR(200) NOT NULL
);


CREATE TABLE ClientPhones (
    PhoneID INT IDENTITY(1,1) PRIMARY KEY,
    ClientID INT NOT NULL FOREIGN KEY REFERENCES Clients(ClientID),
    PhoneNumber NVARCHAR(25) NOT NULL
);


CREATE TABLE Categories (
    CategoryID INT IDENTITY(1,1) PRIMARY KEY,
    CategoryName NVARCHAR(50) NOT NULL UNIQUE
);


CREATE TABLE Products (
    ProductID INT IDENTITY(1,1) PRIMARY KEY,
    Article NVARCHAR(20) NOT NULL UNIQUE,
    ProductName NVARCHAR(100) NOT NULL,
    Price DECIMAL(10,2) NOT NULL CHECK (Price > 0),
    StockQty INT NOT NULL DEFAULT 0,
    CategoryID INT NOT NULL FOREIGN KEY REFERENCES Categories(CategoryID)
);


CREATE TABLE Orders (
    OrderID INT PRIMARY KEY,
    OrderDate DATE NOT NULL,
    ClientID INT NOT NULL FOREIGN KEY REFERENCES Clients(ClientID),
    EmployeeID INT NOT NULL FOREIGN KEY REFERENCES Employees(EmployeeID),
    DeliveryAddress NVARCHAR(200) NOT NULL,
    PaymentMethod NVARCHAR(50) NOT NULL,
    Status NVARCHAR(50) NOT NULL
);


CREATE TABLE OrderItems (
    OrderItemID INT IDENTITY(1,1) PRIMARY KEY,
    OrderID INT NOT NULL FOREIGN KEY REFERENCES Orders(OrderID),
    ProductID INT NOT NULL FOREIGN KEY REFERENCES Products(ProductID),
    Quantity INT NOT NULL CHECK (Quantity > 0),
    UnitPrice DECIMAL(10,2) NOT NULL
);
GO

USE Bulochnaya;
GO


CREATE TABLE RawOrders (
    OrderID INT,
    OrderDate DATE,
    Customer NVARCHAR(100),
    CustomerPhone NVARCHAR(100),
    DeliveryAddress NVARCHAR(200),
    PaymentMethod NVARCHAR(50),
    Products NVARCHAR(255),
    Quantities NVARCHAR(50),
    Status NVARCHAR(50)
);

INSERT INTO RawOrders VALUES
(101, '2026-02-01', N'Иванов Иван', N'+7-495-111-2233; +7-903-222-3344', N'ул. Ленина, 10-15', N'Карта', N'Круассан (арт. B101); Багет (арт. B102)', N'2; 1', N'Выдан'),
(102, '2026-02-01', N'Петрова Анна', N'+7-495-333-4455', N'пр. Мира, 20-5', N'Наличные', N'Булочка с корицей (арт. B201)', N'3', N'Оплачен'),
(103, '2026-02-02', N'Иванов Иван', N'+7-495-111-2233; +7-903-222-3344', N'ул. Ленина, 10-15', N'Карта', N'Круассан (арт. B101); Эклер (арт. C301)', N'1; 2', N'Выдан'),
(104, '2026-02-03', N'Сидоров Петр', N'+7-495-555-6677', N'ул. Тверская, 5-12', N'СБП', N'Чиабатта (арт. B103); Слойка с вишней (арт. C302)', N'1; 2', N'В работе');
GO


INSERT INTO Roles (RoleName) VALUES (N'Администратор'), (N'Менеджер'), (N'Пекарь');

INSERT INTO Employees (FullName, RoleID) VALUES
(N'Смирнова Елена', 2),
(N'Козлов Дмитрий', 2),
(N'Волков Андрей', 3);

INSERT INTO Categories (CategoryName) VALUES (N'Выпечка'), (N'Хлеб'), (N'Десерты');

INSERT INTO Products (Article, ProductName, Price, StockQty, CategoryID) VALUES
(N'B101', N'Круассан', 120.00, 30, 1),
(N'B102', N'Багет', 95.00, 20, 2),
(N'B201', N'Булочка с корицей', 110.00, 25, 1),
(N'C301', N'Эклер', 150.00, 15, 3),
(N'B103', N'Чиабатта', 105.00, 18, 2),
(N'C302', N'Слойка с вишней', 130.00, 22, 1);
GO


INSERT INTO Clients (FullName, DefaultAddress)
SELECT DISTINCT Customer, DeliveryAddress
FROM RawOrders;


INSERT INTO ClientPhones (ClientID, PhoneNumber)
SELECT DISTINCT c.ClientID, TRIM(s.value)
FROM RawOrders r
JOIN Clients c ON r.Customer = c.FullName
CROSS APPLY STRING_SPLIT(r.CustomerPhone, ';') s;


INSERT INTO Orders (OrderID, OrderDate, ClientID, EmployeeID, DeliveryAddress, PaymentMethod, Status)
SELECT r.OrderID, r.OrderDate, c.ClientID, 1, r.DeliveryAddress, r.PaymentMethod, r.Status
FROM RawOrders r
JOIN Clients c ON r.Customer = c.FullName;


INSERT INTO OrderItems (OrderID, ProductID, Quantity, UnitPrice) VALUES
(101, 1, 2, 120.00),
(101, 2, 1, 95.00),  
(102, 3, 3, 110.00), 
(103, 1, 1, 120.00), 
(103, 4, 2, 150.00), 
(104, 5, 1, 105.00), 
(104, 6, 2, 130.00); 
GO


SELECT o.OrderID, o.OrderDate, c.FullName AS Client, p.ProductName, oi.Quantity, oi.UnitPrice, o.Status
FROM Orders o
JOIN Clients c ON o.ClientID = c.ClientID
JOIN OrderItems oi ON o.OrderID = oi.OrderID
JOIN Products p ON oi.ProductID = p.ProductID;
