namespace Wdid.Core.Simulation;

/// <summary>
/// Converts variable frame time (from the engine) into a whole number of fixed simulation steps.
/// Exists so the presentation layer never decides how often the simulation runs: it only reports
/// elapsed real time and asks how many <c>World.Tick()</c> calls are due.
/// </summary>
public sealed class FixedStepClock
{
    private double _accumulator;

    /// <summary>Creates a clock for the given fixed step (seconds).</summary>
    public FixedStepClock(double stepSeconds, int maxStepsPerAdvance)
    {
        if (stepSeconds <= 0) throw new ArgumentOutOfRangeException(nameof(stepSeconds));
        if (maxStepsPerAdvance <= 0) throw new ArgumentOutOfRangeException(nameof(maxStepsPerAdvance));
        StepSeconds = stepSeconds;
        MaxStepsPerAdvance = maxStepsPerAdvance;
    }

    /// <summary>Length of one simulation step in seconds.</summary>
    public double StepSeconds { get; }

    /// <summary>Upper bound of steps returned by one <see cref="Advance"/> call (avoids the "spiral of death").</summary>
    public int MaxStepsPerAdvance { get; }

    /// <summary>How far (0..1) the real time is between the last step and the next one; used for interpolation.</summary>
    public double Alpha => _accumulator / StepSeconds;

    /// <summary>Adds elapsed real time and returns how many fixed steps should run now.</summary>
    public int Advance(double elapsedSeconds)
    {
        if (elapsedSeconds < 0) throw new ArgumentOutOfRangeException(nameof(elapsedSeconds));
        _accumulator += elapsedSeconds;
        // A tiny epsilon keeps 0.02 + 0.03 from rounding down to "almost one step".
        var steps = (int)Math.Floor((_accumulator / StepSeconds) + 1e-9);
        if (steps > MaxStepsPerAdvance)
        {
            steps = MaxStepsPerAdvance;
            _accumulator = 0;
            return steps;
        }

        _accumulator = Math.Max(0, _accumulator - (steps * StepSeconds));
        return steps;
    }
}
