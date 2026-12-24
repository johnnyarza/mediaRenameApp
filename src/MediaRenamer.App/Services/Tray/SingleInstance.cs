using System.Diagnostics;
using System.IO;
using System.IO.Pipes;

namespace MediaRenamer.App.Services.Tray;

/// <summary>
/// One copy of the app per Windows user: a second start (a shortcut while the app sits in the tray, or "Rename with Media
/// Renamer" in Explorer, which starts one copy per selected file) hands its command line to the first copy, which shows
/// its window, and then exits.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private static readonly string Name = $"MediaRenamer.{Environment.UserName}.{Process.GetCurrentProcess().SessionId}";

    private readonly Mutex _mutex;
    private readonly CancellationTokenSource _stop = new();

    public SingleInstance()
    {
        _mutex = new Mutex(initiallyOwned: true, $@"Local\{Name}", out var createdNew);
        IsFirst = createdNew;
    }

    /// <summary>No other copy is running.</summary>
    public bool IsFirst { get; }

    /// <summary>Gives the command line to the copy that is running. False when it didn't answer.</summary>
    public static bool SendToFirst(IReadOnlyList<string> args)
    {
        try
        {
            using var pipe = new NamedPipeClientStream(".", Name, PipeDirection.Out);
            pipe.Connect(10_000); // The first copy may itself still be starting (a multi-selection starts them all at once).
            using var writer = new StreamWriter(pipe);
            foreach (var arg in args)
            {
                writer.WriteLine(arg);
            }

            return true;
        }
        catch (Exception ex) when (ex is TimeoutException or IOException)
        {
            return false;
        }
    }

    /// <summary>Waits for later starts; <paramref name="received"/> gets each one's command line (on a background thread).</summary>
    public void Listen(Action<IReadOnlyList<string>> received)
    {
        _ = Task.Run(async () =>
        {
            while (!_stop.IsCancellationRequested)
            {
                try
                {
                    await using var pipe = new NamedPipeServerStream(Name, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                    await pipe.WaitForConnectionAsync(_stop.Token);
                    using var reader = new StreamReader(pipe);
                    var args = new List<string>();
                    while (await reader.ReadLineAsync(_stop.Token) is { } line)
                    {
                        args.Add(line);
                    }

                    received(args);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (IOException)
                {
                    // A start that gave up half way; wait for the next one.
                }
            }
        });
    }

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
        if (IsFirst)
        {
            _mutex.ReleaseMutex();
        }

        _mutex.Dispose();
    }
}
