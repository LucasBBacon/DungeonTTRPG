# M1-20d Press and Hew Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a Vanguard holds Hew and Press. When its attack hits, it may pay one Technique for 1d4 more damage of the weapon's type, or to push the target 1 square; a Cleave's own hit asks again; and off its turn it can be set to spend one only when that could kill.

**Architecture:** the choice at step 7 of the weapon pipeline exists since M1-16b. This step makes what it buys act. A taken charge's damage parts join the hit's own at step 8 (`WeaponAttack.ChargeDamage`), so one roll, one crit and one trip through the resistances serve both. Press is the forced part it already was, with a size limit read off the `techniquePush` mark. `Damage.Bounds` gives the least and the most a hit can deal, and the new policy `ifKills` compares both with the target's HP. A Cleave's hit gets its own step 7 by suspending on the frame a Cleave's reaction window already uses, so the save keeps its shape.

**Tech Stack:** C# 12 / .NET 8 (`src/Core`), xUnit (`tests/Core.Tests`), JSON content, a Godot 4 C# client (`dungeon-ttrpg/`, not touched).

**Base:** branch `m1-20d-press-and-hew`, from `7fc07d5`. Rules 39 → **40**; save stays **27**; `GenVersion` stays 1. Core.Tests 9,457 → **9,546**; Analyzers.Tests 308, unchanged.

**Split of M1-20, seven PRs:** 20a-1, 20a-2, 20b and 20c are merged. **20d (this plan, 8 tasks): Press and Hew. It ticks no Done-when box: it closes carries.** 20e: Empower. 20f: Momentum and the close (box 3). The split holds: Press is granted without Empower, and the Cleave's step 7 fits in one task.

**Prototype:** Tasks 1 to 7 were built in order in a scratch clone of `7fc07d5`, one commit a task. The code and tests below come from those commits. The solution build and Core.Tests ran at every commit; the rest of the verification set and all the mutations ran at Task 7's commit, so the failure counts are those of the finished code, and at an earlier task's commit there may be fewer. Task 8 was not run: it changes documents. In one of the many Core.Tests runs, at Task 6's commit, the test host died with an internal error of the .NET runtime (exit code 0x80131506, "Test Run Aborted") before any test failed; the same build then passed five times in a row. The Windows event log has the same fault on 2026-12-24, before this work began, so it is not this step's; its cause is not known. If you see that, run the tests again and report it.

**Spec** (under `docs/superpowers/specs/` unless said otherwise):

| Short | File | Sections |
|---|---|---|
| VG | `2026-11-18-vanguard-class-design.md` | 3.3 (D1), 6.4, 6.5, 7.13, 13.1 |
| W | `2026-11-17-weapons-design.md` | 7.2, 7.5, 7.6 |
| CL | `2026-11-17-classes-concepts-design.md` | 8.3 |
| RM, RMR | `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/README.md` | M1-20; the M1-20a-1 to M1-20c notes |

## Global Constraints

- **Analyzers DUN001-DUN012 and warnings are errors** in `src/Core`: no `float`/`double`/`decimal`, no `System.Random`, no `Dictionary` or `HashSet`, no `GetHashCode`, no signed `/`, ordinal string compares and sorts only, `checked` arithmetic, no `#pragma`. Every public member has an XML doc comment.
- **Versions:** `RulesVersion.Current` becomes 40 once, in Task 3; Tasks 5 and 6 only add a clause to its text. `Snapshot.CurrentVersion` stays 27: no saved record gains or loses a field.
- **Append only:** `OnHitPolicy.IfKills` is appended after `Always`. Policies are saved by name.
- **An ability joins `grants` only in the commit in which it acts,** or after it. Hew acts from Task 1 and Press from Task 2; both are granted in Task 3.
- **Refusals come before payment. Nothing is read from the class id. Loaders refuse hostile content.**
- **Texts in the tasks are exact.**
- **Diffs** have no context lines: each hunk gives the old lines, then the new. `===` names the file. Line numbers are those before the task; find each hunk by its old text. A line of more than 400 characters is cut to the part that changes, and `…` marks the cut: change only that part.
- **Line endings:** the repository is LF (`.gitattributes`: `* text=auto eol=lf`), without a BOM: new files are LF. A few files of an old working copy are still CRLF on disk (`content/README.md`, `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/m2-full-run.md`, the VG and W specs). Keep each file's encoding and line endings as you find them. Set `PYTHONIOENCODING=utf-8` for any Python.
- **Generated files are never edited by hand:** `src/Core/Content/ContentHashes.g.cs`, `src/Core/Random/StreamHandles.g.cs`, `content/naming/*.json`.
- **No file under `dungeon-ttrpg/` changes.** Nothing forces one: there is no new event, and `DecisionPanel` already shows any `OnHit` decision. Above all, never touch `dungeon-ttrpg/addons/godot_ai`, which holds the owner's uncommitted changes. Stage explicit paths only; never `git add -A`, `git add .` or `git commit -a`; never stash or restore.
- Wait for another `dotnet` process rather than killing it. Stop only programs you started.
- No document may say that the owner approved a point of this plan. Where a call rests on an older owner ruling, say which.
- Every commit message ends with `Co-Authored-By: <the implementer's own model> <noreply@anthropic.com>`; each commit command below carries it as a second `-m`.

### The verification set

Every task ends with this, from the repository root. The expected Core.Tests count is given in the task.

```bash
dotnet run --project src/Sim -- content-hashes      # "Wrote ContentHashes.g.cs: ..."
dotnet run --project src/Sim -- stream-handles      # "Wrote StreamHandles.g.cs from 42 stream rows."
dotnet build Dungeon.sln                            # 0 Warning(s), 0 Error(s)
dotnet test tests/Core.Tests --no-build             # Failed: 0, Passed: <the task's count>
dotnet test tests/Analyzers.Tests --no-build        # Failed: 0, Passed: 308
grep -rnE "IsWalkable|CheckStep|\.Step\(" dungeon-ttrpg/scripts   # no output, exit code 1
dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental   # 0 Warning(s), 0 Error(s)
dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj             # must FAIL with "error DUN001"
```

After the commit, run the two generators again, then `git diff --exit-code -- . ':!dungeon-ttrpg/addons/godot_ai'`: exit code 0. After Task 3, also `dotnet run --project src/Sim -- name-list`: "Wrote 2897 entries and 344 retired names", with no diff.

| After task | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
|---|---|---|---|---|---|---|---|---|
| Core.Tests | 9,474 | 9,485 | 9,494 | 9,497 | 9,518 | 9,538 | 9,546 | 9,546 |
| manifest hash begins | `b6fa098d` | `b6fa098d` | `b79459b9` | `b79459b9` | `b79459b9` | `b79459b9` | `b79459b9` | `b79459b9` |

The display hash stays `1adbb6da…` and the generation hash `364abe53…` in every task, and `StreamHandles.g.cs` never moves. A prefix that differs means that a byte of the content differs from the prototype: find out which before going on.

A **mutation check** makes one change to the code, sees the named tests fail, and undoes it. A mutation that fails no test is reported, not dropped.

## Review Focus

Inputs that are likely to bite and that ordinary tests would miss. Each has its own guard, in the task that owns it.

| # | Failure | Test | Task |
|---|---|---|---|
| 1 | A Technique is paid for nothing: the target is immune to Hew's damage, or too large for Press; on a Cleave's hit too, whose target is another unit | `HewTests.A_damage_charge_is_offered_unless_the_target_is_immune_to_all_of_it`; `PressTests.Press_is_offered_on_a_target_at_most_one_size_larger`; `CleaveChoiceTests.The_Cleaves_questions_are_judged_on_the_unit_it_hit` | 1, 2, 6 |
| 2 | A weapon's own charge stands in the same walk as the Techniques: both join one hit, or `ifKills` stops at a charge that deals nothing | `TechniqueChoiceTests.A_gear_charge_and_a_Technique_never_join_one_hit`; `KeepBackTests.Under_ifKills_Keep_Back_is_never_spent` | 3, 5 |
| 3 | The target's HP stands above a maximum that an effect lowered, so `ifKills` reads too much HP and lets a kill go | `IfKillsTests.HP_over_the_maximum_counts_as_the_maximum` | 5 |
| 4 | The game is saved between the Cleave's hit and its answer, and the first target is already dead | `CleaveChoiceTests.A_save_at_the_Cleaves_question_goes_on_the_same` | 6 |
| 5 | The Cleave's charge kills the last foe: the fight ends while the attack still has to close | `CleaveChoiceTests.The_last_foe_may_fall_to_the_Cleaves_charge` | 6 |

## Lead decisions (plan calls)

Every call here is **decided by the lead under the owner's standing delegation**. The owner has not ruled on what a call decides, and each can still be changed. Three calls rest on older owner rulings and decide only what those left open:

- **Call 6** keeps M1-16b's owner answer 7: at most one `onHit` ability per hit, provisional until this reread.
- **Call 7** applies Q5, which the owner promoted to binding in M1-16e: W 7.5 is followed literally, so a taken `onHit` is paid before the damage roll. Only "never refunded" is the lead's.
- **Call 9** measures M1-16e's owner answer 21: `ifKills` takes the charge "only when its own damage could turn the hit into a kill".

1. **Hew's damage is one more part of the same hit.** It is rolled after the hit's own parts, in one `DamageRolled`, doubled by the same crit, and goes through the resistances on its own (VG 6.5: "a separate damage part"). Its type is that of the weapon part, also for an unarmed or natural attack. *If wrong:* one method, `ChargeDamage`, and a rules version.
2. **A charge of damage alone is void only when the target is immune to every part of it.** On a resisting target it is offered: it still deals at least 1. *If wrong:* one condition in `ChargeVoid`.
3. **The size limit is a Technique's, read off the mark.** A gear push without the mark keeps none, as Thunderous and Keep Back have it today. The weapon's own Push verb already had the limit; both now read one test. *If wrong:* one line in `StepTenOf`.
4. **The converse check is built.** `content.VG33.TechniquePush` also fails a class option's `onHit` ability whose non-verb push lacks the mark, since the limit would silently not apply (left open by M1-20a-2). An option ability of another cost is left alone: the loader allows the mark on an `onHit` ability only. *If wrong:* delete one loop.
5. **Hew and Press are granted together, in Task 3, after both act.** Two grants would turn the same forty-odd tests over twice. *If wrong:* nothing in play; the tests change twice.
6. **At most one `onHit` charge of any kind per hit,** gear or Technique (M1-16b owner answer 7, provisional, read again here with real Techniques and kept; VG 6.4 rule 2 itself caps Techniques only). *If the answer changes:* the answer path would ask again after a take, and `ChargeDamage`, `StepTenOf` and the save slot would take a list: a task of its own.
7. **Paid at step 7, before the damage is rolled, and never refunded** (paid first: M1-16e's promoted call Q5, binding; the reread it left to M1-20 changes nothing). A hit that would have killed anyway wastes the Technique. *If the owner changes Q5:* the payment moves behind the roll, and the question would show what the roll was.
8. **Under `always`, the first charge in id order is taken:** Hew before Press. So off its turn a hero never takes Press while Hew can be paid and would act; choosing comes with `ask` (M1-25). *If wrong:* a preference list, which is a saved field.
9. **`ifKills` asks "could the charge make the kill?"** It takes the first charge it can pay whose own damage may matter: the hit's least damage leaves the target standing, and its greatest with the charge does not. It knows the crit. It reads bounds, not odds, so it can spend a Technique and not kill. A push's collision, a Cleave or a rider is not counted. *Alternative refused:* "only when the kill is certain", which on a 1d4 is almost never. *If wrong:* one method, `CouldKill`.
10. **`ifKills` never takes a charge that deals nothing,** so never Press or Keep Back (Keep Back: carried from M1-16e-3), nor one the target is immune to. Thunderous never gets that far: it applies a condition, so a reaction skips it under every policy (VG 6.4 rule 5). For Press this goes beyond the carry: its push can collide for 2, and that is damage of the push, not of the charge; counting it would need the step-10 plan inside `CouldKill`. *If wrong:* the same method.
11. **`OnHitPolicy` is its own enum,** not a fifth of AB 7.3's reaction modes; this settles a note left by M1-11. `ask` stays M1-25's. A foe still has no policy but `never`, at the command and at the load. *If wrong:* a rename.
12. **A Cleave's hit has its own step 7** (carried from M1-16c-2 and 16e). W 7.5 sends a Cleave back to step 2, and VG 6.4 counts by the hit, so two hits may take two Techniques. The user is asked on its own turn only. Only abilities the unit holds are offered: a weapon's own grants never act on a Cleave, as before. Off its turn nothing more is spent on a Cleave, whatever the policy. This narrows an earlier lead's call (M1-16d-2, call 26: "no charge, on any turn") to other units' turns. For that one hit it departs from W 7.5 step 7 and VG 6.4 rule 5, by which the policy would apply; the rest is carried to M1-23, with a box. *If wrong:* the call in `CleaveStruck` goes, and the frame check goes back.
13. **No new saved field; save stays 27.** The question is an on-hit frame that names the second target in `Secondary` and carries the first hit's Exploit dice in `PrimaryExploit`, two fields that a Cleave's reaction window already uses. A load checks it: the second target is in the state and not of the user's side, and the user holds the candidate. The answer checks what a load cannot, having no rules: that the user made a Cleave this turn. A file of version 27 may now hold `IfKills` and an on-hit frame with `secondary`; a build of rules 39 refuses both as format errors; this build takes every save of version 27. *If wrong:* save 28 and one field.
14. **What the attack's own record adds to a Cleave is carried to M1-22, with a box** (critic S4). No M1 record of a weapon attack has damage, effects or a push of its own, so there is nothing real to design against. Until then such parts stay with the first target, which a test on a fixture record pins (`CleaveChoiceTests.The_records_own_parts_stay_with_the_primary`). *If wrong:* one method, `CleaveRecord`.
15. **The preview shows the attack with every charge declined** and says nothing of what a charge would add (M1-16's box 3; M1-16d-2 call 27: "as if the policy were `never`"). Task 7 proves it. So the exactness bound that the synthesis asked for (20d T1) is not extended: no preview holds a charge's parts. The numbers a player needs at the question are M1-25's. *If wrong:* one more preview line, with that screen.
16. **The texts of Hew and Press keep their figures, and a test ties them to the records** ("1d4", "1 square"; T6-M2 of M1-20a-1). Empower's "up to 2" is M1-20e's. *If wrong:* a string.

## Carries out

Each goes into its step's section in Task 8.

- **To M1-20e:** the grant of Empower edits the tests that Task 3 lists, once more, and its id sorts first of all; the helper that answers the questions is `TechniqueKit.Landed`; `ChargeVoid` and `CleaveRecord` are where a line that does nothing is refused and where a Cleave's line acts; "up to 2" is tied to its record.
- **To M1-20f:** a first hit that sets Momentum must set it inside `LandWeapon` before `Skewered` and `Cleaved`, since the Cleave may now suspend at its own step 7 and the use goes on in `ContinueOnHit` (critic B1). The Cleave's hit may then cash it in. Tested with a save at the Cleave's question.
- **To M1-21:** Practised Hand's free effect is that hit's Technique (VG 6.4 rule 3), so it takes the hit's one place, on a Cleave's hit too. With a Done-when box.
- **To M1-22:** a weapon attack record with damage, effects or a push of its own: does a Cleave carry them? With a Done-when box.
- **To M1-23:** foes' `ifKills` and the scorer's answer at a Cleave's question, with the three party-only refusals it already lifts; and a Cleave's hit off the user's own turn, which takes no charge under any policy (M1-16d-2 call 26, kept): this step applies the policy there or records why not. With two Done-when boxes.
- **To M1-25:** the question at step 7 says which hit it is about, and what the charge adds; the policy screen offers `ifKills`; the "will spend" line cannot say "will" under it. With a Done-when box.
- **To M2-03:** no check measures a gear charge's damage; the first property that grants such a charge brings one. With a Done-when box.
- **To M2-04:** the mark check does not hold that a feature lists the option, nor that the option spends `pool.techniques`.

## File map

The main files; each task lists all of its own.

| File | Holds | Task |
|---|---|---|
| `src/Core/Abilities/WeaponAttack.cs` | `ChargeDamage`, `ChargeVoid` (1); the size limit in `StepTenOf` (2) | 1, 2 |
| `src/Core/Abilities/Resolution.cs` | step 8 of a taken charge (1); `CouldKill` (5); the Cleave's step 7 (6) | 1, 5, 6 |
| `src/Core/Items/PropertyDefinition.cs` | a granted charge may deal damage | 1 |
| `src/Core/Validation/Checks/VanguardChecks.cs` | the converse of the mark check | 2 |
| `src/Core/Combat/ForcedMovement.cs` | the doc of the mark | 2 |
| `content/classes/classes.json`, `src/Core/Run/Versions.cs`, `src/Core/Content/ContentHashes.g.cs` | the grants; rules 40 (its text grows in 5 and 6); the hashes | 3 |
| `content/README.md` | what a charge and the class hold | 1, 3 |
| `src/Core/Damage/DamageFunction.cs` | `Bounds` | 4 |
| `src/Core/Abilities/AbilityDefinition.cs`, `src/Core/Engine/{Engine,Commands}.cs` | `OnHitPolicy.IfKills` and its command | 5 |
| `src/Core/State/GameState.cs`, `src/Core/Abilities/AbilityFrame.cs` | what a load accepts of the Cleave's question | 6 |
| `tests/Core.Tests/TechniqueKit.cs` (new) | the scenes of every Technique test, and `Landed`, which answers the questions | 1, 2, 5, 6 |
| `tests/Core.Tests/{HewTests,PressTests,TechniqueChoiceTests,DamageBoundsTests,IfKillsTests,CleaveChoiceTests,TechniqueReplayTests}.cs` (new) | the new tests | 1 to 7, in this order |

---

### Task 1: A taken charge deals its damage

**Files:**
- Modify: `content/README.md`, `src/Core/Abilities/Resolution.cs`, `src/Core/Abilities/WeaponAttack.cs`, `src/Core/Items/PropertyDefinition.cs`, `tests/Core.Tests/ClassLinkTests.cs`, `tests/Core.Tests/PropertyRecordTests.cs`, `tests/Core.Tests/TechniqueFieldTests.cs`
- Create: `tests/Core.Tests/HewTests.cs`, `tests/Core.Tests/TechniqueKit.cs`

**Interfaces:**
- Consumes: `DamagePart.FromWeapon` (M1-20a-1), `Damage.StepFor`, `LadderStep`.
- Produces:

```csharp
// Dungeon.Core.AbilityModel, WeaponAttack
internal static ImmutableArray<DamagePart> ChargeDamage(AttackPlan plan, AbilityDefinition charge);   // [] for a charge without damage
// Dungeon.Core.Tests, TechniqueKit
RulesContext R; Unit Vanguard(params string[] charges); GameState Scene(seed, hero, weapon, foe, third, params effects);
StepResult Attack(GameState s); GameState Hitting(make, wanted); StepResult Landed(rules, r, params string[] take);
DamageRoll RollOn(r, target); long Left(s); string[] Paid(r);
```

Nothing is granted yet: the tests give the hero the ability by hand.

- [ ] **Step 1: Write the failing tests.** `Landed` answers every question at step 7: it takes the ids it is given and declines the rest.

New file `tests/Core.Tests/TechniqueKit.cs`:

```csharp
using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// The scenes of the Technique tests (M1-20d): the created Vanguard (unit 1, Strength 3, at (1,1)) holding the Techniques a
/// test names and no other, on the shipped content and pools with the fixture effects of <see cref="EffectRecords"/> and the
/// ladder traits <c>t.&lt;flag&gt;</c>, against a tough foe (unit 2, at (2,1), exposed).
/// </summary>
internal static class TechniqueKit
{
    public const string Hew = "ability.vanguard.hew";
    public const string Press = "ability.vanguard.press";
    public const string Empower = "ability.vanguard.empower";
    public const string Pool = "pool.techniques";

    public const string Longsword = "item.weapon.longsword";
    public const string Greataxe = "item.weapon.greataxe";

    public static readonly UnitId H = new(1);
    public static readonly UnitId F = new(2);
    public static readonly UnitId X = new(3);

    /// <summary>A charge of 3 fire damage and nothing else, one Technique.</summary>
    public static readonly AbilityDefinition FireCharge = OnHitFixture with
    {
        Id = "test.onhit.fire", Pool = new PoolUse(Pool, 1), Effects = [], Damage = [new DamagePart(DamageType.Fire, 0, 0, 3)],
    };

    /// <summary><see cref="FireCharge"/> after a part of the weapon's type: 1d4 of it, then the fire.</summary>
    public static readonly AbilityDefinition MixedCharge = FireCharge with
    {
        Id = "test.onhit.mixed", Damage = [new DamagePart(default, 1, 4, 0, FromWeapon: true), new DamagePart(DamageType.Fire, 0, 0, 3)],
    };

    public static readonly RulesContext R = RulesContext.Create(
        ItemFixtures.Repository([.. EffectRecords([.. DamageIds.LadderFlags.Select(Trait)])]),
        abilities: [FireCharge, MixedCharge, AbilityFixtures.Opportunity()],
        items: ItemFixtures.All);

    // The trait `t.<flag>`, setting one ladder flag on its holder.
    private static string Trait(string flag) =>
        ContestKit.Def("t." + flag, "trait", $$"""{"target": "unit", "flag": "{{flag}}"}""");

    /// <summary>The created Vanguard holding <paramref name="charges"/> and no other Technique, whatever its class grants.</summary>
    public static Unit Vanguard(params string[] charges)
    {
        var made = ClassFixtures.Created(1, 1, 1);
        return made with
        {
            Abilities = [.. made.Abilities.Except([Hew, Press, Empower]).Concat(charges).Order(StringComparer.Ordinal)],
        };
    }

    /// <summary>
    /// <paramref name="hero"/>, armed with <paramref name="weapon"/> when given, the foe with <paramref name="effects"/>, and
    /// <paramref name="third"/> (unit 3, exposed) when given, in a fight on the hero's turn.
    /// </summary>
    public static GameState Scene(
        ulong seed, Unit hero, string? weapon = Longsword, Unit? foe = null, Unit? third = null, params string[] effects)
    {
        Unit[] units = [hero, foe ?? ToughFoe(2, 2, 1), .. third is null ? Array.Empty<Unit>() : [third]];
        var s = GameState.Create(ClassFixtures.Field, [.. units], seed, hero: H);
        s = weapon is null ? s : Arm(R, s, H, weapon);
        foreach (string effect in effects.Append(AbilityFixtures.Exposed))
        {
            s = Give(s, F, effect);
        }

        s = third is null ? s : Give(s, X, AbilityFixtures.Exposed);
        return InFight(s, [.. units.Select(u => u.Id)]);
    }

    /// <summary>The hero's attack on the foe: with the held weapon, or unarmed when the hand is empty.</summary>
    public static StepResult Attack(GameState s) =>
        Use(R, s, H, F, Weapons.Held(R, s, H, Hand.Main) is null ? AttackMode.Unarmed : null);

    /// <summary>The first state <paramref name="make"/> builds from a seed on which the hero's attack is a plain hit.</summary>
    public static GameState Hitting(Func<ulong, GameState> make, Func<StepResult, bool>? wanted = null) =>
        make(SeedWhere(make, Attack, wanted ?? PlainHit));

    /// <summary>
    /// <paramref name="r"/> with every step-7 question it ends on answered: a candidate in <paramref name="take"/> is taken, any
    /// other declined. The events are the whole use's, the answers' included.
    /// </summary>
    public static StepResult Landed(RulesContext rules, StepResult r, params string[] take)
    {
        Assert.True(r.Ok, r.Error.ToString());
        while (r.State.Pending is { Kind: DecisionKind.OnHit } pending)
        {
            var next = Engine.Apply(
                r.State,
                new AnswerDecisionCommand(pending.Id, take.Contains(r.State.Resolution!.Candidate) ? Resolution.Take : Resolution.Decline),
                rules);
            Assert.True(next.Ok, next.Error.ToString());
            r = new StepResult(next.State, [.. r.Events, .. next.Events], CommandError.None);
        }

        return r;
    }

    /// <summary>The one damage roll on <paramref name="target"/> (the foe by default).</summary>
    public static DamageRoll RollOn(StepResult r, UnitId? target = null) =>
        r.Events.OfType<DamageRolled>().Single(d => d.Target == (target ?? F)).Roll;

    public static long Left(GameState s) => Pools.Current(R, s, H, Pool);

    /// <summary>The ids of the abilities paid for in <paramref name="r"/>, the Attack included.</summary>
    public static string[] Paid(StepResult r) => [.. r.Events.OfType<AbilityCostPaid>().Select(p => p.AbilityId)];
}
```

New file `tests/Core.Tests/HewTests.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Charge damage (M1-20d Task 1; W 7.5 steps 7 and 8, VG 6.4, VG 6.5): a taken <c>onHit</c> charge is paid for, then its damage
/// parts are rolled after the hit's own, in the same hit; Hew's part takes the type of the weapon that hit.
/// </summary>
public class HewTests
{
    // The hit asked about, and the same hit with every charge declined.
    private static (StepResult Taken, StepResult Declined) Both(GameState s, string take)
    {
        var asked = Attack(s);
        Assert.Equal(take, asked.State.Resolution!.Candidate);
        return (Landed(R, asked, take), Landed(R, asked));
    }

    [Theory]
    [InlineData(Longsword, DamageType.Slashing)]
    [InlineData("item.weapon.rapier", DamageType.Piercing)]
    [InlineData("item.weapon.warhammer", DamageType.Bludgeoning)]
    [InlineData(null, DamageType.Bludgeoning)]
    public void Hew_adds_1d4_of_the_weapons_type_after_the_hits_own_damage(string? weapon, DamageType type)
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Hew), weapon));

        var (taken, declined) = Both(s, Hew);

        var (parts, own) = (RollOn(taken).Parts, RollOn(declined).Parts);
        var hew = parts[^1];
        Assert.Equal(new DamagePart(type, 1, 4, 0), hew.Part);
        Assert.InRange(Assert.Single(hew.Faces), 1, 4);

        // The hit's own parts come first, on the same draws.
        Assert.Equal(own.Length + 1, parts.Length);
        Assert.Equal(own.Select(p => (p.Part, p.Raw)), parts[..^1].Select(p => (p.Part, p.Raw)));
        Assert.Equal(declined.State.FindUnit(F)!.Hp - hew.Raw, taken.State.FindUnit(F)!.Hp);
        Assert.Equal((1, 2), (Left(taken.State), Left(declined.State)));
    }

    [Fact]
    public void A_critical_hit_doubles_Hews_die()
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Hew)), r => r.Ok && Rolled(r).Crit);

        var roll = RollOn(Landed(R, Attack(s), Hew));

        Assert.True(roll.Crit);
        Assert.Equal((new DamagePart(DamageType.Slashing, 1, 4, 0), 2), (roll.Parts[^1].Part, roll.Parts[^1].Faces.Length));
    }

    [Fact]
    public void Hew_comes_after_Exploit()
    {
        // A finesse weapon at advantage, rolled with Dexterity.
        var nimble = Vanguard(Hew);
        nimble = nimble with { Stats = nimble.Stats with { Abilities = nimble.Stats.Abilities with { Strength = 0, Dexterity = 3 } } };
        var s = Hitting(seed => Give(Scene(seed, nimble, "item.weapon.rapier"), H, KeenId));

        var r = Landed(R, Attack(s), Hew);

        int dice = Assert.Single(r.Events.OfType<ExploitApplied>()).Dice;
        Assert.Equal([(1, 8), (dice, 8), (1, 4)], RollOn(r).Parts.Select(p => (p.Part.Dice, p.Part.Sides)));
        Assert.All(RollOn(r).Parts, p => Assert.Equal(DamageType.Piercing, p.Part.Type));
    }

    /// <summary>W 7.5 step 7 before step 8: the price is paid before the damage is rolled, and a hit that kills anyway keeps it.</summary>
    [Fact]
    public void The_charge_is_paid_before_the_roll_and_is_not_refunded()
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Hew), foe: ToughFoe(2, 2, 1) with { Hp = 1 }));

        var (taken, declined) = Both(s, Hew);

        Assert.Single(declined.Events.OfType<UnitDied>());
        Assert.Single(taken.Events.OfType<UnitDied>());
        int paid = taken.Events.IndexOf(taken.Events.OfType<AbilityCostPaid>().Single(p => p.AbilityId == Hew));
        Assert.True(paid < taken.Events.IndexOf(taken.Events.OfType<DamageRolled>().Single()));
        Assert.Equal(1, Left(taken.State));
    }

    [Fact]
    public void A_part_with_its_own_type_keeps_it()
    {
        var s = Hitting(seed => Scene(seed, Vanguard(MixedCharge.Id)));

        var parts = RollOn(Landed(R, Attack(s), MixedCharge.Id)).Parts;

        Assert.Equal(
            [new DamagePart(DamageType.Slashing, 1, 4, 0), new DamagePart(DamageType.Fire, 0, 0, 3)], parts[^2..].Select(p => p.Part));
    }

    /// <summary>
    /// A charge that is damage alone is offered unless every part of it would deal nothing: the target is immune to all of its
    /// types. A resisted part still deals at least 1 (SM 8.3), so it is offered.
    /// </summary>
    [Theory]
    [InlineData(Hew, true)]
    [InlineData(Hew, false, "t.immune.slashing")]
    [InlineData(Hew, true, "t.immune.fire")]
    [InlineData(Hew, true, "t.resistant.slashing")]
    [InlineData("test.onhit.mixed", true, "t.immune.slashing")]
    [InlineData("test.onhit.mixed", true, "t.immune.fire")]
    [InlineData("test.onhit.mixed", false, "t.immune.slashing", "t.immune.fire")]
    public void A_damage_charge_is_offered_unless_the_target_is_immune_to_all_of_it(string charge, bool offered, params string[] traits)
    {
        var r = Attack(Hitting(seed => Scene(seed, Vanguard(charge), effects: traits)));

        Assert.Equal(offered ? charge : null, r.State.Resolution?.Candidate);
        Assert.Equal(offered, r.State.Pending is not null);
    }

    /// <summary>The resistance halves each part on its own, Hew's too (SM 9: parts go through the ladder one by one).</summary>
    [Fact]
    public void A_resistance_halves_Hew_apart_from_the_hit()
    {
        // Both parts odd and Hew's over 1, so half of each and half of their sum differ by 1.
        static GameState Make(ulong seed) => Scene(seed, Vanguard(Hew), effects: "t.resistant.slashing");
        static StepResult Act(GameState x) => Landed(R, Attack(x), Hew);
        static bool BothOdd(StepResult x) =>
            x.Events.OfType<DamageRolled>().SingleOrDefault()?.Roll is { Crit: false, Parts: [{ Raw: var a }, { Raw: 3 }] } && a % 2 == 1;
        var r = Act(Make(SeedWhere(Make, Act, BothOdd)));

        var dealt = Assert.Single(r.Events.OfType<DamageDealt>());
        long half = Math.Max(1, RollOn(r).Parts[0].Raw / 2) + Math.Max(1, RollOn(r).Parts[1].Raw / 2);
        Assert.Equal(half + 1, (RollOn(r).Parts[0].Raw + RollOn(r).Parts[1].Raw) / 2);
        Assert.Equal(60 - half, r.State.FindUnit(F)!.Hp);
        Assert.Equal(half, dealt.Total);
    }

    /// <summary>VG 6.4: a reaction attack takes one too, by the unit's policy. No question, and still paid before the roll.</summary>
    [Fact]
    public void An_opportunity_attack_under_always_adds_Hew()
    {
        var hero = Vanguard(Hew) with { OffTurnOnHit = OnHitPolicy.Always };
        GameState Make(ulong seed) => InFight(Scene(seed, hero), F, H);
        static StepResult Leave(GameState x) => Step(R, x, F, Direction.E);

        var r = Leave(Make(SeedWhere(Make, Leave, PlainHit)));

        Assert.Equal(AttackRole.Opportunity, Assert.Single(r.Events.OfType<AttackDeclared>()).Role);
        Assert.Equal(new DamagePart(DamageType.Slashing, 1, 4, 0), RollOn(r).Parts[^1].Part);
        Assert.Equal([Hew], Paid(r));
        Assert.Equal(1, Left(r.State));
        Assert.Null(r.State.Pending);
    }

    [Fact]
    public void A_miss_offers_nothing()
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Hew)), Missed);
        var r = Attack(s);
        Assert.Null(r.State.Pending);
        Assert.Equal(2, Left(r.State));
    }
}
```

```diff
=== tests/Core.Tests/ClassLinkTests.cs
@@ -19,2 +19,2 @@
-/// of play is that no unit holds one. A hand-built unit that does is another matter: a held Hew or Empower does nothing, and a
-/// held Press acts, since it is offered, paid and pushes
+/// of play is that no unit holds one. A hand-built unit that does is another matter: a held Empower does nothing, a held Hew
+/// deals its damage (<see cref="HewTests"/>), and a held Press is offered, paid and pushes
@@ -211,2 +211,2 @@
-    /// Hew has damage alone and Empower has nothing, and a charge with neither effect, save nor push is never offered: a hero
-    /// that holds them is never asked, pays nothing and plays as one that does not. M1-20d and 20e edit this.
+    /// Empower's record is empty, and a charge with no damage, effect, save or push is never offered: a hero that holds it is
+    /// never asked, pays nothing and plays as one that does not. M1-20e edits this.
@@ -214,4 +214,2 @@
-    [Theory]
-    [InlineData("ability.vanguard.hew")]
-    [InlineData("ability.vanguard.empower")]
-    public void A_held_Hew_or_Empower_does_nothing_yet(string id)
+    [Fact]
+    public void A_held_Empower_does_nothing_yet()
@@ -218,0 +217 @@
+        const string Id = "ability.vanguard.empower";
@@ -225 +224 @@
-        var with = Hit(Scene(seed, hero with { Abilities = [id, .. hero.Abilities] }));
+        var with = Hit(Scene(seed, hero with { Abilities = [Id, .. hero.Abilities] }));
```

```diff
=== tests/Core.Tests/PropertyRecordTests.cs
@@ -523 +523 @@
-    // M1-20a-1: damage loads on an onHit ability, and no taken charge deals it until M1-20d.
+    // M1-20d: a taken charge deals its damage, so damage alone is enough to act.
@@ -525,6 +525,10 @@
-    public void A_granted_charge_with_damage_parts_is_refused() =>
-        ClassRecordKit.RefusedSaying(
-            File, Member(Member(At("prop.thunderous"), "grants"), "ability"), "has damage parts",
-            ClassRecordKit.Swap(
-                "abilities/abilities.json", "\"effects\": [\"cond.dazed\"], \"forcedMovement\"",
-                "\"damage\": [{\"type\": \"fire\", \"flat\": 3}], \"effects\": [\"cond.dazed\"], \"forcedMovement\""));
+    public void A_granted_charge_may_deal_damage_and_nothing_else()
+    {
+        var set = ItemFixtures.RepositoryWith(ClassRecordKit.Swap(
+            "abilities/abilities.json", "\"forcedMovement\": [{\"kind\": \"push\", \"squares\": 1, \"verbSourced\": true}]",
+            "\"damage\": [{\"type\": \"fire\", \"flat\": 3}]"));
+
+        var charge = set.Find<AbilityDefinition>("ability.item.keep_back")!;
+        Assert.Equal<DamagePart>([new DamagePart(DamageType.Fire, 0, 0, 3)], charge.Damage.ToArray());
+        Assert.True(charge.Effects.IsEmpty && charge.ForcedMovement.IsEmpty && charge.Resolve is null);
+    }
```

```diff
=== tests/Core.Tests/TechniqueFieldTests.cs
@@ -17 +17,2 @@
-/// <c>weapon</c> (VG 6.5, Hew) and <c>techniquePush</c> (VG 3.3 D1, 8.3, 11). Nothing in play reads them yet.
+/// <c>weapon</c> (VG 6.5, Hew) and <c>techniquePush</c> (VG 3.3 D1, 8.3, 11). What they do in play is in
+/// <see cref="PatchUpTests"/> and <see cref="HewTests"/>.
```

- [ ] **Step 2: See them fail:** `dotnet test tests/Core.Tests`. Expected: 16 failures and 9,458 passes.
- [ ] **Step 3: Write the code.**

```diff
=== content/README.md
@@ -24 +24 @@
-…le or `averb`, an `onHit` ability record that has effects, a resolve or forced movement, and no damage parts until M1-20d (M1-20a-1); on a gear table (`armourMinor`, `armourMajor` or…
+…le or `averb`, an `onHit` ability record that has damage (M1-20d), effects, a resolve or forced movement; on a gear table (`armourMinor`, `armourMajor` or…
```

```diff
=== src/Core/Abilities/Resolution.cs
@@ -305 +305,2 @@
-    /// (<see cref="LandWeapon"/>) with the candidate as its charge: its forced parts join step 10, and its save or its
+    /// (<see cref="LandWeapon"/>) with the candidate as its charge: its damage joins step 8, paid for before the roll (W 7.5
+    /// step 7), its forced parts join step 10, and its save or its
@@ -1387 +1388,3 @@
-    /// ability (M1-16b-2 Task 17; M1-16e-3 Task 7) and joins steps 9 to 11: a charge with a <c>resolve</c> reserves the
+    /// ability (M1-16b-2 Task 17; M1-16e-3 Task 7) and joins steps 8 to 11: its damage parts are rolled after the plan's, in
+    /// the same hit and doubled by the same crit (<see cref="WeaponAttack.ChargeDamage"/>; M1-20d); a charge with a
+    /// <c>resolve</c> reserves the
@@ -1420 +1423,3 @@
-        (s, alive) = LandDamage(rules, s, use, target, result.Crit, events, plan.Parts);
+        (s, alive) = LandDamage(
+            rules, s, use, target, result.Crit, events,
+            charge is null ? plan.Parts : plan.Parts.AddRange(WeaponAttack.ChargeDamage(plan, charge)));
```

```diff
=== src/Core/Abilities/WeaponAttack.cs
@@ -1707,0 +1708,24 @@
+    /// <summary>
+    /// The damage parts the taken <c>onHit</c> <paramref name="charge"/> adds to a hit of <paramref name="plan"/> at W 7.5
+    /// step 8 (M1-20d; VG 6.5, Hew), in the record's order: a part of the weapon's type (<see cref="DamagePart.FromWeapon"/>)
+    /// takes the type of the plan's part 0, which is a weapon's, an unarmed strike's or a natural attack's alike; any other
+    /// part comes as stated. Empty when the charge has none.
+    /// </summary>
+    internal static ImmutableArray<DamagePart> ChargeDamage(AttackPlan plan, AbilityDefinition charge)
+    {
+        ArgumentNullException.ThrowIfNull(plan);
+        ArgumentNullException.ThrowIfNull(charge);
+        if (charge.Damage.IsDefaultOrEmpty)
+        {
+            return [];
+        }
+
+        var parts = ImmutableArray.CreateBuilder<DamagePart>(charge.Damage.Length);
+        foreach (var part in charge.Damage)
+        {
+            parts.Add(part.FromWeapon ? part with { Type = plan.Source.Type, FromWeapon = false } : part);
+        }
+
+        return parts.MoveToImmutable();
+    }
+
@@ -1711 +1735,2 @@
-    /// and none of its forced parts contributes (<see cref="ForcedMovement.Contributes"/>) to the step-10 plan of
+    /// the target is immune to every damage part it has (<see cref="ChargeDamage"/>; M1-20d; a part that is not immune deals at
+    /// least 1), and none of its forced parts contributes (<see cref="ForcedMovement.Contributes"/>) to the step-10 plan of
@@ -1725,0 +1751,8 @@
+        foreach (var part in ChargeDamage(plan, charge))
+        {
+            if (Dungeon.Core.Damage.Damage.StepFor(rules, s, target, part) != LadderStep.Immune)
+            {
+                return false;
+            }
+        }
+
```

```diff
=== src/Core/Items/PropertyDefinition.cs
@@ -454,2 +454,2 @@
-/// table or <c>averb</c>, one naming no <c>onHit</c> ability record, one with damage parts (until M1-20d), or one with
-/// no effects, resolve or forced movement; on a gear table (<c>armourMinor</c>, <c>armourMajor</c>, <c>shieldMinor</c>), one naming no self ability (missing,
+/// table or <c>averb</c>, one naming no <c>onHit</c> ability record, or one with
+/// no damage, effects, resolve or forced movement; on a gear table (<c>armourMinor</c>, <c>armourMajor</c>, <c>shieldMinor</c>), one naming no self ability (missing,
@@ -516,3 +516,2 @@
-    // M1-16e-3 lead's call 18; Critic N5: a weapon-table (or averb) grant is an onHit ability record that acts (effects, a
-    // resolve or forced movement), so a grant can never be offered and do nothing. Until M1-20d it has no damage parts: no
-    // taken charge deals them, so the charge would be paid and its damage dropped (M1-20a-1). M1-17f-1 lead's
+    // M1-16e-3 lead's call 18; Critic N5: a weapon-table (or averb) grant is an onHit ability record that acts (damage,
+    // M1-20d; effects, a resolve or forced movement), so a grant can never be offered and do nothing. M1-17f-1 lead's
@@ -551,6 +550,2 @@
-        if (!record.Damage.IsDefaultOrEmpty)
-        {
-            throw new ContentLoadException(FileName, at, $"\"{ability}\" has damage parts; a granted charge deals none until M1-20d.");
-        }
-
-        if (record.Effects.IsDefaultOrEmpty && record.Resolve is null && record.ForcedMovement.IsEmpty)
+        if (record.Damage.IsDefaultOrEmpty && record.Effects.IsDefaultOrEmpty && record.Resolve is null
+            && record.ForcedMovement.IsEmpty)
```

- [ ] **Step 4: Run the verification set.** Expected Core.Tests: **9,474**; no hash moves.
- [ ] **Step 5: Mutation checks.** Each fails, then is undone:

| Change | Failures | Named test |
|---|---|---|
| `LandWeapon` passes the plan's parts alone | 12 | `HewTests.Hew_adds_1d4_of_the_weapons_type_after_the_hits_own_damage` |
| `ChargeDamage` leaves the part's placeholder type | 4 | `HewTests.Hew_adds_1d4_of_the_weapons_type_after_the_hits_own_damage` |
| `ChargeVoid` does not count damage | 54 | `HewTests.A_damage_charge_is_offered_unless_the_target_is_immune_to_all_of_it` |
| `ChargeVoid` does not read immunity | 3 | `HewTests.A_damage_charge_is_offered_unless_the_target_is_immune_to_all_of_it` |
| a resisted charge counts as void | 4 | `HewTests.A_damage_charge_is_offered_unless_the_target_is_immune_to_all_of_it` |
| a granted charge of damage alone is refused | 1 | `PropertyRecordTests.A_granted_charge_may_deal_damage_and_nothing_else` |

- [ ] **Step 6: Commit.**

```bash
git add content/README.md src/Core/Abilities/Resolution.cs src/Core/Abilities/WeaponAttack.cs src/Core/Items/PropertyDefinition.cs tests/Core.Tests/ClassLinkTests.cs tests/Core.Tests/HewTests.cs tests/Core.Tests/PropertyRecordTests.cs tests/Core.Tests/TechniqueFieldTests.cs tests/Core.Tests/TechniqueKit.cs
git commit -m "M1-20d: a taken charge deals its damage" -m "Co-Authored-By: <the implementer's own model> <noreply@anthropic.com>"
```

---

### Task 2: Press has the normal size limit

**Files:**
- Modify: `src/Core/Abilities/WeaponAttack.cs`, `src/Core/Combat/ForcedMovement.cs`, `src/Core/Validation/Checks/VanguardChecks.cs`, `tests/Core.Tests/ClassLinkTests.cs`, `tests/Core.Tests/TechniqueFieldTests.cs`, `tests/Core.Tests/TechniqueKit.cs`, `tests/Core.Tests/VanguardCheckTests.cs`
- Create: `tests/Core.Tests/PressTests.cs`

**Interfaces:**
- Consumes: `ForcedPart.TechniquePush` (M1-20a-1), `AbilityUse.TooLarge(UnitSize, UnitSize)`, `TechniqueKit` (Task 1).
- Produces: `WeaponAttack.StepTenOf` unchanged in shape. A charge's marked push is not in its `Parts` when the target is more than one size larger, so `ChargeVoid` finds the charge void and it is not offered. The check `content.VG33.TechniquePush` has a second failure, at `$.abilities[i].forcedMovement[j]`.

The parts that `WeaponAttack` rebuilds are copied whole, so the mark survives (T1-M4 of M1-20a-1); `PressTests.A_part_that_is_cut_keeps_its_mark` pins it.

- [ ] **Step 1: Write the failing tests.** `ClassLinkTests.A_held_Press_pushes_already_without_its_size_limit` goes: `PressTests` has the rule now.

New file `tests/Core.Tests/PressTests.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Press (M1-20d Task 2; VG 6.5, VG 6.4 rule 6, W 7.2 rule 4): a push of 1 at step 10 that no verb makes, so it collides and
/// comes before a verb's push, with the normal size limit: a target no more than one size larger than the user.
/// </summary>
public class PressTests
{
    private const string Warhammer = "item.weapon.warhammer";

    private static ForcedMoved Moved(StepResult r) => Assert.Single(r.Events.OfType<ForcedMoved>());

    [Fact]
    public void Press_pushes_the_target_one_square_for_one_Technique()
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Press)));
        var asked = Attack(s);
        Assert.Equal(Press, asked.State.Resolution!.Candidate);

        var r = Landed(R, asked, Press);

        Assert.Equal((ForcedKind.Push, 1, ForcedStop.Full), (Moved(r).Kind, Moved(r).Squares, Moved(r).Stop));
        Assert.Equal(new GridPos(3, 1), r.State.FindUnit(F)!.Pos);
        Assert.Equal((1, 2), (Left(r.State), Left(Landed(R, asked).State)));
        Assert.DoesNotContain(r.Events, e => e is Collided or VerbFired);

        // Paid before the damage, moved after it (W 7.5 steps 7, 8 and 10).
        var types = Types(r);
        int damage = Array.IndexOf(types, typeof(DamageRolled));
        Assert.True(Array.LastIndexOf(types, typeof(AbilityCostPaid)) < damage && damage < Array.IndexOf(types, typeof(UnitMoved)));
    }

    /// <summary>The Vanguard is Medium: a Large target is pushed; a Huge one is not, so Press is not offered on it.</summary>
    [Theory]
    [InlineData(UnitSize.Small, true)]
    [InlineData(UnitSize.Medium, true)]
    [InlineData(UnitSize.Large, true)]
    [InlineData(UnitSize.Huge, false)]
    public void Press_is_offered_on_a_target_at_most_one_size_larger(UnitSize size, bool offered)
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Press), foe: ToughFoe(2, 2, 1) with { Size = size }));

        var r = Attack(s);

        Assert.Equal(offered ? Press : null, r.State.Resolution?.Candidate);
        Assert.Equal(offered ? 1 : 0, Landed(R, r, Press).Events.OfType<ForcedMoved>().Count());
    }

    /// <summary>The limit is a Technique's, read off its mark: the same push without the mark, as gear has, moves a Huge target.</summary>
    [Fact]
    public void An_unmarked_push_has_no_size_limit()
    {
        Assert.Equal(PushCharge.ForcedMovement[0] with { TechniquePush = true }, R.Ability(Press).ForcedMovement.Single());
        var s = Hitting(seed => Scene(seed, Vanguard(Press, PushCharge.Id), foe: ToughFoe(2, 2, 1) with { Size = UnitSize.Huge }));

        var asked = Attack(s);

        Assert.Equal(PushCharge.Id, asked.State.Resolution!.Candidate);
        Assert.Equal(1, Moved(Landed(R, asked, PushCharge.Id)).Squares);
    }

    /// <summary>A push cut short by the map's edge or a unit is a collision: 2 bludgeoning to the moved unit and to the one it hits.</summary>
    [Fact]
    public void Press_collides()
    {
        // The foe stands on the west edge; then a third unit stands behind the foe.
        var edge = Landed(R, Attack(Hitting(seed => Scene(seed, Vanguard(Press), foe: ToughFoe(2, 0, 1)))), Press);
        Assert.Equal((0, ForcedStop.Edge), (Moved(edge).Squares, Moved(edge).Stop));
        Assert.Equal(new Collided(H, F, null, new GridPos(0, 1), 2), Assert.Single(edge.Events.OfType<Collided>()));
        Assert.Equal(60 - RollOn(edge).Parts.Sum(p => p.Raw) - 2, edge.State.FindUnit(F)!.Hp);

        var struck = Landed(R, Attack(Hitting(seed => Scene(seed, Vanguard(Press), third: ToughFoe(3, 3, 1)))), Press);
        Assert.Equal((F, (UnitId?)X), (struck.Events.OfType<Collided>().Single().Moved, struck.Events.OfType<Collided>().Single().Struck));
        Assert.Equal(58, struck.State.FindUnit(X)!.Hp);
    }

    /// <summary>
    /// With a warhammer the verb's push and Press move the target together, 2 squares, and the whole move collides. The verb's push
    /// alone never does (W 7.2 rule 4).
    /// </summary>
    [Fact]
    public void Press_joins_the_weapons_push_and_lets_it_collide()
    {
        var open = Attack(Hitting(seed => Scene(seed, Vanguard(Press), Warhammer)));
        Assert.Equal((2, 1), (Moved(Landed(R, open, Press)).Squares, Moved(Landed(R, open)).Squares));

        var blocked = Attack(Hitting(seed => Scene(seed, Vanguard(Press), Warhammer, third: ToughFoe(3, 4, 1))));
        Assert.Equal(X, Assert.Single(Landed(R, blocked, Press).Events.OfType<Collided>()).Struck);
        Assert.Empty(Landed(R, blocked).Events.OfType<Collided>());
        Assert.Empty(Landed(R, Attack(Hitting(seed => Scene(seed, Vanguard(Press), Warhammer, third: ToughFoe(3, 3, 1))))).Events.OfType<Collided>());
    }

    /// <summary>A target too large for Press is too large for the weapon's push as well, so neither moves it.</summary>
    [Fact]
    public void Both_pushes_share_the_size_limit()
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Press), Warhammer, foe: ToughFoe(2, 2, 1) with { Size = UnitSize.Huge }));
        var r = Attack(s);
        Assert.Null(r.State.Pending);
        Assert.Empty(r.Events.OfType<ForcedMoved>());
    }

    /// <summary>A hit that kills has nobody to push; the Technique stays spent (VG 6.4: paid at step 7).</summary>
    [Fact]
    public void Press_on_a_killing_hit_is_spent_and_moves_nobody()
    {
        var s = Hitting(seed => Scene(seed, Vanguard(Press), foe: ToughFoe(2, 2, 1) with { Hp = 1 }));
        var r = Landed(R, Attack(s), Press);
        Assert.Single(r.Events.OfType<UnitDied>());
        Assert.Empty(r.Events.OfType<ForcedMoved>());
        Assert.Equal(1, Left(r.State));
    }

    /// <summary>
    /// On an opportunity attack Press moves the leaver before its step. Bar the Way stops it too, so it ends on the pushed square with
    /// no step of its own.
    /// </summary>
    [Fact]
    public void Press_on_an_opportunity_attack_moves_the_leaver_and_its_step_is_lost()
    {
        var hero = Vanguard(Press) with { OffTurnOnHit = OnHitPolicy.Always };
        GameState Make(ulong seed) => InFight(Scene(seed, hero), F, H);
        static StepResult Leave(GameState x) => Step(R, x, F, Direction.E);

        var r = Leave(Make(SeedWhere(Make, Leave, PlainHit)));

        Assert.Equal([Press], Paid(r));
        Assert.Equal(1, Moved(r).Squares);
        Assert.Equal(new GridPos(3, 1), r.State.FindUnit(F)!.Pos);
        Assert.Single(r.Events.OfType<UnitMoved>());
        Assert.Single(r.Events.OfType<MovementStopped>());
        Assert.Equal(0, r.State.FindUnit(F)!.Budget.MovementUsed);
    }

    /// <summary>A part cut to fit the 3 squares of one hit keeps its mark (T1-M4 of M1-20a-1).</summary>
    [Fact]
    public void A_part_that_is_cut_keeps_its_mark()
    {
        var press = new ForcedPart(ForcedKind.Push, 2, false, TechniquePush: true);
        var plan = ForcedMovement.Plan(R, Scene(1, Vanguard()), H, new GridPos(1, 1), F, [new ForcedPart(ForcedKind.Push, 2, false), press]);
        Assert.Equal([new ForcedPart(ForcedKind.Push, 2, false), press with { Squares = 1 }], plan.Contributing.ToArray());
    }
}
```

```diff
=== tests/Core.Tests/ClassLinkTests.cs
@@ -20,2 +20 @@
-/// deals its damage (<see cref="HewTests"/>), and a held Press is offered, paid and pushes
-/// (<see cref="A_held_Press_pushes_already_without_its_size_limit"/>).
+/// deals its damage (<see cref="HewTests"/>), and a held Press pushes (<see cref="PressTests"/>).
@@ -182,28 +180,0 @@
-    /// <summary>
-    /// Press is the one Technique that acts if a unit holds it, which only a unit built by hand does: the push of
-    /// M1-16e-3 offers it on a hit, takes a Technique for it and pushes 1. Nothing reads its <c>techniquePush</c> mark, so it
-    /// also moves a target over the normal size limit (VG 6.5). M1-20d grants Press, applies the limit, and edits this.
-    /// </summary>
-    [Theory]
-    [InlineData(UnitSize.Medium)]
-    [InlineData(UnitSize.Huge)]
-    public void A_held_Press_pushes_already_without_its_size_limit(UnitSize size)
-    {
-        var made = ClassFixtures.Created(1, 1, 1);
-        var hero = made with { Abilities = [.. made.Abilities.Append("ability.vanguard.press").Order(StringComparer.Ordinal)] };
-        GameState Scene(ulong seed) =>
-            InFight(GameState.Create(ClassFixtures.Field, [hero, ToughFoe(2, 2, 1) with { Size = size }], seed, hero: H), H, F);
-        StepResult Hit(GameState s) => Use(R, s, H, F, AttackMode.Unarmed);
-        var asked = Hit(Scene(SeedWhere(Scene, Hit, PlainHit))).State;
-        Assert.Equal(DecisionKind.OnHit, asked.Pending!.Kind);
-        Assert.Equal("ability.vanguard.press", asked.Resolution!.Candidate);
-        long held = Pools.Current(R, asked, H, "pool.techniques");
-
-        var r = Engine.Apply(asked, new AnswerDecisionCommand(asked.Pending.Id, Resolution.Take), R);
-
-        Assert.Equal(CommandError.None, r.Error);
-        Assert.Equal(held - 1, Pools.Current(R, r.State, H, "pool.techniques"));
-        Assert.Equal((ForcedKind.Push, 1), r.Events.OfType<ForcedMoved>().Select(e => (e.Kind, e.Squares)).Single());
-        Assert.Equal(new GridPos(3, 1), r.State.FindUnit(F)!.Pos);
-    }
-
```

```diff
=== tests/Core.Tests/TechniqueFieldTests.cs
@@ -18 +18 @@
-/// <see cref="PatchUpTests"/> and <see cref="HewTests"/>.
+/// <see cref="PatchUpTests"/>, <see cref="HewTests"/> and <see cref="PressTests"/>.
```

```diff
=== tests/Core.Tests/TechniqueKit.cs
@@ -43,0 +44,6 @@
+    /// <summary>Press's push without the Technique's mark, as gear has it, one Technique.</summary>
+    public static readonly AbilityDefinition PushCharge = FireCharge with
+    {
+        Id = "test.onhit.push", Damage = [], ForcedMovement = [new ForcedPart(ForcedKind.Push, 1, false)],
+    };
+
@@ -46 +52 @@
-        abilities: [FireCharge, MixedCharge, AbilityFixtures.Opportunity()],
+        abilities: [FireCharge, MixedCharge, PushCharge, AbilityFixtures.Opportunity()],
```

```diff
=== tests/Core.Tests/VanguardCheckTests.cs
@@ -641,0 +642,22 @@
+    /// <summary>The size limit reads the mark (M1-20d), so a Technique's push without it fails, unless a verb makes the push.</summary>
+    [Fact]
+    public void A_Techniques_push_without_the_mark_fails()
+    {
+        const string Marked = "\"verbSourced\": false, \"techniquePush\": true}";
+        const string PressRecord =
+            "\"cost\": \"onHit\", \"pool\": {\"id\": \"pool.techniques\", \"count\": 1}, \"forcedMovement\": [{\"kind\": \"push\", \"squares\": 1, " + Marked;
+        var failure = Assert.Single(Run(new TechniquePushCheck(), Swap(Abilities, Marked, "\"verbSourced\": false}")));
+        Assert.Equal((Abilities, "$.abilities[8].forcedMovement[0]"), (failure.File, failure.Field));
+        Assert.Contains("\"ability.vanguard.press\" is a class option's onHit ability", failure.Problem, StringComparison.Ordinal);
+
+        Assert.Empty(Run(new TechniquePushCheck(), Swap(Abilities, Marked, "\"verbSourced\": true}")));
+
+        // The loader allows the mark on an onHit ability only, so the push of a bonus action needs none.
+        string bonus = PressRecord
+            .Replace("\"cost\": \"onHit\"", "\"cost\": \"bonus\", \"target\": {\"shape\": \"single\", \"range\": 1}", StringComparison.Ordinal)
+            .Replace(", \"techniquePush\": true", "", StringComparison.Ordinal);
+        const string Trigger = "\"ability\": \"ability.vanguard.press\", \"subject\": \"hitTarget\", \"trigger\": ";
+        Assert.Empty(Run(
+            new TechniquePushCheck(), Swap(Abilities, PressRecord, bonus), Swap(Options, Trigger + "\"onHit\"", Trigger + "\"bonusAction\"")));
+    }
+
```

- [ ] **Step 2: See them fail.** Expected in `PressTests`: 3 failures, the Huge row, `An_unmarked_push_has_no_size_limit` and `Both_pushes_share_the_size_limit`; and `VanguardCheckTests.A_Techniques_push_without_the_mark_fails`: 4 failures and 9,481 passes in all.
- [ ] **Step 3: Write the code.**

```diff
=== src/Core/Abilities/WeaponAttack.cs
@@ -1622 +1622,3 @@
-    /// verb parts, then Push's verb part. Push's part, a push of <see cref="PushSquares"/> verb-sourced as the verb's
+    /// verb parts, then Push's verb part. A charge's part marked <see cref="ForcedPart.TechniquePush"/> (M1-20d; VG 6.5, Press:
+    /// "normal size limit") is left out when the target is more than one size larger than <paramref name="user"/>
+    /// (<see cref="AbilityUse.TooLarge"/>); any other part of a charge has no limit. Push's part, a push of <see cref="PushSquares"/> verb-sourced as the verb's
@@ -1640 +1642,6 @@
-        if (charge is not null && !charge.ForcedMovement.IsDefault && !charge.ForcedMovement.IsEmpty)
+        bool tooLarge = s.FindUnit(user) is { } wielder && s.FindUnit(target) is { } moved
+            && AbilityUse.TooLarge(wielder.Size, moved.Size);
+        ImmutableArray<ForcedPart> own = charge is null || charge.ForcedMovement.IsDefault ? []
+            : tooLarge ? charge.ForcedMovement.RemoveAll(part => part.TechniquePush)
+            : charge.ForcedMovement;
+        if (!own.IsEmpty)
@@ -1642 +1648,0 @@
-            var own = charge.ForcedMovement;
@@ -1684,2 +1690 @@
-            || s.FindUnit(user) is not { } wielder || s.FindUnit(target) is not { } moved
-            || AbilityUse.TooLarge(wielder.Size, moved.Size))
+            || s.FindUnit(user) is null || s.FindUnit(target) is null || tooLarge)
```

```diff
=== src/Core/Combat/ForcedMovement.cs
@@ -33 +33,2 @@
-/// ability, not verb-sourced. Nothing in play reads it until M1-20d.
+/// ability, not verb-sourced. It has the normal size limit (M1-20d; VG 6.5; <c>WeaponAttack.StepTenOf</c>). A part cut to
+/// fit the 3 squares keeps the mark.
```

```diff
=== src/Core/Validation/Checks/VanguardChecks.cs
@@ -446,3 +446,3 @@
-/// option record counts: one of any pool, and one that no feature lists. The converse is not checked: a Technique's push
-/// without the mark passes. The loader holds the shape of the marked part (a push of an <c>onHit</c> ability that no verb
-/// makes), not whose ability it is.
+/// option record counts: one of any pool, and one that no feature lists. The converse holds too (M1-20d): a push of an option's
+/// <c>onHit</c> ability that no verb makes needs the mark, or it would miss the normal size limit (VG 6.5). The loader holds the
+/// shape of the marked part (a push of an <c>onHit</c> ability that no verb makes), not whose ability it is.
@@ -467 +467,13 @@
-            if (part >= 0 && !options.Any(option => string.Equals(option.Ability, ability.Id, StringComparison.Ordinal)))
+            bool technique = options.Any(option => string.Equals(option.Ability, ability.Id, StringComparison.Ordinal));
+            for (int j = 0; technique && ability.Cost.Kind == CostKind.OnHit && j < ability.ForcedMovement.Length; j++)
+            {
+                if (ability.ForcedMovement[j] is { Kind: ForcedKind.Push, VerbSourced: false, TechniquePush: false })
+                {
+                    fail(
+                        ClassJson.AbilitiesFile,
+                        Item(Member(Item("$.abilities", i), "forcedMovement"), j),
+                        $"\"{ability.Id}\" is a class option's onHit ability, so a push of it that no verb makes needs \"techniquePush\" (VG 3.3): the size limit of VG 6.5 reads it.");
+                }
+            }
+
+            if (part >= 0 && !technique)
```

- [ ] **Step 4: Run the verification set.** Expected Core.Tests: **9,485**; no hash moves.
- [ ] **Step 5: Mutation checks.**

| Change | Failures | Named test |
|---|---|---|
| no size limit on a marked push | 3 | `PressTests.Press_is_offered_on_a_target_at_most_one_size_larger` |
| the limit drops every part of the charge | 3 | `PressTests.An_unmarked_push_has_no_size_limit` |
| the weapon's Push loses its limit | 6 | `PressTests.Both_pushes_share_the_size_limit` |
| the check looks for marked parts | 5 | `VanguardCheckTests.A_Techniques_push_without_the_mark_fails` |
| the converse covers abilities of every cost | 1 | `VanguardCheckTests.A_Techniques_push_without_the_mark_fails` |

- [ ] **Step 6: Commit.**

```bash
git add src/Core/Abilities/WeaponAttack.cs src/Core/Combat/ForcedMovement.cs src/Core/Validation/Checks/VanguardChecks.cs tests/Core.Tests/ClassLinkTests.cs tests/Core.Tests/PressTests.cs tests/Core.Tests/TechniqueFieldTests.cs tests/Core.Tests/TechniqueKit.cs tests/Core.Tests/VanguardCheckTests.cs
git commit -m "M1-20d: Press has the normal size limit" -m "Co-Authored-By: <the implementer's own model> <noreply@anthropic.com>"
```

---

### Task 3: The Vanguard holds Hew and Press; rules 40

**Files:**
- Modify: `content/README.md`, `content/classes/classes.json`, `src/Core/Content/ContentHashes.g.cs`, `src/Core/Run/Versions.cs`, `tests/Core.Tests/ClassCheckTests.cs`, `tests/Core.Tests/ClassLinkTests.cs`, `tests/Core.Tests/ClassRecordTests.cs`, `tests/Core.Tests/ClassesTests.cs`, `tests/Core.Tests/CreatedHeroTests.cs`, `tests/Core.Tests/EmpowerLineTests.cs`, `tests/Core.Tests/HeroCreationTests.cs`, `tests/Core.Tests/HeroReplayTests.cs`, `tests/Core.Tests/KitIssueStableTests.cs`, `tests/Core.Tests/PoolRecordTests.cs`, `tests/Core.Tests/RunConfigTests.cs`, `tests/Core.Tests/VanguardCheckTests.cs`, `tests/Core.Tests/VanguardKitTests.cs`
- Create: `tests/Core.Tests/TechniqueChoiceTests.cs`

**Interfaces:**
- Consumes: Tasks 1 and 2.
- Produces: a created Vanguard holds 18 abilities, the first four `ability.vanguard.hew`, `.onslaught`, `.patch_up`, `.press`. `RulesVersion.Current` is 40.

**The existing tests that change (critic S7).** A created hero's weapon hit on its own turn in a fight now stops on a question. With the grants alone, 44 tests fail, and the version test makes 45, in these classes: `ClassCheckTests`, `ClassLinkTests`, `ClassRecordTests`, `ClassesTests`, `CreatedHeroTests`, `EmpowerLineTests`, `HeroCreationTests`, `HeroReplayTests`, `KitIssueStableTests`, `RunConfigTests`, `VanguardCheckTests`, `VanguardKitTests`. They fall in three kinds: scripts, which get the answers (`HeroReplayTests` declines twice, `KitIssueStableTests` and `VanguardKitTests` also take Hew); lists and indexes of the grants; and fixtures that need a class without Hew (`Ungranted`, `NoGrants`).

- [ ] **Step 1: Write the tests,** the new file and the changes.

New file `tests/Core.Tests/TechniqueChoiceTests.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// The step-7 choice of a Vanguard as its class makes it (M1-20d Task 3; VG 6.4, W 7.5 step 7): Hew, then Press, at most one
/// <c>onHit</c> charge of any kind for one hit, each paid from the two Techniques of a rest.
/// </summary>
public class TechniqueChoiceTests
{
    private static readonly Unit Granted = ClassFixtures.Created(1, 1, 1);

    // The candidates the hit asks about, in order, each declined.
    private static List<string> Offers(StepResult r)
    {
        var offers = new List<string>();
        while (r.State.Pending is { Kind: DecisionKind.OnHit } pending)
        {
            offers.Add(r.State.Resolution!.Candidate);
            r = Engine.Apply(r.State, new AnswerDecisionCommand(pending.Id, Resolution.Decline), R);
        }

        return offers;
    }

    [Fact]
    public void A_created_Vanguard_is_asked_about_Hew_and_then_Press()
    {
        var asked = Attack(Hitting(seed => Scene(seed, Granted)));
        Assert.Equal([Hew, Press], Offers(asked));

        // Taking one ends the hit's choice.
        Assert.Equal(["act.attack", Hew], Paid(Landed(R, asked, Hew, Press)));
        Assert.Equal(["act.attack", Press], Paid(Landed(R, asked, Press)));
    }

    /// <summary>
    /// A weapon's own charge is an <c>onHit</c> charge like any other: it takes the hit's one place (M1-16b owner answer 7, kept
    /// at the M1-20d reread; VG 6.4 rule 2 caps Techniques only).
    /// </summary>
    [Fact]
    public void A_gear_charge_and_a_Technique_never_join_one_hit()
    {
        const string Thunderous = "ability.item.thunderous";
        var asked = Attack(Hitting(seed => Scene(seed, Granted, "item.weapon.thudding_greatclub")));
        Assert.Equal([Thunderous, Hew, Press], Offers(asked));

        var gear = Landed(R, asked, Thunderous, Hew, Press);
        Assert.Equal(["act.attack", Thunderous], Paid(gear));
        Assert.Single(gear.Events.OfType<ItemChargeSpent>());
        Assert.Equal(2, Left(gear.State));

        var hew = Landed(R, asked, Hew);
        Assert.Equal(["act.attack", Hew], Paid(hew));
        Assert.Empty(hew.Events.OfType<ItemChargeSpent>());
    }

    [Fact]
    public void Two_Techniques_last_two_hits()
    {
        var s = Hitting(seed => Pools.Spend(R, Scene(seed, Granted), H, Pool, 1).Next);
        var last = Landed(R, Attack(s), Hew);
        Assert.Equal(0, Left(last.State));

        Assert.Empty(Offers(Attack(Hitting(seed => Pools.Spend(R, Scene(seed, Granted), H, Pool, 2).Next))));
    }

    /// <summary>Under <c>always</c> the first charge in the walk is paid, so Hew goes before Press while both can be paid.</summary>
    [Fact]
    public void Always_takes_Hew_before_Press()
    {
        GameState Make(ulong seed) => InFight(Scene(seed, Granted with { OffTurnOnHit = OnHitPolicy.Always }), F, H);
        static StepResult Leave(GameState x) => Step(R, x, F, Direction.E);
        Assert.Equal([Hew], Paid(Leave(Make(SeedWhere(Make, Leave, PlainHit)))));
    }

    /// <summary>The line of a Technique repeats the figure of its record, so the two are held together.</summary>
    [Fact]
    public void The_lines_of_Hew_and_Press_state_their_records_figures()
    {
        string strings = ItemFixtures.RepositoryFiles.Single(f => f.Name == "strings/en.json").Text;
        var (hew, press) = (R.Ability(Hew).Damage.Single(), R.Ability(Press).ForcedMovement.Single());
        Assert.Contains($"\"option.vanguard.hew.rank1.text\", \"text\": \"The hit deals {hew.Dice}d{hew.Sides} more damage", strings, StringComparison.Ordinal);
        Assert.Contains($"\"option.vanguard.press.rank1.text\", \"text\": \"Push the target {press.Squares} square.\"", strings, StringComparison.Ordinal);
    }
}
```

```diff
=== tests/Core.Tests/ClassCheckTests.cs
@@ -278,2 +278,8 @@
-    private const string Grants =
-        "{\"level\": 1, \"abilities\": [\"ability.vanguard.onslaught\", \"ability.vanguard.patch_up\", \"act.attack\", \"act.dash\", \"act.disengage\", \"act.dodge\", \"act.drop_prone\", \"act.frighten\", \"act.grapple\",\n       \"act.hide\", \"act.offhand\", \"act.rally\", \"act.search\", \"act.shove\", \"act.shove_prone\", \"react.opportunity\"]}";
+    // The class's one grants row, as the file writes it.
+    private static readonly string Grants = GrantsRow(ItemFixtures.RepositoryFiles.Single(f => f.Name == Classes).Text);
+
+    private static string GrantsRow(string text)
+    {
+        int from = text.IndexOf("{\"level\": 1, \"abilities\": [", StringComparison.Ordinal);
+        return text[from..(text.IndexOf("]}", from, StringComparison.Ordinal) + 2)];
+    }
@@ -465 +471 @@
-        Assert.Equal((Classes, "$.classes[1].grants[0].abilities[16]"), (failure.File, failure.Field));
+        Assert.Equal((Classes, "$.classes[1].grants[0].abilities[18]"), (failure.File, failure.Field));
```

```diff
=== tests/Core.Tests/ClassLinkTests.cs
@@ -16,5 +16,4 @@
-/// M1-20a-1 Task 2: the Vanguard's ability records, the <c>ability</c> link from a feature or an option, and the pins that
-/// the three Techniques change nothing in play until their steps grant them (Press and Hew 20d; Empower 20e). Onslaught and
-/// Patch Up are granted since M1-20b (<see cref="VanguardKitTests"/>, <see cref="PatchUpTests"/>). What keeps the three out
-/// of play is that no unit holds one. A hand-built unit that does is another matter: a held Empower does nothing, a held Hew
-/// deals its damage (<see cref="HewTests"/>), and a held Press pushes (<see cref="PressTests"/>).
+/// M1-20a-1 Task 2: the Vanguard's ability records, the <c>ability</c> link from a feature or an option, and the pin that
+/// Empower changes nothing in play until M1-20e grants it. The other four are granted: Onslaught and Patch Up since M1-20b
+/// (<see cref="VanguardKitTests"/>, <see cref="PatchUpTests"/>), Hew and Press since M1-20d (<see cref="HewTests"/>,
+/// <see cref="PressTests"/>).
@@ -27,0 +27,2 @@
+    private const string Hew = TechniqueKit.Hew;
+    private const string Press = TechniqueKit.Press;
@@ -88 +89 @@
-        var later = ItemFixtures.RepositoryWith(Swap(Options, HewRank, HewRank.Replace("Level\": 1", "Level\": 3", StringComparison.Ordinal)));
+        var later = ItemFixtures.RepositoryWith(Swap(Options, HewRank, HewRank.Replace("Level\": 1", "Level\": 3", StringComparison.Ordinal)), Ungranted(Hew));
@@ -91 +92 @@
-        var feature = ItemFixtures.RepositoryWith(Swap(Classes, "\"level\": 1, \"pool\": \"pool.techniques\"", "\"level\": 2, \"pool\": \"pool.techniques\""));
+        var feature = ItemFixtures.RepositoryWith(Swap(Classes, "\"level\": 1, \"pool\": \"pool.techniques\"", "\"level\": 2, \"pool\": \"pool.techniques\""), Ungranted(Hew), Ungranted(Press));
@@ -133 +134 @@
-            Swap(Classes, LastGrant, "\"react.opportunity\"]}, {\"level\": 2, \"abilities\": [\"ability.vanguard.hew\"]}]"));
+            Ungranted(Hew), Swap(Classes, LastGrant, "\"react.opportunity\"]}, {\"level\": 2, \"abilities\": [\"ability.vanguard.hew\"]}]"));
@@ -137 +138 @@
-        RefusedSaying(Classes, C + "grants[0].abilities[1]", "is linked by no feature or option", Swap(Classes, "\"bonusAction\"" + LinkText, "\"ownTurn\""));
+        RefusedSaying(Classes, C + "grants[0].abilities[2]", "is linked by no feature or option", Swap(Classes, "\"bonusAction\"" + LinkText, "\"ownTurn\""));
@@ -143 +144 @@
-            Classes, C + "grants[0].abilities[16]", "is linked by no feature or option",
+            Classes, C + "grants[0].abilities[18]", "is linked by no feature or option",
@@ -147 +148 @@
-    // --- What the class grants, and what it does not yet (M1-20d and 20e edit these) ---
+    // --- What the class grants, and what it does not yet (M1-20e edits these) ---
@@ -154 +155 @@
-        string[] acting = [Onslaught, PatchUp];
+        string[] acting = [Hew, Onslaught, PatchUp, Press];
@@ -161,3 +162,2 @@
-    /// A Vanguard that a run starts holds no Technique, so a command that names one is refused and changes nothing, in a
-    /// fight and out of one. They stay refused when they are granted, but as <see cref="CommandError.OnHitOnly"/>: M1-20d and
-    /// 20e edit this.
+    /// A Technique is taken on a hit and never used by a command (<see cref="CommandError.OnHitOnly"/>), in a fight and out of
+    /// one. Empower is not held yet, so it is refused as unknown; M1-20e edits this.
@@ -166,4 +166,4 @@
-    [InlineData("ability.vanguard.press")]
-    [InlineData("ability.vanguard.hew")]
-    [InlineData("ability.vanguard.empower")]
-    public void A_started_Vanguard_cannot_use_a_Technique_yet(string id)
+    [InlineData("ability.vanguard.press", CommandError.OnHitOnly)]
+    [InlineData("ability.vanguard.hew", CommandError.OnHitOnly)]
+    [InlineData("ability.vanguard.empower", CommandError.UnknownAbility)]
+    public void A_started_Vanguard_cannot_use_a_Technique_by_a_command(string id, CommandError error)
@@ -176 +176 @@
-                AssertRefused(R, s, new UseAbilityCommand(H, id, target), CommandError.UnknownAbility);
+                AssertRefused(R, s, new UseAbilityCommand(H, id, target), error);
@@ -182,2 +182,2 @@
-    /// Empower's record is empty, and a charge with no damage, effect, save or push is never offered: a hero that holds it is
-    /// never asked, pays nothing and plays as one that does not. M1-20e edits this.
+    /// Empower's record is empty, and a charge with no damage, effect, save or push is never offered: a hero that holds it
+    /// and no other Technique is never asked, pays nothing and plays as one that does not. M1-20e edits this.
@@ -189 +189 @@
-        var hero = ClassFixtures.Created(1, 1, 1);
+        var hero = TechniqueKit.Vanguard();
@@ -201 +201 @@
-    // `id` among the two that are granted, in ordinal order.
+    // The grants with `id` as their one Technique, in ordinal order.
@@ -204 +204 @@
-            Classes, $"\"{Onslaught}\", \"{PatchUp}\", ",
+            Classes, $"\"{Hew}\", \"{Onslaught}\", \"{PatchUp}\", \"{Press}\", ",
```

```diff
=== tests/Core.Tests/ClassRecordTests.cs
@@ -71 +71 @@
-    public void The_Vanguard_grants_its_two_abilities_every_universal_action_and_the_opportunity_attack()
+    public void The_Vanguard_grants_its_four_abilities_every_universal_action_and_the_opportunity_attack()
@@ -78 +78 @@
-                "ability.vanguard.onslaught", "ability.vanguard.patch_up",
+                "ability.vanguard.hew", "ability.vanguard.onslaught", "ability.vanguard.patch_up", "ability.vanguard.press",
@@ -83 +83 @@
-        Assert.Equal(16, grant.Abilities.Length);
+        Assert.Equal(18, grant.Abilities.Length);
@@ -153,4 +153,4 @@
-    [InlineData("\"act.attack\", \"act.dash\"", "\"act.dash\", \"act.attack\"", "grants[0].abilities[3]", "out of ordinal order")]
-    [InlineData("\"react.opportunity\"]", "\"react.other\"]", "grants[0].abilities[15]", "names no record of abilities/abilities.json")]
-    [InlineData("\"react.opportunity\"]", "\"react.opportunity\", \"react.opportunity\"]", "grants[0].abilities[16]", "appears twice")]
-    [InlineData("\"ability.vanguard.onslaught\", ", "\"ability.item.raise\", \"ability.vanguard.onslaught\", ", "grants[0].abilities[0]", "a class does not grant one")] // a shipped gear ability (cost bonus): only the gear rule can refuse it
+    [InlineData("\"act.attack\", \"act.dash\"", "\"act.dash\", \"act.attack\"", "grants[0].abilities[5]", "out of ordinal order")]
+    [InlineData("\"react.opportunity\"]", "\"react.other\"]", "grants[0].abilities[17]", "names no record of abilities/abilities.json")]
+    [InlineData("\"react.opportunity\"]", "\"react.opportunity\", \"react.opportunity\"]", "grants[0].abilities[18]", "appears twice")]
+    [InlineData("\"ability.vanguard.hew\", ", "\"ability.item.raise\", \"ability.vanguard.hew\", ", "grants[0].abilities[0]", "a class does not grant one")] // a shipped gear ability (cost bonus): only the gear rule can refuse it
```

```diff
=== tests/Core.Tests/ClassesTests.cs
@@ -73 +73 @@
-        Assert.Equal([.. held.Grants[0].Abilities[..15], "react.interpose", "react.opportunity"], Classes.GrantsThrough(held, 2).ToArray());
+        Assert.Equal([.. held.Grants[0].Abilities[..^1], "react.interpose", "react.opportunity"], Classes.GrantsThrough(held, 2).ToArray());
```

```diff
=== tests/Core.Tests/CreatedHeroTests.cs
@@ -57,0 +58 @@
+    [InlineData("ability.vanguard.hew", CommandError.OnHitOnly, CommandError.OnHitOnly)]
@@ -59,0 +61 @@
+    [InlineData("ability.vanguard.press", CommandError.OnHitOnly, CommandError.OnHitOnly)]
@@ -102,0 +105 @@
+    [InlineData("ability.vanguard.hew", CommandError.OnHitOnly)]
@@ -104,0 +108 @@
+    [InlineData("ability.vanguard.press", CommandError.OnHitOnly)]
```

```diff
=== tests/Core.Tests/EmpowerLineTests.cs
@@ -128 +128,2 @@
-            Swap(OptionsKind.File, hew, hew.Replace("1,", "99,", StringComparison.Ordinal)));
+            Swap(OptionsKind.File, hew, hew.Replace("1,", "99,", StringComparison.Ordinal)),
+            Ungranted("ability.vanguard.hew"));
```

```diff
=== tests/Core.Tests/HeroCreationTests.cs
@@ -129 +129 @@
-            "ability.vanguard.onslaught", "ability.vanguard.patch_up",
+            "ability.vanguard.hew", "ability.vanguard.onslaught", "ability.vanguard.patch_up", "ability.vanguard.press",
```

```diff
=== tests/Core.Tests/HeroReplayTests.cs
@@ -14,2 +14,2 @@
-/// change, a foe's step that asks about the hero's opportunity attack (so one cut saves the pending question), its answer, a
-/// grapple and a Dodge.
+/// change, a foe's step that asks about the hero's opportunity attack, its answer, a grapple and a Dodge. The unarmed attack hits,
+/// so the hero is asked about Hew and then Press, and declines both: three cuts save a pending question.
@@ -25,0 +26,2 @@
+        s => new AnswerDecisionCommand(s.Pending!.Id, Resolution.Decline),
+        s => new AnswerDecisionCommand(s.Pending!.Id, Resolution.Decline),
@@ -104 +106 @@
-        Assert.Equal(1, pending);
+        Assert.Equal(3, pending);
```

```diff
=== tests/Core.Tests/KitIssueStableTests.cs
@@ -126,0 +127,3 @@
+    private static AnswerDecisionCommand Answer(int decision, bool take) =>
+        new(new DecisionId(decision), take ? Resolution.Take : Resolution.Decline);
+
@@ -129,0 +133 @@
+    /// The hero declines both Techniques on the opener and takes Hew on the last attack.
@@ -147,0 +152,2 @@
+        Answer(1, take: false),
+        Answer(2, take: false),
@@ -157,0 +164 @@
+        Answer(3, take: true),
@@ -186,0 +194 @@
+        Assert.Equal(["ability.vanguard.hew"], events.OfType<AbilityCostPaid>().Select(p => p.AbilityId).Where(id => id != "act.attack"));
```

```diff
=== tests/Core.Tests/PoolRecordTests.cs
@@ -149 +149 @@
-    /// Onslaught and Patch Up (M1-20b); the Techniques come in M1-20d and 20e (<see cref="ClassLinkTests"/>).
+    /// all of them but Empower, which comes in M1-20e (<see cref="ClassLinkTests"/>).
```

```diff
=== tests/Core.Tests/RunConfigTests.cs
@@ -195 +195 @@
-    public void Gen_version_is_one_and_rules_version_is_thirty_nine()
+    public void Gen_version_is_one_and_rules_version_is_forty()
@@ -199,2 +199,2 @@
-        // M1-20c: Bar the Way stops.
-        Assert.Equal(39, RulesVersion.Current);
+        // M1-20d: a charge deals damage; Hew and Press are granted.
+        Assert.Equal(40, RulesVersion.Current);
```

```diff
=== tests/Core.Tests/VanguardCheckTests.cs
@@ -307 +307 @@
-            Rate(674), Swap(Classes, "\"feature.vanguard.techniques\", \"level\": 1", "\"feature.vanguard.techniques\", \"level\": 2"));
+            [Rate(674), Swap(Classes, "\"feature.vanguard.techniques\", \"level\": 1", "\"feature.vanguard.techniques\", \"level\": 2"), .. NoGrants()]);
@@ -309,2 +309,5 @@
-    // A feature's own use and a line are had from their feature's level too. Onslaught is not granted here: its grant at level 1
-    // would not load with a link at level 2.
+    // A grant at level 1 does not load with a link at level 2, or with none.
+    private static (string File, Func<string, string> Edit)[] NoGrants() =>
+        [Ungranted("ability.vanguard.hew"), Ungranted("ability.vanguard.onslaught"), Ungranted("ability.vanguard.press")];
+
+    // A feature's own use and a line are had from their feature's level too.
@@ -318,2 +321 @@
-            Rate(1000), Swap(Classes, $"\"{feature}\", \"level\": 1", $"\"{feature}\", \"level\": 2"), Swap(file, beside, beside + ", \"collision.enable\""),
-            Ungranted("ability.vanguard.onslaught"));
+            [Rate(1000), Swap(Classes, $"\"{feature}\", \"level\": 1", $"\"{feature}\", \"level\": 2"), Swap(file, beside, beside + ", \"collision.enable\""), .. NoGrants()]);
@@ -396 +398 @@
-        Assert.Empty(Run(new HewCeilingCheck(), Rate(1000), Swap(Classes, "\"option.vanguard.hew\", ", ""), Swap(Classes, UseCap, "")));
+        Assert.Empty(Run(new HewCeilingCheck(), Rate(1000), Swap(Classes, "\"option.vanguard.hew\", ", ""), Ungranted("ability.vanguard.hew"), Swap(Classes, UseCap, "")));
@@ -403 +405 @@
-            new HewCeilingCheck(), [.. Strike("\"dice\": \"1d4\"", 1, "\"damage.extraDice\""), Swap(Classes, "\"option.vanguard.hew\", ", "")]));
+            new HewCeilingCheck(), [.. Strike("\"dice\": \"1d4\"", 1, "\"damage.extraDice\""), Swap(Classes, "\"option.vanguard.hew\", ", ""), Ungranted("ability.vanguard.hew")]));
```

```diff
=== tests/Core.Tests/VanguardKitTests.cs
@@ -186 +186 @@
-    // Unarmed, since the kit's weapon pushes the foe out of reach.
+    // Unarmed, since the kit's weapon pushes the foe out of reach. The first two attacks hit and take Hew, which empties the pool.
@@ -189,0 +190 @@
+        new AnswerDecisionCommand(new DecisionId(1), Resolution.Take),
@@ -191,0 +193 @@
+        new AnswerDecisionCommand(new DecisionId(2), Resolution.Take),
@@ -219,0 +222 @@
+        Assert.Equal(2, events.OfType<AbilityCostPaid>().Count(e => e.AbilityId == TechniqueKit.Hew));
@@ -224 +227 @@
-            R, Script[..7].Aggregate(Fight(9), (s, c) => Ok(s, c)), Command(H, F, AttackMode.Unarmed), CommandError.NoActionLeft);
+            R, Script[..9].Aggregate(Fight(9), (s, c) => Ok(s, c)), Command(H, F, AttackMode.Unarmed), CommandError.NoActionLeft);
```

- [ ] **Step 2: See them fail.** Expected: 40 failures and 9,454 passes. `TechniqueChoiceTests.The_lines_of_Hew_and_Press_state_their_records_figures` passes already: it ties two things that exist.
- [ ] **Step 3: Grant the two and raise the version.** Edit the class file and `Versions.cs`, then run `content-hashes`, which writes the generated file.

```diff
=== content/README.md
@@ -9 +9 @@
-…anguard is granted Onslaught and Patch Up (M1-20b), and the three Techniques from M1-20d and 20e. |
+…anguard is granted Onslaught and Patch Up (M1-20b) and Hew and Press (M1-20d); Empower comes in M1-20e. |
```

```diff
=== content/classes/classes.json
@@ -14 +14 @@
-     {"level": 1, "abilities": ["ability.vanguard.onslaught", "ability.vanguard.patch_up", "act.attack", "act.dash", "act.disengage", "act.dodge", "act.drop_prone", "act.frighten", "act.grapple",
+     {"level": 1, "abilities": ["ability.vanguard.hew", "ability.vanguard.onslaught", "ability.vanguard.patch_up", "ability.vanguard.press", "act.attack", "act.dash", "act.disengage", "act.dodge", "act.drop_prone", "act.frighten", "act.grapple",
```

```diff
=== src/Core/Content/ContentHashes.g.cs
@@ -10 +10 @@
-    public const string Manifest = "b6fa098df9f616b25d8e078438ddee64591b4660253cd1078754c16b0d25e685";
+    public const string Manifest = "b79459b9f4b64f0f134d609d6bf01aba9ac39b54713aff2edba629bcabaedbf1";
```

```diff
=== src/Core/Run/Versions.cs
@@ -20 +20 @@
-… The rules version this build implements. Version 39 (M1-20c): Bar the Way acts: a unit that leaves …
+… The rules version this build implements. Version 40 (M1-20d): a taken <c>onHit</c> charge deals its damage parts with the hit, a part of the weapon's type taking that weapon's, and a charge with damage is offered unless the target is immune to all of it; a push marked <c>techniquePush</c> has the normal size limit; the Vanguard is granted Hew and Press, so a hero created at level 1 holds them and its own-turn weapon hits ask. Version 39 (M1-20c): Bar the Way acts: a unit that leaves …
@@ -33 +33 @@
-    public const int Current = 39;
+    public const int Current = 40;
```

- [ ] **Step 4: Run the verification set and `name-list`.** Expected: `manifest b79459b9f4b64f0f134d609d6bf01aba`, the display and generation hashes unchanged; Core.Tests **9,494**.
- [ ] **Step 5: Mutation check.**

| Change | Failures | Named test |
|---|---|---|
| Press is not granted (hashes not regenerated) | 30 | `TechniqueChoiceTests.A_created_Vanguard_is_asked_about_Hew_and_then_Press` |
| Hew's line says 1d6, in `strings/en.json` (hashes not regenerated) | 4 | `TechniqueChoiceTests.The_lines_of_Hew_and_Press_state_their_records_figures` |

- [ ] **Step 6: Commit.**

```bash
git add content/README.md content/classes/classes.json src/Core/Content/ContentHashes.g.cs src/Core/Run/Versions.cs tests/Core.Tests/ClassCheckTests.cs tests/Core.Tests/ClassLinkTests.cs tests/Core.Tests/ClassRecordTests.cs tests/Core.Tests/ClassesTests.cs tests/Core.Tests/CreatedHeroTests.cs tests/Core.Tests/EmpowerLineTests.cs tests/Core.Tests/HeroCreationTests.cs tests/Core.Tests/HeroReplayTests.cs tests/Core.Tests/KitIssueStableTests.cs tests/Core.Tests/PoolRecordTests.cs tests/Core.Tests/RunConfigTests.cs tests/Core.Tests/TechniqueChoiceTests.cs tests/Core.Tests/VanguardCheckTests.cs tests/Core.Tests/VanguardKitTests.cs
git commit -m "M1-20d: the Vanguard holds Hew and Press; rules 40" -m "Co-Authored-By: <the implementer's own model> <noreply@anthropic.com>"
```

---

### Task 4: The least and the most a hit can deal

**Files:**
- Modify: `src/Core/Damage/DamageFunction.cs`
- Create: `tests/Core.Tests/DamageBoundsTests.cs`

**Interfaces:**
- Consumes: `Damage.StepFor`, `Ladder.Apply`.
- Produces:

```csharp
// Dungeon.Core.Damage, Damage
public static (long Min, long Max) Bounds(RulesContext rules, GameState s, UnitId target, ImmutableArray<DamagePart> parts, bool crit);
```

`Roll` keeps its behaviour; its check of the parts and its count of the dice move into two helpers that `Bounds` shares.

- [ ] **Step 1: Write the failing tests.** They compare the bounds with every roll of small part lists, and with draws of every weapon in the content at every step of the ladder.

New file `tests/Core.Tests/DamageBoundsTests.cs`:

```csharp
using System.Collections.Immutable;
using Dungeon.Core.Damage;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

// The class shares its name with its namespace, so name it explicitly inside this namespace.
using Damage = Dungeon.Core.Damage.Damage;

/// <summary>
/// <see cref="Damage.Bounds"/> (M1-20d Task 4; VG 6.4 rule 5): the least and the most a hit can deal, exact against
/// <see cref="Damage.Resolve"/> of every roll and of real draws.
/// </summary>
public class DamageBoundsTests
{
    private static readonly string[] Steps = ["", "resistant.", "weak.", "immune."];

    // The foe, with `step`'s trait for `type` when there is one.
    private static GameState Target(string step, DamageType type) =>
        step.Length == 0 ? Scene(1, Vanguard()) : Scene(1, Vanguard(), effects: "t." + step + DamageIds.Of(type));

    // Every total a roll of `parts` can deal to the foe, one roll at a time.
    private static List<long> Totals(GameState s, ImmutableArray<DamagePart> parts, bool crit)
    {
        var totals = new List<long>();
        void Next(ImmutableArray<PartRoll> rolled)
        {
            if (rolled.Length == parts.Length)
            {
                totals.Add(Damage.Resolve(R, s, F, new DamageRoll(rolled, crit)).Total);
                return;
            }

            var part = parts[rolled.Length];
            int count = crit ? 2 * part.Dice : part.Dice;
            void Face(ImmutableArray<int> faces)
            {
                if (faces.Length == count)
                {
                    Next(rolled.Add(new PartRoll(part, faces, part.Flat + faces.Sum(f => (long)f))));
                    return;
                }

                for (int f = 1; f <= part.Sides; f++)
                {
                    Face(faces.Add(f));
                }
            }

            Face([]);
        }

        Next([]);
        return totals;
    }

    /// <summary>Exact on small lists: the least and the greatest of every roll, at every ladder step, a crit included.</summary>
    [Fact]
    public void The_bounds_are_the_least_and_the_greatest_total_of_every_roll()
    {
        DamagePart Slash(int dice, int sides, int flat) => new(DamageType.Slashing, dice, sides, flat);
        ImmutableArray<DamagePart>[] lists =
        [
            [], [Slash(0, 0, 0)], [Slash(1, 4, -5)], [Slash(1, 4, -2)], [Slash(1, 1, 0)], [Slash(1, 6, 3), Slash(1, 4, 0)],
            [Slash(2, 3, 1), new DamagePart(DamageType.Fire, 1, 4, -1)], [DamagePart.UntypedFlat(3), Slash(1, 4, 0)],
        ];
        foreach (var parts in lists)
        {
            foreach (string step in Steps)
            {
                var s = Target(step, DamageType.Slashing);
                foreach (bool crit in new[] { false, true })
                {
                    var totals = Totals(s, parts, crit);
                    Assert.Equal((totals.Min(), totals.Max()), Damage.Bounds(R, s, F, parts, crit));
                }
            }
        }
    }

    /// <summary>
    /// Every weapon of the content, with Hew's part and without, at every ladder step for its type, a crit and not: no draw lands
    /// outside the bounds, and all ones and all highest faces land on them.
    /// </summary>
    [Fact]
    public void No_draw_of_any_weapon_lies_outside_the_bounds()
    {
        int rows = 0;
        foreach (var weapon in ItemFixtures.Repository().All<ItemDefinition>().Select(i => i.Weapon).OfType<WeaponDefinition>())
        {
            foreach (string step in Steps)
            {
                var s = Target(step, weapon.DamageType);
                foreach (var die in weapon.Dice)
                {
                    ImmutableArray<DamagePart> hit = [new(weapon.DamageType, die.Count, die.Sides, 3)];
                    foreach (var parts in new[] { hit, hit.Add(new DamagePart(weapon.DamageType, 1, 4, 0)) })
                    {
                        foreach (bool crit in new[] { false, true })
                        {
                            var (min, max) = Damage.Bounds(R, s, F, parts, crit);
                            Assert.Equal((min, max), (Total(s, parts, crit, high: false), Total(s, parts, crit, high: true)));
                            var at = s;
                            for (int i = 0; i < 50; i++)
                            {
                                (var roll, at) = Damage.Roll(at, parts, crit);
                                Assert.InRange(Damage.Resolve(R, s, F, roll).Total, min, max);
                            }

                            rows++;
                        }
                    }
                }
            }
        }

        Assert.True(rows > 200, $"{rows} rows");
    }

    private static long Total(GameState s, ImmutableArray<DamagePart> parts, bool crit, bool high) =>
        Damage.Resolve(
            R, s, F,
            new DamageRoll(
                [.. parts.Select(p =>
                {
                    int count = crit ? 2 * p.Dice : p.Dice;
                    int face = high ? p.Sides : 1;
                    return new PartRoll(p, [.. Enumerable.Repeat(face, count)], p.Flat + ((long)count * face));
                })],
                crit)).Total;

    [Fact]
    public void The_bounds_refuse_what_a_roll_refuses()
    {
        var s = Scene(1, Vanguard());
        foreach (var bad in new DamagePart[] { new(default, -1, 4, 0), new(default, 1, 0, 0), new(default, 1, 4, 0, FromWeapon: true) })
        {
            string refusal = Assert.Throws<ArgumentException>(() => Damage.Roll(s, [bad], false)).Message;
            Assert.Equal(refusal, Assert.Throws<ArgumentException>(() => Damage.Bounds(R, s, F, [bad], false)).Message);
        }

        Assert.Throws<ArgumentException>(() => Damage.Bounds(R, s, new UnitId(9), [new(default, 1, 4, 0)], false));
    }
}
```

- [ ] **Step 2: See them fail** to compile: `Damage` has no `Bounds`.
- [ ] **Step 3: Write the code.**

```diff
=== src/Core/Damage/DamageFunction.cs
@@ -67,18 +67 @@
-        for (int i = 0; i < parts.Length; i++)
-        {
-            var part = parts[i];
-            if (part.Dice < 0)
-            {
-                throw new ArgumentException($"Damage part at index {i} has {part.Dice} dice; it needs at least 0.", nameof(parts));
-            }
-
-            if (part.Dice > 0 && part.Sides < 1)
-            {
-                throw new ArgumentException($"Damage part at index {i} has {part.Sides} sides; a die needs at least 1.", nameof(parts));
-            }
-
-            if (part.FromWeapon)
-            {
-                throw new ArgumentException($"Damage part at index {i} takes its type from a weapon and has none yet.", nameof(parts));
-            }
-        }
+        Check(parts);
@@ -92 +75 @@
-            int count = crit ? checked(2 * part.Dice) : part.Dice;
+            int count = DiceOf(part, crit);
@@ -108,0 +92,49 @@
+    /// <summary>
+    /// The least and the most that a hit of <paramref name="parts"/> can deal to <paramref name="target"/> (M1-20d; VG 6.4 rule
+    /// 5): every die on 1, and every die on its highest face, each part through the target's ladder step for its type as
+    /// <see cref="Resolve"/> sends it. Both are the total of some roll, and no roll's total lies outside them, since a part's
+    /// dice are its own and the ladder never turns a higher amount into a lower one. The totals are before HP and the floors.
+    /// Pure: it draws nothing. Throws <see cref="ArgumentException"/> as <see cref="Roll"/> does, and for an unknown unit.
+    /// </summary>
+    public static (long Min, long Max) Bounds(RulesContext rules, GameState s, UnitId target, ImmutableArray<DamagePart> parts, bool crit)
+    {
+        Check(parts);
+        long min = 0;
+        long max = 0;
+        foreach (var part in parts)
+        {
+            int count = DiceOf(part, crit);
+            var step = StepFor(rules, s, target, part);
+            min = checked(min + Ladder.Apply(step, checked((long)part.Flat + count)));
+            max = checked(max + Ladder.Apply(step, checked(part.Flat + ((long)count * part.Sides))));
+        }
+
+        return (min, max);
+    }
+
+    // The dice a part draws: twice its own on a crit (DH 9).
+    private static int DiceOf(DamagePart part, bool crit) => crit ? checked(2 * part.Dice) : part.Dice;
+
+    // The parts Roll and Bounds take, or an ArgumentException naming the first bad one.
+    private static void Check(ImmutableArray<DamagePart> parts)
+    {
+        for (int i = 0; i < parts.Length; i++)
+        {
+            var part = parts[i];
+            if (part.Dice < 0)
+            {
+                throw new ArgumentException($"Damage part at index {i} has {part.Dice} dice; it needs at least 0.", nameof(parts));
+            }
+
+            if (part.Dice > 0 && part.Sides < 1)
+            {
+                throw new ArgumentException($"Damage part at index {i} has {part.Sides} sides; a die needs at least 1.", nameof(parts));
+            }
+
+            if (part.FromWeapon)
+            {
+                throw new ArgumentException($"Damage part at index {i} takes its type from a weapon and has none yet.", nameof(parts));
+            }
+        }
+    }
+
```

- [ ] **Step 4: Run the verification set.** Expected Core.Tests: **9,497**; no hash moves.
- [ ] **Step 5: Mutation checks.**

| Change | Failures | Named test |
|---|---|---|
| a crit doubles no dice in the bounds | 4 | `DamageBoundsTests.The_bounds_are_the_least_and_the_greatest_total_of_every_roll` |
| the bounds do not read the ladder | 6 | `DamageBoundsTests.No_draw_of_any_weapon_lies_outside_the_bounds` |
| the ladder meets the flat amount and the dice apart | 6 | `DamageBoundsTests.The_bounds_are_the_least_and_the_greatest_total_of_every_roll` |
| the bounds check no part | 1 | `DamageBoundsTests.The_bounds_refuse_what_a_roll_refuses` |

- [ ] **Step 6: Commit.**

```bash
git add src/Core/Damage/DamageFunction.cs tests/Core.Tests/DamageBoundsTests.cs
git commit -m "M1-20d: Damage.Bounds" -m "Co-Authored-By: <the implementer's own model> <noreply@anthropic.com>"
```

---

### Task 5: The off-turn policy `ifKills`

**Files:**
- Modify: `src/Core/Abilities/AbilityDefinition.cs`, `src/Core/Abilities/Resolution.cs`, `src/Core/Engine/Commands.cs`, `src/Core/Engine/Engine.cs`, `src/Core/Run/Versions.cs`, `tests/Core.Tests/CommandLogTests.cs`, `tests/Core.Tests/KeepBackTests.cs`, `tests/Core.Tests/OffTurnOnHitCommandTests.cs`, `tests/Core.Tests/OffTurnOnHitStateTests.cs`, `tests/Core.Tests/TechniqueKit.cs`
- Create: `tests/Core.Tests/IfKillsTests.cs`

**Interfaces:**
- Consumes: `Damage.Bounds` (Task 4), `WeaponAttack.ChargeDamage` (Task 1), `HitPoints.Max(RulesContext, GameState, UnitId)`.
- Produces: `OnHitPolicy.IfKills`, last in the enum. `SetOnHitPolicyCommand(hero, OnHitPolicy.IfKills)` is accepted; for a unit that is not of the party it is refused `OnHitPolicyIsPartyOnly`, as `Always` is. A save or a log holds it as `"IfKills"`.

- [ ] **Step 1: Write the failing tests.** The two lists of unknown policy names had `IfKills`; they get `Ask`. The Keep Back test is the one with a weapon's charge that reaches `CouldKill` on a reaction: Thunderous applies a condition, and a reaction skips it first.

New file `tests/Core.Tests/IfKillsTests.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// <see cref="OnHitPolicy.IfKills"/> (M1-20d Task 5; VG 6.4 rule 5): off its own turn the hero takes a charge only when the
/// charge's own damage could turn the hit into a kill: the hit might leave the target standing, and with the charge it might not.
/// The foe leaves the hero's reach; the hero's longsword, held in two hands, deals 1d10 + 3, so 4 to 13, and Hew 1 to 4 more.
/// </summary>
public class IfKillsTests
{
    private static StepResult Leave(GameState s) => Step(R, s, F, Direction.E);

    // The abilities paid on the first opportunity attack that hits as `crit` says, on a foe of `hp`.
    private static string[] PaidOn(int hp, bool crit, Unit hero, params string[] effects)
    {
        GameState Make(ulong seed) =>
            InFight(Scene(seed, hero with { OffTurnOnHit = OnHitPolicy.IfKills }, foe: ToughFoe(2, 2, 1) with { Hp = hp }, effects: effects), F, H);
        var r = Leave(Make(SeedWhere(Make, Leave, r => r.Ok && Rolled(r) is { Hit: true } a && a.Crit == crit)));
        Assert.Null(r.State.Pending);
        Assert.Equal(2 - Paid(r).Length, Left(r.State));
        return Paid(r);
    }

    /// <summary>
    /// The edges of the rule. A foe the hit kills on its lowest roll needs no charge, and one that the highest roll with Hew leaves
    /// standing gets none. A crit rolls both dice twice (5 to 23, and 2 to 8 more); a resistance halves both parts (2 to 6, and 1 to
    /// 2 more).
    /// </summary>
    [Theory]
    [InlineData(4, false, false)]
    [InlineData(5, false, true)]
    [InlineData(17, false, true)]
    [InlineData(18, false, false)]
    [InlineData(5, true, false)]
    [InlineData(6, true, true)]
    [InlineData(31, true, true)]
    [InlineData(32, true, false)]
    [InlineData(2, false, false, "t.resistant.slashing")]
    [InlineData(3, false, true, "t.resistant.slashing")]
    [InlineData(8, false, true, "t.resistant.slashing")]
    [InlineData(9, false, false, "t.resistant.slashing")]
    [InlineData(5, false, false, "t.immune.slashing")]
    public void Hew_is_taken_when_it_could_make_the_kill(int hp, bool crit, bool taken, params string[] effects) =>
        Assert.Equal(taken ? [Hew] : [], PaidOn(hp, crit, Vanguard(Hew), effects));

    /// <summary>A push deals nothing of its own, not even where the collision could kill, so <c>ifKills</c> passes it over.</summary>
    [Fact]
    public void A_charge_without_damage_is_never_taken()
    {
        Assert.Empty(PaidOn(5, false, Vanguard(Press)));
        Assert.Equal([FireCharge.Id], PaidOn(5, false, Vanguard(Press, FireCharge.Id)));

        // Damage the target is immune to is none; the push that comes with it changes nothing.
        Assert.Equal([FirePush.Id], PaidOn(5, false, Vanguard(FirePush.Id)));
        Assert.Empty(PaidOn(5, false, Vanguard(FirePush.Id), "t.immune.fire"));
    }

    /// <summary>Each charge is judged by itself: Hew cannot reach 18, the next charge can (up to 7 more).</summary>
    [Fact]
    public void The_first_charge_that_could_kill_is_taken()
    {
        Assert.Equal([MixedCharge.Id], PaidOn(18, false, Vanguard(Hew, MixedCharge.Id)));
        Assert.Equal([Hew], PaidOn(17, false, Vanguard(Hew, MixedCharge.Id)));
    }

    /// <summary>HP over a lowered maximum counts as the maximum, as the damage itself counts it: 60 HP of 10 is 10.</summary>
    [Fact]
    public void HP_over_the_maximum_counts_as_the_maximum() =>
        Assert.Equal([Hew], PaidOn(60, false, Vanguard(Hew), Withered));

    /// <summary>The policy is for other units' turns: on its own turn the hero is asked, whatever the foe's HP.</summary>
    [Fact]
    public void On_the_own_turn_the_hero_is_still_asked()
    {
        var hero = Vanguard(Hew) with { OffTurnOnHit = OnHitPolicy.IfKills };
        Assert.Equal(Hew, Attack(Hitting(seed => Scene(seed, hero))).State.Resolution!.Candidate);
    }
}
```

```diff
=== tests/Core.Tests/CommandLogTests.cs
@@ -246,2 +246,4 @@
-    [Fact]
-    public void SetOnHitPolicy_round_trips()
+    [Theory]
+    [InlineData(OnHitPolicy.Always)]
+    [InlineData(OnHitPolicy.IfKills)]
+    public void SetOnHitPolicy_round_trips(OnHitPolicy policy)
@@ -249 +251 @@
-        var command = new SetOnHitPolicyCommand(Hero, OnHitPolicy.Always);
+        var command = new SetOnHitPolicyCommand(Hero, policy);
@@ -252 +254 @@
-        Assert.Contains("{\"type\":\"setOnHitPolicy\",\"unit\":1,\"mode\":\"Always\"}", json);
+        Assert.Contains($"{{\"type\":\"setOnHitPolicy\",\"unit\":1,\"mode\":\"{policy}\"}}", json);
@@ -283 +285 @@
-    [InlineData("IfKills")]
+    [InlineData("Ask")]
```

```diff
=== tests/Core.Tests/KeepBackTests.cs
@@ -349,0 +350,18 @@
+    /// <summary>
+    /// M1-20d (carried from M1-16e-3): Keep Back deals nothing, so <c>ifKills</c> never pays for it, on a foe that the hit may
+    /// kill or leave standing (5 HP against 1d10 + 1). It applies no condition, so the reaction rule of VG 6.4 rule 5 does not
+    /// hide it: <c>always</c> spends it on the same seed.
+    /// </summary>
+    [Fact]
+    public void Under_ifKills_Keep_Back_is_never_spent()
+    {
+        static GameState Make(ulong seed, OnHitPolicy policy) => Scene(seed, policy, foe: ToughFoe(2, 5, 2) with { Hp = 5 });
+        ulong seed = SeedWhere(x => Make(x, OnHitPolicy.IfKills), West, r => HitBy(r.Events, H));
+
+        var r = West(Make(seed, OnHitPolicy.IfKills));
+
+        Assert.True(Received(r, H));
+        Assert.False(Spent(r.Events));
+        Assert.True(Spent(West(Make(seed, OnHitPolicy.Always)).Events));
+    }
+
```

```diff
=== tests/Core.Tests/OffTurnOnHitCommandTests.cs
@@ -49,0 +50,2 @@
+        AssertRefused(s, new SetOnHitPolicyCommand(Foe, OnHitPolicy.IfKills), CommandError.OnHitPolicyIsPartyOnly);
+        Assert.Equal(OnHitPolicy.IfKills, Ok(s, new SetOnHitPolicyCommand(Hero, OnHitPolicy.IfKills)).State.FindUnit(Hero)!.OffTurnOnHit);
```

```diff
=== tests/Core.Tests/OffTurnOnHitStateTests.cs
@@ -38,2 +38,4 @@
-    [Fact]
-    public void The_policy_round_trips()
+    [Theory]
+    [InlineData(OnHitPolicy.Always)]
+    [InlineData(OnHitPolicy.IfKills)]
+    public void The_policy_round_trips(OnHitPolicy policy)
@@ -41 +43 @@
-        var s = Calm(OnHitPolicy.Always);
+        var s = Calm(policy);
@@ -43 +45 @@
-        Assert.Contains("\"offTurnOnHit\":\"Always\",\"class\":null}", json);
+        Assert.Contains($"\"offTurnOnHit\":\"{policy}\",\"class\":null}}", json);
@@ -46 +48 @@
-        Assert.Equal(OnHitPolicy.Always, loaded.FindUnit(P1)!.OffTurnOnHit);
+        Assert.Equal(policy, loaded.FindUnit(P1)!.OffTurnOnHit);
@@ -65 +67 @@
-    [InlineData("IfKills")]
+    [InlineData("Ask")]
@@ -75,2 +77,4 @@
-    [Fact]
-    public void A_foe_with_always_is_an_invalid_state()
+    [Theory]
+    [InlineData(OnHitPolicy.Always)]
+    [InlineData(OnHitPolicy.IfKills)]
+    public void A_foe_with_a_policy_other_than_never_is_an_invalid_state(OnHitPolicy policy)
@@ -79 +83 @@
-        var ex = Assert.Throws<ArgumentException>(() => GameState.Create(map, [U(1, 0, 1), Foe(OnHitPolicy.Always)], 7, hero: P1));
+        var ex = Assert.Throws<ArgumentException>(() => GameState.Create(map, [U(1, 0, 1), Foe(policy)], 7, hero: P1));
@@ -85 +89 @@
-        // The control: the foe on never, and the hero on always, are accepted.
+        // The control: the foe on never, and the hero on the policy, are accepted.
@@ -87 +91 @@
-        Assert.Equal(OnHitPolicy.Always, Calm(OnHitPolicy.Always).FindUnit(P1)!.OffTurnOnHit);
+        Assert.Equal(policy, Calm(policy).FindUnit(P1)!.OffTurnOnHit);
```

```diff
=== tests/Core.Tests/TechniqueKit.cs
@@ -49,0 +50,9 @@
+    /// <summary><see cref="FireCharge"/> that pushes 1 as well.</summary>
+    public static readonly AbilityDefinition FirePush = FireCharge with
+    {
+        Id = "test.onhit.firepush", ForcedMovement = [new ForcedPart(ForcedKind.Push, 1, false)],
+    };
+
+    /// <summary>An effect that takes 50 off its holder's maximum HP.</summary>
+    public const string Withered = "test.withered";
+
@@ -51,2 +60,2 @@
-        ItemFixtures.Repository([.. EffectRecords([.. DamageIds.LadderFlags.Select(Trait)])]),
-        abilities: [FireCharge, MixedCharge, PushCharge, AbilityFixtures.Opportunity()],
+        ItemFixtures.Repository([.. EffectRecords([ContestKit.Def(Withered, "trait", ContestKit.Add("maxHp", -50)), .. DamageIds.LadderFlags.Select(Trait)])]),
+        abilities: [FireCharge, MixedCharge, PushCharge, FirePush, AbilityFixtures.Opportunity()],
```

- [ ] **Step 2: See them fail** to compile: `OnHitPolicy` has no `IfKills`.
- [ ] **Step 3: Write the code.** In `Versions.cs` only the text of version 40 gains a clause.

```diff
=== src/Core/Abilities/AbilityDefinition.cs
@@ -285 +285 @@
-/// answer 13). M1-16e appends IfKills and Ask. Stored by name, so appending moves no save or digest text.
+/// answer 13; VG 6.4 rule 5). M1-25 appends Ask. Stored by name, so appending moves no save or digest text.
@@ -293,0 +294,6 @@
+
+    /// <summary>
+    /// Spends the first payable onHit charge whose own damage could turn the hit into a kill (M1-20d): the hit's least damage
+    /// leaves the target standing, and its greatest with the charge does not. Never a charge that would deal no damage.
+    /// </summary>
+    IfKills,
```

```diff
=== src/Core/Abilities/Resolution.cs
@@ -555 +555,3 @@
-    /// <paramref name="user"/> is a party unit whose <see cref="Unit.OffTurnOnHit"/> is <see cref="OnHitPolicy.Always"/>,
+    /// <paramref name="user"/> is a party unit whose <see cref="Unit.OffTurnOnHit"/> is <see cref="OnHitPolicy.Always"/>, or
+    /// <see cref="OnHitPolicy.IfKills"/> and the charge's damage could turn this hit, a <paramref name="crit"/> or not, into a
+    /// kill (<see cref="CouldKill"/>; M1-20d),
@@ -565 +567,2 @@
-        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition attack, AttackPlan plan, AttackRole role)
+        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition attack, AttackPlan plan, AttackRole role,
+        bool crit)
@@ -568 +571 @@
-            || s.FindUnit(user) is not { Faction: Faction.Party, OffTurnOnHit: OnHitPolicy.Always } holder)
+            || s.FindUnit(user) is not { Faction: Faction.Party, OffTurnOnHit: not OnHitPolicy.Never } holder)
@@ -593 +596,2 @@
-                && !WeaponAttack.ChargeVoid(rules, s, user, target, attack, plan, ability))
+                && !WeaponAttack.ChargeVoid(rules, s, user, target, attack, plan, ability)
+                && (holder.OffTurnOnHit == OnHitPolicy.Always || CouldKill(rules, s, target, plan, ability, crit)))
@@ -601,0 +606,13 @@
+    // OnHitPolicy.IfKills (M1-20d; VG 6.4 rule 5): whether the damage of `charge` could turn this hit into a kill: the hit's
+    // least damage alone leaves `target` standing, its greatest with the charge does not, and the charge adds some
+    // (Damage.Bounds, the crit known). HP over a lowered maximum counts as the maximum, as Damage.Resolve counts it. What
+    // follows the damage (a collision, a Cleave) is not weighed.
+    private static bool CouldKill(
+        RulesContext rules, GameState s, UnitId target, AttackPlan plan, AbilityDefinition charge, bool crit)
+    {
+        long hp = Math.Min(s.FindUnit(target)!.Hp, HitPoints.Max(rules, s, target));
+        var alone = Damage.Bounds(rules, s, target, plan.Parts, crit);
+        var with = Damage.Bounds(rules, s, target, plan.Parts.AddRange(WeaponAttack.ChargeDamage(plan, charge)), crit);
+        return alone.Min < hp && hp <= with.Max && with.Max > alone.Max;
+    }
+
@@ -1372 +1389 @@
-        if (OffTurnCharge(rules, s, use.User, target, use.Ability, plan, role) is var (charge, grantor))
+        if (OffTurnCharge(rules, s, use.User, target, use.Ability, plan, role, result.Crit) is var (charge, grantor))
```

```diff
=== src/Core/Engine/Commands.cs
@@ -59 +59 @@
-/// (<see cref="CommandError.UnknownUnit"/>) and for <see cref="AbilityModel.OnHitPolicy.Always"/> on a non-party unit
+/// (<see cref="CommandError.UnknownUnit"/>) and for any policy but <see cref="AbilityModel.OnHitPolicy.Never"/> on a non-party unit
```

```diff
=== src/Core/Engine/Engine.cs
@@ -266 +266 @@
-    /// <see cref="AbilityModel.OnHitPolicy.Always"/> on a non-party unit (M1-16d-2 lead's call 16; M1-23 lifts it).</summary>
+    /// any policy but <see cref="AbilityModel.OnHitPolicy.Never"/> on a non-party unit (M1-16d-2 lead's call 16; M1-23 lifts it).</summary>
@@ -896,2 +896,2 @@
-    /// combat and on any unit's turn. An undefined policy throws first; then an unknown unit and "always" on a non-party
-    /// unit are refused.
+    /// combat and on any unit's turn. An undefined policy throws first; then an unknown unit, and any policy but "never" on a
+    /// non-party unit, are refused.
@@ -911 +911 @@
-        if (set.Policy == OnHitPolicy.Always && unit.Faction != Faction.Party)
+        if (set.Policy != OnHitPolicy.Never && unit.Faction != Faction.Party)
```

```diff
=== src/Core/Run/Versions.cs
@@ -20 +20 @@
-…evel 1 holds them and its own-turn weapon hits ask. Version 39 (M1-20c): Bar the Way acts: a unit th…
+…evel 1 holds them and its own-turn weapon hits ask; the off-turn onHit policy <c>ifKills</c>. Version 39 (M1-20c): Bar the Way acts: a unit th…
```

- [ ] **Step 4: Run the verification set.** Expected Core.Tests: **9,518**; no hash moves.
- [ ] **Step 5: Mutation checks.**

| Change | Failures | Named test |
|---|---|---|
| `ifKills` takes what `always` takes | 9 | `IfKillsTests.Hew_is_taken_when_it_could_make_the_kill` |
| a kill that is sure without the charge is paid for | 3 | `IfKillsTests.Hew_is_taken_when_it_could_make_the_kill` |
| a kill out of reach is paid for | 4 | `IfKillsTests.Hew_is_taken_when_it_could_make_the_kill` |
| the greatest damage must exceed the HP | 4 | `IfKillsTests.Hew_is_taken_when_it_could_make_the_kill` |
| a charge that adds nothing is taken, `KeepBackTests.Under_ifKills_Keep_Back_is_never_spent` among them | 2 | `IfKillsTests.A_charge_without_damage_is_never_taken` |
| the crit is not read | 2 | `IfKillsTests.Hew_is_taken_when_it_could_make_the_kill` |
| HP above the maximum count | 1 | `IfKillsTests.HP_over_the_maximum_counts_as_the_maximum` |
| a foe may be set to `ifKills` | 1 | `OffTurnOnHitCommandTests.SetOnHitPolicy_refusals` |

- [ ] **Step 6: Commit.**

```bash
git add src/Core/Abilities/AbilityDefinition.cs src/Core/Abilities/Resolution.cs src/Core/Engine/Commands.cs src/Core/Engine/Engine.cs src/Core/Run/Versions.cs tests/Core.Tests/CommandLogTests.cs tests/Core.Tests/IfKillsTests.cs tests/Core.Tests/KeepBackTests.cs tests/Core.Tests/OffTurnOnHitCommandTests.cs tests/Core.Tests/OffTurnOnHitStateTests.cs tests/Core.Tests/TechniqueKit.cs
git commit -m "M1-20d: the off-turn policy ifKills" -m "Co-Authored-By: <the implementer's own model> <noreply@anthropic.com>"
```

---

### Task 6: A Cleave's hit asks its own step 7

**Files:**
- Modify: `src/Core/Abilities/AbilityFrame.cs`, `src/Core/Abilities/Resolution.cs`, `src/Core/Run/Versions.cs`, `src/Core/State/GameState.cs`, `tests/Core.Tests/CleaveTests.cs`, `tests/Core.Tests/HeldChargeTests.cs`, `tests/Core.Tests/KitIssueStableTests.cs`, `tests/Core.Tests/TechniqueKit.cs`, `tests/Core.Tests/WeaponFrameTests.cs`
- Create: `tests/Core.Tests/CleaveChoiceTests.cs`

**Interfaces:**
- Consumes: `NextOnHit`, `Suspend`, `Replan`, `LandDamage`, `LandRest` (all in `Resolution`), `WeaponAttack.ChargeDamage` and `StepTenOf`.
- Produces: an `OnHit` decision whose frame has `Secondary` set, `Locked[Index]` still the first target, `Window` null and `PrimaryExploit` the first hit's dice. No saved record changes shape.

How it runs: `CleaveStruck` rolls the outcome. On a hit it asks through `NextOnHit`; if there is a candidate the use suspends, and `ContinueOnHit` goes on from the frame. Otherwise, and after the answer, `CleaveLanded` deals the damage and what the charge adds, and `CleaveClosed` raises step 15 after a suspension. `CleaveRecord` strips the attack record of its own damage, effects and push, which are the first target's; without it a record's push would also hide a charge's push from the offer. A frame that names a second target although the user made no Cleave this turn throws in `ContinueOnHit`: only a hand-edited save has one, and it would move the hit to another foe.

A Cleave after an opportunity attack asks nothing and spends nothing: `NextOnHit` is the own turn's. `OffTurnOnHitTests.A_cleave_after_an_OA_pays_at_most_the_first_hits_charge` stays as it is.

- [ ] **Step 1: Write the failing tests.** `CleaveTests.A_Cleave_hit_offers_no_step_7` turns over, and a new test there keeps the first hit's Exploit; the script of `KitIssueStableTests` gets a third answer, by which the opener's Cleave takes Hew before round 1; `WeaponFrameTests.A_secondary_on_an_on_hit_frame_is_refused` becomes the case of a second target that is not there.

New file `tests/Core.Tests/CleaveChoiceTests.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Damage;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Step 7 of a Cleave's own hit (M1-20d Task 6; W 7.5: a Cleave re-enters the order at step 2; VG 6.4: one Technique per hit).
/// The Vanguard's greataxe hits the foe at (2,0) and cleaves unit 3 at (2,1).
/// </summary>
public class CleaveChoiceTests
{
    private static readonly GridPos Primary = new(2, 0);

    private static GameState Two(ulong seed, Unit hero, Unit? foe = null, params string[] effects) =>
        Scene(seed, hero, Greataxe, foe ?? ToughFoe(2, 2, 0), ToughFoe(3, 2, 1), effects);

    private static AttackResult? On(StepResult r, UnitId target) =>
        r.Events.OfType<AttackRolled>().SingleOrDefault(a => a.Target == target)?.Result;

    private static StepResult Answered(GameState s, bool take)
    {
        var r = Engine.Apply(s, new AnswerDecisionCommand(s.Pending!.Id, take ? Resolution.Take : Resolution.Decline), R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    // Every question up to the Cleave's declined; the state that asks about the Cleave's hit is the last.
    private static StepResult ToTheCleave(StepResult r)
    {
        while (r.State.Pending is { Kind: DecisionKind.OnHit } && r.State.Resolution!.Secondary is null)
        {
            var next = Answered(r.State, take: false);
            r = new StepResult(next.State, [.. r.Events, .. next.Events], CommandError.None);
        }

        return r;
    }

    // The first scene on which the primary's hit is plain and the Cleave hits as `crit` says, up to the Cleave's question.
    private static StepResult AtTheCleave(Func<ulong, GameState> make, bool crit = false)
    {
        StepResult Act(GameState s) => ToTheCleave(Attack(s));
        return Act(make(SeedWhere(make, Act, r =>
            r.Ok && On(r, F) is { Hit: true, Crit: false } && On(r, X) is { Hit: true } a && a.Crit == crit)));
    }

    [Fact]
    public void The_Cleaves_hit_asks_its_own_question()
    {
        var asked = AtTheCleave(seed => Two(seed, Vanguard(Hew, Press)));
        var frame = asked.State.Resolution!;
        Assert.Equal((X, F, Hew), (frame.Secondary, frame.Locked[frame.Index], frame.Candidate));
        Assert.Null(frame.Window);
        Assert.Equal((H, new GridPos(1, 1)), (asked.State.Pending!.Unit, asked.State.Pending.Source));

        // Nothing of the hit has landed: no damage on the second target, no VerbFired.
        Assert.Equal(typeof(DecisionRequested), asked.Events[^1].GetType());
        Assert.DoesNotContain(asked.Events, e => e is VerbFired or AbilityResolved || e is DamageRolled d && d.Target == X);

        var next = Answered(asked.State, take: false);
        Assert.Equal((X, Press), (next.State.Resolution!.Secondary, next.State.Resolution.Candidate));

        var hew = Answered(asked.State, take: true);
        Assert.Null(hew.State.Pending);
        Assert.Equal([Hew], Paid(hew));
        Assert.Equal(new DamagePart(DamageType.Slashing, 1, 4, 0), RollOn(hew, X).Parts[^1].Part);
        Assert.Equal(
            [typeof(DecisionResolved), typeof(AbilityCostPaid), typeof(DamageRolled), typeof(DamageDealt), typeof(VerbFired), typeof(AbilityResolved)],
            Types(hew));
        Assert.Equal((TurnKeys.Cleave, VerbResult.Applied), hew.Events.OfType<VerbFired>().Select(v => (v.Verb, v.Result)).Single());
    }

    /// <summary>
    /// Every question of a Cleave's hit is judged on the unit it hit, not on the first target, the first question and the ones
    /// after a decline alike: unit 3 is immune to slashing and to fire, so of Hew, Press and the fire charge only Press is asked.
    /// </summary>
    [Fact]
    public void The_Cleaves_questions_are_judged_on_the_unit_it_hit()
    {
        GameState Make(ulong seed) =>
            Give(Give(Two(seed, Vanguard(Hew, Press, FireCharge.Id)), X, "t.immune.slashing"), X, "t.immune.fire");
        StepResult Act(GameState s) => Landed(R, Attack(s));
        var r = Attack(Make(SeedWhere(Make, Act, x => x.Ok && On(x, F) is { Hit: true } && On(x, X) is { Hit: true })));

        var offers = new List<(UnitId? Second, string Candidate)>();
        while (r.State.Pending is { Kind: DecisionKind.OnHit })
        {
            offers.Add((r.State.Resolution!.Secondary, r.State.Resolution.Candidate));
            r = Answered(r.State, take: false);
        }

        Assert.Equal([(null, Hew), (null, Press), (null, FireCharge.Id), (X, Press)], offers);
    }

    /// <summary>Two hits, two Techniques; the last one spent on the first hit leaves nothing to ask about on the second.</summary>
    [Fact]
    public void Each_of_the_two_hits_may_take_a_Technique()
    {
        StepResult Both(GameState s) => Landed(R, Attack(s), Hew);
        GameState Make(ulong seed) => Two(seed, Vanguard(Hew));
        bool Hits(StepResult r) => On(r, F) is { Hit: true } && On(r, X) is { Hit: true };
        var r = Both(Make(SeedWhere(Make, Both, Hits)));
        Assert.Equal(["act.attack", Hew, Hew], Paid(r));
        Assert.Equal(0, Left(r.State));
        Assert.All(new[] { F, X }, id => Assert.Equal(new DamagePart(DamageType.Slashing, 1, 4, 0), RollOn(r, id).Parts[^1].Part));

        GameState One(ulong seed) => Pools.Spend(R, Make(seed), H, Pool, 1).Next;
        var last = Both(One(SeedWhere(One, Both, Hits)));
        Assert.Equal(["act.attack", Hew], Paid(last));
        Assert.Single(last.Events.OfType<DecisionRequested>());
    }

    [Fact]
    public void Hew_on_the_Cleaves_critical_hit_doubles()
    {
        var crit = Answered(AtTheCleave(seed => Two(seed, Vanguard(Hew)), crit: true).State, take: true);
        Assert.Equal([2, 2], RollOn(crit, X).Parts.Select(p => p.Faces.Length));
    }

    /// <summary>The push is of the second target, from the hero's square: (2,1) goes to (3,1), and the foe stays.</summary>
    [Fact]
    public void Press_on_the_Cleaves_hit_pushes_the_second_target()
    {
        var pushed = Answered(AtTheCleave(seed => Two(seed, Vanguard(Press))).State, take: true);
        var moved = Assert.Single(pushed.Events.OfType<ForcedMoved>());
        Assert.Equal(X, moved.Moved);
        Assert.Equal(new GridPos(3, 1), pushed.State.FindUnit(X)!.Pos);
        Assert.Equal(Primary, pushed.State.FindUnit(F)!.Pos);
    }

    [Fact]
    public void A_charges_condition_lands_on_the_second_target()
    {
        var clumsy = Answered(AtTheCleave(seed => Two(seed, Vanguard(ClumsyCharge.Id))).State, take: true);
        Assert.Contains(clumsy.State.Effects, e => e.EffectId == AbilityFixtures.Clumsy && e.Holder == X);
        Assert.DoesNotContain(clumsy.State.Effects, e => e.EffectId == AbilityFixtures.Clumsy && e.Holder == F);
    }

    /// <summary>
    /// The record's own damage, push and condition are the primary's. They neither land with the charge nor, a push of 3 being a
    /// hit's most, hide the charge's own push from the offer.
    /// </summary>
    [Fact]
    public void The_records_own_parts_stay_with_the_primary()
    {
        // The foe falls to the Sweep, so its push does not carry the Cleave's anchor away.
        GameState Make(ulong seed)
        {
            var hero = Vanguard(PushCharge.Id);
            return Two(seed, hero with { Abilities = hero.Abilities.Add(Sweep.Id) }, ToughFoe(2, 2, 0) with { Hp = 1 });
        }

        StepResult Act(GameState s) => ToTheCleave(Engine.Apply(s, new UseAbilityCommand(H, Sweep.Id, new UnitsTarget([F]), null), R));
        var asked = Act(Make(SeedWhere(Make, Act, r => r.Ok && On(r, F) is { Hit: true } && On(r, X) is { Hit: true })));
        Assert.Equal(PushCharge.Id, asked.State.Resolution!.Candidate);

        var taken = Answered(asked.State, take: true);
        Assert.Equal([DamageType.Slashing], RollOn(taken, X).Parts.Select(p => p.Part.Type));
        Assert.Equal(1, Assert.Single(taken.Events.OfType<ForcedMoved>()).Squares);
        Assert.DoesNotContain(taken.State.Effects, e => e.EffectId == AbilityFixtures.Clumsy);
    }

    /// <summary>A Cleave whose questions are all declined is the Cleave of a hero that holds no Technique.</summary>
    [Fact]
    public void Declined_is_the_Cleave_without_a_choice()
    {
        var asked = AtTheCleave(seed => Two(seed, Vanguard(Hew, Press)));
        ulong seed = SeedWhere(s => Two(s, Vanguard(Hew, Press)), s => ToTheCleave(Attack(s)), r =>
            r.Ok && On(r, F) is { Hit: true, Crit: false } && On(r, X) is { Hit: true, Crit: false });
        var declined = Landed(R, asked);
        var plain = Attack(Two(seed, Vanguard()));
        Assert.Equal(
            HeroReplayTests.Canon([.. plain.Events]),
            HeroReplayTests.Canon([.. declined.Events.Where(e => e is not (DecisionRequested or DecisionResolved))]));

        // The whole state, but for what the questions and the held Techniques themselves change: budgets, marks, streams too.
        var bare = declined.State with
        {
            NextDecisionId = plain.State.NextDecisionId,
            Units = [.. declined.State.Units.Select(u => u.Id == H ? u with { Abilities = plain.State.FindUnit(H)!.Abilities } : u)],
        };
        Assert.Equal(Snapshot.Save(plain.State), Snapshot.Save(bare));
    }

    /// <summary>
    /// The save holds the question, a primary that fell included, with the fields it had (save version 27), and its answers go on
    /// as without the save.
    /// </summary>
    [Fact]
    public void A_save_at_the_Cleaves_question_goes_on_the_same()
    {
        var asked = AtTheCleave(seed => Two(seed, Vanguard(Hew), ToughFoe(2, 2, 0) with { Hp = 1 }));
        Assert.Null(asked.State.FindUnit(F));
        string json = Snapshot.Save(asked.State);
        Assert.Contains("\"secondary\":3,\"primaryExploit\":0}", json);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        foreach (bool take in new[] { true, false })
        {
            var (kept, again) = (Answered(asked.State, take), Answered(loaded, take));
            Assert.Equal(HeroReplayTests.Canon([.. kept.Events]), HeroReplayTests.Canon([.. again.Events]));
            Assert.Equal(Snapshot.Save(kept.State), Snapshot.Save(again.State));
        }
    }

    /// <summary>A second target that falls to the charge does not stop the attack's close.</summary>
    [Fact]
    public void A_kill_with_the_Cleaves_charge_still_closes_the_verb()
    {
        var s = AtTheCleave(seed => Two(seed, Vanguard(Hew))).State;
        var weak = s with { Units = [.. s.Units.Select(u => u.Id == X ? u with { Hp = 1 } : u)] };
        var r = Answered(weak, take: true);
        Assert.Null(r.State.FindUnit(X));
        Assert.Single(r.Events.OfType<VerbFired>());
        Assert.Equal(1, Left(r.State));
    }

    /// <summary>The primary fell to the first hit and the last foe falls to the Cleave's charge: the fight ends, the attack closes.</summary>
    [Fact]
    public void The_last_foe_may_fall_to_the_Cleaves_charge()
    {
        var s = AtTheCleave(seed => Two(seed, Vanguard(Hew), ToughFoe(2, 2, 0) with { Hp = 1 })).State;
        var r = Answered(s with { Units = [.. s.Units.Select(u => u.Id == X ? u with { Hp = 1 } : u)] }, take: true);
        Assert.Null(r.State.Combat);
        Assert.Null(r.State.Resolution);
        Assert.Equal(
            [typeof(VerbFired), typeof(AbilityResolved), typeof(CombatEnded)],
            Types(r).Where(t => t == typeof(VerbFired) || t == typeof(AbilityResolved) || t == typeof(CombatEnded)));
    }

    // --- Bad frames ---

    [Theory]
    [InlineData("gone", "the secondary target 9 is not in the state")]
    [InlineData("of the party", "is of the user's faction")]
    [InlineData("the user", "is of the user's faction")]
    [InlineData("the primary", "is the user or the primary target")]
    [InlineData("not held", "no weapon grants one on a Cleave")]
    [InlineData("a window", "no reaction window and no save difficulty")]
    public void A_bad_Cleave_question_is_refused(string bad, string message)
    {
        var s = AtTheCleave(seed => Two(seed, Vanguard(Hew))).State;
        var frame = s.Resolution!;
        Snapshot.Load(Snapshot.Save(s));
        var broken = bad switch
        {
            "gone" => s with { Resolution = frame with { Secondary = new UnitId(9) } },
            "of the party" => s with
            {
                Units = [.. s.Units.Select(u => u.Id == X ? Hero(3, 2, 1) : u)],
            },
            "the user" => s with { Resolution = frame with { Secondary = H } },
            "the primary" => s with { Resolution = frame with { Secondary = F } },
            "not held" => s with { Resolution = frame with { Candidate = "ability.item.thunderous" } },
            "a window" => s with { Resolution = frame with { Window = ReactionTrigger.AttackRoll } },
            _ => throw new ArgumentException(bad),
        };
        var ex = Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(Snapshot.Save(broken)));
        Assert.Contains(message, ex.Message, StringComparison.Ordinal);
    }

    /// <summary>A first hit's question that a save turned into a Cleave's throws at the answer: no Cleave was made this turn.</summary>
    [Fact]
    public void A_question_that_names_a_second_target_without_a_Cleave_throws()
    {
        GameState Make(ulong seed) => Scene(seed, Vanguard(Hew), Longsword, ToughFoe(2, 2, 1), ToughFoe(3, 2, 0));
        var s = Attack(Hitting(Make)).State;
        var forged = Snapshot.Load(Snapshot.Save(s with { Resolution = s.Resolution! with { Secondary = X } }));
        Assert.Throws<InvalidOperationException>(() => Answered(forged, take: true));
        Assert.Throws<InvalidOperationException>(() => Answered(forged, take: false));
    }

    /// <summary>
    /// A question about a charge the user does not hold throws at the answer, as a primary's does. (That the offer never names a
    /// weapon's grant on a Cleave: <see cref="HeldChargeTests.A_cleave_second_hit_takes_no_grant"/>.)
    /// </summary>
    [Fact]
    public void An_answer_to_a_charge_the_user_does_not_hold_throws()
    {
        var s = AtTheCleave(seed => Two(seed, Vanguard(Hew))).State;
        var other = s with { Resolution = s.Resolution! with { Candidate = Press } };
        Assert.Throws<InvalidOperationException>(() => Answered(other, take: true));
    }
}
```

```diff
=== tests/Core.Tests/CleaveTests.cs
@@ -24 +24 @@
-/// min(0, Strength), offers no step 7, and spends <see cref="TurnKeys.Cleave"/> once per turn. The hero (1, Strength 2) at
+/// min(0, Strength), asks its own step 7 (<see cref="CleaveChoiceTests"/>), and spends <see cref="TurnKeys.Cleave"/> once per turn. The hero (1, Strength 2) at
@@ -499 +499 @@
-    public void A_Cleave_hit_offers_no_step_7()
+    public void A_Cleave_hit_offers_its_own_step_7()
@@ -501 +501,2 @@
-        // The hero holds the onHit fixture: the primary's hit asks; declined, the Cleave hits and asks nothing.
+        // The hero holds the onHit fixture: the primary's hit asks; declined, the Cleave hits and asks again (M1-20d;
+        // CleaveChoiceTests has the rest). Declined too, the attack closes as a Cleave does.
@@ -519,3 +520,7 @@
-        Assert.DoesNotContain(answered.Events, e => e is DecisionRequested);
-        Assert.Null(answered.State.Pending);
-        AssertVerb(answered, H, X, VerbResult.Applied);
+        Assert.Equal(DecisionKind.OnHit, answered.State.Pending!.Kind);
+        Assert.Equal((X, F), (answered.State.Resolution!.Secondary, answered.State.Resolution.Locked[0]));
+        Assert.DoesNotContain(answered.Events, e => e is VerbFired);
+
+        var closed = Ok(R, answered.State, new AnswerDecisionCommand(answered.State.Pending.Id, Resolution.Decline));
+        Assert.Null(closed.State.Pending);
+        AssertVerb(closed, H, X, VerbResult.Applied);
@@ -817,0 +823,25 @@
+    /// <summary>
+    /// The Cleave's own step 7 keeps the primary's Exploit too (M1-20d): the attacker is a party unit with the shot's profile,
+    /// holding the onHit fixture; both questions are declined, and the attack closes once, with the dice the frame carried.
+    /// </summary>
+    [Fact]
+    public void A_Cleaves_step_7_keeps_the_primarys_Exploit()
+    {
+        var hero = Hero(1, 1, 1, dex: 3, level: 4);
+        GameState Make(ulong seed) => Give(
+            Scene(ShotRules, seed, weapon: Handaxe, hero: Holding(Holding(hero, MonsterShot.Id), OnHitId), primary: ToughFoe(2, 2, 1)), H, KeenId);
+        StepResult Declined(StepResult r) =>
+            r.State.Pending is { Kind: DecisionKind.OnHit } p
+                ? Engine.Apply(r.State, new AnswerDecisionCommand(p.Id, Resolution.Decline), ShotRules)
+                : r;
+
+        var s = Make(SeedWhere(Make, x => Declined(Strike(ShotRules, x)), r => r.Ok && r.State.Resolution?.Secondary == X));
+        var asked = Declined(Strike(ShotRules, s));
+        Assert.Equal(1, asked.State.Resolution!.PrimaryExploit);
+        Assert.DoesNotContain(asked.Events, e => e is ExploitApplied or VerbFired);
+
+        var closed = Declined(asked);
+        Assert.Equal([typeof(VerbFired), typeof(ExploitApplied), typeof(AbilityResolved)], Types(closed)[^3..]);
+        Assert.Equal(new ExploitApplied(H, 1, 6, false), closed.Events[^2]);
+    }
+
```

```diff
=== tests/Core.Tests/HeldChargeTests.cs
@@ -222,2 +222,2 @@
-        // Pin: passes at HEAD as to the Cleave (it never reaches step 7); the positive control is
-        // A_held_item_grant_is_asked_on_the_own_turn.
+        // The Cleave's hit has its own step 7 since M1-20d, for the abilities the user holds; a weapon's grant is not asked
+        // about there. The positive control is A_held_item_grant_is_asked_on_the_own_turn.
```

```diff
=== tests/Core.Tests/KitIssueStableTests.cs
@@ -133 +133 @@
-    /// The hero declines both Techniques on the opener and takes Hew on the last attack.
+    /// The hero declines both Techniques on the opener's hit, takes Hew on its Cleave's hit and Hew again on the last attack.
@@ -153,0 +154 @@
+        Answer(3, take: true),
@@ -164 +165 @@
-        Answer(3, take: true),
+        Answer(4, take: true),
@@ -194 +195 @@
-        Assert.Equal(["ability.vanguard.hew"], events.OfType<AbilityCostPaid>().Select(p => p.AbilityId).Where(id => id != "act.attack"));
+        Assert.Equal(["ability.vanguard.hew", "ability.vanguard.hew"], events.OfType<AbilityCostPaid>().Select(p => p.AbilityId).Where(id => id != "act.attack"));
```

```diff
=== tests/Core.Tests/TechniqueKit.cs
@@ -55,0 +56,3 @@
+    /// <summary>A charge that applies a condition (<see cref="AbilityFixtures.Clumsy"/>) and deals nothing, one Technique.</summary>
+    public static readonly AbilityDefinition ClumsyCharge = OnHitFixture with { Id = "test.onhit.clumsy", Pool = new PoolUse(Pool, 1) };
+
@@ -58,0 +62,8 @@
+    /// <summary><c>act.attack</c> with damage, a push of 3 and a condition of its own, none of which a Cleave has.</summary>
+    public static readonly AbilityDefinition Sweep =
+        ItemFixtures.Repository().All<AbilityDefinition>().Single(a => a.Id == "act.attack") with
+        {
+            Id = "test.sweep", Damage = [new DamagePart(DamageType.Fire, 0, 0, 1)],
+            ForcedMovement = [new ForcedPart(ForcedKind.Push, 3, false)], Effects = [new AbilityEffect(AbilityFixtures.Clumsy)],
+        };
+
@@ -61 +72 @@
-        abilities: [FireCharge, MixedCharge, PushCharge, FirePush, AbilityFixtures.Opportunity()],
+        abilities: [FireCharge, MixedCharge, PushCharge, FirePush, ClumsyCharge, Sweep, AbilityFixtures.Opportunity()],
```

```diff
=== tests/Core.Tests/WeaponFrameTests.cs
@@ -447 +447 @@
-    public void A_secondary_on_an_on_hit_frame_is_refused()
+    public void A_secondary_on_an_on_hit_frame_must_be_in_the_state()
@@ -449 +449 @@
-        // Only a Cleave follow-up's reaction frame names a secondary target (lead's call 7); an on-hit frame never does.
+        // M1-20d: an on-hit frame may name the unit a Cleave hit (CleaveChoiceTests has the other refusals).
@@ -454 +454 @@
-        Assert.Contains("reaction frame", ex.Message);
+        Assert.Contains("the secondary target 3 is not in the state", ex.Message);
```

- [ ] **Step 2: See them fail.** Expected: 23 failures and 9,515 passes. `CleaveChoiceTests.Declined_is_the_Cleave_without_a_choice` passes already: it is a pin. Among the failures: the changed tests above, the new one in `CleaveTests`, and the rest of `CleaveChoiceTests`.
- [ ] **Step 3: Write the code.**

```diff
=== src/Core/Abilities/AbilityFrame.cs
@@ -40,2 +40,3 @@
-/// resume plans as the command did. <see cref="Secondary"/> is a Cleave follow-up's second target (lead's call 7), set
-/// only on a reaction frame: it is the asked reactor, and <c>Locked[Index]</c> stays the primary. <see cref="PrimaryExploit"/>
+/// resume plans as the command did. <see cref="Secondary"/> is a Cleave follow-up's second target (lead's call 7), and
+/// <c>Locked[Index]</c> stays the primary: on a reaction frame it is the asked reactor, and on an OnHit frame (M1-20d) the
+/// unit the Cleave hit, <see cref="User"/> being asked about a charge of its own on that hit. <see cref="PrimaryExploit"/>
```

```diff
=== src/Core/Abilities/Resolution.cs
@@ -167 +167,2 @@
-    /// checked as a weapon attack's is, the roll and its damage land, and, while the run goes on, the attack's
+    /// checked as a weapon attack's is, and the roll lands; on the user's own turn its hit may first ask its own step 7
+    /// (M1-20d), and <see cref="ContinueOnHit"/> goes on from there. While the run goes on, the attack's
@@ -310,2 +311,4 @@
-    /// call 18). Nothing is drawn before the landing. Then the remaining targets and <see cref="AbilityResolved"/> follow
-    /// as in <see cref="Use"/>. The caller raises <see cref="DecisionResolved"/> first.
+    /// call 18). Nothing is drawn before the landing. A frame that names an <see cref="AbilityFrame.Secondary"/> is a Cleave's
+    /// hit on that unit (M1-20d): the plan is the Cleave's, the candidate one the user holds, and the Cleave lands
+    /// (<see cref="CleaveLanded"/>) and closes step 15 (<see cref="CleaveClosed"/>). Then the remaining targets and
+    /// <see cref="AbilityResolved"/> follow as in <see cref="Use"/>. The caller raises <see cref="DecisionResolved"/> first.
@@ -316 +319,2 @@
-    /// it on this plan (<see cref="ItemPools.Grants"/>; M1-16e-3 lead's call 20).
+    /// it on this plan (<see cref="ItemPools.Grants"/>; M1-16e-3 lead's call 20). A frame that names a second target belongs to
+    /// a user that has made a Cleave this turn (M1-20d; the key <c>verb.cleave</c>).
@@ -350 +353,0 @@
-        var target = frame.Locked[frame.Index];
@@ -354,2 +357,14 @@
-        var role = DeclaredRole(use);
-        var plan = Replan(rules, s, use, target, frame, role, recorded: null);
+
+        // M1-20d: a Cleave's own step 7 asks about its hit on the second target; the record adds nothing to a Cleave.
+        bool cleaving = frame.Secondary is not null;
+        if (cleaving && !WeaponAttack.Spent(s, frame.User, TurnKeys.Cleave))
+        {
+            throw new InvalidOperationException(
+                $"The suspended weapon attack of unit {frame.User.Value} names a second target, but it made no Cleave this turn.");
+        }
+
+        var primary = frame.Locked[frame.Index];
+        var target = frame.Secondary ?? primary;
+        var role = cleaving ? AttackRole.Cleave : DeclaredRole(use);
+        var attack = cleaving ? CleaveRecord(ability) : ability;
+        var plan = Replan(rules, s, use, primary, frame, role, recorded: null);
@@ -374 +389 @@
-        else if (NextOnHit(rules, s, frame.User, target, ability, plan, role, frame.Candidate) is { } next)
+        else if (NextOnHit(rules, s, frame.User, target, attack, plan, role, frame.Candidate) is { } next)
@@ -380 +395,5 @@
-        s = LandWeapon(rules, s, use, target, plan, result, events, charge);
+        s = cleaving
+            ? CleaveClosed(
+                CleaveLanded(rules, s, use, target, plan, result, charge, events), use.User, target, plan, hit: true,
+                frame.PrimaryExploit, events)
+            : LandWeapon(rules, s, use, target, plan, result, events, charge);
@@ -383 +402 @@
-            // M1-16c-2 Task 11 (defensive: no M1 on-hit fixture holds a Cleave weapon): the landing's Cleave asked, so the
+            // M1-16c-2 Task 11: the landing's Cleave asked, in its target's window or at its own step 7 (M1-20d), so the
@@ -1255,4 +1274,3 @@
-    // (CleaveStruck: AttackRolled, and on a hit the damage). AttackDeclared and the attack facts are not raised or written
-    // again, and nothing is drawn. While the run goes on, step 15 closes as LandWeapon closes it for an unsuspended
-    // Cleave: its VerbFired, then the primary's ExploitApplied when it took Exploit (a Cleave weapon's primary has the
-    // verb, so it never aims: ViaAim false). Continue then goes on to the remaining targets.
+    // (CleaveStruck: AttackRolled, and on a hit its step 7 and the damage). AttackDeclared and the attack facts are not
+    // raised or written again, and nothing is drawn. A step 7 that asks suspends the use again (M1-20d), and ContinueOnHit
+    // closes step 15; else CleaveClosed does here. Continue then goes on to the remaining targets.
@@ -1263,3 +1281,15 @@
-        var cleave = Replan(rules, s, use, frame.Locked[frame.Index], frame, AttackRole.Cleave, frame.Setup);
-        VerbFired closing;
-        (s, closing) = CleaveStruck(rules, s, use.User, frame.Secondary!.Value, cleave, setup, frame.Roll, fired.Parried, events);
+        var primary = frame.Locked[frame.Index];
+        var second = frame.Secondary!.Value;
+        var cleave = Replan(rules, s, use, primary, frame, AttackRole.Cleave, frame.Setup);
+        (s, var hit) = CleaveStruck(
+            rules, s, use, primary, second, cleave, setup, frame.Roll, fired.Parried, frame.PrimaryExploit, events);
+        return hit is { } landed ? CleaveClosed(s, use.User, second, cleave, landed, frame.PrimaryExploit, events) : s;
+    }
+
+    // Step 15 of an attack whose Cleave finished after a suspension (DecideCleave, and ContinueOnHit for a Cleave's step 7,
+    // M1-20d), while the run goes on, as LandWeapon closes it for an unsuspended one: the Cleave's VerbFired, then the
+    // primary's ExploitApplied when it took Exploit (a Cleave weapon's primary has the verb, so it never aims: ViaAim false).
+    private static GameState CleaveClosed(
+        GameState s, UnitId user, UnitId second, AttackPlan cleave, bool hit, int primaryExploit,
+        ImmutableArray<GameEvent>.Builder events)
+    {
@@ -1268,2 +1298,2 @@
-            events.Add(closing);
-            if (frame.PrimaryExploit > 0)
+            events.Add(CleaveFired(user, second, hit));
+            if (primaryExploit > 0)
@@ -1271 +1301 @@
-                events.Add(new ExploitApplied(use.User, frame.PrimaryExploit, cleave.Source.Die.Sides, ViaAim: false));
+                events.Add(new ExploitApplied(user, primaryExploit, cleave.Source.Die.Sides, ViaAim: false));
@@ -1277,0 +1308,4 @@
+    // The Cleave's VerbFired for step 15: Applied on a hit of `second`, Missed on a miss.
+    private static VerbFired CleaveFired(UnitId user, UnitId second, bool hit) =>
+        new(TurnKeys.Cleave, user, [second], hit ? VerbResult.Applied : VerbResult.Missed);
+
@@ -1416 +1450 @@
-    /// (<c>DecideCleave</c>) raises it. On a target that stands after step 8, Topple (step 9, <see cref="Toppled"/>) runs
+    /// (<c>DecideCleave</c>) raises it. So it does when the Cleave's hit asks its own step 7 (M1-20d; <see cref="ContinueOnHit"/>). On a target that stands after step 8, Topple (step 9, <see cref="Toppled"/>) runs
@@ -1480 +1514,2 @@
-            // M1-16c-2 Task 11: the Cleave's window asked, so the attack suspended; DecideCleave closes step 15.
+            // M1-16c-2 Task 11: the Cleave asked, in its target's window or at its own step 7 (M1-20d), so the attack
+            // suspended; DecideCleave or ContinueOnHit closes step 15.
@@ -1731,4 +1766,4 @@
-    // through Harm, the crit the roll's. No step 7, no record damage, effects or forced movement, no Graze, and the
-    // Attack action's counters are untouched. Returns the VerbFired (Applied or Missed) for LandWeapon to raise at step
-    // 15; null when there is no step 12, or when the use suspended (the state then holds the frame, and DecideCleave
-    // raises step 15).
+    // through Harm, the crit the roll's. On its hit step 7 asks on the user's own turn (M1-20d; CleaveStruck). No record
+    // damage, effects or forced movement (CleaveRecord), no Graze, and the Attack action's counters are untouched. Returns
+    // the VerbFired (Applied or Missed) for LandWeapon to raise at step 15; null when there is no step 12, or when the use
+    // suspended (the state then holds the frame, and DecideCleave or ContinueOnHit raises step 15).
@@ -1784 +1819,3 @@
-        return CleaveStruck(rules, after, user, second, cleave, setup, roll, fired.Parried, events);
+        (s, var hit) = CleaveStruck(
+            rules, after, use, target, second, cleave, setup, roll, fired.Parried, plan.ExploitDice, events);
+        return (s, hit is { } landed ? CleaveFired(user, second, landed) : null);
@@ -1788,6 +1825,11 @@
-    // AttackRolled on `second`, and on a hit the Cleave plan's parts through Harm, the crit the roll's after step 6's crit
-    // guard (WeaponAttack.AtStepSix; M1-17g-2), whose charge is spent before the damage roll (CritGuardSpent); on a miss,
-    // Binding Parry (BindingParried, `parried` from the caller). Returns the VerbFired (Applied or Missed) for step 15.
-    private static (GameState Next, VerbFired Fired) CleaveStruck(
-        RulesContext rules, GameState s, UnitId user, UnitId second, AttackPlan cleave, ContestSetup setup, D20Roll roll,
-        bool parried, ImmutableArray<GameEvent>.Builder events)
+    // AttackRolled on `second`, the crit the roll's after step 6's crit guard (WeaponAttack.AtStepSix; M1-17g-2). On a hit,
+    // step 7 (M1-20d; W 7.5: a Cleave re-enters the order; VG 6.4: one Technique per hit, and this is another hit): on
+    // the user's own turn the first onHit ability it holds suspends the use (NextOnHit; a weapon's grants never act on a
+    // Cleave, ItemPools.Grants). The frame is an OnHit frame that stays on the `primary`'s index, names `second`, holds the
+    // setup after the window and carries the primary's Exploit dice, `exploit`; ContinueOnHit goes on. Off the own turn no
+    // charge is taken on a Cleave, whatever the policy. Else CleaveLanded. On a miss, Binding Parry only (`parried` from the
+    // caller; lead's call 3: a Cleave has no Topple; W 7.5 6b: applied and missed). Returns whether it hit, for step 15, or
+    // null when the use suspended.
+    private static (GameState Next, bool? Hit) CleaveStruck(
+        RulesContext rules, GameState s, InFlight use, UnitId primary, UnitId second, AttackPlan cleave, ContestSetup setup,
+        D20Roll roll, bool parried, int exploit, ImmutableArray<GameEvent>.Builder events)
@@ -1796,2 +1838,2 @@
-        events.Add(new AttackRolled(user, second, result));
-        if (result.Hit)
+        events.Add(new AttackRolled(use.User, second, result));
+        if (!result.Hit)
@@ -1799,6 +1841 @@
-            s = CritGuardSpent(rules, s, second, cleave, roll, events);
-            var (damage, rolled) = Damage.Roll(s, cleave.Parts, result.Crit);
-            events.Add(new DamageRolled(second, damage));
-            var (harm, next) = Harm.Deal(rules, rolled, second, damage);
-            events.AddRange(harm.Events);
-            s = next;
+            return (BindingParried(rules, s, second, use.User, parried, events), false);
@@ -1807,2 +1844 @@
-        // Lead's call 3: a Cleave has no Topple, so its miss gets Binding Parry only (W 7.5 6b: applied and missed).
-        if (!result.Hit)
+        if (NextOnHit(rules, s, use.User, second, CleaveRecord(use.Ability), cleave, AttackRole.Cleave, after: null) is { } candidate)
@@ -1810 +1846,5 @@
-            s = BindingParried(rules, s, second, user, parried, events);
+            var frame = new AbilityFrame(
+                use.User, use.Ability.Id, use.Target, use.Locked, use.Locked.IndexOf(primary), null, setup, roll, candidate, null, [],
+                Harmful: false, Mode: use.Mode, Weapon: cleave.Source.Instance, AttackAbility: cleave.Spec.Ability,
+                Aim: cleave.Aim, DeclineVerb: use.DeclineVerb, Secondary: second, PrimaryExploit: exploit);
+            return (Suspend(s, frame, events, DecisionKind.OnHit, use.User), null);
@@ -1813 +1853 @@
-        return (s, new VerbFired(TurnKeys.Cleave, user, [second], result.Hit ? VerbResult.Applied : VerbResult.Missed));
+        return (CleaveLanded(rules, s, use, second, cleave, result, charge: null, events), true);
@@ -1815,0 +1856,28 @@
+    // A Cleave's hit on `second` lands (CleaveStruck, and ContinueOnHit once its step 7 is answered; M1-20d): the crit
+    // guard's charge, then step 8, the Cleave plan's parts and the taken `charge`'s (WeaponAttack.ChargeDamage), then, for a
+    // charge on a target that stands, its forced movement (step 10) and its effects or its save (step 11), as LandWeapon
+    // lands them. The record adds nothing (CleaveRecord), and a Cleave has no other verb and takes no Exploit.
+    private static GameState CleaveLanded(
+        RulesContext rules, GameState s, InFlight use, UnitId second, AttackPlan cleave, AttackResult result,
+        AbilityDefinition? charge, ImmutableArray<GameEvent>.Builder events)
+    {
+        s = CritGuardSpent(rules, s, second, cleave, result.Roll, events);
+        var bare = use with { Ability = CleaveRecord(use.Ability) };
+        (s, bool alive) = LandDamage(
+            rules, s, bare, second, result.Crit, events,
+            charge is null ? cleave.Parts : cleave.Parts.AddRange(WeaponAttack.ChargeDamage(cleave, charge)));
+        if (alive && charge is not null)
+        {
+            var parts = WeaponAttack.StepTenOf(rules, s, use.User, second, bare.Ability, cleave, charge).Parts;
+            (s, _) = LandRest(rules, s, bare, second, parts, new DamageEvent(TransformUsed: false), charge, events);
+        }
+
+        return s;
+    }
+
+    // The record a Cleave's hit is made with: `ability` without its own damage, effects and forced movement, which are the
+    // primary's (M1-16c-2 lead's call 7). M1-22, whose monster attacks are the first records
+    // with parts of their own, decides what they add to a Cleave.
+    private static AbilityDefinition CleaveRecord(AbilityDefinition ability) =>
+        ability with { Damage = [], Effects = [], ForcedMovement = [] };
+
@@ -1818 +1886 @@
-    // CleaveStruck, before the damage roll), after the last Replan, so an attack resumed from an OnHit, Parry or Cleave ask
+    // CleaveLanded, before the damage roll), after the last Replan, so an attack resumed from an OnHit, Parry or Cleave ask
```

```diff
=== src/Core/Run/Versions.cs
@@ -20 +20 @@
-…hits ask; the off-turn onHit policy <c>ifKills</c>. Version 39 (M1-20c): Bar the Way acts: a unit th…
+…hits ask; the off-turn onHit policy <c>ifKills</c>; a Cleave's hit on the user's own turn asks its own <c>onHit</c> choice, of the abilities the user holds. Version 39 (M1-20c): Bar the Way acts: a unit th…
```

```diff
=== src/Core/State/GameState.cs
@@ -610,3 +610,4 @@
-    /// or aim. A weapon frame's secondary target (M1-16c-2 lead's call 7) is held only under a reaction decision, is neither
-    /// the user nor <c>Locked[Index]</c>, and is the asked reactor (so a party unit in the state); its primary Exploit is
-    /// at least 0, and 0 without a secondary target. Any other frame holds no verb opt-out, secondary target or primary
+    /// or aim. A weapon frame's secondary target (M1-16c-2 lead's call 7) is neither the user nor
+    /// <c>Locked[Index]</c>. Under a reaction decision it is the asked reactor (so a party unit in the state); under an on-hit
+    /// decision (M1-20d) it is the unit a Cleave hit: in the state, not of the user's faction, and the user holds the
+    /// candidate. Its primary Exploit is at least 0, and 0 without a secondary target. Any other frame holds no verb opt-out, secondary target or primary
@@ -777,2 +778,3 @@
-            // M1-16c-2 lead's call 7: a Cleave follow-up's frame names its second target, which is the asked reactor, and
-            // carries the primary's Exploit dice; any other weapon frame names none and carries 0.
+            // M1-16c-2 lead's call 7: a Cleave follow-up's frame names its second target, which is the asked reactor or, on
+            // an on-hit frame (M1-20d), the unit it hit (CheckOnHit), and carries the primary's Exploit dice; any other
+            // weapon frame names none and carries 0.
@@ -781,5 +782,0 @@
-                if (!reaction)
-                {
-                    throw new ArgumentException("Invalid frame: only a reaction frame names a secondary target.", param);
-                }
-
@@ -857,0 +855,2 @@
+    // M1-20d: a frame that names a secondary target asks about a Cleave's hit on it: a unit in the state, not of the party,
+    // and the candidate is held, since a weapon's grants never act on a Cleave.
@@ -877,0 +877,11 @@
+        if (f.Secondary is { } second)
+        {
+            var struck = units.FirstOrDefault(u => u.Id == second)
+                ?? throw new ArgumentException($"Invalid frame: the secondary target {second.Value} is not in the state.", param);
+            if (struck.Faction == user.Faction)
+            {
+                throw new ArgumentException(
+                    $"Invalid frame: the secondary target {second.Value} of an on-hit frame is of the user's faction.", param);
+            }
+        }
+
@@ -879,0 +890,6 @@
+            if (f.Secondary is not null)
+            {
+                throw new ArgumentException(
+                    $"Invalid frame: the on-hit user {user.Id.Value} does not hold '{f.Candidate}', and no weapon grants one on a Cleave.", param);
+            }
+
```

- [ ] **Step 4: Run the verification set.** Expected Core.Tests: **9,538**; no hash moves.
- [ ] **Step 5: Mutation checks.**

| Change | Failures | Named test |
|---|---|---|
| the Cleave never asks | 24 | `CleaveChoiceTests.The_Cleaves_hit_asks_its_own_question` |
| the charge's damage is dropped on the Cleave | 3 | `CleaveChoiceTests.The_Cleaves_hit_asks_its_own_question` |
| the charge's push and effects are dropped on the Cleave | 3 | `CleaveChoiceTests.Press_on_the_Cleaves_hit_pushes_the_second_target` |
| `CleaveRecord` keeps the record's parts | 1 | `CleaveChoiceTests.The_records_own_parts_stay_with_the_primary` |
| the frame carries 0 for the first hit's Exploit | 1 | `CleaveTests.A_Cleaves_step_7_keeps_the_primarys_Exploit` |
| an answered Cleave does not raise its `VerbFired` | 11 | `CleaveChoiceTests.The_Cleaves_hit_asks_its_own_question` |
| after a decline the Cleave asks about no other charge | 2 | `CleaveChoiceTests.The_Cleaves_hit_asks_its_own_question` |
| a load accepts a second target of the party | 2 | `CleaveChoiceTests.A_bad_Cleave_question_is_refused` |
| a load accepts a candidate that the user does not hold | 1 | `CleaveChoiceTests.A_bad_Cleave_question_is_refused` |
| the offer is judged on the first target | 4 | `CleaveChoiceTests.A_save_at_the_Cleaves_question_goes_on_the_same` |
| after a decline the next charge is judged on the first target | 1 | `CleaveChoiceTests.The_Cleaves_questions_are_judged_on_the_unit_it_hit` |
| an answer accepts a second target without a Cleave this turn | 1 | `CleaveChoiceTests.A_question_that_names_a_second_target_without_a_Cleave_throws` |

- [ ] **Step 6: Commit.**

```bash
git add src/Core/Abilities/AbilityFrame.cs src/Core/Abilities/Resolution.cs src/Core/Run/Versions.cs src/Core/State/GameState.cs tests/Core.Tests/CleaveChoiceTests.cs tests/Core.Tests/CleaveTests.cs tests/Core.Tests/HeldChargeTests.cs tests/Core.Tests/KitIssueStableTests.cs tests/Core.Tests/TechniqueKit.cs tests/Core.Tests/WeaponFrameTests.cs
git commit -m "M1-20d: a Cleave's hit asks its own step 7" -m "Co-Authored-By: <the implementer's own model> <noreply@anthropic.com>"
```

---

### Task 7: Replay, the rules of a charge, and the preview

**Files:**
- Modify: none
- Create: `tests/Core.Tests/TechniqueReplayTests.cs`

**Interfaces:** none new. It tests what is built.

- [ ] **Step 1: Write the tests.** Two scripts with declined and taken questions, a Cleave's questions and the policy command, one of them with an opportunity attack that pays under `ifKills`, replayed from their logs and cut by a save at every command; 300 random fights; and the preview against the declined attack for five weapons.

New file `tests/Core.Tests/TechniqueReplayTests.cs`:

```csharp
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
    // there; and sets the off-turn policy. Then unit 3 leaves its reach, and the opportunity attack has nothing left to take,
    // or one Technique; its hit then stops unit 3 (Bar the Way), so there is no second step.
    private static Func<GameState, Command>[] Script(bool keep) =>
    [
        _ => Hit(F),
        s => Answer(s, take: false),
        s => Answer(s, take: true),
        .. keep ? [s => Answer(s, take: false), s => Answer(s, take: false)] : new Func<GameState, Command>[] { s => Answer(s, take: true) },
        _ => new SetOnHitPolicyCommand(H, OnHitPolicy.IfKills),
        _ => new EndTurnCommand(H),
        _ => new EndTurnCommand(F),
        _ => new MoveCommand(X, Direction.E),
        .. keep ? [] : new Func<GameState, Command>[] { _ => new MoveCommand(X, Direction.E) },
        _ => new EndTurnCommand(X),
    ];

    private sealed record Played(List<Command> Commands, List<GameEvent> Events, GameState Final, int Asked);

    // Null when a command is refused or a question is not where the script expects it, so a seed can be searched for.
    private static Played? Play(GameState s, bool keep, int cut = -1)
    {
        var script = Script(keep);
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

    /// <summary>With <paramref name="keep"/>, the opportunity attack pays for Hew under <c>ifKills</c>, with no question.</summary>
    [Theory]
    [InlineData(false, 60, 3)]
    [InlineData(true, 20, 4)]
    public void A_fight_with_every_question_replays_and_survives_a_save_at_every_command(bool keep, int hp, int asked)
    {
        string[] Techniques(Played? p) =>
            p is null ? [] : [.. p.Events.OfType<AbilityCostPaid>().Select(x => x.AbilityId).Where(id => id != AttackId)];
        ulong seed = 0;
        while (Techniques(Play(Start(seed, hp), keep)).Length < 2)
        {
            seed++;
            Assert.True(seed < 500, "no seed plays the script");
        }

        var played = Play(Start(seed, hp), keep)!;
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
            var again = Play(Start(seed, hp), keep, cut)!;
            Assert.Equal(HeroReplayTests.Canon(played.Events), HeroReplayTests.Canon(again.Events));
            Assert.Equal(Snapshot.Save(played.Final), Snapshot.Save(again.Final));
        }
    }

    /// <summary>
    /// Whatever is answered, over 300 seeds, weapons, own turns and opportunity attacks under every policy: a hit pays for at most
    /// one charge, a miss for none, no more Techniques are spent than the hero has, each is paid before its hit's damage roll, and
    /// every state on the way loads as it was saved.
    /// </summary>
    [Fact]
    public void No_order_of_answers_breaks_the_rules_of_a_charge()
    {
        string[] weapons = [Greataxe, Longsword, "item.weapon.warhammer", "item.weapon.thudding_greatclub"];
        int paid = 0;
        int cleaved = 0;
        for (int seed = 1; seed <= 300; seed++)
        {
            var random = new Random(seed);
            var hero = Granted with { OffTurnOnHit = (OnHitPolicy)random.Next(3) };
            GameState s = Scene((ulong)seed, hero, weapons[random.Next(weapons.Length)], ToughFoe(2, 2, 0), ToughFoe(3, 2, 1) with { Hp = random.Next(1, 30) });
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

            Do(Hit(F));
            Do(new EndTurnCommand(H));
            foreach (var foe in new[] { F, X })
            {
                if (s.Ended is null && s.FindUnit(foe) is not null && s.Combat?.CurrentUnit == foe)
                {
                    Do(new MoveCommand(foe, Direction.E));
                    Do(new EndTurnCommand(foe));
                }
            }

            paid += Check(events, seed);
            Assert.Equal(2 - events.OfType<AbilityCostPaid>().Count(p => p.AbilityId is Hew or Press), Left(s));
        }

        Assert.True(paid > 100 && cleaved > 20, $"{paid} paid, {cleaved} questions on a Cleave");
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
```

- [ ] **Step 2: Run the verification set.** Expected Core.Tests: **9,546**; no hash moves. The tests are of built behaviour, so they pass at once: the mutation shows that they can fail.
- [ ] **Step 3: Mutation check.**

| Change | Failures | Named test |
|---|---|---|
| `ContinueOnHit` asks about the next charge after a taken one | 9 | `TechniqueReplayTests.No_order_of_answers_breaks_the_rules_of_a_charge` |

- [ ] **Step 4: Commit.**

```bash
git add tests/Core.Tests/TechniqueReplayTests.cs
git commit -m "M1-20d: Press and Hew replay, and the preview is the declined attack" -m "Co-Authored-By: <the implementer's own model> <noreply@anthropic.com>"
```

---

### Task 8: Close-out docs

**Files:**
- Modify: `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/README.md`, `docs/roadmap/m2-full-run.md`, `docs/effects-vocabulary.md`, `docs/superpowers/specs/2026-11-18-vanguard-class-design.md` (VG), `2026-11-17-weapons-design.md` (W)

**Interfaces:** none. Line numbers are those of `7fc07d5`; find each place by its text. Quoted text is wrapped to the file's width. Nothing may say or suggest that the owner approved a point. `content/README.md` was changed in Tasks 1 and 3.

- [ ] **Step 1: `m1-vertical-slice.md`, the M1-20 section and three lines of M1-16.** Edit from the bottom up, so that the line numbers hold.

| Line | Edit |
|---|---|
| :1457, :1710, :1732 | "`ifKills` to M1-20" becomes "`ifKills` to M1-20 (built in M1-20d)", three times |
| :2704 | "(Patch Up since M1-20b; the others from 20d and 20e)" becomes "(Patch Up since M1-20b, Press and Hew since M1-20d; Empower from 20e)" |
| :2710 | "M1-20d: Press and Hew." becomes "**M1-20d (built, [plan](../superpowers/plans/2026-12-25-m1-20d-press-and-hew.md)):** Press and Hew (rules 40, save 27; no box)." |
| :2714 | "`ifKills` here with Hew (M1-16e owner answer 21)" becomes "`ifKills` here with Hew (M1-16e owner answer 21) [built in M1-20d: `IfKillsTests`]" |
| :2721 | "read from M1-20d" becomes "read since M1-20d: `PressTests`" |
| :2733 | "the damage acts in M1-20d]" becomes "the damage acts since M1-20d: `HewTests`]" |
| :2735 | "[M1-20d]" becomes "[reread in M1-20d, lead's call 6: kept, for gear and Techniques alike: `TechniqueChoiceTests.A_gear_charge_and_a_Technique_never_join_one_hit`; the owner's answer stays provisional, M1-20d notes, point 1]" |
| :2738 | "[M1-20d]" becomes "[reread in M1-20d, lead's call 7: nothing changes: `HewTests.The_charge_is_paid_before_the_roll_and_is_not_refunded`; M1-20d notes, point 2]" |
| :2740-2742 | the whole bracket becomes "[step 7: built in M1-20d, `CleaveChoiceTests`; the record damage and effects: M1-22, with a box, since no M1 attack record has any]" |
| :2746 | "[M1-20d]" becomes "[built in M1-20d: `KeepBackTests.Under_ifKills_Keep_Back_is_never_spent`, `IfKillsTests.A_charge_without_damage_is_never_taken`]" |
| :2748 | "[M1-20d]" becomes "[reread in M1-20d, lead's calls 6 and 7, above]" |
| :2817 | "20c: done; 20d to 20f]" becomes "20c, 20d: done; 20e and 20f]" |

  - The whole M1-20d bullet (:2849-2883) is replaced by:

```markdown
- M1-20d (built): a taken charge's damage joins the hit, a `weapon` part with the weapon's type
  (`HewTests`); Press has the normal size limit, read off `techniquePush`, and a check asks a Technique's
  push for the mark (`PressTests`, `VanguardCheckTests.A_Techniques_push_without_the_mark_fails`); the
  Vanguard is granted both (`TechniqueChoiceTests`); the off-turn policy `ifKills` (`IfKillsTests`); a
  Cleave's hit has its own step 7 (`CleaveChoiceTests`); replay and the preview (`TechniqueReplayTests`).
  The [README notes](README.md#m1-20d-notes-for-owners) have the detail.
```

  - The M1-20e bullet gains at its end: "Carried from M1-20d: the tests that the grant edits are those of M1-20d's plan, Task 3, and the scripts answer one more question per hit (`TechniqueKit.Landed`); a line that would do nothing is refused in `WeaponAttack.ChargeVoid`, on a Cleave's hit too, whose own step 7 exists since M1-20d; the text of Push's line is tied to its record as `TechniqueChoiceTests.The_lines_of_Hew_and_Press_state_their_records_figures` ties the others."
  - The M1-20f bullet (:2896) becomes: "- M1-20f: Momentum acts; its record, flag and text exist. Carried from M1-20d: a first hit that sets Momentum sets it inside `Resolution.LandWeapon` before `Skewered` and `Cleaved`, because the Cleave may stop at its own step 7 and `ContinueOnHit` then goes on without coming back to the first hit. The Cleave's hit may cash it in. It is tested with a save at the Cleave's question."
- [ ] **Step 2: `m1-vertical-slice.md`, the other steps.**
  - M1-21 (:3024-3025): "M1-20d reads it first." becomes "M1-20d (built) reads it for the size limit. Carried from M1-20d: Practised Hand's free effect is that hit's Technique (VG 6.4 rule 3), so it takes the one place that a paid charge would, on a Cleave's hit too." And to its boxes: "- [ ] Practised Hand's free effect takes the hit's one Technique place, so no paid charge joins it, on a Cleave's hit too (test; carried from M1-20d)."
  - M1-22, after the paragraph "Carried from M1-20c" (it ends "or changes the call and its test."): "Carried from M1-20d (from M1-16c-2 and M1-16e): does a Cleave's hit carry the damage, effects and push of the attack's own record? No M1 record of a weapon attack has any. The first are this step's monster attacks. Until then they stay with the first target (`Resolution.CleaveRecord`; pinned on a fixture record by `CleaveChoiceTests.The_records_own_parts_stay_with_the_primary`). This step decides, or moves the question by name to the first record that has them on a Cleave weapon." And to its boxes: "- [ ] What a weapon attack record adds to its Cleave's hit is decided and tested on a real record (carried from M1-20d)."
  - M1-23, a new top-level item after the item "Carried from M1-16d-2" (it ends at :3348, "and `Engine.Step`.") and before "- Carried from M1-16e-1:": "- Carried from M1-20d: a foe's off-turn policy may then be `ifKills` (`Resolution.CouldKill`, over `Damage.Bounds`), and the scorer also answers the question at a Cleave's own hit, where the frame's `Secondary` is the target. A Cleave that follows an opportunity attack or a Receive pays nothing on its own hit, whatever the policy (M1-16d-2 lead's call 26, kept by M1-20d call 12; `OffTurnOnHitTests.A_cleave_after_an_OA_pays_at_most_the_first_hits_charge`), while W 7.5 step 7 says that the policy applies. This step applies it there or records why not." And to its boxes: "- [ ] A foe on `ifKills` pays a charge only when it could kill, and the AI answers the step-7 question of a Cleave's own hit (test or golden scenario; carried from M1-20d)." and "- [ ] A Cleave's hit on another unit's turn follows the off-turn `onHit` policy, or the ruling that it does not is recorded in W 7.5 (test; carried from M1-20d)."
  - M1-25, before its "**Done when:**": "- Carried from M1-20d: the question at step 7 names the hit it is about. On a Cleave's hit that is the frame's `Secondary`, not `Locked[Index]`; the decision itself names only the hero. Hew's question shows the damage it adds, and Press's where the target would land and whether it collides; the preview of the attack shows neither, since it is the attack with every charge declined (`TechniqueReplayTests.The_preview_is_the_declined_attack`). Hew and Press come as two questions in a row; one panel with both is this step's to make. The policy screen offers `never`, `ifKills` and `always`, and says that `ifKills` spends a Technique when it could kill, not when it will. Under `ifKills` the "will spend charge X" line (carried from M1-16d-2) cannot say "will": it depends on the crit, which the preview does not know, so it says "may spend" or shows both cases. If the question shows exact figures for the hit with the charge, `AbilityUse.CheckPreviewable` must first hold for each weapon part list with each `onHit` damage list (`RulesContext.DerivedBoundMessage` covers the hit's own parts only); `Damage.Bounds` needs no such bound. The action bar leaves Hew and Press out: a command for either is refused `OnHitOnly`." In the line "the action bar for the 14 granted abilities (16 since M1-20b)" the bracket becomes "(16 since M1-20b; 18 grants since M1-20d, of which Hew and Press are no buttons)". And to its boxes: "- [ ] The step-7 question shows which target was hit, a Cleave's second one included, and what the charge would add (noted in the issue; carried from M1-20d)."
- [ ] **Step 3: `m2-full-run.md`.** M2-04, a new last item of its carries, before its "**Done when:**": "- Carried from M1-20d (from M1-20a-2): `content.VG33.TechniquePush` does not hold that a feature lists the option of a marked push, nor that the option spends `pool.techniques`. Since M1-20d a rule reads the mark (the size limit). This step's rank validators close it, or say why no record can reach it." M2-03, before its "**Done when:**": "Carried from M1-20d: a weapon property may grant an `onHit` charge that deals damage (`PropertiesKind.NeedGrant`), and no check measures how much: `content.VG132.HewCeiling` reads a class's records only. No M1 property grants one. The first that does brings the check, here or in an earlier step." And to its boxes: "- [ ] A gear charge's damage is held to a ceiling by a check, or no property grants a charge with damage (carried from M1-20d)."
- [ ] **Step 4: `docs/roadmap/README.md`, stale lines.**

| Line | Edit |
|---|---|
| :193 | "(for M1-20)" becomes "(M1-20d: a separate enum, `OnHitPolicy`)" |
| :1597 | after "takes no charge, on any turn." add " [Since M1-20d only off its own turn; on its own turn the hit asks: M1-20d call 12. Off-turn: M1-23.]" |
| :1685 | "`ifKills` goes to M1-20 with Hew" becomes "`ifKills` goes to M1-20 with Hew [built in M1-20d]" |
| :4530 | "[16 since M1-20b]" becomes "[16 since M1-20b; 18 grants since M1-20d, of which Hew and Press are no buttons]" |
| :4712 | "in play from M1-20d and 20e" becomes "in play: Press and Hew since M1-20d, the lines from M1-20e" |
| :4807 | "[Patch Up and Onslaught are held since M1-20b.]" becomes "[Patch Up and Onslaught are held since M1-20b, Press and Hew since M1-20d.]" |
| :4853 | "Its first reader is M1-20d." becomes "Its first reader is M1-20d (built)." |
| :4855 | "may not grant a charge that has any until M1-20d" becomes "may not grant a charge that has any until M1-20d (built: it may)" |
| :4857 | after "(`ClassLinkTests.A_held_Press_pushes_already_without_its_size_limit`)." add " [Gone in M1-20d: Press is granted and has its size limit, `PressTests`.]" |
| :4892 | after "[M1-20b kept it: both grants land in its Task 4]" add " [M1-20d kept it: Hew acts from its Task 1 and Press from its Task 2, and both are granted in its Task 3]" |
| :4917 | "the rules in play: M1-20d, 20e" becomes "the rules in play: M1-20d (built), 20e" |
| :4918 | "Press, Hew: M1-20d;" becomes "Press, Hew: M1-20d (built);" |
| :4941 | "To M1-20d: Press and Hew act, and" becomes "To M1-20d (built): Press and Hew act, and" |
| :4943 | "To M1-20b (built) and M1-20d:" becomes "To M1-20b (built) and M1-20d (built):" |
| :4946 | "To M1-20d: nothing ties" becomes "To M1-20d (built; the check came in M1-20a-2): nothing ties" |
| :4967 | "carried to M1-20d" becomes "carried to M1-20d, built: `PressTests.A_part_that_is_cut_keeps_its_mark`" |
| :4984 | "carried to M1-20d and 20e" becomes "carried to M1-20d, built, and 20e" |
| :5064 | "that a Technique's push has it is not." becomes "that a Technique's push has it is not. [Guarded since M1-20d]" |
| :5115 | "M1-20d decides." becomes "M1-20d decided: it fails." |
| :5142 | "its readers: M1-20d, M1-21" becomes "its readers: M1-20d (built), M1-21" |
| :5152 | "To M1-20d:" becomes "To M1-20d (built):" |
| :5154 | after "(the step lists them)" add " [the step's list went when M1-20d was built: M1-20d's plan, Task 3]" |
| :5331 | "Techniques, Momentum: M1-20d to 20f" becomes "Press, Hew: M1-20d (built); Empower, Momentum: M1-20e, 20f" |
| :5335 | "To M1-20d and M1-20e:" becomes "To M1-20d (built) and M1-20e:"; after "(the step lists them)" add " [the step's list went when M1-20d was built: M1-20d's plan, Task 3]" |
| :5670 | the whole line becomes "**Next step to start:** M1-20e, Empower of [M1-20](m1-vertical-slice.md#m1-20-vanguard-level-1-kit), once M1-20d is merged." |

  The CO 20.1, W 21.1, AR 17.1, AR 17.2 and V21 tables are not changed; tests read them by their `###` headings.
- [ ] **Step 5: The notes.** Insert this after the end of the M1-20c notes (:5516) and before `### AR 17.1 on the M1 data`. The text is final but for the places "(filled in by the lead)".

```markdown
### M1-20d notes for owners

M1-20d ([plan](../superpowers/plans/2026-12-25-m1-20d-press-and-hew.md)). PR: (filled in by the lead). It is the fifth of
seven PRs for M1-20.

**What was built.** The Vanguard holds Hew and Press. When its attack hits on its own turn in a fight, it is asked whether to
spend one of its two Techniques: Hew deals 1d4 more damage of the weapon's type, Press pushes the target 1 square. The two
come back with a short rest. Off its turn, on an opportunity attack or a Receive, it follows a standing policy, and that
policy has a new choice, `ifKills`. **Nothing changes on screen:** the demo has no class until M1-25. Rules version 40; the
save version stays 27, so older saves still load. No Done-when box is ticked.

**Told to the owner, decided by the lead under the standing delegation.** The points below, the plan calls and the carries
are the lead's decisions, and each can still be changed. Three rest on owner rulings, and there the lead decided only what
those left open. One charge a hit is M1-16b's owner answer 7, provisional until this reread, which keeps it. Paid before the
roll is M1-16e's promoted call Q5, which is binding; "never refunded" is the lead's. That `ifKills` asks whether the charge's
own damage "could" make the kill is M1-16e's owner answer 21; how that is measured is the lead's. The owner has not ruled on
the rest.
1. **One charge a hit, of any kind.** A weapon's own charge (Thunderous, say) and a Technique never join the same hit.
2. **The price is paid before the damage is rolled.** If the hit would have killed anyway, the Technique is gone.
3. **A Cleave's second hit asks again, on the hero's own turn.** Two hits in one attack may take both Techniques. A Cleave
   that follows an opportunity attack pays nothing on its second hit, even under `always`. The weapons spec would let the
   policy apply there; M1-23 takes that up.
4. **`ifKills` means "could kill", not "will kill".** It spends a Technique when the hit alone might leave the foe standing
   and the hit with Hew might not. So it can spend one and not kill. It never spends on Press, even
   where the push would collide and kill, nor on a hit that kills by itself.
5. **Press has the normal size limit:** nothing more than one size larger than the hero. It collides: a foe pushed into a
   wall or another unit takes 2, and so does the unit it hits. On a foe too large, or one immune to the damage, the charge
   is not offered, so no Technique is spent for nothing.
6. **With the starting kit, Press adds to the warhammer's own push:** 2 squares, and that push then collides, which the
   weapon's push alone does not (`PressTests.Press_joins_the_weapons_push_and_lets_it_collide`).
7. **A hero in an older save does not gain the two.** Its abilities are saved with it. A command log made under rules 39
   still loads, since a log carries the save version only. It then plays differently, or stops at the first hit that now asks.
   Comparing rules versions is M1-27's.

FYIs for the owner (no answer needed):
- Hew and Press are asked one after the other. One panel for both is M1-25's.
- The attack preview shows the attack with every charge declined.
- Foes pay no charges before the enemy AI (M1-23).
- Off its turn, under `always`, a hero takes Hew and never Press while Hew can be paid and the foe is not immune. Choosing
  between them comes with `ask` (M1-25).

Plan calls (the plan gives the reasons):
1. Hew's damage is one more part of the same hit, of the weapon's type.
2. A charge of damage alone is void only against full immunity.
3. The size limit is read off the Technique's mark; a gear push has none.
4. An `onHit` Technique's push without the mark fails a check.
5. Both are granted in one commit, after both act.
6. One charge a hit, gear or Technique (M1-16b owner answer 7, kept).
7. Paid before the roll (M1-16e Q5, binding), never refunded.
8. `always` takes Hew before Press.
9. `ifKills` compares the least and the most the hit can deal with the foe's HP.
10. `ifKills` never takes a charge that deals nothing.
11. The policy is its own enum; `ask` stays M1-25's.
12. A Cleave's hit has its own step 7, on the own turn, for abilities the hero holds; off-turn it pays nothing (M1-23).
13. No new saved field.
14. What an attack's own record adds to a Cleave: M1-22.
15. The preview shows no charge.
16. The texts keep their figures, and a test ties them to the records.

| Id | Built in M1-20d | Left |
|---|---|---|
| VG 6.4 | rules 1, 2 and 4; rule 5's `never`, `ifKills`, `always`; the 3-square sum with Press | rule 3 (free effects): M1-20f, M1-21; `ask`: M1-25; rule 5 on a Cleave's hit off-turn: M1-23; rule 7: no rule in play reads `hewUseCap`; it holds while the cap equals the pool (T3-M4 of M1-20a-1), and its reader comes with Fresh Reserves, M2-04 |
| VG 6.5 | Press, Hew at rank I | Empower: M1-20e; rank II: M2-04 |
| VG 3.3 D1 | the mark's first reader, and the converse check | Drive Through, Pivot: M1-21 |
| W 7.5 | step 7 and step 8 of a charge; step 7 of a Cleave | the record's own parts on a Cleave: M1-22 |

Carries, each also in its step: M1-20e (the tests its grant edits, `ChargeVoid`, the figure in Push's text); M1-20f (Momentum
is set before the Cleave); M1-21 (Practised Hand takes the hit's one place, with a box); M1-22 (the record's parts on a Cleave, with a
box); M1-23 (foes' `ifKills`, the scorer's answer at a Cleave's hit, the policy on a Cleave's hit off-turn, with two boxes); M1-25 (what the question shows, the policy screen, the
"will spend" line, with a box); M2-03 (a ceiling for a gear charge's damage, with a box); M2-04 (what the mark check leaves
open).

Test numbers that moved: Core.Tests 9,457 to 9,546; Analyzers.Tests 308, unchanged. Renamed or replaced:
`ClassLinkTests.A_held_Hew_or_Empower_does_nothing_yet` (now `A_held_Empower_does_nothing_yet`),
`A_held_Press_pushes_already_without_its_size_limit` (gone; `PressTests`), `A_started_Vanguard_cannot_use_a_Technique_yet`
(now `A_started_Vanguard_cannot_use_a_Technique_by_a_command`);
`ClassRecordTests.The_Vanguard_grants_its_two_abilities_every_universal_action_and_the_opportunity_attack` (now
`The_Vanguard_grants_its_four_abilities_every_universal_action_and_the_opportunity_attack`: 16 to 18);
`PropertyRecordTests.A_granted_charge_with_damage_parts_is_refused` (now `A_granted_charge_may_deal_damage_and_nothing_else`);
`CleaveTests.A_Cleave_hit_offers_no_step_7` (now `A_Cleave_hit_offers_its_own_step_7`);
`WeaponFrameTests.A_secondary_on_an_on_hit_frame_is_refused` (now `A_secondary_on_an_on_hit_frame_must_be_in_the_state`);
`OffTurnOnHitStateTests.A_foe_with_always_is_an_invalid_state` (now `A_foe_with_a_policy_other_than_never_is_an_invalid_state`);
and the version test, `RunConfigTests.Gen_version_is_one_and_rules_version_is_forty`.

Deferred minors, known before the build. The first three name no step, on purpose.
- `ifKills` reads bounds, not odds, and on a target weak to the damage some totals between the bounds never occur. It may, in
  rare cases, pay for a charge that no roll makes matter.
- A load does not check that a Cleave's question follows a Cleave: it holds no rules. The answer does, by the turn's
  `verb.cleave` key. A save edited after a real Cleave can still name another foe in reach, or other Exploit dice, as it could
  at a Cleave's reaction question.
- No created hero cleaves with Exploit in M1, so that the first hit's Exploit closes after the Cleave's answer is tested on a
  party unit with a monster's profile (`CleaveTests.A_Cleaves_step_7_keeps_the_primarys_Exploit`).
- The mark check does not hold that a feature lists the option, nor that the option spends `pool.techniques` (from M1-20a-2): M2-04.

Deferred minors of the task reviews: (filled in by the lead).

Final review: (filled in by the lead).

Refs #23. The issue stays open until M1-20f. Next step after merge: M1-20e (Empower).
```

- [ ] **Step 6: The specs.** Each is an "As built" note; no rule changes.
  - VG 6.4, at the end of rule 2: " **As built in M1-20d:** a weapon's `onHit` charge takes the same one place (weapons 7.5 step 7)."
  - VG 6.4, at the end of rule 5: " **As built in M1-20d:** `never`, `ifKills` and `always` (`OnHitPolicy`); `ask` is M1-25's. `ifKills` takes the first payable charge whose own damage could make the kill: the hit's least damage leaves the target standing and its greatest with the charge does not (`Damage.Bounds`). A Cleave's hit off the user's own turn takes no charge, whatever the policy (carried to M1-23)."
  - VG 6.5, directly after its table of the options: "**As built in M1-20d:** Press and Hew at rank I. Hew is a damage part of the weapon's type, rolled with the hit. Press reads the `techniquePush` mark for the size limit. A charge that could do nothing is not offered. A Cleave's own hit may take one too."
  - VG 13.1 (:2355): "Its first reader is Press's normal size limit (6.5, M1-20d)." becomes "Its first reader is Press's normal size limit (6.5, built in M1-20d)."
  - W 7.5, at the end of step 7, after "**(agreed 2026-12-09, M1-16b ruling 4)**.": " **As built in M1-16b, kept at the M1-20d reread:** at most one `onHit` ability is taken per hit, a Technique or a charge property (M1-16b owner answer 7), so the sum of 7.2 rule 4 never holds a part of each from one hit. **As built in M1-20d:** the policies are `never`, `ifKills` and `always`; `ask` is M1-25's; a Cleave's own hit off the attacker's turn takes no charge (carried to M1-23)."
  - W 7.6, at the end of the bullet "**Cleave's second target**" (:992-995): " **As built in M1-20d:** its hit has its own step 7 on the attacker's own turn, for the `onHit` abilities the attacker holds; a charge that the weapon grants never acts on it. Off the attacker's own turn it takes none, whatever the policy (carried to M1-23)."
- [ ] **Step 7: The vocabulary.** In `docs/effects-vocabulary.md`:
  - :385, the row of the ability costs: "a party unit's standing policy (`never`, the default, or `always`; `SetOnHitPolicyCommand`)" becomes "a party unit's standing policy (`never`, the default, `always` or, since M1-20d, `ifKills`; `SetOnHitPolicyCommand`)"; "(party users only; at most one per hit)" becomes "(party users only; at most one per hit; a Cleave's hit asks its own since M1-20d)"; "`ifKills` and `ask` in M1-16e (M1-16b ruling 4; M1-16d owner answer 13)" becomes "`ifKills` in M1-20d, `ask` in M1-25 (M1-16b ruling 4; M1-16d owner answer 13; M1-16e owner answer 21)".
  - :408: "M1-20c (built)" stays; "M1-20b (Patch Up and Onslaught, built) to 20f" becomes "M1-20b (Patch Up and Onslaught, built), M1-20d (Press and Hew, built) to 20f".
- [ ] **Step 8: Look for stale lines.**

```bash
grep -rnE "20d" docs/roadmap docs/superpowers/specs content/README.md docs/effects-vocabulary.md src
grep -rnE "Hew_or_Empower_does_nothing|pushes_already_without_its_size_limit|cannot_use_a_Technique_yet|damage_parts_is_refused|offers_no_step_7|on_an_on_hit_frame_is_refused|rules_version_is_thirty_nine|foe_with_always_is_an_invalid|Vanguard_grants_its_two_abilities" src tests docs/roadmap docs/superpowers/specs
```

  Every hit of the first says that something is built, or is history, such as the closing line of the M1-20c notes. The second finds only lines of notes that record a rename or a removal (M1-20b's at :5291, :5293 and :5299, M1-20c's at :5484, the bracketed :4857, and this step's own list; the numbers are those of `7fc07d5`), and nothing under `src` or `tests`.
- [ ] **Step 9: Run the verification set.** Expected Core.Tests: **9,546**, unchanged.
- [ ] **Step 10: Commit.**

```bash
git add docs/roadmap/m1-vertical-slice.md docs/roadmap/README.md docs/roadmap/m2-full-run.md docs/effects-vocabulary.md docs/superpowers/specs/2026-11-18-vanguard-class-design.md docs/superpowers/specs/2026-11-17-weapons-design.md
# and, if the lead has not committed it: git add docs/superpowers/plans/2026-12-25-m1-20d-press-and-hew.md
git status --short   # every line left is under dungeon-ttrpg/addons/godot_ai
git commit -m "M1-20d: close-out docs" -m "Co-Authored-By: <the implementer's own model> <noreply@anthropic.com>"
```

The lead fills in the marked places and opens the PR with the "told to the owner" list. The PR says "Refs #23" and does not say that older saves or logs are refused: they load. No box of issue #23 is ticked.
