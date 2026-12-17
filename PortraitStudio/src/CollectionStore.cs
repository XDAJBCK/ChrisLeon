using System.Security.Cryptography;
using System.Text.Json;

namespace PortraitStudio;

internal sealed record Entry(string Code, string Name, DateTimeOffset Captured, string Source,
    string Tags = "", bool Favorite = false, byte[]? Preview = null, string? ImageKey = null, byte Job = 0, byte Race = 0)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Id => Convert.ToHexString(SHA256.HashData(Convert.FromBase64String(Code)));
}

internal sealed record CollectionFile(int Version, List<Entry> Items);

internal sealed class CollectionStore
{
    private readonly string path;
    public IReadOnlyList<Entry> Items { get; private set; }
    public string BackupPath => path + ".backup.json";

    public CollectionStore(string directory)
    {
        Directory.CreateDirectory(directory);
        path = Path.Combine(directory, "collection-v1.json");
        using var guard = Lock();
        Items = ReadCurrent();
    }

    public string? PreviewFile(Entry entry) => entry.ImageKey == null ? null :
        Path.Combine(Path.GetDirectoryName(path)!, "images", entry.ImageKey + ".png");

    private string? PreviewFileByKey(string? imageKey) => imageKey == null ? null :
        Path.Combine(Path.GetDirectoryName(path)!, "images", imageKey + ".png");

    // Images are immutable. Commit each image first, then atomically replace its metadata.
    private Entry StoreImage(Entry entry)
    {
        if (entry.Preview == null) return entry;
        var key = Convert.ToHexString(SHA256.HashData(entry.Preview));
        var result = entry with { ImageKey = key, Preview = null };
        var file = PreviewFile(result)!;
        if (File.Exists(file)) return result;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(entry.Preview);
                stream.Flush(true);
            }
            File.Move(temp, file);
        }
        finally { File.Delete(temp); }
        return result;
    }

    private FileStream Lock() => new(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);

    private static List<Entry> Read(string file)
    {
        using var input = File.OpenRead(file);
        var doc = JsonSerializer.Deserialize<CollectionFile>(input);
        if (doc is not { Version: 1, Items: not null }) throw new InvalidDataException("Collection version");
        var ids = new HashSet<string>();
        foreach (var e in doc.Items)
        {
            if (e == null || e.Name == null || e.Tags == null || e.Source == null ||
                (e.ImageKey != null && (e.ImageKey.Length != 64 || !e.ImageKey.All(Uri.IsHexDigit))) ||
                PortraitPreset.FromExportedString(e.Code) == null || !ids.Add(e.Id))
                throw new InvalidDataException("Invalid collection entry");
        }
        return doc.Items;
    }

    private List<Entry> ReadCurrent()
    {
        if (File.Exists(path)) return Read(path);
        return File.Exists(path + ".previous") ? Read(path + ".previous") : [];
    }

    private static void Write(string target, IReadOnlyList<Entry> entries)
    {
        var temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(output, new CollectionFile(1, entries.ToList()));
                output.Flush(true);
            }
            if (File.Exists(target)) File.Replace(temp, target, target + ".previous");
            else File.Move(temp, target);
        }
        finally { File.Delete(temp); }
    }

    public string Folder => Path.GetDirectoryName(path)!;

    public CollectionStore CopyTo(string folder)
    {
        var full = Path.GetFullPath(folder);
        if (string.Equals(Path.TrimEndingDirectorySeparator(full), Path.TrimEndingDirectorySeparator(Folder),
            StringComparison.OrdinalIgnoreCase)) return this;
        var destination = new CollectionStore(full);
        using var sourceLock = Lock();
        var source = ReadCurrent();
        destination.Change(items =>
        {
            var existing = items.Select(x => x.Id).ToHashSet();
            foreach (var entry in source)
            {
                if (!existing.Add(entry.Id)) continue;
                var copy = PreviewFile(entry) is string image && File.Exists(image)
                    ? entry with { Preview = File.ReadAllBytes(image) }
                    : entry with { ImageKey = null };
                items.Add(destination.StoreImage(copy));
            }
            return true;
        });
        return destination;
    }

    public void Refresh()
    {
        using var guard = Lock();
        Items = ReadCurrent();
    }

    private void Change(Func<List<Entry>, bool> edit)
    {
        using var guard = Lock();
        var entries = ReadCurrent();
        if (edit(entries)) Write(path, entries);
        Items = entries;
    }

    public bool Capture(Entry entry)
    {
        if (PortraitPreset.FromExportedString(entry.Code) == null) throw new InvalidDataException("HTPS");
        var added = false;
        Change(entries =>
        {
            if (entries.Any(x => x.Id == entry.Id)) return false;
            entries.Add(StoreImage(entry));
            return added = true;
        });
        return added;
    }

    public void Edit(string id, Func<Entry, Entry> edit)
    {
        string? orphanedImagePath = null;
        Change(entries =>
        {
            var index = entries.FindIndex(x => x.Id == id);
            if (index < 0) return false;
            var oldKey = entries[index].ImageKey;
            var updated = edit(entries[index]);
            if (updated == entries[index]) return false;
            if (updated.Id != id && entries.Any(e => e.Id == updated.Id))
                throw new InvalidOperationException("Duplicate HTPS");
            entries[index] = StoreImage(updated);
            if (oldKey != null && oldKey != entries[index].ImageKey && !entries.Any(x => x.ImageKey == oldKey))
                orphanedImagePath = PreviewFileByKey(oldKey);
            return true;
        });
        if (orphanedImagePath != null && File.Exists(orphanedImagePath))
        {
            try { File.Delete(orphanedImagePath); } catch { }
        }
    }

    public void Delete(string id)
    {
        string? orphanedImagePath = null;
        Change(entries =>
        {
            var removedKeys = entries
                .Where(x => x.Id == id && x.ImageKey != null)
                .Select(x => x.ImageKey!)
                .Distinct()
                .ToList();
            if (entries.RemoveAll(x => x.Id == id) == 0) return false;
            foreach (var key in removedKeys)
            {
                if (!entries.Any(x => x.ImageKey == key))
                {
                    orphanedImagePath = PreviewFileByKey(key);
                }
            }
            return true;
        });
        if (orphanedImagePath != null && File.Exists(orphanedImagePath))
        {
            try { File.Delete(orphanedImagePath); } catch { }
        }
    }

    public void Backup()
    {
        using var guard = Lock();
        var portable = ReadCurrent().Select(e => PreviewFile(e) is string file && File.Exists(file)
            ? e with { Preview = File.ReadAllBytes(file) }
            : e with { ImageKey = null }).ToArray();
        Write(BackupPath, portable);
    }

    public void Restore()
    {
        using var guard = Lock();
        var restored = Read(BackupPath);
        foreach (var e in restored)
            if (e.ImageKey != null && (e.Preview == null ||
                Convert.ToHexString(SHA256.HashData(e.Preview)) != e.ImageKey))
                throw new InvalidDataException("Backup image checksum");
        restored = restored.Select(StoreImage).ToList();
        Write(path, restored);
        Items = restored;
    }
}
