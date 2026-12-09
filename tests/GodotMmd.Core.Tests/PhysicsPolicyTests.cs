using GodotMmd.Core.Physics;

namespace GodotMmd.Core.Tests;

internal static class PhysicsPolicyTests
{
    public static void ReflectsConstraintIntervals()
    {
        var min = new System.Numerics.Vector3(-1, -2, -3);
        var max = new System.Numerics.Vector3(4, 5, 6);
        var linear = PhysicsPolicy.ReflectLinearLimits(min, max, 0.1f);
        TestAssert.Near(-0.6, linear.Minimum.Z, 1e-6);
        TestAssert.Near(0.3, linear.Maximum.Z, 1e-6);
        var angular = PhysicsPolicy.ReflectAngularLimits(min, max);
        TestAssert.Near(-4, angular.Minimum.X);
        TestAssert.Near(1, angular.Maximum.X);
        TestAssert.Near(-5, angular.Minimum.Y);
        TestAssert.Near(2, angular.Maximum.Y);
    }
    public static void ConvertsPmxGroupsAndModes()
    {
        TestAssert.Equal(8u, PhysicsPolicy.CollisionLayer(3));
        // Raw PMX mask bits permit collisions (the editor's non-collision
        // checkboxes are inverted). Dress group 13 must collide with leg 0.
        TestAssert.Equal(0x0003u, PhysicsPolicy.CollisionMask(0x0003));
        TestAssert.Equal(0u, PhysicsPolicy.CollisionMask(0));
        TestAssert.Equal(0xffffu, PhysicsPolicy.CollisionMask(0xffff));
        TestAssert.Equal(true, (PhysicsPolicy.CollisionMask(0xfff6) & PhysicsPolicy.CollisionLayer(13)) != 0);
        TestAssert.Equal(true, (PhysicsPolicy.CollisionMask(0xdfff) & PhysicsPolicy.CollisionLayer(0)) != 0);
        TestAssert.Equal(true, PhysicsPolicy.FollowsAnimation(0));
        TestAssert.Equal(false, PhysicsPolicy.FollowsAnimation(1));
        TestAssert.Equal(true, PhysicsPolicy.DrivesBone(1));
        TestAssert.Equal(true, PhysicsPolicy.DrivesBone(2));
    }
}
