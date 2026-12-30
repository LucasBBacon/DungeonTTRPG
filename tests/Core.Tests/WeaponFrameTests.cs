using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16b-2 Task 15 (WA-13; plan calls 7, 17 and 21; owner answer 5): a weapon attack whose attack-roll window reaches an
/// "ask me" ward suspends on a <see cref="DecisionKind.Reaction"/> decision, its frame carrying the attack's mode, the
/// held weapon instance, the roll ability and the aim bit; the frame saves, loads and reaches the digest; and the answer
/// resumes the attack through <see cref="WeaponAttack.Plan"/> pinned to the frame's ability. The hero (1) attacks its
/// party ally (2), who holds the shield ward; a tough foe (3) stands far off so the fight goes on.
/// </summary>
public class WeaponFrameTests
{
    private static readonly UnitId H = new(1);
    private static readonly UnitId A = new(2);
    private static readonly UnitId F = new(3);

    private const string Longsword = "item.weapon.longsword";
    private const string Rapier = "item.weapon.rapier";
    private const string Crossbow = "item.weapon.light_crossbow";
    private const string Warhammer = "item.weapon.warhammer";

    private static readonly RulesContext R = RulesWith([AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null)]);

    private static readonly GridMap Open = GridMap.Parse(
        "........",
        "........",
        "........");

    // The hero at (0,0) armed with `weapon` in the main hand and `off` in the off hand (holding `effect` when given), the
    // ally at (1,0) holding the shield ward (asking when `ask`, else on its record's policy, always) and exposed, the foe
    // at (7,2); in a fight, the hero's turn.
    private static GameState Scene(
        RulesContext rules, ulong seed, string? weapon, Unit? hero = null, bool ask = true, string? effect = null,
        string? off = null)
    {
        var plain = Hero(2, 1, 0);
        var ally = plain with
        {
            Abilities = [.. plain.Abilities.Append(AbilityFixtures.ShieldWard).Order(StringComparer.Ordinal)],
            Reactions = ask ? [new ReactionSetting(AbilityFixtures.ShieldWard, ReactionMode.AskMe)] : [],
        };
        var s = GameState.Create(Open, [hero ?? Hero(1, 0, 0, str: 2), ally, ToughFoe(3, 7, 2)], seed);
        s = Give(Arm(rules, s, H, weapon, off), A, AbilityFixtures.Exposed);
        if (effect is not null)
        {
            s = Give(s, H, effect);
        }

        return InFight(s, H, A, F);
    }

    private static int MainInstance(GameState s) => Inventory.At(s, new WeaponSetSlot(H, WeaponSetId.A, Hand.Main))!.Id;

    private static int OffInstance(GameState s) => Inventory.At(s, new WeaponSetSlot(H, WeaponSetId.A, Hand.Off))!.Id;

    private static StepResult Ok(RulesContext rules, GameState s, Command command)
    {
        var r = Engine.Apply(s, command, rules);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static AnswerDecisionCommand Answer(GameState s, bool take) =>
        new(s.Pending!.Id, take ? Resolution.Take : Resolution.Decline);

    // The hero's attack on the ally, suspended on the ward ask.
    private static StepResult Asked(RulesContext rules, GameState s, AttackMode? mode = null)
    {
        var r = Ok(rules, s, Command(H, A, mode));
        Assert.NotNull(r.State.Resolution);
        return r;
    }

    // The attack and its answer, judged on the answer.
    private static StepResult Answered(RulesContext rules, GameState s, bool take)
    {
        var asked = Asked(rules, s).State;
        return Engine.Apply(asked, Answer(asked, take), rules);
    }

    // --- Suspension ---

    [Fact]
    public void A_weapon_attack_suspends_on_a_ward_ask()
    {
        var s = Scene(R, 7, Longsword);
        var r = Asked(R, s);

        var types = Types(r);
        Assert.Equal([typeof(AttackDeclared), typeof(DecisionRequested)], types[^2..]);
        Assert.DoesNotContain(r.Events, e => e is AttackRolled);
        var frame = r.State.Resolution!;
        Assert.Equal(AttackMode.Melee, frame.Mode);
        Assert.Equal(MainInstance(s), frame.Weapon);
        Assert.Equal(Ability.Strength, frame.AttackAbility);
        Assert.False(frame.Aim);
        Assert.Equal(ReactionTrigger.AttackRoll, frame.Window);
        Assert.Equal(AbilityFixtures.ShieldWard, frame.Candidate);
        Assert.Equal(A, r.State.Pending!.Unit);
    }

    [Fact]
    public void An_unarmed_frame_holds_no_weapon()
    {
        var r = Asked(R, Scene(R, 7, Longsword), AttackMode.Unarmed);
        var frame = r.State.Resolution!;
        Assert.Equal(AttackMode.Unarmed, frame.Mode);
        Assert.Null(frame.Weapon);
        Assert.Equal(Ability.Strength, frame.AttackAbility);
        string json = Snapshot.Save(r.State);
        Assert.Contains("\"attackMode\":\"unarmed\",\"weapon\":null,\"attackAbility\":\"Strength\",\"aim\":false,\"declineVerb\":false,\"secondary\":null,\"primaryExploit\":0,\"taken\":null,\"payer\":null}", json);
        Assert.Equal(json, Snapshot.Save(Snapshot.Load(json)));

        var done = Ok(R, r.State, Answer(r.State, take: false));
        Assert.Equal(AttackKind.Unarmed, r.Events.OfType<AttackDeclared>().Single().AttackMode);
        Assert.Equal(typeof(AbilityResolved), Types(done)[^1]);
    }

    [Fact]
    public void An_always_ward_fires_during_a_weapon_attack()
    {
        // The Task 13 review gap: a ward that fires by itself raises ReactionTaken between the declaration and the roll.
        var s = Scene(R, 7, Longsword, ask: false);
        var r = Ok(R, s, Command(H, A));

        Assert.Null(r.State.Resolution);
        Assert.Null(r.State.Pending);
        var types = Types(r);
        int declared = Array.IndexOf(types, typeof(AttackDeclared));
        int taken = Array.IndexOf(types, typeof(ReactionTaken));
        int rolled = Array.IndexOf(types, typeof(AttackRolled));
        Assert.True(declared >= 0 && declared < taken && taken < rolled, string.Join(", ", types.Select(t => t.Name)));
        Assert.Equal(new ReactionTaken(A, AbilityFixtures.ShieldWard), r.Events.OfType<ReactionTaken>().Single());
        Assert.True(r.State.FindUnit(A)!.Budget.ReactionUsed);
        Assert.Equal(typeof(AbilityResolved), types[^1]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Take_and_decline_both_finish_the_attack(bool take)
    {
        GameState Make(ulong seed) => Scene(R, seed, Longsword);
        var s = Make(SeedWhere(Make, x => Answered(R, x, take), PlainHit));
        var asked = Asked(R, s).State;
        var r = Ok(R, asked, Answer(asked, take));

        Assert.Null(r.State.Resolution);
        Assert.Null(r.State.Pending);
        Assert.Equal(take, r.Events.Any(e => e is ReactionTaken));
        Assert.Equal(take, r.State.FindUnit(A)!.Budget.ReactionUsed);
        Assert.DoesNotContain(r.Events, e => e is AttackDeclared);
        var types = Types(r);
        int rolled = Array.IndexOf(types, typeof(AttackRolled));
        int damage = Array.IndexOf(types, typeof(DamageRolled));
        Assert.True(rolled >= 0 && rolled < damage, string.Join(", ", types.Select(t => t.Name)));
        Assert.Equal(typeof(AbilityResolved), types[^1]);

        // The roll meets the frame's setup, with the taken ward's +2 on its target.
        Assert.Equal(asked.Resolution!.Setup.Target + (take ? 2 : 0), Rolled(r).Target);
    }

    [Fact]
    public void A_resumed_miss_lands_nothing()
    {
        GameState Make(ulong seed) => Scene(R, seed, Longsword);
        var s = Make(SeedWhere(Make, x => Answered(R, x, take: false), Missed));
        var asked = Asked(R, s).State;
        var r = Ok(R, asked, Answer(asked, take: false));
        Assert.DoesNotContain(r.Events, e => e is DamageRolled);
        Assert.Equal(typeof(AbilityResolved), Types(r)[^1]);
    }

    [Fact]
    public void The_resume_plans_what_the_preview_showed()
    {
        // A rapier at Dex +3 with keen: Dexterity at advantage takes Exploit. Continue re-plans on the post-window state,
        // and the ward changes no fold input, so the resumed hit builds what the preview showed.
        GameState Make(ulong seed) => Scene(R, seed, Rapier, Hero(1, 0, 0, dex: 3), effect: KeenId);
        var s = Make(SeedWhere(Make, x => Answered(R, x, take: false), PlainHit));
        var preview = AbilityUse.Preview(R, s, H, Attack, new UnitsTarget([A]), null);
        Assert.Equal(CommandError.None, preview.Error);
        var target = Assert.Single(preview.Targets);
        Assert.True(target.Attack!.ExploitDice > 0);

        var asked = Asked(R, s).State;
        Assert.Equal(Ability.Dexterity, asked.Resolution!.AttackAbility);
        var r = Ok(R, asked, Answer(asked, take: false));
        Assert.True(PlainHit(r));
        Assert.Equal(target.Attack.ExploitDice, r.Events.OfType<ExploitApplied>().Single().Dice);
        Assert.Equal(
            target.Parts.ToArray(),
            r.Events.OfType<DamageRolled>().Single().Roll.Parts.Select(p => p.Part).ToArray());
    }

    [Fact]
    public void A_crossbow_shot_at_two_attacks_per_action_resumes()
    {
        // Task 14's concern: the resume re-derives the source on a budget that already holds the shot's own crossbow.
        var rules = R.WithAttacksPerAction(2);
        var s = Scene(rules, 7, Crossbow, Hero(1, 0, 0, dex: 2));
        var asked = Asked(rules, s).State;
        Assert.Equal(MainInstance(s), asked.Resolution!.Weapon);
        Assert.Equal(MainInstance(s), asked.FindUnit(H)!.Budget.ActionWeapon);

        foreach (bool take in new[] { false, true })
        {
            var r = Ok(rules, asked, Answer(asked, take));
            Assert.Single(r.Events.OfType<AttackRolled>());
            Assert.Equal(typeof(AbilityResolved), Types(r)[^1]);
            var budget = r.State.FindUnit(H)!.Budget;
            Assert.Equal((1, 2), (budget.AttacksUsed, budget.AttacksAllowed));
            Assert.Equal(MainInstance(s), budget.ActionWeapon);
            AssertRefused(rules, r.State, Command(H, A), CommandError.LoadingSpent);
        }
    }

    // --- Save and load (WA-13) ---

    [Fact]
    public void Save_and_load_across_a_suspended_weapon_attack()
    {
        var start = Scene(R, 7, Longsword);
        var use = Command(H, A);
        var first = Ok(R, start, use);
        var asked = first.State;

        var json = Snapshot.Save(asked);
        Assert.Contains($"\"attackMode\":\"melee\",\"weapon\":{MainInstance(start)},\"attackAbility\":\"Strength\",\"aim\":false,\"declineVerb\":false,\"secondary\":null,\"primaryExploit\":0,\"taken\":null,\"payer\":null}}", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(asked), StateDigest.Of(loaded));

        foreach (bool take in new[] { false, true })
        {
            var answer = Answer(asked, take);
            var fromOriginal = Ok(R, asked, answer);
            var fromLoaded = Ok(R, loaded, answer);
            Assert.Equal(StateDigest.Of(fromOriginal.State), StateDigest.Of(fromLoaded.State));
            Assert.Equal(fromOriginal.Events.Select(Describe), fromLoaded.Events.Select(Describe));
            Assert.Single(first.Events.Concat(fromOriginal.Events).OfType<AttackDeclared>());

            var log = new CommandLog(start.RunSeed, [use, answer]);
            var reloaded = CommandLog.Load(log.Save());
            Assert.Equal(StateDigest.Of(fromOriginal.State), StateDigest.Of(Replay.Run(start, reloaded.Commands, R)));
        }
    }

    // M1-17d-2 (AR 10.2): a suspended shield bash saves its mode by name and the shield's instance as its weapon, and
    // resumes from either answer as the original does.
    [Fact]
    public void Save_and_load_across_a_suspended_bash()
    {
        var start = Scene(R, 7, null, off: ItemFixtures.Shield);
        var use = Command(H, A, AttackMode.Bash);
        var first = Ok(R, start, use);
        var asked = first.State;

        var json = Snapshot.Save(asked);
        Assert.Contains($"\"attackMode\":\"bash\",\"weapon\":{OffInstance(start)},\"attackAbility\":\"Strength\",\"aim\":false,\"declineVerb\":false,\"secondary\":null,\"primaryExploit\":0,\"taken\":null,\"payer\":null}}", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(asked), StateDigest.Of(loaded));

        foreach (bool take in new[] { false, true })
        {
            var answer = Answer(asked, take);
            var fromOriginal = Ok(R, asked, answer);
            var fromLoaded = Ok(R, loaded, answer);
            Assert.Equal(StateDigest.Of(fromOriginal.State), StateDigest.Of(fromLoaded.State));
            Assert.Equal(fromOriginal.Events.Select(Describe), fromLoaded.Events.Select(Describe));
            Assert.Single(first.Events.Concat(fromOriginal.Events).OfType<AttackDeclared>());

            var log = new CommandLog(start.RunSeed, [use, answer]);
            var reloaded = CommandLog.Load(log.Save());
            Assert.Equal(StateDigest.Of(fromOriginal.State), StateDigest.Of(Replay.Run(start, reloaded.Commands, R)));
        }
    }

    // M1-16c-2 Task 4 (lead's call 6; Review Focus 2): a declined warhammer attack (Push, optional) suspended on the
    // ward saves its opt-out, and the resume rebuilds it from the frame: the step-7 frame the resumed hit builds carries
    // it on, and the replanned verb stays dropped.
    [Fact]
    public void A_declined_attack_suspends_with_its_opt_out()
    {
        var rules = RulesWith([OnHitFixture, AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null)]);
        var plain = Hero(1, 0, 0, str: 2);
        var hero = plain with { Abilities = [.. plain.Abilities.Append(OnHitId).Order(StringComparer.Ordinal)] };
        var declined = Command(H, A) with { DeclineVerb = true };
        GameState Make(ulong seed) => Scene(rules, seed, Warhammer, hero);
        StepResult Resumed(GameState x)
        {
            var asked = Engine.Apply(x, declined, rules);
            return asked.State.Pending is { Kind: DecisionKind.Reaction } ? Engine.Apply(asked.State, Answer(asked.State, take: false), rules) : asked;
        }

        var s = Make(SeedWhere(Make, Resumed, r => PlainHit(r) && r.State.Pending is { Kind: DecisionKind.OnHit }));
        var first = Ok(rules, s, declined);
        var frame = first.State.Resolution!;
        Assert.Equal(DecisionKind.Reaction, first.State.Pending!.Kind);
        Assert.True(frame.DeclineVerb);
        Assert.Equal("verb.push", WeaponAttack.Plan(rules, s, H, rules.Ability(Attack), AttackMode.Melee, A).Verb?.Id);

        string json = Snapshot.Save(first.State);
        Assert.Contains("\"aim\":false,\"declineVerb\":true,\"secondary\":null,\"primaryExploit\":0,\"taken\":null,\"payer\":null}", json);
        var loaded = Snapshot.Load(json);
        Assert.True(loaded.Resolution!.DeclineVerb);

        // The resume's InFlight holds the opt-out: the on-hit frame it builds carries it, and Replan drops the verb.
        var second = Ok(rules, loaded, Answer(loaded, take: false));
        Assert.Equal(DecisionKind.OnHit, second.State.Pending!.Kind);
        Assert.True(second.State.Resolution!.DeclineVerb);
        Assert.Null(WeaponAttack.Plan(rules, second.State, H, rules.Ability(Attack), AttackMode.Melee, A, declineVerb: second.State.Resolution.DeclineVerb).Verb);
        Assert.Equal(StateDigest.Of(Ok(rules, first.State, Answer(first.State, take: false)).State), StateDigest.Of(second.State));

        var done = Ok(rules, second.State, Answer(second.State, take: false));
        Assert.Null(done.State.Resolution);
        Assert.Equal(typeof(AbilityResolved), Types(done)[^1]);
    }

    // M1-16d-1 Task 9 (critique B5; Review Focus 3): an ask-me Parry suspends after AttackDeclared, a non-rule event, so the
    // frame's Held holds none and the held set, its DTO and the digest are unchanged. The foe F, unarmed, strikes the
    // longsword hero H on F's turn.
    [Fact]
    public void A_suspended_Parry_frames_Held_holds_no_AttackDeclared()
    {
        var plain = Hero(1, 0, 0);
        var hero = plain with { Reactions = [new ReactionSetting(VerbIds.Parry, ReactionMode.AskMe)] };
        var foe = ToughFoe(3, 1, 0) with { Abilities = [Attack] };
        var s = GameState.Create(Open, [hero, Hero(2, 7, 2), foe], 7);
        s = InFight(Arm(R, s, H, Longsword), F, H, A);

        var r = Ok(R, s, new UseAbilityCommand(F, Attack, new UnitsTarget([H]), AttackMode.Unarmed));
        var frame = r.State.Resolution!;
        Assert.Equal(VerbIds.Parry, frame.Candidate);
        Assert.Contains(r.Events, e => e is AttackDeclared);
        Assert.Equal(typeof(DecisionRequested), Types(r)[^1]);
        Assert.DoesNotContain(frame.Held, e => e is AttackDeclared);
        Assert.True(Engine.Dispatchable(R, [r.Events.OfType<AttackDeclared>().Single()]).IsEmpty);

        string json = Snapshot.Save(r.State);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(r.State), StateDigest.Of(loaded));
        Assert.Equal(frame.Held.Select(e => e.ToString()), loaded.Resolution!.Held.Select(e => e.ToString()));
        Assert.DoesNotContain(loaded.Resolution.Held, e => e is AttackDeclared);
    }

    // An event as text, a damage roll's parts written out (the record compares its arrays by reference).
    private static string Describe(GameEvent e) => e is DamageRolled d
        ? $"DamageRolled {d.Target} {d.Roll.Crit} " + string.Join("; ", d.Roll.Parts.Select(p => $"{p.Part} [{string.Join(",", p.Faces)}] {p.Raw}"))
        : e.ToString();

    // --- The digest ---

    public static TheoryData<string> Fields => new() { "Mode", "Weapon", "AttackAbility", "Aim", "Window", "DeclineVerb", "Secondary", "PrimaryExploit", "Taken", "Payer" };

    [Theory]
    [MemberData(nameof(Fields))]
    public void Each_frame_field_reaches_the_digest(string field)
    {
        var asked = Asked(R, Scene(R, 7, Longsword)).State;
        var frame = asked.Resolution!;
        var changed = field switch
        {
            "Mode" => frame with { Mode = AttackMode.Improvised },
            "Weapon" => frame with { Weapon = frame.Weapon + 1 },
            "AttackAbility" => frame with { AttackAbility = Ability.Dexterity },
            "Aim" => frame with { Aim = true },
            "Window" => frame with { Window = null },
            "DeclineVerb" => frame with { DeclineVerb = true },
            "Secondary" => frame with { Secondary = F },
            "PrimaryExploit" => frame with { PrimaryExploit = 1 },
            "Taken" => frame with { Taken = "test.charge" },
            "Payer" => frame with { Payer = ChargePayer.Paid },
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };
        Assert.NotEqual(StateDigest.Of(asked), StateDigest.Of(asked with { Resolution = changed }));
    }

    [Fact]
    public void The_mode_reaches_the_digest_of_any_frame()
    {
        // The frame record always has its 29 fields, so a frame differing only in Mode (null against melee) digests apart.
        var asked = RecordAsked();
        Assert.Null(asked.Resolution!.Mode);
        var melee = asked with { Resolution = asked.Resolution with { Mode = AttackMode.Melee } };
        Assert.NotEqual(StateDigest.Of(asked), StateDigest.Of(melee));
    }

    // The fixture foe's record strike on the hero, who asks on its shield ward.
    private static GameState RecordAsked()
    {
        var hero = AbilityFixtures.Party(1, 1, 1) with
        {
            Abilities = [.. AbilityFixtures.AllIds.Append(AbilityFixtures.ShieldWard).Order(StringComparer.Ordinal)],
            Reactions = [new ReactionSetting(AbilityFixtures.ShieldWard, ReactionMode.AskMe)],
        };
        var s = AbilityFixtures.InCombat(
            GameState.Create(GridMap.Parse("....", "....", "...."), [hero, AbilityFixtures.Foe(2, 2, 1)], 7, hero: new UnitId(1)), 2, 1);
        var r = Engine.Apply(s, new UseAbilityCommand(new UnitId(2), AbilityFixtures.Strike, new UnitsTarget([new UnitId(1)])), AbilityFixtures.Rules);
        Assert.True(r.Ok, r.Error.ToString());
        Assert.NotNull(r.State.Resolution);
        return r.State;
    }

    // --- Format errors ---

    public static TheoryData<bool, string, string> BadFrames => new()
    {
        { true, "\"attackAbility\":\"Strength\"", "\"attackAbility\":null" },
        { true, "\"aim\":false,", "\"aim\":null," },
        { true, "\"weapon\":{W},", "\"weapon\":0," },
        { true, "\"attackAbility\":\"Strength\"", "\"attackAbility\":\"Presence\"" },
        { true, "\"attackAbility\":\"Strength\"", "\"attackAbility\":\"strength\"" },
        { true, "\"attackMode\":\"melee\"", "\"attackMode\":\"Melee\"" },
        { false, "\"weapon\":null,", "\"weapon\":3," },
        { false, "\"attackAbility\":null", "\"attackAbility\":\"Strength\"" },
        { false, "\"aim\":false,", "\"aim\":true," },
        { false, ",\"aim\":false,", "," },
        { true, "\"declineVerb\":false", "\"declineVerb\":null" },
        { false, "\"declineVerb\":false", "\"declineVerb\":true" },
        { false, "\"primaryExploit\":0", "\"primaryExploit\":1" },
        { true, "\"secondary\":null", "\"secondary\":1" },
        { true, "\"secondary\":null", "\"secondary\":2" },
        { true, "\"primaryExploit\":0", "\"primaryExploit\":-1" },
        { true, "\"primaryExploit\":0", "\"primaryExploit\":1" },
    };

    [Theory]
    [MemberData(nameof(BadFrames))]
    public void Bad_weapon_frames_are_format_errors(bool weapon, string find, string replace)
    {
        var asked = weapon ? Asked(R, Scene(R, 7, Longsword)).State : RecordAsked();
        string json = Snapshot.Save(asked);
        find = find.Replace("{W}", weapon ? MainInstance(asked).ToString(System.Globalization.CultureInfo.InvariantCulture) : "", StringComparison.Ordinal);
        Assert.Contains(find, json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(find, replace, StringComparison.Ordinal)));
    }

    [Fact]
    public void A_secondary_on_an_on_hit_frame_must_be_in_the_state()
    {
        // M1-20d: an on-hit frame may name the unit a Cleave hit (CleaveChoiceTests has the other refusals).
        string json = Snapshot.Save(OnHitFrameTests.OnHitPending());
        Assert.Equal(json, Snapshot.Save(Snapshot.Load(json)));
        Assert.Contains("\"secondary\":null", json);
        var ex = Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace("\"secondary\":null", "\"secondary\":3", StringComparison.Ordinal)));
        Assert.Contains("the secondary target 3 is not in the state", ex.Message);
    }

    [Fact]
    public void A_weapon_frame_round_trips_its_new_fields()
    {
        // A Cleave follow-up's shape: F is the fallen primary, the asked ally A is the second target and the reactor, on
        // its square as the decision already names it.
        var asked = Asked(R, Scene(R, 7, Longsword)).State;
        var s = asked with
        {
            Resolution = asked.Resolution! with { Locked = [F], Index = 0, Secondary = A, DeclineVerb = true, PrimaryExploit = 1 },
        };
        string json = Snapshot.Save(s);
        Assert.Contains("\"aim\":false,\"declineVerb\":true,\"secondary\":2,\"primaryExploit\":1,\"taken\":null,\"payer\":null}", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal((true, A, 1), (loaded.Resolution!.DeclineVerb, loaded.Resolution.Secondary, loaded.Resolution.PrimaryExploit));
    }

    [Fact]
    public void A_record_frame_saves_null_weapon_fields()
    {
        string json = Snapshot.Save(RecordAsked());
        Assert.Contains("\"self\":null,\"attackMode\":null,\"weapon\":null,\"attackAbility\":null,\"aim\":false,\"declineVerb\":false,\"secondary\":null,\"primaryExploit\":0,\"taken\":null,\"payer\":null}", json);
        Assert.Equal(json, Snapshot.Save(Snapshot.Load(json)));
    }

    // --- The resume guards (plan call 21) ---

    [Fact]
    public void A_resume_with_a_swapped_weapon_throws()
    {
        var asked = Asked(R, Scene(R, 7, Longsword)).State;
        string json = Snapshot.Save(asked);
        string find = $"\"weapon\":{MainInstance(asked)},";
        Assert.Contains(find, json);
        var swapped = Snapshot.Load(json.Replace(find, $"\"weapon\":{MainInstance(asked) + 40},", StringComparison.Ordinal));

        Assert.Throws<InvalidOperationException>(() => Engine.Apply(swapped, Answer(swapped, take: false), R));
        Assert.Throws<InvalidOperationException>(() => Engine.Apply(swapped, Answer(swapped, take: true), R));
    }

    private const string ModeGuard = "holds an attack mode exactly when it is a weapon attack";

    [Fact]
    public void A_record_frame_with_a_mode_throws_when_answered()
    {
        // M3 case (a): the load check cannot tell a weapon ability (no rules), so the frame loads; Continue refuses it.
        var asked = RecordAsked();
        var edited = asked with { Resolution = asked.Resolution! with { Mode = AttackMode.Melee, AttackAbility = Ability.Strength } };
        var loaded = Snapshot.Load(Snapshot.Save(edited));
        Assert.Equal(AttackMode.Melee, loaded.Resolution!.Mode);
        Assert.Contains(ModeGuard, Assert.Throws<InvalidOperationException>(() => Engine.Apply(loaded, Answer(loaded, take: false), AbilityFixtures.Rules)).Message);
    }

    [Fact]
    public void A_weapon_frame_without_a_mode_throws_when_answered()
    {
        // M3 case (b): an act.attack frame with no mode, weapon or roll ability loads, and Continue refuses it.
        var asked = Asked(R, Scene(R, 7, Longsword)).State;
        var edited = asked with { Resolution = asked.Resolution! with { Mode = null, Weapon = null, AttackAbility = null } };
        var loaded = Snapshot.Load(Snapshot.Save(edited));
        Assert.Null(loaded.Resolution!.Mode);
        Assert.Contains(ModeGuard, Assert.Throws<InvalidOperationException>(() => Engine.Apply(loaded, Answer(loaded, take: false), R)).Message);
        Assert.Contains(ModeGuard, Assert.Throws<InvalidOperationException>(() => Engine.Apply(loaded, Answer(loaded, take: true), R)).Message);
    }

    [Fact]
    public void A_resume_whose_roll_mode_differs_from_the_plan_throws()
    {
        // The plan folds Normal; a frame holding an advantage roll (and setup) does not match it.
        var asked = Asked(R, Scene(R, 7, Longsword)).State;
        var frame = asked.Resolution!;
        Assert.Equal(RollMode.Normal, frame.Roll.Mode);
        var edited = asked with
        {
            Resolution = frame with
            {
                Roll = new D20Roll(RollMode.Advantage, frame.Roll.First, frame.Roll.First),
                Setup = frame.Setup with { Mode = RollMode.Advantage },
            },
        };
        Assert.Throws<InvalidOperationException>(() => Engine.Apply(edited, Answer(edited, take: false), R));
    }

    // M1-17e lead's call 9 (the synthesis's L10 with critic S5; Review Focus 5): the resumed plan must meet the target
    // and bonus the frame recorded, on both answers; a frame whose setup was edited is refused, not resolved.
    [Theory]
    [InlineData("target")]
    [InlineData("bonus")]
    public void A_resume_whose_setup_differs_from_the_plan_throws(string field)
    {
        var asked = Asked(R, Scene(R, 7, Longsword)).State;
        var frame = asked.Resolution!;
        var setup = field == "target"
            ? frame.Setup with { Target = checked(frame.Setup.Target + 1) }
            : frame.Setup with { Bonus = checked(frame.Setup.Bonus + 1) };
        var loaded = Snapshot.Load(Snapshot.Save(asked with { Resolution = frame with { Setup = setup } }));
        Assert.Equal(setup, loaded.Resolution!.Setup);

        foreach (bool take in new[] { false, true })
        {
            var e = Assert.Throws<InvalidOperationException>(() => Engine.Apply(loaded, Answer(loaded, take), R));
            Assert.Contains("its plan now meets", e.Message, StringComparison.Ordinal);
        }
    }

    // M1-17e lead's call 9 (Review Focus 5; closes 17b call 16's and 17d-2's bash carry): a suspended bash whose shield
    // is gone (the hero now on its empty set B) is refused on both answers: Ready finds no weapon, so FrameOf throws
    // before Bashed is reached. Pin: passes at HEAD; control: Save_and_load_across_a_suspended_bash (unswapped, both
    // answers resume).
    [Fact]
    public void A_suspended_bash_whose_shield_is_gone_throws()
    {
        var asked = Ok(R, Scene(R, 7, null, off: ItemFixtures.Shield), Command(H, A, AttackMode.Bash)).State;
        Assert.NotNull(asked.Resolution);
        var hero = asked.FindUnit(H)!;
        var swapped = asked with { Units = asked.Units.SetItem(asked.Units.IndexOf(hero), hero with { ActiveSet = WeaponSetId.B }) };

        foreach (bool take in new[] { false, true })
        {
            var e = Assert.Throws<InvalidOperationException>(() => Engine.Apply(swapped, Answer(swapped, take), R));
            Assert.Contains("has no source (NoWeapon)", e.Message, StringComparison.Ordinal);
        }
    }
}
