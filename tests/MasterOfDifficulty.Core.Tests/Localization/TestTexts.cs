using System;
using System.Collections.Generic;
using System.IO;
using MasterOfDifficulty.Core;
using Xunit;

namespace MasterOfDifficulty.Core.Tests.Localization;

// Texts over the real language files, falling back to English as the game does.
internal static class TestTexts
{
    // The game's own texts that the mod reuses, so the tests need no game files.
    public static readonly IReadOnlyDictionary<string, string> Game = new Dictionary<string, string>
    {
        ["Core.Cancel"] = "Cancel",
        ["Core.OK"] = "OK",
        ["Core.Save"] = "Save",
        ["NewGameConfigurationPanel.Start"] = "Start",
        ["Tutorial.Tutorial"] = "Tutorial",
        ["NewGameConfigurationPanel.To"] = "to",
        ["Weather.Drought"] = "Drought",
        ["Weather.Badtide"] = "Badtide",
        ["NewGameConfigurationPanel.EnableDroughts"] = "Droughts",
        ["NewGameConfigurationPanel.EnableBadtides"] = "Badtides",
        ["NewGameConfigurationPanel.StartingAdults"] = "Starting adults",
        ["NewGameConfigurationPanel.StartingChildren"] = "Starting children",
        ["NewGameConfigurationPanel.FoodConsumption"] = "Food consumption",
        ["NewGameConfigurationPanel.WaterConsumption"] = "Water consumption",
        ["NewGameConfigurationPanel.StartingFood"] = "Starting food",
        ["NewGameConfigurationPanel.StartingWater"] = "Starting water",
        ["NewGameConfigurationPanel.InjuryChance"] = "Injury chance",
    };

    public static Texts English { get; } = For("enUS");

    public static Texts For(string language)
    {
        var table = new Dictionary<string, string>(Game);
        foreach (var file in new[] { "enUS", language })
        {
            var path = Path.Combine(CsvFile.Folder, file + ".csv");
            if (File.Exists(path))
            {
                foreach (var row in CsvFile.Read(path))
                {
                    table[row.Id] = row.Text;
                }
            }
        }
        // A missing key shows as itself, as in the game.
        return new Texts(key => table.TryGetValue(key, out var text) ? text : key, language, message => Assert.Fail(message));
    }
}
