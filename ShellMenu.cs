using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace IsoMaker;

/// <summary>
/// Registers "Make ISO with IsoMaker" on the Explorer context menu, per user (HKCU), so no
/// administrator rights are needed and nothing is system-wide.
///
/// Explorer starts a static verb once per selected item. IsoMaker handles that in Program.cs:
/// the first process opens the window, every later process forwards its path to the first one
/// through a named pipe and exits, so a multi-selection arrives in ONE window.
/// </summary>
internal static class ShellMenu
{
    private const string VerbName = "IsoMaker";
    private const string LegacyVerbName = "IsoMaker.Multi";
    private const string MenuText = "Make ISO with IsoMaker";
    private const string Classes = @"Software\Classes";
    private static readonly string[] Targets = { "*", "Directory", "Drive" };

    /// <summary>CLSID of the shell drop-target proxy. Older builds wrongly registered it here;
    /// it is removed so Explorer stops trying to activate IsoMaker as a COM server.</summary>
    private const string LegacyDropTargetClsid = "60254CA5-953B-11CF-8C96-00AA00B8708C";

    public static int Install(string exePath)
    {
        if (!File.Exists(exePath))
        {
            Console.Error.WriteLine("Executable not found: " + exePath);
            return 1;
        }

        try
        {
            RemoveOld();
            foreach (var target in Targets) AddVerb(target, exePath);
        }
        catch (UnauthorizedAccessException ex)
        {
            Console.Error.WriteLine("Could not write the menu entry: " + ex.Message);
            Console.Error.WriteLine("Run this once from a normal (not sandboxed) terminal: IsoMaker.exe --install");
            return 1;
        }
        catch (System.Security.SecurityException ex)
        {
            Console.Error.WriteLine("The registry refused access: " + ex.Message);
            return 1;
        }

        Console.WriteLine("Installed: right-click files or folders in Explorer -> \"" + MenuText + "\"");
        Console.WriteLine("Several selected files open in one window.");
        return 0;
    }

    private static void AddVerb(string classRoot, string exePath)
    {
        var basePath = $@"{Classes}\{classRoot}\shell\{VerbName}";
        using (var key = Registry.CurrentUser.CreateSubKey(basePath, writable: true)
                         ?? throw new UnauthorizedAccessException("cannot create " + basePath))
        {
            key.SetValue("MUIVerb", MenuText);
            key.SetValue("Icon", exePath + ",0");
            // Player lets the verb show and run for many selected items (Explorer calls it per item).
            key.SetValue("MultiSelectModel", "Player");
            key.DeleteValue("DropTarget", throwOnMissingValue: false);
        }

        using var cmd = Registry.CurrentUser.CreateSubKey(basePath + @"\command", writable: true);
        cmd?.SetValue(string.Empty, $"\"{exePath}\" \"%1\"");
    }

    private static void RemoveOld()
    {
        foreach (var target in Targets)
        {
            Registry.CurrentUser.DeleteSubKeyTree($@"{Classes}\{target}\shell\{VerbName}", throwOnMissingSubKey: false);
            Registry.CurrentUser.DeleteSubKeyTree($@"{Classes}\{target}\shell\{LegacyVerbName}", throwOnMissingSubKey: false);
        }
        Registry.CurrentUser.DeleteSubKeyTree($@"{Classes}\CLSID\{{{LegacyDropTargetClsid}}}", throwOnMissingSubKey: false);
        using var approve = Registry.CurrentUser.OpenSubKey(
            @"Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData\Shell\ApprovedShellExtensions", writable: true);
        approve?.DeleteValue("{" + LegacyDropTargetClsid + "}", throwOnMissingValue: false);
    }

    public static int Uninstall()
    {
        RemoveOld();
        Console.WriteLine("Removed the IsoMaker context-menu entry.");
        return 0;
    }

    public static bool IsInstalled()
    {
        foreach (var target in Targets)
        {
            using var key = Registry.CurrentUser.OpenSubKey($@"{Classes}\{target}\shell\{VerbName}\command");
            if (key?.GetValue(string.Empty) is not string) return false;
        }
        return true;
    }

    public static string DescribeRegistration()
    {
        var lines = new List<string>();
        foreach (var target in Targets)
        {
            using var key = Registry.CurrentUser.OpenSubKey($@"{Classes}\{target}\shell\{VerbName}\command");
            var command = key?.GetValue(string.Empty) as string;
            lines.Add($"{target,-10}: {(command is null ? "not registered" : command)}");
        }
        return string.Join(Environment.NewLine, lines);
    }

    /// <summary>Asks Explorer to reload its menus without terminating explorer.exe.</summary>
    public static int NotifyShell()
    {
        try
        {
            SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0x0000 /* SHCNF_IDLIST */, IntPtr.Zero, IntPtr.Zero);
            Console.WriteLine("Shell notified; open a new Explorer window to see the menu entry.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Could not notify the shell: " + ex.Message);
            return 1;
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Auto)]
    private static extern void SHChangeNotify(int eventId, int flags, IntPtr item1, IntPtr item2);
}
