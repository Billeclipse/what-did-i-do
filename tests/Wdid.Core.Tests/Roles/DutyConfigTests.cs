using Wdid.Core.Config;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Roles;

/// <summary>
/// The duty block, requesters, real staff and the role values of a layer are data like everything else: a typo or an impossible
/// number must fail loudly when the data loads, not quietly make the role free.
/// </summary>
public sealed class DutyConfigTests
{
    private static readonly GameConfig Good = TestWorlds.DefaultConfig;
    private static RolesConfig Roles => Good.Roles!;
    private static LayersConfig Layers => Good.Layers!;

    private static IReadOnlyList<string> ErrorsWith(Func<RoleConfig, RoleConfig> waiter) =>
        ConfigValidator.Validate(Good with { Roles = Roles with { Roles = Roles.Roles.Select(r => r.Id == "waiter" ? waiter(r) : r).ToList() } });

    private static IReadOnlyList<string> ErrorsWithLayer(int index, LayerRolesConfig? roles) =>
        ConfigValidator.Validate(Good with
        {
            Layers = Layers with { Layers = Layers.Layers.Select((l, i) => i == index ? l with { Roles = roles } : l).ToList() },
        });

    [Fact]
    public void DefaultData_HasDuties_ForBothRoles()
    {
        Roles.Duty.Should().NotBeNull();
        Roles.RealStaffGainMultiplier.Should().Be(1.5f);
        Roles.Roles.Should().OnlyContain(r => r.Requesters.Count > 0);
        Good.Norms.Norms.Should().Contain(n => n.Actions.Any(a => a.Action == "ignore_duty"));
    }

    [Fact]
    public void Requesters_MustBeKnownGuests_NotTheContactOrRealStaff()
    {
        var errors = ErrorsWith(w => w with { Requesters = new[] { "ghost", "grey_coat", "chef" } });

        errors.Should().Contain(e => e.Contains("unknown requester NPC 'ghost'"))
            .And.Contain(e => e.Contains("the mission contact 'grey_coat' cannot ask"))
            .And.Contain(e => e.Contains("'chef' is real staff and a requester"));
    }

    [Fact]
    public void Requesters_NeedADutyBlock_AndANormThatJudgesIgnoringOne()
    {
        ConfigValidator.Validate(Good with { Roles = Roles with { Duty = null } })
            .Should().Contain(e => e.Contains("has requesters but roles.json has no duty block"));

        var noDutyNorm = Good.Norms with { Norms = Good.Norms.Norms.Where(n => n.Actions.All(a => a.Action != "ignore_duty")).ToList() };
        ConfigValidator.Validate(Good with { Norms = noDutyNorm })
            .Should().Contain(e => e.Contains("no norm judges 'ignore_duty'"));
    }

    [Fact]
    public void DutyNumbers_AreChecked()
    {
        var errors = ConfigValidator.Validate(Good with
        {
            Roles = Roles with
            {
                RealStaffGainMultiplier = 0.9f,
                Duty = Roles.Duty! with { Seconds = 0, CooldownSeconds = -1, RequestChancePerSecond = 0, ServeRange = 0.5f },
            },
        });

        errors.Should().Contain(e => e.Contains("realStaffGainMultiplier must be >= 1"))
            .And.Contain(e => e.Contains("duty.seconds (0) must be > 0"))
            .And.Contain(e => e.Contains("duty.cooldownSeconds must be >= 0"))
            .And.Contain(e => e.Contains("duty.requestChancePerSecond (0) must be > 0"))
            .And.Contain(e => e.Contains("duty.serveRange (0.5) must be more than"));
    }

    [Fact]
    public void TheFirstLayer_MayNotChangeRoleValues()
    {
        ErrorsWithLayer(0, new LayerRolesConfig { DutySeconds = 5 })
            .Should().Contain(e => e.Contains("the first layer must be the base balance"));
    }

    [Fact]
    public void LayerRoleValues_AreChecked()
    {
        var errors = ErrorsWithLayer(1, new LayerRolesConfig
        {
            DutySeconds = 0,
            DutyCooldownSeconds = -1,
            RealStaffGainMultiplier = 0.5f,
            UniformSpots = new Dictionary<string, IReadOnlyList<string>> { ["juggler"] = new[] { "phone_booth" } },
        });

        errors.Should().Contain(e => e.Contains("roles.dutySeconds must be > 0"))
            .And.Contain(e => e.Contains("roles.dutyCooldownSeconds must be >= 0"))
            .And.Contain(e => e.Contains("roles.realStaffGainMultiplier must be >= 1"))
            .And.Contain(e => e.Contains("unknown role 'juggler'"));
    }

    [Fact]
    public void LayerStaffAndSpots_AreCheckedOnTheComposedLayer()
    {
        var errors = ErrorsWithLayer(1, new LayerRolesConfig
        {
            UniformSpots = new Dictionary<string, IReadOnlyList<string>> { ["waiter"] = new[] { "wardrobe" } },
            RealStaff = new Dictionary<string, IReadOnlyList<string>> { ["waiter"] = new[] { "ghost" } },
        });

        errors.Should().Contain(e => e.StartsWith("layers: layer 2") && e.Contains("uniform spot 'wardrobe' is not a hiding spot"))
            .And.Contain(e => e.StartsWith("layers: layer 2") && e.Contains("unknown real staff NPC 'ghost'"));
    }

    [Fact]
    public void LayerRoleValues_WithoutRolesFile_AreReported()
    {
        var errors = ConfigValidator.Validate(Good with { Roles = null });

        errors.Should().Contain(e => e.Contains("has role values but there is no roles.json"));
    }

    [Fact]
    public void AMisspeltDutyKey_FailsLoudly()
    {
        var act = () => GameDataLoader.Parse<RolesConfig>(
            """{ "changeSeconds": 1, "knownDisguiseGainMultiplier": 2, "roles": [], "duty": { "seconds": 8, "cooldownSeconds": 20, "requestRadius": 4, "requestChancePerSecond": 1, "serveRange": 1.2, "serveSeconds": 1, "secnods": 2 } }""",
            "roles.json");
        act.Should().Throw<InvalidDataException>().WithMessage("roles.json*");
    }
}
