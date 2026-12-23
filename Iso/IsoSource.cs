namespace IsoMaker.Iso;

/// <summary>One file to place in the image.</summary>
public sealed class SourceFile
{
    public required string Name { get; init; }       // leaf name inside the image
    public required string DiskPath { get; init; }   // where it is read from
    public required long Length { get; init; }
    public DateTime LastWriteLocal { get; init; }
}

/// <summary>One directory to place in the image.</summary>
public sealed class SourceDir
{
    public SourceDir(string name, SourceDir? parent)
    {
        Name = name;
        Parent = parent;
    }

    public string Name { get; }
    public SourceDir? Parent { get; }
    public List<SourceFile> Files { get; } = new();
    public List<SourceDir> Dirs { get; } = new();

    public SourceDir GetOrAdd(string name)
    {
        foreach (var d in Dirs)
        {
            if (string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase)) return d;
        }
        var created = new SourceDir(name, this);
        Dirs.Add(created);
        return created;
    }

    public IEnumerable<SourceDir> Walk()
    {
        yield return this;
        foreach (var d in Dirs)
        {
            foreach (var sub in d.Walk()) yield return sub;
        }
    }
}

public sealed class IsoOptions
{
    public string VolumeLabel { get; set; } = "NEW_VOLUME";

    /// <summary>UDF 1.02 trees (long paths, Unicode). What modern optical readers and virtual drives use.</summary>
    public bool Udf { get; set; } = true;

    /// <summary>Joliet trees for readers that do not understand UDF.</summary>
    public bool Joliet { get; set; } = true;

    /// <summary>Optional El Torito boot image.</summary>
    public BootImage? Boot { get; set; }
}

public sealed class BootImage
{
    public required byte[] Data { get; init; }

    /// <summary>0 = no emulation, 12 = 1.2 MB floppy emulation.</summary>
    public ushort MediaType { get; init; }

    /// <summary>File the boot image came from; needed when an external engine builds the disc.</summary>
    public string? BootSourcePath { get; init; }
}