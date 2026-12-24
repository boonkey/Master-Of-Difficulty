using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace MasterOfDifficulty;

internal interface IElementPool
{
    void StartOver();
    void HideRest();
}

// Elements that are made once and used again: every refresh takes as many as it needs, in order, and hides the rest.
internal sealed class ElementPool<T> : IElementPool
{
    private readonly Func<int, T> _create;
    private readonly Func<T, VisualElement> _elementOf;
    private readonly List<T> _items = new();
    private int _used;

    // create gets the number of the new item, from 0.
    public ElementPool(Func<int, T> create, Func<T, VisualElement> elementOf)
    {
        _create = create;
        _elementOf = elementOf;
    }

    public void StartOver() => _used = 0;

    public T Take()
    {
        if (_used == _items.Count)
        {
            _items.Add(_create(_used));
        }
        var item = _items[_used++];
        Ui.Show(_elementOf(item), true);
        return item;
    }

    public void HideRest()
    {
        for (var index = _used; index < _items.Count; index++)
        {
            Ui.Show(_elementOf(_items[index]), false);
        }
    }
}
