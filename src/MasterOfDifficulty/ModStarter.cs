using System;
using System.IO;
using System.Runtime.CompilerServices;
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
        // First, so a bug report names the version even when the patch fails.
        ModLog.Info("Version " + typeof(ModStarter).Assembly.GetName().Version);
        try
        {
            ApplyPatches();
            ModLog.Info("Patch applied. Mod path: " + _modPath);
        }
        catch (Exception e)
        {
            ModLog.Error("Patch failed, the stock screen stays: " + e);
        }
    }

    // The only place in StartMod's path that names a Harmony type. Without the Harmony mod the type cannot be loaded;
    // keeping it out of StartMod (and out of inlining) makes that failure happen inside the try above.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ApplyPatches() =>
        new Harmony("MasterOfDifficulty").PatchAll(typeof(ModStarter).Assembly);
}
