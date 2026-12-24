using MediaRenamer.Core.Planning;

namespace MediaRenamer.App.Features.Rename.EditEpisode;

/// <summary>What the user chose in Edit episode: an episode, or to skip the file.</summary>
public sealed record EditEpisodeResult(EpisodeAssignment? Episode, bool Skip);
