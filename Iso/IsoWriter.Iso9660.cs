using System.Text;

namespace IsoMaker.Iso;

public sealed partial class IsoWriter
{
    // ================================================================ ISO9660 descriptors

    private void WriteIsoDescriptors()
    {
        Seek(_isoPrimary); _out.Write(BuildVolumeDescriptor(1, false));
        if (_opt.Joliet) { Seek(_isoJoliet); _out.Write(BuildVolumeDescriptor(2, true)); }

        var br = new byte[SectorSize];
        br[0] = 0;                                              // boot record
        Encoding.ASCII.GetBytes("CD001").CopyTo(br, 1);
        br[6] = 1;
        Encoding.ASCII.GetBytes("EL TORITO SPECIFICATION").CopyTo(br, 7);
        Bin.Le32(br, 71, _opt.Boot is null ? 0u : _bootCatSector);
        if (_opt.Boot is not null) { Seek(_isoTerm - 1); _out.Write(br); }

        var term = new byte[SectorSize];
        term[0] = 255;
        Encoding.ASCII.GetBytes("CD001").CopyTo(term, 1);
        term[6] = 1;
        Seek(_isoTerm); _out.Write(term);

        WritePathTable(_isoPvdPathL, false, true);
        WritePathTable(_isoPvdPathM, false, false);
        if (_opt.Joliet)
        {
            WritePathTable(_jolietPathL, true, true);
            WritePathTable(_jolietPathM, true, false);
        }
    }

    private byte[] BuildVolumeDescriptor(byte type, bool joliet)
    {
        var b = new byte[SectorSize];
        b[0] = type;
        Encoding.ASCII.GetBytes("CD001").CopyTo(b, 1);
        b[6] = 1;

        var label = LabelText(_label, joliet);
        Array.Fill(b, (byte)0x20, 40, 32);
        if (joliet)
        {
            b[88] = 0x25; b[89] = 0x2F; b[90] = 0x43; b[91] = 0x40;   // %/C@ : UCS-2 level 1
            Encoding.BigEndianUnicode.GetBytes(label).CopyTo(b, 40);
        }
        else
        {
            Encoding.ASCII.GetBytes(label).CopyTo(b, 40);
        }

        Bin.LeBe32(b, 80, _lastSector + 1);             // volume space size in sectors
        Bin.LeBe16(b, 120, 1);                          // volume set size
        Bin.LeBe16(b, 124, 1);                          // volume sequence number
        Bin.LeBe16(b, 128, SectorSize);                 // logical block size
        var pathSize = (uint)(8 + _dirs.Count * 8);
        Bin.LeBe32(b, 132, Bin.Sectors(pathSize));      // path table size (both tables)
        Bin.Le32(b, 140, joliet ? _jolietPathL : _isoPvdPathL);
        Bin.Le32(b, 148, joliet ? _jolietPathM : _isoPvdPathM);

        var root = _rootCat;
        WriteRootRecord(b, 156, joliet ? root.JolietDirSector : root.IsoDirSector,
                              joliet ? root.JolietDirBytes : root.IsoDirBytes);

        // Volume set identifier, publisher, preparer and the file identifiers carry no meaning here;
        // like genisoimage, leave them as zeroes rather than padding with spaces.
        Array.Clear(b, 190, 8 + 128 + 128);
        Array.Clear(b, 702, 37);
        Array.Clear(b, 739, 37);
        Array.Clear(b, 776, 37);

        // Application identifier: padded with spaces like every mastering tool does.
        Array.Fill(b, (byte)0x20, 574, 128);
        Encoding.ASCII.GetBytes("ISOMAKER").CopyTo(b, 574 + 6);

        var now = DateTime.Now;
        WriteStamp17(b, 813, now);
        WriteStamp17(b, 830, now);
        WriteStamp17(b, 847, now);
        WriteStamp17(b, 864, now);
        b[881] = 1;                                                 // file structure version
        return b;
    }

    private static void WriteRootRecord(byte[] b, int at, uint sector, uint length)
    {
        b[at] = 34;
        b[at + 1] = 0;
        Bin.LeBe32(b, at + 2, sector);
        Bin.LeBe32(b, at + 10, length);
        WriteStamp7(b, at + 18, DateTime.Now);
        b[at + 25] = 2;                                             // directory
        Bin.LeBe16(b, at + 28, 1);
        b[at + 32] = 1;
        b[at + 33] = 0;
    }

    private static void WriteStamp7(byte[] b, int at, DateTime t)
    {
        b[at] = (byte)Math.Clamp(t.Year - 1900, 0, 255);
        b[at + 1] = (byte)t.Month;
        b[at + 2] = (byte)t.Day;
        b[at + 3] = (byte)t.Hour;
        b[at + 4] = (byte)t.Minute;
        b[at + 5] = (byte)t.Second;
        b[at + 6] = 0;
    }

    private static void WriteStamp17(byte[] b, int at, DateTime t)
    {
        var s = $"{t.Year:D4}{t.Month:D2}{t.Day:D2}{t.Hour:D2}{t.Minute:D2}{t.Second:D2}00";
        Encoding.ASCII.GetBytes(s).CopyTo(b, at);
        b[at + 16] = 0;
    }

    // ================================================================ path tables

    private void WritePathTable(uint position, bool joliet, bool littleEndian)
    {
        var ms = new MemoryStream();
        foreach (var d in _dirs)
        {
            // ISO9660 path tables only ever use the 8.3 names; Joliet uses the same numbering.
            // ECMA-119 9.4: the root entry has a single 0x00 identifier, so its name length is 1.
            var name = d.Parent is null ? new byte[] { 0 } : Encoding.ASCII.GetBytes(d.IsoName);
            var rec = new byte[8 + name.Length + (name.Length % 2)];
            rec[0] = (byte)name.Length;
            rec[1] = 0;
            var sector = joliet ? d.JolietDirSector : d.IsoDirSector;
            if (littleEndian)
            {
                Bin.Le32(rec, 2, sector);
                Bin.Le16(rec, 6, d.IsoParentNumber);
            }
            else
            {
                Bin.Be32(rec, 2, sector);
                Bin.Be16(rec, 6, d.IsoParentNumber);
            }
            name.CopyTo(rec, 8);
            ms.Write(rec);
        }
        var data = ms.ToArray();
        var padded = new byte[Bin.Sectors(data.Length) * SectorSize];
        data.CopyTo(padded, 0);
        Seek(position);
        _out.Write(padded);
    }

    // ================================================================ directories

    private void WriteIsoDirectories()
    {
        foreach (var d in _dirs)
        {
            Seek(d.IsoDirSector);
            _out.Write(BuildDirectoryBlock(d, false));
            if (_opt.Joliet)
            {
                Seek(d.JolietDirSector);
                _out.Write(BuildDirectoryBlock(d, true));
            }
        }
    }

    private byte[] BuildDirectoryBlock(CatDir dir, bool joliet)
    {
        var data = new byte[joliet ? dir.JolietDirBytes : dir.IsoDirBytes];
        var p = 0;

        void Put(byte[] nameBytes, uint sector, uint length, byte flags, DateTime time)
        {
            // ECMA-119 9.1.12: an identifier of even length is followed by a pad byte, so the field
            // always ends up even. ("." and ".." are the single exception, one byte, no pad.)
            var len = 33 + nameBytes.Length + (nameBytes.Length % 2 == 0 ? 1 : 0);
            if (nameBytes.Length == 1 && nameBytes[0] <= 1) len = 34;
            var rec = new byte[len];
            rec[0] = (byte)len;
            rec[1] = 0;                                       // no extended attribute record
            Bin.LeBe32(rec, 2, sector);
            Bin.LeBe32(rec, 10, length);
            WriteStamp7(rec, 18, time);
            rec[25] = flags;
            rec[26] = 0;                                      // file unit size
            rec[27] = 0;                                      // interleave gap size
            Bin.LeBe16(rec, 28, 1);                           // volume sequence number (both-endian, 4 bytes)
            rec[32] = (byte)nameBytes.Length;
            nameBytes.CopyTo(rec, 33);
            rec.CopyTo(data, p);
            p += len;
        }

        var parent = dir.Parent ?? dir;
        Put(new byte[] { 0 }, joliet ? dir.JolietDirSector : dir.IsoDirSector,
            joliet ? dir.JolietDirBytes : dir.IsoDirBytes, 0x02, DateTime.Now);
        Put(new byte[] { 1 }, joliet ? parent.JolietDirSector : parent.IsoDirSector,
            joliet ? parent.JolietDirBytes : parent.IsoDirBytes, 0x02, DateTime.Now);

        foreach (var c in dir.Children.OrderBy(c => joliet ? c.JolietName : c.IsoName, StringComparer.Ordinal))
        {
            Put(joliet ? Encoding.BigEndianUnicode.GetBytes(c.JolietName) : Encoding.ASCII.GetBytes(c.IsoName),
                joliet ? c.JolietDirSector : c.IsoDirSector,
                joliet ? c.JolietDirBytes : c.IsoDirBytes,
                0x02, DateTime.Now);
        }

        foreach (var f in dir.Files.OrderBy(f => joliet ? f.JolietName : f.IsoName, StringComparer.Ordinal))
        {
            // ECMA-119 8.4.3: files carry a version number; sorry readers refuse them without ";1".
            Put(joliet ? Encoding.BigEndianUnicode.GetBytes(f.JolietName) : Encoding.ASCII.GetBytes(f.IsoName + ";1"),
                f.Sector, (uint)f.Source.Length, 0x00, f.Source.LastWriteLocal);
        }

        if (p > data.Length) throw new InvalidOperationException("Directory block overflow");
        return data;
    }

    // ================================================================ file bodies

    private void CopyFileBodies(CancellationToken cancel, Action<double>? progress)
    {
        var totalBytes = Math.Max(1L, FileBytes);
        var done = 0L;
        foreach (var d in _dirs)
        {
            foreach (var f in d.Files)
            {
                cancel.ThrowIfCancellationRequested();
                long remaining = f.Source.Length;
                Seek(f.Sector);
                if (remaining > 0)
                {
                    using var input = new FileStream(f.Source.DiskPath, FileMode.Open, FileAccess.Read,
                        FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
                    while (remaining > 0)
                    {
                        cancel.ThrowIfCancellationRequested();
                        var want = (int)Math.Min(_copy.Length, remaining);
                        var n = input.Read(_copy, 0, want);
                        if (n <= 0) break;
                        _out.Write(_copy, 0, n);
                        remaining -= n;
                        done += n;
                        progress?.Invoke((double)done / totalBytes);
                    }
                }
                var padded = (long)Bin.Sectors(f.Source.Length) * SectorSize;
                var have = f.Source.Length - remaining;
                if (padded > have)
                {
                    Array.Clear(_zero, 0, (int)(padded - have));
                    _out.Write(_zero, 0, (int)(padded - have));
                }
                if (remaining > 0)
                {
                    throw new IOException($"'{Path.GetFileName(f.Source.DiskPath)}' changed size while the image was being built.");
                }
                done += f.Source.Length - have;
                progress?.Invoke((double)done / totalBytes);
            }
        }
    }

    // ================================================================ El Torito boot

    private void WriteBootImage()
    {
        if (_opt.Boot is null) return;

        var cat = new byte[SectorSize];
        // validation entry
        var sum = 0;
        var validation = new byte[32];
        validation[0] = 1;
        for (var i = 0; i < 30; i += 2) sum += validation[i] | (validation[i + 1] << 8);
        validation[30] = (byte)0xAA;
        validation[31] = (byte)0x55;
        validation.CopyTo(cat, 0);
        for (var i = 0; i < 30; i += 2) cat[i] ^= 0;

        var checksum = 0;
        for (var i = 0; i < 32; i += 2) checksum += cat[i] | (cat[i + 1] << 8);
        var fix = (ushort)((0x10000 - checksum) & 0xFFFF);
        Bin.Le16(cat, 30, fix);

        cat[32] = 0x88;                                          // bootable
        cat[33] = (byte)(_opt.Boot.MediaType == 0 ? 0 : 12);      // 0 = no emulation, 12 = 1.2 MB floppy
        Bin.Le16(cat, 34, 0);                                    // load segment 0 => 0x7C0
        Bin.Le16(cat, 38, (ushort)Math.Min(ushort.MaxValue, Bin.Sectors(_opt.Boot.Data.Length)));
        Bin.Le32(cat, 40, _bootCatSector + 1);

        Seek(_bootCatSector);
        _out.Write(cat);

        var padded = new byte[Bin.Sectors(_opt.Boot.Data.Length) * SectorSize];
        _opt.Boot.Data.CopyTo(padded, 0);
        Seek(_bootCatSector + 1);
        _out.Write(padded);
    }

    private void Seek(uint sector)
    {
        if (!_out.CanSeek) throw new IOException("The output stream must be seekable to build a hybrid ISO image.");
        _out.Position = (long)sector * SectorSize;
    }
}
