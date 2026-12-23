using System.Buffers.Binary;
using System.Text;

namespace IsoMaker.Iso;

/// <summary>Small helpers shared by the three file-system trees.</summary>
internal static class Bin
{
    public static void Le16(byte[] b, int at, ushort v) { b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); }
    public static void Le32(byte[] b, int at, uint v)
    {
        b[at] = (byte)v; b[at + 1] = (byte)(v >> 8); b[at + 2] = (byte)(v >> 16); b[at + 3] = (byte)(v >> 24);
    }
    public static void Le64(byte[] b, int at, ulong v)
    {
        for (var i = 0; i < 8; i++) b[at + i] = (byte)(v >> (8 * i));
    }

    public static void Be16(byte[] b, int at, ushort v) { b[at] = (byte)(v >> 8); b[at + 1] = (byte)v; }
    public static void Be32(byte[] b, int at, uint v)
    {
        b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v;
    }

    /// <summary>ECMA-119 7.3.3 both-endian 32-bit.</summary>
    public static void LeBe32(byte[] b, int at, uint v)
    {
        Le32(b, at, v);
        Be32(b, at + 4, v);
    }

    /// <summary>ECMA-119 7.2.3 both-endian 16-bit: little-endian then big-endian, exactly four bytes.</summary>
    public static void LeBe16(byte[] b, int at, ushort v)
    {
        b[at] = (byte)v;
        b[at + 1] = (byte)(v >> 8);
        b[at + 2] = (byte)(v >> 8);
        b[at + 3] = (byte)v;
    
    }

    public static uint Sectors(long bytes) => (uint)((bytes + 2047) / 2048);

    public static string Ascii(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var ch in s) sb.Append(ch <= 0x7E && ch >= 0x20 ? ch : '_');
        return sb.ToString();
    }
}

/// <summary>CRC used by UDF (ECMA-167 3/7.2.3): CRC-CCITT, polynomial 0x1021, initial value all ones.</summary>
internal static class Crc167
{
    private static readonly ushort[] Table = Build();

    private static ushort[] Build()
    {
        var t = new ushort[256];
        for (var i = 0; i < 256; i++)
        {
            var crc = (ushort)(i << 8);
            for (var bit = 0; bit < 8; bit++)
            {
                crc = (ushort)((crc & 0x8000) != 0 ? ((crc << 1) ^ 0x1021) & 0xFFFF : (crc << 1) & 0xFFFF);
            }
            t[i] = crc;
        }
        return t;
    }

    public static ushort Compute(ReadOnlySpan<byte> data)
    {
        var crc = (ushort)0xFFFF;
        foreach (var b in data)
        {
            crc = (ushort)((crc >> 8) ^ Table[(byte)((crc ^ b) & 0xFF)]);
        }
        return crc;
    }
}

/// <summary>Descriptor tag (ECMA-167 3/7.2) for anything written by this tool.</summary>
internal sealed class UdfTag
{
    public ushort Ident { get; init; }
    public uint Location { get; init; }
    public ushort Serial { get; init; }

    /// <summary>Writes the tag in place; the CRC covers the bytes after the tag.</summary>
    public void Write(byte[] sector, int at, int crcLength)
    {
        if (crcLength <= 0) crcLength = sector.Length - at - 16;   // descriptor extends to the end of the record
        Bin.Le16(sector, at, Ident);
        Bin.Le16(sector, at + 2, 3);           // descriptor version / UDF 1.02
        sector[at + 4] = 0;                    // tag checksum (filled last)
        sector[at + 5] = 0;
        Bin.Le16(sector, at + 6, Serial);
        Bin.Le16(sector, at + 8, 0);           // descriptor CRC (filled next)
        Bin.Le16(sector, at + 10, (ushort)crcLength);
        Bin.Le32(sector, at + 12, Location);

        var crc = Crc167.Compute(sector.AsSpan(at + 16, crcLength));
        Bin.Le16(sector, at + 8, crc);

        var sum = 0;
        for (var i = 0; i < 16; i++) sum += sector[at + i];
        sector[at + 4] = (byte)(sum & 0xFF);
    }
}

