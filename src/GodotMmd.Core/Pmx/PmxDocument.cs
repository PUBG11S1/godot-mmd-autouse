using System.Numerics;

namespace GodotMmd.Core.Pmx;

public sealed class PmxDocument
{
    public required float Version { get; init; }
    public required string NameLocal { get; init; }
    public required string NameUniversal { get; init; }
    public required string CommentLocal { get; init; }
    public required string CommentUniversal { get; init; }
    public List<PmxVertex> Vertices { get; } = [];
    public List<int> Indices { get; } = [];
    public List<string> Textures { get; } = [];
    public List<PmxMaterial> Materials { get; } = [];
    public List<PmxBone> Bones { get; } = [];
    public List<PmxMorph> Morphs { get; } = [];
    public List<PmxRigidBody> RigidBodies { get; } = [];
    public List<PmxJoint> Joints { get; } = [];
}

public sealed record PmxVertex(
    Vector3 Position,
    Vector3 Normal,
    Vector2 Uv,
    IReadOnlyList<Vector4> AdditionalUvs,
    PmxDeform Deform,
    float EdgeScale);

public enum PmxDeformKind : byte
{
    Bdef1 = 0,
    Bdef2 = 1,
    Bdef4 = 2,
    Sdef = 3,
    Qdef = 4
}

public abstract record PmxDeform(PmxDeformKind Kind)
{
    public abstract (int[] Bones, Vector4 Weights) GetLinearSkinningFallback();
}

public sealed record PmxBdef1(int Bone) : PmxDeform(PmxDeformKind.Bdef1)
{
    public override (int[], Vector4) GetLinearSkinningFallback() => ([Bone, -1, -1, -1], new Vector4(1, 0, 0, 0));
}

public sealed record PmxBdef2(int Bone0, int Bone1, float Weight0) : PmxDeform(PmxDeformKind.Bdef2)
{
    public override (int[], Vector4) GetLinearSkinningFallback() => ([Bone0, Bone1, -1, -1], new Vector4(Weight0, 1 - Weight0, 0, 0));
}

public sealed record PmxBdef4(int[] Bones, Vector4 Weights) : PmxDeform(PmxDeformKind.Bdef4)
{
    public override (int[], Vector4) GetLinearSkinningFallback() => (Bones, Weights);
}

public sealed record PmxSdef(
    int Bone0,
    int Bone1,
    float Weight0,
    Vector3 Center,
    Vector3 Radius0,
    Vector3 Radius1) : PmxDeform(PmxDeformKind.Sdef)
{
    public override (int[], Vector4) GetLinearSkinningFallback() => ([Bone0, Bone1, -1, -1], new Vector4(Weight0, 1 - Weight0, 0, 0));
}

public sealed record PmxQdef(int[] Bones, Vector4 Weights) : PmxDeform(PmxDeformKind.Qdef)
{
    public override (int[], Vector4) GetLinearSkinningFallback() => (Bones, Weights);
}
