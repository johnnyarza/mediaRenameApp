using Microsoft.Extensions.DependencyInjection;

namespace MediaRenamer.App.Features.Rename;

/// <summary>
/// The Watch folder page: the Rename page's layout over its own list, the one the watch folder fills, so it never mixes
/// with the files added by hand.
/// </summary>
public sealed class WatchFolderPage([FromKeyedServices(RenameViewModel.WatchKey)] RenameViewModel viewModel) : RenamePage(viewModel);
