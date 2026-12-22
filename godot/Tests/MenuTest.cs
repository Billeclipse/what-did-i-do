using Godot;
using Wdid.Core.Commands;
using Wdid.Core.Recording;
using Wdid.Core.Scripting;
using Wdid.Core.Summary;

namespace Wdid.Presentation.Tests;

/// <summary>
/// Headless test of everything around the game, in real time and through real key and mouse events: title, options, starting,
/// pausing (Esc and lost focus), restarting, back to the title, Esc on the final screen, and the settings file in every broken
/// state. The run it plays is paused several times and must replay exactly. Prints MENU TEST PASSED (exit 0) or the
/// failures (exit 1). Reads and writes nothing of the player's (<see cref="App.Rehearsal"/>).
/// </summary>
public partial class MenuTest : Node
{
    private readonly List<(string Name, bool Ok)> _checks = new();

    private T Scene<T>() where T : Node => (T)GetTree().CurrentScene;

    public override async void _Ready()
    {
        try
        {
            ProcessMode = ProcessModeEnum.Always;
            App.Of(this).Rehearsal = true;
            App.Of(this).Sound.Finish();
            await Frames(1);
            GetTree().CurrentScene = null; // this node stays while the scenes below come and go
            Check("a missing, broken or unreadable settings file never hurts", BrokenSettingsAreHarmless());
            Check("only the newest 20 automatic recordings are kept, and every one saved with F9", OldRecordingsGo());
            GetTree().ChangeSceneToFile(App.TitleScene);
            await Frames(3);
            await Title();
            await PausedRun();
            await FinalScreen();
        }
        catch (Exception e)
        {
            Check($"no exception: {e}", false);
        }

        foreach (var (name, ok) in _checks) GD.Print($"  [{(ok ? "x" : " ")}] {name}");
        var failed = _checks.Where(c => !c.Ok).Select(c => c.Name).ToList();
        if (failed.Count == 0) GD.Print("MENU TEST PASSED");
        else GD.PrintErr($"MENU TEST FAILED: {string.Join("; ", failed)}");
        App.Of(this).Quit(failed.Count == 0 ? 0 : 1);
    }

    private async Task Title()
    {
        var title = Scene<TitleScreen>();
        var sound = App.Of(this).Sound;
        Check("the title has its own bed and marks its first choice in silence", sound.Bed == BedId.Title && sound.Level(BedId.Title) > 0f && sound.Played.Sum() == 0);
        Check("the title starts on its first choice and shows no best without one", Marked() == "START DREAMING" && title.BestLine == "");
        title.ShowBest(DreamRecords.Empty with { Overall = new BestResult(342, "wary") });
        var view = title.GetViewportRect();
        Check("the painting covers the whole window", title.GetChild<TextureRect>(0).GetGlobalRect().Encloses(view));
        var version = title.GetChildren().OfType<Label>().First(l => l.Text.StartsWith('v'));
        Check("the version stands inside the bottom right corner", version.Text == "v0.1.0" && view.Encloses(version.GetGlobalRect()) && version.GetGlobalRect().Position > view.Size * 0.85f);
        Check("the title shows the best result", title.BestLine == "Best: 5:42 · wary");
        await Press(Key.Down);
        await Press(Key.S);
        var last = Marked();
        await Press(Key.W);
        Check("moving through the menu is heard", sound.Played[(int)SoundId.MenuMove] > 0 && sound.Played[(int)SoundId.MenuSelect] == 0);
        Check("arrow keys and W/S move through the menu", last == "QUIT" && Marked() == "OPTIONS");

        await Press(Key.Enter);
        var app = App.Of(this);
        Check("Enter opens the options, in the middle", title.Options.Visible && !title.Menu.Visible && title.Options.GetChild<Control>(0).GetGlobalRect().HasPoint(view.GetCenter()));
        await Press(Key.Left);
        await Press(Key.A);
        Check("left and A turn the volume down, and the bus with it", app.Settings.Master == 70 && Mathf.Abs(AudioServer.GetBusVolumeDb(0) - Mathf.LinearToDb(0.49f)) < 0.01f);
        await Press(Key.Down);
        await Press(Key.Left);
        await Press(Key.Down);
        await Press(Key.Left);
        await Press(Key.Left);
        await Press(Key.Right);
        await Press(Key.Down);
        await Press(Key.Left);
        Check("music, effects and ambience have their own volume", app.Settings is { Music: 95, Effects: 95, Ambience: 95 });
        var chosen = app.Settings;
        var bus = AudioServer.GetBusIndex(App.MusicBus);
        await Press(Key.Down);
        await Press(Key.Space);
        var quiet = Marked() == "MUSIC: OFF" && AudioServer.IsBusMute(bus) && !AudioServer.IsBusMute(0);
        await Press(Key.Space);
        Check("the music can be turned off alone, and back", quiet && !AudioServer.IsBusMute(bus) && app.Settings == chosen);
        await Press(Key.Down);
        await Press(Key.Space);
        var muted = Marked() == "ALL SOUND: OFF" && AudioServer.IsBusMute(0);
        await Press(Key.Space);
        Check("mute silences everything, and back", muted && !AudioServer.IsBusMute(0) && app.Settings == chosen);
        await Press(Key.Escape);
        Check("Esc closes the options", !title.Options.Visible && title.Menu.Visible && Marked() == "OPTIONS");

        await Until(() => sound.Music.Level(SongId.Cafe) > 0.2f);
        var at = sound.Music.Position(SongId.Cafe);
        await Click(title.Menu.GetChild<Button>(0));
        Check("a click starts the game", GetTree().CurrentScene is GameRoot { ScriptedMode: false });
        await Frames(10);
        Check("the title's song goes on into the first layer", at > 0 && sound.Music.Current == SongId.Cafe && sound.Music.Position(SongId.Cafe) > at && sound.Music.Level(SongId.Cafe) > 0.2f);
    }

    private async Task PausedRun()
    {
        var root = Scene<GameRoot>();
        Hold(Key.D, true);
        await Until(() => root.World.State.Tick > 8);
        Hold(Key.Space, true); // held into the pause and let go in it
        await Frames(1);
        await Press(Key.Escape);
        var (tick, commands) = (root.World.State.Tick, root.World.Recorder!.Commands.Count);
        Hold(Key.D, false);
        Hold(Key.Space, false);
        await Frames(30);
        Check("the café's bed, stepping back while paused", App.Of(this).Sound is { Bed: BedId.Cafe, Hushed: true });
        Check("Esc pauses: no tick and no command", root.Pause.IsOpen && GetTree().Paused && root.World.State.Tick == tick && root.World.Recorder.Commands.Count == commands);
        await Press(Key.Down);
        await Press(Key.Enter);
        var options = root.Pause.Options.Visible;
        await Press(Key.Escape);
        Check("the options open from the pause menu and go back to it", options && !root.Pause.Options.Visible && root.Pause.IsOpen);
        await Press(Key.Up);
        await Press(Key.Space);
        await Until(() => root.World.State.Tick > tick + 5);
        var after = root.World.Recorder.Commands.Skip(commands).Select(c => c.Command).ToList();
        Check("Space on Continue goes on without jumping, and the key let go meanwhile no longer walks", !root.Pause.IsOpen && after is [MoveCommand { Direction: { X: 0, Y: 0 } }]);

        Hold(Key.W, true);
        await Until(() => root.World.State.Tick > tick + 12);
        Hold(Key.W, false);
        GetTree().Root.PropagateNotification((int)NotificationApplicationFocusOut);
        await Frames(2);
        var lost = root.Pause.IsOpen && GetTree().Paused;
        await Press(Key.Escape);
        Check("losing the focus pauses, Esc goes on", lost && !root.Pause.IsOpen && !GetTree().Paused);
        var end = root.World.State.Tick + 10;
        await Until(() => root.World.State.Tick > end);
        await Press(Key.Escape);

        var recording = RunRecording.Parse(root.World.Recorder.ToRecording(root.World).ToJson());
        var replayed = ReplayRunner.CreateWorld(root.World.Config, recording);
        var replay = new ReplayRunner(replayed, recording);
        while (!replay.Finished) { replay.BeforeTick(); replayed.Tick(); }
        var differences = replay.Verify();
        foreach (var d in differences) GD.Print($"  replay: {d}");
        Check("a run with three pauses replays exactly", differences.Count == 0 && recording.Commands.Count > 3);

        await Click(root.Pause.Menu.GetChild<Button>(2));
        Check("Restart starts a new run, not paused", GetTree().CurrentScene is GameRoot fresh && fresh != root && !GetTree().Paused && !fresh.Pause.IsOpen);
        await Press(Key.Escape);
        await Click(Scene<GameRoot>().Pause.Menu.GetChild<Button>(3));
        Check("Back to title", GetTree().CurrentScene is TitleScreen && !GetTree().Paused);
    }

    /// <summary>Wins the dream with a script inside the real scene, then lets the ending and the final screen run by themselves.</summary>
    private async Task FinalScreen()
    {
        GetTree().ChangeSceneToFile(App.GameScene);
        await Frames(2);
        var root = Scene<GameRoot>();
        root.ScriptedMode = true;
        var runner = new ScriptRunner(root.World, CommandScript.Load(ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../scripts/careful-layers.json"));
        while (!runner.Finished && !root.World.DreamWon) { runner.BeforeTick(); root.Step(); }
        root.ScriptedMode = false;
        root.Ending.Advance(1);
        await Press(Key.Escape);
        var early = root.Ending.Playing && !root.Pause.IsOpen;
        root.Ending.Advance(2);
        await Press(Key.Escape);
        Check("Esc skips the ending like any key", root.World.DreamWon && early && root.SummaryView.Showing && GetTree().CurrentScene == root);
        await Press(Key.Escape);
        Check("Esc on the final screen goes to the title", GetTree().CurrentScene is TitleScreen);
    }

    /// <summary>In a folder of its own: the oldest automatic recordings go, the player's own (F9) and anything else stay.</summary>
    private static bool OldRecordingsGo()
    {
        var folder = System.IO.Directory.CreateTempSubdirectory("wdid-recordings-").FullName;
        try
        {
            for (var day = 1; day <= 25; day++) System.IO.File.WriteAllText($"{folder}/run-2026-01-{day:00}_12-00-00.json", "");
            foreach (var other in new[] { "kept-2025-01-01_12-00-00.json", "notes.txt" }) System.IO.File.WriteAllText($"{folder}/{other}", "");
            RecordingsFolder.KeepNewest(folder, RecordingsFolder.Newest);
            RecordingsFolder.KeepNewest(folder + "/missing", RecordingsFolder.Newest); // no folder, no harm
            var left = System.IO.Directory.GetFiles(folder).Select(System.IO.Path.GetFileName).Order(StringComparer.Ordinal).ToList();
            return left.Count == 22 && left[0] == "kept-2025-01-01_12-00-00.json" && left[1] == "notes.txt" && left[2] == "run-2026-01-06_12-00-00.json" && left[^1] == "run-2026-01-25_12-00-00.json";
        }
        finally
        {
            System.IO.Directory.Delete(folder, recursive: true);
        }
    }

    private static bool BrokenSettingsAreHarmless()
    {
        const string path = "user://settings-menu-test.json";
        var file = ProjectSettings.GlobalizePath(path);
        var broken = System.IO.Path.ChangeExtension(file, ".broken.json");
        try
        {
            var ok = GameSettings.Load(path) == new GameSettings(); // missing
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
            foreach (var text in new[] { "", "null", "{ \"master\": ", "\0\0\0", "[1, 2]", "{ \"master\": \"loud\" }" })
            {
                System.IO.File.WriteAllText(file, text);
                ok &= GameSettings.Load(path) == new GameSettings() && System.IO.File.ReadAllText(broken) == text;
            }

            System.IO.File.WriteAllText(file, "{ \"master\": 400, \"effects\": 30 }");
            ok &= GameSettings.Load(path) == new GameSettings { Master = 100, Effects = 30 };
            System.IO.File.Delete(broken);
            System.IO.File.WriteAllText(file, "{ \"master\": 55, \"effects\": 40, \"ambience\": 30, \"muted\": true, \"fullscreen\": false }"); // from before there was music
            ok &= GameSettings.Load(path) == new GameSettings { Master = 55, Effects = 40, Ambience = 30, Muted = true, Music = 100, MusicMuted = false } && !System.IO.File.Exists(broken);
            var chosen = new GameSettings { Master = 55, Effects = 0, Ambience = 100, Music = 35, Muted = true, MusicMuted = true, Fullscreen = true };
            chosen.Save(path);
            return ok && GameSettings.Load(path) == chosen;
        }
        finally
        {
            System.IO.File.Delete(file);
            System.IO.File.Delete(broken);
        }
    }

    private void Check(string name, bool ok) => _checks.Add((name, ok));

    private string Marked() => (GetViewport().GuiGetFocusOwner() as Button)?.Text ?? "";

    private async Task Frames(int count)
    {
        for (var i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Until(Func<bool> reached)
    {
        for (var i = 0; !reached(); i++)
        {
            if (i > 2000) throw new TimeoutException("waited 2000 frames");
            await Frames(1);
        }
    }

    private static void Hold(Key key, bool pressed) => Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = pressed });

    private async Task Press(Key key)
    {
        Hold(key, true);
        await Frames(2);
        Hold(key, false);
        await Frames(3);
    }

    private async Task Click(Control target)
    {
        var at = target.GetGlobalRect().GetCenter();
        GetViewport().PushInput(new InputEventMouseMotion { Position = at, GlobalPosition = at }, inLocalCoords: true);
        await Frames(1);
        foreach (var pressed in new[] { true, false })
        {
            GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = pressed, Position = at, GlobalPosition = at }, inLocalCoords: true);
            await Frames(2);
        }

        await Frames(3);
    }
}
