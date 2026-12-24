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
    // Unreadable when Load could not read the index or list the folder. The index is then never written,
    // so an index we did not read cannot be replaced; the next Load clears it if it succeeds.
    private IndexStatus _indexStatus;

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
        var paths = ListFiles();
        var read = (paths ?? new List<string>()).Select(ReadFile).ToList();
        var index = paths == null ? StoredIndex.Without(IndexStatus.Unreadable) : ReadIndex();

        _indexStatus = index.Status;
        _customs = Arrange(read.OfType<CustomDifficulty>().ToList(), index.Order);
        StarredId = index.Starred;
        UnreadableFiles = read.Count(c => c is null);
    }

    // Null, and a line in the log, when the file is not a difficulty or cannot be read.
    private CustomDifficulty? ReadFile(string path)
    {
        string problem;
        try
        {
            var json = File.ReadAllText(path, Encoding.UTF8);
            if (DifficultyJson.TryReadFile(Path.GetFileNameWithoutExtension(path), json, out var custom, out problem))
            {
                return custom;
            }
        }
        catch (Exception e) when (FileErrors.IsFileError(e))
        {
            problem = e.Message;
        }
        _log($"Skipped {Path.GetFileName(path)}: {problem}");
        return null;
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

    // Null when the folder cannot be listed. The listing is lazy, so it is fully read here, where a failure can be caught.
    private List<string>? ListFiles()
    {
        if (!Directory.Exists(_folder))
        {
            return new List<string>();
        }
        try
        {
            return Directory.EnumerateFiles(_folder).Where(IsDifficultyFile).OrderBy(p => p, StringComparer.Ordinal).ToList();
        }
        catch (Exception e) when (FileErrors.IsFileError(e))
        {
            _log($"Could not list {_folder}: {e.Message}");
            return null;
        }
    }

    private static bool IsDifficultyFile(string path) =>
        string.Equals(Path.GetExtension(path), ".json", StringComparison.OrdinalIgnoreCase)
        && !Path.GetFileName(path).StartsWith("_", StringComparison.Ordinal);

    // Listed ones first in index order, then the rest by name. Names that repeat get a number.
    private static List<CustomDifficulty> Arrange(List<CustomDifficulty> found, IReadOnlyList<string> order)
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

    private sealed record StoredIndex(IndexStatus Status, IReadOnlyList<string> Order, string? Starred)
    {
        public static StoredIndex Without(IndexStatus status) => new(status, Array.Empty<string>(), null);
    }

    private StoredIndex ReadIndex()
    {
        var path = Path.Combine(_folder, IndexFile);
        if (!File.Exists(path))
        {
            return StoredIndex.Without(IndexStatus.Missing);
        }
        try
        {
            return ParseIndex(File.ReadAllText(path, Encoding.UTF8))
                ?? NoIndex(IndexStatus.Damaged, "is not in the expected format; using name order.");
        }
        catch (JsonException e)
        {
            return NoIndex(IndexStatus.Damaged, $"could not be parsed ({e.Message}); using name order.");
        }
        catch (Exception e) when (FileErrors.IsFileError(e))
        {
            return NoIndex(IndexStatus.Unreadable, $"could not be opened ({e.Message}); leaving it alone.");
        }
    }

    private StoredIndex NoIndex(IndexStatus status, string reason)
    {
        _log($"{IndexFile} {reason}");
        return StoredIndex.Without(status);
    }

    // Null when any part is not as WriteIndex writes it: nothing of a damaged index is used.
    private static StoredIndex? ParseIndex(string text)
    {
        var root = JObject.Parse(text);
        var good = DifficultyJson.IsCurrentSchema(root["schema"])
            && root["order"] is JArray order
            && order.All(id => id.Type == JTokenType.String)
            && root["starred"] is { Type: JTokenType.String or JTokenType.Null };
        return good
            ? new StoredIndex(IndexStatus.Good, root["order"]!.Select(id => (string)id!).ToList(), (string?)root["starred"])
            : null;
    }

    private void TryWriteIndex(IReadOnlyList<CustomDifficulty> customs, string? starred, string what)
    {
        try
        {
            WriteIndex(customs, starred);
        }
        catch (Exception e) when (FileErrors.IsFileError(e))
        {
            _log($"Could not update the {what}: {e.Message}");
        }
    }

    private void WriteIndex(IReadOnlyList<CustomDifficulty> customs, string? starred)
    {
        if (_indexStatus == IndexStatus.Unreadable)
        {
            throw new IOException($"{IndexFile} was not read when the folder was loaded, so the order was not saved.");
        }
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
        if (_indexStatus == IndexStatus.Damaged)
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
            _log($"Kept the unreadable index as {Path.GetFileName(target)}.");
        }
        _indexStatus = IndexStatus.Missing;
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
            catch (Exception e) when (FileErrors.IsFileError(e))
            {
                _log($"Could not remove the temporary file {Path.GetFileName(temp)}.");
            }
            throw;
        }
    }
}
