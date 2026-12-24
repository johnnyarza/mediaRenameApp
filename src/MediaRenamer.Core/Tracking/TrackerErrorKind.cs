namespace MediaRenamer.Core.Tracking;

public enum TrackerErrorKind
{
    /// <summary>The server answered 401: the access key is wrong or missing.</summary>
    WrongAccessKey,

    /// <summary>The server understood but refused (for example Jellyfin rejected the sign-in); the message says why.</summary>
    Refused,

    /// <summary>The server couldn't be reached, timed out, or answered with something else.</summary>
    Unreachable,
}
