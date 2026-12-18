using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MasterOfDifficulty.Core;
using Timberborn.CommandLine;
using Timberborn.Common;
using Timberborn.CoreUI;
using Timberborn.FactionSystem;
using Timberborn.GameSceneLoading;
using Timberborn.InputSystem;
using Timberborn.Localization;
using Timberborn.MapItemsUI;
using Timberborn.NewGameConfigurationSystem;
using Timberborn.PlatformUtilities;
using Timberborn.SingletonSystem;
using Timberborn.TooltipSystem;
using Timberborn.TutorialSettingsSystem;
using UnityEngine;
using UnityEngine.UIElements;
using UiLength = UnityEngine.UIElements.Length;

namespace MasterOfDifficulty;

// The screen that replaces the game's difficulty screen: frame, footer, Start, and the wiring of every part.
public sealed class DifficultyPanel : IPanelController, ILoadableSingleton
{
    private const string StartLocKey = "NewGameConfigurationPanel.Start";
    private const string TutorialLocKey = "Tutorial.Tutorial";
    private const string DataDirArgument = "modDataDir";
    private const string DataFolderName = "MasterOfDifficulty";
    private const long ToastMilliseconds = 3200;

    // The Harmony patch is static, so it finds the current main menu's panel here. Null means: use the stock screen.
    public static DifficultyPanel? Instance { get; private set; }

    private readonly VisualElementLoader _loader;
    private readonly GameSceneLoader _gameSceneLoader;
    private readonly PanelStack _panelStack;
    private readonly ILoc _loc;
    private readonly GameModeSpecService _specService;
    private readonly ICommandLineArguments _arguments;
    private readonly TutorialSettings _tutorialSettings;
    private readonly ITooltipRegistrar _tooltips;
    private readonly InputService _input;
    private readonly ScrollBarInitializationService _scrollBars;

    private readonly Dictionary<string, GameModeSpec> _specsById = new();

    private VisualElement _root = null!;
    private Label _crumb = null!;
    private Button _start = null!;
    private VisualElement _tutorialWrapper = null!;
    private Toggle _tutorialToggle = null!;
    private Label _toast = null!;
    private VisualElement _toastHolder = null!;
    private IVisualElementScheduledItem? _toastHide;

    private SidePanel _side = null!;
    private HeadPanel _head = null!;
    private StatTiles _tiles = null!;
    private TimelineView _timeline = null!;
    private SettingsForm _form = null!;
    private LengthCharts _charts = null!;
    private HelpDialogs _help = null!;

    private FactionSpec _faction = null!;
    private MapItem _map = null!;
    private GameModeValues? _effective;
    private WeatherStats? _stats;

    internal DifficultyEditor Editor = null!;

    public DifficultyPanel(VisualElementLoader loader, GameSceneLoader gameSceneLoader, PanelStack panelStack, ILoc loc,
        GameModeSpecService specService, ICommandLineArguments arguments, TutorialSettings tutorialSettings,
        ITooltipRegistrar tooltips, InputService input, ScrollBarInitializationService scrollBars)
    {
        _loader = loader;
        _gameSceneLoader = gameSceneLoader;
        _panelStack = panelStack;
        _loc = loc;
        _specService = specService;
        _arguments = arguments;
        _tutorialSettings = tutorialSettings;
        _tooltips = tooltips;
        _input = input;
        _scrollBars = scrollBars;
    }

    public void Load()
    {
        Instance = null;
        try
        {
            GameModeMapper.VerifyFields();
            var presets = CreatePresets();
            var store = new DifficultyStore(ResolveDataFolder(), ModLog.Info);
            store.Load();
            var defaultSpec = _specService.GetDefaultSpec();
            Editor = new DifficultyEditor(presets, defaultSpec.DisplayNameLocKey, store);
            Build();
            Instance = this;
            ModLog.Info($"Screen built: {presets.Count} presets, {Editor.Customs.Count} customs.");
        }
        catch (Exception e)
        {
            ModLog.Error("Could not build the screen, the stock screen stays: " + e);
        }
    }

    // Everything that can fail goes here, before the panel stack is touched.
    public void Prepare(FactionSpec faction, MapItem map)
    {
        if (ModStarter.ForceError)
        {
            throw new InvalidOperationException("Forced by force-error.txt.");
        }
        _faction = faction;
        _map = map;
        _crumb.text = $"Faction  {faction.DisplayName.Value}  ·  Map  {map.DisplayName}";
        _tutorialWrapper.ToggleDisplayStyle(faction.HasSpec<StartingFactionSpec>());
        _tutorialToggle.SetValueWithoutNotify(!_tutorialSettings.DisableTutorial);
        RefreshAll();
    }

    public VisualElement GetPanel() => _root;

    public bool OnUIConfirmed()
    {
        if (_head.IsRenaming)
        {
            return false;
        }
        StartNewGame();
        return true;
    }

    public void OnUICancelled() => _panelStack.Pop(this);

    private IReadOnlyList<Entry> CreatePresets()
    {
        var presets = new List<Entry>();
        foreach (var spec in _specService.GetSpecsOrdered())
        {
            var id = spec.DisplayNameLocKey;
            _specsById[id] = spec;
            presets.Add(new Entry(id, _loc.T(id), true, new Difficulty(true, true, GameModeMapper.FromSpec(spec))));
        }
        return presets;
    }

    // -modDataDir <path> on the command line wins; otherwise the folder next to the game's own user data.
    private string ResolveDataFolder()
    {
        try
        {
            if (_arguments.Has(DataDirArgument))
            {
                var folder = _arguments.GetString(DataDirArgument);
                if (!string.IsNullOrWhiteSpace(folder))
                {
                    return folder;
                }
            }
        }
        catch (Exception e)
        {
            ModLog.Error("Ignoring -" + DataDirArgument + ": " + e.Message);
        }
        return Path.Combine(UserDataFolder.Folder, DataFolderName);
    }

    private void Build()
    {
        var inputs = new StockInputs(_loader, _scrollBars);
        var dialogs = new Dialogs(_panelStack, _loader, inputs);
        _help = new HelpDialogs(dialogs);
        _side = new SidePanel(Editor, inputs, dialogs, _tooltips);
        _head = new HeadPanel(Editor, inputs, dialogs, _input);
        _tiles = new StatTiles(_tooltips);
        _timeline = new TimelineView(inputs, _tooltips, ShowTip, ShowHelp);
        _form = new SettingsForm(Editor, inputs, _tooltips);
        _charts = new LengthCharts(_form.DroughtChartSlot, _form.BadtideChartSlot, _tooltips);

        _root = Ui.Box("MasterOfDifficultyRoot");
        _root.style.flexGrow = 1;
        _root.style.alignSelf = Align.Stretch;
        _root.style.backgroundColor = Ui.Bg;
        _root.Add(BuildHeader());
        _root.Add(BuildBody(inputs));
        _root.Add(BuildFooter(inputs));
        _root.Add(BuildToast());

        Editor.Changed += RefreshAll;
        Editor.Notified += ShowToast;
    }

    private VisualElement BuildHeader()
    {
        var header = Ui.Row("Header");
        header.style.flexShrink = 0;
        header.style.alignItems = Align.Center;
        header.style.paddingTop = header.style.paddingBottom = 12;
        header.style.paddingLeft = header.style.paddingRight = 20;
        header.style.backgroundColor = Ui.Panel;
        SetBorder(header, Ui.Plaque, bottom: 4);

        var plaque = Ui.Box("HeaderPlaque");
        plaque.style.backgroundColor = Ui.Plaque;
        plaque.style.paddingTop = plaque.style.paddingBottom = 6;
        plaque.style.paddingLeft = plaque.style.paddingRight = 28;
        plaque.Add(Ui.Label("HeaderTitle", "Choose difficulty", 18));
        header.Add(plaque);

        _crumb = Ui.Label("HeaderCrumb", "", 14, Ui.Mute);
        _crumb.style.marginLeft = StyleKeyword.Auto;
        header.Add(_crumb);
        return header;
    }

    private VisualElement BuildBody(StockInputs inputs)
    {
        var body = Ui.Row("Body");
        body.style.flexGrow = 1;
        body.style.flexShrink = 1;
        body.style.minHeight = 0;
        body.style.paddingTop = body.style.paddingBottom = body.style.paddingLeft = body.style.paddingRight = 16;

        var sideColumn = Ui.Box("SideColumn");
        sideColumn.style.width = 280;
        sideColumn.style.flexShrink = 0;
        sideColumn.style.marginRight = 16;
        sideColumn.Add(_side.Root);
        body.Add(sideColumn);

        var scroll = inputs.Scroll("MainScroll");
        scroll.style.flexGrow = 1;
        scroll.style.flexShrink = 1;
        foreach (var part in new[] { _head.Root, _tiles.Root, _timeline.Root, _form.Root })
        {
            part.style.marginBottom = 16;
            scroll.Add(part);
        }
        body.Add(scroll);
        return body;
    }

    private VisualElement BuildFooter(StockInputs inputs)
    {
        var footer = Ui.Row("Footer");
        footer.style.flexShrink = 0;
        footer.style.alignItems = Align.Center;
        footer.style.paddingTop = footer.style.paddingBottom = 12;
        footer.style.paddingLeft = footer.style.paddingRight = 20;
        footer.style.backgroundColor = Ui.Panel;
        SetBorder(footer, Ui.Plaque, top: 4);

        footer.Add(inputs.Button("BackButton", _loc.T(CommonLocKeys.NavigationBackKey), OnUICancelled,
            "menu-button", "menu-button--medium"));

        var spacer = Ui.Box("FooterSpacer");
        spacer.style.flexGrow = 1;
        footer.Add(spacer);

        _tutorialWrapper = Ui.Row("TutorialWrapper");
        _tutorialWrapper.style.alignItems = Align.Center;
        _tutorialWrapper.style.marginRight = 16;
        _tutorialToggle = inputs.Toggle("TutorialToggle");
        _tutorialToggle.RegisterValueChangedCallback(e => _tutorialSettings.DisableTutorial = !e.newValue);
        _tutorialWrapper.Add(_tutorialToggle);
        _tutorialWrapper.Add(Ui.Label("TutorialLabel", _loc.T(TutorialLocKey), 14));
        footer.Add(_tutorialWrapper);

        _start = inputs.Button("StartButton", _loc.T(StartLocKey), StartNewGame, "menu-button", "menu-button--large-text");
        footer.Add(_start);
        return footer;
    }

    private VisualElement BuildToast()
    {
        _toastHolder = Ui.Box("ToastHolder");
        _toastHolder.pickingMode = PickingMode.Ignore;
        _toastHolder.style.position = Position.Absolute;
        _toastHolder.style.left = 0;
        _toastHolder.style.right = 0;
        _toastHolder.style.bottom = 84;
        _toastHolder.style.alignItems = Align.Center;
        _toastHolder.ToggleDisplayStyle(false);

        _toast = Ui.Label("Toast", "", 14);
        _toast.pickingMode = PickingMode.Ignore;
        _toast.style.backgroundColor = new Color(0x36 / 255f, 0x21 / 255f, 0x21 / 255f, 1f);
        _toast.style.maxWidth = new StyleLength(UiLength.Percent(92));
        _toast.style.paddingTop = _toast.style.paddingBottom = 10;
        _toast.style.paddingLeft = _toast.style.paddingRight = 16;
        SetBorder(_toast, Ui.Frame, top: 2, bottom: 2, left: 2, right: 2);
        _toastHolder.Add(_toast);
        return _toastHolder;
    }

    private void ShowToast(string message)
    {
        _toast.text = message;
        _toastHolder.ToggleDisplayStyle(true);
        _toastHide?.Pause();
        _toastHide = _toastHolder.schedule.Execute(() => _toastHolder.ToggleDisplayStyle(false)).StartingIn(ToastMilliseconds);
    }

    // Runs on every editor change and once when the screen opens. One part failing must not stop the others.
    private void RefreshAll()
    {
        _start.SetEnabled(Editor.CanStart);
        Safe("side panel", () => _side.Refresh());
        Safe("head", () => _head.Refresh());
        Safe("form", () => _form.Refresh());

        try
        {
            _effective = DifficultyRules.Effective(Editor.Draft);
            _stats = WeatherStats.For(_effective);
        }
        catch (Exception e)
        {
            _effective = null;
            _stats = null;
            ModLog.Error("Could not work out the weather: " + e);
            return;
        }
        var effective = _effective;
        var stats = _stats;
        Safe("weather figures", () =>
        {
            var baseline = WeatherStats.For(DifficultyRules.Effective(Editor.Baseline.Saved));
            _tiles.Refresh(stats, baseline, Editor.Baseline.Name);
        });
        Safe("timeline", () => _timeline.Refresh(stats));
        Safe("length charts", () => _charts.Refresh(effective, stats));
    }

    private static void Safe(string part, Action refresh)
    {
        try
        {
            refresh();
        }
        catch (Exception e)
        {
            ModLog.Error("Could not refresh the " + part + ": " + e);
        }
    }

    private void ShowHelp()
    {
        if (_stats != null)
        {
            _help.ShowHelp(_stats);
        }
    }

    private void ShowTip()
    {
        if (_effective != null && _stats != null)
        {
            _help.ShowTip(_effective, _stats);
        }
    }

    private void StartNewGame()
    {
        if (!Editor.TryGetStart(out var values, out var presetId))
        {
            return;
        }
        // An untouched original goes to the game as its own instance; anything else is built from the values.
        var gameMode = presetId != null && _specsById.TryGetValue(presetId, out var original)
            ? original
            : GameModeMapper.ToSpec(values);
        ModLog.Info($"Starting a new game with {Editor.Selected.Name}{(presetId == null ? " (edited or custom)" : "")}.");
        _gameSceneLoader.StartNewGame(new NewGameConfiguration(_faction.Id, _map.MapFileReference, gameMode, string.Empty));
    }

    private static void SetBorder(VisualElement e, Color color, float top = 0, float bottom = 0, float left = 0, float right = 0)
    {
        e.style.borderTopWidth = top;
        e.style.borderBottomWidth = bottom;
        e.style.borderLeftWidth = left;
        e.style.borderRightWidth = right;
        e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = color;
    }
}
