using GodotMmd.Core.Playback;

namespace GodotMmd.Core.Tests;

internal static class ClockTests
{
    public static void IsMonotonic()
    {
        var clock = new PlaybackClock();
        clock.Play();
        clock.Advance(0.25);
        clock.ObserveAudioTime(0.24);
        TestAssert.Near(0.25, clock.CurrentTime);
        clock.ObserveAudioTime(0.40);
        TestAssert.Near(0.40, clock.CurrentTime);
    }

    public static void SupportsPauseSpeedSeekAndStop()
    {
        var clock = new PlaybackClock { Speed = 2.0 };
        clock.Play();
        clock.Advance(0.25);
        TestAssert.Near(0.5, clock.CurrentTime);
        clock.Pause();
        clock.Advance(10);
        TestAssert.Near(0.5, clock.CurrentTime);
        clock.Seek(1.25);
        TestAssert.Near(1.25, clock.CurrentTime);
        clock.Stop();
        TestAssert.Near(0, clock.CurrentTime);
        TestAssert.Equal(false, clock.Playing);
    }

    public static void WrapsAtDurationAndReportsDiscontinuity()
    {
        var clock = new PlaybackClock { Duration = 1.0, Loop = true };
        clock.Play();
        clock.Advance(1.25);
        TestAssert.Near(0.25, clock.CurrentTime);
        TestAssert.Equal(true, clock.Discontinuous);
        clock.ClearDiscontinuity();
        TestAssert.Equal(false, clock.Discontinuous);

        clock.Loop = false;
        clock.Seek(0.9);
        clock.Play();
        clock.Advance(0.2);
        TestAssert.Near(1.0, clock.CurrentTime);
        TestAssert.Equal(false, clock.Playing);
    }
}
