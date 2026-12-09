// godot-mmd-autouse — paper朱 | https://space.bilibili.com/475323100
// MIT License; see LICENSE and README.md in this directory.
#if TOOLS
using Godot;

namespace GodotMmd;

[Tool]
public partial class MmdEditorPlugin : EditorPlugin
{
    private const string CreatorMenu = "godot-mmd-autouse — paper朱的B站主页";
    private const string CreatorHome = "https://space.bilibili.com/475323100";

    private PmxImporter? _pmxImporter;
    private VmdImporter? _vmdImporter;

    public override void _EnterTree()
    {
        _pmxImporter = new PmxImporter();
        _vmdImporter = new VmdImporter();
        AddSceneFormatImporterPlugin(_pmxImporter);
        AddImportPlugin(_vmdImporter);
        AddToolMenuItem(CreatorMenu, Callable.From(() =>
        {
            var error = OS.ShellOpen(CreatorHome);
            if (error != Error.Ok)
                GD.PushWarning($"无法打开 paper朱 的B站主页：{CreatorHome} ({error})");
        }));
        GD.Print("godot-mmd-autouse editor plugin enabled.");
    }

    public override void _ExitTree()
    {
        RemoveToolMenuItem(CreatorMenu);
        if (_vmdImporter is not null)
            RemoveImportPlugin(_vmdImporter);
        if (_pmxImporter is not null)
            RemoveSceneFormatImporterPlugin(_pmxImporter);
        _vmdImporter = null;
        _pmxImporter = null;
    }
}
#endif
