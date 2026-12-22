using Wdid.Core.Config;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Roles;

/// <summary><c>roles.json</c>: optional, part of the data version, and checked against the level and norms it plays with.</summary>
public sealed class RolesConfigTests
{
    private static readonly GameConfig Good = TestWorlds.DefaultConfig;
    private static RolesConfig Roles => Good.Roles!;

    private static IReadOnlyList<string> ErrorsWith(Func<RoleConfig, RoleConfig> waiter) =>
        ConfigValidator.Validate(Good with { Roles = Roles with { Roles = Roles.Roles.Select(r => r.Id == "waiter" ? waiter(r) : r).ToList() } });

    private static RoleNormOverrideConfig Override(string norm, string action, params string[] zones) =>
        new() { Norm = norm, Action = action, Score = 0, Zones = zones };

    [Fact]
    public void DefaultData_WithRoles_IsValid() => ConfigValidator.Validate(Good).Should().BeEmpty();

    [Fact]
    public void RolesFile_IsPartOfTheDataVersion_AndOptional()
    {
        GameDataLoader.DataVersionOf("a", "b", "c", "d", (GameDataLoader.RolesFile, null))
            .Should().Be(GameDataLoader.DataVersionOf("a", "b", "c", "d"), "data without roles.json keeps the version it had");
        GameDataLoader.DataVersionOf("a", "b", "c", "d", (GameDataLoader.RolesFile, "{}"))
            .Should().NotBe(GameDataLoader.DataVersionOf("a", "b", "c", "d"));

        var snapshot = GameDataLoader.LoadFromDirectory(RepoPaths.File("playtests", "2026-11-14", "data"));
        snapshot.Roles.Should().BeNull("data recorded before roles existed has none");
    }

    [Fact]
    public void ReferencesToUnknownZonesSpotsAndNpcs_AreReported()
    {
        var errors = ErrorsWith(w => w with
        {
            HomeZones = new[] { "cafe", "moon" },
            UniformSpots = new[] { "wardrobe" },
            RealStaff = new[] { "ghost", "grey_coat" },
        });

        errors.Should().Contain(e => e.Contains("unknown home zone 'moon'"))
            .And.Contain(e => e.Contains("uniform spot 'wardrobe' is not a hiding spot"))
            .And.Contain(e => e.Contains("unknown real staff NPC 'ghost'"))
            .And.Contain(e => e.Contains("the mission contact 'grey_coat' cannot be real staff"));
    }

    [Fact]
    public void AUniformSpotHoldsOneRoleOnly() =>
        ErrorsWith(w => w with { UniformSpots = new[] { "phone_booth" } })
            .Should().Contain(e => e.Contains("uniform spot 'phone_booth' already holds the uniform of"));

    [Fact]
    public void Overrides_MustOverrideSomethingTheNormsJudge_InsideTheHomeZones()
    {
        var errors = ErrorsWith(w => w with
        {
            Overrides = new[]
            {
                Override("manners", "run"),
                Override("pace", "dodge_fare"),
                Override("pace", "run", "street"),
                Override("pace", "run") with { Score = 1.5 },
            },
        });

        errors.Should().Contain(e => e.Contains("'manners'/'run': unknown norm"))
            .And.Contain(e => e.Contains("'pace'/'dodge_fare': the norm does not judge that action"))
            .And.Contain(e => e.Contains("zone 'street' is not a home zone"))
            .And.Contain(e => e.Contains("score (1.5) must be 0..1"));
    }

    [Fact]
    public void Numbers_And_TheDisguiseNorm_AreChecked()
    {
        var noDisguiseNorm = Good.Norms with { Norms = Good.Norms.Norms.Where(n => n.Id != "disguise").ToList() };
        var errors = ConfigValidator.Validate(Good with
        {
            Norms = noDisguiseNorm,
            Roles = Roles with { ChangeSeconds = 0, KnownDisguiseGainMultiplier = 0.5f },
        });

        errors.Should().Contain(e => e.Contains("changeSeconds must be > 0"))
            .And.Contain(e => e.Contains("knownDisguiseGainMultiplier must be >= 1"))
            .And.Contain(e => e.Contains("no norm judges 'change_clothes'"))
            .And.Contain(e => e.Contains("no norm judges 'out_of_role_zone'"));
    }

    [Fact]
    public void AMisspeltKey_FailsLoudly()
    {
        var act = () => GameDataLoader.Parse<RolesConfig>("""{ "changeSeconds": 1, "knownDisguiseGainMultiplier": 2, "roles": [], "chnageSeconds": 2 }""", "roles.json");
        act.Should().Throw<InvalidDataException>().WithMessage("roles.json*");
    }
}
