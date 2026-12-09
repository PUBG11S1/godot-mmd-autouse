#if TOOLS
using Godot;
using Godot.Collections;
using GodotMmd.Core.Pmx;

namespace GodotMmd;

[Tool]
public partial class PmxImporter : EditorSceneFormatImporter
{
    public override string[] _GetExtensions() => ["pmx"];

    public override void _GetImportOptions(string path)
    {
        AddImportOption("mmd/scale", 0.1f);
        AddImportOption("mmd/physics", true);
    }

    public override GodotObject? _ImportScene(string path, uint flags, Dictionary options)
    {
        try
        {
            var absolutePath = ProjectSettings.GlobalizePath(path);
            using var stream = File.OpenRead(absolutePath);
            var document = PmxReader.Read(stream);
            var scale = options.TryGetValue("mmd/scale", out var scaleValue) ? scaleValue.AsSingle() : 0.1f;
            var physics = !options.TryGetValue("mmd/physics", out var physicsValue) || physicsValue.AsBool();
            return PmxSceneBuilder.Build(document, path, absolutePath, scale, physics);
        }
        catch (Exception exception)
        {
            GD.PushError($"PMX import failed for '{path}': {exception.Message}");
            return null;
        }
    }
}
#endif
