using Godot;
using GodotMmd.Core.Animation;
using GodotMmd.Core.Vmd;
using GodotMmd.Core.Pmx;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;

namespace GodotMmd;

[GlobalClass]
public partial class MmdModel : Node3D
{
    [Export] public Skeleton3D? Skeleton { get; set; }
    [Export] public MeshInstance3D? Mesh { get; set; }
    [Export] public MmdMotion? Motion { get; set; }
    [Export] public MmdPhysicsController? Physics { get; set; }
    [Export] public bool PhysicsEnabled { get; set; } = true;
    [Export] public float ModelScale { get; set; } = 0.1f;
    [Export] public byte[] PmxSourceData { get; set; } = [];

    private MmdMotion? _loadedMotion;
    private VmdDocument? _document;
    private VmdSampler? _sampler;
    private PmxPoseSolver? _poseSolver;

    public override void _Ready()
    {
        Skeleton ??= GetNodeOrNull<Skeleton3D>("Skeleton3D");
        Mesh ??= Skeleton?.GetNodeOrNull<MeshInstance3D>("ModelMesh");
        Physics ??= GetNodeOrNull<MmdPhysicsController>("MmdPhysics");
        if (PmxSourceData.Length > 0)
        {
            using var stream = new MemoryStream(PmxSourceData, false);
            _poseSolver = new PmxPoseSolver(PmxReader.Read(stream).Bones);
        }
    }

    public bool ApplyAt(double seconds)
    {
        var applied = ApplyAnimationAt(seconds);
        Physics?.ApplyToSkeleton();
        return applied;
    }

    public bool ApplyAnimationAt(double seconds)
    {
        if (!EnsureMotion() || Skeleton is null || _document is null || _sampler is null)
            return false;

        if (_poseSolver is not null)
        {
            _poseSolver.Evaluate(_sampler, seconds);
            for (var bone = 0; bone < Skeleton.GetBoneCount(); bone++)
            {
                Skeleton.SetBonePosePosition(bone, ToGodot(_poseSolver.LocalPositions[bone]) * ModelScale);
                Skeleton.SetBonePoseRotation(bone, ToGodot(_poseSolver.LocalRotations[bone]));
            }
        }
        else
        {
            foreach (var (name, _) in _document.BoneFrames)
            {
                var bone = Skeleton.FindBone(name);
                if (bone < 0) continue;
                var sample = _sampler.SampleBone(name, seconds);
                Skeleton.SetBonePosePosition(bone, Skeleton.GetBoneRest(bone).Origin + ToGodot(sample.Translation) * ModelScale);
                Skeleton.SetBonePoseRotation(bone, ToGodot(sample.Rotation));
            }
        }

        if (Mesh is not null && Mesh.Mesh is ArrayMesh arrayMesh)
        {
            for (var index = 0; index < arrayMesh.GetBlendShapeCount(); index++)
            {
                var name = arrayMesh.GetBlendShapeName(index);
                Mesh.SetBlendShapeValue(index, _sampler.SampleMorph(name, seconds));
            }
        }
        return true;
    }

    public void ResetPose()
    {
        Skeleton?.ResetBonePoses();
        if (Mesh?.Mesh is not ArrayMesh arrayMesh)
            return;
        for (var index = 0; index < arrayMesh.GetBlendShapeCount(); index++)
            Mesh.SetBlendShapeValue(index, 0);
    }

    private bool EnsureMotion()
    {
        if (ReferenceEquals(_loadedMotion, Motion))
            return _sampler is not null;
        _loadedMotion = Motion;
        _document = null;
        _sampler = null;
        if (Motion is null || Motion.Data.Length == 0)
            return false;
        try
        {
            using var stream = new MemoryStream(Motion.Data, false);
            _document = VmdReader.Read(stream);
            _sampler = new VmdSampler(_document);
            return true;
        }
        catch (Exception exception)
        {
            GD.PushError($"MMD motion could not be read: {exception.Message}");
            return false;
        }
    }

    private static Vector3 ToGodot(NVector3 value) => new(value.X, value.Y, -value.Z);
    private static Quaternion ToGodot(NQuaternion value) => new Quaternion(-value.X, -value.Y, value.Z, value.W).Normalized();
}
