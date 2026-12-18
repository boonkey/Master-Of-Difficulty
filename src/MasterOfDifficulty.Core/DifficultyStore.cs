using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MasterOfDifficulty.Core;

// A folder of customs: one <id>.json each, plus _index.json for order and star.
// Files that cannot be read are skipped and counted, and are never written to.
public sealed class DifficultyStore
{
    private const string IndexFile = "_index.json";
    private const string DamagedIndexFile = "_index.damaged.json";

    private readonly string _folder;
    private readonly Action<string> _log;
    private List<CustomDifficulty> _customs = new();
    private bool _indexDamaged;
    // The index exists but could not be read (locked, no access). It is left alone until a read works.
    private bool _indexUnreadable;

    public DifficultyStore(string folder, Action<string> log)
    {
        _folder = folder;
        _log = log;
    }

    public IReadOnlyList<CustomDifficulty> Customs => _customs;

    // Any id, also a preset's; it need not match a custom.
    public string? StarredId { get; private set; }

    public int UnreadableFiles { get; private set; }

    public void Load()
    {
        var found = new List<CustomDifficulty>();
        var unreadable = 0;
        _indexDamaged = false;
        _indexUnreadable = false;
        var order = new List<string>();
        string? starred = null;

        if (Directory.Exists(_folder) && TryList(out var files))
        {
            foreach (var path in files)
            {
                var id = Path.GetFileNameWithoutExtension(path);
                try
                {
                    var json = File.ReadAllText(path, Encoding.UTF8);
                    if (DifficultyJson.TryReadFile(id, json, out var custom, out var problem))
                    {
                        found.Add(custom);
                    }
                    else
                    {
                        unreadable++;
                        _log($"[MasterOfDifficulty] Skipped {Path.GetFileName(path)}: {problem}");
                    }
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    unreadable++;
                    _log($"[MasterOfDifficulty] Skipped {Path.GetFileName(path)}: {e.Message}");
                }
            }
            var status = ReadIndex(order, out starred);
            _indexDamaged = status == IndexStatus.Damaged;
            _indexUnreadable = status == IndexStatus.Unreadable;
        }

        _customs = Arrange(found, order);
        StarredId = starred;
        UnreadableFiles = unreadable;
    }

    public void Save(CustomDifficulty c)
    {
        CheckId(c.Id);
        var name = Names.Clean(c.Name);
        if (name.Length == 0)
        {
            throw new ArgumentException("A difficulty needs a name.", nameof(c));
        }
        c = c with { Name = name };
        var text = DifficultyJson.ToFile(c);
        var index = _customs.FindIndex(x => x.Id == c.Id);
        var path = PathOf(c.Id);
        if (index < 0 && File.Exists(path))
        {
            throw new IOException($"{c.Id}.json already exists and could not be read, so it was left alone.");
        }

        Directory.CreateDirectory(_folder);
        ReplaceFile(path, text);

        var next = new List<CustomDifficulty>(_customs);
        if (index >= 0)
        {
            next[index] = c;
            _customs = next;
            return;
        }
        next.Add(c);
        _customs = next;
        // The file is safe on disk. If only the order cannot be written, it is listed
        // after the others next time; that is not worth failing the save for.
        TryWriteIndex(_customs, StarredId, "order after saving a new difficulty");
    }

    public void Delete(string id)
    {
        CheckId(id);
        // Only difficulties this store loaded or saved may be deleted; any other file is not ours.
        if (!_customs.Any(c => c.Id == id))
        {
            return;
        }
        var path = PathOf(id);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        _customs = _customs.Where(c => c.Id != id).ToList();
        if (StarredId == id)
        {
            StarredId = null;
        }
        // The difficulty is gone either way; a stale index entry is ignored on load.
        TryWriteIndex(_customs, StarredId, "index after deleting " + id);
    }

    public void Move(string id, int toIndex)
    {
        var from = _customs.FindIndex(c => c.Id == id);
        if (from < 0)
        {
            return;
        }
        var next = new List<CustomDifficulty>(_customs);
        var moved = next[from];
        next.RemoveAt(from);
        next.Insert(Math.Max(0, Math.Min(next.Count, toIndex)), moved);
        WriteIndex(next, StarredId);
        _customs = next;
    }

    public void SetStar(string? id)
    {
        WriteIndex(_customs, id);
        StarredId = id;
    }

    // An id becomes a file name, so it must be one: no folders, no reserved characters.
    private static void CheckId(string id)
    {
        var bad = string.IsNullOrWhiteSpace(id)
            || id.StartsWith("_", StringComparison.Ordinal)
            || id.EndsWith(".", StringComparison.Ordinal)
            || id.EndsWith(" ", StringComparison.Ordinal)
            || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || id.IndexOfAny(new[] { '/', '\\', ':' }) >= 0
            || Path.GetFileName(id) != id;
        if (bad)
        {
            throw new ArgumentException("Not a plain file name: " + id, nameof(id));
        }
    }

    private string PathOf(string id) => Path.Combine(_folder, id + ".json");

    // The listing is lazy, so it is fully read here, where a failure can be caught.
    private bool TryList(out List<string> files)
    {
        try
        {
            files = Directory.EnumerateFiles(_folder)
                .Where(p => string.Equals(Path.GetExtension(p), ".json", StringComparison.OrdinalIgnoreCase)
                    && !Path.GetFileName(p).StartsWith("_", StringComparison.Ordinal))
                .OrderBy(p => p, StringComparer.Ordinal)
                .ToList();
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log($"[MasterOfDifficulty] Could not list {_folder}: {e.Message}");
            files = new List<string>();
            return false;
        }
    }

    // Listed ones first in index order, then the rest by name. Names that repeat get a number.
    private static List<CustomDifficulty> Arrange(List<CustomDifficulty> found, List<string> order)
    {
        var byId = found.ToDictionary(c => c.Id, StringComparer.Ordinal);
        var result = new List<CustomDifficulty>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var id in order)
        {
            if (byId.TryGetValue(id, out var c) && used.Add(id))
            {
                result.Add(c);
            }
        }
        result.AddRange(found
            .Where(c => !used.Contains(c.Id))
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(c => c.Id, StringComparer.Ordinal));

        var names = new List<string>();
        for (var i = 0; i < result.Count; i++)
        {
            var name = Names.Unique(result[i].Name, names);
            names.Add(name);
            if (name != result[i].Name)
            {
                result[i] = result[i] with { Name = name };
            }
        }
        return result;
    }

    private enum IndexStatus { Missing, Good, Damaged, Unreadable }

    private IndexStatus ReadIndex(List<string> order, out string? starred)
    {
        starred = null;
        var path = Path.Combine(_folder, IndexFile);
        if (!File.Exists(path))
        {
            return IndexStatus.Missing;
        }
        try
        {
            var root = JObject.Parse(File.ReadAllText(path, Encoding.UTF8));
            var parsedOrder = new List<string>();
            string? parsedStar = null;
            var good = root["schema"] is JValue { Type: JTokenType.Integer } s && Equals(s.Value, 1L);
            if (good && root["order"] is JArray arr)
            {
                foreach (var item in arr)
                {
                    if (item is JValue { Type: JTokenType.String } v)
                    {
                        parsedOrder.Add((string)v.Value!);
                    }
                    else
                    {
                        good = false;
                    }
                }
            }
            else
            {
                good = false;
            }
            var star = root["starred"];
            if (star is JValue { Type: JTokenType.String } sv)
            {
                parsedStar = (string)sv.Value!;
            }
            else if (!(star is JValue { Type: JTokenType.Null }))
            {
                good = false;
            }
            if (good)
            {
                order.AddRange(parsedOrder);
                starred = parsedStar;
                return IndexStatus.Good;
            }
            _log($"[MasterOfDifficulty] {IndexFile} is not in the expected format; using name order.");
        }
        catch (JsonException e)
        {
            _log($"[MasterOfDifficulty] {IndexFile} could not be parsed ({e.Message}); using name order.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log($"[MasterOfDifficulty] {IndexFile} could not be opened ({e.Message}); leaving it alone.");
            return IndexStatus.Unreadable;
        }
        return IndexStatus.Damaged;
    }

    private void TryWriteIndex(IReadOnlyList<CustomDifficulty> customs, string? starred, string what)
    {
        try
        {
            WriteIndex(customs, starred);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            _log($"[MasterOfDifficulty] Could not update the {what}: {e.Message}");
        }
    }

    private void WriteIndex(IReadOnlyList<CustomDifficulty> customs, string? starred)
    {
        var text = new StringWriter(System.Globalization.CultureInfo.InvariantCulture);
        using (var w = new JsonTextWriter(text) { Formatting = Formatting.Indented })
        {
            w.WriteStartObject();
            w.WritePropertyName("schema");
            w.WriteValue(DifficultyJson.Schema);
            w.WritePropertyName("order");
            w.WriteStartArray();
            foreach (var c in customs)
            {
                w.WriteValue(c.Id);
            }
            w.WriteEndArray();
            w.WritePropertyName("starred");
            w.WriteValue(starred);
            w.WriteEndObject();
        }

        Directory.CreateDirectory(_folder);
        if (_indexUnreadable)
        {
            // Never replace an index we could not read, unless a later read of it works.
            var status = ReadIndex(new List<string>(), out _);
            if (status == IndexStatus.Unreadable)
            {
                throw new IOException($"{IndexFile} cannot be read right now, so it was not changed.");
            }
            _indexUnreadable = false;
            _indexDamaged = status == IndexStatus.Damaged;
        }
        if (_indexDamaged)
        {
            KeepDamagedIndexAside();
        }
        ReplaceFile(Path.Combine(_folder, IndexFile), text.ToString());
    }

    private void KeepDamagedIndexAside()
    {
        var path = Path.Combine(_folder, IndexFile);
        if (File.Exists(path))
        {
            var target = Path.Combine(_folder, DamagedIndexFile);
            for (var n = 2; File.Exists(target); n++)
            {
                target = Path.Combine(_folder, $"_index.damaged{n}.json");
            }
            File.Move(path, target);
            _log($"[MasterOfDifficulty] Kept the unreadable index as {Path.GetFileName(target)}.");
        }
        _indexDamaged = false;
    }

    // Writes beside the target, then swaps it in, so the old file is intact until the new one is complete.
    private void ReplaceFile(string target, string text)
    {
        var temp = Path.Combine(_folder, "_tmp-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                var bytes = new UTF8Encoding(false).GetBytes(text);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
            if (File.Exists(target))
            {
                File.Replace(temp, target, null);
            }
            else
            {
                File.Move(temp, target);
            }
        }
        catch
        {
            try
            {
                File.Delete(temp);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                _log($"[MasterOfDifficulty] Could not remove the temporary file {Path.GetFileName(temp)}.");
            }
            throw;
        }
    }
}
