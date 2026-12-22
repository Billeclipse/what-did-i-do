namespace Wdid.Presentation;

/// <summary>
/// What each effect is made of, and how loud it should be. Soft, wooden and a little muffled on purpose: this is a dream
/// that is polite until it is not. Loudness is in dB as <see cref="SoundData"/> measures it; the alarm is the loudest.
/// </summary>
public static class SoundRecipes
{
    public static SoundData Make(SoundId id)
    {
        var (synth, loudness) = Of(id);
        return SoundData.OneShot(synth.Buffer, loudness);
    }

    private static Synth New(SoundId id, float seconds) => new(seconds, (uint)id + 11);

    private static (Synth Sound, float Loudness) Of(SoundId id) => id switch
    {
        SoundId.WalkWood => (New(id, 0.22f).Wood(0, 118, 1f, 0.035f).Tone(0.012f, 205, 0.35f, 0.025f).Air(0, 0.03f, 0.5f, 200, 1200).Muffle(1500), -27f),
        SoundId.WalkStone => (New(id, 0.18f).Tone(0, 150, 0.6f, 0.02f).Tone(0, 420, 0.3f, 0.012f).Air(0, 0.045f, 1.6f, 500, 2200, 0.1f).Muffle(2400), -28f),
        SoundId.WalkGrass => (New(id, 0.24f).Tone(0, 85, 0.35f, 0.03f).Air(0, 0.13f, 1.5f, 500, 2600, 0.3f).Air(0.05f, 0.1f, 0.8f, 700, 2800, 0.3f).Muffle(2600), -29f),
        SoundId.RunWood => (New(id, 0.26f).Wood(0, 104, 1.2f, 0.045f).Wood(0.035f, 140, 0.5f, 0.03f).Tone(0.008f, 230, 0.45f, 0.03f).Air(0, 0.04f, 0.9f, 200, 1500).Muffle(1900), -23f),
        SoundId.RunStone => (New(id, 0.22f).Tone(0, 135, 0.9f, 0.028f).Tone(0, 390, 0.4f, 0.016f).Air(0, 0.055f, 2f, 450, 2500, 0.1f).Air(0.045f, 0.04f, 0.9f, 500, 2500, 0.1f).Muffle(2700), -24f),
        SoundId.RunGrass => (New(id, 0.28f).Tone(0, 78, 0.6f, 0.04f).Air(0, 0.15f, 1.9f, 450, 2900, 0.25f).Air(0.05f, 0.13f, 1.2f, 600, 3000, 0.3f).Muffle(2900), -25f),

        // Somebody looks up: a small rising question.
        SoundId.Noticed => (New(id, 0.9f).Wood(0, 311, 0.7f, 0.12f).Wood(0.11f, 440, 0.9f, 0.18f).Tone(0.11f, 443, 0.3f, 0.2f, 0.02f).Muffle(2600).Room(0.35f), -18f),

        // Three urgent knocks on a wooden block, two notes that do not agree. Loud, not shrill.
        SoundId.Alarm => (New(id, 0.95f)
            .Wood(0, 494, 1f, 0.09f).Wood(0, 523, 0.8f, 0.09f).Wood(0.13f, 494, 1f, 0.09f).Wood(0.13f, 523, 0.8f, 0.09f).Wood(0.26f, 587, 1.1f, 0.16f).Wood(0.26f, 554, 0.9f, 0.16f)
            .Tone(0, 165, 0.5f, 0.2f).Muffle(3200).Room(0.25f), -13f),

        // The floor of the dream gives way.
        SoundId.TurnsHostile => (New(id, 2.6f)
            .Air(0, 0.75f, 2.2f, 80, 500, 0.95f, 1500).Tone(0.7f, 73, 1f, 0.55f, 0.01f, 0.75f).Tone(0.7f, 110, 0.7f, 0.5f, 0.01f, 0.8f).Tone(0.7f, 117, 0.7f, 0.5f, 0.01f, 0.78f)
            .Tone(0.7f, 233, 0.35f, 0.4f, 0.01f, 0.8f).Tone(0.7f, 247, 0.3f, 0.4f, 0.01f, 0.8f).Muffle(1500).Room(0.4f, 0.7f), -16f),
        SoundId.Hit => (New(id, 0.5f).Tone(0, 150, 1f, 0.08f, 0.002f, 0.4f).Air(0, 0.09f, 2f, 150, 1100, 0.05f).Wood(0.01f, 190, 0.4f, 0.05f).Muffle(1500).Room(0.15f, 0.4f), -17f),
        SoundId.Collapse => (New(id, 3f)
            .Tone(0, 262, 0.6f, 0.7f, 0.02f, 0.25f).Tone(0, 277, 0.5f, 0.7f, 0.02f, 0.24f).Tone(0, 131, 0.9f, 0.7f, 0.02f, 0.3f).Air(0, 1.8f, 2f, 60, 900, 0.15f, 120)
            .Tone(0.9f, 62, 1f, 0.35f, 0.01f, 0.7f).Tone(0.9f, 124, 0.5f, 0.3f, 0.01f, 0.7f).Muffle(1400).Room(0.45f, 0.72f), -17f),

        SoundId.Hide => (New(id, 0.6f).Air(0, 0.18f, 1.6f, 300, 1800, 0.4f).Air(0.13f, 0.2f, 1.2f, 250, 1300, 0.3f).Wood(0.27f, 131, 0.5f, 0.05f).Muffle(1900).Room(0.15f, 0.4f), -22f),
        SoundId.ChangeClothes => (New(id, 0.9f)
            .Air(0, 0.2f, 1.5f, 400, 2200, 0.5f).Air(0.2f, 0.17f, 1.7f, 350, 1900, 0.3f).Air(0.38f, 0.22f, 1.3f, 450, 2400, 0.6f)
            .Wood(0.6f, 392, 0.3f, 0.03f).Wood(0.68f, 440, 0.25f, 0.03f).Muffle(2400).Room(0.12f, 0.4f), -22f),
        SoundId.Refused => (New(id, 0.5f).Wood(0, 156, 1f, 0.05f).Wood(0.11f, 139, 1f, 0.07f).Muffle(1100).Room(0.15f, 0.4f), -20f),

        // A brass bell under a napkin.
        SoundId.DutyBell => (New(id, 1.6f).Tone(0, 659, 0.8f, 0.35f).Tone(0, 1319, 0.25f, 0.18f).Tone(0, 1780, 0.1f, 0.08f).Tone(0.17f, 659, 0.7f, 0.4f).Tone(0.17f, 1319, 0.2f, 0.18f).Muffle(2200).Room(0.3f), -20f),
        SoundId.ItemTaken => (New(id, 0.6f).Air(0, 0.06f, 0.8f, 300, 1500).Wood(0.02f, 294, 0.8f, 0.07f).Wood(0.1f, 440, 0.9f, 0.1f).Muffle(2400).Room(0.25f, 0.5f), -20f),

        // Metal that should not give, giving.
        SoundId.Bend => (New(id, 1.3f)
            .Tone(0, 98, 0.9f, 0.3f, 0.12f, 1.7f).Tone(0, 104, 0.7f, 0.3f, 0.12f, 1.75f).Tone(0.05f, 247, 0.4f, 0.28f, 0.15f, 1.4f).Tone(0.05f, 256, 0.35f, 0.28f, 0.15f, 1.45f)
            .Air(0, 0.7f, 0.8f, 200, 500, 0.7f, 1300).Muffle(1700).Room(0.4f), -18f),
        SoundId.StepDone => (New(id, 1.3f).Wood(0, 262, 0.8f, 0.18f).Wood(0.12f, 330, 0.8f, 0.2f).Wood(0.24f, 392, 1f, 0.3f).Tone(0.24f, 196, 0.35f, 0.3f, 0.03f).Muffle(2200).Room(0.35f), -19f),

        SoundId.GameStart => (New(id, 1.2f).Air(0, 0.7f, 1.6f, 150, 700, 0.7f, 1200).Tone(0.25f, 220, 0.4f, 0.25f, 0.15f).Tone(0.25f, 330, 0.25f, 0.25f, 0.15f).Muffle(1600).Room(0.3f), -22f),
        SoundId.GameWin => (New(id, 1.6f).Wood(0, 294, 0.8f, 0.2f).Wood(0.14f, 440, 0.8f, 0.25f).Wood(0.28f, 587, 0.7f, 0.35f).Tone(0.28f, 294, 0.4f, 0.35f, 0.05f).Muffle(2200).Room(0.4f), -19f),
        SoundId.GameFail => (New(id, 1f).Wood(0, 294, 0.8f, 0.12f).Wood(0.16f, 233, 0.9f, 0.2f).Tone(0.16f, 117, 0.4f, 0.2f, 0.02f).Muffle(1300).Room(0.3f), -20f),

        SoundId.TrainArriving => (Rolling(New(id, 2.9f), slowing: true).Muffle(1300).Room(0.25f, 0.5f), -20f),
        SoundId.TrainDoors => (New(id, 0.8f).Air(0, 0.4f, 1.3f, 500, 2600, 0.15f, 1200).Wood(0.33f, 110, 1f, 0.06f).Wood(0.37f, 147, 0.5f, 0.05f).Muffle(2400).Room(0.15f, 0.4f), -22f),
        SoundId.TrainLeaving => (Rolling(New(id, 2.9f), slowing: false).Muffle(1300).Room(0.25f, 0.5f), -20f),
        SoundId.SetDown => (New(id, 0.7f).Tone(0, 175, 0.7f, 0.1f, 0.02f, 1.9f).Wood(0.22f, 130, 1f, 0.05f).Wood(0.28f, 118, 0.7f, 0.05f).Air(0.22f, 0.05f, 1f, 400, 1800).Muffle(1800).Room(0.15f, 0.4f), -20f),

        SoundId.LayerChange => (New(id, 3.4f)
            .Tone(0, 392, 0.5f, 0.75f, 0.15f, 0.45f).Tone(0.1f, 330, 0.5f, 0.75f, 0.15f, 0.45f).Tone(0.2f, 262, 0.6f, 0.75f, 0.15f, 0.45f).Tone(0.2f, 131, 0.7f, 0.7f, 0.2f, 0.5f)
            .Air(0, 2.4f, 1.2f, 100, 1500, 0.3f, 200).Muffle(1500).Room(0.5f, 0.75f), -18f),
        SoundId.Stamp => (New(id, 0.6f).Tone(0, 120, 1.1f, 0.07f, 0.002f, 0.5f).Wood(0, 175, 0.6f, 0.05f).Air(0, 0.06f, 2.4f, 200, 1900, 0.03f).Muffle(2000).Room(0.2f, 0.45f), -17f),
        SoundId.NewBest => (New(id, 2f)
            .Wood(0, 294, 0.7f, 0.2f).Wood(0.1f, 370, 0.7f, 0.2f).Wood(0.2f, 440, 0.7f, 0.22f).Wood(0.3f, 587, 0.8f, 0.3f).Wood(0.45f, 740, 0.5f, 0.35f).Tone(0.3f, 147, 0.4f, 0.4f, 0.05f)
            .Muffle(2400).Room(0.4f), -18f),
        SoundId.WakingUp => (New(id, 4.5f)
            .Tone(0, 175, 0.7f, 0.9f, 0.7f).Tone(0.15f, 262, 0.6f, 0.9f, 0.8f).Tone(0.3f, 330, 0.5f, 0.9f, 0.9f).Tone(0.45f, 440, 0.4f, 0.85f, 1f).Tone(0.7f, 523, 0.25f, 0.8f, 1f)
            .Air(0, 3f, 0.7f, 300, 1500, 0.5f).Muffle(2000).Room(0.45f, 0.75f), -18f),

        SoundId.MenuMove => (New(id, 0.12f).Wood(0, 294, 1f, 0.018f).Muffle(1800), -27f),
        SoundId.MenuSelect => (New(id, 0.45f).Wood(0, 262, 1f, 0.05f).Wood(0.06f, 392, 0.9f, 0.08f).Muffle(2000).Room(0.2f, 0.4f), -23f),
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
    };

    /// <summary>Wheels over rail joints and a heavy body behind them; braking to a stop, or pulling away once the doors are shut.</summary>
    private static Synth Rolling(Synth s, bool slowing)
    {
        if (slowing) s.Air(0, 2.4f, 2.6f, 50, 600, 0.35f, 160).Tone(0, 82, 0.6f, 0.9f, 0.5f, 0.5f).Tone(0, 123, 0.35f, 0.9f, 0.5f, 0.5f);
        else s.Air(0.35f, 2.5f, 2.6f, 50, 160, 0.6f, 600).Tone(0.35f, 46, 0.6f, 0.55f, 0.6f, 1.9f).Tone(0.35f, 92, 0.45f, 0.55f, 0.6f, 1.9f);
        for (var i = 0; i < 9; i++)
        {
            var along = i / 9f;
            var at = slowing ? 2.1f * along * along * (1.6f - (0.6f * along)) : 2.75f - (2.1f * along * along * (1.6f - (0.6f * along)));
            var level = slowing ? 0.35f + (0.35f * MathF.Sin(MathF.PI * along)) : 0.7f * MathF.Sin(MathF.PI * (0.15f + (along * 0.8f)));
            s.Wood(at, 98, level, 0.04f).Wood(at + 0.07f, 110, level * 0.7f, 0.035f);
        }

        return s;
    }
}
