using System;
using System.Collections.Generic;
using System.Linq;
using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The 24 number boxes and the two hazard switches, in one framed box per group (mockup: form(), fieldset, cols, row, sw).
// The boxes are the game's own fields. Typing goes to the editor at once; the box is rewritten from the editor's draft
// only while it has no focus, and once more when it loses focus.
internal sealed class SettingsForm
{
    private const string InvalidClass = "new-game-mode-panel__setting-input--invalid";
    private const float OffOpacity = 0.35f;
    private const int WideBoxWidth = 84;
    private const int NoLimitBoxWidth = 100;
    private const int UnitWidth = 28;

    private readonly DifficultyEditor _editor;
    private readonly List<Box> _boxes = new();
    private readonly List<SettingRow> _rows = new();
    private readonly Toggle _droughtSwitch;
    private readonly Toggle _badtideSwitch;

    public SettingsForm(DifficultyEditor editor, StockInputs inputs, ITooltipRegistrar tooltips)
    {
        _editor = editor;
        // Each stock input can be taken once, so all of them are taken here.
        var fields = InputCatalog.All.ToDictionary(input => input.Name, input => inputs.Number(input.Name));
        _droughtSwitch = inputs.Toggle("DroughtEnabled");
        _badtideSwitch = inputs.Toggle("BadtideEnabled");

        Root.style.flexDirection = FlexDirection.Column;
        Root.style.flexShrink = 0;
        foreach (var group in InputCatalog.All.GroupBy(input => input.Group))
        {
            Root.Add(BuildGroup(group.Key, group.ToList(), fields, tooltips));
        }
    }

    public VisualElement Root { get; } = new() { name = "SettingsForm" };

    public VisualElement DroughtChartSlot { get; } = new() { name = "DroughtChartSlot" };

    public VisualElement BadtideChartSlot { get; } = new() { name = "BadtideChartSlot" };

    // Cheap and silent: nothing here raises a change event, so it cannot call the editor back.
    public void Refresh()
    {
        var draft = _editor.Draft;
        var invalid = DifficultyRules.InvalidInputs(draft);

        foreach (var box in _boxes)
        {
            if (!box.HasFocus)
            {
                var stored = box.Def.Get(draft.Values);
                if (box.Field.value != stored)
                {
                    box.Field.SetValueWithoutNotify(stored);
                }
            }
            box.Field.EnableInClassList(InvalidClass, invalid.Contains(box.Def.Name));
        }

        _droughtSwitch.SetValueWithoutNotify(draft.DroughtsOn);
        _badtideSwitch.SetValueWithoutNotify(draft.BadtidesOn);

        foreach (var row in _rows)
        {
            var off = row.Switch == HazardSwitch.Drought ? !draft.DroughtsOn
                : row.Switch == HazardSwitch.Badtide && !draft.BadtidesOn;
            if (off == row.Off)
            {
                continue;
            }
            row.Off = off;
            row.Element.style.opacity = off ? OffOpacity : 1f;
            foreach (var field in row.Fields)
            {
                field.SetEnabled(!off);
            }
        }
    }

    private VisualElement BuildGroup(InputGroup group, List<InputDef> defs, Dictionary<string, IntegerField> fields,
        ITooltipRegistrar tooltips)
    {
        var frame = Ui.Box("Group_" + group);
        frame.style.flexShrink = 0;
        frame.style.marginBottom = 16;
        frame.style.paddingTop = 10;
        frame.style.paddingLeft = 14;
        frame.style.paddingRight = 14;
        frame.style.paddingBottom = 14;
        frame.style.backgroundColor = Ui.Panel;
        SetBorder(frame, 4, Ui.Plaque);
        SetRadius(frame, 2);

        var plaque = Ui.Box("GroupTitle_" + group);
        plaque.style.alignSelf = Align.Center;
        plaque.style.backgroundColor = Ui.Plaque;
        plaque.style.paddingTop = 5;
        plaque.style.paddingBottom = 5;
        plaque.style.paddingLeft = 24;
        plaque.style.paddingRight = 24;
        plaque.style.marginBottom = 8;
        plaque.Add(Ui.Label("GroupTitleText_" + group, group.ToString(), 16));
        frame.Add(plaque);

        var columns = Ui.Row("Columns_" + group);
        foreach (var column in defs.GroupBy(def => def.Column).OrderBy(c => c.Key))
        {
            columns.Add(BuildColumn(group, column.Key, column.ToList(), fields, tooltips));
        }
        frame.Add(columns);
        return frame;
    }

    private VisualElement BuildColumn(InputGroup group, int index, List<InputDef> defs,
        Dictionary<string, IntegerField> fields, ITooltipRegistrar tooltips)
    {
        var column = Ui.Box("Column_" + group + "_" + index);
        column.style.flexGrow = 1;
        column.style.flexShrink = 1;
        column.style.flexBasis = 0;
        if (index > 0)
        {
            column.style.marginLeft = 28;
        }

        var rows = new List<VisualElement>();
        var emitted = new HashSet<HazardSwitch>();
        foreach (var setting in defs.GroupBy(def => def.SettingKey))
        {
            var members = setting.ToList();
            var hazard = members[0].Switch;
            // The switch sits directly above the first row it controls.
            if (hazard != HazardSwitch.None && emitted.Add(hazard))
            {
                column.Add(BuildSwitchRow(hazard));
            }
            var row = BuildRow(members, fields, tooltips);
            rows.Add(row);
            column.Add(row);
        }

        // Rows have a divider underneath; the last one in a column has none.
        if (rows.Count > 0)
        {
            rows[^1].style.borderBottomWidth = 0;
        }

        if (group == InputGroup.Weather)
        {
            var spacer = Ui.Box("ChartSpacer_" + index);
            spacer.style.flexGrow = 1;
            column.Add(spacer);
            var slot = index == 0 ? DroughtChartSlot : BadtideChartSlot;
            slot.style.flexShrink = 0;
            column.Add(slot);
        }
        return column;
    }

    private VisualElement BuildSwitchRow(HazardSwitch hazard)
    {
        var toggle = hazard == HazardSwitch.Drought ? _droughtSwitch : _badtideSwitch;
        var text = hazard == HazardSwitch.Drought ? "Droughts" : "Badtides";
        var row = Ui.Row(hazard + "SwitchRow");
        row.style.alignItems = Align.Center;
        row.style.paddingTop = 6;
        row.style.paddingBottom = 6;
        row.style.flexShrink = 0;
        row.Add(toggle);
        var label = Ui.Label(hazard + "SwitchLabel", text, 14);
        label.style.unityFontStyleAndWeight = FontStyle.Bold;
        // As in the mockup, the words are part of the switch. Setting the value raises the same change as a click on it.
        label.RegisterCallback(ModLog.On<ClickEvent>("Click on a switch label", _ =>
        {
            if (toggle.enabledSelf)
            {
                toggle.value = !toggle.value;
            }
        }));
        row.Add(label);
        toggle.RegisterValueChangedCallback(ModLog.On<ChangeEvent<bool>>("Switch changed", e => _editor.SetSwitch(hazard, e.newValue)));
        return row;
    }

    // One setting: its label on the left; the box, or "min to max" boxes, and a unit on the right.
    private VisualElement BuildRow(List<InputDef> members, Dictionary<string, IntegerField> fields,
        ITooltipRegistrar tooltips)
    {
        var first = members[0];
        var row = Ui.Row("Row_" + first.SettingKey);
        row.style.alignItems = Align.Center;
        row.style.flexShrink = 0;
        row.style.paddingTop = 5;
        row.style.paddingBottom = 5;
        row.style.borderBottomWidth = 1;
        row.style.borderBottomColor = new Color(1f, 1f, 1f, 0.06f);

        var label = Ui.Label("Label_" + first.SettingKey, first.Label, 14);
        label.style.flexGrow = 1;
        label.style.flexShrink = 1;
        row.Add(label);
        if (first.Tip != null)
        {
            tooltips.Register(label, first.Tip);
        }

        var settingRow = new SettingRow(row, first.Switch);
        for (var i = 0; i < members.Count; i++)
        {
            if (i > 0)
            {
                var to = Ui.Label("To_" + first.SettingKey, "to", 12, Ui.Mute);
                to.style.marginLeft = 3;
                to.style.marginRight = 3;
                row.Add(to);
            }
            var field = fields[members[i].Name];
            var box = new Box(members[i], field);
            ConfigureField(box);
            row.Add(field);
            settingRow.Fields.Add(field);
            _boxes.Add(box);
        }

        var unit = Ui.Label("Unit_" + first.SettingKey, first.IsPercent ? "%" : "", 12, Ui.Mute);
        unit.style.width = UnitWidth;
        unit.style.marginLeft = 2;
        row.Add(unit);
        _rows.Add(settingRow);
        return row;
    }

    private void ConfigureField(Box box)
    {
        var field = box.Field;
        var def = box.Def;
        // The stock width of 50 holds three digits; a box with no upper limit must show 2147483647.
        if (def.Max == int.MaxValue)
        {
            field.style.width = NoLimitBoxWidth;
        }
        else if (def.Max > 999)
        {
            field.style.width = WideBoxWidth;
        }
        field.style.flexShrink = 0;

        // The box raises a change on every edit of its text (it is not delayed); unreadable text such as "-" or an
        // empty box keeps the previous value and raises nothing. The editor clamps what it gets.
        field.RegisterValueChangedCallback(ModLog.On<ChangeEvent<int>>("Number typed in " + def.Name, e =>
        {
            _editor.SetInput(def.Name, e.newValue);
            box.Remember(_editor);
        }));

        // Focus is tracked with events on the inner text element: IntegerField is a composite root, so the focus
        // controller reports the IntegerField itself as the focused element, never the inner element.
        box.Text.RegisterCallback(ModLog.On<FocusInEvent>("Focus in " + def.Name, _ =>
        {
            box.HasFocus = true;
            box.Remember(_editor);
        }));
        box.Text.RegisterCallback(ModLog.On<FocusOutEvent>("Focus out of " + def.Name, _ =>
        {
            box.HasFocus = false;
            // The only thing taken from the text: an emptied box means the minimum, but only if the draft is still the
            // one this box has been editing (not another difficulty, not reverted meanwhile).
            if (string.IsNullOrWhiteSpace(box.Text.text) && box.IsCurrent(_editor))
            {
                _editor.SetInput(def.Name, def.Min);
            }
            field.SetValueWithoutNotify(def.Get(_editor.Draft.Values));
        }));
    }

    private static void SetBorder(VisualElement element, float width, Color color)
    {
        element.style.borderTopWidth = width;
        element.style.borderBottomWidth = width;
        element.style.borderLeftWidth = width;
        element.style.borderRightWidth = width;
        element.style.borderTopColor = color;
        element.style.borderBottomColor = color;
        element.style.borderLeftColor = color;
        element.style.borderRightColor = color;
    }

    private static void SetRadius(VisualElement element, float radius)
    {
        element.style.borderTopLeftRadius = radius;
        element.style.borderTopRightRadius = radius;
        element.style.borderBottomLeftRadius = radius;
        element.style.borderBottomRightRadius = radius;
    }

    private sealed class Box
    {
        private string? _seenId;
        private int _seenStored;

        public Box(InputDef def, IntegerField field)
        {
            Def = def;
            Field = field;
            Text = field.Q<TextElement>()
                ?? throw new InvalidOperationException("The game's number field " + field.name + " has no text element.");
        }

        public InputDef Def { get; }
        public IntegerField Field { get; }
        public TextElement Text { get; }
        // Set by FocusIn and cleared first thing by FocusOut of the inner text element.
        public bool HasFocus { get; set; }

        // The difficulty and the stored value as this box last saw them.
        public void Remember(DifficultyEditor editor)
        {
            _seenId = editor.Selected.Id;
            _seenStored = Def.Get(editor.Draft.Values);
        }

        public bool IsCurrent(DifficultyEditor editor) =>
            _seenId == editor.Selected.Id && _seenStored == Def.Get(editor.Draft.Values);
    }

    private sealed class SettingRow
    {
        public SettingRow(VisualElement element, HazardSwitch hazard)
        {
            Element = element;
            Switch = hazard;
        }

        public VisualElement Element { get; }
        public HazardSwitch Switch { get; }
        public List<IntegerField> Fields { get; } = new();
        // Unknown until the first Refresh, so that one always applies.
        public bool? Off { get; set; }
    }
}
