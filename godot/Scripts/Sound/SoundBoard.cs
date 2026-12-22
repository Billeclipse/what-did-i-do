using Godot;

namespace Wdid.Presentation;

/// <summary>
/// Plays the game's sounds through a fixed set of players, so nothing is created while playing. The sounds are made on other
/// threads while the title is up; until they are ready it is simply quiet. Three voices belong to the alarm alone, so it is
/// heard however much else is going on. Its chance (small differences in pitch and level) is its own and never the
/// simulation's.
/// </summary>
public partial class SoundBoard : Node
{
    /// <summary>How often one sound may play at the same time.</summary>
    public const int SameAtOnce = 3;
    private const int Voices = 16;
    private const float FadeSeconds = 1.6f;

    /// <summary>How far the beds step back while music plays, in dB; the hostile one nearly disappears, the chase says it all.</summary>
    private const float BesideMusic = -8f, HostileBesideMusic = -20f;

    private readonly AudioStreamPlayer[] _voices = new AudioStreamPlayer[Voices];
    private readonly SoundId[] _heard = new SoundId[Voices];
    private readonly AudioStreamPlayer[] _beds = new AudioStreamPlayer[Enum.GetValues<BedId>().Length];
    private readonly float[] _levels = new float[Enum.GetValues<BedId>().Length];
    private readonly double[] _last = new double[Enum.GetValues<SoundId>().Length];
    private readonly Random _chance = new();
    private Task<SoundLibrary>? _making;
    private AudioStreamWav[] _effects = Array.Empty<AudioStreamWav>();
    private double _clock = 1;
    private float _back; // 0..1: how much of that step back is done
    private bool _shut;

    public MusicPlayer Music { get; } = new();

    /// <summary>The place's bed, or null for none; the board fades to it.</summary>
    public BedId? Bed { get; set; }

    /// <summary>Dream Tension, 0..1, and whether the dream is hostile: they decide how much of the tension layer is heard, and the chase music.</summary>
    public float Tension { get; set; }
    public bool Hostile { get; set; }

    /// <summary>The beds and the music step back (pause menu, blackout).</summary>
    public bool Hushed { get; set; }

    /// <summary>No effect plays (a tool winds forward, a menu marks its first line).</summary>
    public bool Silent { get; set; }

    /// <summary>How long making the sounds took, once they are ready.</summary>
    public double BuildSeconds { get; private set; }

    /// <summary>How often each sound was started (read by the tests).</summary>
    public int[] Played { get; } = new int[Enum.GetValues<SoundId>().Length];

    public override void _Ready()
    {
        for (var i = 0; i < Voices; i++) AddChild(_voices[i] = new AudioStreamPlayer { Bus = App.EffectsBus });
        for (var i = 0; i < _beds.Length; i++) AddChild(_beds[i] = new AudioStreamPlayer { Bus = App.AmbienceBus });
        AddChild(Music);
        _making = Task.Run(() => SoundLibrary.Build());
    }

    /// <summary>Waits until the sounds are there (tests and tools; the game never waits).</summary>
    public void Finish()
    {
        if (_making is null) return;
        var library = _making.GetAwaiter().GetResult();
        _making = null;
        _effects = library.Effects.Select(Stream).ToArray();
        for (var i = 0; i < _beds.Length; i++) _beds[i].Stream = Stream(library.Beds[i]);
        BuildSeconds = library.BuildSeconds;
    }

    public static AudioStreamWav Stream(SoundData sound) => new()
    {
        Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = Synth.Rate, Stereo = sound.Channels == 2, Data = sound.Pcm,
        LoopMode = sound.Loops ? AudioStreamWav.LoopModeEnum.Forward : AudioStreamWav.LoopModeEnum.Disabled,
        LoopEnd = sound.Pcm.Length / 2 / sound.Channels,
    };

    /// <summary>The same sound again within this is still the same one. Being watched goes on and on; the chime for it must not.</summary>
    private static double Gap(SoundId id) => id switch { SoundId.Noticed => 1.5, SoundId.Alarm => 0.4, _ => 0.05 };

    /// <summary>Plays an effect, or not: when it is already playing three times, just started, or no voice is free.</summary>
    public void Play(SoundId id)
    {
        if (_shut || Silent || _effects.Length == 0 || _clock - _last[(int)id] < Gap(id)) return;
        var (first, end) = id == SoundId.Alarm ? (0, SameAtOnce) : (SameAtOnce, Voices);
        var (free, same) = (-1, 0);
        for (var i = first; i < end; i++)
        {
            if (!_voices[i].Playing) free = i;
            else if (_heard[i] == id) same++;
        }

        if (free < 0 || same >= SameAtOnce) return;
        _last[(int)id] = _clock;
        _heard[free] = id;
        Played[(int)id]++;
        var spread = id <= SoundId.RunGrass ? 1f : 0.25f; // steps repeat the most, so they differ the most
        var voice = _voices[free];
        voice.Stream = _effects[(int)id];
        voice.PitchScale = 1f + (((_chance.NextSingle() * 2f) - 1f) * 0.09f * spread);
        voice.VolumeDb = -2.5f * spread * _chance.NextSingle();
        voice.Play();
        if (id == SoundId.Alarm) Music.Duck();
    }

    /// <summary>The game ends: silence, for good. What still plays when the engine stops would be left behind.</summary>
    public void Shut()
    {
        _shut = true;
        StopEffects();
        Music.Shut();
        foreach (var bed in _beds) bed.Stop();
    }

    /// <summary>Cuts every effect off (tools that jump to another moment).</summary>
    public void StopEffects()
    {
        foreach (var voice in _voices) voice.Stop();
    }

    /// <summary>How many voices play this right now.</summary>
    public int Sounding(SoundId id)
    {
        var count = 0;
        for (var i = 0; i < Voices; i++) if (_heard[i] == id && _voices[i].Playing) count++;
        return count;
    }

    /// <summary>How much of a bed is heard, 0..1.</summary>
    public float Level(BedId bed) => _levels[(int)bed];

    public override void _Process(double delta)
    {
        if (_shut) return;
        _clock += delta;
        Music.Advance((float)delta, Hostile, Hushed);
        if (_making is not null)
        {
            if (!_making.IsCompleted) return;
            Finish();
        }

        var step = (float)delta / FadeSeconds;
        var back = Mathf.MoveToward(_back, Music.Presence, step);
        var moved = back != _back;
        _back = back;
        for (var i = 0; i < _beds.Length; i++)
        {
            var target = (BedId)i switch
            {
                BedId.Tension => Hostile ? 0f : Math.Clamp((Tension - 0.05f) / 0.6f, 0f, 1f),
                BedId.Hostile => Hostile ? 0.75f + (0.25f * Math.Clamp(Tension, 0f, 1f)) : 0f,
                var bed => bed == Bed ? 1f : 0f,
            };
            if (Hushed) target *= 0.35f;
            var level = _levels[i] < target ? MathF.Min(target, _levels[i] + step) : MathF.Max(target, _levels[i] - step);
            if (level == _levels[i] && (level == 0f || !moved)) continue;
            var player = _beds[i];
            if (_levels[i] == 0f) player.Play();
            _levels[i] = level;
            player.VolumeDb = Mathf.LinearToDb(MathF.Max(0.0001f, MathF.Sin(level * MathF.PI / 2f))) // equal power: no dip half way
                + (back * ((BedId)i == BedId.Hostile ? HostileBesideMusic : BesideMusic));
            if (level == 0f) player.Stop();
        }
    }
}
