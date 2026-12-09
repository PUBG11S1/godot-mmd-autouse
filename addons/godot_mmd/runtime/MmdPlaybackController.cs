using Godot;
using GodotMmd.Core.Playback;

namespace GodotMmd;

[GlobalClass]
public partial class MmdPlaybackController : Node
{
    [Export] public AudioStreamPlayer? AudioPlayer { get; set; }
    [Export] public Godot.Collections.Array<MmdModel> Models { get; set; } = [];
    [Export] public MmdCamera? Camera { get; set; }
    [Export] public bool Loop { get; set; } = true;
    [Export] public bool Autoplay { get; set; }
    [Export(PropertyHint.Range, "0.1,3.0,0.05")] public double Speed { get; set; } = 1.0;
    public double CurrentTime => _clock.CurrentTime;
    public bool Playing => _clock.Playing;

    private readonly PlaybackClock _clock = new();
    private double _outputLatency;
    private readonly Dictionary<MmdModel, double> _simulationTimes = [];
    private readonly Dictionary<MmdModel, MmdMotion?> _warmMotions = [];
    private readonly Dictionary<MmdModel, (double Speed, double Step)> _timelineSettings = [];

    public override void _Ready()
    {
        _outputLatency = AudioServer.GetOutputLatency();
        ConfigureClock();
        foreach (var model in Models)
            if (UsesTransportPhysics(model)) model.Physics!.PlaybackDriven = true;
        ApplyCurrentTime();
        if (Autoplay)
            Play();
    }

    public override void _Process(double delta)
    {
        if (!_clock.Playing)
            return;
        ConfigureClock();
        if (AudioPlayer is { Playing: true })
        {
            var audioTime = AudioPlayer.GetPlaybackPosition()
                + AudioServer.GetTimeSinceLastMix()
                - _outputLatency;
            _clock.ObserveAudioTime(Math.Max(0, audioTime));
        }
        else
        {
            _clock.Advance(delta);
        }
        ApplyCurrentTime();
        HandleDiscontinuity();
    }

    public void Play()
    {
        ConfigureClock();
        _clock.Play();
        foreach (var model in Models)
            if (model.Physics is not null) model.Physics.SimulationPlaying = true;
        if (AudioPlayer?.Stream is not null)
        {
            AudioPlayer.PitchScale = (float)Speed;
            if (!AudioPlayer.Playing)
                AudioPlayer.Play((float)_clock.CurrentTime);
            AudioPlayer.StreamPaused = false;
        }
        ApplyCurrentTime();
    }

    public void Pause()
    {
        _clock.Pause();
        foreach (var model in Models)
            if (model.Physics is not null) model.Physics.SimulationPlaying = false;
        if (AudioPlayer is not null)
            AudioPlayer.StreamPaused = true;
    }

    public void Stop()
    {
        _clock.Stop();
        foreach (var model in Models)
            if (model.Physics is not null) model.Physics.SimulationPlaying = false;
        AudioPlayer?.Stop();
        ApplyCurrentTime();
        HandleDiscontinuity();
    }

    public void Seek(double seconds)
    {
        ConfigureClock();
        _clock.Seek(seconds);
        if (AudioPlayer?.Stream is not null)
        {
            if (!AudioPlayer.Playing && _clock.Playing)
                AudioPlayer.Play((float)_clock.CurrentTime);
            else if (AudioPlayer.Playing)
                AudioPlayer.Seek((float)_clock.CurrentTime);
        }
        var rebuildWithAudio = AudioPlayer is { Playing: true } && Models.Any(UsesTransportPhysics);
        var wasPaused = AudioPlayer?.StreamPaused ?? false;
        if (rebuildWithAudio) AudioPlayer!.StreamPaused = true;
        try
        {
            ApplyCurrentTime();
            HandleDiscontinuity();
        }
        finally
        {
            if (rebuildWithAudio) AudioPlayer!.StreamPaused = wasPaused;
        }
    }

    public override void _ExitTree()
    {
        foreach (var model in Models)
            if (GodotObject.IsInstanceValid(model) && model.Physics is { } physics && GodotObject.IsInstanceValid(physics))
                physics.PlaybackDriven = false;
    }

    private void ConfigureClock()
    {
        _clock.Speed = Speed;
        _clock.Loop = Loop;
        _clock.Duration = CalculateDuration();
        if (AudioPlayer is not null)
            AudioPlayer.PitchScale = (float)Speed;
    }

    private double CalculateDuration()
    {
        var duration = Camera?.Motion?.Duration ?? 0;
        foreach (var model in Models)
            duration = Math.Max(duration, model.Motion?.Duration ?? 0);
        if (AudioPlayer?.Stream is not null)
            duration = Math.Max(duration, AudioPlayer.Stream.GetLength());
        return duration;
    }

    private void HandleDiscontinuity()
    {
        if (!_clock.Discontinuous)
            return;
        if (_clock.Playing && AudioPlayer?.Stream is not null)
        {
            if (AudioPlayer.Playing)
                AudioPlayer.Seek((float)_clock.CurrentTime);
            else
                AudioPlayer.Play((float)_clock.CurrentTime);
        }
        _clock.ClearDiscontinuity();
    }

    private void ApplyCurrentTime()
    {
        foreach (var model in Models)
        {
            if (UsesTransportPhysics(model))
            {
                model.Physics!.PlaybackDriven = true;
                if (_clock.Discontinuous || !_simulationTimes.ContainsKey(model)
                    || !_warmMotions.TryGetValue(model, out var motion) || !ReferenceEquals(motion, model.Motion))
                    RebuildPhysics(model, _clock.CurrentTime);
                else
                    AdvancePhysics(model, _clock.CurrentTime);
            }
            else if (_clock.Discontinuous)
            {
                model.ApplyAnimationAt(_clock.CurrentTime);
                model.Physics?.ResetPhysics();
                model.Physics?.ApplyToSkeleton();
            }
            else model.ApplyAt(_clock.CurrentTime);
        }
        Camera?.ApplyAt(_clock.CurrentTime);
    }

    private static bool UsesTransportPhysics(MmdModel model) => model.Physics is { UseBulletPhysics: true, Definition: { } definition }
        && definition.GetMeta("mmd_transport_physics", false).AsBool();

    private static double PhysicsStepFor(MmdModel model) => 1.0 / Math.Clamp(
        model.Physics!.Definition!.GetMeta("mmd_physics_hz", 120).AsInt32(), 30, 240);

    private void RebuildPhysics(MmdModel model, double seconds)
    {
        var physics = model.Physics!;
        var fixedStep = PhysicsStepFor(model);
        if (!physics.Enabled)
        {
            _simulationTimes[model] = seconds;
            model.ApplyAnimationAt(seconds);
            return;
        }
        model.ApplyAnimationAt(0);
        var sameMotion = _warmMotions.TryGetValue(model, out var motion) && ReferenceEquals(motion, model.Motion);
        var settings = (Speed, fixedStep);
        var sameSettings = _timelineSettings.TryGetValue(model, out var previousSettings) && previousSettings == settings;
        var restoredTime = sameMotion && sameSettings ? physics.RestoreTimelineState(seconds) : -1;
        if (restoredTime < 0)
        {
            if (!sameMotion || !sameSettings || !physics.RestoreWarmState())
            {
                physics.ResetPhysics();
                for (var step = 0; step < (int)Math.Ceiling(physics.WarmupSeconds / fixedStep); step++)
                {
                    model.ApplyAnimationAt(0);
                    physics.AdvanceSimulation(fixedStep);
                }
                physics.SaveWarmState();
                _warmMotions[model] = model.Motion;
            }
            physics.ClearTimelineCache();
            restoredTime = 0;
        }
        _timelineSettings[model] = settings;
        _simulationTimes[model] = restoredTime;
        // Replay from a warmed, valid initial pose. Resetting directly into a
        // dance pose can put the garment inside a leg and trap the solver there.
        AdvancePhysics(model, seconds);
    }

    private void AdvancePhysics(MmdModel model, double seconds)
    {
        var physics = model.Physics!;
        var settings = (Speed, PhysicsStepFor(model));
        if (_timelineSettings.TryGetValue(model, out var previousSettings) && previousSettings != settings)
            physics.ClearTimelineCache();
        _timelineSettings[model] = settings;
        var time = _simulationTimes[model];
        var fixedStep = PhysicsStepFor(model);
        var mediaStep = fixedStep * Math.Max(0.1, Speed);
        if (physics.Enabled)
        {
            while (time + mediaStep <= seconds + 1e-9)
            {
                time += mediaStep;
                model.ApplyAnimationAt(time);
                physics.AdvanceSimulation(fixedStep);
                physics.CacheTimelineState(time);
            }
        }
        else time = seconds;
        _simulationTimes[model] = time;
        model.ApplyAt(seconds);
    }
}
