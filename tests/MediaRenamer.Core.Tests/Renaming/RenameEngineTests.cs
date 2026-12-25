using MediaRenamer.Core.Library;
using MediaRenamer.Core.Music;
using MediaRenamer.Core.Planning;
using MediaRenamer.Core.Renaming;
using MediaRenamer.Core.Tests.TestHelpers;

namespace MediaRenamer.Core.Tests.Renaming;

public sealed class RenameEngineTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly JournalStore _store;
    private readonly RenameEngine _engine;

    public RenameEngineTests()
    {
        _store = new JournalStore(Path.Combine(_temp.Path, "history"));
        _engine = new RenameEngine(_store);
    }

    public void Dispose() => _temp.Dispose();

    private string Tv(string name) => Path.Combine(_temp.Path, "tv", name);

    private string Create(string name, string content = "") => _temp.CreateFile(Path.Combine("tv", name), content);

    private string[] FilesInTv() =>
        [.. Directory.GetFiles(Path.Combine(_temp.Path, "tv")).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)];

    private sealed class FakeTagWriter : IMusicTagWriter
    {
        public List<(string Path, TagEdit Edit)> Written { get; } = [];

        public bool Fails { get; set; }

        public void Write(string path, TagEdit edit)
        {
            if (Fails)
            {
                throw new IOException("The file is open in another program.");
            }

            Written.Add((path, edit));
        }
    }

    private static readonly TagEdit Tags = new(new Dictionary<TagField, string?> { [TagField.Title] = "Airbag", [TagField.Track] = "1" });
    private static readonly TagEdit TagsBefore = new(new Dictionary<TagField, string?> { [TagField.Title] = null, [TagField.Track] = null });

    [Fact]
    public void A_show_folder_gets_its_tag_whole_and_undo_gives_it_its_old_name_back()
    {
        Create(Path.Combine("Gotham", "Season 01", "Gotham - S01E01 - Pilot.mkv"));

        var journal = _engine.Start([new RenameJob(new PlannedRename(Tv("Gotham"), Tv("Gotham [tmdbid-60708]")))], JournalAction.TagFolder);

        Assert.Equal(JournalState.Done, journal.State);
        Assert.True(File.Exists(Tv(Path.Combine("Gotham [tmdbid-60708]", "Season 01", "Gotham - S01E01 - Pilot.mkv"))));
        Assert.False(Directory.Exists(Tv("Gotham")));

        _engine.Undo(journal);

        Assert.True(File.Exists(Tv(Path.Combine("Gotham", "Season 01", "Gotham - S01E01 - Pilot.mkv"))));
        Assert.False(Directory.Exists(Tv("Gotham [tmdbid-60708]")));
    }

    [Fact]
    public void A_folder_tag_never_goes_over_a_folder_already_called_that()
    {
        Create(Path.Combine("Gotham", "a.mkv"));
        Create(Path.Combine("Gotham [tmdbid-60708]", "b.mkv"));

        var journal = _engine.Start([new RenameJob(new PlannedRename(Tv("Gotham"), Tv("Gotham [tmdbid-60708]")))], JournalAction.TagFolder);

        Assert.Equal(EntryState.Failed, Assert.Single(journal.Entries).State);
        Assert.True(File.Exists(Tv(Path.Combine("Gotham", "a.mkv"))));
        Assert.True(File.Exists(Tv(Path.Combine("Gotham [tmdbid-60708]", "b.mkv"))));
    }

    [Fact]
    public void Music_tags_are_written_after_the_rename_and_undo_writes_the_old_ones_back()
    {
        var tags = new FakeTagWriter();
        var engine = new RenameEngine(_store, tags: tags);
        var source = Create("01.mp3");

        var journal = engine.Start([new RenameJob(new PlannedRename(source, Tv("01 - Airbag.mp3")), [], Tags: Tags, TagsBefore: TagsBefore)]);

        var (path, edit) = Assert.Single(tags.Written);
        Assert.Equal((Tv("01 - Airbag.mp3"), Tags), (path, edit));
        var saved = Assert.Single(_store.LoadAll()).Entries[0];
        Assert.True(saved.TagsWritten);
        Assert.Equal("Airbag", saved.Tags?.Values[TagField.Title]); // Kept in History's file.
        Assert.Null(saved.TagsBefore?.Values[TagField.Title]);

        engine.Undo(journal);

        Assert.Equal(2, tags.Written.Count);
        Assert.Equal(source, tags.Written[1].Path);
        Assert.Null(tags.Written[1].Edit.Values[TagField.Title]);
        Assert.True(File.Exists(source));
    }

    [Fact]
    public void A_file_that_already_has_its_name_gets_only_its_tags()
    {
        var tags = new FakeTagWriter();
        var source = Create("01 - Airbag.mp3");

        var journal = new RenameEngine(_store, tags: tags).Start([new RenameJob(new PlannedRename(source, source), [], Tags: Tags, TagsBefore: TagsBefore)]);

        Assert.Equal(EntryState.Done, journal.Entries[0].State);
        Assert.Equal(source, Assert.Single(tags.Written).Path);
    }

    [Fact]
    public void Tags_that_cannot_be_written_leave_the_file_renamed_and_are_tried_again_on_a_retry()
    {
        var tags = new FakeTagWriter { Fails = true };
        var engine = new RenameEngine(_store, tags: tags);

        var journal = engine.Start([new RenameJob(new PlannedRename(Create("01.mp3"), Tv("01 - Airbag.mp3")), [], Tags: Tags, TagsBefore: TagsBefore)]);

        var entry = journal.Entries[0];
        Assert.Equal((EntryState.Done, false, "The file is open in another program."), (entry.State, entry.TagsWritten, entry.TagError));
        Assert.True(File.Exists(Tv("01 - Airbag.mp3")));

        tags.Fails = false;
        engine.Run(journal);

        Assert.Equal((true, null), (entry.TagsWritten, entry.TagError));
        Assert.Single(tags.Written);
    }

    [Fact]
    public void Undo_leaves_the_tags_alone_when_they_were_never_written()
    {
        var tags = new FakeTagWriter { Fails = true };
        var engine = new RenameEngine(_store, tags: tags);
        var journal = engine.Start([new RenameJob(new PlannedRename(Create("01.mp3"), Tv("01 - Airbag.mp3")), [], Tags: Tags, TagsBefore: TagsBefore)]);
        tags.Fails = false;

        engine.Undo(journal);

        Assert.Empty(tags.Written);
    }

    [Fact]
    public void Keeps_the_source_folders_left_in_the_journal_and_updates_them_on_a_retry()
    {
        var source = Create("show.s01e01.mkv");
        var journal = _engine.Start([new RenameJob(new PlannedRename(source, Tv("Show - S01E01.mkv")))], JournalAction.Move);
        var seeding = Path.Combine(_temp.Path, "Torrents", "Show.S01");
        var sample = Path.Combine(_temp.Path, "Torrents", "Show.S01.Extras");

        _engine.RecordFoldersLeft(
            journal,
            [seeding, sample],
            new FolderCleanup([], [new LeftFolder(seeding, LeftFolderReason.InUse), new LeftFolder(sample, LeftFolderReason.StillHasFiles, 1, ["sample.mkv"])]));

        var saved = Assert.Single(_store.LoadAll());
        Assert.Equal(
            [(seeding, LeftFolderReason.InUse, true), (sample, LeftFolderReason.StillHasFiles, false)],
            saved.FoldersLeft.Select(f => (f.Folder, f.Reason, f.IsProblem)));
        Assert.Equal(["sample.mkv"], saved.FoldersLeft[1].Examples!);

        // "Try again" after the torrent was removed: the folder went, the other line stays.
        _engine.RecordFoldersLeft(saved, [seeding], new FolderCleanup([seeding], []));

        Assert.Equal([sample], Assert.Single(_store.LoadAll()).FoldersLeft.Select(f => f.Folder));
    }

    [Fact]
    public void A_folder_that_came_back_is_a_warning_until_it_is_gone()
    {
        var source = Create("show.s01e01.mkv");
        var journal = _engine.Start([new RenameJob(new PlannedRename(source, Tv("Show - S01E01.mkv")))], JournalAction.Move);
        var back = Path.Combine(_temp.Path, "Torrents", "Show.S01");
        Directory.CreateDirectory(back);
        var kept = new LeftFolder(back, LeftFolderReason.StillHasFiles, 1, ["poster.svg"]);

        _engine.RecordFoldersLeft(journal, [back], new FolderCleanup([], [kept]), cameBack: true);
        Assert.True(Assert.Single(journal.FoldersLeft).IsProblem);

        // Try again keeps it again: still marked.
        _engine.RecordFoldersLeft(journal, [back], new FolderCleanup([], [kept]));
        Assert.True(Assert.Single(journal.FoldersLeft).CameBack);
        Assert.False(_engine.ForgetFoldersGone(journal));

        // Deleted in Explorer: the line goes.
        Directory.Delete(back);
        Assert.True(_engine.ForgetFoldersGone(journal));
        Assert.Empty(Assert.Single(_store.LoadAll()).FoldersLeft);
    }

    [Fact]
    public void A_folder_left_on_a_share_that_cannot_be_reached_is_not_forgotten()
    {
        var source = Create("show.s01e01.mkv");
        var journal = _engine.Start([new RenameJob(new PlannedRename(source, Tv("Show - S01E01.mkv")))], JournalAction.Move);
        var offline = Path.Combine(_temp.Path, "Offline", "Torrents", "Show.S01");

        _engine.RecordFoldersLeft(journal, [offline], new FolderCleanup([], [new LeftFolder(offline, LeftFolderReason.Unreachable)]));

        Assert.False(_engine.ForgetFoldersGone(journal));
        Assert.Single(journal.FoldersLeft);
    }

    [Fact]
    public void A_move_keeps_the_folders_it_created_parents_first()
    {
        var source = Create("show.s01e01.mkv");
        var other = Create("show.s01e02.mkv");
        var show = Path.Combine(_temp.Path, "lib", "Show (2020) [tmdbid-1]");
        Directory.CreateDirectory(Path.Combine(_temp.Path, "lib"));

        var journal = _engine.Start(
            [
                new RenameJob(new PlannedRename(source, Path.Combine(show, "Season 01", "Show - S01E01.mkv"))),
                new RenameJob(new PlannedRename(other, Path.Combine(show, "Season 01", "Show - S01E02.mkv"))),
            ],
            JournalAction.Move);

        Assert.Equal([show, Path.Combine(show, "Season 01")], journal.CreatedFolders);
        Assert.Equal(journal.CreatedFolders, _store.LoadAll().Single(j => j.Id == journal.Id).CreatedFolders);
    }

    [Fact]
    public void Takes_an_already_named_file_along_without_touching_it_and_renames_its_subtitle()
    {
        var video = Create("Show - S01E01 - Pilot.mkv", "video");
        var subtitle = Create("show.s01e01.en.srt", "subs");
        var before = File.GetLastWriteTimeUtc(video);

        var journal = _engine.Start(
            [new RenameJob(new PlannedRename(video, video), [new PlannedRename(subtitle, Tv("Show - S01E01 - Pilot.en.srt"))])]);

        Assert.Equal(JournalState.Done, journal.State);
        Assert.All(journal.Entries, e => Assert.Equal(EntryState.Done, e.State));
        Assert.True(journal.Entries.Single(e => !e.IsSidecar).IsUnchanged);
        Assert.Equal(new[] { "Show - S01E01 - Pilot.en.srt", "Show - S01E01 - Pilot.mkv" }, FilesInTv());
        Assert.Equal(before, File.GetLastWriteTimeUtc(video));
    }

    [Fact]
    public void Renames_files_and_saves_the_journal()
    {
        var source = Create("breaking.bad.s01e01.mkv", "video");

        var journal = _engine.Start([new RenameJob(new PlannedRename(source, Tv("Breaking Bad - S01E01 - Pilot.mkv")))]);

        Assert.Equal(new[] { "Breaking Bad - S01E01 - Pilot.mkv" }, FilesInTv());
        Assert.Equal("video", File.ReadAllText(Tv("Breaking Bad - S01E01 - Pilot.mkv")));
        Assert.Equal(JournalState.Done, journal.State);
        Assert.NotNull(journal.FinishedAt);

        var saved = Assert.Single(_store.LoadAll());
        Assert.Equal(journal.Id, saved.Id);
        Assert.Equal(EntryState.Done, Assert.Single(saved.Entries).State);
    }

    [Fact]
    public void Undo_puts_renamed_files_and_sidecars_back_and_marks_the_batch()
    {
        var video = Create("a.mkv", "a");
        var sub = Create("a.en.srt", "s");
        var journal = _engine.Start([new RenameJob(new PlannedRename(video, Tv("Show - S01E01.mkv")), [new PlannedRename(sub, Tv("Show - S01E01.en.srt"))])]);

        var undo = _engine.Undo(journal);

        Assert.Equal(JournalState.Done, undo.State);
        Assert.Equal(JournalAction.Undo, undo.Action);
        Assert.Equal(journal.Id, undo.UndoOf);
        Assert.Equal(["a.en.srt", "a.mkv"], FilesInTv());
        Assert.Equal(undo.Id, _store.LoadAll().Single(j => j.Id == journal.Id).UndoneBy);
    }

    [Fact]
    public void Undoing_a_replacing_move_brings_the_old_file_back()
    {
        var source = Create("new.mkv", "new");
        var target = _temp.CreateFile(Path.Combine("Library", "Show - S01E01.mkv"), "old");
        var journal = _engine.Start([new RenameJob(new PlannedRename(source, target), [], ReplaceExisting: true)], JournalAction.Move);

        var undo = _engine.Undo(journal);

        Assert.Equal(JournalState.Done, undo.State);
        Assert.Equal("new", File.ReadAllText(source));
        Assert.Equal("old", File.ReadAllText(target));
        Assert.False(Directory.Exists(Path.Combine(_temp.Path, "Library", RenameEngine.BackupFolderName)));
    }

    [Fact]
    public void Undo_overwrites_nothing_when_the_old_name_is_taken_again()
    {
        var video = Create("a.mkv", "a");
        var journal = _engine.Start([new RenameJob(new PlannedRename(video, Tv("b.mkv")))]);
        Create("a.mkv", "someone else");

        var undo = _engine.Undo(journal);

        Assert.Equal(EntryState.Failed, Assert.Single(undo.Entries).State);
        Assert.Equal("someone else", File.ReadAllText(video));
        Assert.Equal("a", File.ReadAllText(Tv("b.mkv")));
    }

    [Fact]
    public void Nothing_is_touched_when_the_journal_cannot_be_saved()
    {
        var source = Create("a.mkv");
        var blocked = _temp.CreateFile("not-a-folder"); // The history "folder" is a file, so saving fails.
        var engine = new RenameEngine(new JournalStore(Path.Combine(blocked, "history")));

        Assert.ThrowsAny<IOException>(() => engine.Start([new RenameJob(new PlannedRename(source, Tv("A.mkv")))]));
        Assert.Equal(new[] { "a.mkv" }, FilesInTv());
    }

    [Fact]
    public void Two_files_can_swap_names()
    {
        var one = Create("Show - S01E01.mkv", "first");
        var two = Create("Show - S01E02.mkv", "second");

        var journal = _engine.Start(
        [
            new RenameJob(new PlannedRename(one, two)),
            new RenameJob(new PlannedRename(two, one)),
        ]);

        Assert.Equal(JournalState.Done, journal.State);
        Assert.Equal("second", File.ReadAllText(one));
        Assert.Equal("first", File.ReadAllText(two));
    }

    [Fact]
    public void A_case_only_rename_works()
    {
        var source = Create("show - s01e01 - pilot.mkv");

        _engine.Start([new RenameJob(new PlannedRename(source, Tv("Show - S01E01 - Pilot.mkv")))]);

        Assert.Equal(new[] { "Show - S01E01 - Pilot.mkv" }, FilesInTv());
    }

    [Fact]
    public void Sidecars_are_renamed_with_their_video()
    {
        var video = Create("show.s01e01.mkv");
        var english = Create("show.s01e01.en.srt");
        var nfo = Create("show.s01e01.nfo");

        var journal = _engine.Start(
        [
            new RenameJob(
                new PlannedRename(video, Tv("Show - S01E01 - Pilot.mkv")),
                [new PlannedRename(english, Tv("Show - S01E01 - Pilot.en.srt")), new PlannedRename(nfo, Tv("Show - S01E01 - Pilot.nfo"))]),
        ]);

        Assert.Equal(JournalState.Done, journal.State);
        Assert.Equal(new[] { "Show - S01E01 - Pilot.en.srt", "Show - S01E01 - Pilot.mkv", "Show - S01E01 - Pilot.nfo" }, FilesInTv());
        Assert.Equal(new[] { false, true, true }, journal.Entries.Select(e => e.IsSidecar));
    }

    [Fact]
    public void An_existing_file_is_never_overwritten()
    {
        var source = Create("a.mkv", "new");
        Create("Show - S01E01.mkv", "already there");
        var other = Create("b.mkv");

        var journal = _engine.Start(
        [
            new RenameJob(new PlannedRename(source, Tv("Show - S01E01.mkv"))),
            new RenameJob(new PlannedRename(other, Tv("Show - S01E02.mkv"))),
        ]);

        Assert.Equal(JournalState.PartlyDone, journal.State);
        Assert.Equal("already there", File.ReadAllText(Tv("Show - S01E01.mkv")));
        Assert.Equal("new", File.ReadAllText(source));
        Assert.Equal(new[] { "Show - S01E01.mkv", "Show - S01E02.mkv", "a.mkv" }, FilesInTv());

        var failed = journal.Entries[0];
        Assert.Equal(EntryState.Failed, failed.State);
        Assert.Equal("A file with the new name is already in the folder.", failed.Error);
        Assert.StartsWith("Nothing was overwritten.", failed.Hint);
    }

    [Fact]
    public void Files_can_move_into_a_new_folder()
    {
        var source = Create("dune.2024.mkv");
        var target = Path.Combine(_temp.Path, "Movies", "Dune - Part Two (2024)", "Dune - Part Two (2024).mkv");

        var journal = _engine.Start([new RenameJob(new PlannedRename(source, target))]);

        Assert.Equal(JournalState.Done, journal.State);
        Assert.True(File.Exists(target));
        Assert.False(File.Exists(source));
    }

    [Fact]
    public void A_missing_file_fails_with_a_clear_message()
    {
        var journal = _engine.Start([new RenameJob(new PlannedRename(Tv("gone.mkv"), Tv("Gone.mkv")))]);

        Assert.Equal(JournalState.Failed, journal.State);
        Assert.Equal("The file isn't there any more.", journal.Entries[0].Error);
    }

    [WindowsFact]
    public void A_file_open_in_another_program_fails_with_its_sidecars_and_can_be_retried()
    {
        var video = Create("show.s01e01.mkv");
        var subtitle = Create("show.s01e01.srt");
        var other = Create("show.s01e02.mkv");
        RenameJob[] jobs =
        [
            new(new PlannedRename(video, Tv("Show - S01E01.mkv")), [new PlannedRename(subtitle, Tv("Show - S01E01.srt"))]),
            new(new PlannedRename(other, Tv("Show - S01E02.mkv"))),
        ];

        RenameJournal journal;
        using (new FileStream(video, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            journal = _engine.Start(jobs);
        }

        Assert.Equal(JournalState.PartlyDone, journal.State);
        Assert.Equal(new[] { EntryState.Failed, EntryState.Skipped, EntryState.Done }, journal.Entries.Select(e => e.State));
        Assert.Equal("The file is open in another program.", journal.Entries[0].Error);
        Assert.Equal(new[] { "Show - S01E02.mkv", "show.s01e01.mkv", "show.s01e01.srt" }, FilesInTv());

        _engine.Run(journal); // Retry failed, now that the file is closed.

        Assert.Equal(JournalState.Done, journal.State);
        Assert.All(journal.Entries, e => Assert.Null(e.Error));
        Assert.Equal(new[] { "Show - S01E01.mkv", "Show - S01E01.srt", "Show - S01E02.mkv" }, FilesInTv());
        Assert.Equal(JournalState.Done, Assert.Single(_store.LoadAll()).State);
    }

    [WindowsFact]
    public void A_failed_sidecar_can_be_retried_on_its_own()
    {
        var video = Create("show.s01e01.mkv");
        var subtitle = Create("show.s01e01.srt");
        RenameJob[] jobs = [new(new PlannedRename(video, Tv("Show - S01E01.mkv")), [new PlannedRename(subtitle, Tv("Show - S01E01.srt"))])];

        RenameJournal journal;
        using (new FileStream(subtitle, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            journal = _engine.Start(jobs);
        }

        Assert.Equal(new[] { EntryState.Done, EntryState.Failed }, journal.Entries.Select(e => e.State));

        _engine.Run(journal);

        Assert.Equal(JournalState.Done, journal.State);
        Assert.Equal(new[] { "Show - S01E01.mkv", "Show - S01E01.srt" }, FilesInTv());
    }

    [Fact]
    public void Replacing_keeps_the_old_file_as_a_hidden_backup()
    {
        var source = Create("new.mkv", "new");
        var library = Path.Combine(_temp.Path, "Library", "Show", "Season 01");
        var target = _temp.CreateFile(Path.Combine("Library", "Show", "Season 01", "Show - S01E01.mkv"), "old");

        var journal = _engine.Start([new RenameJob(new PlannedRename(source, target), [], ReplaceExisting: true)], JournalAction.Move);

        var entry = Assert.Single(journal.Entries);
        Assert.Equal(EntryState.Done, entry.State);
        Assert.Equal("new", File.ReadAllText(target));
        Assert.Equal(RenameEngine.BackupPathFor(journal, entry), entry.BackupPath);
        Assert.Equal("old", File.ReadAllText(entry.BackupPath!));
        Assert.True(File.Exists(Path.Combine(library, RenameEngine.BackupFolderName, ".ignore")));
        Assert.Equal(JournalAction.Move, Assert.Single(_store.LoadAll()).Action);
    }

    [Fact]
    public void Leftovers_are_set_aside_and_undo_puts_them_back()
    {
        var library = Path.Combine(_temp.Path, "Library");
        var video = _temp.CreateFile(Path.Combine("Library", "Old Name", "Season 01", "Show - S01E01.mkv"), "v");
        var nfo = _temp.CreateFile(Path.Combine("Library", "Old Name", "tvshow.nfo"), "n");
        var poster = _temp.CreateFile(Path.Combine("Library", "Old Name", "poster.jpg"), "p");
        var target = Path.Combine(library, "New Name", "Season 01", "Show - S01E01.mkv");
        var journal = _engine.Start([new RenameJob(new PlannedRename(video, target), [])], JournalAction.Move);

        Assert.True(_engine.SetAsideLeftovers(journal, library, [nfo, poster]));
        Directory.Delete(Path.Combine(library, "Old Name"), recursive: true);

        var aside = journal.Entries.Where(e => e.IsLeftover).ToList();
        Assert.Equal(2, aside.Count);
        Assert.All(aside, e => Assert.Equal(EntryState.Done, e.State));
        Assert.Equal(Path.Combine(library, RenameEngine.BackupFolderName, journal.Id, "Old Name", "tvshow.nfo"), aside[0].TargetPath);
        Assert.Equal(3, Assert.Single(_store.LoadAll()).Entries.Count);

        _engine.Undo(journal);

        Assert.Equal("v", File.ReadAllText(video));
        Assert.Equal("n", File.ReadAllText(nfo));
        Assert.Equal("p", File.ReadAllText(poster));
        Assert.False(Directory.Exists(Path.Combine(library, RenameEngine.BackupFolderName)));
    }

    [Fact]
    public void Leftovers_written_again_after_the_first_clean_up_are_set_aside_too_and_undo_brings_back_the_newest()
    {
        // Jellyfin wrote tvshow.nfo into the removed show folder again while it rescanned (Bleach, 23 December 2026).
        var library = Path.Combine(_temp.Path, "Library");
        var video = _temp.CreateFile(Path.Combine("Library", "bleach", "Bleach - 17x01.mkv"), "v");
        var nfo = _temp.CreateFile(Path.Combine("Library", "bleach", "tvshow.nfo"), "first");
        var journal = _engine.Start([new RenameJob(new PlannedRename(video, Path.Combine(library, "Bleach (2004)", "Bleach - S02E01.mkv")), [])], JournalAction.Move);
        Assert.True(_engine.SetAsideLeftovers(journal, library, [nfo]));
        Directory.Delete(Path.Combine(library, "bleach"), recursive: true);

        _temp.CreateFile(Path.Combine("Library", "bleach", "tvshow.nfo"), "again");
        var episodeNfo = _temp.CreateFile(Path.Combine("Library", "bleach", "Bleach - S02E01.nfo"), "e");
        Assert.True(_engine.SetAsideLeftovers(journal, library, [nfo, episodeNfo]));

        var again = journal.Entries.Where(e => e.IsLeftover).Skip(1).ToList();
        Assert.All(again, e => Assert.Equal(EntryState.Done, e.State));
        Assert.Equal(Path.Combine(library, RenameEngine.BackupFolderName, journal.Id + "-2", "bleach", "tvshow.nfo"), again[0].TargetPath);
        Directory.Delete(Path.Combine(library, "bleach"), recursive: true);

        var undo = _engine.Undo(journal);

        Assert.All(undo.Entries, e => Assert.Equal(EntryState.Done, e.State));
        Assert.Equal("again", File.ReadAllText(nfo));
        Assert.Equal("e", File.ReadAllText(episodeNfo));
        Assert.Equal("v", File.ReadAllText(video));
    }

    [Fact]
    public void Set_aside_leftovers_are_deleted_with_their_old_journal()
    {
        var library = Path.Combine(_temp.Path, "Library");
        var video = _temp.CreateFile(Path.Combine("Library", "Old", "Show - S01E01.mkv"), "v");
        var nfo = _temp.CreateFile(Path.Combine("Library", "Old", "tvshow.nfo"), "n");
        var journal = _engine.Start([new RenameJob(new PlannedRename(video, Path.Combine(library, "New", "Show - S01E01.mkv")), [])], JournalAction.Move);
        Assert.True(_engine.SetAsideLeftovers(journal, library, [nfo]));

        new RenameEngine(_store, new LaterTime(TimeSpan.FromDays(91))).RecoverInterrupted();

        Assert.Empty(_store.LoadAll());
        Assert.False(Directory.Exists(Path.Combine(library, RenameEngine.BackupFolderName)));
    }

    [Fact]
    public void Backups_are_deleted_with_their_old_journal()
    {
        var source = Create("new.mkv", "new");
        var target = _temp.CreateFile(Path.Combine("Library", "Show - S01E01.mkv"), "old");
        var journal = _engine.Start([new RenameJob(new PlannedRename(source, target), [], ReplaceExisting: true)]);
        var backupRoot = Path.Combine(_temp.Path, "Library", RenameEngine.BackupFolderName);
        Assert.True(Directory.Exists(backupRoot));

        new RenameEngine(_store, new LaterTime(TimeSpan.FromDays(91))).RecoverInterrupted();

        Assert.Empty(_store.LoadAll());
        Assert.False(File.Exists(journal.Entries[0].BackupPath));
        Assert.False(Directory.Exists(backupRoot));
        Assert.Equal("new", File.ReadAllText(target));
    }

    [Fact]
    public void An_interrupted_replace_puts_the_old_file_back()
    {
        // As left by a crash in phase 2: the old file in the backup folder, the new one still on its temporary name.
        var temp = Create("~mr-0001.tmp", "new");
        var target = Tv("Show - S01E01.mkv");
        var journal = new RenameJournal
        {
            Id = "20261220-100000-crashed1",
            CreatedAt = DateTimeOffset.Now,
            State = JournalState.InProgress,
            Entries = [new JournalEntry { SourcePath = Tv("new.mkv"), TargetPath = target, TempPath = temp, State = EntryState.Moving, ReplaceExisting = true }],
        };
        var backup = RenameEngine.BackupPathFor(journal, journal.Entries[0]);
        Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
        File.WriteAllText(backup, "old");
        _store.Save(journal);

        _engine.RecoverInterrupted();

        Assert.Equal("old", File.ReadAllText(target));
        Assert.Equal("new", File.ReadAllText(Tv("new.mkv")));
    }

    private sealed class LaterTime(TimeSpan offset) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + offset;
    }

    [Fact]
    public void An_interrupted_batch_puts_files_back_at_the_next_start()
    {
        // As left by a crash between the two phases: one file on its temporary name, one done, one untouched.
        var temp = Create("~mr-0001.tmp", "moving");
        Create("Show - S01E02.mkv", "done");
        Create("c.mkv", "untouched");
        var journal = new RenameJournal
        {
            Id = "20261220-100000-crashed0",
            CreatedAt = DateTimeOffset.Now,
            State = JournalState.InProgress,
            Entries =
            [
                new JournalEntry { SourcePath = Tv("a.mkv"), TargetPath = Tv("Show - S01E01.mkv"), TempPath = temp, State = EntryState.Moving },
                new JournalEntry { SourcePath = Tv("b.mkv"), TargetPath = Tv("Show - S01E02.mkv"), TempPath = Tv("~mr-0002.tmp"), State = EntryState.Moving, Job = 1 },
                new JournalEntry { SourcePath = Tv("c.mkv"), TargetPath = Tv("Show - S01E03.mkv"), TempPath = Tv("~mr-0003.tmp"), State = EntryState.Pending, Job = 2 },
            ],
        };
        _store.Save(journal);

        var putBack = _engine.RecoverInterrupted();

        Assert.Equal(1, putBack);
        Assert.Equal("moving", File.ReadAllText(Tv("a.mkv")));
        Assert.Equal(new[] { "Show - S01E02.mkv", "a.mkv", "c.mkv" }, FilesInTv());

        var recovered = Assert.Single(_store.LoadAll());
        Assert.Equal(JournalState.Interrupted, recovered.State);
        Assert.Equal(new[] { EntryState.Failed, EntryState.Done, EntryState.Failed }, recovered.Entries.Select(e => e.State));
    }
}
