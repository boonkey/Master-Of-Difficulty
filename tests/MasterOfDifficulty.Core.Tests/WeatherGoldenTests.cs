using System;
using System.Text.Json;
using MasterOfDifficulty.Core;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

// Numbers exported from the mockup by tests/golden/export.js (weather.json): the 3 presets, then 200 random modes.
public class WeatherGoldenTests
{
    private static readonly Lazy<JsonElement[]> Modes = new(() => Golden.Modes("weather.json"));

    [Fact]
    public void GoldenFileHasThePresetsAndTwoHundredRandomModes() => Assert.Equal(203, Modes.Value.Length);

    [Fact]
    public void EveryModeMatchesTheMockup() =>
        Golden.CheckEvery(Modes.Value, Golden.NameOf, (golden, _, errors) =>
            new MockupNumbers(errors).Compare(golden, WeatherStats.For(Golden.ReadValues(golden.GetProperty("values")))));

    [Fact]
    public void StatsAreCachedByValue()
    {
        Assert.Same(WeatherStats.For(Presets.Normal), WeatherStats.For(Presets.Normal with { }));
    }
}
