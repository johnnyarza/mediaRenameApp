namespace MediaRenamer.Core.Tests.TestHelpers;

/// <summary>A test of Windows behaviour (such as a file locked by another program), skipped on other systems.</summary>
internal sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip = "Windows only.";
        }
    }
}
