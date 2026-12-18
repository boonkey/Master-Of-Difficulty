using System.Linq;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

public class InputCatalogTests
{
    [Fact]
    public void Has24InputsWithStockNames()
    {
        Assert.Equal(24, InputCatalog.All.Count);
        Assert.Equal(24, InputCatalog.All.Select(i => i.Name).Distinct().Count());
    }

    [Theory]
    [InlineData("StartingAdults", 1, 250)]
    [InlineData("StartingChildren", 0, 250)]
    [InlineData("MinAdultAgeProgress", 0, 100)]
    [InlineData("MaxChildAgeProgress", 0, 100)]
    [InlineData("FoodConsumption", 10, 1000)]
    [InlineData("WaterConsumption", 10, 1000)]
    [InlineData("StartingFood", 0, 999999)]
    [InlineData("StartingWater", 0, 999999)]
    [InlineData("MinTemperateWeatherDuration", 3, int.MaxValue)]
    [InlineData("MaxDroughtDuration", 0, int.MaxValue)]
    [InlineData("ChanceForBadtide", 0, 100)]
    [InlineData("InjuryChance", 0, 1000)]
    [InlineData("DemolishableRecoveryRate", 0, 100)]
    public void Limits(string name, int min, int max)
    {
        var input = InputCatalog.ByName(name);
        Assert.Equal(min, input.Min);
        Assert.Equal(max, input.Max);
    }

    [Fact]
    public void EveryPercentRoundTrips()
    {
        var input = InputCatalog.ByName("InjuryChance");
        for (var p = input.Min; p <= input.Max; p++)
        {
            Assert.Equal(p, input.Get(input.With(Presets.Normal, p)));
        }
    }
}
