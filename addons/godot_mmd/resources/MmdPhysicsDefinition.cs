using Godot;

namespace GodotMmd;

[GlobalClass]
public partial class MmdPhysicsDefinition : Resource
{
    [Export] public Godot.Collections.Array<Godot.Collections.Dictionary> Bodies { get; set; } = [];
    [Export] public Godot.Collections.Array<Godot.Collections.Dictionary> Joints { get; set; } = [];
}
