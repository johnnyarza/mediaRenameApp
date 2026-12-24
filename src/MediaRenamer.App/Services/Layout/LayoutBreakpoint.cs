namespace MediaRenamer.App.Services.Layout;

/// <summary>Window-width ranges the layout reacts to (see "Responsive rules" in PLAN.md).</summary>
public enum LayoutBreakpoint
{
    /// <summary>Less than 800 px wide.</summary>
    Compact,

    /// <summary>800–1199 px wide.</summary>
    Medium,

    /// <summary>1200 px wide or more.</summary>
    Wide,
}
