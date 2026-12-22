using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Identity;
using System.Security.Cryptography;
using System.Collections.Concurrent;

var b = WebApplication.CreateBuilder(args);
var cs = new SqlConnectionStringBuilder(b.Configuration.GetConnectionString("Bulki") ??
    "Server=localhost;Integrated Security=true;TrustServerCertificate=true;Connect Timeout=5");
cs.InitialCatalog = "master";
using DbConnection db = new SqlConnection(cs.ConnectionString);
db.Open();
DbTransaction? tx = null;
DbCommand Command(string sql, params object?[] values)
{
    var cmd = db.CreateCommand();
    cmd.Transaction = tx;
    cmd.CommandText = sql;
    for (int i = 0; i < values.Length; i++)
    {
        var p = cmd.CreateParameter();
        p.ParameterName = "@p" + i;
        p.Value = values[i] ?? DBNull.Value;
        cmd.Parameters.Add(p);
    }
    return cmd;
}
void Exec(string sql, params object?[] v) { using var c = Command(sql, v); c.ExecuteNonQuery(); }
int Number(string sql, params object?[] v) { using var c = Command(sql, v); return Convert.ToInt32(c.ExecuteScalar()); }
List<object[]> Rows(string sql, params object?[] v)
{
    using var c = Command(sql, v);
    using var reader = c.ExecuteReader();
    var list = new List<object[]>();
    while (reader.Read()) { var row = new object[reader.FieldCount]; reader.GetValues(row); list.Add(row); }
    return list;
}
var script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Sql", "Setup.sql"));
foreach (var batch in script.Replace("\r", "").Split("\nGO\n")) Exec(batch);
var hash = new PasswordHasher<string>();
foreach (var role in new[] { "admin", "manager", "client" })
{
    if (Number("SELECT COUNT(*) FROM Accounts WHERE Login=@p0", role) > 0) continue;
    var password = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
    Exec("INSERT INTO Accounts VALUES(@p0,@p1,@p2,@p3)", role, hash.HashPassword(role, password), role, role == "client" ? 1 : null);
    File.AppendAllText(Path.GetFullPath("../../../../Sql.local", b.Environment.ContentRootPath), role + " " + password + Environment.NewLine);
}
b.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.WriteIndented = true;
    options.SerializerOptions.Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(
        System.Text.Unicode.UnicodeRanges.BasicLatin, System.Text.Unicode.UnicodeRanges.Cyrillic);
});
var app = b.Build();
var sessions = new ConcurrentDictionary<string, (string login, DateTime until)>();
string User(HttpContext h) => sessions.TryGetValue(h.Request.Cookies["sid"] ?? "", out var s) && s.until > DateTime.UtcNow ? s.login : "";
app.UseDefaultFiles();
app.UseStaticFiles();
// Запросы для проверки базы и каталога без интерфейса магазина.
app.MapGet("/db-check", () =>
{
    lock (db)
    {
        var count = Number("SELECT COUNT(*) FROM Products");
        return Results.Text($"Подключение к {db.Database} успешно. Товаров в каталоге — {count}.");
    }
});
app.MapGet("/products", (string? search, int? minPrice, int? maxPrice, string? sort) =>
{
    if (minPrice < 0 || maxPrice < 0 || minPrice > maxPrice)
        return Results.BadRequest("Проверьте диапазон цен");
    var ordering = sort switch
    {
        "asc" => "Price, Id",
        "desc" => "Price DESC, Id",
        _ => "Id"
    };
    lock (db)
    {
        var data = Rows("""
            SELECT Id, Title, Category, Price, Grams FROM Products
            WHERE (LEN(@p0) = 0 OR CHARINDEX(LOWER(@p0), LOWER(Title)) > 0)
            AND Price BETWEEN @p1 AND @p2
            ORDER BY
            """ + " " + ordering, search?.Trim() ?? "", minPrice ?? 0, maxPrice ?? 100000);
        return Results.Ok(data.Select(r => new Product((int)r[0], (string)r[1], (string)r[2], (int)r[3], (int)r[4])));
    }
});
app.MapGet("/api/me", (HttpContext h) => new { user = User(h), database = "SQL Server" });
app.MapPost("/api/login", (Credentials c, HttpContext h) =>
{
    lock (db)
    {
        var row = Rows("SELECT Digest,AccessRole FROM Accounts WHERE Login=@p0", c.Login).FirstOrDefault();
        if (row == null || !Validation.Login(c.Login, c.Password) || hash.VerifyHashedPassword(c.Login, (string)row[0], c.Password) == PasswordVerificationResult.Failed)
            return Results.BadRequest("Неверный логин или пароль");
        var key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        sessions[key] = ((string)row[1], DateTime.UtcNow.AddHours(4));
        h.Response.Cookies.Append("sid", key, new() { HttpOnly = true, SameSite = SameSiteMode.Strict });
        return Results.Ok();
    }
});
app.MapPost("/api/logout", (HttpContext h) => { sessions.TryRemove(h.Request.Cookies["sid"] ?? "", out _); h.Response.Cookies.Delete("sid"); return Results.Ok(); });
app.MapGet("/api/products", () => { lock (db) return Rows("SELECT Id,Title,Category,Price,Grams FROM Products ORDER BY Id"); });
app.MapPost("/api/products", (Product p, HttpContext h) =>
{
    if (User(h) != "admin") return Results.StatusCode(403);
    lock (db)
    {
        if (!Validation.Product(p.Title, p.Price, p.Grams) ||
            Number("SELECT COUNT(*) FROM Categories WHERE Category=@p0", p.Category) != 1)
            return Results.BadRequest("Проверьте название, категорию, цену и вес");
        if (Number("SELECT COUNT(*) FROM Products WHERE Title=@p0 AND Id<>@p1", p.Title.Trim(), p.Id) > 0) return Results.BadRequest("Такое название уже есть");
        if (p.Id == 0) Exec("INSERT INTO Products VALUES(@p0,@p1,@p2,@p3,@p4)", Number("SELECT MAX(Id) FROM Products") + 1, p.Title.Trim(), p.Category, p.Price, p.Grams);
        else if (Number("SELECT COUNT(*) FROM Products WHERE Id=@p0", p.Id) == 1)
            Exec("UPDATE Products SET Title=@p1, Category=@p2,Price=@p3,Grams=@p4 WHERE Id=@p0", p.Id, p.Title.Trim(), p.Category, p.Price, p.Grams);
        else return Results.NotFound();
        return Results.Ok();
    }
});
bool Valid(string time) => DateTime.TryParseExact(time, "yyyy-MM-dd'T'HH:mm", null, System.Globalization.DateTimeStyles.None, out var d)
    && d > DateTime.Now && d.Hour is >= 8 and < 20 && d.Minute % 15 == 0;
app.MapPost("/api/orders", (Basket order, HttpContext h) =>
{
    var user = User(h);
    if (user != "client") return Results.StatusCode(403);
    lock (db)
    {
        if (order.Items == null || order.Items.Count is 0 or > 100 || order.Items.Values.Any(q => q is < 1 or > 99) || order.Method is not ("Карта" or "Наличные"))
            return Results.BadRequest("Проверьте корзину и способ оплаты");
        if (!Valid(order.Pickup)) return Results.BadRequest("Выберите будущее время с 08:00 до 19:45 с шагом 15 минут");
        if (Number("SELECT COUNT(*) FROM Orders WHERE Pickup=@p0", order.Pickup) > 0) return Results.Conflict("Это время занято. Выберите другое");
        using var transaction = db.BeginTransaction(System.Data.IsolationLevel.Serializable);
        tx = transaction;
        try
        {
            var id = Number("SELECT MAX(Id) FROM Orders") + 1;
            var customer = Number("SELECT CustomerId FROM Accounts WHERE Login=@p0", user);
            Exec("INSERT INTO Orders VALUES(@p0,@p1,@p2,@p3,@p4)", id, customer, order.Pickup, order.Method, "Новый");
            foreach (var (product, qty) in order.Items)
            {
                var price = Number("SELECT Price FROM Products WHERE Id=@p0", product);
                if (price == 0) return Results.BadRequest("Товар не найден");
                Exec("INSERT INTO OrderLines VALUES(@p0,@p1,@p2,@p3)", id, product, qty, price);
            }
            transaction.Commit();
            return Results.Ok(id);
        }
        finally { tx = null; }
    }
});
app.MapGet("/api/orders", (HttpContext h) =>
{
    var role = User(h);
    if (role == "") return Results.StatusCode(403);
    lock (db) return Results.Ok(Rows("""
        SELECT o.Id,c.FullName,o.Pickup,o.Stage,o.Method,p.Title,l.Qty,l.UnitPrice
        FROM Orders o JOIN Customers c ON o.CustomerId=c.Id JOIN OrderLines l ON l.OrderId=o.Id
        JOIN Products p ON p.Id=l.ProductId
        WHERE @p0<> 'client' OR c.Id=(SELECT CustomerId FROM Accounts WHERE Login=@p0)
        ORDER BY o.Id DESC,p.Id
        """, role));
});
app.MapPut("/api/orders/{id:int}", (int id, Change change, HttpContext h) =>
{
    if (User(h) is not ("manager" or "admin")) return Results.StatusCode(403);
    lock (db)
    {
        var row = Rows("SELECT Stage,Pickup FROM Orders WHERE Id=@p0", id).FirstOrDefault();
        if (row == null) return Results.NotFound();
        string[] stages = ["Новый", "В работе", "Готов", "Выдан"];
        int before = Array.IndexOf(stages, row[0]), after = Array.IndexOf(stages, change.Stage);
        if (before == 3 || after < before || after > before + 1) return Results.BadRequest("Недопустимый статус");
        if (User(h) != "admin" && change.Pickup != (string)row[1]) return Results.StatusCode(403);
        if (change.Pickup != (string)row[1] && !Valid(change.Pickup)) return Results.BadRequest("Проверьте время выдачи");
        if (Number("SELECT COUNT(*) FROM Orders WHERE Pickup=@p0 AND Id<>@p1", change.Pickup, id) > 0) return Results.Conflict("Это время занято");
        Exec("UPDATE Orders SET Stage=@p0,Pickup=@p1 WHERE Id=@p2", change.Stage, change.Pickup, id);
        return Results.Ok();
    }
});
app.Run("http://localhost:5187");

record Credentials(string Login, string Password);
record Product(int Id, string Title, string Category, int Price, int Grams);
record Basket(Dictionary<int, int> Items, string Pickup, string Method);
record Change(string Pickup, string Stage);
