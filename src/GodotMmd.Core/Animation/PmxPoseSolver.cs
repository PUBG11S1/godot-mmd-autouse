using System.Numerics;
using GodotMmd.Core.Pmx;

namespace GodotMmd.Core.Animation;

/// <summary>PMX local pose, append transforms and CCD IK evaluated in MMD coordinates.</summary>
public sealed class PmxPoseSolver
{
    private readonly IReadOnlyList<PmxBone> _bones;
    private readonly Vector3[] _rest;
    private readonly Vector3[] _motionPositions;
    private readonly Quaternion[] _motionRotations;
    private readonly byte[] _visited;
    private readonly int[] _order;
    public Vector3[] LocalPositions { get; }
    public Quaternion[] LocalRotations { get; }
    public Vector3[] GlobalPositions { get; }
    public Quaternion[] GlobalRotations { get; }

    public PmxPoseSolver(IReadOnlyList<PmxBone> bones)
    {
        _bones = bones;
        var count = bones.Count;
        _rest = new Vector3[count];
        _motionPositions = new Vector3[count];
        _motionRotations = new Quaternion[count];
        _visited = new byte[count];
        LocalPositions = new Vector3[count];
        LocalRotations = new Quaternion[count];
        GlobalPositions = new Vector3[count];
        GlobalRotations = new Quaternion[count];
        for (var i = 0; i < count; i++)
            _rest[i] = bones[i].Position - (Valid(bones[i].ParentIndex) ? bones[bones[i].ParentIndex].Position : Vector3.Zero);
        _order = Enumerable.Range(0, count).OrderBy(i => bones[i].Layer).ThenBy(i => i).ToArray();
    }

    public void Evaluate(VmdSampler? sampler, double seconds)
    {
        for (var i = 0; i < _bones.Count; i++)
        {
            var sample = sampler?.SampleBone(_bones[i].NameLocal, seconds) ?? new BoneSample(Vector3.Zero, Quaternion.Identity);
            _motionPositions[i] = sample.Translation;
            _motionRotations[i] = sample.Rotation;
        }
        Array.Clear(_visited);
        foreach (var i in _order) ResolveAppend(i);
        UpdateGlobals();

        foreach (var i in _order)
        {
            if (_bones[i].Ik is not { } ik || !(sampler?.SampleIkEnabled(_bones[i].NameLocal, seconds) ?? true))
                continue;
            SolveIk(i, ik);
        }

        // Auxiliary deformation bones (including 足D) inherit the solved IK rotations.
        Array.Clear(_visited);
        foreach (var i in _order)
        {
            if (Valid(_bones[i].InheritParentIndex))
                ResolveAppend(i);
        }
        UpdateGlobals();
    }

    private void ResolveAppend(int index)
    {
        if (_visited[index] == 2) return;
        if (_visited[index] == 1) return; // Malformed append cycles cannot recurse forever.
        _visited[index] = 1;
        var bone = _bones[index];
        var translation = _motionPositions[index];
        var rotation = _motionRotations[index];
        if (Valid(bone.InheritParentIndex) && bone.InheritParentIndex != index)
        {
            ResolveAppend(bone.InheritParentIndex);
            if (bone.Flags.HasFlag(PmxBoneFlags.InheritRotation))
                rotation = Quaternion.Normalize(rotation * Quaternion.Slerp(Quaternion.Identity, LocalRotations[bone.InheritParentIndex], bone.InheritWeight));
            if (bone.Flags.HasFlag(PmxBoneFlags.InheritTranslation))
                translation += (LocalPositions[bone.InheritParentIndex] - _rest[bone.InheritParentIndex]) * bone.InheritWeight;
        }
        LocalPositions[index] = _rest[index] + translation;
        LocalRotations[index] = rotation;
        _visited[index] = 2;
    }

    private void UpdateGlobals()
    {
        Array.Clear(_visited);
        for (var i = 0; i < _bones.Count; i++) ResolveGlobal(i);
    }

    private void ResolveGlobal(int index)
    {
        if (_visited[index] == 2) return;
        if (_visited[index] == 1) throw new InvalidDataException("PMX bone hierarchy contains a cycle.");
        _visited[index] = 1;
        var parent = _bones[index].ParentIndex;
        if (Valid(parent))
        {
            ResolveGlobal(parent);
            GlobalRotations[index] = Quaternion.Normalize(GlobalRotations[parent] * LocalRotations[index]);
            GlobalPositions[index] = GlobalPositions[parent] + Vector3.Transform(LocalPositions[index], GlobalRotations[parent]);
        }
        else
        {
            GlobalPositions[index] = LocalPositions[index];
            GlobalRotations[index] = LocalRotations[index];
        }
        _visited[index] = 2;
    }

    private void SolveIk(int controller, PmxIk ik)
    {
        if (!Valid(ik.TargetBoneIndex)) return;
        var goal = GlobalPositions[controller];
        var iterations = Math.Clamp(ik.Iterations, 1, 64);
        for (var iteration = 0; iteration < iterations; iteration++)
        {
            if (Vector3.DistanceSquared(GlobalPositions[ik.TargetBoneIndex], goal) < 1e-8f) break;
            foreach (var link in ik.Links)
            {
                if (!Valid(link.BoneIndex)) continue;
                var joint = link.BoneIndex;
                var inverse = Quaternion.Inverse(GlobalRotations[joint]);
                var tipDirection = Vector3.Transform(GlobalPositions[ik.TargetBoneIndex] - GlobalPositions[joint], inverse);
                var goalDirection = Vector3.Transform(goal - GlobalPositions[joint], inverse);
                if (tipDirection.LengthSquared() < 1e-10f || goalDirection.LengthSquared() < 1e-10f) continue;
                tipDirection = Vector3.Normalize(tipDirection);
                goalDirection = Vector3.Normalize(goalDirection);
                var angle = MathF.Min(MathF.Acos(Math.Clamp(Vector3.Dot(tipDirection, goalDirection), -1, 1)), Math.Max(0.001f, ik.AngleLimit));
                if (angle < 1e-6f) continue;
                var axis = Vector3.Cross(tipDirection, goalDirection);
                if (axis.LengthSquared() < 1e-10f) axis = Vector3.Cross(tipDirection, Vector3.UnitX);
                if (axis.LengthSquared() < 1e-10f) axis = Vector3.UnitZ;
                axis = Vector3.Normalize(axis);
                var rotation = Quaternion.Normalize(LocalRotations[joint] * Quaternion.CreateFromAxisAngle(axis, angle));
                if (link.Minimum is { } min && link.Maximum is { } max)
                    rotation = FromEuler(Vector3.Clamp(ToEuler(rotation), min, max));
                LocalRotations[joint] = rotation;
                _motionRotations[joint] = rotation;
                UpdateGlobals();
            }
        }
    }

    private bool Valid(int index) => index >= 0 && index < _bones.Count;

    private static Vector3 ToEuler(Quaternion q) => new(
        MathF.Atan2(2 * (q.W * q.X + q.Y * q.Z), 1 - 2 * (q.X * q.X + q.Y * q.Y)),
        MathF.Asin(Math.Clamp(2 * (q.W * q.Y - q.Z * q.X), -1, 1)),
        MathF.Atan2(2 * (q.W * q.Z + q.X * q.Y), 1 - 2 * (q.Y * q.Y + q.Z * q.Z)));

    private static Quaternion FromEuler(Vector3 e) => Quaternion.Normalize(
        Quaternion.CreateFromAxisAngle(Vector3.UnitZ, e.Z) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, e.Y) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, e.X));
}
