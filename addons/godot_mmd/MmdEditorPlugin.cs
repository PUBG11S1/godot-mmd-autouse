#if TOOLS
using Godot;

namespace GodotMmd;

[Tool]
public partial class MmdEditorPlugin : EditorPlugin
{
    private PmxImporter? _pmxImporter;
    private VmdImporter? _vmdImporter;

    public override void _EnterTree()
    {
        _pmxImporter = new PmxImporter();
        _vmdImporter = new VmdImporter();
        AddSceneFormatImporterPlugin(_pmxImporter);
        AddImportPlugin(_vmdImporter);
        GD.Print("Godot MMD editor plugin enabled.");
    }

    public override void _ExitTree()
    {
        if (_vmdImporter is not null)
            RemoveImportPlugin(_vmdImporter);
        if (_pmxImporter is not null)
            RemoveSceneFormatImporterPlugin(_pmxImporter);
        _vmdImporter = null;
        _pmxImporter = null;
    }
}
#endif
