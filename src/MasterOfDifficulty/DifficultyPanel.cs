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
public sealed class DifficultyPanel : IPanelController, ILoadableSingleton, IUnloadableSingleton
{
    private const string StartLocKey = "NewGameConfigurationPanel.Start";
    private const string TutorialLocKey = "Tutorial.Tutorial";
    private const string DataDirArgument = "modDataDir";
    private const string DataFolderName = "MasterOfDifficulty";
    private const long ToastMilliseconds = 3200;
    private const float TitleFooterHeight = 56;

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
            var presets = CreatePresets(out var defaultId);
            var store = new DifficultyStore(ResolveDataFolder(), ModLog.Info);
            store.Load();
            Editor = new DifficultyEditor(presets, defaultId, store);
            Build(store.UnreadableFiles);
            Instance = this;
            ModLog.Info($"Screen built: {presets.Count} presets, {Editor.Customs.Count} customs.");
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
        _crumb.text = $"Faction  {faction.DisplayName.Value}  ·  Map  {map.DisplayName}";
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

    private void Build(int unreadableFiles)
    {
        var inputs = new StockInputs(_loader, _scrollBars);
        var dialogs = new Dialogs(_panelStack, _loader, inputs, _input, ShowToast);
        dialogs.Verify();
        _help = new HelpDialogs(dialogs, inputs);
        _side = new SidePanel(Editor, inputs, dialogs, _tooltips, unreadableFiles);
        _head = new HeadPanel(Editor, inputs, dialogs, _input, _tooltips);
        _tiles = new StatTiles(_tooltips);
        _timeline = new TimelineView(inputs, _tooltips, ShowTip, ShowHelp);
        _form = new SettingsForm(Editor, inputs, _tooltips);
        _charts = new LengthCharts(_form.DroughtChartSlot, _form.BadtideChartSlot, _tooltips);

        _root = Ui.Box("MasterOfDifficultyRoot");
        _root.style.flexGrow = 1;
        _root.style.alignSelf = Align.Stretch;
        // The title screen draws its own footer (version, language) over the bottom of every menu panel; keep it clear.
        _root.style.paddingBottom = TitleFooterHeight;
        _root.style.backgroundColor = Ui.Bg;
        _root.Add(BuildHeader());
        _root.Add(BuildBody(inputs));
        _root.Add(BuildFooter(inputs));
        _root.Add(BuildToast());

        Editor.Changed += () => Refresh(strict: false);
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
        _crumb.enableRichText = false;
        _crumb.style.marginLeft = StyleKeyword.Auto;
        header.Add(_crumb);
        return header;
    }

    private VisualElement BuildBody(StockInputs inputs)
    {
        var body = Ui.Row("Body");
        // The game lays its menus out on 1920x1080 units; like the mockup, the content stops at 1400 and is centred.
        body.style.width = new StyleLength(UiLength.Percent(100));
        body.style.maxWidth = 1400;
        body.style.alignSelf = Align.Center;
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
        _tutorialToggle.RegisterValueChangedCallback(ModLog.On<ChangeEvent<bool>>("Tutorial switch",
            e => _tutorialSettings.DisableTutorial = !e.newValue));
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
        _toastHolder.style.bottom = TitleFooterHeight + 84;
        _toastHolder.style.alignItems = Align.Center;
        _toastHolder.ToggleDisplayStyle(false);

        _toast = Ui.Label("Toast", "", 14);
        _toast.enableRichText = false;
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
        _toastHide = _toastHolder.schedule.Execute(() => ModLog.Guard("Hide toast", () => _toastHolder.ToggleDisplayStyle(false))).StartingIn(ToastMilliseconds);
    }

    // Runs on every editor change (lenient: one part failing must not stop the others) and when the screen opens
    // (strict: the first failure is thrown, so the patch can fall back to the stock screen).
    private void Refresh(bool strict)
    {
        _start.SetEnabled(Editor.CanStart);
        Part(strict, "side panel", () => _side.Refresh());
        Part(strict, "head", () => _head.Refresh());
        Part(strict, "form", () => _form.Refresh());

        try
        {
            _effective = DifficultyRules.Effective(Editor.Draft);
            _stats = WeatherStats.For(_effective);
        }
        catch (Exception e)
        {
            _effective = null;
            _stats = null;
            if (strict)
            {
                throw;
            }
            ModLog.Error("Could not work out the weather: " + e);
            return;
        }
        var effective = _effective;
        var stats = _stats;
        Part(strict, "weather figures", () =>
        {
            var baseline = WeatherStats.For(DifficultyRules.Effective(Editor.Baseline.Saved));
            _tiles.Refresh(stats, baseline, Editor.Baseline.Name);
        });
        Part(strict, "timeline", () => _timeline.Refresh(stats));
        Part(strict, "length charts", () => _charts.Refresh(effective, stats));
    }

    private static void Part(bool strict, string part, Action refresh)
    {
        if (strict)
        {
            refresh();
            return;
        }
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
