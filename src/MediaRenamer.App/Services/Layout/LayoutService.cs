using CommunityToolkit.Mvvm.ComponentModel;

namespace MediaRenamer.App.Services.Layout;

/// <summary>
/// Tracks the main window's width so pages can switch layouts, like CSS breakpoints in a web app.
/// WPF has no built-in AdaptiveTrigger, so the main window reports its size here.
/// </summary>
public sealed partial class LayoutService : ObservableObject
{
    public const double MediumMinWidth = 800;
    public const double WideMinWidth = 1200;

    [ObservableProperty]
    private LayoutBreakpoint _breakpoint = LayoutBreakpoint.Wide;

    public static LayoutBreakpoint FromWidth(double width) => width switch
    {
        >= WideMinWidth => LayoutBreakpoint.Wide,
        >= MediumMinWidth => LayoutBreakpoint.Medium,
        _ => LayoutBreakpoint.Compact,
    };

    public void Update(double windowWidth) => Breakpoint = FromWidth(windowWidth);
}
