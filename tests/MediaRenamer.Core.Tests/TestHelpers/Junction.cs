using System.Diagnostics;

namespace MediaRenamer.Core.Tests.TestHelpers;

/// <summary>
/// A directory junction (no admin needed): a second name for a folder, as a share reached two ways. Disposing removes the
/// link only, before the temp folder goes.
/// </summary>
public sealed class Junction : IDisposable
{
    private readonly string _link;

    private Junction(string link) => _link = link;

    public void Dispose()
    {
        if (Directory.Exists(_link))
        {
            Directory.Delete(_link); // Not recursive: the link goes, the folder it points to stays.
        }
    }

    public static Junction Create(string link, string target)
    {
        using var process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"mklink failed: {process.StandardError.ReadToEnd()}");
        }

        return new Junction(link);
    }
}
