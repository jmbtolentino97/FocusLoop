using FocusLoop.Core;

namespace FocusLoop.Core.Tests;

public class DurationStepTests
{
    [Theory]
    [InlineData(1, 5)]
    [InlineData(5, 10)]
    [InlineData(55, 60)]
    [InlineData(60, 120)]
    [InlineData(1500, 1560)]
    [InlineData(1530, 1560)]
    [InlineData(3540, 3600)]
    [InlineData(3600, 3900)]
    [InlineData(3900, 4200)]
    [InlineData(86400, 86400)]
    public void Up(int seconds, int expected)
    {
        Assert.Equal(TimeSpan.FromSeconds(expected), DurationStep.Up(TimeSpan.FromSeconds(seconds)));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 1)]
    [InlineData(7, 5)]
    [InlineData(10, 5)]
    [InlineData(60, 55)]
    [InlineData(120, 60)]
    [InlineData(1500, 1440)]
    [InlineData(1530, 1500)]
    [InlineData(3600, 3540)]
    [InlineData(3900, 3600)]
    [InlineData(86400, 86100)]
    public void Down(int seconds, int expected)
    {
        Assert.Equal(TimeSpan.FromSeconds(expected), DurationStep.Down(TimeSpan.FromSeconds(seconds)));
    }

    [Theory]
    [InlineData(60)]
    [InlineData(1500)]
    [InlineData(3600)]
    public void Up_then_down_returns_to_a_value_on_the_grid(int seconds)
    {
        var value = TimeSpan.FromSeconds(seconds);

        Assert.Equal(value, DurationStep.Down(DurationStep.Up(value)));
    }
}
