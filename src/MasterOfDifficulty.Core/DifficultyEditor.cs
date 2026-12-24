using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MasterOfDifficulty.Core;

public sealed record Entry(string Id, string Name, bool IsPreset, Difficulty Saved);

public enum ImportResult { Imported, NotAnExport, NotSaved }

// Everything the screen needs to know or do: what is selected, the unsaved draft, and every command.
// The caller loads the store before creating the editor.
public sealed class DifficultyEditor
{
    private readonly IReadOnlyList<Entry> _presets;
    private readonly Entry _default;
    private readonly DifficultyStore _store;
    private readonly Texts _texts;
    private List<Entry> _customs = new();
    private string _selectedId;

    public DifficultyEditor(IReadOnlyList<Entry> presets, string defaultPresetId, DifficultyStore store, Texts texts)
    {
        _presets = presets;
        _store = store;
        _texts = texts;
        _default = presets.FirstOrDefault(p => p.Id == defaultPresetId)
            ?? throw new ArgumentException("The default preset is not among the presets: " + defaultPresetId, nameof(defaultPresetId));
        RefreshCustoms();
        _selectedId = StarredOrDefault.Id;
        Draft = Selected.Saved;
    }

    public IReadOnlyList<Entry> Presets => _presets;
    public IReadOnlyList<Entry> Customs => _customs;
    public Entry Selected => Find(_selectedId)!;
    public Entry Baseline => _default;
    public Difficulty Draft { get; private set; }
    public bool IsDirty => Draft != Selected.Saved;
    public IReadOnlyList<string> Errors => DifficultyRules.Errors(Draft, _texts);
    public bool CanSave => IsDirty && Errors.Count == 0;
    public bool CanRevert => IsDirty;
    public bool CanDelete => !Selected.IsPreset;
    public bool CanRename => !Selected.IsPreset;
    public bool CanStart => Errors.Count == 0;
    public string? StarredId => _store.StarredId;

    private Entry StarredOrDefault => (StarredId != null ? Find(StarredId) : null) ?? _default;

    public event Action? Changed;

    // Toasts and storage errors. Raised after Changed.
    public event Action<string>? Notified;

    // Discards the draft; the UI asks first when IsDirty.
    public void Select(string id)
    {
        var entry = Known(id);
        var same = entry.Id == _selectedId && !IsDirty;
        _selectedId = entry.Id;
        Draft = entry.Saved;
        if (!same)
        {
            Done(null);
        }
    }

    public void SetInput(string inputName, int value)
    {
        var input = InputCatalog.All.FirstOrDefault(i => i.Name == inputName)
            ?? throw new ArgumentException("Unknown input: " + inputName, nameof(inputName));
        var clamped = Math.Clamp(value, input.Min, input.Max);
        Edit(Draft with { Values = input.With(Draft.Values, clamped) });
    }

    public void SetSwitch(HazardSwitch s, bool on) => Edit(s switch
    {
        HazardSwitch.Drought => Draft with { DroughtsOn = on },
        HazardSwitch.Badtide => Draft with { BadtidesOn = on },
        _ => throw new ArgumentException("Not a hazard switch: " + s, nameof(s)),
    });

    public void Revert()
    {
        if (IsDirty)
        {
            Draft = Selected.Saved;
            Done(null);
        }
    }

    // Writes the draft to the selected custom. For an original, the screen calls SaveAs instead.
    public bool Save()
    {
        if (Selected.IsPreset || !CanSave)
        {
            return false;
        }
        var entry = Selected;
        var saved = Draft;
        return TryStore(() => _store.Save(new CustomDifficulty(entry.Id, entry.Name, saved)), _texts.T("Toast.Saved"));
    }

    public bool SaveAs(string name) =>
        CreateFromDraft(name, clean => _texts.T("Toast.SavedAs", clean, Selected.Name));

    public bool NewCopy(string name) =>
        CreateFromDraft(name, clean => _texts.T("Toast.Created", clean));

    // Stores the name only; unsaved value edits stay in the draft.
    public bool Rename(string name)
    {
        if (!CanRename || NameError(name, true) != null)
        {
            return false;
        }
        var clean = Names.Clean(name);
        var entry = Selected;
        if (clean == entry.Name)
        {
            return true;
        }
        return TryStore(() => _store.Save(new CustomDifficulty(entry.Id, clean, entry.Saved)), _texts.T("Toast.Renamed", clean));
    }

    public bool Delete()
    {
        if (!CanDelete)
        {
            return false;
        }
        var entry = Selected;
        if (!TryWrite("Toast.ChangeFailed", () => _store.Delete(entry.Id)))
        {
            return false;
        }
        RefreshCustoms();
        _selectedId = StarredOrDefault.Id;
        Draft = Selected.Saved;
        Done(_texts.T("Toast.Deleted", entry.Name));
        return true;
    }

    // Like Select, this discards the unsaved draft (the new entry is selected); the screen asks the player first.
    // NotAnExport for text that is not a difficulty export; NotSaved when the file could not be written (a toast says so).
    public ImportResult Import(string json)
    {
        if (!DifficultyJson.TryImport(json, _default.Saved.Values, _texts.T("Name.Imported"), out var name, out var difficulty))
        {
            return ImportResult.NotAnExport;
        }
        var unique = Names.Unique(name, AllNames());
        var custom = new CustomDifficulty(NewId(), unique, difficulty);
        return TryStore(() => _store.Save(custom), _texts.T("Toast.Imported", unique), custom.Id)
            ? ImportResult.Imported
            : ImportResult.NotSaved;
    }

    public string Export() => DifficultyJson.Export(Selected.Name, Draft);

    // The place of a custom in the list; -1 for any other id.
    public int IndexOfCustom(string id) => _customs.FindIndex(c => c.Id == id);

    public void Move(string id, int toIndex)
    {
        var before = _customs.Select(c => c.Id).ToList();
        if (!TryWrite("Toast.ChangeFailed", () => _store.Move(id, toIndex)))
        {
            return;
        }
        RefreshCustoms();
        if (!before.SequenceEqual(_customs.Select(c => c.Id)))
        {
            Done(null);
        }
    }

    public void ToggleStar(string id)
    {
        var entry = Known(id);
        var next = StarredId == id ? null : id;
        if (!TryWrite("Toast.ChangeFailed", () => _store.SetStar(next)))
        {
            return;
        }
        Done(next != null
            ? _texts.T("Toast.Starred", entry.Name)
            : _texts.T("Toast.Unstarred", _default.Name));
    }

    public string SuggestCopyName() => Names.Unique(_texts.T("Name.CopyOf", Selected.Name), AllNames());

    public string SuggestSaveAsName() => Names.Unique(_texts.T("Name.CustomOf", Selected.Name), AllNames());

    // Null when the name is fine. When renaming, the selected entry's own name is allowed.
    public string? NameError(string name, bool renaming)
    {
        var others = renaming
            ? _presets.Concat(_customs).Where(e => e.Id != _selectedId).Select(e => e.Name)
            : AllNames();
        return Names.Error(name, others, _texts);
    }

    // False while there are errors; values are then the default preset's, which must not be started.
    public bool TryGetStart(out GameModeValues values, out string? untouchedPresetId)
    {
        values = CanStart ? DifficultyRules.Effective(Draft) : _default.Saved.Values;
        untouchedPresetId = CanStart && Selected.IsPreset && !IsDirty ? Selected.Id : null;
        return CanStart;
    }

    private bool CreateFromDraft(string name, Func<string, string> toast)
    {
        if (NameError(name, false) != null)
        {
            return false;
        }
        var custom = new CustomDifficulty(NewId(), Names.Clean(name), Draft);
        var message = toast(custom.Name);
        return TryStore(() => _store.Save(custom), message, custom.Id);
    }

    // Runs a store write; a disk failure is announced and gives false.
    private bool TryWrite(string failureKey, Action write)
    {
        try
        {
            write();
            return true;
        }
        catch (Exception e) when (FileErrors.IsFileError(e))
        {
            Notified?.Invoke(_texts.T(failureKey));
            return false;
        }
    }

    // Saves a difficulty. On success refreshes, selects selectId (or keeps the selection), and announces.
    private bool TryStore(Action write, string message, string? selectId = null)
    {
        if (!TryWrite("Toast.SaveFailed", write))
        {
            return false;
        }
        RefreshCustoms();
        if (selectId != null)
        {
            _selectedId = selectId;
            Draft = Selected.Saved;
        }
        Done(message);
        return true;
    }

    private void Edit(Difficulty next)
    {
        if (next != Draft)
        {
            Draft = next;
            Done(null);
        }
    }

    private void Done(string? message)
    {
        Changed?.Invoke();
        if (message != null)
        {
            Notified?.Invoke(message);
        }
    }

    private Entry Known(string id) =>
        Find(id) ?? throw new ArgumentException("Unknown difficulty: " + id, nameof(id));

    private Entry? Find(string id) =>
        _presets.FirstOrDefault(e => e.Id == id) ?? _customs.FirstOrDefault(e => e.Id == id);

    private IEnumerable<string> AllNames() => _presets.Concat(_customs).Select(e => e.Name);

    private void RefreshCustoms() =>
        _customs = _store.Customs.Select(c => new Entry(c.Id, c.Name, false, c.Difficulty)).ToList();

    private static string NewId() => Guid.NewGuid().ToString("N");
}
