using System.Collections.Immutable;
using System.Text.Json;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Press and Hew in a whole fight (M1-20d Task 7): a script with every kind of question replays and survives a save at every
/// command, no order of answers breaks the rules of a charge, and a hero that declines plays the attack its preview showed.
/// </summary>
public class TechniqueReplayTests
{
    private static readonly RulesContext Shipped = ClassFixtures.Rules;

    private static readonly Unit Granted = ClassFixtures.Created(1, 1, 1);

    private const string AttackId = "act.attack";

    private static bool AsksOnHit(GameState s) => s.Pending is { Kind: DecisionKind.OnHit };

    private static UseAbilityCommand Hit(UnitId target) => new(H, AttackId, new UnitsTarget([target]));

    private static AnswerDecisionCommand Answer(GameState s, bool take) => new(s.Pending!.Id, take ? Resolution.Take : Resolution.Decline);

    // The Vanguard with a greataxe before two foes that stand together, all of them exposed, on shipped content. Unit 3 has
    // `hp`: few enough, in the script that keeps a Technique, for the opportunity attack to kill it with Hew.
    private static GameState Start(ulong seed, int hp)
    {
        var s = GameState.Create(
            ClassFixtures.Field, [Granted, ToughFoe(2, 2, 0), ToughFoe(3, 2, 1) with { Hp = hp }], seed, hero: H);
        return InFight(Arm(Shipped, s, H, Greataxe), H, F, X);
    }

    // The script: the hero declines Hew and takes Press on the first hit; takes Hew on the Cleave's, or (`keep`) declines both
    // there; and sets the off-turn `policy`. Then unit 3 leaves its reach, and the opportunity attack has nothing left to take,
    // or one Technique; its hit then stops unit 3 (Bar the Way), so there is no second step.
    private static Func<GameState, Command>[] Script(bool keep, OnHitPolicy policy) =>
    [
        _ => Hit(F),
        s => Answer(s, take: false),
        s => Answer(s, take: true),
        .. keep ? [s => Answer(s, take: false), s => Answer(s, take: false)] : new Func<GameState, Command>[] { s => Answer(s, take: true) },
        _ => new SetOnHitPolicyCommand(H, policy),
        _ => new EndTurnCommand(H),
        _ => new EndTurnCommand(F),
        _ => new MoveCommand(X, Direction.E),
        .. keep ? [] : new Func<GameState, Command>[] { _ => new MoveCommand(X, Direction.E) },
        _ => new EndTurnCommand(X),
    ];

    private sealed record Played(List<Command> Commands, List<GameEvent> Events, GameState Final, int Asked);

    // Null when a command is refused or a question is not where the script expects it, so a seed can be searched for.
    private static Played? Play(GameState s, bool keep, OnHitPolicy policy, int cut = -1)
    {
        var script = Script(keep, policy);
        var (commands, events, asked) = (new List<Command>(), new List<GameEvent>(), 0);
        for (int i = 0; i < script.Length; i++)
        {
            bool answers = i is 1 or 2 or 3 || (keep && i == 4);
            if (answers != AsksOnHit(s))
            {
                return null;
            }

            s = i == cut ? Snapshot.Load(Snapshot.Save(s)) : s;
            asked += answers ? 1 : 0;
            commands.Add(script[i](s));
            var r = Engine.Apply(s, commands[^1], Shipped);
            if (!r.Ok)
            {
                return null;
            }

            events.AddRange(r.Events);
            s = r.State;
        }

        return new Played(commands, events, s, asked);
    }

    /// <summary>
    /// With <paramref name="keep"/>, the opportunity attack pays for Hew with no question: under <c>ifKills</c> on a unit that
    /// may fall to it, and under <c>always</c> on one of 60 HP, which cannot.
    /// </summary>
    [Theory]
    [InlineData(false, 60, 3, OnHitPolicy.IfKills)]
    [InlineData(true, 20, 4, OnHitPolicy.IfKills)]
    [InlineData(true, 60, 4, OnHitPolicy.Always)]
    public void A_fight_with_every_question_replays_and_survives_a_save_at_every_command(
        bool keep, int hp, int asked, OnHitPolicy policy)
    {
        string[] Techniques(Played? p) =>
            p is null ? [] : [.. p.Events.OfType<AbilityCostPaid>().Select(x => x.AbilityId).Where(id => id != AttackId)];
        ulong seed = 0;
        while (Techniques(Play(Start(seed, hp), keep, policy)).Length < 2)
        {
            seed++;
            Assert.True(seed < 500, "no seed plays the script");
        }

        var played = Play(Start(seed, hp), keep, policy)!;
        Assert.Equal(asked, played.Asked);
        Assert.Equal([Press, Hew], Techniques(played));
        Assert.Contains(played.Events, e => e is OpportunityAttacked);

        string text = new CommandLog(seed, [.. played.Commands]).Save();
        var log = CommandLog.Load(text);
        Assert.Equal(text, log.Save());
        var replayed = Replay.Run(Snapshot.Load(Snapshot.Save(Start(seed, hp))), log.Commands, Shipped);
        Assert.Equal(Snapshot.Save(played.Final), Snapshot.Save(replayed));
        Assert.Equal(StateDigest.Bytes(played.Final), StateDigest.Bytes(replayed));

        for (int cut = 0; cut < played.Commands.Count; cut++)
        {
            var again = Play(Start(seed, hp), keep, policy, cut)!;
            Assert.Equal(HeroReplayTests.Canon(played.Events), HeroReplayTests.Canon(again.Events));
            Assert.Equal(Snapshot.Save(played.Final), Snapshot.Save(again.Final));
        }
    }

    /// <summary>
    /// Whatever is answered, over 300 seeds, weapons, own turns and opportunity attacks under every policy: a hit pays for at most
    /// one charge, a miss for none, no more Techniques are spent than the hero has, each is paid before its hit's damage roll, and
    /// every state on the way loads as it was saved. Either foe may be the first to leave, with few enough HP that <c>ifKills</c>
    /// pays too, though never for Empower.
    /// </summary>
    [Fact]
    public void No_order_of_answers_breaks_the_rules_of_a_charge()
    {
        string[] weapons = [Greataxe, Longsword, "item.weapon.warhammer", "item.weapon.thudding_greatclub"];
        int paid = 0;
        int cleaved = 0;
        int killing = 0;
        for (int seed = 1; seed <= 300; seed++)
        {
            var random = new Random(seed);
            var hero = Granted with { OffTurnOnHit = (OnHitPolicy)random.Next(3) };
            GameState s = Scene(
                (ulong)seed, hero, weapons[random.Next(weapons.Length)],
                ToughFoe(2, 2, 0) with { Hp = random.Next(1, 40) }, ToughFoe(3, 2, 1) with { Hp = random.Next(1, 30) });
            var events = new List<GameEvent>();
            void Do(Command command)
            {
                Assert.Equal(Snapshot.Save(s), Snapshot.Save(Snapshot.Load(Snapshot.Save(s))));
                var r = Engine.Apply(s, command, R);
                Assert.True(r.Ok || command is MoveCommand or UseAbilityCommand, $"seed {seed}: {command} {r.Error}");
                events.AddRange(r.Events);
                s = r.State;
                while (s.Pending is { } pending)
                {
                    cleaved += s.Resolution?.Secondary is not null ? 1 : 0;
                    Assert.Equal(DecisionKind.OnHit, pending.Kind);
                    var next = Engine.Apply(s, Answer(s, random.Next(2) == 0), R);
                    Assert.True(next.Ok, $"seed {seed}: {next.Error}");
                    events.AddRange(next.Events);
                    s = next.State;
                }
            }

            // A turn that a kill has ended, with its unit or with the fight, is not ended again.
            void EndTurn(UnitId unit)
            {
                if (s.Combat?.CurrentUnit == unit)
                {
                    Do(new EndTurnCommand(unit));
                }
            }

            Do(Hit(F));
            EndTurn(H);
            int own = events.Count;
            foreach (var foe in new[] { F, X })
            {
                if (s.Ended is null && s.FindUnit(foe) is not null && s.Combat?.CurrentUnit == foe)
                {
                    Do(new MoveCommand(foe, Direction.E));
                    EndTurn(foe);
                }
            }

            paid += Check(events, seed);
            Assert.False(
                hero.OffTurnOnHit == OnHitPolicy.IfKills && events.Skip(own).Any(e => e is AbilityCostPaid { AbilityId: Empower }),
                $"seed {seed}: ifKills paid for Empower");
            killing += hero.OffTurnOnHit == OnHitPolicy.IfKills
                ? events.Skip(own).OfType<AbilityCostPaid>().Count(p => p.AbilityId is Hew or Press)
                : 0;
            Assert.Equal(2 - events.OfType<AbilityCostPaid>().Count(p => p.AbilityId is Hew or Press or Empower), Left(s));
        }

        Assert.True(
            paid > 100 && cleaved > 20 && killing > 20,
            $"{paid} paid, {cleaved} questions on a Cleave, {killing} paid under ifKills");
    }

    // The charges paid for in `events`, each checked against the attack roll before it and the damage roll after it.
    private static int Check(List<GameEvent> events, int seed)
    {
        int paid = 0;
        AttackResult? open = null;
        int onHit = 0;
        for (int i = 0; i < events.Count; i++)
        {
            switch (events[i])
            {
                case AttackRolled rolled:
                    (open, onHit) = (rolled.Result, 0);
                    break;
                case AbilityCostPaid cost when R.Ability(cost.AbilityId).Cost.Kind == CostKind.OnHit:
                    onHit++;
                    paid++;
                    Assert.True(open is { Hit: true } && onHit == 1, $"seed {seed}: a charge without its own hit");
                    Assert.Contains(events.Skip(i + 1).TakeWhile(e => e is not AttackRolled), e => e is DamageRolled);
                    break;
                case DamageRolled:
                    open = null;
                    break;
            }
        }

        return paid;
    }

    /// <summary>
    /// The preview shows the attack as if every charge were declined (roadmap M1-16, box 3; M1-16d-2 lead's call 27: "as if the
    /// policy were never"): it is the preview of a hero without Techniques, and the declined attack plays as that hero's does and
    /// rolls on its target the parts the preview showed.
    /// </summary>
    [Theory]
    [InlineData(Greataxe)]
    [InlineData(Longsword)]
    [InlineData("item.weapon.warhammer")]
    [InlineData("item.weapon.spear")]
    [InlineData("item.weapon.thudding_greatclub")]
    [InlineData("item.weapon.mace")]
    public void The_preview_is_the_declined_attack(string weapon)
    {
        GameState Make(ulong seed, Unit hero) => Scene(seed, hero, weapon, ToughFoe(2, 2, 0), ToughFoe(3, 2, 1));
        AbilityPreview Shown(Unit hero) => AbilityUse.Preview(R, Make(1, hero), H, AttackId, new UnitsTarget([F]));
        var shown = Shown(Granted);
        Assert.Equal(CommandError.None, shown.Error);
        foreach (var policy in Enum.GetValues<OnHitPolicy>())
        {
            Assert.Equal(JsonSerializer.Serialize(Shown(Vanguard())), JsonSerializer.Serialize(Shown(Granted with { OffTurnOnHit = policy })));
        }

        StepResult Declined(GameState s) => Landed(R, Attack(s));
        for (ulong seed = 0; seed < 40; seed++)
        {
            var r = Declined(Make(seed, Granted));
            var plain = Declined(Make(seed, Vanguard()));
            Assert.Equal([AttackId], Paid(r));
            Assert.Equal(
                HeroReplayTests.Canon(plain.Events.Where(e => e is not (DecisionRequested or DecisionResolved))),
                HeroReplayTests.Canon(r.Events.Where(e => e is not (DecisionRequested or DecisionResolved))));
            foreach (var rolled in r.Events.OfType<DamageRolled>().Where(d => d.Target == F))
            {
                Assert.Equal(shown.Targets.Single().Parts, rolled.Roll.Parts.Select(p => p.Part));
            }
        }
    }
}
