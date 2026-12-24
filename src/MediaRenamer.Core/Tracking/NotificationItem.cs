namespace MediaRenamer.Core.Tracking;

/// <summary>A notification from the tracker (GET /api/notifications): "One Piece · Episode 1120 aired today".</summary>
/// <param name="CreatedAt">When the tracker made it (UTC).</param>
/// <param name="SeriesId">The show it is about, for opening its page.</param>
public sealed record NotificationItem(int Id, DateTime CreatedAt, string Title, string Body, int? SeriesId);
