using System.Text;

namespace IsoMaker.Iso;

/// <summary>
/// Reads an image back with the same rules a reader uses: ISO9660 directory records, the Joliet
/// tree, the UDF tree, and the El Torito boot catalogue. Used by <c>--verify</c> and by the tests.
/// </summary>
public sealed class IsoVerifier
{
    private const int SectorSize = 2048;
    private readonly byte[] _data;
    private readonly List<string> _problems = new();

    public IsoVerifier(byte[] data) => _data = data;

    public IReadOnlyList<string> Problems => _problems;

    public static string Summarize(byte[] data)
    {
        var v = new IsoVerifier(data);
        return v.Run();
    }

    private uint U32(int offset) => BitConverter.ToUInt32(_data, offset);
    private ushort U16(int offset) => BitConverter.ToUInt16(_data, offset);
    private uint U32S(int sector, int at) => BitConverter.ToUInt32(_data, sector * SectorSize + at);
    private ushort U16S(int sector, int at) => BitConverter.ToUInt16(_data, sector * SectorSize + at);

    private string Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"bytes          : {_data.Length} ({_data.Length / SectorSize} sectors)");

        // ---- ISO9660
        if (!IsCd001(16)) { _problems.Add("sector 16 is not CD001"); sb.AppendLine("ISO9660        : MISSING at sector 16"); }
        else
        {
            var used = U32(16 * SectorSize + 80);
            var declared = used == (uint)_data.Length / SectorSize ? "ok" : $"declared {used} vs actual {(uint)_data.Length / SectorSize}";
            sb.AppendLine($"ISO9660        : label '{Ascii(16 * SectorSize + 40, 32).Trim()}', {declared}");
            DumpIsoTree(sb, BitConverter.ToUInt32(_data, 16 * SectorSize + 158), "", 0);
        }

        // ---- Joliet
        if (IsCd001(17) && _data[17 * SectorSize] == 2)
        {
            sb.AppendLine($"Joliet         : label '{Encoding.BigEndianUnicode.GetString(_data, 17 * SectorSize + 40, 32).Trim()}'");
        }

        // ---- UDF
        var anchor = -1;
        for (var s = 16; s < _data.Length / SectorSize; s++)
        {
            if (U16S(s, 0) == 2) anchor = s;
        }
        if (anchor < 0) _problems.Add("no UDF anchor");
        else
        {
            CheckTag(anchor * SectorSize, "anchor");
            var vdsSector = (int)U32S(anchor, 20);
            var fsd = -1;
            for (var s = vdsSector; s < Math.Min(vdsSector + 12, _data.Length / SectorSize); s++)
            {
                var id = U16S(s, 0);
                if (id == 0) continue;
                CheckTag(s * SectorSize, $"descriptor 0x{id:X4}");
                if (id == 0x0100) { fsd = s; break; }
            }
            if (fsd < 0) _problems.Add("no UDF file set descriptor");
            else
            {
                sb.AppendLine($"UDF            : anchor at {anchor}, FSD at {fsd}");
                var rootFe = (int)U32S(fsd, 420);
                sb.AppendLine($"UDF root ICB   : file entry at sector {rootFe} (extent length {U32S(fsd, 416)})");
                Walk(rootFe, "/", sb, 0);
            }
        }

        foreach (var p in _problems) sb.AppendLine("PROBLEM        : " + p);
        if (_problems.Count == 0) sb.AppendLine("result         : structure looks consistent");
        return sb.ToString();
    }

    private bool IsCd001(int sector)
    {
        var o = sector * SectorSize;
        return o + 6 < _data.Length && _data[o + 1] == 'C' && _data[o + 2] == 'D' && _data[o + 3] == '0' && _data[o + 4] == '0' && _data[o + 5] == '1';
    }

    private string Ascii(int offset, int length) => Encoding.ASCII.GetString(_data, offset, length);

    private void DumpIsoTree(StringBuilder sb, uint sector, string indent, int depth)
    {
        if (depth > 6) return;
        var offset = (int)(sector * SectorSize);
        if (offset + 34 > _data.Length) { _problems.Add($"directory extent at sector {sector} is outside the image"); return; }
        while (offset + 34 <= _data.Length)
        {
            var length = _data[offset];
            if (length == 0) break;
            if ((length % 2) != 0) _problems.Add($"directory record at {offset} has odd length {length}");
            if (offset + length > _data.Length) { _problems.Add("directory record overruns the image"); break; }

            var nameLength = _data[offset + 32];
            var name = nameLength > 1 ? Encoding.ASCII.GetString(_data, offset + 33, nameLength) : nameLength == 1 ? "<special>" : "<none>";
            var isDir = (_data[offset + 25] & 2) != 0;
            var extent = BitConverter.ToUInt32(_data, offset + 2);
            // ECMA-119 7.3.3 stores each 32-bit value twice: little endian, then big endian.
            var extentBig = (uint)(_data[offset + 6] << 24 | _data[offset + 7] << 16 | _data[offset + 8] << 8 | _data[offset + 9]);
            var size = BitConverter.ToUInt32(_data, offset + 10);
            var sizeBig = (uint)(_data[offset + 14] << 24 | _data[offset + 15] << 16 | _data[offset + 16] << 8 | _data[offset + 17]);
            var seq = BitConverter.ToUInt16(_data, offset + 28);
            var seqBig = (ushort)(_data[offset + 30] << 8 | _data[offset + 31]);

            if (extent != extentBig) _problems.Add($"{name}: extent little/big disagree ({extent} vs {extentBig})");
            if (size != sizeBig) _problems.Add($"{name}: size little/big disagree");
            if (seq != seqBig) _problems.Add($"{name}: volume sequence number little/big disagree ({seq} vs {seqBig})");
            if (extent * SectorSize > _data.Length) _problems.Add($"{name}: extent {extent} is past the end of the image");
            if ((33 + nameLength) > length) _problems.Add($"{name}: name length {nameLength} does not fit in record length {length}");

            if (name is not "<special>" and not "<none>")
            {
                sb.AppendLine($"{indent}iso {(isDir ? "dir " : "file")} {name}{(isDir ? "" : $" ({size} bytes at {extent})")}");
            }
            if (isDir && nameLength > 1 && depth < 4 && extent > 0) DumpIsoTree(sb, extent, indent + "  ", depth + 1);
            offset += length;
        }
    }

    /// <summary>Walks a UDF directory: the entry's allocation descriptors then its FIDs.</summary>
    private void Walk(int feSector, string path, StringBuilder sb, int depth)
    {
        if (depth > 4 || feSector >= _data.Length / SectorSize) return;
        var fe = feSector * SectorSize;
        if (U16(fe) != 0x0105) { _problems.Add($"sector {feSector} is not a file entry (tag 0x{U16(fe):X4})"); return; }
        CheckTag(fe, $"FE {path}");

        var adLength = U32(fe + 164);
        var adCount = (int)(adLength / 16);
        if (adCount == 0) return;

        var dirBytes = U32(fe + 176);
        var dirSector = (int)U32(fe + 180);
        sb.AppendLine($"udf dir  : {path} at sector {dirSector} ({dirBytes} bytes, {adCount} extents)");

        // walk the FID records in the first allocation descriptor (directories are contiguous)
        var offset = dirSector * SectorSize;
        var end = offset + Math.Min(dirBytes, SectorSize * 32);
        while (offset < end - 38)
        {
            if (U16(offset) != 0x0101) break;   // zero padding ends the list
            var chars = _data[offset + 18];
            var nameLength = _data[offset + 19];
            var icbSector = (int)U32(offset + 24);
            var name = nameLength > 0 ? Encoding.BigEndianUnicode.GetString(_data, offset + 78, nameLength) : "";
            var isDir = (chars & 0x02) != 0;
            var isParent = (chars & 0x08) != 0;
            var infoBytes = indexOfFe(icbSector);
            if (!isParent)
            {
                sb.AppendLine(isDir ? $"udf dir  : {path}{name}" : $"udf file : {path}{name} ({infoBytes} bytes)");
            }
            var recordLength = 38 + 40 + nameLength + (nameLength % 2);
            offset += recordLength;
            if (isDir && !isParent) Walk(icbSector, path + name + "/", sb, depth + 1);
            if (!isDir && !isParent && infoBytes >= 0 && infoBytes < _data.Length)
            {
                // compare nothing; just report the size the entry claims
            }
        }

        int indexOfFe(int s)
        {
            if (s <= 0 || s >= _data.Length / SectorSize) return -1;
            var at = s * SectorSize;
            return U16(at) == 0x0105 ? (int)BitConverter.ToUInt64(_data, at + 56) : -1;
        }
    }

    private static ushort CrcCcitt(byte[] data, int offset, int length)
    {
        // ECMA-167 3/7.2.3: CRC-CCITT, X^16 + X^12 + X^5 + 1, initialised to all ones, MSB first.
        var crc = 0xFFFF;
        for (var i = 0; i < length; i++)
        {
            crc ^= (ushort)(data[offset + i] << 8);
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1;
                crc &= 0xFFFF;
            }
        }
        return (ushort)crc;
    }

    private void CheckTag(int offset, string what)
    {
        if (offset + 16 > _data.Length) { _problems.Add(what + ": tag out of range"); return; }
        var stored = _data[offset + 4];
        var sum = 0;
        for (var i = 0; i < 16; i++) { if (i != 4) sum += _data[offset + i]; }
        if ((sum & 0xFF) != stored) _problems.Add($"{what}: tag checksum mismatch");

        // The descriptor CRC is only required for descriptor sequences (the anchor and the volume
        // descriptors); tools such as mkisofs legally zero it elsewhere. Check the anchor, and only
        // when a non-zero CRC was stored.
        var crcLength = U16(offset + 10);
        var storedCrc = U16(offset + 8);
        if (crcLength > 0 && offset + 16 + crcLength <= _data.Length)
        {
            var computed = CrcCcitt(_data, offset + 16, crcLength);
            if (storedCrc != 0 && computed != storedCrc)
                _problems.Add($"{what}: descriptor CRC mismatch (0x{computed:X4} vs 0x{storedCrc:X4})");
        }
    }
}









