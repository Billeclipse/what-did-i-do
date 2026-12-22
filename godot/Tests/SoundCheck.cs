using System.Globalization;
using Godot;

namespace Wdid.Presentation.Tests;

/// <summary>
/// Headless check of the generated sounds: measures every one (<see cref="SoundMeter"/>), prints the table for
/// docs/progress.md, and tries out the board: never more than three of a kind, the alarm through a full board, beds that fade.
/// Prints SOUND CHECK PASSED (exit 0) or the failures (exit 1).
/// <c>-- --export &lt;folder&gt;</c> also writes every sound there as a WAV file, to be judged by ear.
/// </summary>
public partial class SoundCheck : Node
{
    private readonly List<string> _failures = new();

    public override async void _Ready()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            App.Of(this).Rehearsal = true;
            Check("the meter finds a clipped, a crooked, a silent, a shrill and a jumping sound, and nothing in a clean one", TheMeterWorks());
            var library = SoundLibrary.Build(threads: 1);
            Measure(library);
            var board = App.Of(this).Sound;
            board.Finish();
            GD.Print($"  built in {board.BuildSeconds:0.00} s at the start of the game, {library.BuildSeconds:0.00} s on a single core ({library.Effects.Count} effects, {library.Beds.Count} beds, {library.Effects.Concat(library.Beds).Sum(s => s.Pcm.Length) / 1e6:0.0} MB)");
            Check("all sounds are built in under a second", board.BuildSeconds < 1);
            await TheBoardWorks(board);
            var args = OS.GetCmdlineUserArgs();
            var export = Array.IndexOf(args, "--export");
            if (export >= 0 && export + 1 < args.Length) Export(library, args[export + 1]);
        }
        catch (Exception e)
        {
            _failures.Add(e.ToString());
        }

        if (_failures.Count == 0) GD.Print("SOUND CHECK PASSED");
        else GD.PrintErr("SOUND CHECK FAILED: " + string.Join("; ", _failures));
        App.Of(this).Quit(_failures.Count == 0 ? 0 : 1);
    }

    private void Measure(SoundLibrary library)
    {
        GD.Print("| Sound | Length (s) | Peak (dB) | Loudness (dB) | Main pitches (Hz) | Above 4 kHz |");
        GD.Print("| --- | --- | --- | --- | --- | --- |");
        var sounds = library.Effects.Select((s, i) => (Name: ((SoundId)i).ToString(), s)).Concat(library.Beds.Select((s, i) => (Name: $"{(BedId)i} (loop)", s)));
        var meters = sounds.Select(s => SoundMeter.Of(s.Name, s.s)).ToList();
        foreach (var m in meters)
        {
            GD.Print($"| {m.Name} | {m.Seconds:0.00} | {20 * Math.Log10(m.Peak):0.0} | {m.Loudness:0.0} | {string.Join(", ", m.Pitches)} | {m.High * 100:0.0} % |");
            foreach (var fault in m.Faults()) _failures.Add($"{m.Name} {fault}");
        }

        var alarm = meters[(int)SoundId.Alarm];
        Check("the alarm is the loudest of all, and well above every bed", meters.All(m => m == alarm || m.Loudness < alarm.Loudness - (m.Loops ? 6f : 0f)));
    }

    private static bool TheMeterWorks()
    {
        bool Finds(Func<int, float> wave, bool loops, string? fault, int length = Synth.Rate)
        {
            var pcm = new byte[length * 2];
            for (var i = 0; i < length; i++) BitConverter.TryWriteBytes(pcm.AsSpan(i * 2), (short)(Math.Clamp(wave(i), -1f, 1f) * short.MaxValue));
            var faults = SoundMeter.Of("test", new SoundData(pcm, 1, loops)).Faults();
            return fault is null ? faults.Count == 0 : faults.Count == 1 && faults[0].Contains(fault);
        }

        float Sine(int i, float pitch) => MathF.Sin(2 * MathF.PI * pitch * i / Synth.Rate);
        return Finds(i => 0.3f * Sine(i, 220), true, null)
            && Finds(i => 1.4f * Sine(i, 220), true, "clips")
            && Finds(i => 0.05f + (0.3f * Sine(i, 220)), true, "DC offset")
            && Finds(_ => 0f, true, "silent")
            && Finds(i => 0.3f * Sine(i, 6000), true, "shrill")
            && Finds(i => 0.3f * Sine(i, 220), true, "jumps", Synth.Rate - 25)
            && Finds(i => 0.3f * MathF.Cos(2 * MathF.PI * 220 * i / Synth.Rate), false, "clicks");
    }

    private async Task TheBoardWorks(SoundBoard board)
    {
        async Task Wait(double seconds)
        {
            await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        }

        // Everything at once, the longest sounds first, until no voice is left.
        var most = 0;
        for (var round = 0; round < 5; round++)
        {
            foreach (var id in new[] { SoundId.WakingUp, SoundId.LayerChange, SoundId.Collapse, SoundId.TrainArriving, SoundId.TrainLeaving, SoundId.TurnsHostile }) board.Play(id);
            most = Math.Max(most, board.Sounding(SoundId.WakingUp));
            await Wait(0.07);
        }

        Check($"never more than three of a kind (saw {most})", most == SoundBoard.SameAtOnce);
        var before = board.Played[(int)SoundId.NewBest];
        board.Play(SoundId.NewBest);
        Check("a full board leaves an effect out", board.Played[(int)SoundId.NewBest] == before);
        board.Play(SoundId.Alarm);
        Check("but never the alarm", board.Sounding(SoundId.Alarm) == 1);

        board.Bed = BedId.Cafe;
        await Wait(0.5);
        var rising = board.Level(BedId.Cafe);
        await Wait(1.5);
        board.Bed = BedId.Night;
        (board.Tension, board.Hostile) = (0.5f, false);
        await Wait(0.6);
        var both = board.Level(BedId.Cafe) is > 0f and < 1f && board.Level(BedId.Night) is > 0f and < 1f;
        await Wait(1.5);
        var tense = board.Level(BedId.Tension) > 0.5f && board.Level(BedId.Hostile) == 0f;
        board.Hostile = true;
        await Wait(1.8);
        Check("beds fade in, over each other, and the hostile one replaces the tense one", rising is > 0f and < 1f && both && board.Level(BedId.Cafe) == 0f && tense && board.Level(BedId.Tension) == 0f && board.Level(BedId.Hostile) > 0.7f);
    }

    private static void Export(SoundLibrary library, string folder)
    {
        System.IO.Directory.CreateDirectory(folder);
        for (var i = 0; i < library.Effects.Count; i++) SoundBoard.Stream(library.Effects[i]).SaveToWav($"{folder}/{i + 1:00}-{(SoundId)i}.wav");
        for (var i = 0; i < library.Beds.Count; i++) SoundBoard.Stream(library.Beds[i]).SaveToWav($"{folder}/bed-{i + 1}-{(BedId)i}.wav");
        GD.Print($"  wrote {library.Effects.Count + library.Beds.Count} WAV files to {folder}");
    }

    private void Check(string name, bool ok)
    {
        GD.Print($"  [{(ok ? "x" : " ")}] {name}");
        if (!ok) _failures.Add(name);
    }
}
