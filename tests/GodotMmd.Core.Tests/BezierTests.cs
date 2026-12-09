using GodotMmd.Core.Animation;

namespace GodotMmd.Core.Tests;

internal static class BezierTests
{
    public static void Endpoints()
    {
        var curve = new MmdBezier(20, 20, 107, 107);
        TestAssert.Near(0.0, curve.Sample(0.0f));
        TestAssert.Near(1.0, curve.Sample(1.0f));
        TestAssert.Near(0.5, curve.Sample(0.5f), 0.002);
    }
}
