namespace MediaRenamer.Tracker.Web;

/// <summary>A short message in the corner of the page, gone after a few seconds.</summary>
public sealed record Toast(Guid Id, string Text, BadgeTone Tone);
