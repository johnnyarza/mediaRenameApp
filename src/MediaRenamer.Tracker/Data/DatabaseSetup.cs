using MediaRenamer.Core.Library;
using Microsoft.EntityFrameworkCore;

namespace MediaRenamer.Tracker.Data;

/// <summary>Brings the database up to date when the service starts.</summary>
public static class DatabaseSetup
{
    /// <summary>Applies pending migrations, then makes the library folders in the database match the settings.</summary>
    public static async Task PrepareAsync(TrackerDbContext db, TrackerOptions options, CancellationToken cancellationToken = default)
    {
        await db.Database.MigrateAsync(cancellationToken);

        var wanted = new Dictionary<LibraryKind, string?>
        {
            [LibraryKind.Tv] = options.TvFolder,
            [LibraryKind.Anime] = options.AnimeFolder,
            [LibraryKind.Movies] = options.MovieFolder,
        };

        var roots = await db.LibraryRoots.ToListAsync(cancellationToken);
        foreach (var (kind, path) in wanted)
        {
            var root = roots.FirstOrDefault(r => r.Kind == kind);
            if (string.IsNullOrWhiteSpace(path))
            {
                if (root is not null)
                {
                    db.LibraryRoots.Remove(root);
                }
            }
            else if (root is null)
            {
                db.LibraryRoots.Add(new LibraryRoot { Kind = kind, Path = path });
            }
            else
            {
                root.Path = path;
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
