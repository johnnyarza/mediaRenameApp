using MediaRenamer.App.Services.Updates;
using Velopack;

namespace MediaRenamer.App;

/// <summary>
/// The entry point. Velopack runs first: when the installer, an update or the uninstaller starts the exe, it does its
/// part and exits before any window opens. Otherwise the app starts as usual.
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build()
            .SetArgs(args)
            .OnBeforeUninstallFastCallback(_ => InstallHooks.BeforeUninstall())
            .Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
