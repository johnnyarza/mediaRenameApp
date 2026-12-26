namespace MediaRenamer.App.Services.Updates;

/// <summary>What a look for updates found.</summary>
/// <param name="Status">See <see cref="UpdateStatus"/>.</param>
/// <param name="Version">The version ready to install ("1.0.0-beta.3"), for <see cref="UpdateStatus.Ready"/>.</param>
/// <param name="Notes">Its release notes (Markdown), when the release has some.</param>
/// <param name="Error">Why the look failed, for <see cref="UpdateStatus.Failed"/>.</param>
public sealed record UpdateCheck(UpdateStatus Status, string? Version = null, string? Notes = null, string? Error = null);
