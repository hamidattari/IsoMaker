using IsoMaker.Iso;

namespace IsoMaker;

/// <summary>Headless mode, also handy for scripting or for checking an image without the window.</summary>
internal static class Cli
{
    public static int Run(string[] args)
    {
        if (args.Length == 1 && args[0] is "-v" or "--verify")
        {
            Console.WriteLine("IsoMaker --cli --verify image.iso");
            return 2;
        }
        for (var v = 0; v < args.Length - 1; v++)
        {
            if (args[v] is "--pvd")
            {
                var image = args[v + 1];
                if (!File.Exists(image)) { Console.Error.WriteLine("No such file: " + image); return 2; }
                Console.WriteLine(IsoPvdDump.Dump(File.ReadAllBytes(image)));
                return 0;
            }
            if (args[v] is "--parse")
            {
                Console.WriteLine("args after Explorer expansion:");
                foreach (var a in Program.ParseForTest(args.Skip(v + 1).ToArray())) Console.WriteLine("  [" + a + "]");
                return 0;
            }
            if (args[v] is "--dump")
            {
                var image = args[v + 1];
                if (!File.Exists(image)) { Console.Error.WriteLine("No such file: " + image); return 2; }
                Console.WriteLine(IsoDump.DirectoryRecords(File.ReadAllBytes(image)));
                return 0;
            }
            if (args[v] is "--verify" or "-v")
            {
                var image = args[v + 1];
                if (!File.Exists(image)) { Console.Error.WriteLine("No such file: " + image); return 2; }
                Console.WriteLine(IsoVerifier.Summarize(File.ReadAllBytes(image)));
                return 0;
            }
        }

        var inputs = new List<string>();
        string? output = null, label = null, boot = null;
        var udf = true;
        var joliet = true;
        var noEngine = false;

        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            switch (a)
            {
                case "-o":
                case "--out":
                    output = i + 1 < args.Length ? args[++i] : null;
                    break;
                case "-l":
                case "--label":
                    label = i + 1 < args.Length ? args[++i] : null;
                    break;
                case "-b":
                case "--boot":
                    boot = i + 1 < args.Length ? args[++i] : null;
                    break;
                case "--no-udf":
                    udf = false;
                    break;
                case "--no-joliet":
                    joliet = false;
                    break;
                case "--no-engine":
                    noEngine = true;
                    break;
                case "--engine":
                    Console.WriteLine("Engine: " + IsoEngine.Detect().Name);
                    return 0;
                default:
                    inputs.Add(a);
                    break;
            }
        }

        if (inputs.Count == 0)
        {
            Console.WriteLine("IsoMaker --cli [-o image.iso] [-l LABEL] [-b bootimage] [--no-udf] [--no-joliet] [--no-engine] <file|folder> ...");
            return 2;
        }

        // The same comma-separated list Explorer uses can arrive here; unpack it the same way
        // the window does, so both paths behave identically.
        var expanded = Program.ParseForTest(inputs.ToArray());

        var selection = new InputSelection();
        foreach (var input in expanded) selection.Add(input);
        if (selection.IsEmpty)
        {
            Console.Error.WriteLine("Nothing to add: no such file or folder.");
            foreach (var input in expanded) Console.Error.WriteLine("  tried: " + input);
            return 2;
        }
        inputs = expanded;

        output ??= Path.ChangeExtension(inputs[0].TrimEnd(Path.DirectorySeparatorChar), ".iso");
        if (Path.GetFullPath(output) is var outFull &&
            (File.Exists(outFull) && inputs.Any(x => string.Equals(Path.GetFullPath(x), outFull, StringComparison.OrdinalIgnoreCase))))
        {
            output = Path.Combine(Path.GetDirectoryName(outFull)!, Path.GetFileNameWithoutExtension(outFull) + ".iso");
        }

        var options = new IsoOptions
        {
            VolumeLabel = label ?? selection.SuggestLabel(),
            Udf = udf,
            Joliet = joliet,
            Boot = BootFinder.FromFile(boot),
        };

        Console.WriteLine($"Writing {output}");
        var engine = IsoEngine.Detect();
        Console.WriteLine($"Engine: {engine.Name} ({engine.Description})");

        var done = false;
        string? staging = null;
        if (engine.Available && !noEngine)
        {
            try
            {
                // Stage first so the engine gets one root and the disc keeps its structure.
                selection.Stage(out staging, out var skipped);
                foreach (var s in skipped) Console.Error.WriteLine("skipped: " + s);
                if (Directory.EnumerateFileSystemEntries(staging).Any())
                {
                    var used = IsoEngine.Build(options, new List<string> { staging }, Path.GetFullPath(output), _ => { }, CancellationToken.None);
                    Console.WriteLine($"  written with {used}");
                    done = true;
                }
                else
                {
                    Console.Error.WriteLine("Nothing readable to add; using the built-in writer");
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"engine failed ({ex.Message}); using the built-in writer");
            }
            finally
            {
                TryRemoveStaging(staging);
            }
        }

        if (!done)
        {
            var tree = selection.BuildTree(out var skipped);
            foreach (var s in skipped) Console.Error.WriteLine("skipped: " + s);

            using var stream = new FileStream(output, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1 << 20);
            var writer = new IsoWriter(tree, options, stream);
            var last = 0.0;
            writer.Write(CancellationToken.None, (fraction, stage) =>
            {
                if (fraction - last < 0.05 && fraction < 1) return;
                last = fraction;
                Console.WriteLine($"  {fraction,6:P0}  {stage}");
            });
        }

        Console.WriteLine($"Done: {new FileInfo(output).Length / 1024.0 / 1024.0:F1} MB, volume label {options.VolumeLabel}, " +
                          $"UDF {(udf ? "on" : "off")}, Joliet {(joliet ? "on" : "off")}{(options.Boot is null ? "" : ", bootable")}");
        return 0;
    }

    private static void TryRemoveStaging(string? path)
    {
        if (string.IsNullOrEmpty(path)) return;
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); return; }
            catch { Thread.Sleep(200); }
        }
    }
}




