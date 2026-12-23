public static class Rules
{
    // Проверка логина и пароля при входе
    public static bool Login(string name, string password)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        if (string.IsNullOrWhiteSpace(password)) return false;
        return true;
    }

    // Проверка названия и цены товара
    public static bool Product(string title, decimal price)
    {
        if (string.IsNullOrWhiteSpace(title)) return false;
        if (title.Trim().Length > 80) return false;
        if (price <= 0 || price > 9999999.99m) return false;
        if (decimal.Round(price, 2) != price) return false;
        return true;
    }

    // Проверка времени самовывоза (будущее время с 08:00 до 19:30, шаг 30 минут)
    public static bool Time(DateTime date)
    {
        if (date <= DateTime.Now || date.Ticks % TimeSpan.TicksPerMinute != 0) return false;
        if (date.Hour < 8 || date.Hour >= 20) return false;
        if (date.Minute != 0 && date.Minute != 30) return false;
        return true;
    }
}