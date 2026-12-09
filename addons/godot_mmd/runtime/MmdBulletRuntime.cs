using Godot;
using BulletSharp;
using GodotMmd.Core.Physics;
using GDictionary = Godot.Collections.Dictionary;
using NMatrix = System.Numerics.Matrix4x4;
using NVector = System.Numerics.Vector3;
using BRigidBody = BulletSharp.RigidBody;

namespace GodotMmd;

// A model-local Bullet world keeps MMD simulation independent of the host game's
// native physics backend. Godot nodes below are transform/debug views, not solvers.
internal sealed class MmdBulletRuntime : IDisposable
{
    static MmdBulletRuntime()
    {
        var path = ProjectSettings.GlobalizePath("res://addons/godot_mmd/native/win-x64/libbulletc.dll");
        if (!File.Exists(path))
            throw new FileNotFoundException("MMD Bullet physics requires the bundled Windows x64 libbulletc.dll.", path);
        var handle = System.Runtime.InteropServices.NativeLibrary.Load(path);
        System.Runtime.InteropServices.NativeLibrary.SetDllImportResolver(typeof(BRigidBody).Assembly,
            (name, _, _) => name == "libbulletc" ? handle : IntPtr.Zero);
    }

    private readonly DefaultCollisionConfiguration _configuration = new();
    private readonly DbvtBroadphase _broadphase = new();
    private readonly SequentialImpulseConstraintSolver _solver = new();
    private readonly CollisionDispatcher _dispatcher;
    private readonly DiscreteDynamicsWorld _world;
    private readonly Skeleton3D _skeleton;
    private readonly List<Body> _bodies = [];
    private readonly Body[] _boneWriters;
    private readonly List<Generic6DofSpringConstraint> _joints = [];
    private BodyState[]? _warmState;
    public int BodyCount => _bodies.Count;
    public int JointCount => _joints.Count;

    public MmdBulletRuntime(Node3D parent, Skeleton3D skeleton, MmdPhysicsDefinition definition, bool springs, float modelScale)
    {
        _skeleton = skeleton;
        _dispatcher = new CollisionDispatcher(_configuration);
        _world = new DiscreteDynamicsWorld(_dispatcher, _broadphase, _solver, _configuration);
        var gravity = new NVector(0, -98 * modelScale, 0);
        _world.SetGravity(ref gravity);
        _world.SolverInfo.NumIterations = 20;
        foreach (var data in definition.Bodies)
        {
            var index = _bodies.Count;
            var mode = I(data, "mode");
            var size = V(data, "size").Abs();
            CollisionShape shape = I(data, "shape") switch
            {
                0 => new SphereShape(Math.Max(0.001f, size.X)),
                1 => new BoxShape(ToNumerics(size)),
                2 => new CapsuleShape(Math.Max(0.001f, size.X), size.Y),
                _ => throw new InvalidOperationException("Unknown PMX collision shape.")
            };
            shape.Margin = 0.04f * modelScale;
            var initial = new Transform3D(Basis.FromEuler(V(data, "rotation"), EulerOrder.Xyz), V(data, "position"));
            var state = new DefaultMotionState(ToBullet(initial));
            var mass = mode == 0 ? 0 : Math.Max(0.001f, F(data, "mass"));
            var inertia = NVector.Zero;
            if (mass > 0) shape.CalculateLocalInertia(mass, out inertia);
            using var info = new RigidBodyConstructionInfo(mass, state, shape, inertia)
            {
                Friction = F(data, "friction"), Restitution = F(data, "restitution"),
                LinearDamping = Math.Clamp(F(data, "linear_damping"), 0, 1),
                AngularDamping = Math.Clamp(F(data, "angular_damping"), 0, 1)
            };
            var rigid = new BRigidBody(info) { ActivationState = ActivationState.DisableDeactivation };
            rigid.SetSleepingThresholds(0, 0);
            if (mode == 0) rigid.CollisionFlags |= CollisionFlags.KinematicObject;
            _world.AddRigidBody(rigid, (int)PhysicsPolicy.CollisionLayer(I(data, "group")), (int)PhysicsPolicy.CollisionMask(I(data, "mask")));
            var node = new Node3D { Name = $"Body_{index}_{SafeName(data["name"].AsString())}", Transform = initial };
            parent.AddChild(node);
            var bone = I(data, "bone");
            var offset = bone >= 0 && bone < skeleton.GetBoneCount()
                ? BoneTransform(bone).AffineInverse() * initial : Transform3D.Identity;
            _bodies.Add(new Body(rigid, state, shape, node, bone, mode, initial, offset));
        }
        _boneWriters = _bodies.Where(body => body.Mode != 0 && body.Bone >= 0 && body.Bone < skeleton.GetBoneCount())
            .OrderBy(body => BoneDepth(body.Bone)).ToArray();
        foreach (var data in definition.Joints)
        {
            var a = I(data, "body_a"); var b = I(data, "body_b");
            if (a < 0 || b < 0 || a >= _bodies.Count || b >= _bodies.Count || a == b) continue;
            var jointTransform = new Transform3D(Basis.FromEuler(V(data, "rotation"), EulerOrder.Xyz), V(data, "position"));
            var frameA = ToBullet(_bodies[a].Initial.AffineInverse() * jointTransform);
            var frameB = ToBullet(_bodies[b].Initial.AffineInverse() * jointTransform);
            var joint = new Generic6DofSpringConstraint(_bodies[a].Rigid, _bodies[b].Rigid, frameA, frameB, true)
            {
                LinearLowerLimit = ToNumerics(V(data, "linear_min")),
                LinearUpperLimit = ToNumerics(V(data, "linear_max")),
                AngularLowerLimit = ToNumerics(V(data, "angular_min")),
                AngularUpperLimit = ToNumerics(V(data, "angular_max"))
            };
            var linear = V(data, "linear_spring");
            // Torque and inertia both scale by length squared; linear stiffness
            // stays unchanged under a uniform coordinate-unit conversion.
            var angular = V(data, "angular_spring") * modelScale * modelScale;
            for (var axis = 0; axis < 3; axis++)
            {
                joint.EnableSpring(axis, springs && linear[axis] > 0);
                joint.SetStiffness(axis, Math.Max(0, linear[axis]));
                joint.EnableSpring(axis + 3, springs && angular[axis] > 0);
                joint.SetStiffness(axis + 3, Math.Max(0, angular[axis]));
            }
            joint.SetEquilibriumPoint();
            _world.AddConstraint(joint, true);
            _joints.Add(joint);
        }
    }

    public void Step(double delta)
    {
        foreach (var body in _bodies)
            if (body.Mode == 0 && body.Bone >= 0)
            {
                var target = ToBullet(BoneTransform(body.Bone) * body.Offset);
                body.State.WorldTransform = target;
            }
        _world.StepSimulation((float)delta, 0, (float)delta);
        ApplyToSkeleton(true);
    }

    public void ApplyToSkeleton(bool synchronizeMixedBodies = false)
    {
        // A later parent write must not move a child away from its simulated
        // global pose. PMX body order is unrelated to bone hierarchy order.
        foreach (var body in _boneWriters)
        {
            var transform = FromBullet(body.Rigid.WorldTransform);
            var target = transform * body.Offset.AffineInverse();
            if (body.Mode == 2) target.Origin = BoneTransform(body.Bone).Origin;
            _skeleton.SetBoneGlobalPose(body.Bone, _skeleton.Transform.AffineInverse() * target);
            if (body.Mode == 2 && synchronizeMixedBodies)
            {
                transform.Origin = (BoneTransform(body.Bone) * body.Offset).Origin;
                body.Rigid.WorldTransform = ToBullet(transform);
                body.State.WorldTransform = ToBullet(transform);
            }
        }
        foreach (var body in _bodies)
            body.Node.Transform = FromBullet(body.Rigid.WorldTransform);
    }

    private int BoneDepth(int bone)
    {
        var depth = 0;
        while ((bone = _skeleton.GetBoneParent(bone)) >= 0) depth++;
        return depth;
    }

    public void SaveWarmState()
    {
        _warmState = (BodyState[])CaptureState();
    }

    internal object? WarmState => _warmState;

    internal object CaptureState() => _bodies.Select(body => new BodyState(body.Rigid.WorldTransform,
        body.Rigid.LinearVelocity, body.Rigid.AngularVelocity)).ToArray();

    public bool RestoreWarmState() => _warmState is not null && RestoreState(_warmState);

    internal bool RestoreState(object state)
    {
        if (state is not BodyState[] frames || frames.Length != _bodies.Count) return false;
        for (var index = 0; index < _bodies.Count; index++)
        {
            var body = _bodies[index];
            var saved = frames[index];
            body.Rigid.WorldTransform = saved.Transform;
            body.Rigid.InterpolationWorldTransform = saved.Transform;
            body.State.WorldTransform = saved.Transform;
            body.Rigid.LinearVelocity = saved.LinearVelocity;
            body.Rigid.AngularVelocity = saved.AngularVelocity;
            body.Rigid.ClearForces();
            body.Rigid.Activate(true);
            body.Node.Transform = FromBullet(saved.Transform);
        }
        // Old contacts belong to another animation pose, not the restored pose.
        for (var index = 0; index < _dispatcher.NumManifolds; index++)
            _dispatcher.ClearManifold(_dispatcher.GetManifoldByIndexInternal(index));
        _world.UpdateAabbs();
        return true;
    }

    public void Reset()
    {
        foreach (var body in _bodies)
        {
            var transform = body.Bone >= 0 ? BoneTransform(body.Bone) * body.Offset : body.Initial;
            var matrix = ToBullet(transform);
            body.Rigid.WorldTransform = matrix;
            body.Rigid.InterpolationWorldTransform = matrix;
            body.State.WorldTransform = matrix;
            body.Rigid.LinearVelocity = NVector.Zero;
            body.Rigid.AngularVelocity = NVector.Zero;
            body.Rigid.ClearForces();
            body.Rigid.Activate(true);
            body.Node.Transform = transform;
        }
        _world.UpdateAabbs();
    }

    private Transform3D BoneTransform(int bone) => _skeleton.Transform * _skeleton.GetBoneGlobalPose(bone);
    private static NVector ToNumerics(Vector3 v) => new(v.X, v.Y, v.Z);
    private static NMatrix ToBullet(Transform3D t) => new(
        t.Basis.X.X, t.Basis.X.Y, t.Basis.X.Z, 0,
        t.Basis.Y.X, t.Basis.Y.Y, t.Basis.Y.Z, 0,
        t.Basis.Z.X, t.Basis.Z.Y, t.Basis.Z.Z, 0,
        t.Origin.X, t.Origin.Y, t.Origin.Z, 1);
    private static Transform3D FromBullet(NMatrix m) => new(new Basis(
        new Vector3(m.M11, m.M12, m.M13), new Vector3(m.M21, m.M22, m.M23), new Vector3(m.M31, m.M32, m.M33)),
        new Vector3(m.M41, m.M42, m.M43));
    private static int I(GDictionary d, string k) => d[k].AsInt32();
    private static float F(GDictionary d, string k) => d[k].AsSingle();
    private static Vector3 V(GDictionary d, string k) => d[k].AsVector3();
    private static string SafeName(string s) => s.Replace('/', '_').Replace(':', '_');

    public void Dispose()
    {
        foreach (var joint in _joints) { _world.RemoveConstraint(joint); joint.Dispose(); }
        foreach (var body in _bodies)
        {
            _world.RemoveRigidBody(body.Rigid);
            body.Rigid.Dispose(); body.State.Dispose(); body.Shape.Dispose();
        }
        _world.Dispose(); _dispatcher.Dispose(); _solver.Dispose(); _broadphase.Dispose(); _configuration.Dispose();
    }
    private sealed record Body(BRigidBody Rigid, DefaultMotionState State, CollisionShape Shape, Node3D Node, int Bone, int Mode, Transform3D Initial, Transform3D Offset);
    private sealed record BodyState(NMatrix Transform, NVector LinearVelocity, NVector AngularVelocity);
}
