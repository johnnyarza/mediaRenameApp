namespace MediaRenamer.Core.Tracking;

/// <summary>A call to the tracker server failed. <see cref="Exception.Message"/> is written for the user.</summary>
public sealed class TrackerException(TrackerErrorKind kind, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public TrackerErrorKind Kind { get; } = kind;
}
