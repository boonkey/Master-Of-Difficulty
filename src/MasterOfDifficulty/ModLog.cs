using UnityEngine;

namespace MasterOfDifficulty;

internal static class ModLog
{
    public const string Prefix = "[MasterOfDifficulty] ";

    public static void Info(string message) => Debug.Log(Prefix + message);

    public static void Error(string message) => Debug.LogError(Prefix + message);
}
