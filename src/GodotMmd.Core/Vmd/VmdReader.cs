using System.Numerics;
using System.Text;
using GodotMmd.Core.Animation;
using GodotMmd.Core.IO;

namespace GodotMmd.Core.Vmd;

public static class VmdReader
{
    public static VmdDocument Read(Stream input)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var shiftJis = Encoding.GetEncoding(932);
        using var reader = new MmdBinaryReader(input);

        var signature = DecodeFixed(reader.ReadBytesExact(30, "VMD signature"), Encoding.ASCII);
        if (!signature.StartsWith("Vocaloid Motion Data", StringComparison.Ordinal))
            throw new MmdFormatException($"Invalid VMD signature '{signature}'.");

        var document = new VmdDocument
        {
            ModelName = DecodeFixed(reader.ReadBytesExact(20, "VMD model name"), shiftJis)
        };

        ReadBoneFrames(reader, document, shiftJis);
        ReadMorphFrames(reader, document, shiftJis);

        var cameraCount = reader.ReadCount("camera frames", 2_000_000);
        for (var index = 0; index < cameraCount; index++)
        {
            var frame = reader.ReadUInt32($"camera[{index}] frame");
            var distance = reader.ReadSingle($"camera[{index}] distance");
            var position = ReadVector3(reader, $"camera[{index}] position");
            var rotation = ReadVector3(reader, $"camera[{index}] rotation");
            var curves = new MmdBezier[6];
            for (var curve = 0; curve < curves.Length; curve++)
            {
                var x1 = reader.ReadByte($"camera[{index}] curve[{curve}] x1");
                var y1 = reader.ReadByte($"camera[{index}] curve[{curve}] y1");
                var x2 = reader.ReadByte($"camera[{index}] curve[{curve}] x2");
                var y2 = reader.ReadByte($"camera[{index}] curve[{curve}] y2");
                curves[curve] = new MmdBezier(x1, y1, x2, y2);
            }
            var fieldOfView = reader.ReadUInt32($"camera[{index}] FOV");
            var perspective = reader.ReadByte($"camera[{index}] perspective") == 0;
            document.CameraFrames.Add(new VmdCameraFrame(frame, distance, position, rotation, curves, fieldOfView, perspective));
        }

        document.CameraFrames.Sort((left, right) => left.Frame.CompareTo(right.Frame));
        SkipFixedRecords(reader, "light frames", 28, 2_000_000);
        SkipFixedRecords(reader, "self-shadow frames", 9, 2_000_000);
        ReadIkFrames(reader, document, shiftJis);
        foreach (var frames in document.BoneFrames.Values)
            frames.Sort((left, right) => left.Frame.CompareTo(right.Frame));
        foreach (var frames in document.MorphFrames.Values)
            frames.Sort((left, right) => left.Frame.CompareTo(right.Frame));
        document.IkFrames.Sort((left, right) => left.Frame.CompareTo(right.Frame));
        return document;
    }

    private static void ReadBoneFrames(MmdBinaryReader reader, VmdDocument document, Encoding shiftJis)
    {
        var count = reader.ReadCount("bone frames", 2_000_000);
        for (var index = 0; index < count; index++)
        {
            var name = DecodeFixed(reader.ReadBytesExact(15, $"bone frame[{index}] name"), shiftJis);
            var frame = reader.ReadUInt32($"bone frame[{index}] frame");
            var translation = ReadVector3(reader, $"bone frame[{index}] translation");
            var rotation = new Quaternion(
                reader.ReadSingle($"bone frame[{index}] rotation.x"),
                reader.ReadSingle($"bone frame[{index}] rotation.y"),
                reader.ReadSingle($"bone frame[{index}] rotation.z"),
                reader.ReadSingle($"bone frame[{index}] rotation.w"));
            var raw = reader.ReadBytesExact(64, $"bone frame[{index}] interpolation");
            var curves = new MmdBezier[4];
            for (var channel = 0; channel < curves.Length; channel++)
                curves[channel] = new MmdBezier(raw[channel], raw[channel + 4], raw[channel + 8], raw[channel + 12]);
            if (!document.BoneFrames.TryGetValue(name, out var frames))
                document.BoneFrames.Add(name, frames = []);
            frames.Add(new VmdBoneFrame(frame, translation, Quaternion.Normalize(rotation), curves));
        }
    }

    private static void ReadMorphFrames(MmdBinaryReader reader, VmdDocument document, Encoding shiftJis)
    {
        var count = reader.ReadCount("morph frames", 2_000_000);
        for (var index = 0; index < count; index++)
        {
            var name = DecodeFixed(reader.ReadBytesExact(15, $"morph frame[{index}] name"), shiftJis);
            var frame = reader.ReadUInt32($"morph frame[{index}] frame");
            var weight = reader.ReadSingle($"morph frame[{index}] weight");
            if (!document.MorphFrames.TryGetValue(name, out var frames))
                document.MorphFrames.Add(name, frames = []);
            frames.Add(new VmdMorphFrame(frame, weight));
        }
    }

    private static void ReadIkFrames(MmdBinaryReader reader, VmdDocument document, Encoding shiftJis)
    {
        var count = reader.ReadCount("display / IK frames", 2_000_000);
        for (var index = 0; index < count; index++)
        {
            var frame = reader.ReadUInt32($"IK frame[{index}] frame");
            var visible = reader.ReadByte($"IK frame[{index}] visible") != 0;
            var stateCount = reader.ReadCount($"IK frame[{index}] states", 100_000);
            var states = new Dictionary<string, bool>(stateCount, StringComparer.Ordinal);
            for (var state = 0; state < stateCount; state++)
            {
                var name = DecodeFixed(reader.ReadBytesExact(20, $"IK frame[{index}] state[{state}] name"), shiftJis);
                states[name] = reader.ReadByte($"IK frame[{index}] state[{state}] enabled") != 0;
            }
            document.IkFrames.Add(new VmdIkFrame(frame, visible, states));
        }
    }

    private static void SkipFixedRecords(MmdBinaryReader reader, string section, int recordSize, int maximum)
    {
        var count = reader.ReadCount(section, maximum);
        if (count > 0)
            reader.ReadBytesExact(checked(count * recordSize), section);
    }

    private static Vector3 ReadVector3(MmdBinaryReader reader, string section) => new(
        reader.ReadSingle($"{section}.x"),
        reader.ReadSingle($"{section}.y"),
        reader.ReadSingle($"{section}.z"));

    private static string DecodeFixed(byte[] bytes, Encoding encoding)
    {
        var end = Array.IndexOf(bytes, (byte)0);
        return encoding.GetString(bytes, 0, end < 0 ? bytes.Length : end);
    }
}
