namespace MediaRenamer.Core.Music;

/// <summary>A cover picture from a music file's tags.</summary>
/// <param name="MimeType">"image/jpeg" or "image/png".</param>
public sealed record AlbumCover(byte[] Data, string MimeType)
{
    /// <summary>".png" for PNG pictures, else ".jpg".</summary>
    public string Extension => MimeType.Contains("png", StringComparison.OrdinalIgnoreCase) ? ".png" : ".jpg";
}
