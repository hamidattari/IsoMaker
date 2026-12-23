using IsoMaker.Iso;

namespace IsoMaker;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length > 0)
        {
            switch (args[0].ToLowerInvariant())
            {
                case "--install":
                    return ShellMenu.Install(Environment.ProcessPath ?? Application.ExecutablePath);
                case "--uninstall":
                    return ShellMenu.Uninstall();
                case "--make-icon":
                    var iconOut = Path.Combine(Environment.CurrentDirectory, "IsoMaker.ico");
                    IconMaker.SaveIco(iconOut, 16, 24, 32, 48, 64, 128, 256);
                    Console.WriteLine("wrote " + iconOut);
                    return 0;
                case "--refresh-shell":
                    return ShellMenu.NotifyShell();
                case "--menu-check":
                    Console.WriteLine(ShellMenu.DescribeRegistration());
                    return ShellMenu.IsInstalled() ? 0 : 1;
                case "--installed":
                    var installed = ShellMenu.IsInstalled();
                    Console.WriteLine(installed ? "installed" : "not installed");
                    return installed ? 0 : 1;
                case "--engine":
                    var engine = IsoEngine.Detect();
                    Console.WriteLine($"engine: {engine.Name} - {engine.Description}");
                    return 0;
            }
        }

        var cli = args.Any(a => a.Equals("--cli", StringComparison.OrdinalIgnoreCase) ||
                                a.Equals("-c", StringComparison.OrdinalIgnoreCase));
        if (cli)
        {
            return Cli.Run(args.Where(a => !a.StartsWith("--cli", StringComparison.OrdinalIgnoreCase)).ToArray());
        }

        // Explorer runs this command once per selected item. The first process opens the
        // window; the others hand their paths to it so only one window appears.
        var guiArgs = args.Where(a => !a.StartsWith("-", StringComparison.Ordinal)).ToArray();
        if (!SingleInstance.IsFirstInstance())
        {
            if (SingleInstance.TrySend(guiArgs)) return 0;
        }

        ApplicationConfiguration.Initialize();
        var form = new MainForm(UnpackArguments(guiArgs));
        SingleInstance.StartServer(form.PostPaths);
        Application.Run(form);
        return 0;
    }

    /// <summary>
    /// Turns whatever Explorer delivered into the list of selected paths.
    /// Explorer's single-list form is one argument whose items are separated by commas, each item
    /// possibly wrapped in quotes ("C:\a.jpg","C:\b.jpg"). Other callers pass separate arguments.
    /// A single item therefore yields exactly one path, even when it contains spaces.
    /// </summary>
    private static IEnumerable<string> UnpackArguments(string[] args)
    {
        foreach (var arg in args)
        {
            foreach (var item in SplitOneArgument(arg))
            {
                if (item.Length > 0) yield return item;
            }
        }
    }

    private static IEnumerable<string> SplitOneArgument(string arg)
    {
        var text = arg.Trim();
        if (text.Length == 0) yield break;

        var items = new List<string>();
        var current = new System.Text.StringBuilder();

        void Flush()
        {
            var item = current.ToString().Trim().Trim('"').Trim();
            if (item.Length > 0) items.Add(item);
            current.Clear();
        }

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (ch == '"')
            {
                // A quote only starts or ends an item when it is not the last character.
                if (i == 0 || i == text.Length - 1) continue;
                current.Append(ch);
                continue;
            }
            if (ch == ',')
            {
                Flush();
                continue;
            }
            current.Append(ch);
        }
        Flush();

        foreach (var item in items) yield return item;
    }

    /// <summary>Parses a command line exactly as Explorer would deliver it, for testing.</summary>
    public static List<string> ParseForTest(string[] args) => UnpackArguments(args).ToList();
}

