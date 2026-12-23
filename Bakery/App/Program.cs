using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Bakery")
    ?? throw new InvalidOperationException("Проверьте appsettings.json");
var hasher = new PasswordHasher<string>();

// У каждой роли свой набор разрешённых действий.
builder.Services.AddAuthentication("Bakery").AddCookie("Bakery", options =>
{
    options.Cookie.Name = "BakeryDemo";
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = 401; return Task.CompletedTask; };
    options.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = 403; return Task.CompletedTask; };
});
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Buyer", p => p.RequireRole("Клиент"));
    options.AddPolicy("Staff", p => p.RequireRole("Менеджер", "Администратор"));
    options.AddPolicy("Admin", p => p.RequireRole("Администратор"));
});
var app = builder.Build();

// Вспомогательный метод для выполнения SQL-запросов
async Task<List<Dictionary<string, object>>> RunSql(string sql, params object[] values)
{
    using var db = new SqlConnection(connectionString);
    await db.OpenAsync();
    using var cmd = new SqlCommand(sql, db);

    for (int i = 0; i < values.Length; i++)
    {
        cmd.Parameters.AddWithValue("@p" + i, values[i] ?? DBNull.Value);
    }

    using var reader = await cmd.ExecuteReaderAsync();
    var result = new List<Dictionary<string, object>>();

    while (await reader.ReadAsync())
    {
        var row = new Dictionary<string, object>();
        for (int i = 0; i < reader.FieldCount; i++)
        {
            row[reader.GetName(i)] = reader.GetValue(i);
        }
        result.Add(row);
    }
    return result;
}


// Первый запуск. Создаём только учебную базу, без удаления старых данных.
if (args.Contains("--init"))
{
    var settings = new SqlConnectionStringBuilder(connectionString);
    if (settings.InitialCatalog != "BulochnayaDemo")
        throw new InvalidOperationException("Автонастройка работает только с BulochnayaDemo.");

    settings.InitialCatalog = "master";
    using var master = new SqlConnection(settings.ConnectionString);
    await master.OpenAsync();
    using var create = new SqlCommand(
        "IF DB_ID('BulochnayaDemo') IS NULL EXEC('CREATE DATABASE BulochnayaDemo')", master);
    await create.ExecuteNonQueryAsync();

    var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Setup.sql"));
    await RunSql(script);
    var staff = new[]
    {
        ("admin", "Администратор", "Смирнова Елена"),
        ("manager", "Менеджер", "Козлов Дмитрий")
    };

    foreach (var (login, role, name) in staff)
    {
        string pass = login + "123";
        string hash = hasher.HashPassword(login, pass);

        await RunSql("""
            IF NOT EXISTS (SELECT 1 FROM Employees WHERE Login = @p0)
            INSERT INTO Employees (FullName, Login, PasswordHash, RoleID)
            SELECT @p1, @p0, @p2, RoleID FROM Roles WHERE RoleName = @p3
            """, login, name, hash, role);


    }

    string buyerPass = "buyer123";
    string buyerHash = hasher.HashPassword("buyer", buyerPass);

    await RunSql("""
        IF NOT EXISTS (SELECT 1 FROM Clients WHERE Login = 'buyer')
        INSERT INTO Clients (FullName, Login, PasswordHash, DefaultAddress)
        VALUES (N'Иванов Иван', 'buyer', @p0, N'ул. Ленина, 10-15')
        """, buyerHash);


    Console.WriteLine("База готова. Пароли существующих пользователей сохранены.");
    return;
}

app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

app.Use(async (ctx, next) =>
{
    try { await next(); }
    catch (SqlException ex) when (!ctx.Response.HasStarted)
    {
        app.Logger.LogError(ex, "Ошибка SQL");
        ctx.Response.StatusCode = 409;
        string message = ex.Number switch
        {
            2601 or 2627 => "Такая запись уже есть",
            50001 or 50002 or 50003 => ex.Message,
            _ => "Ошибка базы. Проверьте подключение и запуск Start.cmd"
        };
        await ctx.Response.WriteAsJsonAsync(message);
    }
});

// 1. Вход. Пароль сравниваем с хешем, а в cookie сохраняем только ID и роль.
app.MapPost("/login", async (LoginRequest data, HttpContext ctx) =>
{
    if (!Rules.Login(data.Name, data.Password))
        return Results.BadRequest("Заполните логин и пароль");

    var users = await RunSql("""
        SELECT e.EmployeeID AS id, e.PasswordHash, r.RoleName AS role
        FROM Employees e JOIN Roles r ON e.RoleID = r.RoleID
        WHERE e.Login = @p0
        UNION ALL
        SELECT ClientID, PasswordHash, N'Клиент' FROM Clients WHERE Login = @p0
        """, data.Name.Trim());

    var user = users.FirstOrDefault();
    if (user == null || hasher.VerifyHashedPassword(data.Name,
        (string)user["PasswordHash"], data.Password) == PasswordVerificationResult.Failed)
        return Results.BadRequest("Неверный логин или пароль");

    string role = (string)user["role"];
    var claims = new[]
    {
        new Claim(ClaimTypes.NameIdentifier, user["id"].ToString()!),
        new Claim(ClaimTypes.Role, role)
    };
    var identity = new ClaimsIdentity(claims, "Bakery");
    await ctx.SignInAsync("Bakery", new ClaimsPrincipal(identity));
    return Results.Ok(role);
});

app.MapGet("/me", (HttpContext ctx) => Results.Ok(ctx.User.FindFirstValue(ClaimTypes.Role)))
    .RequireAuthorization();

app.MapPost("/logout", async (HttpContext ctx) =>
{
    await ctx.SignOutAsync("Bakery");
    return Results.Ok(true);
});

int ClientId(HttpContext ctx) => int.Parse(ctx.User.FindFirstValue(ClaimTypes.NameIdentifier)!);

// 2. ВИТРИНА, ПОИСК И СОРТИРОВКА
app.MapGet("/products", async (string? q, decimal? min, decimal? max, bool? desc) =>
{
    if (min > max || min < 0 || max < 0)
    {
        return Results.BadRequest("Проверьте диапазон цен");
    }

    string order = desc == true ? "DESC" : "ASC";
    var list = await RunSql($"""
        SELECT p.ProductID AS id, p.ProductName AS title, c.CategoryName AS category, p.Price AS price, p.StockQty AS stock
        FROM Products p
        JOIN Categories c ON c.CategoryID = p.CategoryID
        WHERE (@p0 = N'' OR p.ProductName LIKE N'%' + @p0 + N'%')
          AND p.Price BETWEEN @p1 AND @p2
        ORDER BY p.Price {order}
        """, q ?? "", min ?? 0, max ?? 9999999.99m);

    return Results.Ok(list);
}).RequireAuthorization();

// 3. ДОБАВЛЕНИЕ И ИЗМЕНЕНИЕ ТОВАРА АДМИНИСТРАТОРОМ
app.MapPost("/product", async (ProductRequest p) =>
{
    if (!Rules.Product(p.Title, p.Price))
    {
        return Results.BadRequest("Укажите название и положительную цену");
    }

    // Ноль означает, что товар закончился.
    if (p.Stock is null or < 0)
        return Results.BadRequest("Укажите целое количество от 0");

    var catList = await RunSql("SELECT CategoryID FROM Categories WHERE CategoryName = @p0", p.Category);
    var cat = catList.FirstOrDefault();
    if (cat == null)
    {
        return Results.BadRequest("Выбрана неверная категория");
    }

    int categoryId = (int)cat["CategoryID"];

    if (p.Id == 0)
    {
        string article = Guid.NewGuid().ToString("N");
        await RunSql("""
            INSERT INTO Products (Article, ProductName, Price, StockQty, CategoryID)
            VALUES (@p0, @p1, @p2, @p4, @p3)
            """, article, p.Title.Trim(), p.Price, categoryId, p.Stock.Value);

        return Results.Ok("Товар добавлен");
    }
    else
    {
        var changed = await RunSql("""
            UPDATE Products
            SET ProductName = @p0, Price = @p1, CategoryID = @p2, StockQty = @p4
            OUTPUT inserted.ProductID
            WHERE ProductID = @p3 AND StockQty = @p5
            """, p.Title.Trim(), p.Price, categoryId, p.Id, p.Stock.Value, p.OriginalStock ?? -1);

        if (changed.Count == 0) return Results.BadRequest("Остаток изменился или товар удалён. Откройте витрину заново.");
        return Results.Ok("Изменения сохранены");
    }
}).RequireAuthorization("Admin");

// 4. КОРЗИНА ПОКУПАТЕЛЯ
app.MapGet("/cart", async (HttpContext ctx) =>
{
    int clientId = ClientId(ctx);
    return await RunSql("""
        SELECT p.ProductName AS title, i.Quantity AS qty, i.UnitPrice AS price, i.ProductID AS id
        FROM Orders o
        JOIN OrderItems i ON i.OrderID = o.OrderID
        JOIN Products p ON p.ProductID = i.ProductID
        WHERE o.ClientID = @p0 AND o.StatusId = 0
        ORDER BY p.ProductName
        """, clientId);
}).RequireAuthorization("Buyer");

app.MapPost("/cart", async (CartItemRequest item, HttpContext ctx) =>
{
    if (item.Qty < 0 || item.Qty > 20)
    {
        return Results.BadRequest("Допустимо от 1 до 20 штук");
    }

    int clientId = ClientId(ctx);


    // Количество 0 означает удаление. Цена фиксируется при первом добавлении.
    await RunSql("""
        SET XACT_ABORT ON;
        BEGIN TRANSACTION;
        DECLARE @cart int, @old int = 0;
        SELECT @cart = OrderID FROM Orders WITH (UPDLOCK,HOLDLOCK)
        WHERE ClientID = @p0 AND StatusId = 0;

        IF @p2 = 0
            DELETE FROM OrderItems WHERE OrderID = @cart AND ProductID = @p1;
        ELSE
        BEGIN
            IF @cart IS NULL
            BEGIN
                INSERT Orders(ClientID, StatusId) VALUES (@p0, 0);
                SET @cart = SCOPE_IDENTITY();
            END;
            SELECT @old = Quantity FROM OrderItems WHERE OrderID = @cart AND ProductID = @p1;
            IF @old + @p2 > 20
                THROW 50001, N'Максимум 20 штук одного товара', 1;
            IF NOT EXISTS (SELECT 1 FROM Products WHERE ProductID = @p1 AND StockQty >= @old + @p2)
                THROW 50002, N'Недостаточно товара на витрине', 1;

            IF @old = 0
                INSERT OrderItems(OrderID, ProductID, Quantity, UnitPrice)
                SELECT @cart, ProductID, @p2, Price FROM Products WHERE ProductID = @p1;
            ELSE
                UPDATE OrderItems SET Quantity = @old + @p2
                WHERE OrderID = @cart AND ProductID = @p1;
        END;
        COMMIT;
        """, clientId, item.Id, item.Qty);
    return Results.Ok(true);
}).RequireAuthorization("Buyer");

// 5. Списание остатков и оформление происходят в одной транзакции.
app.MapPost("/checkout", async (PickupRequest p, HttpContext ctx) =>
{
    if (!Rules.Time(p.Time))
        return Results.BadRequest("Выберите будущее время с 08:00 до 19:30, шаг 30 минут");

    var result = await RunSql("""
        SET XACT_ABORT ON;
        BEGIN TRANSACTION;
        DECLARE @cart int, @count int;
        SELECT @cart = OrderID FROM Orders WITH (UPDLOCK,HOLDLOCK)
        WHERE ClientID = @p0 AND StatusId = 0;
        SELECT @count = COUNT(*) FROM OrderItems WHERE OrderID = @cart;
        IF @count = 0 THROW 50003, N'Корзина пуста', 1;

        UPDATE p SET StockQty = StockQty - i.Quantity
        FROM Products p JOIN OrderItems i ON p.ProductID = i.ProductID
        WHERE i.OrderID = @cart AND p.StockQty >= i.Quantity;
        IF @@ROWCOUNT <> @count THROW 50002, N'Недостаточно товара для заказа', 1;

        UPDATE Orders SET PickupAt = @p1, StatusId = 1 WHERE OrderID = @cart;
        COMMIT;
        SELECT @cart AS id, SUM(Quantity * UnitPrice) AS total FROM OrderItems WHERE OrderID = @cart;
        """, ClientId(ctx), p.Time);
    return Results.Ok(result[0]);
}).RequireAuthorization("Buyer");

// 6. Заказы видны менеджеру и администратору.
app.MapGet("/orders", async () => await RunSql("""
SELECT o.OrderID AS id,
c.FullName AS customer,
o.PickupAt AS pickup,
o.StatusId AS state,
CASE o.StatusId
WHEN 1 THEN N'Новый'
WHEN 2 THEN N'В работе'
WHEN 3 THEN N'Готов к выдаче'
WHEN 4 THEN N'Выдан'
END AS label,
STRING_AGG(CONCAT(p.ProductName, N' × ', i.Quantity), N', ') AS items,
SUM(i.UnitPrice * i.Quantity) AS total
FROM Orders o
JOIN Clients c ON c.ClientID = o.ClientID
JOIN OrderItems i ON i.OrderID = o.OrderID
JOIN Products p ON p.ProductID = i.ProductID
WHERE o.StatusId > 0
GROUP BY o.OrderID, c.FullName, o.PickupAt, o.StatusId
ORDER BY o.OrderID DESC
""")).RequireAuthorization("Staff");

// Статусы меняются по очереди. Выданный заказ изменить нельзя.
app.MapPost("/status", async (StatusRequest c) =>
{
    if (c.State < 2 || c.State > 4)
        return Results.BadRequest("Неверный статус");

    var rows = await RunSql("""
        UPDATE Orders SET StatusId = @p1
        OUTPUT inserted.OrderID
        WHERE OrderID = @p0 AND StatusId + 1 = @p1
        """, c.Id, c.State);
    if (rows.Count == 0) return Results.BadRequest("Обновите список заказов");
    return Results.Ok("Статус обновлён");
}).RequireAuthorization("Staff");

app.MapPost("/move", async (PickupRequest p) =>
{
    if (!Rules.Time(p.Time))
        return Results.BadRequest("Выберите будущее время с 08:00 до 19:30, шаг 30 минут");

    var rows = await RunSql("""
        UPDATE Orders SET PickupAt = @p1
        OUTPUT inserted.OrderID
        WHERE OrderID = @p0 AND StatusId BETWEEN 1 AND 3
        """, p.Id, p.Time);
    if (rows.Count == 0) return Results.BadRequest("Заказ недоступен для переноса");
    return Results.Ok("Время выдачи перенесено");
}).RequireAuthorization("Admin");

app.Run("http://localhost:5190");

public record LoginRequest(string Name, string Password);
public record ProductRequest(int Id, string Title, decimal Price, string Category, int? Stock, int? OriginalStock);
public record CartItemRequest(int Id, int Qty);
public record PickupRequest(int Id, DateTime Time);
public record StatusRequest(int Id, int State);
