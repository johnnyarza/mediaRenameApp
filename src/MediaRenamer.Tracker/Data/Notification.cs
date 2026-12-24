namespace MediaRenamer.Tracker.Data;

/// <summary>A notification the tracker made (an episode aired): sent to the phone through ntfy and read by the desktop app.</summary>
public sealed class Notification
{
    public int Id { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>The show it is about; the notification goes when the show is deleted.</summary>
    public int? SeriesId { get; set; }

    public Series? Series { get; set; }

    public required string Title { get; set; }

    public required string Body { get; set; }

    /// <summary>Delivered to ntfy (or there was nothing to deliver it to when it was made).</summary>
    public bool SentToPhone { get; set; }
}
