namespace Wdid.SimRunner;

/// <summary>Parsed command-line options of the SimRunner.</summary>
internal sealed record SimRunnerOptions(ulong Seed, string? ScriptPath, float EverySeconds, string? DataDirectory, bool Quiet)
{
    public static SimRunnerOptions Parse(string[] args)
    {
        ulong seed = 7;
        string? script = null, data = null;
        var every = 1f;
        var quiet = false;
        for (var i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"Missing value after {args[i]}.");
            switch (args[i])
            {
                case "--seed": seed = ulong.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
                case "--script": script = Next(); break;
                case "--every": every = float.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture); break;
                case "--data": data = Next(); break;
                case "--quiet": quiet = true; break;
                default: throw new ArgumentException($"Unknown argument '{args[i]}'.");
            }
        }

        return new SimRunnerOptions(seed, script, every, data, quiet);
    }
}
