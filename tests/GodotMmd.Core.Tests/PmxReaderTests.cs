using GodotMmd.Core.Pmx;
using GodotMmd.Core.IO;

namespace GodotMmd.Core.Tests;

internal static class PmxReaderTests
{
    public static void ReadsMinimalHeader()
    {
        using var stream = PmxFixture.Minimal();
        var document = PmxReader.Read(stream);

        TestAssert.Near(2.0, document.Version);
        TestAssert.Equal("テスト", document.NameLocal);
        TestAssert.Equal("Test", document.NameUniversal);
        TestAssert.Equal(0, document.Vertices.Count);
    }

    public static void ReadsEveryDeformMode()
    {
        using var stream = PmxFixture.EveryDeformMode();
        var document = PmxReader.Read(stream);

        TestAssert.Equal(5, document.Vertices.Count);
        TestAssert.Equal(PmxDeformKind.Bdef1, document.Vertices[0].Deform.Kind);
        TestAssert.Equal(PmxDeformKind.Bdef2, document.Vertices[1].Deform.Kind);
        TestAssert.Equal(PmxDeformKind.Bdef4, document.Vertices[2].Deform.Kind);
        TestAssert.Equal(PmxDeformKind.Sdef, document.Vertices[3].Deform.Kind);
        TestAssert.Equal(PmxDeformKind.Qdef, document.Vertices[4].Deform.Kind);
        TestAssert.Near(0.125, document.Vertices[0].EdgeScale);
        TestAssert.Near(0.625, document.Vertices[4].EdgeScale);
        var sdef = (PmxSdef)document.Vertices[3].Deform;
        TestAssert.Near(3.0, sdef.Center.Z);
        var qdef = (PmxQdef)document.Vertices[4].Deform;
        TestAssert.Near(0.1, qdef.Weights.W, 1e-6);
    }

    public static void ReadsSceneSections()
    {
        using var stream = PmxFixture.BasicScene();
        var document = PmxReader.Read(stream);

        TestAssert.Equal(3, document.Indices.Count);
        TestAssert.Equal("textures/face.png", document.Textures[0]);
        TestAssert.Equal("顔", document.Materials[0].NameLocal);
        TestAssert.Equal(3, document.Materials[0].IndexCount);
        TestAssert.Equal("センター", document.Bones[0].NameLocal);
        TestAssert.Equal("笑い", document.Morphs[0].NameLocal);
        TestAssert.Equal(PmxMorphKind.Vertex, document.Morphs[0].Kind);
        TestAssert.Equal("頭", document.RigidBodies[0].NameLocal);
        TestAssert.Equal(PmxRigidBodyMode.Dynamic, document.RigidBodies[0].Mode);
        TestAssert.Equal("首ばね", document.Joints[0].NameLocal);
        TestAssert.Near(10.0, document.Joints[0].LinearSpring.X);
    }

    public static void RejectsEscapingTexturePath()
    {
        var root = Path.Combine(Path.GetTempPath(), "mmd-model");
        var safe = AssetPathResolver.ResolveWithinRoot(root, "textures/face.png");
        TestAssert.Equal(Path.GetFullPath(Path.Combine(root, "textures", "face.png")), safe);
        var escaped = false;
        try
        {
            AssetPathResolver.ResolveWithinRoot(root, "../outside.png");
        }
        catch (MmdFormatException)
        {
            escaped = true;
        }
        TestAssert.Equal(true, escaped);
    }
}
