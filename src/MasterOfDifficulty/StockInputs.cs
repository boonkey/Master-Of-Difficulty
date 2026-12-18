using System;
using System.Collections.Generic;
using Timberborn.CoreUI;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The game's framed controls (number fields, buttons, text fields) are internal types, so they are borrowed from its
// templates. Each input exists once: handing it out removes it from the template, and asking again throws.
// VisualElementLoader has already initialized every element it returns, so nothing is initialized here.
internal sealed class StockInputs
{
    private const string PanelTemplate = "MainMenu/NewGameModePanel";
    private const string ButtonTemplate = "MainMenu/NewGameModeButton";
    private const string InputBoxTemplate = "Core/InputBox";
    private const string StockModeClass = "new-game-mode-panel__mode";

    private readonly VisualElementLoader _loader;
    private readonly ScrollBarInitializationService _scrollBars;
    private readonly HashSet<string> _handedOut = new();
    private VisualElement? _template;

    public StockInputs(VisualElementLoader loader, ScrollBarInitializationService scrollBars)
    {
        _loader = loader;
        _scrollBars = scrollBars;
    }

    public IntegerField Number(string name) => TakeFromTemplate<IntegerField>(name);

    public Toggle Toggle(string name) => TakeFromTemplate<Toggle>(name);

    // A text field in the game's frame, taken from the input box dialog template.
    public TextField Text(string name)
    {
        var box = _loader.LoadVisualElement(InputBoxTemplate);
        var field = box.Q<TextField>("Input")
            ?? throw new InvalidOperationException("The game's input box has no text field named Input.");
        field.RemoveFromHierarchy();
        field.name = name;
        return field;
    }

    // A button in the game's frame: a clone of the mode button without its mode class.
    public Button Button(string name, string text, Action onClick, params string[] classes)
    {
        var button = (Button)_loader.LoadVisualElement(ButtonTemplate);
        button.RemoveFromClassList(StockModeClass);
        button.name = name;
        button.text = text;
        button.focusable = false;
        foreach (var cssClass in classes)
        {
            button.AddToClassList(cssClass);
        }
        button.RegisterCallback(ModLog.On<ClickEvent>("Click on " + name, _ => onClick()));
        return button;
    }

    // Our own scroll view in the game's green look. The loader never saw it, so it gets the scroll bar frames here.
    public ScrollView Scroll(string name)
    {
        var scroll = new ScrollView(ScrollViewMode.Vertical) { name = name };
        scroll.AddToClassList("scroll--green-decorated");
        scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        _scrollBars.InitializeVisualElement(scroll);
        return scroll;
    }

    private T TakeFromTemplate<T>(string name) where T : VisualElement
    {
        if (!_handedOut.Add(name))
        {
            throw new InvalidOperationException("The stock input " + name + " was already handed out.");
        }
        _template ??= _loader.LoadVisualElement(PanelTemplate);
        var element = _template.Q<T>(name)
            ?? throw new InvalidOperationException("The game's difficulty template has no " + typeof(T).Name + " named " + name + ".");
        element.RemoveFromHierarchy();
        return element;
    }
}
