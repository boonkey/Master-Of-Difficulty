using System;
using System.Collections.Generic;
using Timberborn.Common;
using Timberborn.CoreUI;
using Timberborn.FactionSystem;
using Timberborn.GameSceneLoading;
using Timberborn.Localization;
using Timberborn.MapItemsUI;
using Timberborn.NewGameConfigurationSystem;
using Timberborn.SingletonSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MoDSwapTest;

public class SwapTestPanel : IPanelController, ILoadableSingleton
{
    private const int MarkerAdults = 7;
    private const string SelectedModeClass = "new-game-mode-panel__mode--selected";

    /// The Harmony patch is static, so it finds the current main menu's panel here.
    public static SwapTestPanel? Instance { get; private set; }

    private readonly VisualElementLoader _visualElementLoader;
    private readonly GameSceneLoader _gameSceneLoader;
    private readonly PanelStack _panelStack;
    private readonly ILoc _loc;
    private readonly GameModeSpecService _gameModeSpecService;

    private readonly Dictionary<GameModeSpec, Button> _modeButtons = new();
    private readonly Label _summary = new();
    private VisualElement _root = null!;
    private GameModeSpec _selected = null!;
    private FactionSpec _faction = null!;
    private MapItem _map = null!;

    public SwapTestPanel(VisualElementLoader visualElementLoader, GameSceneLoader gameSceneLoader,
        PanelStack panelStack, ILoc loc, GameModeSpecService gameModeSpecService)
    {
        _visualElementLoader = visualElementLoader;
        _gameSceneLoader = gameSceneLoader;
        _panelStack = panelStack;
        _loc = loc;
        _gameModeSpecService = gameModeSpecService;
    }

    public void Load()
    {
        Instance = null;
        try
        {
            Build();
            Instance = this;
            Debug.Log(ModStarter.LogPrefix + $"Screen built: {_modeButtons.Count} presets, {_root.styleSheets.count} game style sheets.");
        }
        catch (Exception e)
        {
            Debug.LogError(ModStarter.LogPrefix + "Could not build the screen: " + e);
        }
    }

    /// Everything that can fail goes here, before the panel stack is touched.
    public void Prepare(FactionSpec faction, MapItem map)
    {
        if (ModStarter.ForceError)
        {
            throw new InvalidOperationException("Forced by force-error.txt.");
        }
        _faction = faction;
        _map = map;
        Select(_gameModeSpecService.GetDefaultSpec());
    }

    public VisualElement GetPanel() => _root;

    public bool OnUIConfirmed()
    {
        StartNewGame();
        return true;
    }

    public void OnUICancelled() => _panelStack.Pop(this);

    private void Build()
    {
        _root = new VisualElement { name = "MoDSwapTestRoot" };
        // The stock screen is loaded only to borrow its style sheets; none of its elements are used.
        var stockStyles = _visualElementLoader.LoadVisualElement("MainMenu/NewGameModePanel").styleSheets;
        for (var i = 0; i < stockStyles.count; i++)
        {
            _root.styleSheets.Add(stockStyles[i]);
        }
        _root.style.flexGrow = 1;
        _root.style.alignItems = Align.Center;
        _root.style.justifyContent = Justify.Center;

        var box = new VisualElement();
        box.style.alignItems = Align.Center;
        box.style.backgroundColor = new Color(0.07f, 0.16f, 0.14f, 0.97f);
        box.style.paddingTop = box.style.paddingBottom = box.style.paddingLeft = box.style.paddingRight = 30;
        _root.Add(box);

        box.Add(Text(new Label("MoD SWAP TEST"), 28));
        box.Add(Text(_summary, 18));
        box.Add(Text(new Label($"Games started here have {MarkerAdults} adults."), 14));

        var modes = new VisualElement();
        modes.style.flexDirection = FlexDirection.Row;
        modes.style.marginTop = modes.style.marginBottom = 20;
        box.Add(modes);
        foreach (var spec in _gameModeSpecService.GetSpecsOrdered())
        {
            var button = CreateButton(_loc.T(spec.DisplayNameLocKey), () => Select(spec), "new-game-mode-panel__mode");
            _modeButtons.Add(spec, button);
            modes.Add(button);
        }

        var navigation = new VisualElement();
        navigation.style.flexDirection = FlexDirection.Row;
        navigation.Add(CreateButton(_loc.T(CommonLocKeys.NavigationBackKey), OnUICancelled, "menu-button", "menu-button--medium"));
        navigation.Add(CreateButton(_loc.T("NewGameConfigurationPanel.Start"), StartNewGame, "menu-button", "menu-button--large-text"));
        box.Add(navigation);
    }

    private void Select(GameModeSpec spec)
    {
        _selected = spec;
        foreach (var (mode, button) in _modeButtons)
        {
            button.EnableInClassList(SelectedModeClass, mode == spec);
        }
        _summary.text = $"{_faction.DisplayName.Value} - {_map.DisplayName} - {_loc.T(spec.DisplayNameLocKey)}";
    }

    private void StartNewGame()
    {
        var gameMode = _selected with { StartingAdults = MarkerAdults };
        Debug.Log(ModStarter.LogPrefix + $"Starting {_selected.DisplayNameLocKey} with {gameMode.StartingAdults} adults (preset has {_selected.StartingAdults}).");
        _gameSceneLoader.StartNewGame(new NewGameConfiguration(_faction.Id, _map.MapFileReference, gameMode, string.Empty));
    }

    private Button CreateButton(string text, Action onClick, params string[] classes)
    {
        // The game's NineSliceButton type is internal, so clone its template (already initialized with click sounds).
        var button = (Button)_visualElementLoader.LoadVisualElement("MainMenu/NewGameModeButton");
        button.text = text;
        button.focusable = false;
        button.RemoveFromClassList("new-game-mode-panel__mode");
        foreach (var name in classes)
        {
            button.AddToClassList(name);
        }
        button.RegisterCallback<ClickEvent>(_ => onClick());
        return button;
    }

    private static Label Text(Label label, int size)
    {
        label.style.fontSize = size;
        label.style.color = Color.white;
        return label;
    }
}
