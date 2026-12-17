using System.IO;
using System.Windows;

namespace StarAtlasInstaller;

public partial class App : Application
{
    private async void Application_Startup(object sender, StartupEventArgs e)
    {
        bool isUninstall = e.Args.Any(a =>
            string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(a, "/uninstall", StringComparison.OrdinalIgnoreCase));

        // Optional silent-install mode for automated verification (isolated, zero shortcuts/registry)
        int silentIdx = Array.FindIndex(e.Args, a => string.Equals(a, "--silent-verify-install", StringComparison.OrdinalIgnoreCase));
        if (silentIdx >= 0 && silentIdx + 1 < e.Args.Length)
        {
            try
            {
                var targetDir = e.Args[silentIdx + 1];
                var opts = new InstallOptions
                {
                    InstallDirectory = targetDir,
                    CreateDesktopShortcut = false,
                    CreateStartMenuShortcut = false,
                    AssociateAtlasExtension = false,
                    RegisterWindowsUninstall = false
                };
                await InstallerEngine.InstallAsync(opts);
                Shutdown(0);
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.Combine(Path.GetTempPath(), "staratlas_verify_err.txt"), ex.ToString());
                Shutdown(1);
            }
            return;
        }

        var win = new MainWindow(isUninstall);
        MainWindow = win;
        win.Show();
    }
}
