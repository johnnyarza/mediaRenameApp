using System.Windows;
using MediaRenamer.Core.Settings;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace MediaRenamer.App.Services.Theming;

/// <summary>
/// Applies the System / Dark / Light choice to the whole app.
/// </summary>
public sealed class AppThemeService
{
    private bool _watchingSystemTheme;

    /// <summary>
    /// Mica needs Windows 11. On Windows 10 a solid background is used instead.
    /// </summary>
    public static WindowBackdropType Backdrop { get; } =
        Environment.OSVersion.Version.Build >= 22000 ? WindowBackdropType.Mica : WindowBackdropType.None;

    public void Apply(ThemePreference preference)
    {
        var window = Application.Current.MainWindow;

        if (preference == ThemePreference.System)
        {
            ApplicationThemeManager.Apply(CurrentSystemTheme(), Backdrop, updateAccent: true);

            if (window is not null && !_watchingSystemTheme)
            {
                // Follow Windows when the user switches between dark and light mode.
                SystemThemeWatcher.Watch(window, Backdrop, updateAccents: true);
                _watchingSystemTheme = true;
            }

            return;
        }

        if (window is not null && _watchingSystemTheme)
        {
            SystemThemeWatcher.UnWatch(window);
            _watchingSystemTheme = false;
        }

        var theme = preference == ThemePreference.Light ? ApplicationTheme.Light : ApplicationTheme.Dark;
        ApplicationThemeManager.Apply(theme, Backdrop, updateAccent: true);
    }

    private static ApplicationTheme CurrentSystemTheme() =>
        ApplicationThemeManager.GetSystemTheme() is SystemTheme.Light or SystemTheme.HCWhite
            ? ApplicationTheme.Light
            : ApplicationTheme.Dark;
}
