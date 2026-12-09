using GodotMmd.Core.Vmd;
using GodotMmd.Core.Animation;

namespace GodotMmd.Core.Tests;

internal static class VmdReaderTests
{
    public static void ReadsCamera()
    {
        using var stream = VmdFixture.SingleCamera();
        var document = VmdReader.Read(stream);

        TestAssert.Equal(1, document.CameraFrames.Count);
        var frame = document.CameraFrames[0];
        TestAssert.Equal((uint)30, frame.Frame);
        TestAssert.Near(-35.0, frame.Distance);
        TestAssert.Near(45.0, frame.FieldOfView);
        TestAssert.Equal(true, frame.IsPerspective);
    }

    public static void ReadsModelMotion()
    {
        using var stream = VmdFixture.ModelMotion();
        var document = VmdReader.Read(stream);

        TestAssert.Equal(2, document.BoneFrames["センター"].Count);
        TestAssert.Equal(2, document.MorphFrames["笑い"].Count);
        TestAssert.Equal(1, document.IkFrames.Count);
        TestAssert.Equal(false, document.IkFrames[0].States["左足ＩＫ"]);
    }

    public static void SamplesModelMotion()
    {
        using var stream = VmdFixture.ModelMotion();
        var sampler = new VmdSampler(VmdReader.Read(stream));

        var bone = sampler.SampleBone("センター", 0.5);
        TestAssert.Near(5.0, bone.Translation.X, 0.002);
        TestAssert.Near(0.5, sampler.SampleMorph("笑い", 0.5), 0.0001);
        TestAssert.Equal(false, sampler.SampleIkEnabled("左足ＩＫ", 0.5));
        TestAssert.Equal(true, sampler.SampleIkEnabled("右足ＩＫ", 0.5));
    }
}
