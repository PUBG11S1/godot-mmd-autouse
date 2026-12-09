using System.Numerics;
using GodotMmd.Core.Vmd;

namespace GodotMmd.Core.Animation;

public readonly record struct BoneSample(Vector3 Translation, Quaternion Rotation);

public readonly record struct CameraSample(
    Vector3 Target,
    Vector3 Rotation,
    float Distance,
    float FieldOfView,
    bool IsPerspective);

public sealed class VmdSampler
{
    private readonly VmdDocument _document;

    public VmdSampler(VmdDocument document) => _document = document;

    public BoneSample SampleBone(string name, double seconds)
    {
        if (!_document.BoneFrames.TryGetValue(name, out var frames) || frames.Count == 0)
            return new BoneSample(Vector3.Zero, Quaternion.Identity);
        var (left, right, factor) = FindRange(frames, seconds, frame => frame.Frame);
        if (left == right)
            return new BoneSample(left.Translation, left.Rotation);
        var x = right.Interpolation[0].Sample(factor);
        var y = right.Interpolation[1].Sample(factor);
        var z = right.Interpolation[2].Sample(factor);
        var rotation = right.Interpolation[3].Sample(factor);
        return new BoneSample(
            new Vector3(
                Lerp(left.Translation.X, right.Translation.X, x),
                Lerp(left.Translation.Y, right.Translation.Y, y),
                Lerp(left.Translation.Z, right.Translation.Z, z)),
            Quaternion.Normalize(Quaternion.Slerp(left.Rotation, right.Rotation, rotation)));
    }

    public float SampleMorph(string name, double seconds)
    {
        if (!_document.MorphFrames.TryGetValue(name, out var frames) || frames.Count == 0)
            return 0;
        var (left, right, factor) = FindRange(frames, seconds, frame => frame.Frame);
        return left == right ? left.Weight : Lerp(left.Weight, right.Weight, factor);
    }

    public bool SampleIkEnabled(string name, double seconds)
    {
        var targetFrame = SecondsToFrame(seconds);
        for (var index = UpperBound(_document.IkFrames, targetFrame, frame => frame.Frame) - 1; index >= 0; index--)
        {
            if (_document.IkFrames[index].States.TryGetValue(name, out var enabled))
                return enabled;
        }
        return true;
    }

    public CameraSample SampleCamera(double seconds)
    {
        var frames = _document.CameraFrames;
        if (frames.Count == 0)
            return new CameraSample(Vector3.Zero, Vector3.Zero, 0, 45, true);
        var (left, right, factor) = FindRange(frames, seconds, frame => frame.Frame);
        if (left == right)
            return new CameraSample(left.Position, left.Rotation, left.Distance, left.FieldOfView, left.IsPerspective);
        var x = right.Interpolation[0].Sample(factor);
        var y = right.Interpolation[1].Sample(factor);
        var z = right.Interpolation[2].Sample(factor);
        var rotation = right.Interpolation[3].Sample(factor);
        var distance = right.Interpolation[4].Sample(factor);
        var fov = right.Interpolation[5].Sample(factor);
        return new CameraSample(
            new Vector3(Lerp(left.Position.X, right.Position.X, x), Lerp(left.Position.Y, right.Position.Y, y), Lerp(left.Position.Z, right.Position.Z, z)),
            Vector3.Lerp(left.Rotation, right.Rotation, rotation),
            Lerp(left.Distance, right.Distance, distance),
            Lerp(left.FieldOfView, right.FieldOfView, fov),
            factor < 1 ? left.IsPerspective : right.IsPerspective);
    }

    private static (T Left, T Right, float Factor) FindRange<T>(IReadOnlyList<T> frames, double seconds, Func<T, uint> getFrame)
    {
        var target = SecondsToFrame(seconds);
        var rightIndex = UpperBound(frames, target, getFrame);
        if (rightIndex == 0) return (frames[0], frames[0], 0);
        if (rightIndex >= frames.Count) return (frames[^1], frames[^1], 0);
        var left = frames[rightIndex - 1];
        var right = frames[rightIndex];
        var leftFrame = getFrame(left);
        var span = getFrame(right) - leftFrame;
        var factor = span == 0 ? 0 : (float)((target - leftFrame) / span);
        return (left, right, Math.Clamp(factor, 0, 1));
    }

    private static int UpperBound<T>(IReadOnlyList<T> frames, double target, Func<T, uint> getFrame)
    {
        var low = 0;
        var high = frames.Count;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (getFrame(frames[middle]) <= target) low = middle + 1;
            else high = middle;
        }
        return low;
    }

    private static double SecondsToFrame(double seconds) => Math.Max(0, seconds) * 30.0;
    private static float Lerp(float left, float right, float factor) => left + (right - left) * factor;
}
