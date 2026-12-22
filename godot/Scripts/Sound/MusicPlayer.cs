using Godot;

namespace Wdid.Presentation;

/// <summary>
/// Plays the music: one calm song, and the chase over it while the dream is hostile. The calm song waits where it was and
/// goes on from there. Every song begins at full strength, so that its first beat is heard. The files load beside the game; until they are there it is simply quiet.
/// </summary>
public partial class MusicPlayer : Node
{
    /// <summary>Seconds in which the old song goes, the calm one goes for the chase, and it comes back afterwards.</summary>
    public const float SongFade = 2f, ChaseFade = 0.7f, CalmFade = 1.4f;

    /// <summary>A dream that turns hostile again within this many seconds gets the same chase back, not a new one.</summary>
    public const float ChaseKept = 6f;
    private const int Chase = (int)SongId.Chase;
    private const float HushDb = -8f, DuckDb = -8f, DuckSeconds = 0.7f;

    // shortcut: the chase starts within about one mix block (12-23 ms) of the beat, AudioStreamInteractive if that is ever heard
    private const double Early = 0.012;

    private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[Song.All.Count];
    private readonly float[] _levels = new float[Song.All.Count];
    private readonly bool[] _begun = new bool[Song.All.Count]; // playing, or paused at its place
    private bool _shut, _chasing;
    private double _untilBeat = double.MaxValue;
    private float _sinceChase, _duckLeft, _duck, _hush;

    /// <summary>The calm song of the place, or null for none; the player fades to it.</summary>
    public SongId? Current { get; set; }

    /// <summary>False when the player turned the music off: it goes on unheard, and the beds may be as loud as without it.</summary>
    public bool On { get; set; } = true;

    /// <summary>The files have loaded.</summary>
    public bool Loaded { get; private set; }

    /// <summary>How much music there is to step back for, 0..1.</summary>
    public float Presence { get; private set; }

    /// <summary>How far the alarm pushes the music down right now, 0..1.</summary>
    public float Ducked => _duck;

    public override void _Ready()
    {
        for (var i = 0; i < _players.Length; i++)
        {
            AddChild(_players[i] = new AudioStreamPlayer { Bus = App.MusicBus });
            ResourceLoader.LoadThreadedRequest(Song.All[i].Path);
        }
    }

    /// <summary>How much of a song is heard, 0..1 (before hushing and ducking).</summary>
    public float Level(SongId song) => _levels[(int)song];

    /// <summary>Where a song is, in seconds.</summary>
    public double Position(SongId song) => _players[(int)song].GetPlaybackPosition();

    /// <summary>The alarm sounds: make room for a moment.</summary>
    public void Duck() => _duckLeft = DuckSeconds;

    /// <summary>Silence, for good (see <see cref="SoundBoard.Shut"/>).</summary>
    public void Shut()
    {
        if (_shut) return;
        _shut = true;
        foreach (var player in _players) player.Stop();
        if (Loaded) return;
        foreach (var song in Song.All) ResourceLoader.LoadThreadedGet(song.Path)?.Dispose(); // nobody would fetch it any more, and it would leak
    }

    /// <summary>Every frame, from the board.</summary>
    public void Advance(float delta, bool hostile, bool hushed)
    {
        if (_shut || (!Loaded && !Load())) return;
        FollowTheDream(delta, hostile);
        _duckLeft -= delta;
        _duck = _duckLeft > 0f ? MathF.Min(1f, _duck + (delta / 0.08f)) : MathF.Max(0f, _duck - (delta / 0.6f));
        _hush = Mathf.MoveToward(_hush, hushed ? 1f : 0f, delta / 0.5f);
        var step = delta / (_chasing ? ChaseFade : _levels[Chase] > 0f ? CalmFade : SongFade);
        var sum = 0f;
        for (var i = 0; i < _players.Length; i++)
        {
            var wanted = i == Chase ? _chasing : !_chasing && i == (int?)Current;
            if (wanted && !_begun[i]) Begin(i);
            if (!_begun[i]) continue;
            var before = _levels[i];
            _levels[i] = Mathf.MoveToward(before, wanted ? 1f : 0f, step);
            sum += _levels[i];
            if (_levels[i] > 0f)
            {
                if (before == 0f) _players[i].StreamPaused = false;
                _players[i].VolumeDb = Volume(i);
            }
            else if (i == Chase ? _sinceChase > ChaseKept : i != (int?)Current)
            {
                _begun[i] = false;
                _players[i].Stop();
            }
            else if (before > 0f) _players[i].StreamPaused = true;
        }

        Presence = On ? MathF.Min(1f, sum) : 0f;
    }

    /// <summary>The chase comes in on a beat of the song that plays; it leaves at once.</summary>
    private void FollowTheDream(float delta, bool hostile)
    {
        if (!hostile)
        {
            _sinceChase = _chasing ? 0f : _sinceChase + delta;
            _chasing = false;
            _untilBeat = double.MaxValue;
        }
        else if (!_chasing && (_begun[Chase] || BeatComes()))
        {
            _chasing = true;
            if (!_begun[Chase]) Begin(Chase);
        }
    }

    private bool BeatComes()
    {
        if (Current is not { } song || !_begun[(int)song]) return true;
        var before = _untilBeat;
        _untilBeat = Song.Beat - (Position(song) % Song.Beat);
        return _untilBeat < Early || _untilBeat > before; // about to come, or gone by since the last frame
    }

    private void Begin(int song)
    {
        _begun[song] = true;
        _levels[song] = 1f;
        _players[song].StreamPaused = false;
        _players[song].VolumeDb = Volume(song);
        _players[song].Play((float)Song.All[song].Start);
    }

    private float Volume(int song) =>
        Song.All[song].Gain + (_hush * HushDb) + (_duck * DuckDb) + Mathf.LinearToDb(MathF.Max(0.0001f, MathF.Sin(_levels[song] * MathF.PI / 2f)));

    private bool Load()
    {
        foreach (var song in Song.All)
            if (ResourceLoader.LoadThreadedGetStatus(song.Path) == ResourceLoader.ThreadLoadStatus.InProgress) return false;
        for (var i = 0; i < _players.Length; i++)
        {
            var stream = (AudioStreamOggVorbis)ResourceLoader.LoadThreadedGet(Song.All[i].Path);
            (stream.Loop, stream.LoopOffset) = (true, Song.All[i].LoopStart);
            _players[i].Stream = stream;
        }

        return Loaded = true;
    }
}
