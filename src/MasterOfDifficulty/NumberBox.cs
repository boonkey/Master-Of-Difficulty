using System;
using MasterOfDifficulty.Core;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// One number box of the form, on the game's own field. Typing goes to the editor at once; the box is rewritten from
// the editor's draft only while it has no focus, and once more when it loses focus.
internal sealed class NumberBox
{
    private const string InvalidClass = "new-game-mode-panel__setting-input--invalid";
    private const int WideWidth = 84;
    private const int NoLimitWidth = 100;

    private readonly InputDef _input;
    private readonly DifficultyEditor _editor;
    private readonly TextElement _text;
    // Set by FocusIn and cleared first thing by FocusOut of the inner text element.
    private bool _hasFocus;
    // The difficulty and the stored value as this box last saw them.
    private (string Id, int Stored)? _seen;

    public NumberBox(InputDef input, IntegerField field, DifficultyEditor editor)
    {
        _input = input;
        _editor = editor;
        Field = field;
        _text = field.Q<TextElement>()
            ?? throw new InvalidOperationException("The game's number field " + field.name + " has no text element.");
        SetWidth();
        HandleEvents();
    }

    public IntegerField Field { get; }

    private int Stored => _input.Get(_editor.Draft.Values);

    private (string Id, int Stored) Current => (_editor.Selected.Id, Stored);

    // The stock width of 50 holds three digits; a box with no upper limit must show 2147483647.
    private void SetWidth()
    {
        Field.style.flexShrink = 0;
        if (_input.Max > 999)
        {
            Field.style.width = _input.Max == int.MaxValue ? NoLimitWidth : WideWidth;
        }
    }

    private void HandleEvents()
    {
        // The box raises a change on every edit of its text (it is not delayed); unreadable text such as "-" or an
        // empty box keeps the previous value and raises nothing. The editor clamps what it gets.
        Field.RegisterValueChangedCallback(ModLog.On<ChangeEvent<int>>("Number typed in " + _input.Name, e =>
        {
            _editor.SetInput(_input.Name, e.newValue);
            _seen = Current;
        }));
        // Focus is tracked with events on the inner text element: IntegerField is a composite root, so the focus
        // controller reports the IntegerField itself as the focused element, never the inner element.
        _text.RegisterCallback(ModLog.On<FocusInEvent>("Focus in " + _input.Name, _ =>
        {
            _hasFocus = true;
            _seen = Current;
        }));
        _text.RegisterCallback(ModLog.On<FocusOutEvent>("Focus out of " + _input.Name, _ => OnFocusOut()));
    }

    private void OnFocusOut()
    {
        _hasFocus = false;
        // The only thing taken from the text: an emptied box means the minimum, but only if the draft is still the
        // one this box has been editing (not another difficulty, not reverted meanwhile).
        if (string.IsNullOrWhiteSpace(_text.text) && _seen == Current)
        {
            _editor.SetInput(_input.Name, _input.Min);
        }
        Field.SetValueWithoutNotify(Stored);
    }

    public void Refresh(bool isInvalid)
    {
        if (!_hasFocus && Field.value != Stored)
        {
            Field.SetValueWithoutNotify(Stored);
        }
        Field.EnableInClassList(InvalidClass, isInvalid);
    }
}
