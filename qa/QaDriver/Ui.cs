using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace MoDQaDriver;

/// Finds controls on screen. A target is { name, text, contains, within, index }, all optional but at least one.
internal static class Ui
{
    public static IEnumerable<VisualElement> Roots() =>
        Resources.FindObjectsOfTypeAll<UIDocument>()
            .Where(d => d.isActiveAndEnabled && d.rootVisualElement != null)
            .OrderByDescending(d => d.sortingOrder)
            .Select(d => d.rootVisualElement);

    public static List<VisualElement> FindVisible(JObject target)
    {
        var within = (string?)target["within"];
        var scopes = Roots();
        if (within != null)
        {
            scopes = scopes.SelectMany(r => r.Query<VisualElement>(within).ToList()).Where(IsVisible);
        }
        return scopes.SelectMany(s => s.Query<VisualElement>().ToList())
            .Where(e => Matches(e, target) && IsVisible(e)).Distinct().ToList();
    }

    private static bool Matches(VisualElement e, JObject t)
    {
        var name = (string?)t["name"];
        var text = (string?)t["text"];
        var contains = (string?)t["contains"];
        return (name == null || e.name == name)
            && (text == null || (e is TextElement a && a.text == text))
            && (contains == null || (e is TextElement b && b.text != null && b.text.Contains(contains)));
    }

    public static bool IsVisible(VisualElement e)
    {
        if (e.panel == null || e.worldBound.width < 1 || e.worldBound.height < 1)
        {
            return false;
        }
        for (VisualElement? p = e; p != null; p = p.hierarchy.parent)
        {
            if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden || p.resolvedStyle.opacity < 0.01f)
            {
                return false;
            }
        }
        return true;
    }

    /// Why a real mouse could not click this element, or null when it could.
    public static string? Blocker(VisualElement e)
    {
        if (!e.enabledInHierarchy)
        {
            return "it is disabled";
        }
        var center = e.worldBound.center;
        if (!e.panel.visualTree.worldBound.Contains(center))
        {
            return "its centre is off screen";
        }
        var hit = e.panel.Pick(center);
        return hit != null && (hit == e || e.Contains(hit)) ? null : "it is covered by " + Describe(hit);
    }

    /// Goes through the panel's normal event dispatch, so the element's own handlers react as they do to a mouse click.
    public static void Click(VisualElement e)
    {
        using var click = ClickEvent.GetPooled();
        click.target = e;
        e.SendEvent(click);
    }

    public static string Describe(VisualElement? e) =>
        e == null ? "nothing" : $"{e.GetType().Name} #{e.name}" + (e is TextElement t ? $" \"{t.text}\"" : "");

    /// Everything visible that has a name or text: used when a step fails and to explore new screens.
    public static string Dump()
    {
        var lines = new List<string>();
        foreach (var root in Roots())
        {
            Walk(root, 0, lines);
        }
        return string.Join("\n", lines);
    }

    private static void Walk(VisualElement e, int depth, List<string> lines)
    {
        if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden)
        {
            return;
        }
        var named = !string.IsNullOrEmpty(e.name) || e is TextElement { text: { Length: > 0 } };
        if (named)
        {
            var r = e.worldBound;
            lines.Add($"{new string(' ', depth)}{Describe(e)} [{r.x:0},{r.y:0} {r.width:0}x{r.height:0}]{(e.enabledInHierarchy ? "" : " disabled")}");
        }
        foreach (var child in e.hierarchy.Children())
        {
            Walk(child, named ? depth + 1 : depth, lines);
        }
    }
}
