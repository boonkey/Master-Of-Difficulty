using System.Globalization;
using Newtonsoft.Json.Linq;
using MasterOfDifficulty.Core.Tests.Localization;
using Xunit;

namespace MasterOfDifficulty.Core.Tests;

public class DifficultyJsonTests
{
    private static Difficulty Normal => new(true, true, Presets.Normal);

    [Fact]
    public void ExportThenImportIsEqual()
    {
        var d = new Difficulty(true, true, Presets.Hard);
        var json = DifficultyJson.Export("Mine", d);
        Assert.True(DifficultyJson.TryImport(json, Presets.Easy, TestTexts.English.T("Name.Imported"), out var name, out var back));
        Assert.Equal("Mine", name);
        Assert.Equal(d, back);
    }

    [Fact]
    public void ExportWritesEffectiveValuesAndShape()
    {
        var d = new Difficulty(false, true, Presets.Normal);
        var o = JObject.Parse(DifficultyJson.Export("X", d));
        Assert.Equal(1, (int)o["schema"]!);
        Assert.False((bool)o["droughtEnabled"]!);
        Assert.True((bool)o["badtideEnabled"]!);
        Assert.Equal(0, (int)o["GameModeSpec"]!["DroughtDuration"]!["Max"]!);
        Assert.Equal(9, (int)o["GameModeSpec"]!["StartingAdults"]!);
    }

    [Fact]
    public void FileKeepsSwitchedOffNumbers()
    {
        var c = new CustomDifficulty("id1", "Mine", new Difficulty(false, false, Presets.Normal));
        var json = DifficultyJson.ToFile(c);
        Assert.True(DifficultyJson.TryReadFile("id1", json, out var back, out var problem), problem);
        Assert.Equal(c, back);
        Assert.Equal(new Range<int>(5, 9), back.Difficulty.Values.DroughtDuration);
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("he-IL")]
    [InlineData("ar-SA")]
    public void CommaDecimalCultureStillWritesDots(string culture)
    {
        var old = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            var c = new CustomDifficulty("id", "Mine", Normal);
            var json = DifficultyJson.ToFile(c);
            Assert.Contains("0.38", json);
            Assert.DoesNotContain("0,38", json);
            Assert.DoesNotContain("0.379999", json);
            Assert.True(DifficultyJson.TryReadFile("id", json, out var back, out var problem), problem);
            Assert.Equal(c, back);
            Assert.True(DifficultyJson.TryImport(DifficultyJson.Export("Mine", Normal), Presets.Easy, TestTexts.English.T("Name.Imported"), out _, out var imported));
            Assert.Equal(Normal, imported);
        }
        finally
        {
            CultureInfo.CurrentCulture = old;
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("nope")]
    [InlineData("{\"GameModeSpec\":{\"StartingAdults\":\"9\",\"TemperateWeatherDuration\":{}}}")]
    [InlineData("{\"GameModeSpec\":{\"StartingAdults\":NaN,\"TemperateWeatherDuration\":{}}}")]
    [InlineData("{\"GameModeSpec\":{\"StartingAdults\":Infinity,\"TemperateWeatherDuration\":{}}}")]
    [InlineData("{\"GameModeSpec\":{\"StartingAdults\":9}}")]
    [InlineData("{\"GameModeSpec\":{\"StartingAdults\":9.5,\"TemperateWeatherDuration\":{}}}")]
    [InlineData("{\"GameModeSpec\":{\"StartingAdults\":99999999999,\"TemperateWeatherDuration\":{}}}")]
    [InlineData("{\"GameModeSpec\":{\"StartingAdults\":9,\"TemperateWeatherDuration\":{},\"FoodConsumption\":null}}")]
    [InlineData("{\"GameModeSpec\":{\"StartingAdults\":9,\"TemperateWeatherDuration\":{},\"FoodConsumption\":true}}")]
    [InlineData("{\"GameModeSpec\":{\"StartingAdults\":9,\"TemperateWeatherDuration\":{},\"InjuryChance\":1e999}}")]
    [InlineData("{\"GameModeSpec\":{\"StartingAdults\":9,\"TemperateWeatherDuration\":{\"Min\":\"1\"}}}")]
    [InlineData("{\"GameModeSpec\":{\"StartingAdults\":9,\"TemperateWeatherDuration\":{}}} trailing")]
    public void RejectsBadImport(string json)
    {
        Assert.False(DifficultyJson.TryImport(json, Presets.Normal, TestTexts.English.T("Name.Imported"), out _, out _));
    }

    [Fact]
    public void ImportFillsMissingFromFallbackAndDefaultsTheRest()
    {
        var json = "{\"GameModeSpec\":{\"StartingAdults\":7,\"TemperateWeatherDuration\":{\"Min\":10}},\"name\":\"  \"}";
        Assert.True(DifficultyJson.TryImport(json, Presets.Normal, TestTexts.English.T("Name.Imported"), out var name, out var d));
        Assert.Equal("Imported", name);
        Assert.True(d.DroughtsOn);
        Assert.True(d.BadtidesOn);
        Assert.Equal(7, d.Values.StartingAdults);
        Assert.Equal(new Range<int>(10, 17), d.Values.TemperateWeatherDuration);
        Assert.Equal(Presets.Normal.StartingFood, d.Values.StartingFood);
    }

    [Fact]
    public void ImportTrimsAndCutsNameAndReadsSwitches()
    {
        var json = "{\"name\":\"  " + new string('z', 50) + "\",\"droughtEnabled\":false,\"GameModeSpec\":{\"StartingAdults\":7,\"TemperateWeatherDuration\":{}}}";
        Assert.True(DifficultyJson.TryImport(json, Presets.Normal, TestTexts.English.T("Name.Imported"), out var name, out var d));
        Assert.Equal(new string('z', 40), name);
        Assert.False(d.DroughtsOn);
        Assert.True(d.BadtidesOn);
    }

    [Fact]
    public void ImportClampsOutOfRange()
    {
        var json = DifficultyJson.Export("X", Normal).Replace("\"StartingAdults\": 9", "\"StartingAdults\": 9999");
        Assert.True(DifficultyJson.TryImport(json, Presets.Normal, TestTexts.English.T("Name.Imported"), out _, out var d));
        Assert.Equal(250, d.Values.StartingAdults);
    }

    [Fact]
    public void ImportKeepsMinAboveMaxAsAnError()
    {
        var v = Presets.Normal with { DroughtDuration = new Range<int>(9, 5) };
        var json = DifficultyJson.Export("X", new Difficulty(true, true, v));
        Assert.True(DifficultyJson.TryImport(json, Presets.Normal, TestTexts.English.T("Name.Imported"), out _, out var d));
        Assert.NotEmpty(DifficultyRules.Errors(d, TestTexts.English));
    }

    [Fact]
    public void FloatsAreWrittenShortest()
    {
        var json = DifficultyJson.Export("X", Normal);
        Assert.Contains("\"DroughtDurationHandicapMultiplier\": 0.38,", json);
        Assert.Contains("\"InjuryChance\": 1,", json);

        // Some floats need all nine digits to read back as the same value.
        var nineDigits = Presets.Normal with { InjuryChance = 1000.00006f };
        Assert.Contains("\"InjuryChance\": 1000.00006,", DifficultyJson.Export("X", new Difficulty(true, true, nineDigits)));
    }

    [Fact]
    public void NonFiniteNumberCannotBeWritten()
    {
        var v = Presets.Normal with { InjuryChance = float.NaN };
        Assert.Throws<System.ArgumentException>(() => DifficultyJson.ToFile(new CustomDifficulty("a", "b", new Difficulty(true, true, v))));
    }

    [Fact]
    public void WholeNumberWrittenAsFloatIsAcceptedForInts()
    {
        var written = DifficultyJson.ToFile(new CustomDifficulty("a", "b", Normal));
        Assert.Contains("\"StartingAdults\": 9", written);
        var json = written.Replace("\"StartingAdults\": 9", "\"StartingAdults\": 9.0");
        Assert.True(DifficultyJson.TryReadFile("a", json, out var c, out var problem), problem);
        Assert.Equal(9, c.Difficulty.Values.StartingAdults);
    }

    [Theory]
    [InlineData("\"StartingAdults\": 9", "\"StartingAdults\": 9.5", "StartingAdults is not a whole number")]
    [InlineData("\"StartingAdults\": 9", "\"StartingAdults\": 1e999", "StartingAdults is not a whole number")]
    [InlineData("\"StartingAdults\": 9", "\"StartingAdults\": 2147483648", "StartingAdults is too large")]
    [InlineData("\"StartingAdults\": 9", "\"StartingAdults\": 99999999999999999999", "StartingAdults is too large")]
    [InlineData("\"StartingAdults\": 9", "\"StartingAdults\": \"9\"", "StartingAdults is not a number")]
    [InlineData("\"StartingAdults\": 9", "\"StartingAdults\": null", "StartingAdults is not a number")]
    [InlineData("\"StartingAdults\": 9,", "", "StartingAdults is missing")]
    [InlineData("\"InjuryChance\": 1", "\"InjuryChance\": NaN", "InjuryChance is not a finite number")]
    [InlineData("\"InjuryChance\": 1", "\"InjuryChance\": 1e300", "InjuryChance is not a finite number")]
    [InlineData("\"InjuryChance\": 1", "\"InjuryChance\": \"1\"", "InjuryChance is not a number")]
    [InlineData("\"InjuryChance\": 1,", "", "InjuryChance is missing")]
    [InlineData("\"Min\": 13,", "", "TemperateWeatherDuration.Min is missing")]
    [InlineData("\"Max\": 17", "\"Max\": 17.5", "TemperateWeatherDuration.Max is not a whole number")]
    [InlineData("\"Max\": 0.7", "\"Max\": true", "AdultAgeProgress.Max is not a number")]
    [InlineData("\"DroughtDuration\": {", "\"DroughtDuration\": 5, \"Other\": {", "DroughtDuration is not an object")]
    [InlineData("\"DroughtDuration\": {", "\"Other\": {", "DroughtDuration is missing")]
    [InlineData("\"schema\": 1", "\"schema\": 2", "unknown or missing schema")]
    [InlineData("\"schema\": 1", "\"schema\": 1.0", "unknown or missing schema")]
    [InlineData("\"name\": \"b\"", "\"name\": \" \"", "missing name")]
    [InlineData("\"name\": \"b\"", "\"name\": 5", "missing name")]
    [InlineData("\"droughtEnabled\": true", "\"droughtEnabled\": 1", "droughtEnabled or badtideEnabled is missing or not true/false")]
    [InlineData("\"badtideEnabled\": true,", "", "droughtEnabled or badtideEnabled is missing or not true/false")]
    [InlineData("\"GameModeSpec\"", "\"Other\"", "missing GameModeSpec")]
    [InlineData("{\n  \"schema\"", "[{\n  \"schema\"", "not a JSON object")]
    public void FileProblemsAreReported(string from, string to, string expected)
    {
        var json = DifficultyJson.ToFile(new CustomDifficulty("a", "b", Normal)).ReplaceLineEndings("\n");
        Assert.Contains(from, json);
        Assert.False(DifficultyJson.TryReadFile("a", json.Replace(from, to), out _, out var problem));
        Assert.Equal(expected, problem);
    }

    [Theory]
    [InlineData("{}", "unknown or missing schema")]
    [InlineData("{\"schema\":1}", "missing name")]
    [InlineData("{\"schema\":1,\"name\":\"b\"}", "droughtEnabled or badtideEnabled is missing or not true/false")]
    [InlineData("{\"schema\":1,\"name\":\"b\",\"droughtEnabled\":true,\"badtideEnabled\":true}", "missing GameModeSpec")]
    [InlineData("{\"schema\":1,\"name\":\"b\",\"droughtEnabled\":true,\"badtideEnabled\":true,\"GameModeSpec\":{\"InjuryChance\":\"x\"}}", "StartingAdults is missing")]
    public void OnlyTheFirstProblemIsReported(string json, string expected)
    {
        Assert.False(DifficultyJson.TryReadFile("a", json, out _, out var problem));
        Assert.Equal(expected, problem);
    }

    [Fact]
    public void AWholeNumberTooBigForALongIsStillClampedInADecimalSetting()
    {
        var json = DifficultyJson.ToFile(new CustomDifficulty("a", "b", Normal))
            .Replace("\"InjuryChance\": 1", "\"InjuryChance\": 99999999999999999999");
        Assert.True(DifficultyJson.TryReadFile("a", json, out var c, out var problem), problem);
        Assert.Equal(10f, c.Difficulty.Values.InjuryChance);
    }

    [Fact]
    public void ACommentAfterTheDocumentIsAllowed()
    {
        var json = DifficultyJson.ToFile(new CustomDifficulty("a", "b", Normal)) + " /* note */";
        Assert.True(DifficultyJson.TryReadFile("a", json, out _, out var problem), problem);
    }

    [Fact]
    public void FileClampsOutOfRange()
    {
        var json = DifficultyJson.ToFile(new CustomDifficulty("a", "b", Normal)).Replace("\"StartingAdults\": 9", "\"StartingAdults\": 9999");
        Assert.True(DifficultyJson.TryReadFile("a", json, out var c, out _));
        Assert.Equal(250, c.Difficulty.Values.StartingAdults);
    }
}
