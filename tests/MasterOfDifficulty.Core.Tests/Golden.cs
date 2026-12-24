using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MasterOfDifficulty.Core;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

// The files in tests/golden, and one way to check many cases in one test.
internal static class Golden
{
    private const int CasesNamed = 8;
    private const int LinesPerCase = 6;

    public static string PathOf(string file)
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "tests", "golden", file)))
        {
            dir = Path.GetDirectoryName(dir);
        }
        Assert.NotNull(dir);
        return Path.Combine(dir!, "tests", "golden", file);
    }

    // The modes of weather.json or texts.json.
    public static JsonElement[] Modes(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllBytes(PathOf(file)));
        return doc.RootElement.EnumerateArray().Select(e => e.Clone()).ToArray();
    }

    public static string NameOf(JsonElement mode, int index) =>
        $"mode {index} {(mode.TryGetProperty("name", out var name) ? name.GetString() : "")}".TrimEnd();

    // Checks every case, even after one has failed, then names the failing cases and fields.
    public static void CheckEvery<T>(IReadOnlyList<T> cases, Func<T, int, string> nameOf, Action<T, int, Differences> check)
    {
        Assert.NotEmpty(cases);
        var failed = new List<string>();
        for (var i = 0; i < cases.Count; i++)
        {
            var differences = new Differences();
            var thrown = Record.Exception(() => check(cases[i], i, differences));
            if (thrown != null)
            {
                differences.Add("threw " + thrown);
            }
            if (differences.Count > 0)
            {
                failed.Add($"{nameOf(cases[i], i)}: {differences.Count} differences\n    "
                    + string.Join("\n    ", differences.Take(LinesPerCase)));
            }
        }
        Assert.True(failed.Count == 0,
            $"{failed.Count} of {cases.Count} cases fail, first ones:\n" + string.Join("\n", failed.Take(CasesNamed)));
    }

    public static GameModeValues ReadValues(JsonElement e)
    {
        int Int(string key) => e.GetProperty(key).GetInt32();
        float Float(string key) => (float)e.GetProperty(key).GetDouble();
        Range<int> Ints(string key) => new(e.GetProperty(key).GetProperty("Min").GetInt32(), e.GetProperty(key).GetProperty("Max").GetInt32());
        Range<float> Floats(string key) => new((float)e.GetProperty(key).GetProperty("Min").GetDouble(), (float)e.GetProperty(key).GetProperty("Max").GetDouble());
        return new GameModeValues
        {
            StartingAdults = Int("StartingAdults"),
            AdultAgeProgress = Floats("AdultAgeProgress"),
            StartingChildren = Int("StartingChildren"),
            ChildAgeProgress = Floats("ChildAgeProgress"),
            FoodConsumption = Float("FoodConsumption"),
            WaterConsumption = Float("WaterConsumption"),
            StartingFood = Int("StartingFood"),
            StartingWater = Int("StartingWater"),
            TemperateWeatherDuration = Ints("TemperateWeatherDuration"),
            DroughtDuration = Ints("DroughtDuration"),
            DroughtDurationHandicapMultiplier = Float("DroughtDurationHandicapMultiplier"),
            DroughtDurationHandicapCycles = Int("DroughtDurationHandicapCycles"),
            CyclesBeforeRandomizingBadtide = Int("CyclesBeforeRandomizingBadtide"),
            ChanceForBadtide = Float("ChanceForBadtide"),
            BadtideDuration = Ints("BadtideDuration"),
            BadtideDurationHandicapMultiplier = Float("BadtideDurationHandicapMultiplier"),
            BadtideDurationHandicapCycles = Int("BadtideDurationHandicapCycles"),
            InjuryChance = Float("InjuryChance"),
            DemolishableRecoveryRate = Float("DemolishableRecoveryRate"),
        };
    }
}

// What differs in one case, each line starting with the field.
internal sealed class Differences : List<string>
{
    public void Equal<T>(string field, T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            Add($"{field}: expected {Show(expected)}, got {Show(actual)}");
        }
    }

    public void SameItems<T>(string field, IReadOnlyList<T> expected, IReadOnlyList<T> actual)
    {
        Equal(field + ".Count", expected.Count, actual.Count);
        for (var i = 0; i < Math.Min(expected.Count, actual.Count); i++)
        {
            Equal($"{field}[{i}]", expected[i], actual[i]);
        }
    }

    private static string Show<T>(T value) => value is null ? "null" : $"'{value}'";
}
