using System.Collections.Immutable;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;

namespace Dungeon.Core.Tests;

// The classes share their names with their namespaces, so name them explicitly inside this namespace.
using Conditions = Dungeon.Core.Conditions.Conditions;
using Effects = Dungeon.Core.Effects.Effects;

/// <summary>
/// The scene and rules of the wait-tick and short-rest tests (M1-18b): two hurt party units, an enemy behind a wall, the
/// repository's content with a few timed conditions, and one-trigger effects that interrupt a tick or count firings.
/// </summary>
internal static class RestFixtures
{
    public static readonly UnitId Hero = new(1);
    public static readonly UnitId Ally = new(2);
    public static readonly UnitId Foe = new(3);

    /// <summary>The repository's Bleeding: valued, <c>turns:3</c>, cured by a heal.</summary>
    public const string Bleeding = "cond.bleeding";

    /// <summary>Beneficial, <c>turns:3</c>.</summary>
    public const string Three = "test.cond.three";

    /// <summary>Minor, out of combat <c>turns:20</c> (harmful: a beneficial condition lasts at most 10 turns, CO 5.3).</summary>
    public const string Twenty = "test.cond.twenty";

    /// <summary>Minor, speed 0, out of combat <c>turns:20</c>: its holder's moves are waits.</summary>
    public const string Held = "test.cond.held";

    /// <summary>Minor, <c>untilRest</c>, cured by a heal.</summary>
    public const string Sore = "test.cond.sore";

    /// <summary>Beneficial, <c>untilSourceTurnStart</c>: on its own source it ends in a tick's turn-start steps.</summary>
    public const string Window = "test.cond.window";

    /// <summary>Any condition's end fires <c>test.count</c>, which changes nothing: count its <see cref="HookFired"/>.</summary>
    public const string Count = "t.count";

    /// <summary>The end of the holder's <see cref="Three"/> moves the foe into the party's sight, to (3,0).</summary>
    public const string Reveal3 = "t.reveal3";

    /// <summary>As <see cref="Reveal3"/>, at the end of the holder's <see cref="Twenty"/>.</summary>
    public const string Reveal20 = "t.reveal20";

    /// <summary>The end of a holder's condition begins a fight, held before round 1.</summary>
    public const string Fight = "t.fight";

    /// <summary>As <see cref="Fight"/>, then 1,000 damage to the hero (out of combat, damage would stop at 1 HP).</summary>
    public const string KillHero = "t.kill_hero";

    /// <summary>The end of a holder's condition raises a pending shrine decision.</summary>
    public const string Pend = "t.pend";

    /// <summary>Each <see cref="TickAdvanced"/> fires <c>test.count</c>.</summary>
    public const string Tick = "t.tick";

    /// <summary>Each <see cref="RestCompleted"/> fires <c>test.count</c>.</summary>
    public const string Done = "t.done";

    /// <summary>Each <see cref="RestCompleted"/> begins a fight, held before round 1.</summary>
    public const string DoneFight = "t.done_fight";

    /// <summary>Each <see cref="RestCompleted"/> adds 1 coin if armour may change as it is dispatched.</summary>
    public const string DoneOpen = "t.done_open";

    /// <summary>+5 to the holder's Medicine rest bonus, trained or not.</summary>
    public const string Healer = "t.healer";

    /// <summary>A unit pool of 1 that a rest refills.</summary>
    public const string RestPool = "pool.rest";

    /// <summary>A unit pool of 1 that a fight's start refills.</summary>
    public const string FightPool = "pool.fight";

    // The rule event on TickAdvanced.
    private const string TickEvent = "test.tick";

    // The rule event on RestCompleted.
    private const string DoneEvent = "test.done";

    private static readonly HookRegistry Hooks = HookRegistry.Core
        .With("test.count", ctx => ctx.State)
        .With("test.reveal", Reveal)
        .With("test.fight", BeginFight)
        .With("test.kill_hero", BeginFightAndKillHero)
        .With("test.pend", RaiseDecision)
        .With("test.open", CountOpenWindow);

    private static readonly string[] EffectRecords =
    [
        Trigger(Count, "conditionEnded", "any", "test.count"),
        Trigger(Reveal3, "conditionEnded", "holder", "test.reveal", Three),
        Trigger(Reveal20, "conditionEnded", "holder", "test.reveal", Twenty),
        Trigger(Fight, "conditionEnded", "holder", "test.fight"),
        Trigger(KillHero, "conditionEnded", "holder", "test.kill_hero"),
        Trigger(Pend, "conditionEnded", "holder", "test.pend"),
        Trigger(Tick, TickEvent, "any", "test.count"),
        Trigger(Done, DoneEvent, "any", "test.count"),
        Trigger(DoneFight, DoneEvent, "any", "test.fight"),
        Trigger(DoneOpen, DoneEvent, "any", "test.open"),
        $$"""{"id": "{{Healer}}", "kind": "trait", "modifiers": [{"target": "medicineRestBonus", "add": 5}]}""",
    ];

    private static readonly string[] ConditionRecords =
    [
        $$"""{"id": "{{Three}}", "polarity": "beneficial", "duration": [{"turns": 3}]}""",
        $$"""{"id": "{{Twenty}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}], "outOfCombat": [{"turns": 20}]}""",
        $$"""{"id": "{{Held}}", "polarity": "harmful", "tier": "minor", "modifiers": [{"target": "speed", "zero": true}], "duration": [{"turns": 1}], "outOfCombat": [{"turns": 20}]}""",
        $$"""{"id": "{{Sore}}", "polarity": "harmful", "tier": "minor", "cures": ["heal"], "duration": [{"untilRest": true}]}""",
        $$"""{"id": "{{Window}}", "polarity": "beneficial", "duration": [{"untilSourceTurnStart": true}]}""",
    ];

    /// <summary>The repository content with the fixture's effects, conditions and unit pools, its hooks and its rule events.</summary>
    public static readonly RulesContext Rules = RulesContext.Create(
        ContentLoader.Load(ItemFixtures.EditedRepository(
            ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", EffectRecords) + "]}"),
            ("conditions/conditions.json", AddConditions),
            ConditionFixtures.EquivalenceRows(Three, Twenty, Held, Sore, Window))),
        items: ItemFixtures.All,
        events:
        [
            .. RuleEvents.Core,
            RuleEvent.Of<TickAdvanced>(TickEvent, _ => Hero),
            RuleEvent.Of<RestCompleted>(DoneEvent, _ => Hero),
        ],
        hooks: Hooks,
        pools: [new(FightPool, RefillTag.Fight, _ => 1), new(RestPool, RefillTag.Rest, _ => 1)]);

    /// <summary>
    /// Out of combat: the hero (5 HP) and the ally (4 HP, Wisdom 2, trained in Medicine), both level 1 with 17 maximum HP,
    /// and the foe (9 HP), which a wall hides from both.
    /// </summary>
    public static GameState Scene() =>
        GameState.Create(
            GridMap.Parse(".....", ".....", "#####", "....."),
            [
                Fixtures.U(1, 0, 0) with { Hp = 5 },
                Fixtures.U(2, 1, 0) with
                {
                    Hp = 4,
                    Stats = Fixtures.Stats with { Abilities = new Abilities(0, 0, 0, 0, 2, 0), TrainedSkills = [Skill.Medicine] },
                },
                new Unit(Foe, new GridPos(1, 3), Faction.Enemy, [], Fixtures.EnemyStats, 9),
            ],
            7,
            hero: Hero);

    /// <summary><paramref name="s"/> with <paramref name="condition"/> on <paramref name="unit"/>, which is also its source.</summary>
    public static GameState Hold(GameState s, UnitId unit, string condition, int? value = null) =>
        Conditions.Insert(Rules, s, condition, unit, new EffectSource(unit), new ConditionInsert(Value: value)).Next;

    /// <summary><paramref name="s"/> with the effect <paramref name="effect"/> on <paramref name="unit"/>.</summary>
    public static GameState Give(GameState s, UnitId unit, string effect) =>
        Effects.Apply(s, effect, unit, new EffectSource(unit));

    // A trait with one trigger on `on` (scope `scope`) running `hook` with `args`.
    private static string Trigger(string id, string on, string scope, string hook, params string[] args) =>
        $$"""{"id": "{{id}}", "kind": "trait", "triggers": [{"on": "{{on}}", "scope": "{{scope}}", "do": [{"hook": "{{hook}}", "args": [{{string.Join(", ", args.Select(a => "\"" + a + "\""))}}]}]}]}""";

    // The repository's conditions file with the fixture's records first.
    private static string AddConditions(string text)
    {
        const string open = "\"conditions\": [";
        int at = text.IndexOf(open, StringComparison.Ordinal) + open.Length;
        return text.Insert(at, string.Join(", ", ConditionRecords) + ", ");
    }

    // Hooks read ctx.Rules: Rules is still being built when they are registered.
    private static GameState Reveal(HookContext ctx)
    {
        if (((ConditionEnded)ctx.Event).ConditionId != ctx.Args[0])
        {
            return ctx.State;
        }

        var foe = ctx.State.FindUnit(Foe)!;
        return ctx.State with { Units = ctx.State.Units.Replace(foe, foe with { Pos = new GridPos(3, 0) }) };
    }

    private static GameState BeginFight(HookContext ctx)
    {
        var (events, next) = Turns.BeginCombat(ctx.Rules, ctx.State);
        EmitAll(ctx, events);
        return next;
    }

    private static GameState BeginFightAndKillHero(HookContext ctx)
    {
        var lethal = new DamageRoll([new PartRoll(new DamagePart(DamageType.Slashing, 0, 0, 1000), [], 1000)], false);
        var (harm, next) = Harm.Deal(ctx.Rules, BeginFight(ctx), Hero, lethal);
        EmitAll(ctx, harm.Events);
        return next;
    }

    private static GameState RaiseDecision(HookContext ctx)
    {
        var s = ctx.State;
        var decision = new PendingDecision(
            new DecisionId(s.NextDecisionId), Hero, DecisionKind.ShrineBoon, [0, 1, 2], s.FindUnit(Hero)!.Pos);
        return s with { Pending = decision, NextDecisionId = s.NextDecisionId + 1 };
    }

    private static GameState CountOpenWindow(HookContext ctx) =>
        Inventory.ArmourChangeAllowed(ctx.State) ? ctx.State with { Coin = ctx.State.Coin + 1 } : ctx.State;

    private static void EmitAll(HookContext ctx, ImmutableArray<GameEvent> events)
    {
        foreach (var e in events)
        {
            ctx.Emit(e);
        }
    }
}
