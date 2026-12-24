using MediaRenamer.Core.Renaming;
using MediaRenamer.Core.Tests.TestHelpers;

namespace MediaRenamer.Core.Tests.Renaming;

public class JournalStoreTests
{
    [Fact]
    public void A_saved_journal_loads_back()
    {
        using var temp = new TempDirectory();
        var store = new JournalStore(temp.Path);
        var journal = Journal("20261220-100000-aaaaaaaa", new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero), JournalState.PartlyDone);
        journal.Entries.Add(new JournalEntry
        {
            SourcePath = @"D:\tv\a.mkv",
            TargetPath = @"D:\tv\A.mkv",
            State = EntryState.Failed,
            Error = "The file is open in another program.",
        });

        store.Save(journal);
        var loaded = Assert.Single(store.LoadAll());

        Assert.Equal(journal.Id, loaded.Id);
        Assert.Equal(JournalState.PartlyDone, loaded.State);
        Assert.Equal(EntryState.Failed, loaded.Entries[0].State);
        Assert.Equal("The file is open in another program.", loaded.Entries[0].Error);
        Assert.Contains("\"PartlyDone\"", File.ReadAllText(Path.Combine(temp.Path, journal.Id + ".json")));
    }

    [Fact]
    public void A_broken_journal_file_is_left_out()
    {
        using var temp = new TempDirectory();
        var store = new JournalStore(temp.Path);
        store.Save(Journal("good", DateTimeOffset.Now, JournalState.Done));
        temp.CreateFile("broken.json", "{ not json");

        Assert.Equal("good", Assert.Single(store.LoadAll()).Id);
    }

    [Fact]
    public void A_missing_history_folder_means_no_journals()
    {
        using var temp = new TempDirectory();

        Assert.Empty(new JournalStore(Path.Combine(temp.Path, "history")).LoadAll());
    }

    [Fact]
    public void Old_finished_journals_are_deleted_and_unfinished_ones_kept()
    {
        using var temp = new TempDirectory();
        var store = new JournalStore(temp.Path);
        var now = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        store.Save(Journal("old", now.AddDays(-100), JournalState.Done));
        store.Save(Journal("old-unfinished", now.AddDays(-100), JournalState.InProgress));
        store.Save(Journal("recent", now.AddDays(-10), JournalState.Done));

        var deleted = store.DeleteOlderThan(now.AddDays(-90));

        Assert.Equal("old", Assert.Single(deleted).Id);
        Assert.Equal(new[] { "old-unfinished", "recent" }, store.LoadAll().Select(j => j.Id));
    }

    private static RenameJournal Journal(string id, DateTimeOffset createdAt, JournalState state) =>
        new() { Id = id, CreatedAt = createdAt, State = state };
}
