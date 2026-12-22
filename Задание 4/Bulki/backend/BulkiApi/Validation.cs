public static class Validation
{
    public static bool Login(string? login, string? password) =>
        !string.IsNullOrWhiteSpace(login) && !string.IsNullOrWhiteSpace(password);

    public static bool Product(string? title, int price, int grams) =>
        !string.IsNullOrWhiteSpace(title) && title.Length <= 60 &&
        price is >= 1 and <= 100000 && grams is >= 1 and <= 9999;
}
