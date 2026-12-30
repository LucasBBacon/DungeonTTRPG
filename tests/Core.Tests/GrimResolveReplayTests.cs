using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;

/// <summary>
/// M1-21b Task 5: a hero with picks in whole scripts on shipped content: the log replays, a save cut anywhere goes on to the same
/// end, and Grim Resolve does what these rules, written again here, say, whatever the hero holds.
/// </summary>
public class GrimResolveReplayTests
{
    private const string PatchUp = "ability.vanguard.patch_up";
    private const string Grim = "talent.vanguard.grim_resolve";
    private const string Master = "subclass.vanguard.weaponmaster";

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly RulesContext R = ClassFixtures.Rules;

    private static GameState Holding(GameState s, params string[] conditions) =>
        conditions.Aggregate(s, (at, id) => Conditions.Insert(
            R, at, id, H, new EffectSource(F), new ConditionInsert(Value: id == Catalogue.Bleeding ? 2 : null)).Next);

    // The level-3 hero with both picks, hurt; `fight` puts it on its turn against the foe on its east side.
    private static GameState Start(bool fight)
    {
        var s = GameState.Create(
            ClassFixtures.Field, [ClassFixtures.Levelled(1, 1, 1, 3, Grim, Master) with { Hp = 20 }, ToughFoe(2, 2, 1)], ClassFixtures.FieldSeed, hero: H);
        return fight
            ? Holding(InFight(s, H, F), Catalogue.Bleeding, Catalogue.Frightened, Catalogue.Dazed, Catalogue.Prone)
            : Holding(s, Catalogue.Bleeding, Catalogue.Dazed);
    }

    private static Command[] Script(bool fight)
    {
        UseAbilityCommand patch = new(H, PatchUp, new SelfTarget(), Cure: fight ? Catalogue.Frightened : null), dodge = new(H, "act.dodge", new SelfTarget());
        return fight
            ? [patch, new EndTurnCommand(H), new EndTurnCommand(F), new MoveCommand(H, Direction.W), dodge, new EndTurnCommand(H)]
            : [patch, new MoveCommand(H, Direction.W), new MoveCommand(H, Direction.E)];
    }

    [Theory]
    [InlineData(true, "cond.bleeding,cond.frightened")]
    [InlineData(false, "cond.bleeding,cond.dazed")]
    public void A_run_with_picks_replays_and_survives_a_save_at_every_command(bool fight, string cured)
    {
        var (start, script) = (Start(fight), Script(fight));
        (GameState Final, List<string> Events) Run(int cut)
        {
            var (s, events) = (start, new List<GameEvent>());
            for (int i = 0; i < script.Length; i++)
            {
                var r = Engine.Apply(i == cut ? Snapshot.Load(Snapshot.Save(s)) : s, script[i], R);
                Assert.True(r.Ok, $"cut {cut}, command {i}: {r.Error}");
                events.AddRange(r.Events);
                s = r.State;
            }

            Assert.Equal(cured, string.Join(',', events.OfType<ConditionEnded>().Where(e => e.Reason == ConditionEndReason.Cured).Select(e => e.ConditionId)));
            return (s, HeroReplayTests.Canon(events));
        }

        var played = Run(-1);
        var held = played.Final.FindUnit(H)!.Class!;
        Assert.Equal((Grim, Master), (Assert.Single(held.Talents), held.Subclass));

        string text = new CommandLog(ClassFixtures.FieldSeed, [.. script]).Save();
        var replayed = Replay.Run(Snapshot.Load(Snapshot.Save(start)), CommandLog.Load(text).Commands, R);
        Assert.Equal(StateDigest.Bytes(played.Final), StateDigest.Bytes(replayed));
        for (int cut = 0; cut < script.Length; cut++)
        {
            var again = Run(cut);
            Assert.Equal(played.Events, again.Events);
            Assert.Equal(Snapshot.Save(played.Final), Snapshot.Save(again.Final));
        }
    }

    /// <summary>
    /// No pick does anything yet but Grim Resolve on Patch Up: the fights of <see cref="MomentumReplayTests"/>, which ask every older
    /// question about what a hero's class gives it, give the same commands, events and end for a hero with any picks as for one of
    /// its level without, the picks themselves apart: a level-3 hero with both, and a level-2 hero, which has a talent alone.
    /// </summary>
    [Theory]
    [InlineData(3, "talent.vanguard.drive_through", Master)]
    [InlineData(3, Grim, Master)]
    [InlineData(3, "talent.vanguard.pivot", Master)]
    [InlineData(2, Grim, null)]
    public void A_fight_without_Patch_Up_is_the_same_with_any_picks(int level, string talent, string? subclass)
    {
        int cashed = 0;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            var plain = MomentumReplayTests.Play("item.weapon.longsword", seed, hero: ClassFixtures.Levelled(1, 1, 1, level));
            var picked = MomentumReplayTests.Play("item.weapon.longsword", seed, hero: ClassFixtures.Levelled(1, 1, 1, level, talent, subclass));

            Assert.Equal(new CommandLog(seed, [.. plain.Commands]).Save(), new CommandLog(seed, [.. picked.Commands]).Save());
            Assert.Equal(HeroReplayTests.Canon(plain.Events), HeroReplayTests.Canon(picked.Events));
            var hero = picked.Final.FindUnit(H)!;
            var bare = hero with { Class = hero.Class! with { Talents = [], Subclass = null } };
            Assert.Equal(Snapshot.Save(plain.Final), Snapshot.Save(picked.Final with { Units = picked.Final.Units.SetItem(picked.Final.Units.IndexOf(hero), bare) }));
            cashed += picked.Events.OfType<MomentumCashedIn>().Count();
        }

        Assert.True(cashed >= 5, $"Momentum was cashed in {cashed} times");
    }

    /// <summary>
    /// Over 2,000 seeds: any HP, any name or none, and any of the conditions: in a fight Bleeding, Dazed, Frightened, Prone and
    /// Grappled, out of it Bleeding and Dazed. The outcome is the one that the rules below give, a refusal changes nothing, in a
    /// fight the preview says the same, and the state loads as it was saved.
    /// </summary>
    [Fact]
    public void Whatever_the_hero_holds_the_rules_give_the_outcome()
    {
        var met = new SortedDictionary<string, int>(StringComparer.Ordinal);
        for (int seed = 1; seed <= 2000; seed++)
        {
            var random = new Random(seed);
            bool fight = random.Next(3) > 0;
            int hp = random.Next(3) == 0 ? 31 : random.Next(1, 31);
            string[] all = fight
                ? [Catalogue.Bleeding, Catalogue.Dazed, Catalogue.Frightened, Catalogue.Prone, Catalogue.Grappled]
                : [Catalogue.Bleeding, Catalogue.Dazed];
            string[] held = [.. all.Where(_ => random.Next(2) == 0)];
            random.Shuffle(held);
            string? named = random.Next(2) == 0 ? null : all[random.Next(all.Length)];

            var s = GameState.Create(
                ClassFixtures.Field, [ClassFixtures.Levelled(1, 1, 1, 2, Grim) with { Hp = hp }, ToughFoe(2, 2, 1)], (ulong)seed, hero: H);
            s = Holding(fight ? InFight(s, H, F) : s, held);

            // The rules, from what is held alone.
            string[] list = [Catalogue.Dazed, Catalogue.Frightened, Catalogue.Bleeding];
            bool prone = held.Contains(Catalogue.Prone);
            var error = hp == 31 && !prone && !list.Any(held.Contains) ? CommandError.FullHealth
                : named is not null && !(list.Contains(named) && held.Contains(named)) ? CommandError.InvalidOption
                : CommandError.None;
            int hurt = fight || !held.Contains(Catalogue.Bleeding) ? hp : Math.Max(1, hp - 2);
            int healed = Math.Min(10, 31 - hurt);
            List<string> ended = held.Contains(Catalogue.Bleeding) && healed > 0 ? [Catalogue.Bleeding] : [];
            string? chosen = (named is null ? list : [named]).FirstOrDefault(id => held.Contains(id) && !ended.Contains(id));
            bool bled = ended.Count > 0;
            ended.AddRange(chosen is null ? [] : [chosen]);

            string at = $"seed {seed}";
            var command = new UseAbilityCommand(H, PatchUp, new SelfTarget(), Cure: named);
            var preview = AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget(), cure: named);
            var r = Engine.Apply(s, command, R);
            Assert.True(r.Error == error && preview.Error == error, $"{at}: {error}, {r.Error}, {preview.Error}");
            met[$"{error}"] = met.GetValueOrDefault($"{error}") + 1;
            if (error != CommandError.None)
            {
                Assert.Same(s, r.State);
                Assert.Empty(r.Events);
                continue;
            }

            Assert.Equal(ended, r.Events.OfType<ConditionEnded>().Where(e => e.Reason == ConditionEndReason.Cured).Select(e => e.ConditionId));
            Assert.Equal(prone, r.Events.OfType<UnitStood>().SingleOrDefault() == new UnitStood(H, StandRoute.Free));
            Assert.Equal((hurt + healed, 0), (r.State.FindUnit(H)!.Hp, Pools.Current(R, r.State, H, "pool.second_wind")));
            Assert.Equal(StateDigest.Of(r.State), StateDigest.Of(Snapshot.Load(Snapshot.Save(r.State))));

            // What is left stays on in a fight. A tick runs it out, since it is Dazed, which lasts one turn, and says so: an end
            // without an event fails here.
            string[] left = [.. held.Except(ended).Except([Catalogue.Prone]).Order()];
            Assert.Equal(fight ? [] : left, r.Events.OfType<ConditionEnded>().Where(e => e.Reason == ConditionEndReason.Expired).Select(e => e.ConditionId));
            Assert.Equal(fight ? left : [], r.State.Effects
                .Where(e => e.Holder == H && e.EffectId != Conditions.ComposedId).Select(e => e.EffectId).Order());
            if (fight)
            {
                var shown = preview.Heal!;
                Assert.Equal((healed, chosen, prone), (shown.Healed, shown.Ends, shown.Stands));
                Assert.Equal(bled ? [Catalogue.Bleeding] : [], shown.Cures.ToArray());
            }

            string what = $"{(fight ? "fight" : "tick")}, {(hp == 31 ? "full" : "hurt")}, {(named is null ? "first" : "named")}: {(chosen is null ? "none" : "ends")}{(bled && named == Catalogue.Bleeding ? ", the heal ended it" : "")}";
            met[what] = met.GetValueOrDefault(what) + 1;
        }

        // Coverage only: 3 results and 15 kinds of accepted use. A change to the draws or the labels may move it.
        string told = string.Join("; ", met.Select(m => $"{m.Key}: {m.Value}"));
        Assert.True(met.Count == 18 && met.Values.All(n => n >= 5), told);
    }
}
