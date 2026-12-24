using System.Text.Json;

namespace MediaRenamer.Core.Watching;

/// <summary>
/// watch.json: the files the watcher has already handed over (by <see cref="WatchedFile.Key"/>), so none is handled
/// twice, and the folders it has started on, whose files from before that were left alone.
/// </summary>
public sealed class WatchLedger
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>A handled file whose key hasn't been seen in a watched folder for this long is forgotten.</summary>
    public static readonly TimeSpan ForgetAfter = TimeSpan.FromDays(30);

    private readonly string _filePath;
    private readonly Lock _lock = new();
    private LedgerFile? _file;

    public WatchLedger(string filePath)
    {
        _filePath = filePath;
    }

    public bool IsHandled(WatchedFile file)
    {
        lock (_lock)
        {
            return Load().Handled.ContainsKey(file.Key);
        }
    }

    public bool HasStarted(string folder)
    {
        lock (_lock)
        {
            return Load().Folders.Contains(FolderKey(folder), StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>Records files as handled: handed over, or there before the folder was watched.</summary>
    public void Record(IEnumerable<WatchedFile> files, DateTimeOffset at)
    {
        lock (_lock)
        {
            var handled = Load().Handled;
            foreach (var file in files)
            {
                handled[file.Key] = new HandledFile(file.Path, at);
            }

            Save();
        }
    }

    /// <summary>Records that the watcher has started on a folder (with its files from before recorded as handled).</summary>
    public void Start(string folder, IEnumerable<WatchedFile> before, DateTimeOffset at)
    {
        lock (_lock)
        {
            var ledger = Load();
            foreach (var file in before)
            {
                ledger.Handled[file.Key] = new HandledFile(file.Path, at);
            }

            ledger.Folders.Add(FolderKey(folder));
            Save();
        }
    }

    /// <summary>Keeps a handled file while it is still in a watched folder; forgets it a while after it left.</summary>
    public void Tidy(IEnumerable<WatchedFile> present, DateTimeOffset now)
    {
        lock (_lock)
        {
            var handled = Load().Handled;
            var changed = false;
            foreach (var file in present)
            {
                if (handled.TryGetValue(file.Key, out var entry) && now - entry.SeenAt > TimeSpan.FromDays(1))
                {
                    handled[file.Key] = entry with { SeenAt = now };
                    changed = true;
                }
            }

            foreach (var key in handled.Where(h => now - h.Value.SeenAt > ForgetAfter).Select(h => h.Key).ToList())
            {
                handled.Remove(key);
                changed = true;
            }

            if (changed)
            {
                Save();
            }
        }
    }

    private static string FolderKey(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

    private LedgerFile Load()
    {
        if (_file is not null)
        {
            return _file;
        }

        try
        {
            _file = File.Exists(_filePath)
                ? JsonSerializer.Deserialize<LedgerFile>(File.ReadAllText(_filePath), JsonOptions)
                : null;
        }
        catch (JsonException)
        {
            _file = null; // A broken file: start again; at worst a few files are brought up a second time.
        }

        return _file ??= new LedgerFile();
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_filePath))!);
        var tempPath = _filePath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(_file, JsonOptions));
        File.Move(tempPath, _filePath, overwrite: true);
    }

    /// <param name="Path">Where it was when handled (for reading the file only).</param>
    /// <param name="SeenAt">When it was handled, or last seen since, about to the day.</param>
    private sealed record HandledFile(string Path, DateTimeOffset SeenAt);

    private sealed class LedgerFile
    {
        public List<string> Folders { get; init; } = [];

        public Dictionary<string, HandledFile> Handled { get; init; } = [];
    }
}
