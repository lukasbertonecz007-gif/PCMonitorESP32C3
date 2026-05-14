using System.Diagnostics;
using Microsoft.Win32;

namespace PcMonitorHost;

internal static class StartupManager
{
    private const string TaskName = "PcMonitorHost";
    private const string LegacyRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string LegacyValueName = "PcMonitorHost";

    public static bool IsEnabled()
    {
        SchtasksResult result = RunSchtasks("/Query", "/TN", TaskName);
        return result.ExitCode == 0;
    }

    public static void SetEnabled(bool enabled)
    {
        DeleteLegacyRunValue();

        if (enabled)
        {
            CreateStartupTask();
        }
        else
        {
            DeleteStartupTask();
        }
    }

    private static void CreateStartupTask()
    {
        string command = $"\"{Application.ExecutablePath}\"";
        SchtasksResult result = RunSchtasks(
            "/Create",
            "/TN", TaskName,
            "/SC", "ONLOGON",
            "/RL", "HIGHEST",
            "/TR", command,
            "/F");

        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(BuildErrorMessage("Cannot create startup task.", result));
        }
    }

    private static void DeleteStartupTask()
    {
        SchtasksResult query = RunSchtasks("/Query", "/TN", TaskName);
        if (query.ExitCode != 0)
        {
            return;
        }

        SchtasksResult result = RunSchtasks("/Delete", "/TN", TaskName, "/F");
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException(BuildErrorMessage("Cannot delete startup task.", result));
        }
    }

    private static void DeleteLegacyRunValue()
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(LegacyRunKeyPath, writable: true);
            key?.DeleteValue(LegacyValueName, throwOnMissingValue: false);
        }
        catch
        {
            // Registry cleanup is best-effort; scheduled task is the source of truth.
        }
    }

    private static SchtasksResult RunSchtasks(params string[] arguments)
    {
        using var process = new Process();
        process.StartInfo = new ProcessStartInfo("schtasks.exe")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach (string argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        process.Start();

        if (!process.WaitForExit(5000))
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
            }

            return new SchtasksResult(-1, string.Empty, "schtasks.exe timed out.");
        }

        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        return new SchtasksResult(process.ExitCode, output, error);
    }

    private static string BuildErrorMessage(string message, SchtasksResult result)
    {
        string detail = string.IsNullOrWhiteSpace(result.Error) ? result.Output : result.Error;
        return string.IsNullOrWhiteSpace(detail)
            ? message
            : $"{message} {detail.Trim()}";
    }

    private readonly record struct SchtasksResult(int ExitCode, string Output, string Error);
}
