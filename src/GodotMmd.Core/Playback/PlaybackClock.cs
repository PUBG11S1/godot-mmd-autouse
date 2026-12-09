namespace GodotMmd.Core.Playback;

public sealed class PlaybackClock
{
    public double CurrentTime { get; private set; }
    public bool Playing { get; private set; }
    public double Speed { get; set; } = 1.0;
    public double Duration { get; set; }
    public bool Loop { get; set; }
    public bool Discontinuous { get; private set; }

    public void Play() => Playing = true;
    public void Pause() => Playing = false;

    public void Stop()
    {
        Playing = false;
        SetTime(0, true);
    }

    public void Advance(double deltaSeconds)
    {
        if (!Playing || deltaSeconds <= 0)
            return;
        SetTime(CurrentTime + deltaSeconds * Math.Max(0, Speed), false);
    }

    public void ObserveAudioTime(double seconds)
    {
        if (Playing && seconds >= CurrentTime)
            SetTime(seconds, false);
    }

    public void Seek(double seconds) => SetTime(seconds, true);

    public void ClearDiscontinuity() => Discontinuous = false;

    private void SetTime(double seconds, bool forcedDiscontinuity)
    {
        var value = Math.Max(0, seconds);
        if (Duration > 0 && value >= Duration)
        {
            if (Loop)
            {
                value %= Duration;
                forcedDiscontinuity = true;
            }
            else
            {
                value = Duration;
                Playing = false;
            }
        }
        CurrentTime = value;
        Discontinuous |= forcedDiscontinuity;
    }
}
