using System.Text;

namespace IsoMaker.Iso;

/// <summary>
/// Writes a hybrid optical image: ISO9660 Level 3 (primary), Joliet (long names for older
/// readers), UDF 1.02 (Unicode + long paths, used by modern readers and virtual CD/DVD
/// drives) and an optional El Torito boot record.
///
/// Everything is laid out in a planning pass first, so descriptors can be written once
/// with their final sector numbers, and the file bodies are streamed in the middle.
/// </summary>
public sealed partial class IsoWriter
{
    private const int SectorSize = 2048;

    private readonly IsoOptions _opt;
    private readonly SourceDir _root;
    private readonly Stream _out;

    private readonly List<CatFile> _files = new();
    private string _label = "NEW_VOLUME";
    private readonly List<CatDir> _dirs = new();
    private readonly byte[] _zero = new byte[1 << 20];
    private readonly byte[] _copy = new byte[1 << 20];

    private CatDir _rootCat = null!;

    private uint _isoPrimary = 16, _isoJoliet = 17, _isoTerm;
    private uint _isoPvdPathL, _isoPvdPathM, _jolietPathL, _jolietPathM;
    private uint _isoDirStart, _jolietDirStart, _fileStart;
    private uint _udfBea, _udfNsr, _udfTea, _udfAnchor;
    private uint _udfPvd, _udfPd, _udfLvd, _udfUsd, _udfTd, _udfLvid, _udfFsd;
    private uint _udfFeRootStart, _udfFidRootStart, _udfTotalSectors;
    private uint _bootCatSector;
    private uint _lastSector;

    public long FileBytes { get; private set; }
    public long ImageBytes => _lastSector == 0 ? 0 : (_lastSector + 1L) * SectorSize;

    public IsoWriter(SourceDir root, IsoOptions options, Stream output)
    {
        _root = root;
        _opt = options;
        _out = output;
    }

    public void Write(CancellationToken cancel, Action<double, string>? progress)
    {
        progress?.Invoke(0.02, "Planning the image");
        _label = NormalizeLabel(_opt.VolumeLabel);
        BuildCatalog(cancel);
        if (_opt.Udf) PlanUdf();
        else PlanIsoOnly();

        progress?.Invoke(0.08, "Writing volume descriptors");
        WriteIsoDescriptors();
        if (_opt.Udf) WriteUdfDescriptors();

        progress?.Invoke(0.12, "Writing directories");
        WriteIsoDirectories();
        if (_opt.Udf) WriteUdfMetadata();

        progress?.Invoke(0.18, "Copying files");
        CopyFileBodies(cancel, p => progress?.Invoke(0.18 + 0.80 * p, "Copying files"));

        progress?.Invoke(0.99, "Finishing");
        _out.Flush();
        if (_out.Length > ImageBytes) _out.SetLength(ImageBytes);
    }

    // ================================================================ catalog

    private sealed class CatFile
    {
        public required SourceFile Source { get; init; }
        public required string IsoName { get; init; }
        public required string JolietName { get; init; }
        public required string UdfName { get; init; }
        public required CatDir Home { get; init; }
        public uint Sector { get; set; }
        public uint UdfSector { get; set; }
        public uint UdfUnique { get; set; }
    }

    private sealed class CatDir
    {
        public required string Name { get; init; }
        public required string IsoName { get; init; }
        public required string JolietName { get; init; }
        public required string UdfName { get; init; }
        public required CatDir? Parent { get; init; }
        public List<CatDir> Children { get; } = new();
        public List<CatFile> Files { get; } = new();
        public ushort IsoNumber { get; set; }
        public ushort IsoParentNumber { get; set; }
        public uint IsoDirSector { get; set; }
        public uint IsoDirBytes { get; set; }
        public uint JolietDirSector { get; set; }
        public uint JolietDirBytes { get; set; }
        public uint FeSector { get; set; }
        public uint FidSector { get; set; }
        public uint FidBytes { get; set; }
    }

    private void BuildCatalog(CancellationToken cancel)
    {
        var usedIso = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        CatDir Build(SourceDir src, CatDir? parent)
        {
            cancel.ThrowIfCancellationRequested();
            var dir = new CatDir
            {
                Name = src.Name,
                IsoName = UniqueIso(src.Name, usedIso, true),
                JolietName = LongName(src.Name),
                UdfName = src.Name,
                Parent = parent,
            };
            foreach (var f in src.Files)
            {
                var ext = Path.GetExtension(f.Name);
                var stem = ext.Length > 0 ? f.Name[..^ext.Length] : f.Name;
                var cat = new CatFile
                {
                    Source = f,
                    IsoName = UniqueIso(stem + ext, usedIso, false),
                    JolietName = LongName(f.Name),
                    UdfName = f.Name,
                    Home = dir,
                };
                dir.Files.Add(cat);
                _files.Add(cat);
                FileBytes += f.Length;
            }
            foreach (var child in src.Dirs) dir.Children.Add(Build(child, dir));
            return dir;
        }

        _rootCat = Build(_root, null);

        var queue = new Queue<CatDir>();
        queue.Enqueue(_rootCat);
        while (queue.Count > 0)
        {
            var d = queue.Dequeue();
            _dirs.Add(d);
            foreach (var c in d.Children.OrderBy(c => c.IsoName, StringComparer.Ordinal)) queue.Enqueue(c);
        }
        for (var i = 0; i < _dirs.Count; i++)
        {
            var d = _dirs[i];
            d.IsoNumber = (ushort)(i + 1);
            d.IsoParentNumber = d.Parent?.IsoNumber ?? 1;
        }

        foreach (var d in _dirs)
        {
            long iso = 34 + 34;   // "." and ".." have no pad byte
            foreach (var c in d.Children) iso += RecordLength(c.IsoName.Length);
            foreach (var f in d.Files) iso += RecordLength(f.IsoName.Length + 2);
            d.IsoDirBytes = Bin.Sectors(iso) * SectorSize;

            long jol = RecordLength(1) + RecordLength(1);   // Joliet identifier for "." is 2 bytes
            foreach (var c in d.Children) jol += RecordLength(Encoding.Unicode.GetByteCount(c.JolietName));
            foreach (var f in d.Files) jol += RecordLength(Encoding.Unicode.GetByteCount(f.JolietName));
            d.JolietDirBytes = Bin.Sectors(jol) * SectorSize;
        }

        static uint RecordLength(int nameLength) => nameLength == 1 ? 34u : (uint)(33 + nameLength + (nameLength % 2 == 0 ? 1 : 0));
    }

    public static bool IsIsoCompatibleName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return false;
        foreach (var ch in name)
        {
            if (ch < 0x20 || ch == '/' || ch == '\\') return false;
        }
        return true;
    }

    private static string LabelText(string label, bool joliet)
    {
        var sb = new StringBuilder();
        foreach (var ch in label)
        {
            sb.Append(joliet ? ch : (ch is >= (char)0x20 and <= (char)0x7E ? char.ToUpperInvariant(ch) : '_'));
        }
        return sb.ToString();
    }

    private static string NormalizeLabel(string label)
    {
        var sb = new StringBuilder();
        var trimmed = (label ?? string.Empty).Trim();
        if (trimmed.Length == 0) return "NEW_VOLUME";
        foreach (var ch in trimmed)
        {
            if (ch < 0x20) continue;
            sb.Append(ch);
        }
        var s = sb.ToString();
        return s.Length <= 32 ? s : s[..32];
    }

    private static string LongName(string name)
    {
        var sb = new StringBuilder();
        foreach (var ch in name)
        {
            sb.Append(ch is '/' or '\\' ? '_' : ch);
        }
        var s = sb.ToString().Trim();
        if (s.Length == 0) s = "_";
        return s.Length <= 103 ? s : s[..103];
    }

    private static string UniqueIso(string name, Dictionary<string, int> used, bool isDir)
    {
        var sb = new StringBuilder();
        foreach (var ch in name.ToUpperInvariant())
        {
            sb.Append(ch is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '.' or '-' or '$' or '!' ? ch : '_');
        }
        var stem = sb.ToString();
        if (stem.Length == 0) stem = "FILE";
        if (used.TryAdd(stem, 0)) return stem;

        var dot = isDir ? -1 : stem.LastIndexOf('.');
        var ext = dot > 0 ? stem[dot..] : "";
        if (ext.Length > 8) ext = ext[..8];
        var basePart = dot > 0 ? stem[..dot] : stem;
        for (var i = 1; i < 1_000_000; i++)
        {
            var suffix = "~" + i;
            var keep = Math.Max(1, 30 - ext.Length - suffix.Length);
            var candidate = basePart[..Math.Min(basePart.Length, keep)] + suffix + ext;
            if (used.TryAdd(candidate, 0)) return candidate;
        }
        throw new InvalidOperationException("Too many similarly named entries: " + name);
    }

    // ================================================================ planning

    private void PlanUdf()
    {
        uint s = 16;

        // Sector 16 must be the ISO9660 primary descriptor for any reader that treats this
        // as a CD; the UDF extended area follows it, then the rest of both descriptor sets.
        _isoPrimary = s++;
        if (_opt.Joliet) _isoJoliet = s++;
        _udfBea = s++; _udfNsr = s++; _udfTea = s++;

        _isoPvdPathL = s++; _isoPvdPathM = s++;
        if (_opt.Joliet) { _jolietPathL = s++; _jolietPathM = s++; }
        _isoTerm = s++;
        _udfAnchor = s++;

        _udfPvd = s++;
        _udfPd = s++;
        _udfLvd = s++;
        _udfUsd = s++;
        _udfTd = s++;
        _udfLvid = s++;
        _udfFsd = s++;
        _bootCatSector = s++;
        if (_opt.Boot is not null) s += Bin.Sectors(_opt.Boot.Data.Length) + 1;

        _isoDirStart = s;
        foreach (var d in _dirs) (d.IsoDirSector, s) = (s, s + d.IsoDirBytes / SectorSize);
        _jolietDirStart = s;
        foreach (var d in _dirs) (d.JolietDirSector, s) = (s, s + d.JolietDirBytes / SectorSize);

        _udfFeRootStart = s;
        foreach (var d in _dirs)
        {
            d.FeSector = s;
            var allocEntries = d.Children.Count + d.Files.Count;
            s += Bin.Sectors(176 + 4 + 16L * allocEntries);
        }

        _udfFidRootStart = s;
        foreach (var d in _dirs)
        {
            long bytes = 40;
            foreach (var c in d.Children) bytes += 38 + Encoding.Unicode.GetByteCount(c.UdfName);
            foreach (var f in d.Files) bytes += 38 + Encoding.Unicode.GetByteCount(f.UdfName);
            d.FidSector = s;
            d.FidBytes = Bin.Sectors(bytes) * SectorSize;
            s += d.FidBytes / SectorSize;
        }

        _fileStart = s;
        uint unique = 0x1000;
        foreach (var d in _dirs)
        {
            foreach (var f in d.Files)
            {
                f.UdfSector = s;
                f.Sector = s;
                f.UdfUnique = ++unique;
                s += Bin.Sectors(f.Source.Length);
            }
        }

        _udfTotalSectors = s;
        _lastSector = s - 1;
    }

    private void PlanIsoOnly()
    {
        uint s = 16;
        _isoPrimary = s++;
        if (_opt.Joliet) _isoJoliet = s++;
        _isoPvdPathL = s++; _isoPvdPathM = s++;
        if (_opt.Joliet) { _jolietPathL = s++; _jolietPathM = s++; }
        _isoTerm = s++;

        _isoDirStart = s;
        foreach (var d in _dirs) (d.IsoDirSector, s) = (s, s + d.IsoDirBytes / SectorSize);
        _jolietDirStart = s;
        foreach (var d in _dirs) (d.JolietDirSector, s) = (s, s + d.JolietDirBytes / SectorSize);

        _fileStart = s;
        foreach (var f in _files) { f.Sector = s; s += Bin.Sectors(f.Source.Length); }
        _lastSector = s - 1;
    }
}



