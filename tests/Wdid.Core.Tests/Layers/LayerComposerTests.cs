using Wdid.Core.Config;
using Wdid.Core.Layers;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Layers;

/// <summary>A layer is modifiers on the loaded data, nothing else — and the first layer is the loaded data itself.</summary>
public sealed class LayerComposerTests
{
    private static readonly GameConfig Loaded = TestWorlds.DefaultConfig;

    private static LayerConfig Layer(int number) => Loaded.Layers!.Layers[number - 1];

    [Fact]
    public void DefaultData_HasThreeLayers_AndTheFirstIsTheLoadedConfigItself()
    {
        LayerComposer.Count(Loaded).Should().Be(3);
        LayerComposer.Compose(Loaded, 1).Should().BeSameAs(Loaded, "layer 1 is today's balance bit for bit");
    }

    [Fact]
    public void DataWithoutLayers_IsOneUnmodifiedLayer()
    {
        var plain = Loaded with { Layers = null };

        LayerComposer.Count(plain).Should().Be(1);
        LayerComposer.Layer(plain, 1).Should().BeNull();
        LayerComposer.Compose(plain, 3).Should().BeSameAs(plain);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void DeeperLayer_ScalesBalance_AndAddsItsWatchers(int number)
    {
        var layer = Layer(number);
        var b = Loaded.Balance;

        var c = LayerComposer.Compose(Loaded, number);

        c.Balance.Suspicion.Gain.Should().Be(b.Suspicion.Gain * layer.SuspicionGainScale);
        c.Balance.Suspicion.DecayPerSecond.Should().Be(b.Suspicion.DecayPerSecond * layer.SuspicionDecayScale);
        c.Balance.Suspicion.AlertRadius.Should().Be(b.Suspicion.AlertRadius * layer.AlarmRadiusScale);
        c.Balance.Perception.VisionRange.Should().Be(b.Perception.VisionRange * layer.VisionRangeScale);
        c.Balance.Perception.VisionHalfAngleDegrees.Should().Be(b.Perception.VisionHalfAngleDegrees * layer.VisionAngleScale);
        c.Balance.Tension.AverageSuspicionWeight.Should().Be(b.Tension.AverageSuspicionWeight * layer.TensionScale);
        c.Balance.Tension.MaxSuspicionWeight.Should().Be(b.Tension.MaxSuspicionWeight * layer.TensionScale);
        c.Balance.Tension.HostileBonus.Should().Be(b.Tension.HostileBonus * layer.TensionScale);
        c.Balance.Tension.AttackPressure.Should().Be(b.Tension.AttackPressure * layer.TensionScale);
        c.Balance.Tension.CollapseAt.Should().Be(b.Tension.CollapseAt, "the collapse threshold itself is not a rate");
        c.Balance.States.Should().Be(b.States, "thresholds stay: only how fast they are reached changes");
        c.Level.Npcs.Should().HaveCount(Loaded.Level.Npcs.Count + layer.ExtraWatchers.Count);
        c.Level.Npcs.Select(n => n.Id).Should().Contain(layer.ExtraWatchers.Select(w => w.Id));
        c.Level.Rows.Should().BeSameAs(Loaded.Level.Rows, "a layer never has its own map");
        c.DataVersion.Should().Be(Loaded.DataVersion);
    }

    [Fact]
    public void ShockRadiusScale_MovesTheDistanceAtWhichAHeavyActStillShocks()
    {
        // Strength falls linearly from visionStrength: with falloff 0.5 and threshold 0.6 a shock reaches 80 % of the range.
        var b = Loaded.Balance;
        float Reach(float minStrength) => (b.Perception.VisionStrength - minStrength) / (b.Perception.VisionStrength * b.Perception.VisionFalloff);

        var scaled = LayerComposer.ShockMinStrength(b, 1.25f);

        Reach(scaled).Should().BeApproximately(Reach(b.Suspicion.ShockMinStrength) * 1.25f, 1e-4f);
        LayerComposer.ShockMinStrength(b, 1f).Should().Be(b.Suspicion.ShockMinStrength);
    }

    [Fact]
    public void NormWeights_AreScaledInEveryStep_MissingOnesCountAsOne_AndZeroStaysZero()
    {
        var layer = Layer(2);

        var c = LayerComposer.Compose(Loaded, 2);

        var order = c.Mission.Steps.Single(s => s.Id == "order_coffee");
        order.NormWeights["pace"].Should().BeApproximately(1.0 * layer.NormWeightScale, 1e-9);
        var find = c.Mission.Steps.Single(s => s.Id == "find_briefcase");
        find.NormWeights["theft"].Should().BeApproximately(0.8 * layer.NormWeightScale, 1e-9);
        find.NormWeights["bend"].Should().BeApproximately(layer.NormWeightScale, 1e-9, "a norm the step does not mention weighs 1");
        c.Mission.Steps.Single(s => s.Id == "catch_train").NormWeights["pace"].Should().Be(0, "running for the train stays normal at any depth");
        c.Mission.Steps.Should().OnlyContain(s => s.NormWeights.Count == Loaded.Norms.Norms.Count);
    }

    [Fact]
    public void ComposingAComposedConfig_NeverStacksModifiers()
    {
        var two = LayerComposer.Compose(Loaded, 2);

        LayerComposer.Compose(two, 1).Should().BeSameAs(Loaded);
        LayerComposer.Compose(two, 3).Balance.Suspicion.Gain.Should().Be(Loaded.Balance.Suspicion.Gain * Layer(3).SuspicionGainScale);
        LayerComposer.Compose(two, 2).Level.Npcs.Should().HaveCount(two.Level.Npcs.Count);
    }

    [Fact]
    public void DeeperLayers_AreStricterThanTheOneAbove()
    {
        for (var n = 2; n <= 3; n++)
        {
            var (above, here) = (Layer(n - 1), Layer(n));
            here.NormWeightScale.Should().BeGreaterThan(above.NormWeightScale);
            here.SuspicionGainScale.Should().BeGreaterThan(above.SuspicionGainScale);
            here.SuspicionDecayScale.Should().BeLessThan(above.SuspicionDecayScale);
            here.VisionRangeScale.Should().BeGreaterThan(above.VisionRangeScale);
            here.TensionScale.Should().BeGreaterThan(above.TensionScale);
            here.Distortion.Should().BeGreaterThan(above.Distortion, "the world looks stranger the deeper you go");
            here.ExtraWatchers.Count.Should().BeGreaterThan(above.ExtraWatchers.Count);
        }
    }
}
