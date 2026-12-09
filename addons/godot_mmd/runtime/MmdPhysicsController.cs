using Godot;
using GodotMmd.Core.Physics;
using GDictionary = Godot.Collections.Dictionary;

namespace GodotMmd;

[GlobalClass]
public partial class MmdPhysicsController : Node3D
{
    [Export] public bool Enabled { get; set; } = true;
    [Export] public bool UseBulletPhysics { get; set; } = true;
    [Export] public float ModelScale { get; set; } = 0.1f;
    [Export(PropertyHint.Range, "0,2,0.0166667")] public double WarmupSeconds { get; set; } = 0.5;
    [Export] public MmdPhysicsDefinition? Definition { get; set; }
    [Export] public Skeleton3D? Skeleton { get; set; }
    public int ResetCount { get; private set; }
    public int BodyCount => _bullet?.BodyCount ?? _bodies.Count;
    public int JointCount => _bullet?.JointCount ?? _joints.Count;
    public bool SimulationPlaying { get; set; } = true;
    public bool PlaybackDriven { get; internal set; }
    [Export] public bool EnableSprings { get; set; } = true;

    private readonly List<RuntimeBody> _bodies = [];
    private readonly List<Generic6DofJoint3D> _joints = [];
    private double _dampingDelta;
    private MmdBulletRuntime? _bullet;
    private readonly SortedDictionary<double, object> _timelineStates = [];
    private double _latestSnapshotTime;

    public override void _Ready()
    {
        if (Enabled)
            BuildPhysics();
        SetPhysicsProcess(Enabled);
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_bullet is not null)
        {
            if (Enabled && SimulationPlaying && !PlaybackDriven) _bullet.Step(delta);
            return;
        }
        if (Math.Abs(_dampingDelta - delta) > 1e-8)
        {
            _dampingDelta = delta;
            foreach (var body in _bodies)
                if (body.Node is RigidBody3D dampingBody)
                {
                    dampingBody.LinearDamp = PhysicsPolicy.DampingCoefficient(body.LinearDamping, delta);
                    dampingBody.AngularDamp = PhysicsPolicy.DampingCoefficient(body.AngularDamping, delta);
                }
        }
        foreach (var body in _bodies)
            if (body.Node is RigidBody3D rigid)
                rigid.Freeze = !Enabled || !SimulationPlaying;
        if (!Enabled || Skeleton is null)
            return;

        foreach (var body in _bodies)
        {
            if (PhysicsPolicy.FollowsAnimation(body.Mode) && body.Bone >= 0)
                body.Node.Transform = BoneModelTransform(body.Bone) * body.BodyFromBone;
        }

        ApplyToSkeleton();
    }

    public void ApplyToSkeleton()
    {
        if (!Enabled || Skeleton is null) return;
        if (_bullet is not null) { _bullet.ApplyToSkeleton(); return; }
        foreach (var body in _bodies)
        {
            if (!PhysicsPolicy.DrivesBone(body.Mode) || body.Bone < 0)
                continue;
            var target = body.Node.Transform * body.BodyFromBone.AffineInverse();
            if (body.Mode == 2)
                target.Origin = BoneModelTransform(body.Bone).Origin;
            Skeleton.SetBoneGlobalPose(body.Bone, Skeleton.Transform.AffineInverse() * target);
            if (body.Mode == 2)
            {
                // PMX mode 2 simulates rotation only. Move its actual collider
                // with the bone too, not just the visible skeleton translation.
                var transform = body.Node.Transform;
                transform.Origin = (BoneModelTransform(body.Bone) * body.BodyFromBone).Origin;
                body.Node.Transform = transform;
            }
        }
    }

    // Used by the opt-in synchronized transport and hidden seek reconstruction.
    // It intentionally works while playback is paused, but never when disabled.
    public void AdvanceSimulation(double delta)
    {
        if (Enabled && delta > 0) _bullet?.Step(delta);
    }

    public void SaveWarmState() => _bullet?.SaveWarmState();

    public bool RestoreWarmState()
    {
        if (_bullet?.RestoreWarmState() != true) return false;
        ResetCount++;
        return true;
    }

    internal void ClearTimelineCache()
    {
        _timelineStates.Clear();
        _latestSnapshotTime = 0;
        if (_bullet?.WarmState is { } warm) _timelineStates[0] = warm;
    }

    internal void CacheTimelineState(double seconds)
    {
        if (_bullet is null || seconds - _latestSnapshotTime < 0.5) return;
        // Retain at most a few dozen checkpoints for this short local motion.
        // Longer motions use a bounded cache with the warmed initial state kept.
        if (_timelineStates.Count >= 64)
            _timelineStates.Remove(_timelineStates.Keys.First(time => time > 0));
        _timelineStates[seconds] = _bullet.CaptureState();
        _latestSnapshotTime = seconds;
    }

    internal double RestoreTimelineState(double seconds)
    {
        var nearest = _timelineStates.LastOrDefault(pair => pair.Key <= seconds);
        if (nearest.Value is null || _bullet?.RestoreState(nearest.Value) != true) return -1;
        ResetCount++;
        return nearest.Key;
    }

    public void BuildPhysics()
    {
        if (Definition is null || Skeleton is null || BodyCount > 0)
            return;
        if (UseBulletPhysics)
        {
            _bullet = new MmdBulletRuntime(this, Skeleton, Definition, EnableSprings, ModelScale);
            return;
        }

        for (var index = 0; index < Definition.Bodies.Count; index++)
            _bodies.Add(CreateBody(Definition.Bodies[index], index));
        for (var index = 0; index < Definition.Joints.Count; index++)
            CreateJoint(Definition.Joints[index], index);
    }

    public void ResetPhysics()
    {
        ResetCount++;
        if (_bullet is not null) { _bullet.Reset(); return; }
        foreach (var body in _bodies)
        {
            if (body.Bone >= 0)
                body.Node.Transform = BoneModelTransform(body.Bone) * body.BodyFromBone;
            else
                body.Node.Transform = body.InitialTransform;
            if (body.Node is RigidBody3D rigid)
            {
                rigid.LinearVelocity = Vector3.Zero;
                rigid.AngularVelocity = Vector3.Zero;
                rigid.Sleeping = false;
            }
        }
    }

    public override void _ExitTree()
    {
        _bullet?.Dispose();
        _bullet = null;
        _timelineStates.Clear();
    }

    private RuntimeBody CreateBody(GDictionary data, int index)
    {
        var mode = Int(data, "mode");
        PhysicsBody3D node = mode == 0
            ? new AnimatableBody3D { SyncToPhysics = true }
            : new RigidBody3D
            {
                Mass = Math.Max(0.001f, Float(data, "mass")),
                LinearDamp = PhysicsPolicy.DampingCoefficient(Float(data, "linear_damping"), 1.0 / Engine.PhysicsTicksPerSecond),
                AngularDamp = PhysicsPolicy.DampingCoefficient(Float(data, "angular_damping"), 1.0 / Engine.PhysicsTicksPerSecond),
                LinearDampMode = RigidBody3D.DampMode.Replace,
                AngularDampMode = RigidBody3D.DampMode.Replace,
                PhysicsMaterialOverride = new PhysicsMaterial
                {
                    Friction = Float(data, "friction"),
                    Bounce = Float(data, "restitution")
                }
            };
        node.Name = $"Body_{index}_{SafeName(Text(data, "name"))}";
        node.CollisionLayer = PhysicsPolicy.CollisionLayer(Int(data, "group"));
        node.CollisionMask = PhysicsPolicy.CollisionMask(Int(data, "mask"));
        node.Transform = new Transform3D(Basis.FromEuler(Vector(data, "rotation"), EulerOrder.Xyz), Vector(data, "position"));
        AddChild(node);

        var collision = new CollisionShape3D { Name = "Shape", Shape = CreateShape(data) };
        node.AddChild(collision);

        var bone = Int(data, "bone");
        var bodyFromBone = bone >= 0 && bone < Skeleton!.GetBoneCount()
            ? BoneModelTransform(bone).AffineInverse() * node.Transform
            : Transform3D.Identity;
        return new RuntimeBody(node, bone, mode, node.Transform, bodyFromBone, Float(data, "linear_damping"), Float(data, "angular_damping"));
    }

    private void CreateJoint(GDictionary data, int index)
    {
        var aIndex = Int(data, "body_a");
        var bIndex = Int(data, "body_b");
        if (aIndex < 0 || aIndex >= _bodies.Count || bIndex < 0 || bIndex >= _bodies.Count)
            return;

        var joint = new Generic6DofJoint3D
        {
            Name = $"Joint_{index}_{SafeName(Text(data, "name"))}",
            Transform = new Transform3D(Basis.FromEuler(Vector(data, "rotation"), EulerOrder.Xyz), Vector(data, "position"))
        };
        AddChild(joint);
        joint.NodeA = joint.GetPathTo(_bodies[aIndex].Node);
        joint.NodeB = joint.GetPathTo(_bodies[bIndex].Node);
        var inverseMassA = _bodies[aIndex].Node is RigidBody3D a ? 1 / a.Mass : 0;
        var inverseMassB = _bodies[bIndex].Node is RigidBody3D b ? 1 / b.Mass : 0;
        var effectiveMass = 1 / Math.Max(0.001f, inverseMassA + inverseMassB);
        ConfigureAxis(joint.SetParamX, joint.SetFlagX, Vector(data, "linear_min").X, Vector(data, "linear_max").X, Vector(data, "angular_min").X, Vector(data, "angular_max").X, Vector(data, "linear_spring").X, Vector(data, "angular_spring").X, effectiveMass);
        ConfigureAxis(joint.SetParamY, joint.SetFlagY, Vector(data, "linear_min").Y, Vector(data, "linear_max").Y, Vector(data, "angular_min").Y, Vector(data, "angular_max").Y, Vector(data, "linear_spring").Y, Vector(data, "angular_spring").Y, effectiveMass);
        ConfigureAxis(joint.SetParamZ, joint.SetFlagZ, Vector(data, "linear_min").Z, Vector(data, "linear_max").Z, Vector(data, "angular_min").Z, Vector(data, "angular_max").Z, Vector(data, "linear_spring").Z, Vector(data, "angular_spring").Z, effectiveMass);
        _joints.Add(joint);
    }

    private void ConfigureAxis(Action<Generic6DofJoint3D.Param, float> setParam, Action<Generic6DofJoint3D.Flag, bool> setFlag, float linearMin, float linearMax, float angularMin, float angularMax, float linearSpring, float angularSpring, float effectiveMass)
    {
        setFlag(Generic6DofJoint3D.Flag.EnableLinearLimit, true);
        setFlag(Generic6DofJoint3D.Flag.EnableAngularLimit, true);
        setParam(Generic6DofJoint3D.Param.LinearLowerLimit, linearMin);
        setParam(Generic6DofJoint3D.Param.LinearUpperLimit, linearMax);
        setParam(Generic6DofJoint3D.Param.AngularLowerLimit, angularMin);
        setParam(Generic6DofJoint3D.Param.AngularUpperLimit, angularMax);
        // Native springs operate in the PMX joint frames and are solved implicitly
        // together with limits/collisions, including animation-following anchors.
        setParam(Generic6DofJoint3D.Param.LinearSpringStiffness, Math.Max(0, linearSpring));
        setParam(Generic6DofJoint3D.Param.LinearSpringDamping, MathF.Sqrt(Math.Max(0, linearSpring) * effectiveMass));
        setParam(Generic6DofJoint3D.Param.LinearSpringEquilibriumPoint, 0);
        // A locked axis has no spring DOF. Adding a position motor on the same
        // axis duplicates its hard constraint and destabilizes dense PMX chains.
        setFlag(Generic6DofJoint3D.Flag.EnableLinearSpring, EnableSprings && linearSpring > 0 && linearMin != linearMax);
        setParam(Generic6DofJoint3D.Param.AngularSpringStiffness, Math.Max(0, angularSpring));
        setParam(Generic6DofJoint3D.Param.AngularSpringDamping, MathF.Sqrt(Math.Max(0, angularSpring) * effectiveMass) * 0.01f);
        setParam(Generic6DofJoint3D.Param.AngularSpringEquilibriumPoint, 0);
        setFlag(Generic6DofJoint3D.Flag.EnableAngularSpring, EnableSprings && angularSpring > 0 && angularMin != angularMax);
    }

    private Transform3D BoneModelTransform(int bone) => Skeleton!.Transform * Skeleton.GetBoneGlobalPose(bone);

    private static Shape3D CreateShape(GDictionary data)
    {
        var size = Vector(data, "size");
        return Int(data, "shape") switch
        {
            0 => new SphereShape3D { Radius = Math.Max(0.001f, Math.Abs(size.X)) },
            1 => new BoxShape3D { Size = size.Abs() * 2 },
            2 => new CapsuleShape3D { Radius = Math.Max(0.001f, Math.Abs(size.X)), Height = Math.Max(Math.Abs(size.Y) + Math.Abs(size.X) * 2, Math.Abs(size.X) * 2) },
            _ => new SphereShape3D { Radius = 0.01f }
        };
    }

    private static int Int(GDictionary data, string key) => data[key].AsInt32();
    private static float Float(GDictionary data, string key) => data[key].AsSingle();
    private static string Text(GDictionary data, string key) => data[key].AsString();
    private static Vector3 Vector(GDictionary data, string key) => data[key].AsVector3();
    private static string SafeName(string value) => string.IsNullOrWhiteSpace(value) ? "Mmd" : value.Replace('/', '_').Replace(':', '_');

    private sealed record RuntimeBody(PhysicsBody3D Node, int Bone, int Mode, Transform3D InitialTransform, Transform3D BodyFromBone, float LinearDamping, float AngularDamping);
}
