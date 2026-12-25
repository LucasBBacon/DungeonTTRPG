using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Empower's Pry and Nick lines (M1-20e Task 6; VG 6.6), each a mark on the wielder that lasts for its turn
/// (<see cref="EmpowerMark"/>). Pry: the wielder's other attacks on the target this turn have Pry too, whatever they are made
/// with. Nick: the off-hand Nick throw has no disadvantage beside a hostile.
/// </summary>
public class EmpowerMarkLineTests
{
    private const string Flail = "item.weapon.flail";
    private const string Spear = "item.weapon.spear";
    private const string Mace = "item.weapon.mace";
    private const string Dagger = "item.weapon.dagger";
    private const string Handaxe = "item.weapon.handaxe";
    private const string Rapier = "item.weapon.rapier";
    private const string Shield = ItemFixtures.Shield;
    private const string PairedDagger = SignatureFixtures.PairedDagger;

    // The attack of act.attack as an ability of its own, at the cost of an action: it is no Attack action, so it unlocks no
    // off-hand attack.
    private static readonly AbilityDefinition Lone =
        ItemFixtures.Repository().All<AbilityDefinition>().Single(a => a.Id == "act.attack") with
        {
            Id = "test.strike", Cost = new AbilityCost(CostKind.Action),
        };

    // The Techniques' content with a dagger that has Paired Throw, and three Attack actions' worth of attacks.
    private static readonly RulesContext R = RulesContext.Create(
        ItemFixtures.RepositoryWith([EffectsEdit([]), .. PropertyFixtures.Notable(PairedDagger, Dagger, "common", PropertyRules.PairedThrowId)]),
        abilities: [AbilityFixtures.Opportunity(), Lone],
        items: ItemFixtures.All).WithAttacksPerAction(3);

    // The hero at (1,1) with `main` and `off`, and `second` in its other set; the foe at (2,1) and `others`, every foe exposed
    // and, unless `bare`, holding a shield.
    private static GameState Scene(
        ulong seed, string main, string? off = null, string? second = null, bool bare = false, Unit? hero = null, Unit? foe = null, params Unit[] others)
    {
        Unit[] units = [hero ?? Vanguard(Empower), foe ?? ToughFoe(2, 2, 1), .. others];
        var s = Arm(R, GameState.Create(ClassFixtures.Field, [.. units], seed, hero: H), H, main, off);
        s = second is null ? s : Arm(R, s, H, second, set: WeaponSetId.B);
        foreach (var unit in units.Where(u => u.Faction == Faction.Enemy))
        {
            s = Give(bare ? s : ItemFixtures.Seed(R, s, (Shield, new WeaponSetSlot(unit.Id, WeaponSetId.A, Hand.Off), 1)).State, unit.Id, AbilityFixtures.Exposed);
        }

        return InFight(s, [.. units.Select(u => u.Id)]);
    }

    private static StepResult Strike(GameState s, UnitId? target = null) => Use(R, s, H, target ?? F);

    private static bool First(StepResult r) => r.Ok && r.Events.OfType<AttackRolled>().First().Result is { Hit: true, Crit: false };

    private static StepResult Hit(Func<ulong, GameState> make) => Strike(make(SeedWhere(make, s => Strike(s), First)));

    // The state after a hit on the foe with `main` that takes Empower.
    private static GameState Marked(Func<ulong, GameState> make)
    {
        var asked = Hit(make);
        Assert.Equal(Empower, asked.State.Resolution?.Candidate);
        return Landed(R, asked, Empower).State;
    }

    private static GameState Ok(GameState s, Command c)
    {
        var r = Engine.Apply(s, c, R);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    private static AttackPlan Plan(GameState s, UnitId target, AttackMode mode = AttackMode.Melee, AttackRole? role = null) =>
        WeaponAttack.Plan(R, s, H, R.Ability("act.attack"), mode, target, role: role);

    private static int Lost(GameState s, UnitId target, AttackPlan plan) =>
        checked((int)(Armour.VisibleAC(R, s, target) - plan.Setup.Target));

    [Fact]
    public void Empower_on_a_flail_writes_the_Pry_mark()
    {
        var asked = Hit(seed => Scene(seed, Flail));
        var r = Landed(R, asked, Empower);

        Assert.Equal([new EmpowerMark(VerbIds.Pry, F, r.State.TurnId)], r.State.FindUnit(H)!.EmpowerMarks.ToArray());
        Assert.Equal([new EmpowerApplied(H, F, VerbIds.Pry)], r.Events.OfType<EmpowerApplied>());
        Assert.Equal(1, Left(r.State));
        Assert.Empty(Landed(R, asked).State.FindUnit(H)!.EmpowerMarks);

        // A new mark drops those of an older turn: a state whose marks are of two turns does not load.
        var later = r.State with { TurnId = r.State.TurnId + 1 };
        Assert.Equal(
            [new EmpowerMark(VerbIds.Lunge, F, later.TurnId)],
            GameState.MarkEmpower(later, H, VerbIds.Lunge, F).FindUnit(H)!.EmpowerMarks.ToArray());
    }

    /// <summary>Every other attack on the target this turn ignores its shield: a swapped weapon, a bash, a fist, a Cleave's.</summary>
    [Fact]
    public void The_wielders_other_attacks_on_the_target_have_Pry()
    {
        var plain = Scene(1, Flail, Shield, Mace, others: ToughFoe(3, 2, 2));
        Assert.Equal(0, Lost(plain, F, Plan(plain, F, AttackMode.Bash)));

        var s = Marked(seed => Scene(seed, Flail, Shield, Mace, others: ToughFoe(3, 2, 2)));

        Assert.Equal(2, Lost(s, F, Plan(s, F, AttackMode.Bash)));
        Assert.Equal(2, Lost(s, F, Plan(s, F, role: AttackRole.Cleave)));
        Assert.Equal(0, Lost(s, X, Plan(s, X, AttackMode.Bash)));
        var swapped = Ok(s, new SwapWeaponSetsCommand(H));
        Assert.Equal((2, "verb.topple"), (Lost(swapped, F, Plan(swapped, F)), Plan(swapped, F).Verb!.Id));
        Assert.Equal(0, Lost(swapped, X, Plan(swapped, X)));

        // The preview explains the lower AC: Pry's line beside the mace's own, though the attack raises no Pry event.
        Assert.Equal(
            ["verb.pry", "verb.topple"],
            AbilityUse.Preview(R, swapped, H, "act.attack", new UnitsTarget([F])).Targets.Single().Attack!.Verbs.Select(v => v.Verb));

        // The candidate comparison reads the same AC as the plan, on foes hard enough to hit for the shield to count.
        var hard = Give(Give(swapped, F, AbilityFixtures.Guarded), X, AbilityFixtures.Guarded);
        long Value(UnitId target) =>
            WeaponAttack.ChoiceValue(R, hard, H, R.Ability("act.attack"), AttackMode.Melee, target, Ability.Strength);
        Assert.True(Value(F) > Value(X), $"{Value(F)} {Value(X)}");

        // The mark is the turn's: on the hero's next one the shield is back.
        s = Ok(s, new EndTurnCommand(H));
        while (!s.Combat!.HoldsTurn(H))
        {
            s = Ok(s, new EndTurnCommand(s.Combat!.CurrentUnit));
        }

        Assert.Equal(0, Lost(s, F, Plan(s, F, AttackMode.Bash)));
    }

    /// <summary>
    /// An attack that has Pry by the mark raises its own verb's event and not Pry's (W 7.5 step 15 holds one event; a weapon has
    /// one verb, W 21.1 rule 1): a greataxe on the marked foe ignores its shield and still cleaves.
    /// </summary>
    [Fact]
    public void A_marked_attack_raises_its_own_verbs_event_alone()
    {
        // The state before the greataxe's attack, or null when the flail's hit asks nothing.
        static GameState? Swapped(GameState s)
        {
            var hit = Strike(s);
            return hit.State.Resolution?.Candidate == Empower
                ? Ok(Landed(R, hit, Empower).State, new SwapWeaponSetsCommand(H)) : null;
        }

        static StepResult Act(GameState s) => Swapped(s) is { } swapped ? Landed(R, Strike(swapped)) : Strike(s);
        GameState Make(ulong seed) => Scene(seed, Flail, second: Greataxe, others: ToughFoe(3, 2, 2));
        var start = Make(SeedWhere(Make, Act, x => x.Events.OfType<VerbFired>().Any(v => v.Verb == TurnKeys.Cleave)));

        // The attack really is pried: its plan drops the shield, and it rolls against what is left.
        var before = Swapped(start)!;
        var plan = Plan(before, F);
        Assert.Equal((2, 2, TurnKeys.Cleave), (plan.Pried, Lost(before, F, plan), plan.Verb!.Id));

        var r = Act(start);
        Assert.Equal(plan.Setup.Target, r.Events.OfType<AttackRolled>().First().Result.Target);
        Assert.Equal(TurnKeys.Cleave, Assert.Single(r.Events.OfType<VerbFired>()).Verb);
    }

    /// <summary>
    /// A Skewer's second unit loses its shield when the mark is on it, and keeps it when the mark is on the first. The preview's
    /// Skewer line reads the same AC.
    /// </summary>
    [Fact]
    public void A_Skewer_reads_the_mark_of_each_unit()
    {
        var s = Ok(Marked(seed => Scene(seed, Flail, second: Spear, others: ToughFoe(3, 3, 1))), new SwapWeaponSetsCommand(H));
        var plan = Plan(s, F);
        Assert.True(plan.Ac.Pry);
        Assert.Equal(Armour.VisibleAC(R, s, X), WeaponAttack.SecondAc(R, s, H, X, plan));
        Assert.Equal(Armour.VisibleAC(R, s, F) - 2, WeaponAttack.SecondAc(R, s, H, F, plan));

        static long Faces(GameState s) => // of the 20
            AbilityUse.Preview(R, s, H, "act.attack", new UnitsTarget([F])).Targets.Single().Attack!.Verbs.Single(v => v.Second == X)
                .Chance.Multiply(Rational.Of(20, 1)).Floor();
        s = s with { Effects = [] }; // nobody is Exposed now, so that the shield decides some faces
        Assert.Equal(Faces(s) + 2, Faces(GameState.MarkEmpower(s, H, VerbIds.Pry, X)));
    }

    /// <summary>
    /// Offered only where Pry did something on this hit, and once for a target: not on a foe with no shield, nor on one the mark
    /// is on. Another target takes a mark of its own.
    /// </summary>
    [Fact]
    public void The_Pry_line_is_offered_where_Pry_acts_and_no_mark_is()
    {
        Assert.Null(Hit(seed => Scene(seed, Flail, bare: true)).State.Pending);

        StepResult Twice(GameState s, UnitId second)
        {
            var hit = Strike(s);
            return hit.State.Pending is null ? hit : Strike(Landed(R, hit, Empower).State, second);
        }

        GameState Make(ulong seed) => Scene(seed, Flail, others: ToughFoe(3, 2, 2));
        StepResult Second(UnitId on)
        {
            StepResult Act(GameState s) => Twice(s, on);
            return Act(Make(SeedWhere(Make, Act, r => First(r) && r.State.FindUnit(H)!.EmpowerMarks.Length == 1)));
        }

        Assert.Null(Second(F).State.Pending);
        var other = Second(X);
        Assert.Equal(Empower, other.State.Resolution!.Candidate);
        Assert.Equal([F, X], Landed(R, other, Empower).State.FindUnit(H)!.EmpowerMarks.Select(m => m.Target));
    }

    /// <summary>
    /// The marks stay sorted by verb and then by target when the new one goes before one that is held: the foe of the higher id
    /// marked first, and a rapier's Lunge mark after a flail's Pry mark. A state with them in the order they were written does
    /// not load, so each state here goes through a save. The foes would Interpose for each other, which is what Pry denies: a
    /// save holds no shield of a foe.
    /// </summary>
    [Fact]
    public void A_mark_that_sorts_before_one_held_goes_before_it()
    {
        static Unit Guard(int id, int x, int y) =>
            ToughFoe(id, x, y) with { Abilities = [.. new[] { InterposeTests.Interpose, AbilityFixtures.OpportunityAttack }.Order(StringComparer.Ordinal)] };
        GameState Make(ulong seed) => Scene(seed, Flail, second: Rapier, bare: true, foe: Guard(2, 2, 1), others: Guard(3, 2, 2));

        // A hit on `first` that takes Empower, `between`, then the hit on `second` that takes it too.
        EmpowerMark[] Both(UnitId first, Func<GameState, GameState> between, UnitId second)
        {
            StepResult Act(GameState s)
            {
                var hit = Strike(s, first);
                return hit.State.Resolution?.Candidate == Empower ? Strike(between(Landed(R, hit, Empower).State), second) : hit;
            }

            var asked = Act(Make(SeedWhere(Make, Act, r => First(r) && r.State.FindUnit(H)!.EmpowerMarks.Length == 1)));
            Assert.Equal(Empower, asked.State.Resolution!.Candidate);
            var s = Landed(R, asked, Empower).State;
            Assert.Equal(Snapshot.Save(s), Snapshot.Save(Snapshot.Load(Snapshot.Save(s))));
            Assert.All(s.FindUnit(H)!.EmpowerMarks, m => Assert.Equal(s.TurnId, m.TurnId));
            return [.. s.FindUnit(H)!.EmpowerMarks];
        }

        Assert.Equal([(VerbIds.Pry, F), (VerbIds.Pry, X)], Both(X, s => s, F).Select(m => (m.Verb, m.Target)));
        Assert.Equal(
            [(VerbIds.Lunge, F), (VerbIds.Pry, F)],
            Both(F, s => Ok(s, new SwapWeaponSetsCommand(H)), F).Select(m => (m.Verb, m.Target)));
    }

    /// <summary>
    /// Pry acts too where it only denies an adjacent ally's Interpose (lead's call 12): the line is offered on a foe with no
    /// shield, and the wielder's other attacks on it then deny the Interpose as well.
    /// </summary>
    [Fact]
    public void The_Pry_line_is_offered_where_Pry_denies_an_Interpose()
    {
        var interposer = ToughFoe(3, 2, 2) with { Abilities = [InterposeTests.Interpose] };
        var asked = Hit(seed => Scene(seed, Flail, second: Mace, bare: true, others: interposer));
        Assert.Equal(Empower, asked.State.Resolution?.Candidate);

        var s = Ok(Landed(R, asked, Empower).State, new SwapWeaponSetsCommand(H));
        var plan = Plan(s, F);
        Assert.Equal((true, 0, true, "verb.topple"), (plan.Ac.Pry, plan.Pried, plan.PriedInterpose, plan.Verb!.Id));
        Assert.False(Plan(Ok(Landed(R, asked).State, new SwapWeaponSetsCommand(H)), F).PriedInterpose);
    }

    /// <summary>A mark is for the wielder's own turn: none is left by an opportunity attack or an attack that opens the fight.</summary>
    [Fact]
    public void No_mark_is_left_off_the_wielders_turn()
    {
        var hero = Vanguard(Empower) with { OffTurnOnHit = OnHitPolicy.Always };
        GameState Make(ulong seed) => InFight(Scene(seed, Flail, hero: hero), F, H);
        static StepResult Leave(GameState s) => Step(R, s, F, Direction.E);
        Assert.Empty(Paid(Leave(Make(SeedWhere(Make, Leave, First)))));

        GameState Calm(ulong seed) => Scene(seed, Flail, hero: Vanguard(Empower, Press)) with { Combat = null };
        var opener = Hit(Calm);
        Assert.True(opener.State.Combat!.BeforeRound1);
        Assert.Equal(Press, opener.State.Resolution!.Candidate);
    }

    /// <summary>A target that falls leaves the Pry line nothing: no mark, no event, and the Technique stays spent.</summary>
    [Fact]
    public void A_target_that_falls_takes_no_Pry_mark()
    {
        var r = Landed(R, Hit(seed => Scene(seed, Flail, foe: ToughFoe(2, 2, 1) with { Hp = 1 }, others: ToughFoe(3, 2, 2))), Empower);
        Assert.Null(r.State.FindUnit(F));
        Assert.Empty(r.State.FindUnit(H)!.EmpowerMarks);
        Assert.Empty(r.Events.OfType<EmpowerApplied>());
        Assert.Equal(1, Left(r.State));
    }

    // --- Nick ---

    private static AttackDeclared Thrown(GameState s, UnitId target) => Engine.Apply(
        s, new UseAbilityCommand(H, "act.offhand", new UnitsTarget([target]), AttackMode.Throw), R).Events.OfType<AttackDeclared>().Single();

    /// <summary>The off-hand dagger's Nick throw beside the foe: at disadvantage after a declined Empower, and not after a taken one.</summary>
    [Fact]
    public void The_Nick_throw_has_no_disadvantage_beside_a_hostile()
    {
        var asked = Hit(seed => Scene(seed, Dagger, Dagger, bare: true, others: ToughFoe(3, 5, 1)));
        Assert.Equal(Empower, asked.State.Resolution!.Candidate);

        var plain = Landed(R, asked).State;
        var s = Landed(R, asked, Empower);

        Assert.Equal([new EmpowerMark(VerbIds.Nick, F, s.State.TurnId)], s.State.FindUnit(H)!.EmpowerMarks.ToArray());
        Assert.Equal([new EmpowerApplied(H, F, VerbIds.Nick)], s.Events.OfType<EmpowerApplied>());
        foreach (var target in new[] { F, X })
        {
            Assert.Equal(RollMode.Disadvantage, Thrown(plain, target).RollMode);
            Assert.Equal(RollMode.Normal, Thrown(s.State, target).RollMode);
        }

        // The Nick throw alone: a main-hand throw keeps the disadvantage, and so does an off-hand throw that is no Nick attack,
        // since another action (Onslaught's) came after the one that unlocked it.
        Assert.True(Plan(s.State, F, AttackMode.Throw).RangedInMelee);
        var dodged = Ok(
            Ok(s.State, new UseAbilityCommand(H, "ability.vanguard.onslaught", new SelfTarget())),
            new UseAbilityCommand(H, "act.dodge", new SelfTarget()));
        Assert.False(WeaponAttack.NickApplies(R, dodged, H));
        Assert.True(GameState.EmpowerMarked(dodged, H, VerbIds.Nick));
        Assert.Equal(RollMode.Disadvantage, Thrown(dodged, F).RollMode);

        // Once a turn: the mark is the turn's and not a target's, so no later hit of the turn takes the line, on this foe or on
        // another. After a declined Empower each still would.
        AttackPlan On(GameState state, UnitId target, AttackMode mode) =>
            EmpowerRules.On(R, state, H, target, R.Ability("act.attack"), Plan(state, target, mode), R.Ability(Empower));
        Assert.NotNull(On(plain, F, AttackMode.Melee).Empowered);
        Assert.NotNull(On(plain, X, AttackMode.Throw).Empowered);
        Assert.Null(On(s.State, F, AttackMode.Melee).Empowered);
        Assert.Null(On(s.State, X, AttackMode.Throw).Empowered);
    }

    /// <summary>It acts past a target that falls: the throw is still to come.</summary>
    [Fact]
    public void The_Nick_line_acts_past_a_target_that_falls()
    {
        var r = Landed(R, Hit(seed => Scene(
            seed, Dagger, Dagger, bare: true, foe: ToughFoe(2, 2, 1) with { Hp = 1 }, others: [ToughFoe(3, 2, 2)])), Empower);
        Assert.Null(r.State.FindUnit(F));
        Assert.Equal([new EmpowerApplied(H, F, VerbIds.Nick)], r.Events.OfType<EmpowerApplied>());
        Assert.Equal(RollMode.Normal, Thrown(r.State, X).RollMode);
    }

    /// <summary>
    /// Offered on a hit that unlocks a Nick throw which would have the disadvantage: not with no off-hand Nick weapon, with one
    /// that lifts it by itself (Paired Throw), on an attack that unlocks none, on the off-hand attack itself, or once that attack
    /// is spent.
    /// </summary>
    [Fact]
    public void The_Nick_line_is_offered_while_a_Nick_throw_is_to_come()
    {
        string? Offer(string main, string? off) => Hit(seed => Scene(seed, main, off, bare: true)).State.Resolution?.Candidate;
        Assert.Equal(Empower, Offer(Dagger, Dagger));
        Assert.Null(Offer(Dagger, null));
        Assert.Null(Offer(Dagger, Handaxe));
        Assert.Null(Offer(Dagger, PairedDagger));

        static StepResult Blow(GameState s) => Engine.Apply(s, new UseAbilityCommand(H, Lone.Id, new UnitsTarget([F])), R);
        var hero = Vanguard(Empower);
        GameState Alone(ulong seed) =>
            Scene(seed, Dagger, Dagger, bare: true, hero: hero with { Abilities = [.. hero.Abilities.Append(Lone.Id).Order(StringComparer.Ordinal)] });
        Assert.Null(Blow(Alone(SeedWhere(Alone, Blow, First))).State.Pending);

        // Attack, then the off-hand attack, then another attack of the same action.
        StepResult Then(GameState s, bool third)
        {
            var first = Strike(s);
            if (first.State.Pending is null)
            {
                return first;
            }

            var off = Engine.Apply(Landed(R, first).State, new UseAbilityCommand(H, "act.offhand", new UnitsTarget([F])), R);
            return third && off.State.Pending is null ? Strike(off.State) : off;
        }

        GameState Make(ulong seed) => Scene(seed, Dagger, Dagger, bare: true);
        foreach (bool third in new[] { false, true })
        {
            StepResult Act(GameState s) => Then(s, third);
            var role = third ? AttackRole.Primary : AttackRole.OffHand;
            var r = Act(Make(SeedWhere(Make, Act, x => First(x) && x.State.FindUnit(H)!.Budget.AttacksDeclared > 1
                && x.Events.OfType<AttackDeclared>().Single().Role == role)));
            Assert.Null(r.State.Pending);
        }
    }
}
