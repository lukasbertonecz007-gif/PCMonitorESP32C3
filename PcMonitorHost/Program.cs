using System.Diagnostics;
using System.Security.Principal;

namespace PcMonitorHost;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        if (!Debugger.IsAttached && !IsRunningAsAdministrator())
        {
            RelaunchAsAdministrator();
            return;
        }

        // Run above Normal priority so telemetry polling and serial sends are not
        // starved by CPU-heavy workloads (games, renders, etc.) on the same machine.
        try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.AboveNormal; }
        catch { /* not critical if this fails (e.g. restricted environment) */ }

        // Pre-allocate enough thread-pool threads so Task.Run work starts immediately
        // even when the pool is under pressure from high CPU load.
        System.Threading.ThreadPool.SetMinThreads(8, 8);

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }

    private static bool IsRunningAsAdministrator()
    {
        WindowsIdentity? identity = WindowsIdentity.GetCurrent();
        if (identity is null)
        {
            return false;
        }

        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static void RelaunchAsAdministrator()
    {
        try
        {
            using var process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = Application.ExecutablePath,
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = AppContext.BaseDirectory
            };
            process.Start();
        }
        catch
        {
            MessageBox.Show(
                "Aplikace potrebuje spusteni jako spravce, aby mohla cist teplotni senzory.",
                "PC Monitor Host",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }
}
