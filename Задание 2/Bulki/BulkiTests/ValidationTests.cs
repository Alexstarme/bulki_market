using Xunit;

public class ValidationTests
{
    [Fact]
    public void EmptyPassword() => Assert.False(Validation.Login("admin", ""));

    [Fact]
    public void NegativePrice() => Assert.False(Validation.Product("Багет", -10, 250));

    [Fact]
    public void ValidProduct() => Assert.True(Validation.Product("Багет", 135, 320));

    [Fact]
    public void EmptyTitle() => Assert.False(Validation.Product("   ", 100, 250));
}
