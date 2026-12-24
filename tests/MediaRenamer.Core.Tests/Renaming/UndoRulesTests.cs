using MediaRenamer.Core.Renaming;

namespace MediaRenamer.Core.Tests.Renaming;

public class UndoRulesTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private static RenameJournal Journal(string id, JournalAction action, int minutes, string from, string to, EntryState state = EntryState.Done) => new()
    {
        Id = id,
        Action = action,
        CreatedAt = Noon.AddMinutes(minutes),
        State = JournalState.Done,
        Entries = [new JournalEntry { SourcePath = from, TargetPath = to, State = state }],
    };

    [Fact]
    public void A_finished_batch_can_be_undone()
    {
        var rename = Journal("r", JournalAction.Rename, 0, @"C:\dl\a.mkv", @"C:\dl\Show - S01E01.mkv");

        Assert.Null(UndoRules.WhyNot(rename, [rename]));
    }

    [Fact]
    public void A_rename_whose_files_were_then_moved_waits_for_the_move()
    {
        var rename = Journal("r", JournalAction.Rename, 0, @"C:\dl\a.mkv", @"C:\dl\Show - S01E01.mkv");
        var move = Journal("m", JournalAction.Move, 1, @"C:\dl\Show - S01E01.mkv", @"E:\TV\Show\Season 01\Show - S01E01.mkv");

        Assert.StartsWith("Undo the later move", UndoRules.WhyNot(rename, [rename, move]));
        Assert.Null(UndoRules.WhyNot(move, [rename, move]));

        move.UndoneBy = "u";
        Assert.Null(UndoRules.WhyNot(rename, [rename, move]));
    }

    [Fact]
    public void A_folder_tag_waits_for_a_later_move_into_the_folder()
    {
        var tag = Journal("t", JournalAction.TagFolder, 0, @"E:\TV\Gotham", @"E:\TV\Gotham [tmdbid-60708]");
        var move = Journal("m", JournalAction.Move, 1, @"C:\dl\Gotham - S01E05.mkv", @"E:\TV\Gotham [tmdbid-60708]\Season 01\Gotham - S01E05.mkv");

        Assert.EndsWith("it put files into this folder.", UndoRules.WhyNot(tag, [tag, move]));

        move.UndoneBy = "u";
        Assert.Null(UndoRules.WhyNot(tag, [tag, move]));
    }

    [Fact]
    public void Undos_undone_batches_and_batches_that_changed_nothing_cannot_be_undone()
    {
        var undo = Journal("u", JournalAction.Undo, 0, "b", "a");
        var undone = Journal("r", JournalAction.Rename, 0, "a", "b");
        undone.UndoneBy = "u";
        var failed = Journal("f", JournalAction.Rename, 0, "a", "b", EntryState.Failed);

        Assert.NotNull(UndoRules.WhyNot(undo, [undo]));
        Assert.Equal("Already undone.", UndoRules.WhyNot(undone, [undone]));
        Assert.NotNull(UndoRules.WhyNot(failed, [failed]));
    }
}
