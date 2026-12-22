using Wdid.Core.Config;

namespace Wdid.Core.MiniGames;

/// <summary>
/// Breathe: hold to inhale (the circle grows), release while it is inside the target ring. N good breaths win;
/// releasing outside the ring or holding until the circle is full is a mistake; too many mistakes or the time limit lose.
/// </summary>
public sealed class BreatheGame : IMiniGame
{
    public const string GameId = "breathe";
    private readonly BreatheConfig _cfg;
    private BreatheState _s = new();

    public BreatheGame(BreatheConfig config) => _cfg = config;

    public string Id => GameId;
    public string Instructions => "Hold SPACE to breathe in, release inside the ring.";
    public MiniGameStatus Status => _s.Status;

    /// <summary>Circle size 0..1.</summary>
    public float Radius => _s.Radius;
    public bool Holding => _s.Holding;
    public float TargetMin => _cfg.TargetMin;
    public float TargetMax => _cfg.TargetMax;
    public int GoodBreaths => _s.Good;
    public int BreathsToWin => _cfg.BreathsToWin;
    public int Mistakes => _s.Mistakes;
    public int MistakesToLose => _cfg.MistakesToLose;
    public float TimeLeft => MathF.Max(0, _cfg.TimeLimitSeconds - _s.Elapsed);

    public void Start(int seed) => _s = new BreatheState();

    public void Apply(MiniGameInput input)
    {
        if (_s.Status != MiniGameStatus.Running) return;
        switch (input.Kind)
        {
            case MiniGameInputKind.Press:
                _s.Holding = true;
                break;
            case MiniGameInputKind.Release when _s.Holding:
                _s.Holding = false;
                if (_s.Radius >= _cfg.TargetMin && _s.Radius <= _cfg.TargetMax) _s.Good++;
                else _s.Mistakes++;
                UpdateStatus();
                break;
        }
    }

    public void Tick(float dt)
    {
        if (_s.Status != MiniGameStatus.Running) return;
        _s.Elapsed += dt;
        if (_s.Holding)
        {
            _s.Radius += _cfg.GrowPerSecond * dt;
            if (_s.Radius >= 1f)
            {
                // Held too long: forced exhale counts as a mistake.
                _s.Radius = 1f;
                _s.Holding = false;
                _s.Mistakes++;
            }
        }
        else
        {
            _s.Radius = MathF.Max(0, _s.Radius - (_cfg.ShrinkPerSecond * dt));
        }

        UpdateStatus();
    }

    public MiniGameInput? SuggestInput(bool aimToWin)
    {
        if (_s.Status != MiniGameStatus.Running) return null;
        if (!aimToWin) return _s.Holding ? MiniGameInput.Release : MiniGameInput.Press;
        if (!_s.Holding) return _s.Radius <= 0.01f ? MiniGameInput.Press : null;
        return _s.Radius >= (_cfg.TargetMin + _cfg.TargetMax) / 2f ? MiniGameInput.Release : null;
    }

    public string SaveState() => MiniGameJson.Save(_s);
    public void LoadState(string json) => _s = MiniGameJson.Load<BreatheState>(json);

    private void UpdateStatus()
    {
        if (_s.Good >= _cfg.BreathsToWin) _s.Status = MiniGameStatus.Succeeded;
        else if (_s.Mistakes >= _cfg.MistakesToLose || _s.Elapsed >= _cfg.TimeLimitSeconds) _s.Status = MiniGameStatus.Failed;
    }

    private sealed class BreatheState
    {
        public float Radius { get; set; }
        public bool Holding { get; set; }
        public int Good { get; set; }
        public int Mistakes { get; set; }
        public float Elapsed { get; set; }
        public MiniGameStatus Status { get; set; }
    }
}
