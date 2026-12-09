using Godot;

namespace GodotMmd;

[GlobalClass]
public partial class MmdMotion : Resource
{
    [Export] public byte[] Data { get; set; } = [];
    [Export] public double Duration { get; set; }
    [Export] public string SourceModelName { get; set; } = "";
}
