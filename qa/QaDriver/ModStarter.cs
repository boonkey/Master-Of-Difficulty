using System;
using Timberborn.ModManagerScene;
using UnityEngine;

namespace MoDQaDriver;

public class ModStarter : IModStarter
{
    public const string LogPrefix = "[MoDQaDriver] ";

    public void StartMod(IModEnvironment modEnvironment)
    {
        var scenario = Argument("-modQa");
        var output = Argument("-modQaOut");
        var runId = Argument("-modQaRun");
        if (scenario == null || output == null || runId == null)
        {
            return;
        }
        Debug.Log(LogPrefix + "Run " + runId);
        var host = new GameObject("MoDQaDriver");
        UnityEngine.Object.DontDestroyOnLoad(host);
        host.AddComponent<Runner>().Begin(scenario, output, runId);
    }

    public static string? Argument(string key)
    {
        var args = Environment.GetCommandLineArgs();
        var i = Array.IndexOf(args, key);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
