USE BulkiMarket;
GO
-- Заказы до нормализации
SELECT Id AS [Заказ], Pickup AS [Самовывоз],
       ClientName AS [Покупатель], Phones AS [Телефоны],
       Payment AS [Оплата],
       JSON_VALUE(Goods, '$[0].title') + N', ' +
       JSON_VALUE(Goods, '$[1].title') AS [Товары],
       JSON_VALUE(Goods, '$[0].qty') + N', ' +
       JSON_VALUE(Goods, '$[1].qty') AS [Количество]
FROM dbo.RawOrders
ORDER BY Id;

-- Результат переноса в связанные таблицы
SELECT o.Id AS [Заказ], c.FullName AS [Покупатель],
       p.Title AS [Товар], l.Qty AS [Количество],
       l.UnitPrice AS [Цена], l.Qty * l.UnitPrice AS [Сумма]
FROM dbo.Orders o
JOIN dbo.Customers c ON c.Id = o.CustomerId
JOIN dbo.OrderLines l ON l.OrderId = o.Id
JOIN dbo.Products p ON p.Id = l.ProductId
JOIN dbo.RawOrders r ON r.Id = o.Id
ORDER BY o.Id, p.Id;

-- Состав таблиц
SELECT TABLE_NAME AS [Таблица],
       STRING_AGG(COLUMN_NAME, ', ') WITHIN GROUP (ORDER BY ORDINAL_POSITION) AS [Поля]
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = 'dbo' AND TABLE_NAME <> 'sysdiagrams'
GROUP BY TABLE_NAME
ORDER BY TABLE_NAME;
