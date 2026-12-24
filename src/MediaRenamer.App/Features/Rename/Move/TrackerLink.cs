using MediaRenamer.Core.Tracking;

namespace MediaRenamer.App.Features.Rename.Move;

/// <summary>What the Move dialog needs to know about the tracker connection, and how to stop mentioning a missing one.</summary>
/// <param name="Health">The answer of a fresh check; it may come after the dialog opens.</param>
/// <param name="RemindWhenNotSetUp">False after "Don't remind me": no note when no tracker is set up.</param>
/// <param name="DontRemind">Turns the reminder off for good (it can be turned on again in Settings).</param>
public sealed record TrackerLink(Task<TrackerHealth> Health, bool RemindWhenNotSetUp, Action DontRemind);
