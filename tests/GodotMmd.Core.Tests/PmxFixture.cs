using System.Text;

namespace GodotMmd.Core.Tests;

internal static class PmxFixture
{
    public static MemoryStream Minimal()
    {
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("PMX "));
            writer.Write(2.0f);
            writer.Write((byte)8);
            writer.Write((byte)1); // UTF-8
            writer.Write((byte)0); // additional UV count
            writer.Write((byte)4); // vertex index
            writer.Write((byte)4); // texture index
            writer.Write((byte)4); // material index
            writer.Write((byte)4); // bone index
            writer.Write((byte)4); // morph index
            writer.Write((byte)4); // rigid-body index
            WriteString(writer, "テスト");
            WriteString(writer, "Test");
            WriteString(writer, "説明");
            WriteString(writer, "Description");
            for (var i = 0; i < 9; i++)
                writer.Write(0);
        }
        stream.Position = 0;
        return stream;
    }

    public static MemoryStream EveryDeformMode()
    {
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            WriteHeader(writer);
            WriteString(writer, "Deforms");
            WriteString(writer, "Deforms");
            WriteString(writer, "");
            WriteString(writer, "");
            writer.Write(5);
            WriteVertexPrefix(writer); writer.Write((byte)0); writer.Write(1); writer.Write(0.125f);
            WriteVertexPrefix(writer); writer.Write((byte)1); writer.Write(1); writer.Write(2); writer.Write(0.25f); writer.Write(0.25f);
            WriteVertexPrefix(writer); writer.Write((byte)2); WriteFourIndices(writer); WriteVector4(writer, 0.1f, 0.2f, 0.3f, 0.4f); writer.Write(0.375f);
            WriteVertexPrefix(writer); writer.Write((byte)3); writer.Write(1); writer.Write(2); writer.Write(0.6f); WriteVector3(writer, 1, 2, 3); WriteVector3(writer, 4, 5, 6); WriteVector3(writer, 7, 8, 9); writer.Write(0.5f);
            WriteVertexPrefix(writer); writer.Write((byte)4); WriteFourIndices(writer); WriteVector4(writer, 0.4f, 0.3f, 0.2f, 0.1f); writer.Write(0.625f);
            for (var i = 0; i < 9; i++) writer.Write(0);
        }
        stream.Position = 0;
        return stream;
    }

    public static MemoryStream BasicScene()
    {
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            WriteHeader20(writer);
            WriteString(writer, "基本モデル"); WriteString(writer, "Basic Model");
            WriteString(writer, ""); WriteString(writer, "");

            writer.Write(1);
            WriteVertexPrefix(writer); writer.Write((byte)0); writer.Write(0); writer.Write(1.0f);

            writer.Write(3); writer.Write(0); writer.Write(0); writer.Write(0);
            writer.Write(1); WriteString(writer, "textures/face.png");

            writer.Write(1);
            WriteString(writer, "顔"); WriteString(writer, "Face");
            WriteVector4(writer, 1, 1, 1, 1);
            WriteVector3(writer, 0.2f, 0.2f, 0.2f); writer.Write(16.0f);
            WriteVector3(writer, 0.5f, 0.5f, 0.5f);
            writer.Write((byte)1);
            WriteVector4(writer, 0, 0, 0, 1); writer.Write(1.0f);
            writer.Write(0); writer.Write(-1); writer.Write((byte)0);
            writer.Write((byte)1); writer.Write((byte)0);
            WriteString(writer, "material"); writer.Write(3);

            writer.Write(1);
            WriteString(writer, "センター"); WriteString(writer, "Center");
            WriteVector3(writer, 0, 1, 0); writer.Write(-1); writer.Write(0); writer.Write((ushort)0);
            WriteVector3(writer, 0, 1, 0);

            writer.Write(1);
            WriteString(writer, "笑い"); WriteString(writer, "Smile");
            writer.Write((byte)3); writer.Write((byte)1); writer.Write(1);
            writer.Write(0); WriteVector3(writer, 0, 0.1f, 0);

            writer.Write(0); // display frames

            writer.Write(1);
            WriteString(writer, "頭"); WriteString(writer, "Head");
            writer.Write(0); writer.Write((byte)1); writer.Write((ushort)0xffff); writer.Write((byte)0);
            WriteVector3(writer, 0.5f, 0.5f, 0.5f); WriteVector3(writer, 0, 1.5f, 0); WriteVector3(writer, 0, 0, 0);
            writer.Write(1.0f); writer.Write(0.2f); writer.Write(0.3f); writer.Write(0.1f); writer.Write(0.5f); writer.Write((byte)1);

            writer.Write(1);
            WriteString(writer, "首ばね"); WriteString(writer, "Neck Spring"); writer.Write((byte)0);
            writer.Write(0); writer.Write(0);
            WriteVector3(writer, 0, 1, 0); WriteVector3(writer, 0, 0, 0);
            WriteVector3(writer, -0.1f, -0.1f, -0.1f); WriteVector3(writer, 0.1f, 0.1f, 0.1f);
            WriteVector3(writer, -0.2f, -0.2f, -0.2f); WriteVector3(writer, 0.2f, 0.2f, 0.2f);
            WriteVector3(writer, 10, 10, 10); WriteVector3(writer, 5, 5, 5);
        }
        stream.Position = 0;
        return stream;
    }

    private static void WriteHeader20(BinaryWriter writer)
    {
        writer.Write(Encoding.ASCII.GetBytes("PMX "));
        writer.Write(2.0f);
        writer.Write((byte)8); writer.Write((byte)1); writer.Write((byte)0);
        for (var i = 0; i < 6; i++) writer.Write((byte)4);
    }

    private static void WriteHeader(BinaryWriter writer)
    {
        writer.Write(Encoding.ASCII.GetBytes("PMX "));
        writer.Write(2.1f);
        writer.Write((byte)8);
        writer.Write((byte)1);
        writer.Write((byte)0);
        for (var i = 0; i < 6; i++) writer.Write((byte)4);
    }

    private static void WriteVertexPrefix(BinaryWriter writer)
    {
        WriteVector3(writer, 1, 2, 3);
        WriteVector3(writer, 0, 1, 0);
        writer.Write(0.25f);
        writer.Write(0.75f);
    }

    private static void WriteFourIndices(BinaryWriter writer)
    {
        writer.Write(1); writer.Write(2); writer.Write(3); writer.Write(4);
    }

    private static void WriteVector3(BinaryWriter writer, float x, float y, float z)
    {
        writer.Write(x); writer.Write(y); writer.Write(z);
    }

    private static void WriteVector4(BinaryWriter writer, float x, float y, float z, float w)
    {
        writer.Write(x); writer.Write(y); writer.Write(z); writer.Write(w);
    }

    private static void WriteString(BinaryWriter writer, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        writer.Write(bytes.Length);
        writer.Write(bytes);
    }
}
