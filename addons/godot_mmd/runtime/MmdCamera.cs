using Godot;
using GodotMmd.Core.Animation;
using GodotMmd.Core.Vmd;

namespace GodotMmd;

[GlobalClass]
public partial class MmdCamera : Camera3D
{
    [Export] public MmdCameraMotion? Motion { get; set; }
    [Export] public float MotionScale { get; set; } = 0.1f;

    private MmdCameraMotion? _loadedMotion;
    private VmdSampler? _sampler;

    public bool ApplyAt(double seconds)
    {
        if (!EnsureMotion() || _sampler is null)
            return false;
        var sample = _sampler.SampleCamera(seconds);
        var target = new Vector3(sample.Target.X, sample.Target.Y, -sample.Target.Z) * MotionScale;
        var euler = new Vector3(-sample.Rotation.X, -sample.Rotation.Y, sample.Rotation.Z);
        var rotation = Basis.FromEuler(euler, EulerOrder.Yxz);
        var distance = -sample.Distance * MotionScale;
        GlobalTransform = new Transform3D(rotation, target + rotation * new Vector3(0, 0, distance));
        Fov = sample.FieldOfView;
        Projection = sample.IsPerspective ? ProjectionType.Perspective : ProjectionType.Orthogonal;
        if (!sample.IsPerspective)
            Size = Math.Max(0.01f, Math.Abs(sample.Distance) * MotionScale);
        return true;
    }

    private bool EnsureMotion()
    {
        if (ReferenceEquals(_loadedMotion, Motion))
            return _sampler is not null;
        _loadedMotion = Motion;
        _sampler = null;
        if (Motion is null || Motion.Data.Length == 0)
            return false;
        try
        {
            using var stream = new MemoryStream(Motion.Data, false);
            _sampler = new VmdSampler(VmdReader.Read(stream));
            return true;
        }
        catch (Exception exception)
        {
            GD.PushError($"MMD camera motion could not be read: {exception.Message}");
            return false;
        }
    }
}
