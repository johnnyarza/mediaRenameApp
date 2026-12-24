using System.IO;
using MediaRenamer.Core.Music;
using MediaRenamer.Core.Watching;

namespace MediaRenamer.App.Services.Watching;

/// <summary>
/// Writes music tags, then tells the watch ledger the file's new size and time: it remembers files by those, so a file
/// tagged in a watched folder (renamed in place, or put back by Undo) isn't offered again as a new download.
/// </summary>
public sealed class WatchedTagWriter(IMusicTagWriter writer, WatchLedger ledger) : IMusicTagWriter
{
    public void Write(string path, TagEdit edit)
    {
        writer.Write(path, edit);
        try
        {
            var file = new FileInfo(path);
            ledger.Record([new WatchedFile(file.FullName, file.Length, file.LastWriteTimeUtc)], DateTimeOffset.Now);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The tags are written; at worst the watch folder offers the file once more.
        }
    }
}
