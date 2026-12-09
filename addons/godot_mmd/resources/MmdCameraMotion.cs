using Godot;

namespace GodotMmd;

[GlobalClass]
public partial class MmdCameraMotion : Resource
{
    [Export] public byte[] Data { get; set; } = [];
    [Export] public double Duration { get; set; }
}
