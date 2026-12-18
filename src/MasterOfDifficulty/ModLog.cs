using UnityEngine;

namespace MasterOfDifficulty;

internal static class ModLog
{
    public const string Prefix = "[MasterOfDifficulty] ";

    public static void Info(string message) => Debug.Log(WithPrefix(message));

    public static void Error(string message) => Debug.LogError(WithPrefix(message));

    // The store's own messages already carry the prefix; every line gets it exactly once.
    private static string WithPrefix(string message) =>
        message.StartsWith(Prefix, System.StringComparison.Ordinal) ? message : Prefix + message;
}
