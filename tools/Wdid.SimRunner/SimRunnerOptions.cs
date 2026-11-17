namespace Wdid.SimRunner;

/// <summary>Parsed command-line options of the SimRunner.</summary>
internal sealed record SimRunnerOptions(ulong Seed, string? ScriptPath, float EverySeconds, string? DataDirectory, bool Quiet,
    string? ReplayPath = null, bool Timeline = false, bool Loose = false, int Layer = 1, string? Carry = null)
{
    public const string Usage =
        "Usage: Wdid.SimRunner [--seed N] (--script path.json | --replay recording.json | --replay-loose recording.json) [--layer N [--carry verdict-tier]] [--timeline] [--every seconds] [--data folder] [--quiet]";

    public static SimRunnerOptions Parse(string[] args)
    {
        ulong seed = 7;
        string? script = null, data = null, replay = null;
        var every = 1f;
        var quiet = false;
        var timeline = false;
        var loose = false;
        var layer = 1;
        string? carry = null;
        for (var i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"Missing value after {args[i]}.");
            switch (args[i])
            {
                case "--seed": seed = ulong.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
                case "--script": script = Next(); break;
                case "--replay": replay = Next(); break;
                case "--replay-loose": replay = Next(); loose = true; break;
                case "--timeline": timeline = true; break;
                case "--carry": carry = Next(); break;
                case "--layer": layer = int.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
                case "--every": every = float.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
                case "--data": data = Next(); break;
                case "--quiet": quiet = true; break;
                default: throw new ArgumentException($"Unknown argument '{args[i]}'.");
            }
        }

        if (script is not null && replay is not null) throw new ArgumentException("Use either --script or a replay, not both.");
        if (layer < 1) throw new ArgumentException("--layer counts from 1.");
        if (carry is not null && layer == 1) throw new ArgumentException("--carry needs --layer 2 or deeper: nothing carries into the first layer.");
        if (layer != 1 && replay is not null) throw new ArgumentException("--layer is for scripts; a recording starts in the layer it was recorded in.");
        return new SimRunnerOptions(seed, script, every, data, quiet, replay, timeline, loose, layer, carry);
    }
}
