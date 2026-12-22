using System.Globalization;
using Godot;

namespace Wdid.Presentation.Tests;

/// <summary>
/// Headless check of the generated sounds: measures every one (<see cref="SoundMeter"/>), prints the table for
/// docs/progress.md, and tries out the board: never more than three of a kind, the alarm through a full board, beds that fade.
/// Then the music: the files, their loop points as Godot really plays them, their level against the effects, and the player at work.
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
            MeasureMusic(library);
            await TheMusicWorks(board);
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

    /// <summary>The files as Godot plays them: the jump at the end, and how loud they are beside the effects.</summary>
    private void MeasureMusic(SoundLibrary library)
    {
        float Loudest(params SoundId[] ids) => ids.Max(id => SoundMeter.Of("", library.Effects[(int)id]).Loudness);
        var step = Math.Min(Loudest(SoundId.WalkWood), Math.Min(Loudest(SoundId.WalkStone), Loudest(SoundId.WalkGrass)));
        var run = Math.Min(Loudest(SoundId.RunWood), Math.Min(Loudest(SoundId.RunStone), Loudest(SoundId.RunGrass)));
        GD.Print("| Music | Length (s) | Goes on at (s) | Jump (x steepest step near it) | Usual loudness in the game (dB) | Loud moments (dB) |");
        GD.Print("| --- | --- | --- | --- | --- | --- |");
        foreach (var id in Enum.GetValues<SongId>())
        {
            var song = Song.All[(int)id];
            if (!ResourceLoader.Exists(song.Path))
            {
                _failures.Add($"{song.Path} is missing");
                continue;
            }

            var stream = (AudioStreamOggVorbis)GD.Load<AudioStreamOggVorbis>(song.Path).Duplicate();
            (stream.Loop, stream.LoopOffset) = (true, song.LoopStart);
            var length = stream.GetLength();
            var beats = song.LoopStart / Song.Beat;
            Check($"{id}: the loop starts inside the file and on a beat, and the file ends on one", song.LoopStart > 0 && song.LoopStart < length - 10
                && Math.Abs(beats - Math.Round(beats)) < 0.001 && Math.Abs((length / Song.Beat) - Math.Round(length / Song.Beat)) < 0.001);
            var entry = song.Start / Song.Beat;
            var (quiet, full) = (Loudness(stream, song.Start - 4, 4), Loudness(stream, song.Start, 4));
            Check($"{id}: begins on a beat, where the drums and the melody come in ({full - quiet:0.0} dB louder than before it)", song.Start > 4 && song.Start < length - 10
                && Math.Abs(entry - Math.Round(entry)) < 0.001 && full - quiet > 3);
            var (jump, late) = Seam(stream, length, song.LoopStart);
            Check($"{id}: the end goes on at the loop start without a gap or a click ({late} samples off, {jump:0.00}x)", Math.Abs(late) <= 48 && jump < 1f);
            var loudness = Tenths(stream, length, song.Gain);
            var (usual, loud, peak) = (loudness[loudness.Count / 2], loudness[loudness.Count * 9 / 10], loudness[^1]);
            GD.Print($"| {id} | {length:0.000} | {song.LoopStart:0.000000} | {jump:0.00} | {usual:0.0} | {loud:0.0} |");
            Check($"{id}: lies under the {(id == SongId.Chase ? "running" : "walking")} steps, the noticed chime and far under the alarm", loud < (id == SongId.Chase ? run : step)
                && peak < Loudest(SoundId.Noticed) - 4 && peak < Loudest(SoundId.Alarm) - 8);
        }
    }

    /// <summary>Plays over the end and finds where the loop start really comes in: how rough the join is, and how many samples late.</summary>
    private static (float Jump, int Late) Seam(AudioStreamOggVorbis stream, double length, double loopStart)
    {
        const int Rate = 48000, Before = Rate / 2, Look = 200;
        var sound = Mix(stream, length - 0.5, Rate, Rate);
        var start = Mix(stream, loopStart, Rate / 4, Rate);
        var (at, least) = (0, float.MaxValue);
        for (var i = Before - Look; i < Before + Look; i++)
        {
            var off = 0f;
            for (var k = 100; k < 2000; k++) off += (sound[i + k] - start[k]).LengthSquared();
            if (off < least) (at, least) = (i, off);
        }

        var (steepest, join) = (1e-6f, 0f);
        for (var i = at - 4800; i < at + 4800; i++)
        {
            var leap = (sound[i] - sound[i - 1]).Length();
            if (Math.Abs(i - at) <= 8) join = MathF.Max(join, leap);
            else steepest = MathF.Max(steepest, leap);
        }

        return least > 0.01f ? (float.PositiveInfinity, at - Before) : (join / steepest, at - Before);
    }

    /// <summary>The usual loudness of a stretch of a song.</summary>
    private static float Loudness(AudioStream stream, double from, int seconds)
    {
        var tenths = Mix(stream, from, seconds * Synth.Rate, Synth.Rate).Chunk(Synth.Rate / 10)
            .Select(c => SoundData.Loudness(c.Select(v => v.X).ToArray(), c.Select(v => v.Y).ToArray())).Order().ToList();
        return tenths[tenths.Count / 2];
    }

    /// <summary>The loudness of every tenth of a second as the game plays it, sorted.</summary>
    private static List<float> Tenths(AudioStream stream, double length, float gain)
    {
        var sound = Mix(stream, 0, (int)(length * Synth.Rate), Synth.Rate);
        return sound.Chunk(Synth.Rate / 10).Select(c => SoundData.Loudness(c.Select(v => v.X).ToArray(), c.Select(v => v.Y).ToArray()) + gain).Order().ToList();
    }

    private static Vector2[] Mix(AudioStream stream, double from, int frames, int rate)
    {
        var playback = stream.InstantiatePlayback();
        playback.Start(from);
        var sound = playback.MixAudio(AudioServer.GetMixRate() / rate, frames);
        playback.Stop();
        return sound;
    }

    private async Task TheMusicWorks(SoundBoard board)
    {
        async Task Wait(double seconds) => await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
        async Task Until(Func<bool> reached)
        {
            for (var from = Time.GetTicksMsec(); !reached() && Time.GetTicksMsec() < from + 5000;) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }

        var music = board.Music;
        double SinceStart(SongId id) => music.Position(id) - Song.All[(int)id].Start;
        void Skip(float seconds)
        {
            for (var t = 0f; t < seconds; t += 0.1f) music.Advance(0.1f, false, false);
        }

        (board.Hostile, board.Tension, board.Bed) = (false, 0f, BedId.Cafe);
        await Until(() => music.Loaded);
        Skip(MusicPlayer.ChaseKept + 1); // the board's own test ended hostile
        await Wait(0.1); // and the measuring was one very long frame
        music.Current = SongId.Cafe;
        await Wait(0.3);
        Check("a song is there at once, from its start position", music.Level(SongId.Cafe) == 1f && music.Presence == 1f && SinceStart(SongId.Cafe) is >= 0 and < 0.6);

        board.Hostile = true;
        await Until(() => music.Level(SongId.Chase) > 0f);
        await Wait(0.2);
        var off = Math.Abs(music.Position(SongId.Cafe) - music.Position(SongId.Chase)) % Song.Beat;
        off = Math.Min(off, Song.Beat - off);
        Check($"the chase starts from its start position on a beat ({off * 1000:0} ms off)", SinceStart(SongId.Chase) is >= 0 and < 0.5
            && off < 0.1 // Godot's silent driver mixes 93 ms at a time; on a real one it is 5-9 ms
            && music.Level(SongId.Chase) == 1f);
        await Wait(0.8);
        var place = music.Position(SongId.Cafe);
        Check("and the calm song is gone", music.Level(SongId.Cafe) == 0f);
        await Wait(0.5);
        board.Hostile = false;
        await Wait(0.6);
        var (back, chase) = (music.Position(SongId.Cafe) - place, music.Position(SongId.Chase));
        Check($"when the dream calms down the calm song goes on where it was ({back:0.00} s further)", back is > 0.3 and < 0.9 && music.Level(SongId.Cafe) is > 0.2f and < 0.7f);
        await Wait(0.9);
        Check("within 1.5 s", music.Level(SongId.Cafe) == 1f && music.Level(SongId.Chase) == 0f);
        board.Hostile = true;
        await Wait(1);
        Check("hostile again soon: the same chase comes back", music.Position(SongId.Chase) > chase + 0.5 && music.Level(SongId.Chase) == 1f);
        board.Hostile = false;
        Skip(MusicPlayer.ChaseKept + 0.5f);
        await Wait(0.2);
        board.Hostile = true;
        await Until(() => music.Level(SongId.Chase) > 0f);
        Check("hostile again much later: from its start position again", SinceStart(SongId.Chase) is >= 0 and < 0.3);

        board.Play(SoundId.Alarm);
        await Wait(0.3);
        var ducked = music.Ducked;
        await Wait(1.6);
        Check("the alarm ducks the music for a moment", ducked > 0.9f && music.Ducked == 0f);

        board.Hostile = false;
        music.Current = SongId.Night;
        await Wait(0.3);
        Check("another layer, even out of a chase: its song is there at once while the old one goes", music.Level(SongId.Night) == 1f && SinceStart(SongId.Night) is >= 0 and < 0.6
            && music.Level(SongId.Chase) is > 0f and < 1f && music.Level(SongId.Cafe) == 0f);
        await Wait(1.5);
        music.Current = SongId.Deep;
        await Wait(1);
        var both = music.Level(SongId.Deep) == 1f && music.Level(SongId.Night) is > 0.3f and < 0.7f && music.Level(SongId.Chase) == 0f;
        music.Current = null;
        await Wait(2.2);
        var gone = music.Presence == 0f;
        music.Current = SongId.Night;
        board.Hushed = true;
        await Wait(0.3);
        var position = music.Position(SongId.Night);
        await Wait(0.3);
        Check("the old song goes in 2 s, silence lets the next one in at once, and a pause does not stop it", both && gone && music.Level(SongId.Night) == 1f && music.Position(SongId.Night) > position);
        board.Hushed = false;
        Switches(music);

        // Every state it can be in, without a byte.
        var bytes = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 2000; i++) music.Advance(0.02f, i % 700 > 350, i % 90 > 45);
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes;
        Check($"the music allocates nothing ({bytes} bytes in 2000 frames)", bytes == 0);
        music.Current = null;
        Skip(3);
        Check("no song, no music", music.Presence == 0f);
    }

    /// <summary>The two switches of the options: each silences its own, and no volume moves.</summary>
    private void Switches(MusicPlayer music)
    {
        var app = App.Of(this);
        var (bus, effects) = (AudioServer.GetBusIndex(App.MusicBus), AudioServer.GetBusIndex(App.EffectsBus));
        var before = app.Settings with { Music = 60 };
        app.Change(before with { MusicMuted = true });
        var volume = AudioServer.GetBusVolumeDb(bus);
        music.Advance(0f, false, false);
        Check("music off: the music alone is silent, and the beds need not step back", AudioServer.IsBusMute(bus) && !AudioServer.IsBusMute(0) && !AudioServer.IsBusMute(effects) && music.Presence == 0f);
        app.Change(before with { Muted = true });
        Check("all sound off: everything is silent", AudioServer.IsBusMute(0));
        app.Change(before);
        music.Advance(0f, false, false);
        Check("both on again: as loud as before", !AudioServer.IsBusMute(0) && !AudioServer.IsBusMute(bus) && AudioServer.GetBusVolumeDb(bus) == volume && music.Presence == 1f);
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
