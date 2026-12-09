#if TOOLS
using Godot;
using Godot.Collections;
using GodotMmd.Core.Vmd;

namespace GodotMmd;

[Tool]
public partial class VmdImporter : EditorImportPlugin
{
    public override string _GetImporterName() => "godot_mmd.vmd";
    public override string _GetVisibleName() => "MMD VMD Motion";
    public override string[] _GetRecognizedExtensions() => ["vmd"];
    public override string _GetSaveExtension() => "res";
    public override string _GetResourceType() => "Resource";
    public override int _GetPresetCount() => 0;
    public override string _GetPresetName(int presetIndex) => "Default";
    public override Array<Dictionary> _GetImportOptions(string path, int presetIndex) => [];

    public override Error _Import(
        string sourceFile,
        string savePath,
        Dictionary options,
        Array<string> platformVariants,
        Array<string> genFiles)
    {
        try
        {
            var bytes = Godot.FileAccess.GetFileAsBytes(sourceFile);
            using var stream = new MemoryStream(bytes);
            var document = VmdReader.Read(stream);
            var duration = GetDuration(document);
            Resource resource;
            if (document.CameraFrames.Count > 0 && document.BoneFrames.Count == 0 && document.MorphFrames.Count == 0)
            {
                resource = new MmdCameraMotion { Data = bytes, Duration = duration };
            }
            else
            {
                resource = new MmdMotion { Data = bytes, Duration = duration, SourceModelName = document.ModelName };
            }
            resource.ResourceName = Path.GetFileNameWithoutExtension(sourceFile);
            return ResourceSaver.Save(resource, $"{savePath}.res");
        }
        catch (Exception exception)
        {
            GD.PushError($"VMD import failed for '{sourceFile}': {exception.Message}");
            return Error.ParseError;
        }
    }

    private static double GetDuration(VmdDocument document)
    {
        uint lastFrame = 0;
        foreach (var frames in document.BoneFrames.Values)
            if (frames.Count > 0) lastFrame = Math.Max(lastFrame, frames[^1].Frame);
        foreach (var frames in document.MorphFrames.Values)
            if (frames.Count > 0) lastFrame = Math.Max(lastFrame, frames[^1].Frame);
        if (document.CameraFrames.Count > 0) lastFrame = Math.Max(lastFrame, document.CameraFrames[^1].Frame);
        if (document.IkFrames.Count > 0) lastFrame = Math.Max(lastFrame, document.IkFrames[^1].Frame);
        return lastFrame / 30.0;
    }
}
#endif
