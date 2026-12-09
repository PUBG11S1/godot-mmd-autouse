namespace GodotMmd.Core.Physics;

public static class PhysicsPolicy
{
    // Bullet damps by (1 - fraction)^dt; Godot/Jolt damps by 1 - coefficient*dt.
    public static float DampingCoefficient(float pmxFraction, double delta)
    {
        if (delta <= 0) return 0;
        var retained = Math.Pow(1 - Math.Clamp(pmxFraction, 0, 1), delta);
        return (float)((1 - retained) / delta);
    }

    public static (System.Numerics.Vector3 Minimum, System.Numerics.Vector3 Maximum) ReflectLinearLimits(System.Numerics.Vector3 min, System.Numerics.Vector3 max, float scale) =>
        (new System.Numerics.Vector3(min.X, min.Y, -max.Z) * scale, new System.Numerics.Vector3(max.X, max.Y, -min.Z) * scale);

    public static (System.Numerics.Vector3 Minimum, System.Numerics.Vector3 Maximum) ReflectAngularLimits(System.Numerics.Vector3 min, System.Numerics.Vector3 max) =>
        (new System.Numerics.Vector3(-max.X, -max.Y, min.Z), new System.Numerics.Vector3(-min.X, -min.Y, max.Z));
    public static uint CollisionLayer(int group) => 1u << Math.Clamp(group, 0, 15);

    // The raw PMX field is Bullet's allowed-groups mask. PMX editors expose
    // inverted "non-collision" checkboxes; inverting the file value again
    // disables cloth/body contact and enables overlapping auxiliary bodies.
    public static uint CollisionMask(int pmxMask) => (uint)(pmxMask & 0xffff);

    public static bool FollowsAnimation(int mode) => mode == 0;
    public static bool DrivesBone(int mode) => mode is 1 or 2;
}
