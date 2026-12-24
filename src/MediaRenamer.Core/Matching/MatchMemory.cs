using System.Text.Json;
using System.Text.Json.Serialization;

namespace MediaRenamer.Core.Matching;

/// <summary>
/// Remembers the show or movie the user picked for a title ("breaking bad" → TMDB 1396), so files with that
/// title are matched straight away next time. Saved as JSON (matches.json in the data folder).
/// </summary>
public sealed class MatchMemory
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _filePath;
    private readonly Lock _lock = new();
    private Dictionary<string, RememberedMatch>? _matches;

    public MatchMemory(string filePath)
    {
        _filePath = filePath;
    }

    /// <returns>The remembered choice for <paramref name="title"/>, or null.</returns>
    public RememberedMatch? Find(string title)
    {
        var key = TitleKey.Of(title);
        lock (_lock)
        {
            return key.Length > 0 && Load().TryGetValue(key, out var match) ? match : null;
        }
    }

    public void Remember(string title, RememberedMatch match)
    {
        var key = TitleKey.Of(title);
        if (key.Length == 0)
        {
            return;
        }

        lock (_lock)
        {
            Load()[key] = match;
            Save();
        }
    }

    public void Forget(string title)
    {
        lock (_lock)
        {
            if (Load().Remove(TitleKey.Of(title)))
            {
                Save();
            }
        }
    }

    private Dictionary<string, RememberedMatch> Load()
    {
        if (_matches is not null)
        {
            return _matches;
        }

        try
        {
            _matches = File.Exists(_filePath)
                ? JsonSerializer.Deserialize<Dictionary<string, RememberedMatch>>(File.ReadAllText(_filePath), JsonOptions)
                : null;
        }
        catch (JsonException)
        {
            // A broken file only costs the remembered choices; start again rather than fail.
            _matches = null;
        }

        return _matches ??= [];
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_filePath))!);
        var tempPath = _filePath + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(_matches, JsonOptions));
        File.Move(tempPath, _filePath, overwrite: true);
    }
}
