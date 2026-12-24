using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

namespace MediaRenamer.Tracker.Components.Layout;

/// <summary>The "Library" link: active on the library page and on a show's page, not on Upcoming or Missing.</summary>
public sealed class LibraryNavLink : NavLink
{
    [Inject]
    private NavigationManager Navigation { get; set; } = null!;

    protected override bool ShouldMatch(string uriAbsolute)
    {
        var path = Navigation.ToBaseRelativePath(uriAbsolute).Split('?', '#')[0];
        return path.Length == 0 || path.StartsWith("series/", StringComparison.OrdinalIgnoreCase);
    }
}
