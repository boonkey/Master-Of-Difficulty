using System;
using HarmonyLib;
using Timberborn.CoreUI;
using Timberborn.FactionSystem;
using Timberborn.MainMenuPanels;
using Timberborn.MapItemsUI;
using UnityEngine;

namespace MoDSwapTest;

[HarmonyPatch(typeof(NewGameMapPanel), "ShowParametersPanel")]
internal static class ShowParametersPanelPatch
{
    // Four underscores: Harmony's "___" private-field prefix plus the field's own "_".
    // Returning true runs the stock method, which opens the stock screen.
    private static bool Prefix(MapItem mapItem, FactionSpec ____factionSpec, PanelStack ____panelStack)
    {
        SwapTestPanel panel;
        try
        {
            panel = SwapTestPanel.Instance ?? throw new InvalidOperationException("Our panel was not loaded.");
            panel.Prepare(____factionSpec, mapItem);
        }
        catch (Exception e)
        {
            Debug.LogError(ModStarter.LogPrefix + "Falling back to the stock screen: " + e);
            return true;
        }
        // Outside the try: after this starts, the map screen may already be hidden, so falling back is unsafe.
        ____panelStack.HideAndPush(panel);
        Debug.Log(ModStarter.LogPrefix + "Our screen opened instead of the stock one.");
        return false;
    }
}
