using Xunit;

public class Checks
{
    [Fact]
    public void EmptyPassword() => Assert.False(Rules.Login("buyer",""));

    [Fact]
    public void NegativePrice() => Assert.False(Rules.Product("Калач",-20));

    [Fact]
    public void NormalPrice() => Assert.True(Rules.Product("Багет",110));

    [Fact]
    public void LatePickup() => Assert.False(Rules.Time(System.DateTime.Today.AddDays(1).AddHours(21)));
}

public class ExtraChecks
{
    [Theory]
    [InlineData(8, 0, true)]
    [InlineData(19, 30, true)]
    [InlineData(8, 15, false)]
    [InlineData(7, 30, false)]
    public void PickupHours(int hour, int minute, bool expected)
    {
        var time = System.DateTime.Today.AddDays(1).AddHours(hour).AddMinutes(minute);
        Assert.Equal(expected, Rules.Time(time));
    }

    [Fact]
    public void Past() => Assert.False(Rules.Time(System.DateTime.Today.AddDays(-1).AddHours(12)));

    [Fact]
    public void Fraction() => Assert.False(Rules.Product("Батон", 12.345m));
}
