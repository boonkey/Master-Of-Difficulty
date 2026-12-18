using System;
using System.IO;
using HarmonyLib;
using Timberborn.ModManagerScene;

namespace MasterOfDifficulty;

public class ModStarter : IModStarter
{
    private static string _modPath = "";

    // An empty force-error.txt next to manifest.json makes the screen fail to open, to test the fallback to the stock one.
    internal static bool ForceError => File.Exists(Path.Combine(_modPath, "force-error.txt"));

    public void StartMod(IModEnvironment modEnvironment)
    {
        _modPath = modEnvironment.ModPath;
        try
        {
            new Harmony("MasterOfDifficulty").PatchAll(typeof(ModStarter).Assembly);
            ModLog.Info("Patch applied. Mod path: " + _modPath);
        }
        catch (Exception e)
        {
            ModLog.Error("Patch failed, the stock screen stays: " + e);
        }
    }
}
