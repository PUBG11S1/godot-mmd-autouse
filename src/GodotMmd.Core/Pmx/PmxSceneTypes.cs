using System.Numerics;

namespace GodotMmd.Core.Pmx;

[Flags]
public enum PmxMaterialFlags : byte
{
    DoubleSided = 0x01,
    GroundShadow = 0x02,
    CastSelfShadow = 0x04,
    ReceiveSelfShadow = 0x08,
    DrawEdge = 0x10,
    VertexColor = 0x20,
    DrawPoints = 0x40,
    DrawLines = 0x80
}

public sealed record PmxMaterial(
    string NameLocal,
    string NameUniversal,
    Vector4 Diffuse,
    Vector3 Specular,
    float SpecularPower,
    Vector3 Ambient,
    PmxMaterialFlags Flags,
    Vector4 EdgeColor,
    float EdgeScale,
    int TextureIndex,
    int SphereTextureIndex,
    byte SphereMode,
    bool UsesSharedToon,
    int ToonIndex,
    string Comment,
    int IndexCount);

[Flags]
public enum PmxBoneFlags : ushort
{
    TailIsBone = 0x0001,
    Rotatable = 0x0002,
    Translatable = 0x0004,
    Visible = 0x0008,
    Enabled = 0x0010,
    Ik = 0x0020,
    InheritRotation = 0x0100,
    InheritTranslation = 0x0200,
    FixedAxis = 0x0400,
    LocalAxes = 0x0800,
    PostPhysics = 0x1000,
    ExternalParent = 0x2000
}

public sealed record PmxIkLink(int BoneIndex, Vector3? Minimum, Vector3? Maximum);
public sealed record PmxIk(int TargetBoneIndex, int Iterations, float AngleLimit, IReadOnlyList<PmxIkLink> Links);

public sealed record PmxBone(
    string NameLocal,
    string NameUniversal,
    Vector3 Position,
    int ParentIndex,
    int Layer,
    PmxBoneFlags Flags,
    int TailBoneIndex,
    Vector3 TailOffset,
    int InheritParentIndex,
    float InheritWeight,
    Vector3? FixedAxis,
    (Vector3 X, Vector3 Z)? LocalAxes,
    int ExternalParentKey,
    PmxIk? Ik);

public enum PmxMorphKind : byte
{
    Group = 0,
    Vertex = 1,
    Bone = 2,
    Uv = 3,
    AdditionalUv1 = 4,
    AdditionalUv2 = 5,
    AdditionalUv3 = 6,
    AdditionalUv4 = 7,
    Material = 8,
    Flip = 9,
    Impulse = 10
}

public interface IPmxMorphOffset;
public sealed record PmxGroupMorphOffset(int MorphIndex, float Weight) : IPmxMorphOffset;
public sealed record PmxVertexMorphOffset(int VertexIndex, Vector3 Offset) : IPmxMorphOffset;
public sealed record PmxBoneMorphOffset(int BoneIndex, Vector3 Translation, Quaternion Rotation) : IPmxMorphOffset;
public sealed record PmxUvMorphOffset(int VertexIndex, Vector4 Offset) : IPmxMorphOffset;
public sealed record PmxMaterialMorphOffset(
    int MaterialIndex, byte Operation, Vector4 Diffuse, Vector3 Specular, float SpecularPower,
    Vector3 Ambient, Vector4 EdgeColor, float EdgeScale, Vector4 TextureTint,
    Vector4 SphereTint, Vector4 ToonTint) : IPmxMorphOffset;
public sealed record PmxImpulseMorphOffset(int RigidBodyIndex, bool Local, Vector3 Velocity, Vector3 Torque) : IPmxMorphOffset;

public sealed record PmxMorph(
    string NameLocal,
    string NameUniversal,
    byte Panel,
    PmxMorphKind Kind,
    IReadOnlyList<IPmxMorphOffset> Offsets);

public enum PmxRigidBodyShape : byte { Sphere = 0, Box = 1, Capsule = 2 }
public enum PmxRigidBodyMode : byte { FollowBone = 0, Dynamic = 1, DynamicWithBoneTranslation = 2 }

public sealed record PmxRigidBody(
    string NameLocal, string NameUniversal, int BoneIndex, byte CollisionGroup, ushort CollisionMask,
    PmxRigidBodyShape Shape, Vector3 Size, Vector3 Position, Vector3 Rotation,
    float Mass, float LinearDamping, float AngularDamping, float Restitution, float Friction,
    PmxRigidBodyMode Mode);

public sealed record PmxJoint(
    string NameLocal, string NameUniversal, byte Type, int RigidBodyA, int RigidBodyB,
    Vector3 Position, Vector3 Rotation, Vector3 LinearMinimum, Vector3 LinearMaximum,
    Vector3 AngularMinimum, Vector3 AngularMaximum, Vector3 LinearSpring, Vector3 AngularSpring);
