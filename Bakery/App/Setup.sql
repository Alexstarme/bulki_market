-- Скрипт выполняется приложением в отдельной учебной базе.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID('dbo.Roles','U') IS NULL
CREATE TABLE dbo.Roles (
    RoleID int IDENTITY PRIMARY KEY,
    RoleName nvarchar(40) NOT NULL UNIQUE
);

IF OBJECT_ID('dbo.Employees','U') IS NULL
CREATE TABLE dbo.Employees (
    EmployeeID int IDENTITY PRIMARY KEY,
    FullName nvarchar(120) NOT NULL,
    Login nvarchar(50) NOT NULL UNIQUE,
    PasswordHash nvarchar(512) NOT NULL,
    RoleID int NOT NULL REFERENCES dbo.Roles(RoleID)
);

IF OBJECT_ID('dbo.Clients','U') IS NULL
CREATE TABLE dbo.Clients (
    ClientID int IDENTITY PRIMARY KEY,
    FullName nvarchar(120) NOT NULL,
    Login nvarchar(50) NOT NULL UNIQUE,
    PasswordHash nvarchar(512) NOT NULL,
    DefaultAddress nvarchar(200)
);

IF OBJECT_ID('dbo.Categories','U') IS NULL
CREATE TABLE dbo.Categories (
    CategoryID int IDENTITY PRIMARY KEY,
    CategoryName nvarchar(40) NOT NULL UNIQUE
);

IF OBJECT_ID('dbo.Products','U') IS NULL
CREATE TABLE dbo.Products (
    ProductID int IDENTITY PRIMARY KEY,
    Article varchar(36) NOT NULL UNIQUE,
    ProductName nvarchar(80) NOT NULL UNIQUE,
    Price decimal(9,2) NOT NULL CHECK (Price > 0),
    StockQty int NOT NULL CHECK (StockQty >= 0),
    CategoryID int NOT NULL REFERENCES dbo.Categories(CategoryID)
);

-- Статус 0 означает корзину. У клиента может быть только одна корзина.
IF OBJECT_ID('dbo.Orders','U') IS NULL
BEGIN
    CREATE TABLE dbo.Orders (
        OrderID int IDENTITY PRIMARY KEY,
        ClientID int NOT NULL REFERENCES dbo.Clients(ClientID),
        DeliveryAddress nvarchar(200),
        PickupAt datetime2(0),
        StatusId int NOT NULL CHECK (StatusId BETWEEN 0 AND 4),
        CHECK (StatusId = 0 OR PickupAt IS NOT NULL)
    );
    CREATE UNIQUE INDEX OneCart ON dbo.Orders(ClientID) WHERE StatusId = 0;
END;

IF OBJECT_ID('dbo.OrderItems','U') IS NULL
CREATE TABLE dbo.OrderItems (
    OrderID int NOT NULL REFERENCES dbo.Orders(OrderID),
    ProductID int NOT NULL REFERENCES dbo.Products(ProductID),
    Quantity int NOT NULL CHECK (Quantity BETWEEN 1 AND 20),
    UnitPrice decimal(9,2) NOT NULL CHECK (UnitPrice > 0),
    PRIMARY KEY (OrderID, ProductID)
);

INSERT dbo.Roles(RoleName)
SELECT title FROM (VALUES (N'Администратор'), (N'Менеджер')) v(title)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE RoleName = v.title);

INSERT dbo.Categories(CategoryName)
SELECT title FROM (VALUES (N'Хлеб'), (N'Пироги'), (N'Сдоба')) v(title)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Categories WHERE CategoryName = v.title);

IF NOT EXISTS (SELECT 1 FROM dbo.Products)
INSERT dbo.Products(Article, ProductName, Price, StockQty, CategoryID)
SELECT a, title, price, 40, CategoryID FROM (VALUES
 ('B01', N'Плюшка', 65, N'Сдоба'),
 ('B02', N'Багет', 110, N'Хлеб'),
 ('B03', N'Ржаной хлеб', 95, N'Хлеб'),
 ('B04', N'Пирог с яблоками', 350, N'Пироги'),
 ('B05', N'Пирог с вишней', 420, N'Пироги'),
 ('B06', N'Булочка с корицей', 85, N'Сдоба')
) v(a,title,price,category)
JOIN dbo.Categories ON CategoryName = category;
COMMIT;
