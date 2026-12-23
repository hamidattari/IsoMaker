using System.Text;

namespace IsoMaker.Iso;

/// <summary>Field-by-field dump of a volume descriptor set, for comparing two images.</summary>
public static class IsoPvdDump
{
    private const int SectorSize = 2048;

    public static string Dump(byte[] data)
    {
        var sb = new StringBuilder();
        for (var sector = 16; sector < 24; sector++)
        {
            var o = sector * SectorSize;
            if (o + 6 > data.Length) break;
            var type = data[o];
            var id = Encoding.ASCII.GetString(data, o + 1, 5);
            if (id is not "CD001" and not "BEA01" and not "NSR02" and not "NSR03" and not "TEA01") break;
            sb.AppendLine($"sector {sector}: type {type} id '{id}' version {data[o + 6]}");
            if (type != 1 && type != 2) continue;

            sb.AppendLine($"  system id      [{Ascii(data, o + 8, 32)}]");
            sb.AppendLine($"  volume id      [{Ascii(data, o + 40, 32)}]");
            sb.AppendLine($"  space (LE/BE)  {BitConverter.ToUInt32(data, o + 80)} / {BitConverter.ToUInt32(data, o + 84)}");
            sb.AppendLine($"  set size       {BitConverter.ToUInt16(data, o + 120)}/{BitConverter.ToUInt16(data, o + 122)}");
            sb.AppendLine($"  seq number     {BitConverter.ToUInt16(data, o + 124)}/{BitConverter.ToUInt16(data, o + 126)}");
            sb.AppendLine($"  block size     {BitConverter.ToUInt16(data, o + 128)}/{BitConverter.ToUInt16(data, o + 130)}");
            sb.AppendLine($"  path table sz  {BitConverter.ToUInt32(data, o + 132)}/{BitConverter.ToUInt32(data, o + 136)}");
            sb.AppendLine($"  L path         {BitConverter.ToUInt32(data, o + 140)}  opt {BitConverter.ToUInt32(data, o + 144)}");
            sb.AppendLine($"  M path         {BitConverter.ToUInt32(data, o + 148)}  opt {BitConverter.ToUInt32(data, o + 152)}");
            sb.AppendLine($"  root rec       len {data[o + 156]} ext {BitConverter.ToUInt32(data, o + 158)} size {BitConverter.ToUInt32(data, o + 166)} flags {data[o + 181]:X2}");
            sb.AppendLine($"  vol set id     [{Ascii(data, o + 190, 128).TrimEnd()}]");
            sb.AppendLine($"  publisher      [{Ascii(data, o + 318, 128).TrimEnd()}]");
            sb.AppendLine($"  preparer       [{Ascii(data, o + 446, 128).TrimEnd()}]");
            sb.AppendLine($"  application    [{Ascii(data, o + 574, 128).TrimEnd()}]");
            sb.AppendLine($"  created        [{Ascii(data, o + 813, 17)}]");
            sb.AppendLine($"  modified       [{Ascii(data, o + 830, 17)}]");
            sb.AppendLine($"  expires        [{Ascii(data, o + 847, 17)}]");
            sb.AppendLine($"  effective      [{Ascii(data, o + 864, 17)}]");
            sb.AppendLine($"  fs version     {data[o + 881]}");
            if (type == 2) sb.AppendLine($"  escape         {data[o + 88]:X2} {data[o + 89]:X2} {data[o + 90]:X2} {data[o + 91]:X2}");
        }

        // path table sanity
        var pathSector = BitConverter.ToUInt32(data, 16 * SectorSize + 140);
        if (pathSector > 0 && pathSector * SectorSize < data.Length)
        {
            var p = (int)pathSector * SectorSize;
            var nameLength = data[p];
            var parent = BitConverter.ToUInt16(data, p + 6);
            sb.AppendLine($"L path table at {pathSector}: first entry name length {nameLength}, extent {BitConverter.ToUInt32(data, p + 2)}, parent {parent}");
        }
        var mPathSector = BitConverter.ToUInt32(data, 16 * SectorSize + 148);
        if (mPathSector > 0 && mPathSector * SectorSize < data.Length)
        {
            var p = (int)mPathSector * SectorSize;
            sb.AppendLine($"M path table at {mPathSector}: first entry name length {data[p]}, extent BE {Be32(data, p + 2)}, parent {Be16(data, p + 6)}");
        }
        return sb.ToString();
    }

    private static string Ascii(byte[] data, int at, int length)
    {
        var sb = new StringBuilder();
        for (var i = at; i < at + length && i < data.Length; i++)
        {
            var ch = data[i];
            sb.Append(ch >= 0x20 && ch < 0x7F ? (char)ch : '.');
        }
        return sb.ToString();
    }

    private static uint Be32(byte[] d, int at) =>
        (uint)(d[at] << 24 | d[at + 1] << 16 | d[at + 2] << 8 | d[at + 3]);

    private static ushort Be16(byte[] d, int at) => (ushort)(d[at] << 8 | d[at + 1]);
}