using System.ComponentModel;
using System.Diagnostics;
using System.Security;
using Microsoft.Win32;

namespace X4ModLauncher.Core;

public enum LaunchMethod
{
    Steam,
    Executable
}

public sealed class X4LauncherService
{
    public const int SteamAppId = 392160;
    public const string SkipIntroArgument = "-skipintro";

    public bool IsGameRunning() => Process.GetProcessesByName("X4").Length > 0;

    /// <summary>X4 command-line arguments for the launcher's launch options.</summary>
    public static IReadOnlyList<string> BuildArguments(bool skipIntro) =>
        skipIntro ? new[] { SkipIntroArgument } : Array.Empty<string>();

    /// <summary>
    /// Starts X4. Steam installs go through Steam so Steam owns the session (overlay, playtime, Workshop sync)
    /// instead of X4 restarting itself through Steam; other installs run X4.exe directly. steam://rungameid
    /// cannot carry arguments, so when there are arguments Steam is started with -applaunch instead.
    /// </summary>
    public LaunchMethod Launch(string x4Root, IReadOnlyList<string>? arguments = null)
    {
        var args = arguments ?? Array.Empty<string>();
        var executable = Path.Combine(x4Root, "X4.exe");
        if (!File.Exists(executable))
            throw new FileNotFoundException($"X4.exe was not found at '{executable}'.", executable);

        if (IsSteamInstall(x4Root))
        {
            try
            {
                if (args.Count == 0)
                {
                    Process.Start(new ProcessStartInfo($"steam://rungameid/{SteamAppId}") { UseShellExecute = true });
                    return LaunchMethod.Steam;
                }
                if (FindSteamExecutable() is { } steam)
                {
                    Process.Start(new ProcessStartInfo(steam, $"-applaunch {SteamAppId} {string.Join(" ", args)}") { UseShellExecute = false });
                    return LaunchMethod.Steam;
                }
            }
            catch (Win32Exception)
            {
                // Steam could not be started; fall back to the executable.
            }
        }

        _ = Process.Start(new ProcessStartInfo
        {
            FileName = executable,
            Arguments = string.Join(" ", args),
            WorkingDirectory = x4Root,
            UseShellExecute = true
        }) ?? throw new InvalidOperationException("Windows did not return a process handle for X4.");
        return LaunchMethod.Executable;
    }

    public static bool IsSteamInstall(string x4Root) =>
        x4Root.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries)
            .Any(segment => segment.Equals("steamapps", StringComparison.OrdinalIgnoreCase));

    private static string? FindSteamExecutable()
    {
        if (!OperatingSystem.IsWindows())
            return null;
        try
        {
            if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamExe", null) is string exe
                && File.Exists(exe))
                return Path.GetFullPath(exe);
            if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is string root
                && File.Exists(Path.Combine(root, "steam.exe")))
                return Path.GetFullPath(Path.Combine(root, "steam.exe"));
        }
        catch (Exception ex) when (ex is ArgumentException or SecurityException or IOException)
        {
            // Registry access can be restricted; the caller falls back to X4.exe.
        }
        return null;
    }
}
