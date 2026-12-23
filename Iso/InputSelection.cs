namespace IsoMaker.Iso;

/// <summary>What the user dropped on the window (or passed on the command line).</summary>
public sealed class InputSelection
{
    public List<string> Files { get; } = new();
    public List<string> Folders { get; } = new();

    public bool IsEmpty => Files.Count == 0 && Folders.Count == 0;

    public void Add(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        var full = Path.GetFullPath(path.Trim('"'));
        if (Directory.Exists(full))
        {
            if (!Folders.Contains(full, StringComparer.OrdinalIgnoreCase)) Folders.Add(full);
        }
        else if (File.Exists(full))
        {
            if (!Files.Contains(full, StringComparer.OrdinalIgnoreCase)) Files.Add(full);
        }
    }

    /// <summary>
    /// Builds the folder tree the image will contain.
    /// One folder: its contents become the image root. Several items: each is kept under its own name,
    /// like dragging them onto a blank disc.
    /// </summary>
    /// <summary>
    /// Lays the selection out in a temporary folder that mirrors what the disc should contain,
    /// and returns that folder. External engines get a single root, so their trees survive:
    /// one folder keeps its contents at the root, anything else keeps each item by name.
    /// Files are hard-linked where possible so nothing is copied twice.
    /// </summary>
    public SourceDir Stage(out string stagingRoot, out List<string> skipped)
    {
        skipped = new List<string>();
        stagingRoot = Path.Combine(Path.GetTempPath(), "IsoMaker-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stagingRoot);

        if (Folders.Count == 1 && Files.Count == 0)
        {
            // Contents of the chosen folder become the disc root.
            Mirror(Folders[0], stagingRoot, skipped);
        }
        else if (Folders.Count == 1 && Files.Count > 0)
        {
            Mirror(Folders[0], stagingRoot, skipped);
            foreach (var file in Files) LinkFile(file, stagingRoot, skipped);
        }
        else
        {
            foreach (var folder in Folders)
            {
                var target = Path.Combine(stagingRoot, Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)));
                Directory.CreateDirectory(target);
                Mirror(folder, target, skipped);
            }
            foreach (var file in Files) LinkFile(file, stagingRoot, skipped);
        }

        // The SourceDir view is only used by the built-in writer, which reads the staged files.
        var root = new SourceDir(Path.GetFileName(stagingRoot), null);
        AddFolderContents(stagingRoot, root, skipped);
        return root;
    }

    private static void Mirror(string sourceFolder, string targetFolder, List<string> skipped)
    {
        foreach (var file in Directory.EnumerateFiles(sourceFolder))
        {
            LinkFile(file, targetFolder, skipped);
        }
        foreach (var sub in Directory.EnumerateDirectories(sourceFolder))
        {
            var info = new DirectoryInfo(sub);
            if (info.Attributes.HasFlag(FileAttributes.ReparsePoint)) { skipped.Add(sub); continue; }
            var target = Path.Combine(targetFolder, info.Name);
            Directory.CreateDirectory(target);
            Mirror(sub, target, skipped);
        }
    }

    private static void LinkFile(string file, string targetFolder, List<string> skipped)
    {
        var name = Path.GetFileName(file);
        if (!IsoWriter.IsIsoCompatibleName(name)) { skipped.Add(file); return; }
        var target = Path.Combine(targetFolder, name);
        var source = new FileInfo(file);
        if (!source.Exists) { skipped.Add(file); return; }
        try
        {
            File.Copy(file, target, overwrite: true);
        }
        catch (Exception ex)
        {
            skipped.Add(file + " (" + ex.Message + ")");
        }
    }

    public SourceDir BuildTree(out List<string> skipped)
    {
        skipped = new List<string>();
        SourceDir root;

        if (Folders.Count == 1 && Files.Count == 0)
        {
            var folder = Folders[0];
            root = new SourceDir(Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)), null);
            AddFolderContents(folder, root, skipped);
        }
        else
        {
            root = new SourceDir("root", null);
            if (Folders.Count == 1)
            {
                AddFolderContents(Folders[0], root, skipped);
            }
            else
            {
                foreach (var folder in Folders) AddFolder(folder, root, skipped);
            }
            foreach (var file in Files)
            {
                if (!IsoWriter.IsIsoCompatibleName(Path.GetFileName(file))) { skipped.Add(file); continue; }
                var info = new FileInfo(file);
                root.Files.Add(new SourceFile
                {
                    Name = Path.GetFileName(file),
                    DiskPath = file,
                    Length = info.Exists ? info.Length : 0,
                    LastWriteLocal = info.Exists ? info.LastWriteTime : DateTime.Now,
                });
            }
        }

        return root;
    }

    private static void AddFolderContents(string folder, SourceDir target, List<string> skipped)
    {
        AddFiles(folder, target, skipped);
        foreach (var sub in Directory.EnumerateDirectories(folder).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            AddFolder(sub, target, skipped);
        }
    }

    private static void AddFolder(string folderPath, SourceDir parent, List<string> skipped)
    {
        var info = new DirectoryInfo(folderPath);
        if (info.Attributes.HasFlag(FileAttributes.ReparsePoint)) { skipped.Add(folderPath); return; }
        var dir = parent.GetOrAdd(info.Name);
        AddFiles(folderPath, dir, skipped);
        foreach (var sub in Directory.EnumerateDirectories(folderPath).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            AddFolder(sub, dir, skipped);
        }
    }

    private static void AddFiles(string folderPath, SourceDir target, List<string> skipped)
    {
        foreach (var file in Directory.EnumerateFiles(folderPath).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            var info = new FileInfo(file);
            var name = Path.GetFileName(file);
            if (!IsoWriter.IsIsoCompatibleName(name)) { skipped.Add(file); continue; }
            target.Files.Add(new SourceFile
            {
                Name = name,
                DiskPath = file,
                Length = info.Length,
                LastWriteLocal = info.LastWriteTime,
            });
        }
    }

    /// <summary>Best guess for a volume label: the folder name, or the common folder of the files.</summary>
    public string SuggestLabel()
    {
        string candidate;
        if (Folders.Count == 1) candidate = Path.GetFileName(Path.TrimEndingDirectorySeparator(Folders[0]));
        else if (Files.Count == 1) candidate = Path.GetFileNameWithoutExtension(Files[0]);
        else if (Files.Count > 1) candidate = Path.GetFileName(Path.GetDirectoryName(Files[0]) ?? string.Empty);
        else candidate = "NEW_VOLUME";
        return LabelSanitizer(candidate);
    }

    private static string LabelSanitizer(string candidate)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var ch in candidate.ToUpperInvariant())
        {
            sb.Append(ch is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-' ? ch : '_');
        }
        var s = sb.ToString().Trim('_');
        if (s.Length == 0) s = "NEW_VOLUME";
        return s.Length <= 32 ? s : s[..32];
    }
}

public static class BootFinder
{
    /// <summary>Turns a file the user picked into an El Torito boot image, guessing the media type.</summary>
    public static BootImage? FromFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
        var data = File.ReadAllBytes(path);
        ushort mediaType = 0;
        if (data.Length == 1_440 * 1024 || data.Length == 2_880 * 1024 / 2) mediaType = 12;
        return new BootImage { Data = data, MediaType = mediaType, BootSourcePath = Path.GetFullPath(path) };
    }

    public static string? GuessIn(string folder)
    {
        foreach (var candidate in new[] { "etfsboot.com", "cdboot.bin", "boot.img", "boot.bin", "eltorito.img", "loader.bin" })
        {
            var p = Path.Combine(folder, candidate);
            if (File.Exists(p)) return p;
        }
        var boot = Path.Combine(folder, "boot");
        if (Directory.Exists(boot))
        {
            foreach (var name in new[] { "etfsboot.com", "cdboot.bin", "loader.bin" })
            {
                var p = Path.Combine(boot, name);
                if (File.Exists(p)) return p;
            }
        }
        return null;
    }
}
