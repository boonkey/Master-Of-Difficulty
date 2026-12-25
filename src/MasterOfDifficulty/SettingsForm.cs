using System.Collections.Generic;
using System.Linq;
using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// The 24 number boxes and the two hazard switches, in one framed box per group (mockup: form(), fieldset, cols, row, sw).
internal sealed class SettingsForm
{
    private readonly DifficultyEditor _editor;
    private readonly ITooltipRegistrar _tooltips;
    private readonly Texts _texts;
    private readonly IReadOnlyDictionary<string, NumberBox> _boxes;
    private readonly IReadOnlyDictionary<HazardSwitch, (Toggle Toggle, string LabelKey)> _switches;
    private readonly List<SettingRow> _rows = new();

    public SettingsForm(DifficultyEditor editor, StockInputs inputs, ITooltipRegistrar tooltips, Texts texts)
    {
        _editor = editor;
        _tooltips = tooltips;
        _texts = texts;
        // Each stock input can be taken once, so all of them are taken here.
        _boxes = InputCatalog.All.ToDictionary(input => input.Name, input => new NumberBox(input, inputs.Number(input.Name), editor));
        _switches = new Dictionary<HazardSwitch, (Toggle Toggle, string LabelKey)>
        {
            [HazardSwitch.Drought] = (inputs.Toggle("DroughtEnabled"), GameKeys.Droughts),
            [HazardSwitch.Badtide] = (inputs.Toggle("BadtideEnabled"), GameKeys.Badtides),
        };

        Root.style.flexDirection = FlexDirection.Column;
        Root.style.flexShrink = 0;
        foreach (var group in InputCatalog.All.GroupBy(input => input.Group))
        {
            Root.Add(BuildGroup(group.Key, group));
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
        foreach (var (hazard, (toggle, _)) in _switches)
        {
            toggle.SetValueWithoutNotify(draft.IsOn(hazard));
        }
        foreach (var row in _rows)
        {
            row.Refresh(draft, invalid);
        }
    }

    private VisualElement BuildGroup(InputGroup group, IEnumerable<InputDef> inputs)
    {
        var frame = Ui.Box("Group_" + group);
        frame.style.flexShrink = 0;
        frame.style.marginBottom = 16;
        Ui.Padding(frame, 14, 14);
        frame.style.paddingTop = 10;
        frame.style.backgroundColor = Ui.Panel;
        Ui.Border(frame, Ui.Plaque, 4, 2);
        frame.Add(BuildTitle(group));

        var columns = Ui.Row("Columns_" + group);
        foreach (var column in inputs.GroupBy(input => input.Column).OrderBy(column => column.Key))
        {
            columns.Add(BuildColumn(group, column.Key, column));
        }
        frame.Add(columns);
        return frame;
    }

    private VisualElement BuildTitle(InputGroup group)
    {
        var plaque = Ui.Box("GroupTitle_" + group);
        plaque.style.alignSelf = Align.Center;
        plaque.style.backgroundColor = Ui.Plaque;
        Ui.Padding(plaque, 5, 24);
        plaque.style.marginBottom = 8;
        plaque.Add(Ui.Label("GroupTitleText_" + group, GroupTitle(group), 16));
        return plaque;
    }

    private string GroupTitle(InputGroup group) => group switch
    {
        InputGroup.Weather => _texts.T("Group.Weather"),
        InputGroup.Population => _texts.T("Group.Population"),
        InputGroup.Resources => _texts.T("Group.Resources"),
        _ => _texts.T("Group.Other"),
    };

    private VisualElement BuildColumn(InputGroup group, int index, IEnumerable<InputDef> inputs)
    {
        var column = Ui.Box("Column_" + group + "_" + index);
        Ui.Fill(column);
        column.style.flexBasis = 0;
        if (index > 0)
        {
            column.style.marginLeft = 28;
        }
        AddRows(column, inputs);
        if (group == InputGroup.Weather)
        {
            AddChartSlot(column, index);
        }
        return column;
    }

    private void AddRows(VisualElement column, IEnumerable<InputDef> inputs)
    {
        var switches = new HashSet<HazardSwitch> { HazardSwitch.None };
        foreach (var setting in inputs.GroupBy(input => input.SettingKey))
        {
            // The switch sits directly above the first row it controls.
            var hazard = setting.First().Switch;
            if (switches.Add(hazard))
            {
                column.Add(BuildSwitchRow(hazard));
            }
            var row = new SettingRow(setting.Select(input => (input, _boxes[input.Name])).ToList(), _tooltips, _texts);
            _rows.Add(row);
            column.Add(row.Root);
        }
        // Rows have a divider underneath; the last one in a column has none.
        _rows[^1].Root.style.borderBottomWidth = 0;
    }

    // At the bottom of the column, so the two charts line up.
    private void AddChartSlot(VisualElement column, int index)
    {
        var spacer = Ui.Box("ChartSpacer_" + index);
        spacer.style.flexGrow = 1;
        column.Add(spacer);
        var slot = index == 0 ? DroughtChartSlot : BadtideChartSlot;
        slot.style.flexShrink = 0;
        column.Add(slot);
    }

    private VisualElement BuildSwitchRow(HazardSwitch hazard)
    {
        var (toggle, key) = _switches[hazard];
        toggle.RegisterValueChangedCallback(ModLog.On<ChangeEvent<bool>>("Switch changed", e => _editor.SetSwitch(hazard, e.newValue)));
        var label = Ui.Label(hazard + "SwitchLabel", _texts.Full(key), 14);
        label.style.unityFontStyleAndWeight = FontStyle.Bold;
        // As in the mockup, the words are part of the switch. Setting the value raises the same change as a click on it.
        label.RegisterCallback(ModLog.On<ClickEvent>("Click on a switch label", _ =>
        {
            if (toggle.enabledSelf)
            {
                toggle.value = !toggle.value;
            }
        }));

        var row = Ui.CenteredRow(hazard + "SwitchRow");
        row.style.paddingTop = 6;
        row.style.paddingBottom = 6;
        row.style.flexShrink = 0;
        row.Add(toggle);
        row.Add(label);
        return row;
    }
}
