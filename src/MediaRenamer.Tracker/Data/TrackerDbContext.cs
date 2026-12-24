using Microsoft.EntityFrameworkCore;

namespace MediaRenamer.Tracker.Data;

/// <summary>The tracker database (SQLite). Changes to it go through EF Core migrations, applied when the service starts.</summary>
public sealed class TrackerDbContext(DbContextOptions<TrackerDbContext> options) : DbContext(options)
{
    public DbSet<LibraryRoot> LibraryRoots => Set<LibraryRoot>();

    public DbSet<TrackerSetting> Settings => Set<TrackerSetting>();

    public DbSet<Series> Series => Set<Series>();

    public DbSet<Season> Seasons => Set<Season>();

    public DbSet<Episode> Episodes => Set<Episode>();

    public DbSet<MediaFile> MediaFiles => Set<MediaFile>();

    public DbSet<EpisodeFile> EpisodeFiles => Set<EpisodeFile>();

    public DbSet<Movie> Movies => Set<Movie>();

    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LibraryRoot>(root =>
        {
            root.Property(r => r.Kind).HasConversion<string>();
            root.HasIndex(r => r.Kind).IsUnique();
        });
        modelBuilder.Entity<TrackerSetting>().HasKey(s => s.Key);

        modelBuilder.Entity<Series>(series =>
        {
            series.HasIndex(s => new { s.LibraryRootId, s.FolderName }).IsUnique();
            series.HasOne(s => s.LibraryRoot).WithMany().HasForeignKey(s => s.LibraryRootId).OnDelete(DeleteBehavior.Cascade);
            series.Property(s => s.Kind).HasConversion<string>();
            series.HasIndex(s => s.TmdbId);
            series.HasMany(s => s.Files).WithOne(f => f.Series).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<Season>().HasIndex(s => new { s.SeriesId, s.Number }).IsUnique();
        modelBuilder.Entity<Episode>().HasIndex(e => new { e.SeasonId, e.Number }).IsUnique();
        modelBuilder.Entity<MediaFile>().HasIndex(f => new { f.LibraryRootId, f.RelativePath }).IsUnique();
        modelBuilder.Entity<EpisodeFile>().HasKey(l => new { l.EpisodeId, l.MediaFileId });
        modelBuilder.Entity<Movie>(movie =>
        {
            movie.HasIndex(m => new { m.LibraryRootId, m.FolderName }).IsUnique();
            movie.HasOne(m => m.LibraryRoot).WithMany().HasForeignKey(m => m.LibraryRootId).OnDelete(DeleteBehavior.Cascade);
            movie.HasMany(m => m.Files).WithOne(f => f.Movie).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<Notification>(notification =>
        {
            notification.HasOne(n => n.Series).WithMany().HasForeignKey(n => n.SeriesId).OnDelete(DeleteBehavior.Cascade);
            notification.HasIndex(n => n.CreatedAt);
        });
    }
}
