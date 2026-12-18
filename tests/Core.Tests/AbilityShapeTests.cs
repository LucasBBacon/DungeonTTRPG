using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Dungeon.Core.Validation.Checks;
using Xunit;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-14a Task 2 (plan call 2): the ability record extensions. The self target shape, the <c>who</c> filter, the skill
/// resolve's shape, the hooks, <c>combatOnly</c> and the unreserved <c>attack</c> cost: what loads and what is refused,
/// the canonical bytes, the use pipeline, and the <c>self</c> form in the command log and a saved frame.
/// </summary>
public class AbilityShapeTests
{
    private const string AbilitiesFile = "abilities/abilities.json";

    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Two = new(2);
    private static readonly UnitId Three = new(3);

    // --- Loader ---

    [Fact]
    public void A_self_ability_loads_and_a_self_ability_with_a_range_is_refused()
    {
        var a = LoadOne("""{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "self"}}""");
        Assert.Equal(new TargetSpec(TargetShape.Self, 0, 0, 0, false), a.Target);

        foreach (string extra in new[] { "\"range\": 1", "\"radius\": 1", "\"length\": 1", "\"count\": 1", "\"selective\": true" })
        {
            string name = extra.Split('"')[1];
            var ex = LoadFails(Abilities($$$"""{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "self", {{{extra}}}}}"""));
            Assert.Equal($"$.abilities[0].target.{name}", ex.Field);
        }
    }

    [Fact]
    public void Who_defaults_to_any_and_foe_and_allyOrSelf_load()
    {
        Assert.Equal(TargetWho.Any, LoadOne(Single("")).Target!.Who);
        Assert.Equal(TargetWho.Any, LoadOne(Single(", \"who\": \"any\"")).Target!.Who);
        Assert.Equal(TargetWho.Foe, LoadOne(Single(", \"who\": \"foe\"")).Target!.Who);
        Assert.Equal(TargetWho.AllyOrSelf, LoadOne(Single(", \"who\": \"allyOrSelf\"")).Target!.Who);

        Assert.Equal("$.abilities[0].target.who", LoadFails(Abilities(Single(", \"who\": \"ally\""))).Field);
        // A filter names the units a single use lists; an area or self use lists none.
        Assert.Equal(
            "$.abilities[0].target.who",
            LoadFails(Abilities("""{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "burst", "radius": 1, "who": "foe"}}""")).Field);
        Assert.Equal(
            "$.abilities[0].target.who",
            LoadFails(Abilities("""{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "self", "who": "allyOrSelf"}}""")).Field);
    }

    [Fact]
    public void A_skill_resolve_loads_with_its_defaults()
    {
        var plain = LoadOne(Single("", """, "resolve": {"skill": "athletics", "against": "fortitude"}"""));
        Assert.Equal(new SkillResolve(Skill.Athletics, Defence.Fortitude, SkillScope.Target, false, false), plain.Resolve);

        var full = LoadOne(Single(
            "", """, "resolve": {"skill": "intimidation", "against": "will", "scope": "target", "trainedOnly": true, "sizeRule": true}"""));
        Assert.Equal(new SkillResolve(Skill.Intimidation, Defence.Will, SkillScope.Target, true, true), full.Resolve);

        var hide = LoadOne(Self("""{"skill": "stealth", "against": "passivePerception", "scope": "hide"}"""));
        Assert.Equal(new SkillResolve(Skill.Stealth, Defence.PassivePerception, SkillScope.Hide, false, false), hide.Resolve);

        // A resolve is exactly one of attack, save and skill; against and the skill fields belong to a skill.
        Assert.Equal("$.abilities[0].resolve", LoadFails(Abilities(Single("", """, "resolve": {"skill": "athletics", "against": "fortitude", "save": "will", "onSuccess": "none"}"""))).Field);
        Assert.Equal("$.abilities[0].resolve.against", LoadFails(Abilities(Single("", """, "resolve": {"skill": "athletics"}"""))).Field);
        Assert.Equal("$.abilities[0].resolve.trained", LoadFails(Abilities(Single("", """, "resolve": {"skill": "athletics", "against": "fortitude", "trained": true}"""))).Field);
        Assert.Equal("$.abilities[0].resolve.against", LoadFails(Abilities(Single("", """, "resolve": {"attack": "strength", "trained": true, "against": "will"}"""))).Field);
        Assert.Equal("$.abilities[0].resolve.sizeRule", LoadFails(Abilities(Single("", """, "resolve": {"save": "will", "onSuccess": "none", "sizeRule": true}"""))).Field);
        Assert.Equal("$.abilities[0].resolve.skill", LoadFails(Abilities(Single("", """, "resolve": {"skill": "juggling", "against": "will"}"""))).Field);
    }

    [Fact]
    public void Scope_hide_or_search_without_shape_self_is_refused()
    {
        Assert.Equal("$.abilities[0].resolve.scope", LoadFails(Abilities(Single("", """, "resolve": {"skill": "stealth", "against": "passivePerception", "scope": "hide"}"""))).Field);
        Assert.Equal("$.abilities[0].resolve.scope", LoadFails(Abilities(Single("", """, "resolve": {"skill": "perception", "against": "passiveStealth", "scope": "search"}"""))).Field);
        Assert.Equal("$.abilities[0].resolve.scope", LoadFails(Abilities(Self("""{"skill": "athletics", "against": "fortitude"}"""))).Field);
        Assert.Equal("$.abilities[0].resolve.scope", LoadFails(Abilities(Self("""{"skill": "athletics", "against": "fortitude", "scope": "throw"}"""))).Field);

        Assert.Equal(SkillScope.Search, Assert.IsType<SkillResolve>(LoadOne(Self("""{"skill": "perception", "against": "passiveStealth", "scope": "search"}""")).Resolve).Scope);
    }

    [Fact]
    public void A_hook_with_a_resolve_is_refused()
    {
        var dash = LoadOne("""{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "self"}, "hook": "dash"}""");
        Assert.Equal(ActionHook.Dash, dash.Hook);
        Assert.Equal(ActionHook.None, LoadOne(Single("")).Hook);
        Assert.Equal(ActionHook.None, LoadOne("""{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "self"}, "hook": "none"}""").Hook);

        Assert.Equal("$.abilities[0].hook", LoadFails(Abilities(Self("""{"skill": "stealth", "against": "passivePerception", "scope": "hide"}""", ", \"hook\": \"dash\""))).Field);
        Assert.Equal("$.abilities[0].hook", LoadFails(Abilities(Single("", ", \"resolve\": {\"attack\": \"strength\", \"trained\": true}, \"hook\": \"dash\""))).Field);
        Assert.Equal("$.abilities[0].hook", LoadFails(Abilities(Single("", ", \"hook\": \"sprint\""))).Field);
    }

    [Fact]
    public void Rally_hook_needs_single_allyOrSelf()
    {
        var rally = LoadOne(Single(", \"who\": \"allyOrSelf\"", ", \"hook\": \"rally\""));
        Assert.Equal(ActionHook.Rally, rally.Hook);

        Assert.Equal("$.abilities[0].hook", LoadFails(Abilities(Single("", ", \"hook\": \"rally\""))).Field);
        Assert.Equal("$.abilities[0].hook", LoadFails(Abilities(Single(", \"who\": \"foe\"", ", \"hook\": \"rally\""))).Field);
        Assert.Equal("$.abilities[0].hook", LoadFails(Abilities("""{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "self"}, "hook": "rally"}""")).Field);
    }

    // M1-17f-1 Task 3 (S1): the raise hook needs a self target and runs in place of a resolve.
    [Fact]
    public void Raise_hook_needs_a_self_target()
    {
        var raise = LoadOne("""{"id": "test.a", "kind": "limited", "cost": "bonus", "target": {"shape": "self"}, "hook": "raise"}""");
        Assert.Equal(ActionHook.Raise, raise.Hook);

        Assert.Equal("$.abilities[0].hook", LoadFails(Abilities(Single("", ", \"hook\": \"raise\""))).Field);
        Assert.Equal("$.abilities[0].hook", LoadFails(Abilities(Self("""{"skill": "stealth", "against": "passivePerception", "scope": "hide"}""", ", \"hook\": \"raise\""))).Field);
    }

    [Fact]
    public void The_attack_cost_now_loads()
    {
        Assert.Equal(new AbilityCost(CostKind.Attack), LoadOne(Single("").Replace("\"action\"", "\"attack\"", StringComparison.Ordinal)).Cost);

        // And code-built: the rules context accepts it; it carries no move count or event id.
        Assert.NotNull(RulesContext.Create(Load(), abilities: [SelfAbility("test.built", new AbilityCost(CostKind.Attack))]));
        var ex = Assert.Throws<ContentLoadException>(
            () => RulesContext.Create(Load(), abilities: [SelfAbility("test.built", new AbilityCost(CostKind.Attack, 2))]));
        Assert.Equal("$.abilities[test.built].cost", ex.Field);
    }

    [Fact]
    public void CombatOnly_defaults_to_false_and_loads()
    {
        Assert.False(LoadOne(Single("")).CombatOnly);
        Assert.True(LoadOne(Single("", ", \"combatOnly\": true")).CombatOnly);
    }

    // --- Canonical bytes ---

    [Fact]
    public void Each_new_field_changes_the_canonical_bytes()
    {
        string skill = Single("", """, "resolve": {"skill": "athletics", "against": "fortitude"}""");
        string hide = Self("""{"skill": "stealth", "against": "passivePerception", "scope": "hide"}""");
        string plain = Single("");
        string self = """{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "self"}}""";
        string weapon = """{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "single"}, "weaponAttack": true}""";

        (string Reference, string Variant)[] pairs =
        [
            // The self shape, and the who filter.
            (plain, self),
            (plain, Single(", \"who\": \"foe\"")),
            (Single(", \"who\": \"foe\""), Single(", \"who\": \"allyOrSelf\"")),
            // Each skill resolve field.
            (skill, skill.Replace("athletics", "acrobatics", StringComparison.Ordinal)),
            (skill, skill.Replace("fortitude", "reflex", StringComparison.Ordinal)),
            (skill, skill.Replace("\"fortitude\"", "\"fortitude\", \"trainedOnly\": true", StringComparison.Ordinal)),
            (skill, skill.Replace("\"fortitude\"", "\"fortitude\", \"sizeRule\": true", StringComparison.Ordinal)),
            (hide, hide.Replace("\"hide\"", "\"search\"", StringComparison.Ordinal)),
            // A skill resolve against an attack resolve of the same shape.
            (skill, Single("", """, "resolve": {"attack": "strength", "trained": false}""")),
            // The hook and combatOnly.
            (self, self.Replace("}}", "}, \"hook\": \"dash\"}", StringComparison.Ordinal)),
            (Single(", \"who\": \"allyOrSelf\""), Single(", \"who\": \"allyOrSelf\"", ", \"hook\": \"rally\"")),
            (plain, Single("", ", \"combatOnly\": true")),
            // The attack cost.
            (plain, plain.Replace("\"action\"", "\"attack\"", StringComparison.Ordinal)),
            // weaponAttack and its declared ability (M1-16b-2 Task 7): range 1 without the flag against range 0 with it.
            (weapon, weapon.Replace("true}", "true, \"ability\": \"dexterity\"}", StringComparison.Ordinal)),
            (plain, weapon),
        ];
        foreach (var (reference, variant) in pairs)
        {
            Assert.NotEqual(Bytes(reference), Bytes(variant));
        }

        // The defaults write the same bytes as the fields written out.
        Assert.Equal(Bytes(plain), Bytes(Single(", \"who\": \"any\"", ", \"hook\": \"none\", \"combatOnly\": false")));
        Assert.Equal(Bytes(plain), Bytes(Single("", ", \"weaponAttack\": false")));
        Assert.Equal(Bytes(skill), Bytes(skill.Replace("\"fortitude\"", "\"fortitude\", \"scope\": \"target\", \"trainedOnly\": false, \"sizeRule\": false", StringComparison.Ordinal)));
    }

    // --- Use ---

    [Fact]
    public void A_self_use_affects_only_the_user()
    {
        var s = Fight();
        var (squares, units) = AbilityUse.Affected(Rules, s, Hero, Rules.Ability(Guard), new SelfTarget());
        Assert.Empty(squares);
        Assert.Equal(new[] { Hero }, units.ToArray());

        var r = Apply(s, new UseAbilityCommand(Hero, Guard, new SelfTarget()));
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(new[] { Hero }, Assert.Single(r.Events.OfType<TargetsLocked>()).Targets.ToArray());
        var applied = Assert.Single(r.Events.OfType<ConditionApplied>());
        Assert.Equal((Catalogue.Dodging, Hero, Hero), (applied.ConditionId, applied.Holder, applied.Source.Unit!.Value));
    }

    [Fact]
    public void A_self_use_with_a_units_target_is_InvalidTarget()
    {
        var s = Fight();
        AssertRefused(s, new UseAbilityCommand(Hero, Guard, new UnitsTarget([Hero])), CommandError.InvalidTarget);
        AssertRefused(s, new UseAbilityCommand(Hero, Guard, new UnitsTarget([Two])), CommandError.InvalidTarget);
        AssertRefused(s, new UseAbilityCommand(Hero, Guard, new PointTarget(new GridPos(2, 2))), CommandError.InvalidTarget);
        AssertRefused(s, new UseAbilityCommand(Hero, Guard, new AimTarget(Direction.E)), CommandError.InvalidTarget);

        // A single, area or other use that sends the self form is refused the same way.
        AssertRefused(s, new UseAbilityCommand(Hero, AbilityFixtures.Sure, new SelfTarget()), CommandError.InvalidTarget);
        AssertRefused(s, new UseAbilityCommand(Hero, AbilityFixtures.SaveBurst, new SelfTarget()), CommandError.InvalidTarget);
        AssertRefused(s, new UseAbilityCommand(Hero, AbilityFixtures.AtWillCone, new SelfTarget()), CommandError.InvalidTarget);
        Assert.Equal(CommandError.InvalidTarget, AbilityUse.Preview(Rules, s, Hero, Guard, new UnitsTarget([Hero])).Error);
    }

    [Fact]
    public void Foe_refuses_an_ally_and_allyOrSelf_refuses_a_foe()
    {
        var s = Fight();
        AssertRefused(s, new UseAbilityCommand(Hero, FoeOnly, new UnitsTarget([Two])), CommandError.InvalidTarget);
        AssertRefused(s, new UseAbilityCommand(Hero, AllyOnly, new UnitsTarget([Three])), CommandError.InvalidTarget);

        Assert.True(Apply(s, new UseAbilityCommand(Hero, FoeOnly, new UnitsTarget([Three]))).Ok);
        Assert.True(Apply(s, new UseAbilityCommand(Hero, AllyOnly, new UnitsTarget([Two]))).Ok);

        // The filter is a target check: it is decided before range and the out-of-combat gate.
        var calm = Calm();
        AssertRefused(calm, new UseAbilityCommand(Hero, FoeOnly, new UnitsTarget([Two])), CommandError.InvalidTarget);
    }

    [Fact]
    public void AllyOrSelf_single_accepts_the_user()
    {
        var s = Fight();
        var r = Apply(s, new UseAbilityCommand(Hero, AllyOnly, new UnitsTarget([Hero])));
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(new[] { Hero }, Assert.Single(r.Events.OfType<TargetsLocked>()).Targets.ToArray());

        // Any and foe still refuse the user.
        AssertRefused(s, new UseAbilityCommand(Hero, FoeOnly, new UnitsTarget([Hero])), CommandError.InvalidTarget);
        AssertRefused(s, new UseAbilityCommand(Hero, AbilityFixtures.Jab, new UnitsTarget([Hero])), CommandError.InvalidTarget);
        // A listed unit still appears once.
        AssertRefused(s, new UseAbilityCommand(Hero, AllyPair, new UnitsTarget([Hero, Hero])), CommandError.InvalidTarget);
        Assert.True(Apply(s, new UseAbilityCommand(Hero, AllyPair, new UnitsTarget([Two, Hero]))).Ok);
    }

    [Fact]
    public void The_attack_cost_spends_the_action_and_is_refused_NoActionLeft_after_it()
    {
        var s = Fight();
        var r = Apply(s, new UseAbilityCommand(Hero, Swing, new SelfTarget()));
        Assert.True(r.Ok, r.Error.ToString());
        Assert.Equal(new TurnBudget(0, 1, false, false, false, false), Assert.Single(r.Events.OfType<AbilityCostPaid>()).Charged);
        Assert.Equal(1, r.State.FindUnit(Hero)!.Budget.ActionsUsed);

        AssertRefused(r.State, new UseAbilityCommand(Hero, Swing, new SelfTarget()), CommandError.NoActionLeft);
        AssertRefused(r.State, new UseAbilityCommand(Hero, AbilityFixtures.Sure, new UnitsTarget([Three])), CommandError.NoActionLeft);

        // And the other way: an action spent first leaves no attack.
        var acted = Apply(s, new UseAbilityCommand(Hero, AbilityFixtures.Sure, new UnitsTarget([Three])));
        Assert.True(acted.Ok, acted.Error.ToString());
        AssertRefused(acted.State, new UseAbilityCommand(Hero, Swing, new SelfTarget()), CommandError.NoActionLeft);
        Assert.Equal(CommandError.NoActionLeft, AbilityUse.CheckUsable(Rules, acted.State, Hero, Swing));
    }

    [Fact]
    public void An_attack_cost_use_by_a_Stunned_unit_is_ActionDenied()
    {
        var s = Conditions.Insert(Rules, Fight(), Catalogue.Stunned, Hero, new EffectSource(Three), ConditionInsert.None).Next;
        AssertRefused(s, new UseAbilityCommand(Hero, Swing, new SelfTarget()), CommandError.ActionDenied);
        Assert.Equal(CommandError.ActionDenied, AbilityUse.CheckUsable(Rules, s, Hero, Swing));
    }

    [Fact]
    public void A_self_ability_passes_AreaCapByLevel()
    {
        var content = Load(Abilities("""{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "self"}}"""));
        Assert.Empty(new AreaCapByLevelCheck().Run(content));
    }

    [Fact]
    public void A_combatOnly_use_out_of_combat_is_refused_NotInCombat_at_no_cost()
    {
        var calm = Calm();
        AssertRefused(calm, new UseAbilityCommand(Hero, Braced, new SelfTarget()), CommandError.NotInCombat);
        Assert.Equal(CommandError.NotInCombat, AbilityUse.CheckTarget(Rules, calm, Hero, Braced, new SelfTarget()));
        Assert.Equal(CommandError.NotInCombat, AbilityUse.Preview(Rules, calm, Hero, Braced, new SelfTarget()).Error);

        // The target checks come first; in combat the use resolves.
        AssertRefused(calm, new UseAbilityCommand(Hero, Braced, new UnitsTarget([Hero])), CommandError.InvalidTarget);
        Assert.True(Apply(Fight(), new UseAbilityCommand(Hero, Braced, new SelfTarget())).Ok);

        // Without combatOnly, the same self use (no draw) resolves out of combat.
        Assert.True(Apply(calm, new UseAbilityCommand(Hero, Guard, new SelfTarget())).Ok);
    }

    [Fact]
    public void Every_skill_and_hook_use_is_built_and_NotInCombat_still_wins()
    {
        // R1 is spent: no part is refused UnknownAbility any more. A target-scope skill contest (Shove) is built since
        // Task 3, the Dash hook (Sprint) since Task 4, the Hide and Search scopes since Task 7 (Hide in sight of foe 3 is
        // SeenByEnemy, and Search with nothing hidden resolves), and the Rally hook (Cheer) since Task 8 (on an ally with
        // nothing to cure it is NothingToCure; on a Frightened ally it cures, rolling nothing).
        var s = Fight();
        var shoved = Apply(s, new UseAbilityCommand(Hero, Shove, new UnitsTarget([Three])));
        Assert.True(shoved.Ok, shoved.Error.ToString());
        Assert.Equal(Three, Assert.Single(shoved.Events.OfType<SkillContested>()).Against);
        Assert.Equal(ContestKind.Skill, Assert.Single(AbilityUse.Preview(Rules, s, Hero, Shove, new UnitsTarget([Three])).Targets).Kind);
        AssertRefused(s, new UseAbilityCommand(Hero, Hide, new SelfTarget()), CommandError.SeenByEnemy);
        var searched = Apply(s, new UseAbilityCommand(Hero, Search, new SelfTarget()));
        Assert.True(searched.Ok, searched.Error.ToString());
        Assert.Empty(searched.Events.OfType<SkillContested>());
        Assert.True(Apply(s, new UseAbilityCommand(Hero, Sprint, new SelfTarget())).Ok);
        AssertRefused(s, new UseAbilityCommand(Hero, Cheer, new UnitsTarget([Two])), CommandError.NothingToCure);
        Assert.Equal(CommandError.NothingToCure, AbilityUse.Preview(Rules, s, Hero, Cheer, new UnitsTarget([Two])).Error);
        var scared = Conditions.Insert(Rules, s, Catalogue.Frightened, Two, new EffectSource(Three), ConditionInsert.None).Next;
        Assert.Equal(ContestKind.Automatic, Assert.Single(AbilityUse.Preview(Rules, scared, Hero, Cheer, new UnitsTarget([Two])).Targets).Kind);
        var cheered = Apply(scared, new UseAbilityCommand(Hero, Cheer, new UnitsTarget([Two])));
        Assert.True(cheered.Ok, cheered.Error.ToString());
        Assert.Equal(ConditionEndReason.Cured, Assert.Single(cheered.Events.OfType<ConditionEnded>()).Reason);
        Assert.Equal(scared.Rng.Combat.Counter, cheered.State.Rng.Combat.Counter);
        Assert.Equal(CommandError.SeenByEnemy, AbilityUse.Preview(Rules, s, Hero, Hide, new SelfTarget()).Error);

        // Earlier checks still win.
        AssertRefused(s, new UseAbilityCommand(Hero, Hide, new UnitsTarget([Hero])), CommandError.InvalidTarget);
        AssertRefused(s, new UseAbilityCommand(Hero, Cheer, new UnitsTarget([Three])), CommandError.InvalidTarget);

        // Out of combat, a non-opener is refused NotInCombat first.
        var calm = Calm();
        AssertRefused(calm, new UseAbilityCommand(Hero, Shove, new UnitsTarget([Two])), CommandError.NotInCombat);
        AssertRefused(calm, new UseAbilityCommand(Hero, Hide, new SelfTarget()), CommandError.NotInCombat);
        AssertRefused(calm, new UseAbilityCommand(Hero, Search, new SelfTarget()), CommandError.NotInCombat);
        AssertRefused(calm, new UseAbilityCommand(Hero, Sprint, new SelfTarget()), CommandError.NotInCombat);
        AssertRefused(calm, new UseAbilityCommand(Hero, Cheer, new UnitsTarget([Two])), CommandError.NotInCombat);
        // An opener on a foe is not refused NotInCombat: since Task 3 it opens the fight, and its contest draws after
        // CombatStarted, on the fight's combat stream.
        var opened = Apply(calm, new UseAbilityCommand(Hero, Shove, new UnitsTarget([Four])));
        Assert.True(opened.Ok, opened.Error.ToString());
        int started = opened.Events.IndexOf(opened.Events.OfType<CombatStarted>().Single());
        int contested = opened.Events.IndexOf(opened.Events.OfType<SkillContested>().Single());
        Assert.True(started < contested);
        Assert.NotNull(opened.State.Combat);
    }

    // --- Log and frames ---

    [Fact]
    public void A_self_use_round_trips_through_the_command_log_and_a_frame()
    {
        var log = new CommandLog(7, [new UseAbilityCommand(Hero, Guard, new SelfTarget())]);
        string text = log.Save();
        Assert.Contains("{\"type\":\"useAbility\",\"unit\":1,\"ability\":\"test.guard\",\"self\":true}", text);
        var loaded = CommandLog.Load(text);
        var use = Assert.IsType<UseAbilityCommand>(Assert.Single(loaded.Commands));
        Assert.IsType<SelfTarget>(use.Target);
        Assert.Equal(text, loaded.Save());

        // The self form is exclusive, true when given, and belongs to useAbility only.
        string head = "{\"version\":21,\"seed\":7,\"commands\":[";
        foreach (string bad in new[]
        {
            "{\"type\":\"useAbility\",\"unit\":1,\"ability\":\"test.guard\",\"self\":true,\"targets\":[1]}",
            "{\"type\":\"useAbility\",\"unit\":1,\"ability\":\"test.guard\",\"self\":true,\"dir\":\"E\"}",
            "{\"type\":\"useAbility\",\"unit\":1,\"ability\":\"test.guard\",\"self\":false}",
            "{\"type\":\"endTurn\",\"unit\":1,\"self\":true}",
        })
        {
            Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(head + bad + "]}"));
        }

        // A frame suspended on a self use: saved as "self": true, loaded back, and digested with its own tag.
        var asked = Asked(new SelfTarget());
        string json = Snapshot.Save(asked);
        Assert.Contains("\"targets\":null,\"point\":null,\"dir\":null,", json);
        Assert.Contains("\"harmful\":false,\"self\":true,\"attackMode\":null,\"weapon\":null,\"attackAbility\":null,\"aim\":false,\"declineVerb\":false,\"secondary\":null,\"primaryExploit\":0}", json);
        var back = Snapshot.Load(json);
        Assert.IsType<SelfTarget>(back.Resolution!.Target);
        Assert.Equal(json, Snapshot.Save(back));
        Assert.Equal(StateDigest.Of(asked), StateDigest.Of(back));
        Assert.NotEqual(StateDigest.Of(asked), StateDigest.Of(Asked(new UnitsTarget([Hero]))));

        // Other frames write "self": null; a frame with no self key, or with "self": false, is refused.
        string units = Snapshot.Save(Asked(new UnitsTarget([Hero])));
        Assert.Contains("\"harmful\":false,\"self\":null,\"attackMode\":null,\"weapon\":null,\"attackAbility\":null,\"aim\":false,\"declineVerb\":false,\"secondary\":null,\"primaryExploit\":0}", units);
        Assert.Contains(",\"self\":null,", units);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(units.Replace(",\"self\":null,", ",", StringComparison.Ordinal)));
        Assert.Contains("\"self\":true,", json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace("\"self\":true,", "\"self\":false,", StringComparison.Ordinal)));
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(units.Replace("\"self\":null,", "\"self\":true,", StringComparison.Ordinal)));
    }

    // --- Fixtures ---

    private const string Guard = "test.guard";
    private const string Swing = "test.swing";
    private const string Braced = "test.braced";
    private const string FoeOnly = "test.foe_only";
    private const string AllyOnly = "test.ally_only";
    private const string AllyPair = "test.ally_pair";
    private const string Shove = "test.shove";
    private const string Hide = "test.hide";
    private const string Search = "test.search";
    private const string Sprint = "test.sprint";
    private const string Cheer = "test.cheer";

    private static readonly UnitId Four = new(4);

    private static readonly TargetSpec SelfSpec = new(TargetShape.Self, 0, 0, 0, false);

    private static readonly ImmutableArray<AbilityDefinition> Mine =
    [
        // A self use that applies Dodging to the user.
        SelfAbility(Guard, new AbilityCost(CostKind.Bonus)) with { Effects = [new AbilityEffect(Catalogue.Dodging)] },
        SelfAbility(Swing, new AbilityCost(CostKind.Attack)),
        SelfAbility(Braced, new AbilityCost(CostKind.Free)) with { CombatOnly = true },
        Plain(FoeOnly, new TargetSpec(TargetShape.Single, 6, 1, 0, false, TargetWho.Foe)),
        Plain(AllyOnly, new TargetSpec(TargetShape.Single, 6, 1, 0, false, TargetWho.AllyOrSelf)),
        Plain(AllyPair, new TargetSpec(TargetShape.Single, 6, 2, 0, false, TargetWho.AllyOrSelf)),
        Plain(Shove, new TargetSpec(TargetShape.Single, 6, 1, 0, false)) with
        {
            Resolve = new SkillResolve(Skill.Athletics, Defence.Fortitude, SkillScope.Target, false, true),
        },
        SelfAbility(Hide, new AbilityCost(CostKind.Action)) with
        {
            Resolve = new SkillResolve(Skill.Stealth, Defence.PassivePerception, SkillScope.Hide, false, false),
        },
        SelfAbility(Search, new AbilityCost(CostKind.Action)) with
        {
            Resolve = new SkillResolve(Skill.Perception, Defence.PassiveStealth, SkillScope.Search, false, false),
        },
        SelfAbility(Sprint, new AbilityCost(CostKind.Action)) with { Hook = ActionHook.Dash, CombatOnly = true },
        Plain(Cheer, new TargetSpec(TargetShape.Single, 6, 1, 0, false, TargetWho.AllyOrSelf)) with { Hook = ActionHook.Rally, CombatOnly = true },
    ];

    // The repository content (for Stunned and Dodging), the ability fixtures and this file's abilities.
    private static readonly RulesContext Rules = RulesContext.Create(
        Catalogue.Content,
        pools: AbilityFixtures.PoolTable,
        abilities: [.. AbilityFixtures.Definitions, .. AbilityFixtures.Wards, .. Mine]);

    private static readonly ImmutableArray<string> Held =
        [.. AbilityFixtures.AllIds.Concat(Mine.Select(d => d.Id)).OrderBy(id => id, StringComparer.Ordinal)];

    private static readonly GridMap Open = GridMap.Parse(
        ".........", ".........", ".........", ".........", ".........");

    private static AbilityDefinition SelfAbility(string id, AbilityCost cost) =>
        new(AbilityFixtures.File, id, AbilityKind.AtWill, cost, null, SelfSpec, null, [], [], null);

    private static AbilityDefinition Plain(string id, TargetSpec target) =>
        new(AbilityFixtures.File, id, AbilityKind.AtWill, new AbilityCost(CostKind.Bonus), null, target, null, [], [], null);

    // The hero (2,2) with party unit 2 (3,2) and foe 3 (2,3) beside it; the hero's turn of round 1.
    private static GameState Fight() =>
        AbilityFixtures.InCombat(
            GameState.Create(
                Open,
                [
                    AbilityFixtures.Party(1, 2, 2) with { Abilities = Held },
                    AbilityFixtures.Party(2, 3, 2) with { Abilities = Held },
                    AbilityFixtures.Foe(3, 2, 3) with { Abilities = Held },
                ],
                7,
                hero: Hero),
            1, 2, 3);

    // Out of combat: the hero, party unit 2 beside it, and foe 4 (5,2) in range.
    private static GameState Calm() =>
        GameState.Create(
            Open,
            [
                AbilityFixtures.Party(1, 2, 2) with { Abilities = Held },
                AbilityFixtures.Party(2, 3, 2) with { Abilities = Held },
                AbilityFixtures.Foe(4, 5, 2) with { Abilities = Held },
            ],
            7,
            hero: Hero);

    // The hero's use suspended on its own save ward against itself, built by hand: loading checks the structure only.
    private static GameState Asked(AbilityTarget target)
    {
        var s = Fight();
        var decision = new PendingDecision(new DecisionId(1), Hero, DecisionKind.Reaction, [0, 1], new GridPos(2, 2));
        var frame = new AbilityFrame(
            Hero, Guard, target, [Hero], 0, ReactionTrigger.OwnSave, new ContestSetup(2, 12, RollMode.Normal),
            new D20Roll(RollMode.Normal, 10, null), AbilityFixtures.Ward, 12, [], false);
        return s with { Pending = decision, NextDecisionId = 2, Resolution = frame };
    }

    private static StepResult Apply(GameState s, Command c) => Engine.Apply(s, c, Rules);

    private static void AssertRefused(GameState s, Command c, CommandError e)
    {
        var r = Apply(s, c);
        Assert.Equal(e, r.Error);
        Assert.Empty(r.Events);
        Assert.Same(s, r.State);
        Assert.Equal(s.Tick, r.State.Tick);
        Assert.Equal(s.Rng.Combat.Counter, r.State.Rng.Combat.Counter);
    }

    private static string Single(string target, string extra = "") =>
        $$"""{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "single", "range": 1{{target}}}{{extra}}}""";

    private static string Self(string resolve, string extra = "") =>
        $$"""{"id": "test.a", "kind": "atWill", "cost": "action", "target": {"shape": "self"}, "resolve": {{resolve}}{{extra}}}""";

    private static byte[] Bytes(string record) => Canonical.CanonicalWriter.Serialize(LoadOne(record));

    private static AbilityDefinition LoadOne(string record) => Load(Abilities(record)).Find<AbilityDefinition>("test.a")!;

    private static ContentFile Abilities(params string[] records) =>
        new(AbilitiesFile, "{\"abilities\": [" + string.Join(", ", records) + "]}");

    private static ContentSet Load(params ContentFile[] files) =>
        ContentLoader.Load(files, [new AbilitiesKind(), new EffectsKind()]);

    private static ContentLoadException LoadFails(params ContentFile[] files) =>
        Assert.Throws<ContentLoadException>(() => Load(files));
}
