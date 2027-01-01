using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.HandKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Practised Hand in whole fights (M1-21e Task 5): those of <see cref="MomentumReplayTests"/>, on shipped content, with a level-3 hero that
/// has the subclass and Drive Through.
/// </summary>
public class PractisedHandReplayTests
{
    private static readonly RulesContext Shipped = ClassFixtures.Rules;

    private static Unit Made(string? subclass = Master) => ClassFixtures.Levelled(1, 1, 1, 3, Drive, subclass);

    private static MomentumReplayTests.Played Play(
        string weapon, ulong seed, Action<GameState, StepResult>? look = null, Func<GameState, GameState>? prepare = null) =>
        MomentumReplayTests.Play(weapon, seed, look, Made(), prepare);

    private static bool Spends(IEnumerable<GameEvent> events) => events.Contains(new TurnAllowanceSpent(H, HandPool));

    /// <summary>
    /// For a weapon of each kind, the first fight in which Practised Hand is taken by an answer, and for the warhammer Drive Through is then
    /// asked about and Shoves; for the pike the first in which a Receive takes it and the hero's turn, which gives it back, does not begin
    /// at once. The log replays to the same bytes, and so does the fight saved and loaded before any one of its commands: those at a
    /// question that offers it among them, and those with its allowance spent. Each save loads as the state it was made of.
    /// </summary>
    [Theory]
    [InlineData(Warhammer)]
    [InlineData(Greataxe)]
    [InlineData(Mace)]
    [InlineData(Pike)]
    public void A_fight_with_it_replays_and_survives_a_save_at_every_command(string weapon)
    {
        bool Wanted(ulong seed)
        {
            bool taken = false, shoved = false;
            Play(weapon, seed, (before, r) =>
            {
                taken |= Spends(r.Events) && (weapon == Pike ? r.State.Combat is not null && HandLeft(r.State) == 0 : before.Pending is not null);
                shoved |= before.Resolution?.Payer == ChargePayer.PractisedHand && r.Events.Contains(new TurnAllowanceSpent(H, DrivePool));
            });
            return taken && (shoved || weapon != Warhammer);
        }

        ulong seed = 1;
        while (!Wanted(seed))
        {
            seed++;
            Assert.True(seed < 1000, $"no seed plays {weapon}");
        }

        var (played, start) = (Play(weapon, seed), MomentumReplayTests.Start(weapon, seed, Made()));
        string text = new CommandLog(seed, [.. played.Commands]).Save();
        var replayed = Replay.Run(Snapshot.Load(Snapshot.Save(start)), CommandLog.Load(text).Commands, Shipped);
        Assert.Equal(StateDigest.Bytes(played.Final), StateDigest.Bytes(replayed));

        var (cuts, spent) = (0, 0);
        for (int cut = 0; cut < played.Commands.Count; cut++)
        {
            var (s, events) = (start, new List<GameEvent>());
            for (int i = 0; i < played.Commands.Count; i++)
            {
                if (i == cut)
                {
                    cuts += s.Pending?.Options.Contains(Resolution.TakeWithHand) == true || s.Resolution?.Payer == ChargePayer.PractisedHand ? 1 : 0;
                    spent += HandLeft(s) == 0 ? 1 : 0;
                    var loaded = Snapshot.Load(Snapshot.Save(s));
                    Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
                    s = loaded;
                }

                var r = Engine.Apply(s, played.Commands[i], Shipped);
                Assert.True(r.Ok, $"{weapon}, cut {cut}, command {i}: {r.Error}");
                events.AddRange(r.Events);
                s = r.State;
            }

            Assert.Equal(HeroReplayTests.Canon(played.Events), HeroReplayTests.Canon(events));
            Assert.Equal(Snapshot.Save(played.Final), Snapshot.Save(s));
        }

        Assert.True(weapon == Pike || cuts > 0, "no cut at a question that offers it or after it");
        Assert.True(spent > 0, "no cut with its allowance spent");
    }

    /// <summary>
    /// Whatever is answered, over 1,000 seeds of the warhammer, 300 of the greataxe and 2,000 of the pike, whose Receives are rare,
    /// under every policy: what the hero has left of its Techniques and its allowance is what these rules say. They are kept here
    /// from the events and the squares of the open field; whose turn it is, the Momentum, the policy, the abilities held, the foes'
    /// HP and the mark that a verb has moved a unit this round are read from the state. One fight in four begins with the allowance
    /// spent. In three of four of the pike's the foes go first, a step outside its reach; in two of those the policy is ifKills and
    /// the foes have few HP.
    /// <para>
    /// A hit has at most one payer. On the hero's turn the warhammer's Empower is asked about exactly where its line acts and
    /// something can pay for it, with option 3 exactly while the allowance is left; only that answer spends it, and it neither gives
    /// Momentum nor ends one, but for a target that falls, also where Drive Through asks before the hit lands. Off the turn a
    /// Receive's hit takes it exactly where it is left and the line acts, but for a hit that Hew could turn into a kill under
    /// ifKills, which Hew takes; an opportunity attack never does. No Cleave's hit is offered it. Each case is met.
    /// </para>
    /// </summary>
    [Fact]
    public void The_payers_follow_the_rule()
    {
        var met = new SortedDictionary<string, int>(StringComparer.Ordinal);
        void Meet(string what) => met[what] = met.GetValueOrDefault(what) + 1;
        foreach (var (weapon, seeds) in new[] { (Warhammer, 1000UL), (Greataxe, 300UL), (Pike, 2000UL) })
        {
            for (ulong seed = 1; seed <= seeds; seed++)
            {
                string at = $"{weapon}, seed {seed}";
                var (left, paid, landing) = (seed % 4 != 0, 0, false);
                GameState Prepared(GameState s)
                {
                    s = left ? s : HandSpent(s);
                    if (weapon != Pike || seed % 4 == 2)
                    {
                        return s;
                    }

                    bool weak = seed % 2 == 1;
                    Unit Placed(Unit u) => u.Id == H
                        ? u with { OffTurnOnHit = weak ? OnHitPolicy.IfKills : u.OffTurnOnHit }
                        : u with { Pos = u.Pos with { X = 4 }, Hp = weak ? 6 + (int)(seed % 24) : u.Hp };
                    return InFight(s with { Combat = null, Units = [.. s.Units.Select(Placed)] }, F, X, H);
                }

                Play(weapon, seed, prepare: Prepared, look: (before, r) =>
                {
                    bool own = Turns.OwnTurn(before, H);
                    bool spent = Spends(r.Events);
                    int? answer = before.Pending?.Kind == DecisionKind.OnHit ? ((DecisionResolved)r.Events[0]).ChosenOption : null;

                    // One payer a hit: an attack roll begins another hit, and the second question goes on with the same one.
                    int payers = before.Pending?.Kind == DecisionKind.OnHitTalent ? 1 : 0;
                    foreach (var e in r.Events)
                    {
                        payers = e is AttackRolled ? 0 : payers;
                        payers += e is AbilityCostPaid { AbilityId: Empower or Hew or Press } or MomentumCashedIn || e.Equals(new TurnAllowanceSpent(H, HandPool)) ? 1 : 0;
                        paid += e is AbilityCostPaid { AbilityId: Empower or Hew or Press } ? 1 : 0;
                        Assert.True(payers <= 1, at);
                    }

                    if (own)
                    {
                        Assert.True(spent == (answer == Resolution.TakeWithHand), at);
                    }

                    // `landing`: it was taken in the command before, and Drive Through's question stood between.
                    if (answer == Resolution.TakeWithHand || landing)
                    {
                        // Up to the next attack roll, the Cleave's, no Momentum is given; the one held stays unless its target fell.
                        var hit = before.Resolution!.Locked[before.Resolution.Index];
                        var mine = r.Events.TakeWhile(e => e is not AttackRolled).ToArray();
                        Assert.DoesNotContain(mine, e => e is MomentumGained or MomentumCashedIn);
                        var was = before.FindUnit(H)!.Momentum;
                        Assert.Equal(was is { } m && r.State.FindUnit(m.Target) is null ? null : was, r.State.FindUnit(H)!.Momentum);
                        Meet(landing ? "landed after Drive Through's question"
                            : was is null ? "taken" : was.Target == hit ? "taken on the Momentum target" : "taken beside another Momentum");
                    }

                    landing = answer == Resolution.TakeWithHand && r.State.Pending?.Kind == DecisionKind.OnHitTalent;

                    if (!own && r.Events.OfType<AttackDeclared>().FirstOrDefault(a => a.Source == H) is { } strike
                        && r.Events.OfType<AttackRolled>().First(a => a.Attacker == H) is { Result.Hit: true } struck)
                    {
                        bool receives = strike.Role == AttackRole.Receive;
                        bool byPolicy = r.Events.Any(e => e is AbilityCostPaid { AbilityId: Empower or Hew or Press });
                        bool acts = receives && Free(before, struck.Target, r.Events.OfType<UnitMoved>().First().To) >= 1
                            && !GameState.RoundMarked(before, struck.Target, RoundKeys.VerbMoved);

                        // The pike deals 1d10 and 3, Hew 1d4 more, and a crit doubles the dice. Hew goes first where the least of the
                        // hit leaves the foe standing and the greatest with Hew does not.
                        var (hero, hp) = (before.FindUnit(H)!, before.FindUnit(struck.Target)!.Hp);
                        bool ifKills = hero.OffTurnOnHit == OnHitPolicy.IfKills;
                        bool kills = receives && ifKills && hero.Abilities.Contains(Hew) && paid - (byPolicy ? 1 : 0) < 2
                            && (struck.Result.Crit ? hp is > 5 and <= 31 : hp is > 4 and <= 17);
                        Assert.True(!receives || !ifKills || byPolicy == kills, at);
                        Assert.True(spent == (left && acts && !kills), at);
                        Meet((receives ? "Receive" : "opportunity attack")
                            + (receives && !left ? ", none left" : "")
                            + (spent ? ", takes it" : !byPolicy ? ", nothing" : left && acts ? ", ifKills pays before it" : ", the policy pays"));
                    }

                    // What the command leaves: the hero's turn start gives it back.
                    left &= !spent;
                    if (r.State.Combat is { } fight && before.Combat is { } then)
                    {
                        left |= fight.CurrentUnit == H && then.CurrentUnit != H;
                        Assert.Equal((2 - paid, left ? 1 : 0), (Pools.Current(Shipped, r.State, H, Pool), Pools.Current(Shipped, r.State, H, HandPool)));
                        Assert.Equal(left, Queries.PractisedHandReady(Shipped, r.State, H));
                    }

                    // The first question of a hit of the hero's own turn. The warhammer's line pushes 2 in place of 1, so it acts where the
                    // second square is free and no verb has moved the target this round.
                    var frame = r.State.Resolution;
                    if (weapon == Warhammer && own && r.Events.OfType<AttackRolled>().SingleOrDefault() is { Result.Hit: true } roll)
                    {
                        bool momentum = before.FindUnit(H)!.Momentum?.Target == roll.Target;
                        int[] options = [0, .. paid < 2 ? [1] : Array.Empty<int>(), .. momentum ? [2] : Array.Empty<int>(), .. left ? [3] : Array.Empty<int>()];
                        bool asks = options.Length > 1 && Free(before, roll.Target) >= 2 && !GameState.RoundMarked(before, roll.Target, RoundKeys.VerbMoved);
                        Assert.True(asks == (frame?.Candidate == Empower), at);
                        if (asks)
                        {
                            Assert.Equal(options, r.State.Pending!.Options.ToArray());
                            Meet("asked " + string.Join(',', options));
                        }
                    }

                    // No other question offers it.
                    if (r.State.Pending is { Kind: DecisionKind.OnHit } asked)
                    {
                        bool may = frame!.Candidate == Empower && frame.Secondary is null && left;
                        Assert.True(asked.Options.Contains(Resolution.TakeWithHand) == may, at);
                    }
                });
            }
        }

        string told = string.Join("; ", met.Select(m => $"{m.Key}: {m.Value}"));

        // Coverage only: a change to the draws of the fights may move it.
        Assert.True(met.Count == 17 && met.Values.All(n => n >= 3), told);
    }

    // The free squares of the field of 7 by 3 straight away from the hero behind `target`, which stands at `from` when given.
    private static int Free(GameState s, UnitId target, GridPos? from = null)
    {
        var (hero, at) = (s.FindUnit(H)!.Pos, from ?? s.FindUnit(target)!.Pos);
        var (dx, dy) = (Math.Sign(at.X - hero.X), Math.Sign(at.Y - hero.Y));
        for (int n = 0; ; n++)
        {
            at = new GridPos(at.X + dx, at.Y + dy);
            if (at.X is < 0 or > 6 || at.Y is < 0 or > 2 || s.UnitAt(at) is { } unit && unit.Id != target)
            {
                return n;
            }
        }
    }
}
