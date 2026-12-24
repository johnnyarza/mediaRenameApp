using Wpf.Ui.Abstractions;

namespace MediaRenamer.App.Services.Navigation;

/// <summary>
/// Lets WPF-UI's navigation create pages through the DI container,
/// so each page gets its view model injected.
/// </summary>
public sealed class PageProvider(IServiceProvider services) : INavigationViewPageProvider
{
    public object? GetPage(Type pageType) => services.GetService(pageType);
}
