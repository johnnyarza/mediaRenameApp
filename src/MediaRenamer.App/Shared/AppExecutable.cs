using System.IO;
using System.Reflection;

namespace MediaRenamer.App.Shared;

/// <summary>The app's own .exe, for the places Windows starts it from (Start with Windows, the Explorer menu).</summary>
public static class AppExecutable
{
    /// <summary>
    /// The running .exe; under the debugger (started as "dotnet MediaRenamer.dll") the MediaRenamer.exe built next to the
    /// dll instead, since registering dotnet.exe would only flash a console window. Null when there is none.
    /// </summary>
    public static string? Path
    {
        get
        {
            var process = Environment.ProcessPath;
            if (process is not null && !IsDotnetHost(process))
            {
                return process;
            }

            // AppContext.BaseDirectory, not Assembly.Location: the latter is empty in a single-file exe.
            var name = Assembly.GetEntryAssembly()?.GetName().Name;
            var exe = name is null ? null : System.IO.Path.Combine(AppContext.BaseDirectory, name + ".exe");
            return exe is not null && File.Exists(exe) ? exe : null;
        }
    }

    private static bool IsDotnetHost(string path) =>
        string.Equals(System.IO.Path.GetFileNameWithoutExtension(path), "dotnet", StringComparison.OrdinalIgnoreCase);
}
