using Godot;
using BulletSharp;
using System.Collections;
using System.Reflection;

namespace GodotMmd.Tests;

// Optional diagnostic build only. No test-only API is added to the plugin.
public partial class PhysicsContactProbe : Node
{
    public void Measure(Node physics)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var runtime = physics.GetType().GetField("_bullet", flags)!.GetValue(physics)!;
        var world = (DiscreteDynamicsWorld)runtime.GetType().GetField("_world", flags)!.GetValue(runtime)!;
        var writeBones = runtime.GetType().GetMethod("ApplyToSkeleton")!;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        for (var i = 0; i < 40; i++) world.StepSimulation(1f / 120, 0, 1f / 120);
        var stepMs = watch.Elapsed.TotalMilliseconds / 40;
        watch.Restart();
        for (var i = 0; i < 40; i++) writeBones.Invoke(runtime, [false]);
        GD.Print($"PHYSICS_TIMING step_ms={stepMs:F4} bone_write_ms={watch.Elapsed.TotalMilliseconds / 40:F4}");
    }
    public void Snapshot(Node physics)
    {
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var runtime = physics.GetType().GetField("_bullet", flags)!.GetValue(physics)!;
        var world = (DiscreteDynamicsWorld)runtime.GetType().GetField("_world", flags)!.GetValue(runtime)!;
        var bodies = (IEnumerable)runtime.GetType().GetField("_bodies", flags)!.GetValue(runtime)!;
        var names = new List<string>();
        var movingAnchors = 0f;
        foreach (var binding in bodies)
        {
            var type = binding.GetType();
            var rigid = (RigidBody)type.GetProperty("Rigid")!.GetValue(binding)!;
            var node = (Node3D)type.GetProperty("Node")!.GetValue(binding)!;
            rigid.UserIndex = names.Count;
            names.Add(node.Name.ToString());
            if ((int)type.GetProperty("Mode")!.GetValue(binding)! == 0)
                movingAnchors = Math.Max(movingAnchors, rigid.LinearVelocity.Length());
        }
        var contacts = new List<(string Pair, float Distance, float Impulse, int Age)>();
        for (var index = 0; index < world.Dispatcher.NumManifolds; index++)
        {
            var manifold = world.Dispatcher.GetManifoldByIndexInternal(index);
            var a = names[manifold.Body0.UserIndex];
            var b = names[manifold.Body1.UserIndex];
            for (var point = 0; point < manifold.NumContacts; point++)
            {
                var contact = manifold.GetContactPoint(point);
                if (contact.Distance < 0)
                    contacts.Add(($"{a} <-> {b}", contact.Distance, contact.AppliedImpulse, contact.LifeTime));
            }
        }
        GD.Print($"CONTACT_SUMMARY manifolds={world.Dispatcher.NumManifolds} penetrating={contacts.Count} static_anchor_speed={movingAnchors:F6}");
        foreach (var contact in contacts.OrderBy(p => p.Distance).Take(20))
            GD.Print($"CONTACT_PAIR {contact.Pair} distance={contact.Distance:F6} impulse={contact.Impulse:F4} age={contact.Age}");
    }
}
