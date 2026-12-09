using System.Numerics;
using GodotMmd.Core.Animation;

namespace GodotMmd.Core.Vmd;

public sealed class VmdDocument
{
    public required string ModelName { get; init; }
    public Dictionary<string, List<VmdBoneFrame>> BoneFrames { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, List<VmdMorphFrame>> MorphFrames { get; } = new(StringComparer.Ordinal);
    public List<VmdCameraFrame> CameraFrames { get; } = [];
    public List<VmdIkFrame> IkFrames { get; } = [];
}

public sealed record VmdBoneFrame(
    uint Frame,
    Vector3 Translation,
    Quaternion Rotation,
    MmdBezier[] Interpolation);

public sealed record VmdMorphFrame(uint Frame, float Weight);

public sealed record VmdIkFrame(uint Frame, bool ModelVisible, IReadOnlyDictionary<string, bool> States);

public sealed record VmdCameraFrame(
    uint Frame,
    float Distance,
    Vector3 Position,
    Vector3 Rotation,
    MmdBezier[] Interpolation,
    uint FieldOfView,
    bool IsPerspective);
