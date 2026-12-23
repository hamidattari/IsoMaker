using System.Text;

namespace IsoMaker.Iso;

/// <summary>Dumps the on-disk structures of an image side by side, for diagnosing readers' complaints.</summary>
public static class IsoDump
{
    private const int SectorSize = 2048;

    public static string DirectoryRecords(byte[] data)
    {
        var sb = new StringBuilder();
        var pvd = 16 * SectorSize;
        var rootSector = BitConverter.ToUInt32(data, pvd + 158);
        var rootLength = BitConverter.ToUInt32(data, pvd + 166);
        sb.AppendLine($"PVD at 16: root dir sector {rootSector}, length {rootLength}");
        sb.AppendLine($"PVD volume space: {BitConverter.ToUInt32(data, pvd + 80)} sectors, image has {data.Length / SectorSize}");

        Dump(data, rootSector, "/", sb, 0);
        return sb.ToString();
    }

    private static void Dump(byte[] data, uint sector, string path, StringBuilder sb, int depth)
    {
        if (depth > 3) return;
        var offset = (int)sector * SectorSize;
        var guard = 0;
        while (offset + 33 < data.Length && guard++ < 200)
        {
            var length = data[offset];
            if (length == 0) break;
            if (offset + length > data.Length) { sb.AppendLine($"  RECORD OVERRUNS IMAGE at {offset}"); break; }

            var nameLength = data[offset + 32];
            var name = nameLength > 1 ? Encoding.ASCII.GetString(data, offset + 33, nameLength) : nameLength == 1 ? (data[offset + 33] == 0 ? "." : "..") : "<none>";
            var extent = BitConverter.ToUInt32(data, offset + 2);
            var extentBe = BitConverter.ToUInt32(data, offset + 6);
            var size = BitConverter.ToUInt32(data, offset + 10);
            var sizeBe = BitConverter.ToUInt32(data, offset + 14);
            var date = BitConverter.ToUInt16(data, offset + 18);
            var flags = data[offset + 25];
            var unit = data[offset + 26];
            var gap = data[offset + 27];
            var vseq = BitConverter.ToUInt16(data, offset + 28);
            var vseqBe = BitConverter.ToUInt16(data, offset + 30);

            sb.AppendLine($"  rec@{offset} len={length} name='{name}' ({nameLength}) ext={extent}/{extentBe} size={size}/{sizeBe} " +
                          $"date={date:X4} flags={flags:X2} unit={unit} gap={gap} vseq={vseq}/{vseqBe}" +
                          (length % 2 != 0 ? " <-- ODD LENGTH" : "") +
                          (extent != extentBe ? " <-- EXT MISMATCH" : "") +
                          (size != sizeBe ? " <-- SIZE MISMATCH" : "") +
                          (vseq != vseqBe ? " <-- VSEQ MISMATCH" : ""));

            if ((flags & 2) != 0 && name is not "." and not ".." && length > 33)
            {
                Dump(data, extent, path + name + "/", sb, depth + 1);
            }
            else if ((flags & 2) != 0 && (name == "." || name == "..") && depth < 3 && path.EndsWith("/") && name == "..")
            {
                // do not recurse into the parent record
            }
            offset += length;
        }
    }
}