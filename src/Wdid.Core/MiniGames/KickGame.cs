using Wdid.Core.Config;
using Wdid.Core.Randomness;

namespace Wdid.Core.MiniGames;

/// <summary>
/// Kick: a marker sweeps back and forth across a bar; press while it is inside the target zone. Each hit shrinks the
/// zone and moves it; N hits in a row win, a miss resets the streak, too many misses or the time limit lose.
/// </summary>
public sealed class KickGame : IMiniGame
{
    public const string GameId = "kick";
    private const float MinZoneWidth = 0.05f;
    private readonly KickConfig _cfg;
    private KickState _s = new();

    public KickGame(KickConfig config) => _cfg = config;

    public string Id => GameId;
    public string Instructions => "Press SPACE when the marker is inside the zone — 3 in a row.";
    public MiniGameStatus Status => _s.Status;

    /// <summary>Marker position 0..1.</summary>
    public float Marker => _s.Marker;
    public float ZoneCenter => _s.ZoneCenter;
    public float ZoneWidth => _s.ZoneWidth;
    public int Streak => _s.Streak;
    public int HitsToWin => _cfg.HitsToWin;
    public int Misses => _s.Misses;
    public int MissesToLose => _cfg.MissesToLose;
    public float TimeLeft => MathF.Max(0, _cfg.TimeLimitSeconds - _s.Elapsed);

    public void Start(int seed)
    {
        _s = new KickState { RngState = (ulong)seed, Direction = 1, ZoneWidth = _cfg.StartZoneWidth };
        PlaceZone();
    }

    public void Apply(MiniGameInput input)
    {
        if (_s.Status != MiniGameStatus.Running || input.Kind != MiniGameInputKind.Press) return;
        if (MathF.Abs(_s.Marker - _s.ZoneCenter) <= _s.ZoneWidth / 2f)
        {
            _s.Streak++;
            _s.ZoneWidth = MathF.Max(MinZoneWidth, _s.ZoneWidth - _cfg.ShrinkPerHit);
            PlaceZone();
            if (_s.Streak >= _cfg.HitsToWin) _s.Status = MiniGameStatus.Succeeded;
        }
        else
        {
            _s.Streak = 0;
            _s.Misses++;
            if (_s.Misses >= _cfg.MissesToLose) _s.Status = MiniGameStatus.Failed;
        }
    }

    public void Tick(float dt)
    {
        if (_s.Status != MiniGameStatus.Running) return;
        _s.Elapsed += dt;
        _s.Marker += _s.Direction * _cfg.SweepPerSecond * dt;
        if (_s.Marker >= 1f) { _s.Marker = 2f - _s.Marker; _s.Direction = -1; }
        if (_s.Marker <= 0f) { _s.Marker = -_s.Marker; _s.Direction = 1; }
        if (_s.Elapsed >= _cfg.TimeLimitSeconds) _s.Status = MiniGameStatus.Failed;
    }

    public MiniGameInput? SuggestInput(bool aimToWin)
    {
        if (_s.Status != MiniGameStatus.Running) return null;
        var inside = MathF.Abs(_s.Marker - _s.ZoneCenter) <= _s.ZoneWidth / 4f;
        var outside = MathF.Abs(_s.Marker - _s.ZoneCenter) > _s.ZoneWidth;
        return aimToWin ? (inside ? MiniGameInput.Press : null) : (outside ? MiniGameInput.Press : null);
    }

    public string SaveState() => MiniGameJson.Save(_s);
    public void LoadState(string json) => _s = MiniGameJson.Load<KickState>(json);

    private void PlaceZone()
    {
        var rng = new SplitMix64Random(_s.RngState);
        var half = _s.ZoneWidth / 2f;
        _s.ZoneCenter = half + ((float)rng.NextDouble() * (1f - (2f * half)));
        _s.RngState = rng.State;
    }

    private sealed class KickState
    {
        public ulong RngState { get; set; }
        public float Marker { get; set; }
        public int Direction { get; set; }
        public float ZoneCenter { get; set; }
        public float ZoneWidth { get; set; }
        public int Streak { get; set; }
        public int Misses { get; set; }
        public float Elapsed { get; set; }
        public MiniGameStatus Status { get; set; }
    }
}
