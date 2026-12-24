namespace MasterOfDifficulty.Core;

// The game's own texts that the screen reuses, so it uses the same words as the rest of the game.
// tests/patchcheck checks that the game still has every one of these.
public static class GameKeys
{
    public const string Cancel = "Core.Cancel";
    public const string Ok = "Core.OK";
    public const string Save = "Core.Save";
    public const string Start = "NewGameConfigurationPanel.Start";
    public const string Tutorial = "Tutorial.Tutorial";
    public const string To = "NewGameConfigurationPanel.To";
    public const string Drought = "Weather.Drought";
    public const string Badtide = "Weather.Badtide";
    public const string Droughts = "NewGameConfigurationPanel.EnableDroughts";
    public const string Badtides = "NewGameConfigurationPanel.EnableBadtides";
    public const string StartingAdults = "NewGameConfigurationPanel.StartingAdults";
    public const string StartingChildren = "NewGameConfigurationPanel.StartingChildren";
    public const string FoodConsumption = "NewGameConfigurationPanel.FoodConsumption";
    public const string WaterConsumption = "NewGameConfigurationPanel.WaterConsumption";
    public const string StartingFood = "NewGameConfigurationPanel.StartingFood";
    public const string StartingWater = "NewGameConfigurationPanel.StartingWater";
    public const string InjuryChance = "NewGameConfigurationPanel.InjuryChance";
}
