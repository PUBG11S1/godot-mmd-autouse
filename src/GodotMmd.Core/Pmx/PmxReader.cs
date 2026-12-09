using System.Text;
using System.Numerics;
using GodotMmd.Core.IO;

namespace GodotMmd.Core.Pmx;

public static class PmxReader
{
    public static PmxDocument Read(Stream input)
    {
        using var reader = new MmdBinaryReader(input);
        var signature = Encoding.ASCII.GetString(reader.ReadBytesExact(4, "PMX signature"));
        if (signature != "PMX ")
            throw new MmdFormatException($"Invalid PMX signature '{signature}'.");

        var version = reader.ReadSingle("PMX version");
        if (Math.Abs(version - 2.0f) > 0.001f && Math.Abs(version - 2.1f) > 0.001f)
            throw new MmdFormatException($"Unsupported PMX version {version}.");

        var headerSize = reader.ReadByte("PMX header size");
        if (headerSize < 8)
            throw new MmdFormatException($"Invalid PMX header size {headerSize}.");
        var header = reader.ReadBytesExact(headerSize, "PMX globals");
        var encoding = header[0] switch
        {
            0 => Encoding.Unicode,
            1 => Encoding.UTF8,
            _ => throw new MmdFormatException($"Unsupported PMX text encoding flag {header[0]}.")
        };
        var additionalUvCount = header[1];
        if (additionalUvCount > 4)
            throw new MmdFormatException($"Invalid additional UV count {additionalUvCount}.");
        var vertexIndexSize = ValidateIndexSize(header[2], "vertex");
        var textureIndexSize = ValidateIndexSize(header[3], "texture");
        var materialIndexSize = ValidateIndexSize(header[4], "material");
        var boneIndexSize = ValidateIndexSize(header[5], "bone");
        var morphIndexSize = ValidateIndexSize(header[6], "morph");
        var rigidBodyIndexSize = ValidateIndexSize(header[7], "rigid body");

        var document = new PmxDocument
        {
            Version = version,
            NameLocal = reader.ReadLengthPrefixedString(encoding, 16 * 1024 * 1024, "local model name"),
            NameUniversal = reader.ReadLengthPrefixedString(encoding, 16 * 1024 * 1024, "universal model name"),
            CommentLocal = reader.ReadLengthPrefixedString(encoding, 16 * 1024 * 1024, "local comment"),
            CommentUniversal = reader.ReadLengthPrefixedString(encoding, 16 * 1024 * 1024, "universal comment")
        };

        var vertexCount = reader.ReadCount("vertices", 5_000_000);
        document.Vertices.Capacity = vertexCount;
        for (var index = 0; index < vertexCount; index++)
        {
            var position = ReadVector3(reader, $"vertex[{index}] position");
            var normal = ReadVector3(reader, $"vertex[{index}] normal");
            var uv = new Vector2(reader.ReadSingle($"vertex[{index}] uv.x"), reader.ReadSingle($"vertex[{index}] uv.y"));
            var additionalUvs = new Vector4[additionalUvCount];
            for (var uvIndex = 0; uvIndex < additionalUvs.Length; uvIndex++)
                additionalUvs[uvIndex] = ReadVector4(reader, $"vertex[{index}] additional uv[{uvIndex}]");

            var kindValue = reader.ReadByte($"vertex[{index}] deform type");
            PmxDeform deform = kindValue switch
            {
                0 => new PmxBdef1(ReadSignedIndex(reader, boneIndexSize, $"vertex[{index}] BDEF1 bone")),
                1 => ReadBdef2(reader, boneIndexSize, index),
                2 => ReadBdef4(reader, boneIndexSize, index),
                3 => ReadSdef(reader, boneIndexSize, index),
                4 when version >= 2.1f => ReadQdef(reader, boneIndexSize, index),
                4 => throw new MmdFormatException("QDEF requires PMX 2.1."),
                _ => throw new MmdFormatException($"Unknown deform type {kindValue} at vertex {index}.")
            };
            var edgeScale = reader.ReadSingle($"vertex[{index}] edge scale");
            document.Vertices.Add(new PmxVertex(position, normal, uv, additionalUvs, deform, edgeScale));
        }

        ReadIndices(reader, document, vertexIndexSize);
        ReadTextures(reader, document, encoding);
        ReadMaterials(reader, document, encoding, textureIndexSize);
        ReadBones(reader, document, encoding, boneIndexSize);
        ReadMorphs(reader, document, encoding, version, vertexIndexSize, materialIndexSize, boneIndexSize, morphIndexSize, rigidBodyIndexSize);
        SkipDisplayFrames(reader, encoding, boneIndexSize, morphIndexSize);
        ReadRigidBodies(reader, document, encoding, boneIndexSize);
        ReadJoints(reader, document, encoding, rigidBodyIndexSize);
        if (version >= 2.1f)
        {
            var softBodyCount = reader.ReadCount("soft bodies", 100_000);
            if (softBodyCount != 0)
                throw new MmdFormatException("PMX 2.1 soft bodies are not supported by Godot MMD v1.");
        }

        return document;
    }

    private static void ReadIndices(MmdBinaryReader reader, PmxDocument document, int size)
    {
        var count = reader.ReadCount("surface indices", 15_000_000);
        document.Indices.Capacity = count;
        for (var i = 0; i < count; i++)
            document.Indices.Add(ReadUnsignedIndex(reader, size, $"surface index[{i}]"));
    }

    private static void ReadTextures(MmdBinaryReader reader, PmxDocument document, Encoding encoding)
    {
        var count = reader.ReadCount("textures", 100_000);
        document.Textures.Capacity = count;
        for (var i = 0; i < count; i++)
            document.Textures.Add(reader.ReadLengthPrefixedString(encoding, 16 * 1024 * 1024, $"texture[{i}] path"));
    }

    private static void ReadMaterials(MmdBinaryReader reader, PmxDocument document, Encoding encoding, int textureIndexSize)
    {
        var count = reader.ReadCount("materials", 100_000);
        document.Materials.Capacity = count;
        for (var i = 0; i < count; i++)
        {
            var local = ReadString(reader, encoding, $"material[{i}] local name");
            var universal = ReadString(reader, encoding, $"material[{i}] universal name");
            var diffuse = ReadVector4(reader, $"material[{i}] diffuse");
            var specular = ReadVector3(reader, $"material[{i}] specular");
            var specularPower = reader.ReadSingle($"material[{i}] specular power");
            var ambient = ReadVector3(reader, $"material[{i}] ambient");
            var flags = (PmxMaterialFlags)reader.ReadByte($"material[{i}] flags");
            var edgeColor = ReadVector4(reader, $"material[{i}] edge color");
            var edgeScale = reader.ReadSingle($"material[{i}] edge scale");
            var texture = ReadSignedIndex(reader, textureIndexSize, $"material[{i}] texture");
            var sphere = ReadSignedIndex(reader, textureIndexSize, $"material[{i}] sphere texture");
            var sphereMode = reader.ReadByte($"material[{i}] sphere mode");
            var sharedToon = reader.ReadByte($"material[{i}] shared toon") != 0;
            var toon = sharedToon
                ? reader.ReadByte($"material[{i}] shared toon index")
                : ReadSignedIndex(reader, textureIndexSize, $"material[{i}] toon texture");
            var comment = ReadString(reader, encoding, $"material[{i}] comment");
            var indexCount = reader.ReadCount($"material[{i}] indices", 15_000_000);
            document.Materials.Add(new PmxMaterial(local, universal, diffuse, specular, specularPower, ambient,
                flags, edgeColor, edgeScale, texture, sphere, sphereMode, sharedToon, toon, comment, indexCount));
        }
    }

    private static void ReadBones(MmdBinaryReader reader, PmxDocument document, Encoding encoding, int boneIndexSize)
    {
        var count = reader.ReadCount("bones", 100_000);
        document.Bones.Capacity = count;
        for (var i = 0; i < count; i++)
        {
            var local = ReadString(reader, encoding, $"bone[{i}] local name");
            var universal = ReadString(reader, encoding, $"bone[{i}] universal name");
            var position = ReadVector3(reader, $"bone[{i}] position");
            var parent = ReadSignedIndex(reader, boneIndexSize, $"bone[{i}] parent");
            var layer = reader.ReadInt32($"bone[{i}] layer");
            var flags = (PmxBoneFlags)reader.ReadUInt16($"bone[{i}] flags");
            var tailBone = -1;
            var tailOffset = Vector3.Zero;
            if (flags.HasFlag(PmxBoneFlags.TailIsBone))
                tailBone = ReadSignedIndex(reader, boneIndexSize, $"bone[{i}] tail bone");
            else
                tailOffset = ReadVector3(reader, $"bone[{i}] tail offset");

            var inheritParent = -1;
            var inheritWeight = 0f;
            if ((flags & (PmxBoneFlags.InheritRotation | PmxBoneFlags.InheritTranslation)) != 0)
            {
                inheritParent = ReadSignedIndex(reader, boneIndexSize, $"bone[{i}] inherit parent");
                inheritWeight = reader.ReadSingle($"bone[{i}] inherit weight");
            }
            Vector3? fixedAxis = flags.HasFlag(PmxBoneFlags.FixedAxis) ? ReadVector3(reader, $"bone[{i}] fixed axis") : null;
            (Vector3 X, Vector3 Z)? localAxes = flags.HasFlag(PmxBoneFlags.LocalAxes)
                ? (ReadVector3(reader, $"bone[{i}] local X"), ReadVector3(reader, $"bone[{i}] local Z"))
                : null;
            var externalParent = flags.HasFlag(PmxBoneFlags.ExternalParent) ? reader.ReadInt32($"bone[{i}] external parent") : 0;
            PmxIk? ik = null;
            if (flags.HasFlag(PmxBoneFlags.Ik))
            {
                var target = ReadSignedIndex(reader, boneIndexSize, $"bone[{i}] IK target");
                var iterations = reader.ReadCount($"bone[{i}] IK iterations", 1_000_000);
                var angle = reader.ReadSingle($"bone[{i}] IK angle");
                var linkCount = reader.ReadCount($"bone[{i}] IK links", 100_000);
                var links = new List<PmxIkLink>(linkCount);
                for (var link = 0; link < linkCount; link++)
                {
                    var linkBone = ReadSignedIndex(reader, boneIndexSize, $"bone[{i}] IK link[{link}]");
                    var limited = reader.ReadByte($"bone[{i}] IK link[{link}] limit") != 0;
                    links.Add(new PmxIkLink(linkBone,
                        limited ? ReadVector3(reader, $"bone[{i}] IK link[{link}] min") : null,
                        limited ? ReadVector3(reader, $"bone[{i}] IK link[{link}] max") : null));
                }
                ik = new PmxIk(target, iterations, angle, links);
            }
            document.Bones.Add(new PmxBone(local, universal, position, parent, layer, flags, tailBone, tailOffset,
                inheritParent, inheritWeight, fixedAxis, localAxes, externalParent, ik));
        }
    }

    private static void ReadMorphs(MmdBinaryReader reader, PmxDocument document, Encoding encoding, float version,
        int vertexIndexSize, int materialIndexSize, int boneIndexSize, int morphIndexSize, int rigidBodyIndexSize)
    {
        var count = reader.ReadCount("morphs", 100_000);
        document.Morphs.Capacity = count;
        for (var i = 0; i < count; i++)
        {
            var local = ReadString(reader, encoding, $"morph[{i}] local name");
            var universal = ReadString(reader, encoding, $"morph[{i}] universal name");
            var panel = reader.ReadByte($"morph[{i}] panel");
            var kindValue = reader.ReadByte($"morph[{i}] kind");
            if (kindValue > (version >= 2.1f ? 10 : 8))
                throw new MmdFormatException($"Unsupported morph kind {kindValue} at morph {i}.");
            var kind = (PmxMorphKind)kindValue;
            var offsetCount = reader.ReadCount($"morph[{i}] offsets", 5_000_000);
            var offsets = new List<IPmxMorphOffset>(offsetCount);
            for (var offset = 0; offset < offsetCount; offset++)
                offsets.Add(ReadMorphOffset(reader, kind, i, offset, vertexIndexSize, materialIndexSize, boneIndexSize, morphIndexSize, rigidBodyIndexSize));
            document.Morphs.Add(new PmxMorph(local, universal, panel, kind, offsets));
        }
    }

    private static IPmxMorphOffset ReadMorphOffset(MmdBinaryReader reader, PmxMorphKind kind, int morph, int offset,
        int vertexIndexSize, int materialIndexSize, int boneIndexSize, int morphIndexSize, int rigidBodyIndexSize)
    {
        var section = $"morph[{morph}] offset[{offset}]";
        return kind switch
        {
            PmxMorphKind.Group or PmxMorphKind.Flip => new PmxGroupMorphOffset(
                ReadSignedIndex(reader, morphIndexSize, $"{section} morph"), reader.ReadSingle($"{section} weight")),
            PmxMorphKind.Vertex => new PmxVertexMorphOffset(
                ReadUnsignedIndex(reader, vertexIndexSize, $"{section} vertex"), ReadVector3(reader, $"{section} translation")),
            PmxMorphKind.Bone => new PmxBoneMorphOffset(
                ReadSignedIndex(reader, boneIndexSize, $"{section} bone"), ReadVector3(reader, $"{section} translation"), ReadQuaternion(reader, $"{section} rotation")),
            >= PmxMorphKind.Uv and <= PmxMorphKind.AdditionalUv4 => new PmxUvMorphOffset(
                ReadUnsignedIndex(reader, vertexIndexSize, $"{section} vertex"), ReadVector4(reader, $"{section} UV")),
            PmxMorphKind.Material => ReadMaterialMorph(reader, materialIndexSize, section),
            PmxMorphKind.Impulse => new PmxImpulseMorphOffset(
                ReadSignedIndex(reader, rigidBodyIndexSize, $"{section} rigid body"), reader.ReadByte($"{section} local") != 0,
                ReadVector3(reader, $"{section} velocity"), ReadVector3(reader, $"{section} torque")),
            _ => throw new MmdFormatException($"Unsupported morph kind {kind}.")
        };
    }

    private static PmxMaterialMorphOffset ReadMaterialMorph(MmdBinaryReader reader, int size, string section) => new(
        ReadSignedIndex(reader, size, $"{section} material"), reader.ReadByte($"{section} operation"),
        ReadVector4(reader, $"{section} diffuse"), ReadVector3(reader, $"{section} specular"), reader.ReadSingle($"{section} specular power"),
        ReadVector3(reader, $"{section} ambient"), ReadVector4(reader, $"{section} edge color"), reader.ReadSingle($"{section} edge scale"),
        ReadVector4(reader, $"{section} texture tint"), ReadVector4(reader, $"{section} sphere tint"), ReadVector4(reader, $"{section} toon tint"));

    private static void SkipDisplayFrames(MmdBinaryReader reader, Encoding encoding, int boneIndexSize, int morphIndexSize)
    {
        var count = reader.ReadCount("display frames", 100_000);
        for (var i = 0; i < count; i++)
        {
            ReadString(reader, encoding, $"display[{i}] local name");
            ReadString(reader, encoding, $"display[{i}] universal name");
            reader.ReadByte($"display[{i}] special");
            var elementCount = reader.ReadCount($"display[{i}] elements", 1_000_000);
            for (var element = 0; element < elementCount; element++)
            {
                var type = reader.ReadByte($"display[{i}] element[{element}] type");
                if (type == 0) ReadSignedIndex(reader, boneIndexSize, $"display[{i}] element[{element}] bone");
                else if (type == 1) ReadSignedIndex(reader, morphIndexSize, $"display[{i}] element[{element}] morph");
                else throw new MmdFormatException($"Invalid display element type {type}.");
            }
        }
    }

    private static void ReadRigidBodies(MmdBinaryReader reader, PmxDocument document, Encoding encoding, int boneIndexSize)
    {
        var count = reader.ReadCount("rigid bodies", 100_000);
        document.RigidBodies.Capacity = count;
        for (var i = 0; i < count; i++)
        {
            var local = ReadString(reader, encoding, $"rigid body[{i}] local name");
            var universal = ReadString(reader, encoding, $"rigid body[{i}] universal name");
            var bone = ReadSignedIndex(reader, boneIndexSize, $"rigid body[{i}] bone");
            var group = reader.ReadByte($"rigid body[{i}] group");
            var mask = reader.ReadUInt16($"rigid body[{i}] mask");
            var shape = (PmxRigidBodyShape)reader.ReadByte($"rigid body[{i}] shape");
            if (shape > PmxRigidBodyShape.Capsule) throw new MmdFormatException($"Invalid rigid body shape {shape}.");
            var size = ReadVector3(reader, $"rigid body[{i}] size");
            var position = ReadVector3(reader, $"rigid body[{i}] position");
            var rotation = ReadVector3(reader, $"rigid body[{i}] rotation");
            var mass = reader.ReadSingle($"rigid body[{i}] mass");
            var linearDamping = reader.ReadSingle($"rigid body[{i}] linear damping");
            var angularDamping = reader.ReadSingle($"rigid body[{i}] angular damping");
            var restitution = reader.ReadSingle($"rigid body[{i}] restitution");
            var friction = reader.ReadSingle($"rigid body[{i}] friction");
            var mode = (PmxRigidBodyMode)reader.ReadByte($"rigid body[{i}] mode");
            if (mode > PmxRigidBodyMode.DynamicWithBoneTranslation) throw new MmdFormatException($"Invalid rigid body mode {mode}.");
            document.RigidBodies.Add(new PmxRigidBody(local, universal, bone, group, mask, shape, size, position, rotation,
                mass, linearDamping, angularDamping, restitution, friction, mode));
        }
    }

    private static void ReadJoints(MmdBinaryReader reader, PmxDocument document, Encoding encoding, int rigidBodyIndexSize)
    {
        var count = reader.ReadCount("joints", 100_000);
        document.Joints.Capacity = count;
        for (var i = 0; i < count; i++)
        {
            var local = ReadString(reader, encoding, $"joint[{i}] local name");
            var universal = ReadString(reader, encoding, $"joint[{i}] universal name");
            var type = reader.ReadByte($"joint[{i}] type");
            if (type != 0) throw new MmdFormatException($"Only PMX spring 6DOF joint type 0 is supported; got {type}.");
            var bodyA = ReadSignedIndex(reader, rigidBodyIndexSize, $"joint[{i}] body A");
            var bodyB = ReadSignedIndex(reader, rigidBodyIndexSize, $"joint[{i}] body B");
            document.Joints.Add(new PmxJoint(local, universal, type, bodyA, bodyB,
                ReadVector3(reader, $"joint[{i}] position"), ReadVector3(reader, $"joint[{i}] rotation"),
                ReadVector3(reader, $"joint[{i}] linear min"), ReadVector3(reader, $"joint[{i}] linear max"),
                ReadVector3(reader, $"joint[{i}] angular min"), ReadVector3(reader, $"joint[{i}] angular max"),
                ReadVector3(reader, $"joint[{i}] linear spring"), ReadVector3(reader, $"joint[{i}] angular spring")));
        }
    }

    private static PmxBdef2 ReadBdef2(MmdBinaryReader reader, int size, int vertex)
    {
        var bone0 = ReadSignedIndex(reader, size, $"vertex[{vertex}] BDEF2 bone 0");
        var bone1 = ReadSignedIndex(reader, size, $"vertex[{vertex}] BDEF2 bone 1");
        return new PmxBdef2(bone0, bone1, reader.ReadSingle($"vertex[{vertex}] BDEF2 weight"));
    }

    private static PmxBdef4 ReadBdef4(MmdBinaryReader reader, int size, int vertex)
    {
        var bones = ReadFourIndices(reader, size, $"vertex[{vertex}] BDEF4");
        return new PmxBdef4(bones, ReadVector4(reader, $"vertex[{vertex}] BDEF4 weights"));
    }

    private static PmxSdef ReadSdef(MmdBinaryReader reader, int size, int vertex)
    {
        var bone0 = ReadSignedIndex(reader, size, $"vertex[{vertex}] SDEF bone 0");
        var bone1 = ReadSignedIndex(reader, size, $"vertex[{vertex}] SDEF bone 1");
        var weight = reader.ReadSingle($"vertex[{vertex}] SDEF weight");
        var center = ReadVector3(reader, $"vertex[{vertex}] SDEF center");
        var radius0 = ReadVector3(reader, $"vertex[{vertex}] SDEF radius 0");
        var radius1 = ReadVector3(reader, $"vertex[{vertex}] SDEF radius 1");
        return new PmxSdef(bone0, bone1, weight, center, radius0, radius1);
    }

    private static PmxQdef ReadQdef(MmdBinaryReader reader, int size, int vertex)
    {
        var bones = ReadFourIndices(reader, size, $"vertex[{vertex}] QDEF");
        return new PmxQdef(bones, ReadVector4(reader, $"vertex[{vertex}] QDEF weights"));
    }

    private static int[] ReadFourIndices(MmdBinaryReader reader, int size, string section) =>
        [
            ReadSignedIndex(reader, size, $"{section} bone 0"),
            ReadSignedIndex(reader, size, $"{section} bone 1"),
            ReadSignedIndex(reader, size, $"{section} bone 2"),
            ReadSignedIndex(reader, size, $"{section} bone 3")
        ];

    private static int ValidateIndexSize(byte size, string section) => size is 1 or 2 or 4
        ? size
        : throw new MmdFormatException($"Invalid {section} index size {size}.");

    private static int ReadSignedIndex(MmdBinaryReader reader, int size, string section) => size switch
    {
        1 => reader.ReadSByte(section),
        2 => reader.ReadInt16(section),
        4 => reader.ReadInt32(section),
        _ => throw new ArgumentOutOfRangeException(nameof(size))
    };

    private static int ReadUnsignedIndex(MmdBinaryReader reader, int size, string section) => size switch
    {
        1 => reader.ReadByte(section),
        2 => reader.ReadUInt16(section),
        4 => reader.ReadInt32(section),
        _ => throw new ArgumentOutOfRangeException(nameof(size))
    };

    private static string ReadString(MmdBinaryReader reader, Encoding encoding, string section) =>
        reader.ReadLengthPrefixedString(encoding, 16 * 1024 * 1024, section);

    private static Vector3 ReadVector3(MmdBinaryReader reader, string section) => new(
        reader.ReadSingle($"{section}.x"),
        reader.ReadSingle($"{section}.y"),
        reader.ReadSingle($"{section}.z"));

    private static Vector4 ReadVector4(MmdBinaryReader reader, string section) => new(
        reader.ReadSingle($"{section}.x"),
        reader.ReadSingle($"{section}.y"),
        reader.ReadSingle($"{section}.z"),
        reader.ReadSingle($"{section}.w"));

    private static Quaternion ReadQuaternion(MmdBinaryReader reader, string section) => new(
        reader.ReadSingle($"{section}.x"),
        reader.ReadSingle($"{section}.y"),
        reader.ReadSingle($"{section}.z"),
        reader.ReadSingle($"{section}.w"));
}
