using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// What the experience and level-up tests share (M1-21f): the created Vanguard (unit 1, at (1,1) of the field) and foes worth a
/// share, on the shipped content with traits that kill out of turn.
/// </summary>
internal static class ExperienceKit
{
    /// <summary>At the end of a condition on its holder, 1,000 damage to unit 2.</summary>
    public const string Slay2 = "t.slay2";

    /// <summary>As <see cref="Slay2"/>, to units 2 and 3.</summary>
    public const string SlayBoth = "t.slay_both";

    /// <summary>As <see cref="Slay2"/>, to unit 2 and then to the hero.</summary>
    public const string SlayFoeThenHero = "t.slay_foe_then_hero";

    /// <summary>A condition that ends at its source's next turn start, or in the next tick out of combat.</summary>
    public const string Window = "test.cond.window";

    /// <summary>A condition that ends in the 20th tick out of combat, the last of a short rest.</summary>
    public const string Twenty = "test.cond.twenty";

    private static readonly DamageRoll Lethal = new([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 1000), [], 1000)], false);

    /// <summary>The shipped content with the three traits, <see cref="Window"/> and <see cref="Twenty"/>.</summary>
    public static readonly RulesContext K = RulesContext.Create(
        ContentLoader.Load(ItemFixtures.EditedRepository(
            EffectsEdit([Slays(Slay2, 2), Slays(SlayBoth, 2, 3), Slays(SlayFoeThenHero, 2, 1)]),
            ClassRecordKit.Append(
                "conditions/conditions.json",
                $$"""{"id": "{{Window}}", "polarity": "beneficial", "duration": [{"untilSourceTurnStart": true}]}""",
                $$"""{"id": "{{Twenty}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "outOfCombat": [{"turns": 20}]}"""),
            ConditionFixtures.EquivalenceRows(Window, Twenty))),
        hooks: HookRegistry.Core.With("test.slay", Slay),
        items: ItemFixtures.All);

    /// <summary>A foe with <paramref name="hp"/> of 60 HP, worth <paramref name="nominal"/> in a room that expects <paramref name="tenths"/>.</summary>
    public static Unit Worth(int id, int x, int y, int nominal, int tenths, int hp = 60) =>
        ToughFoe(id, x, y) with { Hp = hp, Share = new ExperienceShare(nominal, tenths) };

    /// <summary>The created Vanguard, with a longsword, and <paramref name="foes"/>, out of combat.</summary>
    public static GameState Calm(ulong seed, int experience = 0, Unit? hero = null, params Unit[] foes) =>
        Arm(K, GameState.Create(ClassFixtures.Field, [hero ?? Vanguard(Press), .. foes], seed, hero: H), H, Longsword)
            with { Experience = experience };

    /// <summary><see cref="Calm"/> in a fight on the hero's turn, each foe exposed.</summary>
    public static GameState Fight(ulong seed, int experience = 0, Unit? hero = null, params Unit[] foes)
    {
        var s = InFight(Calm(seed, experience, hero, foes), [H, .. foes.Select(f => f.Id)]);
        return foes.Aggregate(s, (now, foe) => Effects.Effects.Apply(now, AbilityFixtures.Exposed, foe.Id, new EffectSource(foe.Id)));
    }

    /// <summary><paramref name="s"/> with <paramref name="condition"/> on <paramref name="unit"/>, of its own making.</summary>
    public static GameState Hold(GameState s, UnitId unit, string condition, int? value = null) =>
        Conditions.Conditions.Insert(K, s, condition, unit, new EffectSource(unit), new ConditionInsert(Value: value)).Next;

    /// <summary><paramref name="s"/> with 1,000 damage dealt to <paramref name="unit"/>, by <see cref="Harm.Deal"/> and no more.</summary>
    public static GameState Slain(GameState s, UnitId unit) => Harm.Deal(K, s, unit, Lethal).Next;

    /// <summary>A command of <paramref name="rules"/> (<see cref="K"/>), which must be accepted.</summary>
    public static StepResult Do(GameState s, Command command, RulesContext? rules = null)
    {
        var r = Engine.Apply(s, command, rules ?? K);
        return r.Ok ? r : throw new InvalidOperationException($"{command} was refused with {r.Error}.");
    }

    /// <summary>The answer to the pending level-up, by the id of the pick.</summary>
    public static StepResult Pick(GameState s, string id, RulesContext? rules = null)
    {
        var pending = s.Pending ?? throw new InvalidOperationException("No level-up is pending.");
        var hero = s.FindUnit(pending.Unit)!;
        var row = ClassModel.Classes.Of(rules ?? K, hero)!.Ladder.Single(r => r.Level == hero.Stats.Level + 1);
        return Do(s, new AnswerDecisionCommand(pending.Id, row.Options.IndexOf(id)), rules);
    }

    /// <summary>A move of the hero to the west, whose settle out of combat asks about a level that is owed.</summary>
    public static StepResult Settled(GameState s, RulesContext? rules = null) => Do(s, new MoveCommand(H, Direction.W), rules);

    /// <summary>Every share that <paramref name="events"/> pay, in order.</summary>
    public static PaidShare[] PaidIn(IEnumerable<GameEvent> events) => [.. events.OfType<ExperienceGained>().SelectMany(e => e.Shares)];

    private static string Slays(string id, params int[] units) =>
        $$"""{"id": "{{id}}", "kind": "trait", "triggers": [{"on": "conditionEnded", "scope": "holder", "do": [{"hook": "test.slay", "args": [{{string.Join(", ", units.Select(u => $"\"{u}\""))}}]}]}]}""";

    private static GameState Slay(HookContext ctx)
    {
        var s = ctx.State;
        foreach (string id in ctx.Args)
        {
            if (s.Ended is null && s.FindUnit(new UnitId(int.Parse(id, System.Globalization.CultureInfo.InvariantCulture))) is { } unit)
            {
                (var harm, s) = Harm.Deal(ctx.Rules, s, unit.Id, Lethal);
                foreach (var e in harm.Events)
                {
                    ctx.Emit(e);
                }
            }
        }

        return s;
    }
}
