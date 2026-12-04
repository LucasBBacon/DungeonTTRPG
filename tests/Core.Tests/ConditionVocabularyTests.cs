using System.Collections.Immutable;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// The M1 condition vocabularies (M1-13a Task 1; plan call 1): the CO 12.1 tag registry and the CO 8 cure vocabulary,
/// each refused at its exact path when unknown; the six incapacitation and denial flags; the <c>unitStood</c> and
/// <c>grappleEscaped</c> rule events, registered but not raised yet; the <c>Cured</c> and <c>Separated</c> end reasons.
/// </summary>
public class ConditionVocabularyTests
{
    private const string File = "conditions/conditions.json";

    private static readonly UnitId P1 = new(1);
    private static readonly UnitId E3 = new(3);
    private static readonly UnitId E4 = new(4);

    /// <summary>Major, ending on its holder's <c>grappleEscaped</c> (a Grappled stand-in; M1-14 raises the event).</summary>
    private const string Grappled = "test.voc.grappled";

    private static readonly RulesContext GrappleRules = RulesContext.Create(
        Load(
            EffectRecords,
            [.. Records, $$$"""{"id": "{{{Grappled}}}", "polarity": "harmful", "tier": "major", "duration": [{"trigger": {"event": "grappleEscaped", "cap": 3}}]}"""]));

    private static ContentLoadException LoadFails(params string[] records) =>
        Assert.Throws<ContentLoadException>(() => Load([], records));

    private static string Minor(string extra) =>
        $$"""{"id": "test.a", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], {{extra}}}""";

    [Fact]
    public void The_tag_registry_is_the_CO_12_1_list_plus_engineState_ordinal()
    {
        Assert.Equal<string>(
            [
                "agency", "awareness", "bleed", "disease", "dot", "engineState", "fear", "goad", "lingering", "mind", "morale",
                "petrify", "poison", "prone", "restraint", "sight", "sleep", "sound", "wet",
            ],
            Conditions.Tags.ToArray());
        Assert.Equal<string>(
            ["bossShed", "cleanse", "damage", "escape", "heal", "rally", "shakeOff", "stand", "tonic", "treat"],
            Conditions.CureIds.ToArray());
        Assert.Contains(Conditions.EngineStateTag, Conditions.Tags);
    }

    [Fact]
    public void An_unknown_tag_is_refused()
    {
        var ex = LoadFails(Minor("""
            "tags": ["mind", "Mind"]
            """));
        Assert.Equal((File, "$.conditions[0].tags[1]"), (ex.File, ex.Field));
        Assert.Contains("\"Mind\"", ex.Message);

        var second = LoadFails(
            Minor("""
                "tags": ["fear"]
                """),
            Minor("""
                "tags": ["x"]
                """).Replace("test.a", "test.b"));
        Assert.Equal((File, "$.conditions[1].tags[0]"), (second.File, second.Field));

        // Every registered tag loads.
        var set = Load([], [Minor($"\"tags\": [{string.Join(", ", Conditions.Tags.Select(t => $"\"{t}\""))}]")]);
        Assert.Equal(Conditions.Tags.ToArray(), set.Find<ConditionDefinition>("test.a")!.Tags.ToArray());
    }

    [Fact]
    public void An_unknown_cure_is_refused()
    {
        var cure = LoadFails(Minor("""
            "cures": ["heal", "prayer"]
            """));
        Assert.Equal((File, "$.conditions[0].cures[1]"), (cure.File, cure.Field));
        Assert.Contains("\"prayer\"", cure.Message);

        var immune = LoadFails(Minor("""
            "cureImmune": ["Heal"]
            """));
        Assert.Equal((File, "$.conditions[0].cureImmune[0]"), (immune.File, immune.Field));

        // Every registered cure loads, in both lists.
        string all = string.Join(", ", Conditions.CureIds.Select(c => $"\"{c}\""));
        var set = Load([], [Minor($"\"cures\": [{all}], \"cureImmune\": [{all}]")]);
        var a = set.Find<ConditionDefinition>("test.a")!;
        Assert.Equal(Conditions.CureIds.ToArray(), a.Cures.ToArray());
        Assert.Equal(Conditions.CureIds.ToArray(), a.CureImmune.ToArray());
    }

    [Fact]
    public void A_damageType_cure_loads_for_each_of_the_ten_types()
    {
        string all = string.Join(
            ", ", Enum.GetValues<Dungeon.Core.Damage.DamageType>().Select(t => $"\"damageType:{Dungeon.Core.Damage.DamageIds.Of(t)}\""));
        var a = Load([], [Minor($"\"cures\": [{all}], \"cureImmune\": [{all}]")]).Find<ConditionDefinition>("test.a")!;
        Assert.Equal(10, a.Cures.Length);
        Assert.Equal(a.Cures.ToArray(), a.CureImmune.ToArray());
        Assert.Contains("damageType:necrotic", a.CureImmune);
    }

    [Theory]
    [InlineData("damageType:")]
    [InlineData("damageType:Cold")]
    [InlineData("damageType:wet")]
    [InlineData("damageType:0")]
    [InlineData("damageType")]
    [InlineData("damagetype:cold")]
    [InlineData("damageType:cold:fire")]
    public void damageType_cures_name_a_known_type(string bad)
    {
        var cure = LoadFails(Minor($"\"cures\": [\"damageType:cold\", \"{bad}\"]"));
        Assert.Equal((File, "$.conditions[0].cures[1]"), (cure.File, cure.Field));
        var immune = LoadFails(Minor($"\"cureImmune\": [\"{bad}\"]"));
        Assert.Equal((File, "$.conditions[0].cureImmune[0]"), (immune.File, immune.Field));
    }

    [Theory]
    [InlineData("override", "mnd")]
    [InlineData("blocks", "Fear")]
    [InlineData("suppress", "test.b")]
    public void An_unknown_selector_tag_is_refused(string kind, string tag)
    {
        var ex = LoadFails(Minor($$$"""
            "relations": [{"kind": "{{{kind}}}", "target": {"tag": "{{{tag}}}"}}]
            """));
        Assert.Equal((File, "$.conditions[0].relations[0].target.tag"), (ex.File, ex.Field));
        Assert.Contains($"\"{tag}\"", ex.Message);

        // A registered tag loads in the same place.
        var set = Load([], [Minor($$$"""
            "relations": [{"kind": "{{{kind}}}", "target": {"tag": "fear"}}]
            """)]);
        Assert.Equal("fear", set.Find<ConditionDefinition>("test.a")!.Relations.Single() switch
        {
            Relation.Override o => o.Target.Tag,
            Relation.Blocks b => b.Target.Tag,
            Relation.Suppress p => p.Target.Tag,
            _ => null,
        });
    }

    [Fact]
    public void Every_fixture_still_loads()
    {
        Assert.Equal(Records.Length, ConditionFixtures.Content.All<ConditionDefinition>().Length);
        var burn = ConditionFixtures.Content.Find<ConditionDefinition>(Burn)!;
        Assert.Equal<string>(["shakeOff", "damageType:cold"], burn.Cures.ToArray());
        Assert.Equal<string>([Conditions.EngineStateTag], ConditionFixtures.Content.Find<ConditionDefinition>(Surprised)!.Tags.ToArray());
        Assert.Equal(Records.Length + 3, ConditionFixtures.Rules.Conditions.Length);
    }

    [Fact]
    public void The_new_flags_and_rule_events_are_registered()
    {
        string[] added = ["autoFail.fortitude", "autoFail.reflex", "autoFail.will", "incapacitated", "noOwnMovement", "noReaction"];
        foreach (string flag in added)
        {
            Assert.Contains(flag, Flags.Core);
        }

        Assert.Equal(37, Flags.Core.Length);
        Assert.Equal(Flags.Core.OrderBy(f => f, StringComparer.Ordinal).ToArray(), Flags.Core.ToArray());
        // M1-13b plan call 2: Prone's crawling flag.
        Assert.Contains(Conditions.CrawlingFlag, Flags.Core);
        string[] expected = [.. added, Conditions.CrawlingFlag, .. Dungeon.Core.Damage.DamageIds.LadderFlags];
        Assert.Equal<string>(expected.OrderBy(f => f, StringComparer.Ordinal), Flags.Core.AsEnumerable());

        Assert.Equal<string>(
            [
                "abilityResolved", "combatStarted", "conditionApplied", "conditionEnded", "grappleEscaped", "turnEnded",
                "turnStarted", "unitDied", "unitMoved", "unitStood",
            ],
            RuleEvents.Core.Select(e => e.Id).ToArray());
        var stood = RuleEvents.Core.Single(e => e.Id == "unitStood");
        Assert.Equal(typeof(UnitStood), stood.EventType);
        Assert.Equal(E3, stood.Subject(new UnitStood(E3, StandRoute.Movement)));
        var escaped = RuleEvents.Core.Single(e => e.Id == "grappleEscaped");
        Assert.Equal(typeof(GrappleEscaped), escaped.EventType);
        Assert.Equal(E3, escaped.Subject(new GrappleEscaped(E3, P1)));

        // A trigger may name them, and a flag modifier may set the new flags.
        var set = Load(
            [
                """{"id": "test.f", "kind": "trait", "modifiers": [{"target": "unit", "flag": "incapacitated"}, {"target": "unit", "flag": "autoFail.reflex"}]}""",
            ],
            [
                Minor("""
                    "triggers": [{"on": "unitStood", "scope": "holder", "do": [{"hook": "test.h"}]}, {"on": "grappleEscaped", "scope": "any", "do": [{"hook": "test.h"}]}]
                    """),
            ]);
        RulesContext.Create(set, hooks: HookRegistry.Core.With("test.h", ctx => ctx.State));
    }

    [Fact]
    public void Cured_and_Separated_round_trip_by_name()
    {
        // Appended last, so every earlier reason keeps its value.
        var reasons = Enum.GetValues<ConditionEndReason>();
        Assert.Equal(ConditionEndReason.Cured, reasons[^2]);
        Assert.Equal(ConditionEndReason.Separated, reasons[^1]);
        Assert.Equal(11, (int)ConditionEndReason.Transformed);

        // Saves write a held conditionEnded's reason by name and read it back by name.
        foreach (var reason in new[] { ConditionEndReason.Cured, ConditionEndReason.Separated })
        {
            string name = reason.ToString();
            Assert.Equal(reason, PersistenceJson.ParseEnum<ConditionEndReason>(name, "reason"));
        }

        Assert.Equal("Cured", ConditionEndReason.Cured.ToString());
        Assert.Equal("Separated", ConditionEndReason.Separated.ToString());

        // Content names them lower camel, as an onEnd's reasons.
        var set = Load(
            [],
            [
                Minor("""
                    "relations": [{"kind": "onEnd", "reasons": ["cured", "separated"], "apply": "test.b"}]
                    """),
                """{"id": "test.b", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}]}""",
            ]);
        var onEnd = Assert.IsType<Relation.OnEnd>(Assert.Single(set.Find<ConditionDefinition>("test.a")!.Relations));
        Assert.Equal<ConditionEndReason>([ConditionEndReason.Cured, ConditionEndReason.Separated], onEnd.Reasons.ToArray());
    }

    [Fact]
    public void A_GrappleEscaped_for_the_escaper_ends_its_Grappled_fixture()
    {
        var s = GameState.Create(
            GridMap.Parse("......."),
            [
                new Unit(P1, new GridPos(0, 0), Faction.Party, [], Fixtures.Stats, Fixtures.FullHp),
                new Unit(E3, new GridPos(1, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12),
                new Unit(E4, new GridPos(2, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12),
            ],
            7,
            hero: P1);

        // The escaper E3 is grappled by P1; the grappler P1 is itself grappled by E4.
        s = Conditions.Insert(GrappleRules, s, Grappled, E3, new EffectSource(P1), ConditionInsert.None).Next;
        s = Conditions.Insert(GrappleRules, s, Grappled, P1, new EffectSource(E4), ConditionInsert.None).Next;
        long escaper = Assert.Single(s.Effects, e => e.Holder == E3).Seq;
        long grappler = Assert.Single(s.Effects, e => e.Holder == P1).Seq;

        var escape = new GrappleEscaped(E3, P1);
        var (next, events) = TriggerDispatch.Run(GrappleRules, s, [escape]);

        Assert.Equal<GameEvent>([escape, new ConditionEnded(escaper, Grappled, E3, ConditionEndReason.Triggered)], events.ToArray());
        Assert.Equal(grappler, Assert.Single(next.Effects).Seq);
        Assert.Equal(P1, Assert.Single(next.Effects).Holder);
    }
}
