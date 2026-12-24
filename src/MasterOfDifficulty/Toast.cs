using Timberborn.CoreUI;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// A short message over the bottom of the screen that goes away by itself.
internal sealed class Toast
{
    private const long Milliseconds = 3200;

    private readonly Label _label;
    private IVisualElementScheduledItem? _hide;

    public Toast(float bottom)
    {
        Root = Ui.Box("ToastHolder");
        Root.pickingMode = PickingMode.Ignore;
        Ui.Pin(Root, left: 0, right: 0, bottom: bottom);
        Root.style.alignItems = Align.Center;
        Root.ToggleDisplayStyle(false);

        _label = Ui.PlainText("Toast", "", 14);
        _label.pickingMode = PickingMode.Ignore;
        _label.style.backgroundColor = Ui.Hex(0x36, 0x21, 0x21);
        _label.style.maxWidth = Ui.PercentLength(92);
        Ui.Padding(_label, 10, 16);
        Ui.Border(_label, Ui.Frame, 2);
        Root.Add(_label);
    }

    public VisualElement Root { get; }

    public void Show(string message)
    {
        _label.text = message;
        Root.ToggleDisplayStyle(true);
        _hide?.Pause();
        _hide = Root.schedule.Execute(() => ModLog.Guard("Hide toast", () => Root.ToggleDisplayStyle(false))).StartingIn(Milliseconds);
    }
}
