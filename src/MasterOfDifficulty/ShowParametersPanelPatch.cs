using System;
using HarmonyLib;
using Timberborn.CoreUI;
using Timberborn.FactionSystem;
using Timberborn.MainMenuPanels;
using Timberborn.MapItemsUI;

namespace MasterOfDifficulty;

[HarmonyPatch(typeof(NewGameMapPanel), "ShowParametersPanel")]
internal static class ShowParametersPanelPatch
{
    // Four underscores: Harmony's "___" private-field prefix plus the field's own "_".
    // Returning true runs the stock method, which opens the stock screen.
    private static bool Prefix(MapItem mapItem, FactionSpec ____factionSpec, PanelStack ____panelStack)
    {
        DifficultyPanel panel;
        try
        {
            panel = DifficultyPanel.Instance ?? throw new InvalidOperationException("Our panel was not loaded.");
            panel.Prepare(____factionSpec, mapItem);
        }
        catch (Exception e)
        {
            ModLog.Error("Falling back to the stock screen: " + e);
            return true;
        }
        // Outside the try: after this starts, the map screen may already be hidden, so falling back is unsafe.
        ____panelStack.HideAndPush(panel);
        ModLog.Info("Our screen opened instead of the stock one.");
        return false;
    }
}
