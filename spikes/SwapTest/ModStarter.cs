using System;
using System.IO;
using HarmonyLib;
using Timberborn.ModManagerScene;
using UnityEngine;

namespace MoDSwapTest;

public class ModStarter : IModStarter
{
    public const string LogPrefix = "[MoDSwapTest] ";

    private static string _modPath = "";

    /// Create an empty force-error.txt next to manifest.json to test the fallback to the stock screen.
    public static bool ForceError => File.Exists(Path.Combine(_modPath, "force-error.txt"));

    public void StartMod(IModEnvironment modEnvironment)
    {
        _modPath = modEnvironment.ModPath;
        try
        {
            new Harmony("MasterOfDifficulty.SwapTest").PatchAll(typeof(ModStarter).Assembly);
            Debug.Log(LogPrefix + "Patch applied. Mod path: " + _modPath);
        }
        catch (Exception e)
        {
            Debug.LogError(LogPrefix + "Patch failed, stock screen stays: " + e);
        }
    }
}
