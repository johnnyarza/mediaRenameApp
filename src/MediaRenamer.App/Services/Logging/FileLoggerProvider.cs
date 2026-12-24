using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Extensions.Logging;

namespace MediaRenamer.App.Services.Logging;

/// <summary>
/// Writes the app's log to one file a day in the data folder ("logs\mediarenamer-20261224.log"), so errors can be read
/// after the fact without a debugger. Files older than <see cref="KeepDays"/> days are deleted at start.
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    public const int KeepDays = 30;

    private readonly string _folder;
    private readonly Lock _lock = new();

    public FileLoggerProvider(string folder)
    {
        _folder = folder;
        try
        {
            Directory.CreateDirectory(folder);
            foreach (var old in Directory.EnumerateFiles(folder, "mediarenamer-*.log"))
            {
                if (File.GetLastWriteTime(old) < DateTime.Now.AddDays(-KeepDays))
                {
                    File.Delete(old);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // No log is no reason to stop the app.
        }
    }

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, categoryName);

    public void Dispose()
    {
    }

    private void Write(string category, LogLevel level, string message, Exception? exception)
    {
        var now = DateTime.Now;
        var line = new StringBuilder()
            .Append(now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture))
            .Append(' ').Append(Short(level))
            .Append(' ').Append(category[(category.LastIndexOf('.') + 1)..])
            .Append(": ").Append(message);
        if (exception is not null)
        {
            line.AppendLine().Append(exception);
        }

        line.AppendLine();
        var file = Path.Combine(_folder, $"mediarenamer-{now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log");
        lock (_lock)
        {
            try
            {
                File.AppendAllText(file, line.ToString());
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Another copy of the app writing at the same moment, or the disk full: the line is lost.
            }
        }
    }

    private static string Short(LogLevel level) => level switch
    {
        LogLevel.Critical => "CRIT ",
        LogLevel.Error => "ERROR",
        LogLevel.Warning => "WARN ",
        LogLevel.Information => "INFO ",
        _ => "DEBUG",
    };

    private sealed class FileLogger(FileLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                provider.Write(category, logLevel, formatter(state, exception), exception);
            }
        }
    }
}
