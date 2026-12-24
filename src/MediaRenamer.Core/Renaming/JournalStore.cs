using System.Text.Json;
using System.Text.Json.Serialization;

namespace MediaRenamer.Core.Renaming;

/// <summary>Saves rename journals as JSON files, one per batch, in the history folder.</summary>
public sealed class JournalStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly string _directory;

    public JournalStore(string directory)
    {
        _directory = directory;
    }

    /// <summary>Writes the journal (to a temporary file first, so a crash never leaves half a journal).</summary>
    /// <exception cref="IOException">The history folder can't be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The history folder can't be written.</exception>
    public void Save(RenameJournal journal)
    {
        Directory.CreateDirectory(_directory);
        var path = PathOf(journal.Id);
        var tempPath = path + ".tmp";
        File.WriteAllText(tempPath, JsonSerializer.Serialize(journal, JsonOptions));
        File.Move(tempPath, path, overwrite: true);
    }

    /// <summary>Every journal that can be read, oldest first. Broken files are left out.</summary>
    public IReadOnlyList<RenameJournal> LoadAll()
    {
        if (!Directory.Exists(_directory))
        {
            return [];
        }

        var journals = new List<RenameJournal>();
        foreach (var file in Directory.EnumerateFiles(_directory, "*.json"))
        {
            try
            {
                if (JsonSerializer.Deserialize<RenameJournal>(File.ReadAllText(file), JsonOptions) is { } journal)
                {
                    journals.Add(journal);
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                // One unreadable journal shouldn't hide the others.
            }
        }

        return [.. journals.OrderBy(j => j.CreatedAt)];
    }

    /// <summary>Deletes journals of batches that finished before <paramref name="cutoff"/>. Unfinished ones are kept.</summary>
    /// <returns>The journals that were deleted (their backups can go too).</returns>
    public IReadOnlyList<RenameJournal> DeleteOlderThan(DateTimeOffset cutoff)
    {
        var deleted = new List<RenameJournal>();
        foreach (var journal in LoadAll().Where(j => j.State != JournalState.InProgress && j.CreatedAt < cutoff))
        {
            try
            {
                File.Delete(PathOf(journal.Id));
                deleted.Add(journal);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Try again next time.
            }
        }

        return deleted;
    }

    private string PathOf(string id) => Path.Combine(_directory, id + ".json");
}
