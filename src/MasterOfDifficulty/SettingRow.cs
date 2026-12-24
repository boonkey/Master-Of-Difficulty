using System.Collections.Generic;
using System.Linq;
using MasterOfDifficulty.Core;
using Timberborn.TooltipSystem;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// One setting of the form: its label on the left; the box, or "min to max" boxes, and a unit on the right.
internal sealed class SettingRow
{
    private const float OffOpacity = 0.35f;
    private const int UnitWidth = 28;

    private readonly IReadOnlyList<(InputDef Input, NumberBox Box)> _boxes;
    // Unknown until the first Refresh, so that one always applies.
    private bool? _isOff;

    // boxes: the one or two inputs of the setting.
    public SettingRow(IReadOnlyList<(InputDef Input, NumberBox Box)> boxes, ITooltipRegistrar tooltips, Texts texts)
    {
        _boxes = boxes;
        var input = boxes[0].Input;
        Root = Ui.Row("Row_" + input.SettingKey);
        Root.style.alignItems = Align.Center;
        Root.style.flexShrink = 0;
        Root.style.paddingTop = 5;
        Root.style.paddingBottom = 5;
        Root.style.borderBottomWidth = 1;
        Root.style.borderBottomColor = new Color(1f, 1f, 1f, 0.06f);

        Root.Add(BuildLabel(input, tooltips, texts));
        foreach (var (_, box) in boxes)
        {
            if (box != boxes[0].Box)
            {
                Root.Add(BuildTo(input, texts));
            }
            Root.Add(box.Field);
        }
        Root.Add(BuildUnit(input));
    }

    public VisualElement Root { get; }

    private static Label BuildLabel(InputDef input, ITooltipRegistrar tooltips, Texts texts)
    {
        var label = Ui.Label("Label_" + input.SettingKey, texts.Full(input.LabelKey), 14);
        Ui.Fill(label);
        if (input.TipKey != null)
        {
            tooltips.Register(label, texts.Full(input.TipKey));
        }
        return label;
    }

    private static Label BuildTo(InputDef input, Texts texts)
    {
        var to = Ui.Label("To_" + input.SettingKey, texts.Full(GameKeys.To), 12, Ui.Mute);
        to.style.marginLeft = 3;
        to.style.marginRight = 3;
        return to;
    }

    private static Label BuildUnit(InputDef input)
    {
        var unit = Ui.Label("Unit_" + input.SettingKey, input.IsPercent ? "%" : "", 12, Ui.Mute);
        unit.style.width = UnitWidth;
        unit.style.marginLeft = 2;
        return unit;
    }

    // Cheap and silent: nothing here raises a change event, so it cannot call the editor back.
    public void Refresh(Difficulty draft, IReadOnlyCollection<string> invalid)
    {
        foreach (var (input, box) in _boxes)
        {
            box.Refresh(invalid.Contains(input.Name));
        }
        SetOff(_boxes[0].Input.Switch switch
        {
            HazardSwitch.Drought => !draft.DroughtsOn,
            HazardSwitch.Badtide => !draft.BadtidesOn,
            _ => false,
        });
    }

    private void SetOff(bool isOff)
    {
        if (isOff == _isOff)
        {
            return;
        }
        _isOff = isOff;
        Root.style.opacity = isOff ? OffOpacity : 1f;
        foreach (var (_, box) in _boxes)
        {
            box.Field.SetEnabled(!isOff);
        }
    }
}
