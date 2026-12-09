using System.Numerics;
using GodotMmd.Core.Pmx;
using GodotMmd.Core.Animation;
using GodotMmd.Core.Vmd;

namespace GodotMmd.Core.Tests;

internal static class PoseSolverTests
{
    private static PmxBone Bone(string name, Vector3 position, int parent, int inherit = -1, float weight = 0, PmxIk? ik = null) =>
        new(name, name, position, parent, 0, inherit >= 0 ? PmxBoneFlags.InheritRotation : 0, -1, Vector3.Zero, inherit, weight, null, null, 0, ik);

    public static void PreservesRestOffsetsAndForwardParents()
    {
        var bones = new[] { Bone("tip", new Vector3(0, 2, 0), 1), Bone("root", new Vector3(0, 1, 0), -1) };
        var solver = new PmxPoseSolver(bones);
        solver.Evaluate(null, 0);
        TestAssert.Near(2, solver.GlobalPositions[0].Y);
        TestAssert.Near(1, solver.LocalPositions[0].Y);
    }

    public static void InheritsAuxiliaryRotation()
    {
        var bones = new[] { Bone("source", Vector3.Zero, -1), Bone("deform", Vector3.UnitY, -1, 0, 0.5f) };
        var document = new VmdDocument { ModelName = "test" };
        document.BoneFrames["source"] = [new VmdBoneFrame(0, Vector3.Zero, Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2), [])];
        var solver = new PmxPoseSolver(bones);
        solver.Evaluate(new VmdSampler(document), 0);
        var direction = Vector3.Transform(Vector3.UnitX, solver.LocalRotations[1]);
        TestAssert.Near(Math.Sqrt(0.5), direction.X, 0.0001);
        TestAssert.Near(Math.Sqrt(0.5), direction.Y, 0.0001);
    }

    public static void ReachesIkGoal()
    {
        var bones = new[] {
            Bone("root", Vector3.Zero, -1),
            Bone("joint", Vector3.UnitY, 0),
            Bone("tip", Vector3.UnitY * 2, 1),
            Bone("goal", new Vector3(1, 1, 0), -1, ik: new PmxIk(2, 40, 1, [new PmxIkLink(1, null, null), new PmxIkLink(0, null, null)]))
        };
        var solver = new PmxPoseSolver(bones);
        solver.Evaluate(null, 0);
        TestAssert.Near(0, Vector3.Distance(solver.GlobalPositions[2], new Vector3(1, 1, 0)), 0.002);
    }
}
