namespace MediaRenamer.Core.Metadata;

/// <summary>A metadata request failed. <see cref="Message"/> is written for the user.</summary>
public sealed class MetadataException(MetadataErrorKind kind, string message, Exception? innerException = null)
    : Exception(message, innerException)
{
    public MetadataErrorKind Kind { get; } = kind;
}
