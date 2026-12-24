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
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The screen that replaces the game's difficulty screen: frame, footer, Start, and the wiring of every part.
public sealed class DifficultyPanel : IPanelController, ILoadableSingleton, IUnloadableSingleton
{
    private const string DataDirArgument = "modDataDir";
    private const string DataFolderName = "MasterOfDifficulty";
    private const float TitleFooterHeight = 56;

    // The Harmony patch is static, so it finds the current main menu's panel here. Null means: use the stock screen.
    public static DifficultyPanel? Instance { get; private set; }

    private readonly VisualElementLoader _loader;
    private readonly GameSceneLoader _gameSceneLoader;
    private readonly PanelStack _panelStack;
    private readonly ILoc _loc;
    private readonly ILocalizationService _localizationService;
    private readonly GameModeSpecService _specService;
    private readonly ICommandLineArguments _arguments;
    private readonly TutorialSettings _tutorialSettings;
    private readonly ITooltipRegistrar _tooltips;
    private readonly InputService _input;
    private readonly ScrollBarInitializationService _scrollBars;

    private readonly Dictionary<string, GameModeSpec> _specsById = new();

    private Texts _texts = null!;
    private WeatherTexts _weather = null!;
    private VisualElement _root = null!;
    private Label _crumb = null!;
    private Button _start = null!;
    private VisualElement _tutorialWrapper = null!;
    private Toggle _tutorialToggle = null!;
    private Toast _toast = null!;

    private SidePanel _side = null!;
    private HeadPanel _head = null!;
    private StatTiles _tiles = null!;
    private TimelineView _timeline = null!;
    private SettingsForm _form = null!;
    private LengthCharts _charts = null!;
    private HelpDialogs _help = null!;

    private FactionSpec _faction = null!;
    private MapItem _map = null!;
    // What the draft amounts to in the game. Null when it could not be worked out.
    private (GameModeValues Effective, WeatherStats Stats)? _weatherNow;

    internal DifficultyEditor Editor = null!;

    public DifficultyPanel(VisualElementLoader loader, GameSceneLoader gameSceneLoader, PanelStack panelStack, ILoc loc,
        GameModeSpecService specService, ICommandLineArguments arguments, TutorialSettings tutorialSettings,
        ITooltipRegistrar tooltips, InputService input, ScrollBarInitializationService scrollBars,
        ILocalizationService localizationService)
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
        _localizationService = localizationService;
    }

    public void Load()
    {
        Instance = null;
        try
        {
            Build();
            Instance = this;
            ModLog.Info($"Screen built: {Editor.Presets.Count} presets, {Editor.Customs.Count} customs.");
        }
        catch (Exception e)
        {
            ModLog.Error("Could not build the screen, the stock screen stays: " + e);
        }
    }

    // Only the instance that is still current clears the patch's handle; a newer menu has already replaced it.
    public void Unload()
    {
        if (ReferenceEquals(Instance, this))
        {
            Instance = null;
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
        _crumb.text = _texts.T("Header.Crumb", faction.DisplayName.Value, map.DisplayName);
        _tutorialWrapper.ToggleDisplayStyle(faction.HasSpec<StartingFactionSpec>());
        _tutorialToggle.SetValueWithoutNotify(!_tutorialSettings.DisableTutorial);
        // Strict: a failure here must reach the patch, which then opens the stock screen.
        Refresh(strict: true);
    }

    public VisualElement GetPanel() => _root;

    public bool OnUIConfirmed()
    {
        if (_head.IsRenaming)
        {
            return false;
        }
        ModLog.Guard("Start by Enter", StartNewGame);
        return true;
    }

    public void OnUICancelled() => ModLog.Guard("Back", () => _panelStack.Pop(this));

    // The id is the display name key; a repeated key (another mod's preset) gets "#2", "#3"...
    // The default is found by instance, because records compare by value.
    private IReadOnlyList<Entry> CreatePresets(out string defaultId)
    {
        var defaultSpec = _specService.GetDefaultSpec();
        defaultId = "";
        var presets = new List<Entry>();
        var seen = new Dictionary<string, int>();
        foreach (var spec in _specService.GetSpecsOrdered())
        {
            var key = spec.DisplayNameLocKey;
            seen[key] = seen.TryGetValue(key, out var count) ? count + 1 : 1;
            var id = seen[key] == 1 ? key : key + "#" + seen[key];
            _specsById[id] = spec;
            if (ReferenceEquals(spec, defaultSpec))
            {
                defaultId = id;
            }
            presets.Add(new Entry(id, _loc.T(key), true, new Difficulty(true, true, GameModeMapper.FromSpec(spec))));
        }
        return presets;
    }

    // -modDataDir <path> on the command line wins; otherwise the folder next to the game's own user data.
    private string ResolveDataFolder()
    {
        var folder = "";
        try
        {
            folder = _arguments.Has(DataDirArgument) ? _arguments.GetString(DataDirArgument) : "";
        }
        catch (Exception e)
        {
            ModLog.Error("Ignoring -" + DataDirArgument + ": " + e.Message);
        }
        return string.IsNullOrWhiteSpace(folder) ? Path.Combine(UserDataFolder.Folder, DataFolderName) : folder;
    }

    private void Build()
    {
        // Only the one-argument T: the game's versions with values cache by type and allow at most three.
        // A language change reloads the main menu, so nothing on the screen has to update live.
        _texts = new Texts(key => _loc.T(key), _localizationService.CurrentLanguage, ModLog.Error);
        _weather = new WeatherTexts(_texts);
        GameModeMapper.VerifyFields();
        var presets = CreatePresets(out var defaultId);
        var store = new DifficultyStore(ResolveDataFolder(), ModLog.Info);
        store.Load();
        Editor = new DifficultyEditor(presets, defaultId, store, _texts);

        var inputs = new StockInputs(_loader, _scrollBars);
        BuildParts(inputs, store.UnreadableFiles);
        BuildRoot(inputs);
        Editor.Changed += () => Refresh(strict: false);
        Editor.Notified += _toast.Show;
    }

    private void BuildParts(StockInputs inputs, int unreadableFiles)
    {
        _toast = new Toast(TitleFooterHeight + 84);
        var dialogs = new Dialogs(_panelStack, _loader, inputs, _input, _toast.Show, _texts);
        dialogs.Verify();
        _help = new HelpDialogs(dialogs, inputs, _texts, _weather);
        _side = new SidePanel(Editor, inputs, dialogs, _tooltips, _texts, unreadableFiles);
        _head = new HeadPanel(Editor, inputs, dialogs, _input, _tooltips, _texts);
        _tiles = new StatTiles(_tooltips, _texts, _weather);
        _timeline = new TimelineView(inputs, _tooltips, _texts, _weather, ShowTip, ShowHelp);
        _form = new SettingsForm(Editor, inputs, _tooltips, _texts);
        _charts = new LengthCharts(_form.DroughtChartSlot, _form.BadtideChartSlot, _tooltips, _weather);
    }

    private void BuildRoot(StockInputs inputs)
    {
        _root = Ui.Box("MasterOfDifficultyRoot");
        _root.style.flexGrow = 1;
        _root.style.alignSelf = Align.Stretch;
        // The title screen draws its own footer (version, language) over the bottom of every menu panel; keep it clear.
        _root.style.paddingBottom = TitleFooterHeight;
        _root.style.backgroundColor = Ui.Bg;
        _root.Add(BuildHeader());
        _root.Add(BuildBody(inputs));
        _root.Add(BuildFooter(inputs));
        _root.Add(_toast.Root);
    }

    // The header and the footer: a full-width bar.
    private static VisualElement Bar(string name)
    {
        var bar = Ui.CenteredRow(name);
        bar.style.flexShrink = 0;
        Ui.Padding(bar, 12, 20);
        bar.style.backgroundColor = Ui.Panel;
        return bar;
    }

    private VisualElement BuildHeader()
    {
        var header = Bar("Header");
        header.style.borderBottomWidth = 4;
        header.style.borderBottomColor = Ui.Plaque;

        var plaque = Ui.Box("HeaderPlaque");
        plaque.style.backgroundColor = Ui.Plaque;
        Ui.Padding(plaque, 6, 28);
        plaque.Add(Ui.Label("HeaderTitle", _texts.T("Header.Title"), 18));
        header.Add(plaque);

        _crumb = Ui.PlainText("HeaderCrumb", "", 14, Ui.Mute);
        _crumb.style.marginLeft = StyleKeyword.Auto;
        header.Add(_crumb);
        return header;
    }

    private VisualElement BuildBody(StockInputs inputs)
    {
        var body = Ui.Row("Body");
        // The game lays its menus out on 1920x1080 units; like the mockup, the content stops at 1400 and is centred.
        body.style.width = Ui.PercentLength(100);
        body.style.maxWidth = 1400;
        body.style.alignSelf = Align.Center;
        Ui.Fill(body);
        body.style.minHeight = 0;
        Ui.Padding(body, 16, 16);
        body.Add(BuildSideColumn());
        body.Add(BuildMain(inputs));
        return body;
    }

    private VisualElement BuildSideColumn()
    {
        var column = Ui.Box("SideColumn");
        column.style.width = 280;
        column.style.flexShrink = 0;
        column.style.marginRight = 16;
        column.Add(_side.Root);
        return column;
    }

    private VisualElement BuildMain(StockInputs inputs)
    {
        var scroll = inputs.Scroll("MainScroll");
        Ui.Fill(scroll);
        foreach (var part in new[] { _head.Root, _tiles.Root, _timeline.Root, _form.Root })
        {
            part.style.marginBottom = 16;
            scroll.Add(part);
        }
        return scroll;
    }

    private VisualElement BuildFooter(StockInputs inputs)
    {
        var footer = Bar("Footer");
        footer.style.borderTopWidth = 4;
        footer.style.borderTopColor = Ui.Plaque;
        footer.Add(inputs.Button("BackButton", _loc.T(CommonLocKeys.NavigationBackKey), OnUICancelled,
            "menu-button", "menu-button--medium"));

        var spacer = Ui.Box("FooterSpacer");
        spacer.style.flexGrow = 1;
        footer.Add(spacer);
        footer.Add(BuildTutorialSwitch(inputs));

        _start = inputs.Button("StartButton", _texts.Full(GameKeys.Start), StartNewGame, "menu-button", "menu-button--large-text");
        footer.Add(_start);
        return footer;
    }

    private VisualElement BuildTutorialSwitch(StockInputs inputs)
    {
        _tutorialWrapper = Ui.CenteredRow("TutorialWrapper");
        _tutorialWrapper.style.marginRight = 16;
        _tutorialToggle = inputs.Toggle("TutorialToggle");
        _tutorialToggle.RegisterValueChangedCallback(ModLog.On<ChangeEvent<bool>>("Tutorial switch",
            e => _tutorialSettings.DisableTutorial = !e.newValue));
        _tutorialWrapper.Add(_tutorialToggle);
        _tutorialWrapper.Add(Ui.Label("TutorialLabel", _texts.Full(GameKeys.Tutorial), 14));
        return _tutorialWrapper;
    }

    // Runs on every editor change (lenient: one part failing must not stop the others) and when the screen opens
    // (strict: the first failure is thrown, so the patch can fall back to the stock screen).
    private void Refresh(bool strict)
    {
        _start.SetEnabled(Editor.CanStart);
        Part(strict, "side panel", _side.Refresh);
        Part(strict, "head", _head.Refresh);
        Part(strict, "form", _form.Refresh);
        UpdateWeather(strict);
        if (_weatherNow is var (effective, stats))
        {
            Part(strict, "weather figures", () => _tiles.Refresh(stats, BaselineStats(), Editor.Baseline.Name));
            Part(strict, "timeline", () => _timeline.Refresh(stats));
            Part(strict, "length charts", () => _charts.Refresh(effective, stats));
        }
    }

    // Leaves no weather when it cannot be worked out.
    private void UpdateWeather(bool strict)
    {
        _weatherNow = null;
        try
        {
            var effective = DifficultyRules.Effective(Editor.Draft);
            _weatherNow = (effective, WeatherStats.For(effective));
        }
        catch (Exception e) when (!strict)
        {
            ModLog.Error("Could not work out the weather: " + e);
        }
    }

    private WeatherStats BaselineStats() => WeatherStats.For(DifficultyRules.Effective(Editor.Baseline.Saved));

    private static void Part(bool strict, string part, Action refresh)
    {
        try
        {
            refresh();
        }
        catch (Exception e) when (!strict)
        {
            ModLog.Error("Could not refresh the " + part + ": " + e);
        }
    }

    private void ShowHelp()
    {
        if (_weatherNow is { } now)
        {
            _help.ShowHelp(now.Stats);
        }
    }

    private void ShowTip()
    {
        if (_weatherNow is { } now)
        {
            _help.ShowTip(now.Effective, now.Stats);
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
}
