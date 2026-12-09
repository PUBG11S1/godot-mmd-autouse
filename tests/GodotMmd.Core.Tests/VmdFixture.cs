using System.Text;

namespace GodotMmd.Core.Tests;

internal static class VmdFixture
{
    public static MemoryStream SingleCamera()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var shiftJis = Encoding.GetEncoding(932);
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            WriteFixed(writer, Encoding.ASCII, "Vocaloid Motion Data 0002", 30);
            WriteFixed(writer, shiftJis, "カメラ・照明", 20);
            writer.Write(0); // bone count
            writer.Write(0); // morph count
            writer.Write(1); // camera count
            writer.Write((uint)30);
            writer.Write(-35.0f);
            writer.Write(1.0f); writer.Write(2.0f); writer.Write(3.0f);
            writer.Write(0.1f); writer.Write(0.2f); writer.Write(0.3f);
            for (var curve = 0; curve < 6; curve++)
            {
                writer.Write((byte)20); writer.Write((byte)20);
                writer.Write((byte)107); writer.Write((byte)107);
            }
            writer.Write((uint)45);
            writer.Write((byte)0);
            writer.Write(0); // light count
            writer.Write(0); // shadow count
            writer.Write(0); // show/IK count
        }
        stream.Position = 0;
        return stream;
    }

    public static MemoryStream ModelMotion()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var shiftJis = Encoding.GetEncoding(932);
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            WriteFixed(writer, Encoding.ASCII, "Vocaloid Motion Data 0002", 30);
            WriteFixed(writer, shiftJis, "初音ミク", 20);
            writer.Write(2);
            WriteBone(writer, shiftJis, "センター", 0, 0.0f);
            WriteBone(writer, shiftJis, "センター", 30, 10.0f);
            writer.Write(2);
            WriteFixed(writer, shiftJis, "笑い", 15); writer.Write((uint)0); writer.Write(0.0f);
            WriteFixed(writer, shiftJis, "笑い", 15); writer.Write((uint)30); writer.Write(1.0f);
            writer.Write(0); // camera
            writer.Write(0); // light
            writer.Write(0); // shadow
            writer.Write(1); // display / IK frames
            writer.Write((uint)15); writer.Write((byte)1); writer.Write((uint)1);
            WriteFixed(writer, shiftJis, "左足ＩＫ", 20); writer.Write((byte)0);
        }
        stream.Position = 0;
        return stream;
    }

    private static void WriteBone(BinaryWriter writer, Encoding encoding, string name, uint frame, float x)
    {
        WriteFixed(writer, encoding, name, 15);
        writer.Write(frame);
        writer.Write(x); writer.Write(0.0f); writer.Write(0.0f);
        writer.Write(0.0f); writer.Write(0.0f); writer.Write(0.0f); writer.Write(1.0f);
        var interpolation = new byte[64];
        for (var channel = 0; channel < 4; channel++)
        {
            interpolation[channel] = 20;
            interpolation[channel + 4] = 20;
            interpolation[channel + 8] = 107;
            interpolation[channel + 12] = 107;
        }
        writer.Write(interpolation);
    }

    private static void WriteFixed(BinaryWriter writer, Encoding encoding, string value, int length)
    {
        var target = new byte[length];
        var source = encoding.GetBytes(value);
        Array.Copy(source, target, Math.Min(source.Length, target.Length));
        writer.Write(target);
    }
}
