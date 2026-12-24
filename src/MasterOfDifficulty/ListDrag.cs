using System;
using System.Collections.Generic;
using MasterOfDifficulty.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

// Dragging a custom difficulty to another place in the list. The list has one row per custom, in the same order.
internal sealed class ListDrag
{
    private const float Threshold = 6;
    private const float DropLineHeight = 3;

    private readonly VisualElement _list;
    private readonly List<VisualElement> _rows;
    private readonly DifficultyEditor _editor;
    private readonly float _rowGap;
    private readonly Action _refresh;
    private readonly Action _rebuild;
    private readonly VisualElement _dropLine;

    private Press? _press;
    private bool _refreshIsDue;

    // The button went down on a row. It is a drag once the pointer has moved far enough.
    private sealed class Press
    {
        public Press(string id, PointerDownEvent e)
        {
            Id = id;
            PointerId = e.pointerId;
            Button = e.button;
            StartY = e.position.y;
        }

        public string Id { get; }
        public int PointerId { get; }
        public int Button { get; }
        public float StartY { get; }
        public bool IsDrag { get; set; }
        public int To { get; set; }
    }

    // refresh runs after a drag that put a refresh off; rebuild after a failed one, when the rows must be made anew.
    public ListDrag(VisualElement list, List<VisualElement> rows, float rowGap, DifficultyEditor editor,
        Action refresh, Action rebuild)
    {
        _list = list;
        _rows = rows;
        _rowGap = rowGap;
        _editor = editor;
        _refresh = refresh;
        _rebuild = rebuild;

        _dropLine = Ui.Box("DropLine");
        _dropLine.pickingMode = PickingMode.Ignore;
        Ui.Pin(_dropLine, left: 0, right: 0);
        _dropLine.style.height = DropLineHeight;
        _dropLine.style.backgroundColor = Ui.Gold;

        On<PointerDownEvent>("Pointer down", OnPointerDown);
        On<PointerMoveEvent>("Pointer move", OnPointerMove);
        On<PointerUpEvent>("Pointer up", e => EndIf(IsPressedBy(e.pointerId) && _press!.Button == e.button, commit: true));
        On<PointerCancelEvent>("Pointer cancel", e => EndIf(IsPressedBy(e.pointerId), commit: false));
        On<PointerCaptureOutEvent>("Pointer capture lost", e => EndIf(IsPressedBy(e.pointerId), commit: false));
    }

    // True from the end of a drag until the click that follows it has passed: that click belongs to the drag, not to
    // the row under the pointer.
    public bool SwallowsClick { get; private set; }

    // While a drag runs its rows must stay. True then, and the refresh follows when the drag has ended.
    public bool PutsOffRefresh()
    {
        var isDragging = _press is { IsDrag: true };
        _refreshIsDue |= isDragging;
        return isDragging;
    }

    // The rows are about to be replaced.
    public void Forget() => _press = null;

    // A failure in a handler ends the drag cleanly: pointer released, drop line and fade gone, rows current.
    private void On<T>(string what, Action<T> handler) where T : EventBase<T>, new() =>
        _list.RegisterCallback<T>(e =>
        {
            if (!ModLog.Guard(what, () => handler(e)))
            {
                Abort();
            }
        });

    private bool IsPressedBy(int pointerId) => _press?.PointerId == pointerId;

    private void OnPointerDown(PointerDownEvent e)
    {
        if (e.button != 0 || _press is { IsDrag: true })
        {
            return;
        }
        var index = RowIndexAt(e.target as VisualElement);
        if (index >= 0)
        {
            _press = new Press(_editor.Customs[index].Id, e);
        }
    }

    // -1 when the element is not in a row.
    private int RowIndexAt(VisualElement? element)
    {
        while (element != null && element.parent != _list)
        {
            element = element.parent;
        }
        return element == null ? -1 : _rows.IndexOf(element);
    }

    private void OnPointerMove(PointerMoveEvent e)
    {
        // The button was released outside the list before the drag had started: nothing is left to commit.
        if ((e.pressedButtons & 1) == 0)
        {
            End(commit: false);
            return;
        }
        if (_press is not { } press || !IsPressedBy(e.pointerId))
        {
            return;
        }
        if (!press.IsDrag && Mathf.Abs(e.position.y - press.StartY) >= Threshold)
        {
            Start(press);
        }
        if (press.IsDrag)
        {
            press.To = DropIndex(e.position.y);
            PlaceDropLine(press.To);
        }
    }

    private void Start(Press press)
    {
        press.IsDrag = true;
        _list.CapturePointer(press.PointerId);
        _list.Add(_dropLine);
        var index = _editor.IndexOfCustom(press.Id);
        if (index >= 0 && index < _rows.Count)
        {
            _rows[index].style.opacity = 0.55f;
        }
    }

    // The place before the first row whose middle is below the pointer; after the last row when there is none.
    private int DropIndex(float y)
    {
        for (var index = 0; index < _rows.Count; index++)
        {
            if (y < _rows[index].worldBound.center.y)
            {
                return index;
            }
        }
        return _rows.Count;
    }

    private void PlaceDropLine(int to)
    {
        if (_rows.Count == 0)
        {
            return;
        }
        _dropLine.style.top = to < _rows.Count
            ? _rows[to].layout.yMin - (_rowGap + DropLineHeight) / 2
            : _rows[^1].layout.yMax + (_rowGap - DropLineHeight) / 2;
    }

    private void EndIf(bool isOurs, bool commit)
    {
        if (isOurs)
        {
            End(commit);
        }
    }

    // Ends a drag however it ended: release, cancel, or the capture being taken away. Only a release moves anything.
    private void End(bool commit)
    {
        if (_press is not { } press)
        {
            return;
        }
        _press = null;
        if (!press.IsDrag)
        {
            return;
        }
        Release(press);
        ClearMarks();
        SwallowsClick = true;
        _list.schedule.Execute(() => ModLog.Guard("Re-enabling row clicks", () => SwallowsClick = false));
        if (commit)
        {
            Drop(press);
        }
        if (_refreshIsDue)
        {
            _refreshIsDue = false;
            _refresh();
        }
    }

    private void Drop(Press press)
    {
        var from = _editor.IndexOfCustom(press.Id);
        if (from >= 0)
        {
            // The drop place counts the dragged row itself, which leaves its old place first.
            _editor.Move(press.Id, press.To > from ? press.To - 1 : press.To);
        }
    }

    private void Abort()
    {
        var press = _press;
        _press = null;
        _refreshIsDue = false;
        SwallowsClick = false;
        ModLog.Guard("Releasing the pointer", () => Release(press));
        ModLog.Guard("Clearing the drag marks", ClearMarks);
        ModLog.Guard("Refreshing after a failed drag", _rebuild);
    }

    private void Release(Press? press)
    {
        if (press != null && _list.HasPointerCapture(press.PointerId))
        {
            _list.ReleasePointer(press.PointerId);
        }
    }

    private void ClearMarks()
    {
        _dropLine.RemoveFromHierarchy();
        foreach (var row in _rows)
        {
            row.style.opacity = 1f;
        }
    }
}
