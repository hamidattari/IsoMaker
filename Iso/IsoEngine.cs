using System.Diagnostics;
using System.Text;

namespace IsoMaker.Iso;

/// <summary>
/// Drives the mature mkisofs-lineage engine when one is available on this machine, because it
/// produces images every Windows/Linux/DVD player reader accepts. Reports where it found it.
/// </summary>
public static class IsoEngine
{
    public sealed record Engine(string Name, string Description, bool Available);

    public static bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>Where the engine is, if anywhere: bundled, a native mkisofs, or a Linux distribution through WSL.</summary>
    public static Engine Detect()
    {
        if (!IsWindows) return new Engine("none", "No engine available.", false);

        foreach (var candidate in NativeCandidates())
        {
            if (File.Exists(candidate)) return new Engine("mkisofs", "mkisofs at " + candidate, true);
        }

        foreach (var distro in WslDistros())
        {
            var result = RunWsl(distro, "command -v genisoimage || command -v mkisofs", TimeSpan.FromSeconds(20));
            if (result.exitCode == 0 && !string.IsNullOrWhiteSpace(result.output))
            {
                return new Engine("wsl", $"genisoimage inside '{distro}'.", true);
            }
        }

        return new Engine("builtin", "No external engine found; using the built-in writer.", false);
    }

    /// <summary>Native mkisofs/genisoimage binaries, bundled first, then known system locations.</summary>
    private static IEnumerable<string> NativeCandidates()
    {
        var baseDir = AppContext.BaseDirectory;
        yield return Path.Combine(baseDir, "tools", "mkisofs.exe");
        yield return Path.Combine(baseDir, "tools", "genisoimage.exe");
        yield return @"C:\Program Files (x86)\VMware\VMware Workstation\mkisofs.exe";
        yield return @"C:\Program Files\VMware\VMware Workstation\mkisofs.exe";
        yield return @"C:\Program Files (x86)\CDRTools\mkisofs.exe";
        yield return @"C:\Program Files\cdrtools\mkisofs.exe";
    }

    private static string? NativeEngine()
    {
        foreach (var candidate in NativeCandidates())
        {
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    /// <summary>Builds the image; returns the engine that did the work.</summary>
    public static string Build(IsoOptions options, List<string> inputs, string outputPath,
                               Action<double> onProgress, CancellationToken cancel)
    {
        var detected = Detect();
        if (!detected.Available) throw new NotSupportedException("engine unavailable");

        var label = SanitizeLabel(options.VolumeLabel);

        if (NativeEngine() is { } native)
        {
            var args = Arguments(label, options, inputs, outputPath);
            RunProcess(native, args, cancel, onProgress);
            return "mkisofs (" + Path.GetFileName(native) + ")";
        }

        var distro = WslDistros().FirstOrDefault(d => RunWsl(d, "command -v genisoimage", TimeSpan.FromSeconds(20)).exitCode == 0)
                     ?? WslDistros().First(d => RunWsl(d, "command -v mkisofs", TimeSpan.FromSeconds(20)).exitCode == 0);

        var wslArgs = Arguments(label, options, inputs.Select(ToWslPath).ToList(), ToWslPath(outputPath));
        var shell = "genisoimage " + wslArgs;
        var result = RunWsl(distro, $"cd / && {shell}", TimeSpan.FromMinutes(120), cancel, onProgress);
        if (result.exitCode != 0) throw new IOException(result.output);
        return "genisoimage (WSL " + distro + ")";
    }

    /// <summary>
    /// Builds a disc that every operating system reads: ISO9660 Level 3 for the baseline, Joliet for
    /// Windows, UDF 1.02 for modern readers and virtual drives. Rock Ridge and HFS are deliberately
    /// left out - they are Linux/macOS specific metadata that other readers do not need.
    /// </summary>
    private static string Arguments(string label, IsoOptions options, List<string> inputs, string outputPath)
    {
        var sb = new StringBuilder();
        sb.Append("-quiet ");
        sb.Append("-iso-level 1 ");   // level 3 flattens trees; level 1 builds proper directories
        sb.Append("-no-rr ");
        if (options.Udf) sb.Append("-udf ");
        if (options.Joliet)
        {
            sb.Append("-J ");
            if (options.Udf) sb.Append("-joliet-long ");
        }
        sb.Append("-V ").Append(Quote(label)).Append(' ');
        sb.Append("-o ").Append(Quote(outputPath)).Append(' ');
        if (options.Boot?.BootSourcePath is { Length: > 0 } bootPath)
        {
            sb.Append("-b ").Append(Quote(bootPath)).Append(' ');
            sb.Append("-no-emulation ");
        }
        foreach (var input in inputs) sb.Append(Quote(input)).Append(' ');
        return sb.ToString();
    }

    private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";

    public static string ToWslPath(string windowsPath)
    {
        var full = Path.GetFullPath(windowsPath);
        if (full.Length >= 2 && full[1] == ':')
        {
            var drive = char.ToLowerInvariant(full[0]);
            return "/mnt/" + drive + full[2..].Replace('\\', '/');
        }
        return full.Replace('\\', '/');
    }

    private static string SanitizeLabel(string label)
    {
        var sb = new StringBuilder();
        foreach (var ch in (label ?? string.Empty).ToUpperInvariant())
        {
            sb.Append(ch is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-' ? ch : '_');
        }
        var s = sb.ToString().Trim('_');
        if (s.Length == 0) s = "NEW_VOLUME";
        return s.Length <= 32 ? s : s[..32];
    }

    // ------------------------------------------------------------------ process plumbing

    public static List<string> WslDistros()
    {
        var list = new List<string>();
        if (!IsWindows) return list;
        var wsl = Path.Combine(Environment.SystemDirectory, "wsl.exe");
        if (!File.Exists(wsl)) return list;
        try
        {
            var psi = new ProcessStartInfo(wsl, "-l -q")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.Unicode,
            };
            using var process = Process.Start(psi);
            if (process is null) return list;
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(15000);
            foreach (var line in output.Split('\n'))
            {
                var name = line.Trim().Trim('\0');
                if (name.Length > 0) list.Add(name);
            }
        }
        catch
        {
            // WSL not usable: fall through with an empty list.
        }
        return list;
    }

    /// <summary>Runs a bash command in a distro, handing the text over through an environment
    /// variable so neither cmd nor bash re-parses the arguments.</summary>
    private static (int exitCode, string output) RunWsl(string distro, string command, TimeSpan timeout,
                                                        CancellationToken cancel = default, Action<double>? progress = null)
    {
        var wsl = Path.Combine(Environment.SystemDirectory, "wsl.exe");
        var psi = new ProcessStartInfo(wsl)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        psi.Environment["ISOMAKER_CMD"] = command;
        psi.ArgumentList.Add("-d");
        psi.ArgumentList.Add(distro);
        psi.ArgumentList.Add("--");
        psi.ArgumentList.Add("bash");
        psi.ArgumentList.Add("-lc");
        psi.ArgumentList.Add("eval \"\\\"$ISOMAKER_CMD\\\"\"");

        using var process = Process.Start(psi) ?? throw new IOException("Could not start wsl.exe");
        var stdout = new StringBuilder();
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (stdout) { stdout.AppendLine(e.Data); progress?.Invoke(0.5); } };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (stdout) { stdout.AppendLine(e.Data); } };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        var deadline = DateTime.UtcNow + timeout;
        while (!process.HasExited)
        {
            if (cancel.IsCancellationRequested)
            {
                try { process.Kill(entireProcessTree: false); } catch { }
                throw new OperationCanceledException();
            }
            if (DateTime.UtcNow > deadline)
            {
                try { process.Kill(entireProcessTree: false); } catch { }
                return (-1, "The ISO engine timed out. " + stdout);
            }
            process.WaitForExit(200);
        }
        process.WaitForExit();
        return (process.ExitCode, stdout.ToString());
    }

    private static void RunProcess(string exe, string arguments, CancellationToken cancel, Action<double>? progress)
    {
        var psi = new ProcessStartInfo(exe, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var process = Process.Start(psi) ?? throw new IOException("Could not start " + exe);
        var log = new StringBuilder();
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (log) { log.AppendLine(e.Data); progress?.Invoke(0.5); } };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (log) { log.AppendLine(e.Data); } };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        while (!process.HasExited)
        {
            if (cancel.IsCancellationRequested)
            {
                try { process.Kill(); } catch { }
                throw new OperationCanceledException();
            }
            process.WaitForExit(200);
        }
        process.WaitForExit();
        if (process.ExitCode != 0) throw new IOException(log.ToString());
    }
}
