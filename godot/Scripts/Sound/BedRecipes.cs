namespace Wdid.Presentation;

/// <summary>What each loop is made of. Two channels that differ only in their noise and their phases, for some width.</summary>
public static class BedRecipes
{
    private const float Seconds = 12f;

    /// <summary>Makes one bed; the two channels can be made at the same time, so they are made apart.</summary>
    public static (float[] Buffer, float Loudness) Channel(BedId id, int channel)
    {
        var s = new Synth(Seconds, (uint)((int)id * 2) + (uint)channel + 101, loops: true);
        var side = channel * 1.7f; // where the slow swells stand, so that they wander between the ears
        var loudness = id switch
        {
            BedId.Title => Title(s, side),
            BedId.Cafe => Cafe(s, side, channel),
            BedId.Night => Night(s, side),
            BedId.Drone => Drone(s, side),
            BedId.Tension => Tension(s, side),
            BedId.Hostile => Hostile(s, side),
            _ => throw new ArgumentOutOfRangeException(nameof(id), id, null),
        };
        return (s.Buffer, loudness);
    }

    /// <summary>A warm chord that breathes, the hum of the lamp, now and then a wooden note far away.</summary>
    private static float Title(Synth s, float side)
    {
        s.Hold(87.3f, 0.5f, 1, 0.4f, side).Hold(130.8f, 0.4f, 2, 0.7f, side + 1).Hold(220f, 0.28f, 1, 0.8f, side + 2).Hold(261.6f, 0.2f, 3, 0.9f, side + 3).Hold(329.6f, 0.14f, 2, 0.9f, side + 4);
        s.Wind(150, 500, t => 0.35f + (0.15f * Wave(t, 2, side)));
        foreach (var (at, pitch) in new[] { (1.5f, 330f), (4.6f, 262f), (5.1f, 392f), (8.9f, 349f) }) s.Wood(at + (side * 0.01f), pitch, 0.1f, 0.5f);
        s.Muffle(900);
        return -25f;
    }

    /// <summary>People talking two tables away: words without words, a cup, a spoon, the room's warm hum.</summary>
    private static float Cafe(Synth s, float side, int channel)
    {
        for (var voice = 0; voice < 4; voice++)
        {
            var words = Syllables(s, 0.2f + (0.04f * voice), 0.6f);
            var pitch = 170f + (75f * voice) + (channel * 20f);
            var later = (voice * words.Length / 4) + (channel * words.Length / 8); // nobody starts together, or all would fall silent at the seam
            s.Wind(pitch, pitch * 1.9f, t => words[((int)(t * words.Length) + later) % words.Length]);
        }

        s.Hold(98f, 0.05f, 2, 0.5f, side).Hold(146.8f, 0.04f, 3, 0.6f, side + 2).Wind(60, 220, _ => 0.25f);
        foreach (var (at, pitch) in new[] { (2.2f, 990f), (2.32f, 1180f), (7.4f, 880f), (10.3f, 1050f) }) s.Tone(at, pitch, 0.012f + (channel * 0.006f), 0.06f);
        s.Muffle(1100);
        return -27f;
    }

    /// <summary>An empty street in the cold: slow wind, one glassy note that is not quite one note.</summary>
    private static float Night(Synth s, float side)
    {
        s.Wind(250, 520, t => 0.5f + (0.45f * Wave(t, 1, side))).Wind(500, 1000, t => 0.22f * MathF.Pow(0.5f + (0.5f * Wave(t, 2, side + 2)), 2));
        s.Hold(110f, 0.07f, 1, 0.6f, side).Hold(415.3f, 0.018f, 2, 1f, side).Hold(416.1f, 0.018f, 3, 1f, side + 2).Hold(622.3f, 0.008f, 1, 1f, side + 1);
        foreach (var (at, pitch) in new[] { (3.1f, 622f), (9.4f, 554f) }) s.Tone(at, pitch, 0.03f, 0.5f, 0.02f);
        s.Muffle(1400);
        return -28f;
    }

    /// <summary>Grey and low: a drone whose parts rub against each other, over a rumble.</summary>
    private static float Drone(Synth s, float side)
    {
        s.Hold(55f, 0.5f).Hold(55.33f, 0.4f, 0, 0, side).Hold(82.4f, 0.35f, 2, 0.6f, side).Hold(110.2f, 0.3f, 1, 0.7f, side + 1).Hold(116.5f, 0.12f, 3, 1f, side + 2).Hold(164.8f, 0.12f, 1, 0.9f, side + 3).Hold(220.5f, 0.05f, 2, 1f, side);
        s.Wind(40, 160, t => 0.9f + (0.4f * Wave(t, 1, side)));
        s.Muffle(600);
        return -26f;
    }

    /// <summary>A slow pulse under two notes that do not agree. Heard as much as the dream is tense.</summary>
    private static float Tension(Synth s, float side)
    {
        s.Hold(146.8f, 0.22f, 6, 0.7f, side).Hold(155.6f, 0.2f, 6, 0.7f, side + 2).Hold(73.4f, 0.3f, 3, 0.5f, side).Hold(233.1f, 0.08f, 4, 1f, side);
        for (var beat = 0; beat < 12; beat++) s.Tone(beat, 62, 0.5f, 0.09f, 0.015f, 0.8f).Tone(beat + 0.24f, 58, 0.3f, 0.08f, 0.015f, 0.8f).Tone(beat, 124, 0.15f, 0.06f, 0.015f, 0.8f);
        s.Muffle(700);
        return -23f;
    }

    /// <summary>The same pulse, more than twice as fast, with the wood of it showing and a tremble on top.</summary>
    private static float Hostile(Synth s, float side)
    {
        s.Hold(146.8f, 0.18f, 48, 0.8f, side).Hold(155.6f, 0.18f, 48, 0.8f, side + 1).Hold(207.7f, 0.12f, 36, 0.8f, side + 2).Hold(73.4f, 0.25f, 12, 0.4f, side);
        s.Wind(120, 500, t => 0.3f + (0.2f * Wave(t, 6, side)));
        for (var beat = 0; beat < 28; beat++)
        {
            var at = beat * Seconds / 28f;
            s.Tone(at, 72, beat % 4 == 0 ? 0.8f : 0.5f, 0.07f, 0.006f, 0.7f).Wood(at, beat % 4 == 0 ? 147 : 131, 0.2f, 0.04f);
        }

        s.Muffle(1000);
        return -22f;
    }

    private static float Wave(float t, int rounds, float phase) => MathF.Sin((t * rounds * MathF.PI * 2f) + phase);

    /// <summary>The rhythm of someone talking: short swells with pauses for breath, closed at the loop's ends.</summary>
    private static float[] Syllables(Synth s, float mean, float level)
    {
        var table = new float[(int)(Seconds * 200)];
        var at = 0.05f;
        while (true)
        {
            var length = mean * (0.6f + (0.4f * MathF.Abs(s.Noise())));
            if (at + length > Seconds - 0.05f) return table;
            var loud = level * (0.5f + (0.5f * MathF.Abs(s.Noise())));
            for (var i = (int)(at * 200); i < (int)((at + length) * 200); i++) table[i] = loud * MathF.Pow(MathF.Sin(MathF.PI * ((i / 200f) - at) / length), 2);
            at += length * 0.85f;
            if (s.Noise() > 0.55f) at += 0.35f + (0.5f * MathF.Abs(s.Noise()));
        }
    }
}
