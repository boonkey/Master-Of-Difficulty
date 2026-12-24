using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

internal static class ModLog
{
    private const string Prefix = "[MasterOfDifficulty] ";

    // What has been reported with once: true, so a getter or drawing callback that fails on every frame logs one line.
    private static readonly HashSet<string> Reported = new();

    public static void Info(string message) => Debug.Log(Prefix + message);

    public static void Error(string message) => Debug.LogError(Prefix + message);

    // Any exception that escapes a click, a scheduled item, a tooltip or a drawing callback stops the scene and shows
    // the crash screen, so everything the game calls into goes through here and a failure is only logged.
    // False when it failed, for a caller that has to clean up.
    public static bool Guard(string what, Action action, bool once = false) => Guard(what, () =>
    {
        action();
        return true;
    }, false, once);

    public static T Guard<T>(string what, Func<T> function, T fallback, bool once = false)
    {
        try
        {
            return function();
        }
        catch (Exception e)
        {
            Report(what, e, once);
            return fallback;
        }
    }

    // For tooltip getters: no text, so no tooltip, on failure.
    public static string GuardText(string what, Func<string> getter) => Guard(what, getter, "", once: true);

    // A guarded event handler, for RegisterCallback and RegisterValueChangedCallback.
    public static EventCallback<T> On<T>(string what, Action<T> handler) where T : EventBase<T>, new() =>
        e => Guard(what, () => handler(e));

    // A guarded scheduled item: runs on the next frame, or later with StartingIn.
    public static IVisualElementScheduledItem Later(VisualElement element, string what, Action action) =>
        element.schedule.Execute(() => Guard(what, action));

    private static void Report(string what, Exception e, bool once)
    {
        if (once && !Reported.Add(what))
        {
            return;
        }
        Error(what + " failed: " + e);
    }
}
