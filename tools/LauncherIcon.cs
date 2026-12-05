using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

public static class LauncherIcon
{
    public static void Write(string png, string ico)
    {
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 256 };
        using (var original = Image.FromFile(png))
        using (var writer = new BinaryWriter(File.Create(ico)))
        {
            var frames = new byte[sizes.Length][];
            for (int i = 0; i < sizes.Length; i++)
                frames[i] = RenderFrame(original, sizes[i]);

            writer.Write((ushort)0);
            writer.Write((ushort)1);
            writer.Write((ushort)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                int size = sizes[i];
                writer.Write((byte)(size == 256 ? 0 : size));
                writer.Write((byte)(size == 256 ? 0 : size));
                writer.Write((ushort)0);
                writer.Write((ushort)1);
                writer.Write((ushort)32);
                writer.Write(frames[i].Length);
                writer.Write(offset);
                offset += frames[i].Length;
            }
            foreach (byte[] frame in frames) writer.Write(frame);
        }
    }

    static byte[] RenderFrame(Image original, int size)
    {
        using (var frame = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (var output = new MemoryStream())
        {
            using (var graphics = Graphics.FromImage(frame))
            {
                graphics.CompositingMode = CompositingMode.SourceCopy;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(original, 0, 0, size, size);
            }
            if (size == 256) frame.Save(output, ImageFormat.Png);
            else using (var writer = new BinaryWriter(output)) WriteFrame(writer, frame, size);
            return output.ToArray();
        }
    }

    static int MaskStride(int size) { return ((size + 31) / 32) * 4; }

    static void WriteFrame(BinaryWriter writer, Bitmap frame, int size)
    {
        writer.Write(40); // BITMAPINFOHEADER
        writer.Write(size);
        writer.Write(size * 2); // XOR bitmap and AND mask share this height.
        writer.Write((ushort)1);
        writer.Write((ushort)32);
        for (int i = 0; i < 6; i++) writer.Write(0);

        int stride = MaskStride(size);
        var mask = new byte[size * stride];
        for (int row = 0; row < size; row++)
            for (int x = 0; x < size; x++)
            {
                Color pixel = frame.GetPixel(x, size - row - 1);
                writer.Write(pixel.B);
                writer.Write(pixel.G);
                writer.Write(pixel.R);
                writer.Write(pixel.A);
                if (pixel.A == 0) mask[row * stride + x / 8] |= (byte)(0x80 >> (x % 8));
            }
        writer.Write(mask);
    }
}
