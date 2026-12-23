using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace IsoMaker;

/// <summary>
/// Draws the IsoMaker icon: a silver optical disc with a blue label, on a transparent field.
/// Generated at install time so the executable and the menu always carry a real icon, with no
/// binary asset to lose. Exported as a multi-size .ico.
/// </summary>
internal static class IconMaker
{
    public static Bitmap Draw(int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.Clear(Color.Transparent);

        var s = (float)size;
        var cx = s / 2f;
        var cy = s / 2f;
        var outer = s * 0.46f;
        var hole = s * 0.10f;

        // disc body: silver gradient, lit from the top-left
        using (var body = new LinearGradientBrush(
                   new RectangleF(cx - outer, cy - outer, outer * 2, outer * 2),
                   Color.FromArgb(255, 244, 247, 250),
                   Color.FromArgb(255, 150, 160, 172),
                   LinearGradientMode.ForwardDiagonal))
        {
            g.FillEllipse(body, cx - outer, cy - outer, outer * 2, outer * 2);
        }

        // blue label, offset so the disc reads as a disc rather than a target
        var labelOuter = outer * 0.62f;
        using (var label = new LinearGradientBrush(
                   new RectangleF(cx - labelOuter, cy - labelOuter, labelOuter * 2, labelOuter * 2),
                   Color.FromArgb(255, 64, 132, 232),
                   Color.FromArgb(255, 26, 74, 160),
                   LinearGradientMode.ForwardDiagonal))
        {
            g.FillEllipse(label, cx - labelOuter, cy - labelOuter, labelOuter * 2, labelOuter * 2);
        }

        // the "reflective" sheen across the upper half
        using (var sheen = new SolidBrush(Color.FromArgb(70, Color.White)))
        {
            g.FillPie(sheen, cx - labelOuter, cy - labelOuter, labelOuter * 2, labelOuter * 2, 200, 70);
        }

        // centre hole
        using (var holeBrush = new SolidBrush(Color.FromArgb(255, 246, 248, 250)))
        {
            g.FillEllipse(holeBrush, cx - hole, cy - hole, hole * 2, hole * 2);
        }
        using (var holeRing = new Pen(Color.FromArgb(255, 120, 132, 145), Math.Max(1f, s / 48f)))
        {
            g.DrawEllipse(holeRing, cx - hole, cy - hole, hole * 2, hole * 2);
        }

        // outer rim
        using (var rim = new Pen(Color.FromArgb(255, 96, 108, 122), Math.Max(1f, s / 40f)))
        {
            g.DrawEllipse(rim, cx - outer, cy - outer, outer * 2, outer * 2);
        }

        // "ISO" band on the label, only where it stays legible
        if (size >= 32)
        {
            using var font = new Font("Segoe UI", s * 0.115f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var text = new SolidBrush(Color.FromArgb(245, Color.White));
            var rect = new RectangleF(cx - labelOuter, cy + labelOuter * 0.16f, labelOuter * 2, labelOuter * 0.9f);
            g.DrawString("ISO", font, text, rect, format);
        }

        return bmp;
    }

    /// <summary>Writes a multi-resolution .ico (16, 24, 32, 48, 64, 128, 256) as PNG-compressed entries.</summary>
    public static void SaveIco(string path, params int[] sizes)
    {
        var images = sizes.Select(Draw).ToList();
        try
        {
            using var fstream = File.Create(path);
            using var writer = new BinaryWriter(fstream);

            writer.Write((ushort)0);              // reserved
            writer.Write((ushort)1);              // type: icon
            writer.Write((ushort)images.Count);   // image count

            var offset = 6 + 16 * images.Count;
            var payloads = new List<byte[]>();
            foreach (var image in images)
            {
                using var ms = new MemoryStream();
                image.Save(ms, ImageFormat.Png);
                payloads.Add(ms.ToArray());
            }

            for (var i = 0; i < images.Count; i++)
            {
                var size = images[i].Width;
                writer.Write((byte)(size >= 256 ? 0 : size));
                writer.Write((byte)(size >= 256 ? 0 : size));
                writer.Write((byte)0);            // palette
                writer.Write((byte)0);            // reserved
                writer.Write((ushort)1);          // colour planes
                writer.Write((ushort)32);         // bits per pixel
                writer.Write(payloads[i].Length);
                writer.Write(offset);
                offset += payloads[i].Length;
            }

            foreach (var payload in payloads) writer.Write(payload);
        }
        finally
        {
            foreach (var image in images) image.Dispose();
        }
    }
}