using System.Windows;

namespace MediaRenamer.App.Services.Theming;

/// <summary>
/// How long the small UI animations take (the Rename screen's cards and side panel), as app resources the XAML uses
/// with StaticResource. With Windows' "Animation effects" off they take no time: every state still shows, without motion.
/// </summary>
public static class MotionDurations
{
    /// <summary>A card lightening under the mouse.</summary>
    public const string Hover = "MotionHover";

    /// <summary>A card shrinking a little while it is pressed, and springing back.</summary>
    public const string Press = "MotionPress";

    /// <summary>The accent outline of the selected card fading in.</summary>
    public const string Select = "MotionSelect";

    /// <summary>The side panel easing in when another show is selected.</summary>
    public const string Panel = "MotionPanel";

    /// <summary>Adds the durations; call before any window or page is created.</summary>
    public static void Apply(ResourceDictionary resources)
    {
        var on = SystemParameters.ClientAreaAnimation;
        resources[Hover] = Time(on, 100);
        resources[Press] = Time(on, 80);
        resources[Select] = Time(on, 150);
        resources[Panel] = Time(on, 200);
    }

    private static Duration Time(bool on, int milliseconds) => new(on ? TimeSpan.FromMilliseconds(milliseconds) : TimeSpan.Zero);
}
