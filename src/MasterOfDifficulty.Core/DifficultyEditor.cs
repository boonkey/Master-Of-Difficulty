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
    private const string SaveFailed = "Could not save. Your changes are still here.";
    private const string ChangeFailed = "Could not save the change.";

    private readonly IReadOnlyList<Entry> _presets;
    private readonly Entry _default;
    private readonly DifficultyStore _store;
    private IReadOnlyList<Entry> _customs = Array.Empty<Entry>();
    private string _selectedId;

    public DifficultyEditor(IReadOnlyList<Entry> presets, string defaultPresetId, DifficultyStore store)
    {
        _presets = presets;
        _store = store;
        _default = presets.FirstOrDefault(p => p.Id == defaultPresetId)
            ?? throw new ArgumentException("The default preset is not among the presets: " + defaultPresetId, nameof(defaultPresetId));
        RefreshCustoms();
        _selectedId = StarredId != null && Find(StarredId) != null ? StarredId : _default.Id;
        Draft = Selected.Saved;
    }

    public IReadOnlyList<Entry> Presets => _presets;
    public IReadOnlyList<Entry> Customs => _customs;
    public Entry Selected => Find(_selectedId)!;
    public Entry Baseline => _default;
    public Difficulty Draft { get; private set; }
    public bool IsDirty => Draft != Selected.Saved;
    public IReadOnlyList<string> Errors => DifficultyRules.Errors(Draft);
    public bool CanSave => IsDirty && Errors.Count == 0;
    public bool CanRevert => IsDirty;
    public bool CanDelete => !Selected.IsPreset;
    public bool CanRename => !Selected.IsPreset;
    public bool CanStart => Errors.Count == 0;
    public string? StarredId => _store.StarredId;

    public event Action? Changed;

    // Toasts and storage errors. Raised after Changed.
    public event Action<string>? Notified;

    // Discards the draft; the UI asks first when IsDirty.
    public void Select(string id)
    {
        var entry = Find(id) ?? throw new ArgumentException("Unknown difficulty: " + id, nameof(id));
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

    public void SetSwitch(HazardSwitch s, bool on)
    {
        switch (s)
        {
            case HazardSwitch.Drought:
                Edit(Draft with { DroughtsOn = on });
                break;
            case HazardSwitch.Badtide:
                Edit(Draft with { BadtidesOn = on });
                break;
            default:
                throw new ArgumentException("Not a hazard switch: " + s, nameof(s));
        }
    }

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
        return TryStore(SaveFailed, () => _store.Save(new CustomDifficulty(entry.Id, entry.Name, saved)), "Saved.");
    }

    public bool SaveAs(string name) =>
        CreateFromDraft(name, clean => $"Saved as “{clean}”. {Selected.Name} is unchanged.");

    public bool NewCopy(string name) =>
        CreateFromDraft(name, clean => $"Created “{clean}”.");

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
        return TryStore(SaveFailed, () => _store.Save(new CustomDifficulty(entry.Id, clean, entry.Saved)), $"Renamed to “{clean}”.");
    }

    public bool Delete()
    {
        if (!CanDelete)
        {
            return false;
        }
        var entry = Selected;
        try
        {
            _store.Delete(entry.Id);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Notified?.Invoke(ChangeFailed);
            return false;
        }
        RefreshCustoms();
        var next = StarredId != null ? Find(StarredId) : null;
        _selectedId = (next ?? _default).Id;
        Draft = Selected.Saved;
        Done($"Deleted “{entry.Name}”.");
        return true;
    }

    // Like Select, this discards the unsaved draft (the new entry is selected); the screen asks the player first.
    // NotAnExport for text that is not a difficulty export; NotSaved when the file could not be written (a toast says so).
    public ImportResult Import(string json)
    {
        if (!DifficultyJson.TryImport(json, _default.Saved.Values, out var name, out var difficulty))
        {
            return ImportResult.NotAnExport;
        }
        var unique = Names.Unique(name, AllNames());
        var custom = new CustomDifficulty(NewId(), unique, difficulty);
        return TryStore(SaveFailed, () => _store.Save(custom), $"Imported “{unique}”.", custom.Id)
            ? ImportResult.Imported
            : ImportResult.NotSaved;
    }

    public string Export() => DifficultyJson.Export(Selected.Name, Draft);

    public void Move(string id, int toIndex)
    {
        var before = _customs.Select(c => c.Id).ToList();
        try
        {
            _store.Move(id, toIndex);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Notified?.Invoke(ChangeFailed);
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
        var entry = Find(id) ?? throw new ArgumentException("Unknown difficulty: " + id, nameof(id));
        var next = StarredId == id ? null : id;
        try
        {
            _store.SetStar(next);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Notified?.Invoke(ChangeFailed);
            return;
        }
        Done(next != null
            ? $"“{entry.Name}” will be selected when this screen opens."
            : $"No starred difficulty: the screen opens on {_default.Name}.");
    }

    public string SuggestCopyName() => Names.Unique("Copy of " + Selected.Name, AllNames());

    public string SuggestSaveAsName() => Names.Unique(Selected.Name + " (custom)", AllNames());

    // Null when the name is fine. When renaming, the selected entry's own name is allowed.
    public string? NameError(string name, bool renaming)
    {
        var others = renaming
            ? _presets.Concat(_customs).Where(e => e.Id != _selectedId).Select(e => e.Name)
            : AllNames();
        return Names.Error(name, others);
    }

    // False while there are errors; values are then the default preset's, which must not be started.
    public bool TryGetStart(out GameModeValues values, out string? untouchedPresetId)
    {
        if (!CanStart)
        {
            values = _default.Saved.Values;
            untouchedPresetId = null;
            return false;
        }
        values = DifficultyRules.Effective(Draft);
        untouchedPresetId = Selected.IsPreset && !IsDirty ? Selected.Id : null;
        return true;
    }

    private bool CreateFromDraft(string name, Func<string, string> toast)
    {
        if (NameError(name, false) != null)
        {
            return false;
        }
        var custom = new CustomDifficulty(NewId(), Names.Clean(name), Draft);
        var message = toast(custom.Name);
        return TryStore(SaveFailed, () => _store.Save(custom), message, custom.Id);
    }

    // Runs a store write. On success refreshes, selects selectId (or keeps the selection), and announces.
    private bool TryStore(string failure, Action write, string message, string? selectId = null)
    {
        try
        {
            write();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Notified?.Invoke(failure);
            return false;
        }
        RefreshCustoms();
        if (selectId != null)
        {
            _selectedId = selectId;
            Draft = Selected.Saved;
        }
        else if (!IsDirty)
        {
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

    private Entry? Find(string id) =>
        _presets.FirstOrDefault(e => e.Id == id) ?? _customs.FirstOrDefault(e => e.Id == id);

    private IEnumerable<string> AllNames() => _presets.Concat(_customs).Select(e => e.Name);

    private void RefreshCustoms() =>
        _customs = _store.Customs.Select(c => new Entry(c.Id, c.Name, false, c.Difficulty)).ToList();

    private static string NewId() => Guid.NewGuid().ToString("N");
}
