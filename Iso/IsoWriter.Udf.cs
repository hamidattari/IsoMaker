using System.Text;

namespace IsoMaker.Iso;

public sealed partial class IsoWriter
{
    private const ushort TagPvd = 0x0001;
    private const ushort TagAvdp = 0x0002;
    private const ushort TagPd = 0x0005;
    private const ushort TagLvd = 0x0006;
    private const ushort TagUsd = 0x0007;
    private const ushort TagTd = 0x0008;
    private const ushort TagLvid = 0x0009;
    private const ushort TagFsd = 0x0100;
    private const ushort TagFid = 0x0101;
    private const ushort TagFe = 0x0105;

    private const ushort PartitionNumber = 0;

    // ================================================================ volume descriptors

    private void WriteUdfDescriptors()
    {
        var label = _label;

        // Extended area: BEA01 / NSR02 / TEA01
        Seek(_udfBea); _out.Write(ExtendedArea("BEA01"));
        Seek(_udfNsr); _out.Write(ExtendedArea("NSR03"));
        Seek(_udfTea); _out.Write(ExtendedArea("TEA01"));

        // Anchor at 256 pointing at the volume descriptor sequence.
        var anchor = new byte[SectorSize];
        ExtentAd(anchor, 16, _udfTd - _udfPvd + 1, _udfPvd);
        ExtentAd(anchor, 24, 0, 0);
        new UdfTag { Ident = TagAvdp, Location = _udfAnchor }.Write(anchor, 0, 0);
        Seek(_udfAnchor); _out.Write(anchor);

        // Primary volume descriptor
        var pvd = new byte[SectorSize];
        Bin.Le32(pvd, 16, 0);                        // volDescSeqNum
        Bin.Le32(pvd, 20, 1);                        // primaryVolDescNum
        Dstring(pvd, 24, 32, label);
        Bin.Le16(pvd, 56, 1);                        // volSeqNum
        Bin.Le16(pvd, 58, 1);                        // maxVolSeqNum
        Bin.Le16(pvd, 60, 2);                        // interchange level
        Bin.Le16(pvd, 62, 2);
        Bin.Le32(pvd, 64, 1);
        Bin.Le32(pvd, 68, 1);
        CharSpec(pvd, 200);
        CharSpec(pvd, 264);
        RegId(pvd, 388, "*ISOMAKER");                // application identifier
        Stamp(pvd, 420);
        RegId(pvd, 432, "*ISOMAKER");                // implementation identifier
        pvd[464] = 2;                                // implementation use: write-revision 2
        new UdfTag { Ident = TagPvd, Location = _udfPvd }.Write(pvd, 0, 0);
        Seek(_udfPvd); _out.Write(pvd);

        // Partition descriptor: one physical partition covering the whole image.
        var pd = new byte[SectorSize];
        Bin.Le32(pd, 16, 0);
        Bin.Le16(pd, 20, 1);                         // flags: allocated
        Bin.Le16(pd, 22, PartitionNumber + 1);
        RegId(pd, 24, "+NSR03");
        Bin.Le32(pd, 184, 1);                        // accessType: read-only
        Bin.Le32(pd, 188, 0);                        // partitionStartingLocation
        Bin.Le32(pd, 192, _lastSector + 1);          // partitionLength
        RegId(pd, 196, "+ISOMAKER");
        new UdfTag { Ident = TagPd, Location = _udfPd }.Write(pd, 0, 0);
        Seek(_udfPd); _out.Write(pd);

        // Logical volume descriptor
        var lvd = new byte[SectorSize];
        Bin.Le32(lvd, 16, 0);
        CharSpec(lvd, 20);
        Dstring(lvd, 84, 128, label);
        Bin.Le32(lvd, 212, SectorSize);              // logicalBlockSize
        RegId(lvd, 216, "*OSTA UDF Compliant", suffix: new byte[] { 0x02, 0x01, 0x02 });   // UDF 1.02 / ECMA 167 2nd ed
        lvd[248] = 2;                                // logicalVolContentsUse: write-revision
        var lastFid = 0u;
        foreach (var d in _dirs) lastFid = Math.Max(lastFid, d.FidSector + (d.FidBytes / SectorSize) - 1);
        Bin.Le32(lvd, 252, lastFid);                 // uniqueID of the last allocated UDF object
        Bin.Le32(lvd, 256, 6);                       // mapTableLength
        Bin.Le32(lvd, 260, 1);                       // numPartitionMaps
        RegId(lvd, 264, "*ISOMAKER");
        ExtentAd(lvd, 432, 1, _udfLvid);             // integrity sequence extent
        lvd[440] = 1;                                // type 1 partition map
        lvd[441] = 6;
        Bin.Le16(lvd, 442, 1);                       // volSeqNum
        Bin.Le16(lvd, 444, PartitionNumber + 1);
        new UdfTag { Ident = TagLvd, Location = _udfLvd }.Write(lvd, 0, 432 - 16);
        Seek(_udfLvd); _out.Write(lvd);

        // Unallocated space descriptor (nothing to report)
        var usd = new byte[SectorSize];
        Bin.Le32(usd, 16, 0);
        Bin.Le32(usd, 20, 0);
        new UdfTag { Ident = TagUsd, Location = _udfUsd }.Write(usd, 0, 0);
        Seek(_udfUsd); _out.Write(usd);

        // Terminating descriptor
        var td = new byte[SectorSize];
        new UdfTag { Ident = TagTd, Location = _udfTd }.Write(td, 0, 0);
        Seek(_udfTd); _out.Write(td);

        // Logical volume integrity descriptor: closed, one partition, no free space.
        var lvid = new byte[SectorSize];
        Stamp(lvid, 16);
        Bin.Le32(lvid, 28, 1);                       // integrityType: close
        ExtentAd(lvid, 32, 0, 0);
        Bin.Le32(lvid, 72, 2);                       // logicalVolContentsUse: write-revision
        Bin.Le32(lvid, 80, 1);                       // numOfPartitions
        Bin.Le32(lvid, 84, 0);                       // lengthOfImpUse
        Bin.Le32(lvid, 88, 0);                       // freeSpaceTable[0]
        Bin.Le32(lvid, 92, _lastSector + 1);         // sizeTable[0]
        new UdfTag { Ident = TagLvid, Location = _udfLvid }.Write(lvid, 0, 0);
        Seek(_udfLvid); _out.Write(lvid);
    }

    private static byte[] ExtendedArea(string standardId)
    {
        var b = new byte[SectorSize];
        b[0] = 0;
        Encoding.ASCII.GetBytes(standardId).CopyTo(b, 1);
        b[6] = 1;
        return b;
    }

    private static void ExtentAd(byte[] b, int at, uint length, uint location)
    {
        Bin.Le32(b, at, length);
        Bin.Le32(b, at + 4, location);
    }

    private static void Dstring(byte[] b, int at, int size, string text)
    {
        var encoded = Encoding.ASCII.GetBytes(text);
        var len = Math.Min(encoded.Length, size - 1);
        if (len <= 0) return;
        b[at] = 8;                                    // CS0 compression, 8-bit characters
        encoded.AsSpan(0, len).CopyTo(b.AsSpan(at + 1));
    }

    private static void CharSpec(byte[] b, int at)
    {
        b[at] = 0;                                    // CS0
        Array.Clear(b, at + 1, 63);
    }

    private static void RegId(byte[] b, int at, string ident, byte[]? suffix = null)
    {
        b[at] = 0;
        Array.Clear(b, at + 1, 23);
        var bytes = Encoding.ASCII.GetBytes(ident);
        bytes.AsSpan(0, Math.Min(23, bytes.Length)).CopyTo(b.AsSpan(at + 1));
        Array.Clear(b, at + 24, 8);
        suffix?.AsSpan(0, Math.Min(8, suffix.Length)).CopyTo(b.AsSpan(at + 24));
    }

    private static void Stamp(byte[] b, int at)
    {
        var now = DateTime.Now;
        Bin.Le16(b, at, 0x1000);                      // type 1 (local time)
        Bin.Le16(b, at + 2, (ushort)now.Year);
        b[at + 4] = (byte)now.Month;
        b[at + 5] = (byte)now.Day;
        b[at + 6] = (byte)now.Hour;
        b[at + 7] = (byte)now.Minute;
        b[at + 8] = (byte)now.Second;
        b[at + 9] = (byte)(now.Millisecond / 10);
        b[at + 10] = (byte)((now.Millisecond % 10) * 100);
        b[at + 11] = 0;
    }

    private static void ShortAd(byte[] b, int at, uint length, uint sector)
    {
        Bin.Le32(b, at, length);
        Bin.Le32(b, at + 4, sector);
    }

    private static void LongAd(byte[] b, int at, uint length, uint sector)
    {
        // long_ad is 16 bytes: extLength(4) extLocation.logicalBlockNum(4)
        // extLocation.partitionReferenceNum(2) impUse(6) = the ICB the entry points at.
        Bin.Le32(b, at, length);
        Bin.Le32(b, at + 4, sector);
        Bin.Le16(b, at + 8, PartitionNumber);
        Array.Clear(b, at + 10, 6);
    }

    // ================================================================ metadata (FSD, FEs, FIDs)

    private static bool IsAllSame(byte[] data, int at, int length)
    {
        for (var i = at + 1; i < at + length; i++)
        {
            if (data[i] != data[at]) return false;
        }
        return true;
    }

    private static uint FeBytes(CatDir d)
    {
        var entries = d.Children.Count + d.Files.Count;
        return Bin.Sectors(176 + 4 + 16L * entries) * SectorSize;
    }

    private void WriteUdfMetadata()
    {
        WriteFileSetDescriptor();
        foreach (var dir in _dirs)
        {
            WriteDirectoryObjects(dir);
            foreach (var f in dir.Files) WriteFileEntry(f);
        }
    }

    private void WriteFileSetDescriptor()
    {
        var fsd = new byte[SectorSize];
        Stamp(fsd, 16);                                                     // recordingDateAndTime
        Bin.Le16(fsd, 28, 3);                                               // interchange levels
        Bin.Le16(fsd, 30, 3);
        Bin.Le32(fsd, 32, 1);                                               // charSetList: CS0
        Bin.Le32(fsd, 36, 1);
        Bin.Le32(fsd, 40, 0);                                               // fileSetNum
        Bin.Le32(fsd, 44, 0);                                               // fileSetDescNum
        CharSpec(fsd, 48);                                                  // logical vol ident char set
        Dstring(fsd, 112, 128, _label);                                     // logical vol identifier
        CharSpec(fsd, 240);                                                 // file set char set
        Dstring(fsd, 304, 32, _label);                                      // file set identifier
        Dstring(fsd, 336, 32, string.Empty);                                // copyright file
        Dstring(fsd, 368, 32, string.Empty);                                // abstract file
        LongAd(fsd, 416, SectorSize, _rootCat.FeSector);                     // root directory ICB
        RegId(fsd, 432, "*ISOMAKER");                                       // domain identifier
        LongAd(fsd, 464, 0, 0);                                             // next extent
        LongAd(fsd, 480, 0, 0);                                             // stream directory ICB
        new UdfTag { Ident = TagFsd, Location = _udfFsd }.Write(fsd, 0, 0);

        Seek(_udfFsd);
        _out.Write(fsd);
    }

    private void WriteDirectoryObjects(CatDir dir)
    {
        var entries = dir.Children.Count + dir.Files.Count;
        var fe = new byte[FeBytes(dir) / SectorSize * SectorSize];

        // Directory file entry. Its allocation descriptors are: the directory data
        // (FIDs) first, then one short_ad per contained file, in the same order.
        Bin.Le64(fe, 56, dir.FidBytes);                          // informationLength
        Bin.Le64(fe, 64, dir.FidBytes / SectorSize);              // logicalBlocksRecorded
        FillCommonEntryFields(fe, 4 /* directory */, dir.Parent?.FeSector ?? dir.FeSector, entries);
        Bin.Le32(fe, 164, (uint)(16 * entries));                  // lengthAllocDescs
        ShortAd(fe, 176, dir.FidBytes, dir.FidSector);
        var adPos = 176 + 16;
        foreach (var f in dir.Files)
        {
            ShortAd(fe, adPos, (uint)f.Source.Length, f.Source.Length == 0 ? 0u : f.UdfSector);
            adPos += 16;
        }
        new UdfTag { Ident = TagFe, Location = dir.FeSector }.Write(fe, 0, 0);

        Seek(dir.FeSector);
        _out.Write(fe);

        // File identifier descriptors: one parent entry, then each child directory and file.
        var fid = new byte[dir.FidBytes];
        var pos = 0;

        void Put(string name, byte characteristics, uint icbLength, uint icbSector, uint uniqueId, bool isParent)
        {
            var nameBytes = string.IsNullOrEmpty(name) ? Array.Empty<byte>() : Encoding.BigEndianUnicode.GetBytes(name);
            var rec = new byte[38 + 40 + nameBytes.Length + (nameBytes.Length % 2)];
            Bin.Le16(rec, 16, 1);                                 // fileVersionNum
            rec[18] = characteristics;
            rec[19] = (byte)nameBytes.Length;
            LongAd(rec, 20, icbLength, icbSector);                // the object this name points at
            Bin.Le16(rec, 36, 40);                                // lengthOfImpUse
            Bin.Le32(rec, 20, icbLength);                         // ICB extent length (bytes)

            // ECMA-167 4/14.4.5 implementation use: parent FID, (unused), children stream,
            // unique ID of this object, characteristics and flags, UDF 1.02 view.
            const int imp = 38;
            rec[imp + 0] = 3;                                     // implementation use length hint
            Bin.Le64(rec, imp + 24, uniqueId);                    // uniqueID of the object
            if (isParent) rec[imp + 32] = 4;                      // parent ICB characteristics: directory
            Bin.Le32(rec, imp + 34, isParent ? 1u : 0u);          // FID flags: byte 0 = Parent
            nameBytes.CopyTo(rec, 78);
            new UdfTag { Ident = TagFid, Location = dir.FidSector }.Write(rec, 0, 0);

            if (pos == 0)
            {
                // A reader that also walks this area as an ISO9660 directory (known to happen with
                // "LD 4:spoiled") would stop at a zero record length or skip it as padding. Keep the
                // leading bytes non-zero; the CRC length is what UDF consumers actually verify.
                while (rec[0] == 0 || IsAllSame(rec, 0, 32)) rec[0] = (byte)(rec[0] + 1);
            }

            rec.CopyTo(fid, pos);
            pos += rec.Length;
        }

        var parent = dir.Parent ?? dir;
        Put(dir.UdfName, 0x0A /* directory + parent */, FeBytes(parent), parent.FeSector, parent.FeSector, true);

        foreach (var c in dir.Children.OrderBy(c => c.UdfName, StringComparer.Ordinal))
        {
            Put(c.UdfName, 0x02, FeBytes(c), c.FeSector, c.FeSector, false);
        }
        foreach (var f in dir.Files.OrderBy(f => f.UdfName, StringComparer.Ordinal))
        {
            Put(f.UdfName, 0x00, SectorSize, f.UdfUnique, f.UdfUnique, false);
        }

        Seek(dir.FidSector);
        _out.Write(fid);
    }

    private void WriteFileEntry(CatFile f)
    {
        var fe = new byte[SectorSize];
        Bin.Le64(fe, 56, (ulong)f.Source.Length);                 // informationLength
        Bin.Le64(fe, 64, Bin.Sectors(f.Source.Length));           // logicalBlocksRecorded
        FillCommonEntryFields(fe, 5 /* regular file */, f.Home.FeSector, 0);
        Bin.Le32(fe, 164, 16);
        ShortAd(fe, 176, (uint)f.Source.Length, f.Source.Length == 0 ? 0u : f.UdfSector);
        new UdfTag { Ident = TagFe, Location = f.UdfUnique }.Write(fe, 0, 192);

        Seek(f.UdfUnique);
        _out.Write(fe);
    }

    /// <summary>Everything a file entry carries that does not depend on the object's size.</summary>
    private static void FillCommonEntryFields(byte[] fe, byte fileType, uint parentSector, int maxEntries)
    {
        Bin.Le32(fe, 16, 0);                                      // priorRecordedNumDirectEntries
        Bin.Le16(fe, 20, 4);                                      // strategyType: 4 (undefined)
        Bin.Le16(fe, 22, 0);                                      // strategyParameter
        Bin.Le16(fe, 24, (ushort)Math.Max(1, maxEntries));
        fe[26] = 0;                                               // reserved
        fe[27] = fileType;
        Bin.Le32(fe, 28, parentSector);                           // parentICB location
        Bin.Le16(fe, 32, PartitionNumber);
        Bin.Le16(fe, 34, 0);                                      // flags: short allocation descriptors
        Bin.Le32(fe, 36, 0);                                      // uid
        Bin.Le32(fe, 40, 0);                                      // gid
        Bin.Le32(fe, 44, 0x1FFF);                                 // permissions
        Bin.Le16(fe, 48, 1);                                      // fileLinkCount
        fe[50] = 0;                                               // recordFormat
        fe[51] = 0;                                               // recordDisplayAttributes
        Bin.Le32(fe, 52, 0);                                      // recordLength
        Stamp(fe, 72);                                            // accessTime
        Stamp(fe, 84);                                            // modificationTime
        Stamp(fe, 96);                                            // attrTime
        Bin.Le32(fe, 108, 1);                                     // checkpoint
        Bin.Le32(fe, 112, 0);                                     // extendedAttrICB: length 0
        Bin.Le32(fe, 116, 0xFFFFFFFF);                            //   ...no extent
        Bin.Le16(fe, 120, PartitionNumber);
        RegId(fe, 128, "*ISOMAKER");                              // impIdent
    }
}


