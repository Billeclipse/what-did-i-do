using Wdid.Core.Config;
using Wdid.Core.Randomness;

namespace Wdid.Core.MiniGames;

/// <summary>
/// Totem: a sequence of 4–6 symbols flashes one by one; then repeat it (Simon-style). One wrong symbol or running
/// out of time loses; the full sequence wins.
/// </summary>
public sealed class TotemGame : IMiniGame
{
    public const string GameId = "totem";
    private readonly TotemConfig _cfg;
    private TotemState _s = new();

    public TotemGame(TotemConfig config) => _cfg = config;

    public string Id => GameId;
    public string Instructions => "Watch the symbols, then repeat them with 1–4 (or the arrow keys).";
    public MiniGameStatus Status => _s.Status;

    public IReadOnlyList<int> Sequence => _s.Sequence;
    public int SymbolCount => _cfg.SymbolCount;
    public bool Showing => _s.Showing;

    /// <summary>Symbol flashing right now during the show phase, or -1.</summary>
    public int FlashingSymbol
    {
        get
        {
            if (!_s.Showing) return -1;
            var slot = _cfg.FlashSeconds + _cfg.GapSeconds;
            var index = (int)(_s.ShowElapsed / slot);
            var within = _s.ShowElapsed - (index * slot);
            return index < _s.Sequence.Count && within < _cfg.FlashSeconds ? _s.Sequence[index] : -1;
        }
    }

    /// <summary>How many symbols the player has repeated correctly.</summary>
    public int Entered => _s.InputIndex;
    public float TimeLeft => _s.Showing ? _cfg.InputTimeLimitSeconds : MathF.Max(0, _cfg.InputTimeLimitSeconds - _s.InputElapsed);

    public void Start(int seed)
    {
        var rng = new SplitMix64Random((ulong)seed);
        var length = rng.NextInt(_cfg.MinLength, _cfg.MaxLength + 1);
        _s = new TotemState { Showing = true };
        for (var i = 0; i < length; i++) _s.Sequence.Add(rng.NextInt(0, _cfg.SymbolCount));
    }

    public void Apply(MiniGameInput input)
    {
        if (_s.Status != MiniGameStatus.Running || _s.Showing || input.Kind != MiniGameInputKind.Symbol) return;
        if (input.Symbol != _s.Sequence[_s.InputIndex])
        {
            _s.Status = MiniGameStatus.Failed;
            return;
        }

        _s.InputIndex++;
        if (_s.InputIndex >= _s.Sequence.Count) _s.Status = MiniGameStatus.Succeeded;
    }

    public void Tick(float dt)
    {
        if (_s.Status != MiniGameStatus.Running) return;
        if (_s.Showing)
        {
            _s.ShowElapsed += dt;
            if (_s.ShowElapsed >= _s.Sequence.Count * (_cfg.FlashSeconds + _cfg.GapSeconds)) _s.Showing = false;
            return;
        }

        _s.InputElapsed += dt;
        if (_s.InputElapsed >= _cfg.InputTimeLimitSeconds) _s.Status = MiniGameStatus.Failed;
    }

    public MiniGameInput? SuggestInput(bool aimToWin)
    {
        if (_s.Status != MiniGameStatus.Running || _s.Showing) return null;
        var correct = _s.Sequence[_s.InputIndex];
        return MiniGameInput.Choose(aimToWin ? correct : (correct + 1) % _cfg.SymbolCount);
    }

    public string SaveState() => MiniGameJson.Save(_s);
    public void LoadState(string json) => _s = MiniGameJson.Load<TotemState>(json);

    private sealed class TotemState
    {
        public List<int> Sequence { get; set; } = new();
        public bool Showing { get; set; }
        public float ShowElapsed { get; set; }
        public int InputIndex { get; set; }
        public float InputElapsed { get; set; }
        public MiniGameStatus Status { get; set; }
    }
}
