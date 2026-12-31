# M1-21d Drive Through Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** once per round, a hero with the talent Drive Through whose hit pushes with Press, or with Empower on Push, may also Shove the target before the push, for Prone or for one square more.

**Architecture:** the talent asks in Pivot's place, with Pivot's decision (`OnHitTalent`) and Pivot's frame fields. A new `FreeShove` reads the talent's record, works out which Shoves would act, and makes the Shove between steps 9 and 10 of the landing. The square it adds is one more forced part in `WeaponAttack.StepTenOf`. `Allowances.Spend` pays the talent's turn allowance. `Resolution.TalentAsks` tells the two talents apart, for the question and for its answer. Off the hero's turn `Struck` takes the square by itself.

**Tech Stack:** C# 12 / .NET 8 (`src/Core`), xUnit (`tests/Core.Tests`), one content field (`content/classes/talents.json`). No Godot file changes.

**Base:** branch `m1-21d-drive-through`, HEAD `879ecc3` (`origin/main`). Rules 44 → **45** (Task 4). Save stays **31**, `GenVersion` stays 1. Core.Tests 10,160 → **10,246**; Analyzers.Tests 308, unchanged.

**Prototype:** all of it was built in a scratch clone of `879ecc3`, one commit a task, and the whole verification set was run on each. The test code and the document edits below are copied from those commits by script, and were applied again to a fresh checkout and compared byte for byte. Every mutation in the tables was run on the full suite of its task's commit.

**Spec** (under `docs/superpowers/specs/` unless said otherwise):

| Short | File | Sections |
|---|---|---|
| VG | `2026-11-18-vanguard-class-design.md` | 6.4 rules 5 and 6, 6.5, 7.6, 7.9, 7.12, 7.13, 12.1, 13.1, 13.2 |
| W | `2026-11-17-weapons-design.md` | 7.1, 7.2, 7.5 steps 7 to 11 |
| CL | `2026-11-17-classes-concepts-design.md` | 3.4, 7.3, 7.4, 8.3 |
| AR | `2026-11-17-armour-design.md` | 14.4 (Low Stance, Sure-Footed, Unbowed) |
| RM | `docs/roadmap/m1-vertical-slice.md` | M1-21 |

## Global Constraints

- **Analyzers DUN001-DUN012 and warnings are errors** in `src/Core`: no `float`/`double`/`decimal`, no `System.Random`, no `Dictionary` or `HashSet`, no `GetHashCode`, no signed `/`, ordinal string compares only, no `#pragma`. Every public member has an XML doc comment.
- **No talent, option or pool id in `src/Core`** for this feature: the records say it all. The universal Shove's id is there already (`Armour.ShoveId`).
- **Nothing changes for a hero without Drive Through.** Every older test keeps its expected values, but for the edits listed in the tasks. If another one fails, stop and report.
- **A task that changes what a type or method does also corrects its XML summary and comments,** in the same commit. The steps name the ones that go stale, by the line before the task.
- **Practised Hand (M1-21e) is not built here.** `ChargePayer` gets no third value, and the flag `free` of the landing stays.
- **Diffs** have no context lines: each hunk gives the old lines, then the new. `===` names the file. Line numbers are those of the file before the task. A hunk `-N,0` has no old lines: its text goes directly after line N. A hunk `+N,0` only removes. Apply the hunks of a file from the last to the first.
- **Generated files are never edited by hand.** Never run a generator while tests run in the same tree.
- **Never touch `dungeon-ttrpg/`,** above all `dungeon-ttrpg/addons/godot_ai`, which holds the user's uncommitted changes. Stage explicit paths only; never `git add -A`, `git add .` or `git commit -a`; never stash or restore. Never run `dotnet build-server shutdown`.
- British spelling, LF line endings. No text may say that the owner approved a point of this plan: write "decided by the lead under the owner's standing delegation".
- Every commit command below also takes a second `-m "Co-Authored-By: <your own model> <noreply@anthropic.com>"`.

### The verification set

Every task ends with this, from the repository root.

```bash
dotnet run --project src/Sim -- content-hashes      # the line below, in every task
dotnet run --project src/Sim -- stream-handles      # "Wrote StreamHandles.g.cs from 42 stream rows."
dotnet build Dungeon.sln                            # 0 Warning(s), 0 Error(s)
dotnet test tests/Core.Tests --no-build             # Failed: 0, Passed: <the task's count>
dotnet test tests/Analyzers.Tests --no-build        # Failed: 0, Passed: 308
grep -rnE "IsWalkable|CheckStep|\.Step\(" dungeon-ttrpg/scripts   # no output, exit code 1
dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental   # 0 Warning(s), 0 Error(s)
dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj             # must FAIL with "error DUN001"
```

`Wrote ContentHashes.g.cs: manifest c58d84c42857b9d5ba735bcf1a88d7dc, display 5af657b9dd188146ec9fb7be77247aa4, genContent 364abe5305fcbf52c72a12bcc52ca201.` Task 1 moves the manifest there from `ddecc21ab51208cd9ba332f0a2f672de`; no later task moves a hash. After the commit, run the two generators again, then `git diff --exit-code -- . ':!dungeon-ttrpg/addons/godot_ai'`: exit code 0. After Task 7 also `dotnet run --project src/Sim -- name-list`: "Wrote 2897 entries and 344 retired names to content/naming.", with no diff.

| After task | 1 | 2 | 3 | 4 | 5 | 6 | 7 |
|---|---|---|---|---|---|---|---|
| Core.Tests | 10,162 | 10,166 | 10,168 | 10,226 | 10,236 | 10,246 | 10,246 |

A **mutation check** makes one change to the code, sees tests fail, and undoes it. The counts are of failing test cases in the full suite; the named test must be among them. If your code reads differently from the quote, make the change that has the same effect and write down what you changed. A mutation that fails no test is reported, not dropped.

## Review Focus

| # | Failure | Test | Task |
|---|---|---|---|
| 1 | The allowance is spent where no Shove is made (declined, not asked, target dead), or not where one is, or comes back too early or never | `DriveThroughTests.Press_is_paid_and_then_asks_about_the_Shove`, `With_no_Shove_to_make_the_push_lands_unasked`, `A_killing_hit_makes_no_Shove`, `The_Shove_comes_once_a_round`, `The_openers_strike_asks_and_spends_the_first_turns_allowance`; `DriveThroughCleaveTests.The_two_hits_share_the_allowance`; `DriveThroughOffTurnTests.The_allowance_is_one_for_both`, `A_reaction_before_the_openers_first_turn_is_not_charged_to_it` | 4, 5 |
| 2 | One target is put to the ground twice in a round, by the Shove and by Topple, in either order | `DriveThroughTests.The_Prone_shares_Topples_count`, `Prone_is_offered_where_it_would_land`; `DriveThroughCleaveTests.The_count_is_the_second_targets` | 4 |
| 3 | A reaction knocks its target Prone | `DriveThroughOffTurnTests.No_reaction_fells_anybody`, `DriveThroughReplayTests.Every_question_and_every_Shove_follows_the_rule` | 5, 6 |
| 4 | The Shove comes after the push, when the target is out of its reach (VG, defect D9), or on a target the damage has removed | `DriveThroughTests.A_won_Shove_for_Prone_fells_the_target_before_the_push`, `A_won_Shove_for_distance_adds_a_square`, `A_killing_hit_makes_no_Shove`; `DriveThroughCleaveTests.A_Cleave_that_kills_makes_no_Shove` | 4 |
| 5 | The extra square takes the place of nothing, goes past 3 squares, or does not make a verb's push collide | `StepTenTests.The_extra_square_comes_before_the_verb_parts`, `The_extra_square_collides_and_is_not_the_part_cut`, `DriveThroughTests.The_parts_sum_to_three_squares`, `An_Empowered_push_collides_with_the_extra_square` | 3, 4 |
| 6 | A question offers what does nothing, or tells the player nothing is left when something is | `DriveThroughTests.Prone_is_offered_where_it_would_land`, `One_square_more_is_offered_where_it_acts`, `The_Shove_has_its_own_reach_and_size` | 4 |
| 7 | Pivot's question is answered as Drive Through's, or the other way round | `DriveThroughTests.A_forged_question_throws_at_the_answer`, `PivotTests`, whose one row about Drive Through moves to `DriveThroughTests` | 4 |
| 8 | A hero without the talent is asked, or plays differently | `DriveThroughTests.Nothing_else_asks`, `An_allys_talent_is_not_the_heros`, `Declined_the_hit_is_the_one_without_the_talent`, `DriveThroughReplayTests.The_preview_is_the_same_with_Drive_Through`; `GrimResolveReplayTests.A_fight_without_Patch_Up_is_the_same_with_any_picks` | 4, 6 |
| 9 | A save at the question pays again, forgets the Exploit or the free Press, or goes on differently | `DriveThroughTests.A_save_at_the_question_goes_on_the_same`, `The_attack_is_the_same_after_the_question`, `DriveThroughCleaveTests.The_question_keeps_the_attack_through_a_save`, `DriveThroughReplayTests.A_fight_with_Drive_Through_replays_and_survives_a_save_at_every_command` | 4, 6 |
| 10 | Prone and Bar the Way together lock a foe | `CompositeLockoutTests.Prone_by_Drive_Through_in_the_zone_and_stopped_it_can_stand`, `Prone_by_Drive_Through_on_open_floor_lies_outside_the_zone` | 6 |

## Plan calls

Every call is **decided by the lead under the owner's standing delegation**. The owner has ruled on none of them, and each can still be changed.

1. **The question is Pivot's decision with other options.** `OnHitTalent`, on the frame's `Candidate`, `Taken` and `Payer`: 0 no Shove, 1 for Prone, 2 for one square more. A load already accepts any talent the hero holds with ascending options from 0, so **no saved shape changes and the save stays 31**. *If wrong:* a decision kind and the save's number.
2. **Rules 45.** The same command on a state that build 44 loads now asks a question and may Shove. A save or log of build 44 still loads, since a load compares the save version alone. That no run reaches it before M1-21f changes nothing (M1-21b, call 1). *If wrong:* one number and one test.
3. **The outcome is chosen before the roll.** VG 7.6 says "on a success, choose". The universal Shove, whose contest this is, has two abilities chosen beforehand; a choice after the roll would suspend each such hit a third time, with a roll already made in the frame. The player gives up a little: after a won roll it cannot change its mind. The owner is told. *If wrong:* a third question, and a frame that holds the roll.
4. **It is asked right after the charge is paid, before step 8,** as Pivot is. So the player does not know the damage. *If wrong:* the frame would have to hold a half-landed hit.
5. **The allowance is spent when the Shove is made,** in step 10, not when it is chosen. A target that falls to the damage costs the Technique and leaves the allowance (`A_killing_hit_makes_no_Shove`). A Shove that is lost spends it: it was made. *If wrong:* `Allowances.Spend` moves to `ContinueOnTalent`.
6. **The order of the landing** is: damage, the hit's own Topple (step 9), the allowance, the Shove's d20, Prone, the push, then the rest of the hit. The Shove's roll is the only new draw, and only where one is made; a hit with no Shove draws what it drew before (`Declined_the_hit_is_the_one_without_the_talent`).
7. **The target must be in the universal Shove's range, 1 square, and within its size limit,** both read from `act.shove`'s record. VG 7.6 names the size and "D9", the defect that a pushed target is out of Shove reach; its talent text already says "if your Shove can reach it" (M1-21a). A pike that hits at 2 squares, or a thrown axe, pushes without it. *If wrong:* one condition.
8. **Empower on Receive never opens it.** VG 7.13 counts every Empower push part, and the design notes of M1-21 plan for Receive's. But a Receive in M1 always meets its target 2 squares away or farther: no legal step enters distance 1 from outside a pike's zone (W 8), with Short Grip or without. With call 7 that part could never act, so `FreeShove.Pushes` leaves it out, a test holds that Receive's line opens no Shove, and M2-04 has the carry. *If wrong:* one more case beside Push's.
9. **What opens it is a push part that keeps a square** of the 3: one marked `techniquePush` (Press), or Push's while `AttackPlan.Empowered` is Push's. A part counts also when the way is blocked at once: the hit's move includes it, and the target can still fall. A charge without the mark, which every weapon's own `onHit` charge is, does not open it. So `Taken` is always an ability the hero holds, which the load asks for.
10. **Prone is listed where it would land:** on the hero's own turn (VG 6.4 rule 5), if the condition pipeline would not refuse it (it does on a target that is Prone), if Topple's count is unspent and the talent shares it, and if this hit has no Topple of its own to come. That Topple is rolled before the Shove and spends the count, so the player would choose Prone for nothing. With `declineVerb` it is not to come, and Prone is listed. *If wrong:* one condition each in `Options`.
11. **Unbowed is no bar to Prone.** The armour stops one Prone and spends its charge, as for Empower on Topple; hiding the option would tell the player what the foe wears. *If wrong:* one pattern.
12. **One square more is listed where it changes the path or makes the move collide,** and never against Low Stance, which "a Shove never pushes" (AR 14.4). So not with Heavy Push and Press, which make 3 already, and not behind a unit that Press collides with already. *If wrong:* one condition.
13. **With neither listed the hit asks nothing.** The option 0 is always there otherwise.
14. **Topple's count is spent by a won Shove for Prone alone.** The rule limits what knocks a target Prone; a lost Shove did not, and it cannot be tried again that round by this talent. A Topple keeps spending it by its save, won or lost. *If wrong:* the mark moves above the roll.
15. **The extra square is a push of 1, not verb-sourced, after every other such part and before every verb's.** VG 6.4 rule 6 names it so. What the cut to 3 takes first is then the weapon's push, and the move collides even when all its other parts are a verb's. It is not one of the charge's parts, so it cannot make Press "contribute".
16. **It works on a Cleave's hit too,** against the unit the Cleave hit, from the one allowance: a Shove on the first hit leaves none for the second.
17. **Press for Momentum opens it as well.** The Shove is no free effect in the sense of VG 6.4 rule 3: it neither stands for a Technique nor gives Momentum.
18. **The strike that opens a fight asks, and may fell its target before round 1:** it counts as the hero's own turn. The allowance joins the opener's charge, so the hero's first turn does not give it back (`Resolution.ChargeOpener`, now `internal`). The owner is told.
19. **Off the hero's turn the square is automatic, where it acts.** VG 6.4 rule 5 leaves one choice there, no command can suspend a reaction before M1-25, and the unit's policy has already said to push. VG 7.12 has no default for it. *If wrong:* `FreeShove.OffTurn` returns null.
20. **The Shove is not the universal ability used:** it raises `SkillContested`, no `AbilityResolved` and no cost. Armour that acts on Shoves (Sure-Footed) counts, since the contest is made by the same `Resolution.SkillSetup`.
21. **`TurnAllowanceSpent(unit, pool)` is a new event,** raised before what it pays for; M1-21e uses it too. It fires no trigger.
22. **The loader refuses `shove.free` without a pool, and `sharesToppleCount` without `shove.free`.** Without a pool nothing would limit the Shove to once per round. The effect is found by the kind alone, whatever the `trigger`.
23. **A hero with Pivot and Drive Through would be asked by Pivot alone.** M1's ladder gives one talent; M2-04 has the carry.
24. **The preview is unchanged,** as with Pivot (M1-21c, call 15): it shows an attack with every charge declined. `DecisionPanel` shows "Option n" until M1-25. `HewCeiling` is unchanged too: it has measured the record since M1-21a.
25. **The answer works the options out again,** as Pivot's does, and throws `InvalidOperationException` when the saved ones differ (M2-23).

---

### Task 1: `sharesToppleCount` on a talent

**Files:**
- Modify: `content/classes/talents.json`, `content/README.md`, `src/Core/Classes/ClassEffectKinds.cs`, `src/Core/Classes/TalentDefinition.cs`; generated: `src/Core/Content/ContentHashes.g.cs`
- Test: `tests/Core.Tests/TalentRecordTests.cs`

**Interfaces:**
- Produces: `TalentDefinition(…, ImmutableArray<string> Ends, bool SharesToppleCount)`; `ClassEffectKinds.ShoveFree` (`"shove.free"`).
- Consumes: `VerbDefinition.SharesToppleCount` as the model.

- [ ] **Step 1: Write the failing tests**

```diff
=== tests/Core.Tests/TalentRecordTests.cs
@@ -79 +79,2 @@
-    [InlineData(Drive, Drive + ", \"sharesToppleCount\": true", "talents[0].sharesToppleCount", "")] // M1-21d, with its reader
+    [InlineData(Grim, Grim + ", \"sharesToppleCount\": true", "talents[1].sharesToppleCount", "only a talent that names shove.free may leave a target Prone")]
+    [InlineData(Drive, "\"subject\": \"hitTarget\", \"trigger\": \"onHit\"", "talents[0].pool", "a talent that names shove.free spends a turn allowance on it")]
@@ -112,0 +114,13 @@
+    /// <summary>Drive Through's Prone shares Topple's count (VG 7.6, 6.4 rule 6; M1-21d); no other talent's record has the mark, and false is the default.</summary>
+    [Fact]
+    public void Drive_Through_alone_shares_Topples_count()
+    {
+        Assert.Equal(
+            ["talent.vanguard.drive_through"], ItemFixtures.Repository().All<TalentDefinition>().Where(t => t.SharesToppleCount).Select(t => t.Id));
+        const string Marked = "\"pool\": \"pool.drive_through\", \"sharesToppleCount\": true";
+        foreach (string without in new[] { "\"pool\": \"pool.drive_through\"", "\"pool\": \"pool.drive_through\", \"sharesToppleCount\": false" })
+        {
+            Assert.False(ItemFixtures.RepositoryWith(Swap(File, Marked, without)).Find<TalentDefinition>("talent.vanguard.drive_through")!.SharesToppleCount);
+        }
+    }
+
@@ -131 +145 @@
-        var talent = new TalentDefinition(File, "talent.a", Wave.M1, ["stand.free"], EffectSubject.Self, EffectTrigger.OnHit, "option.a", "pool.a", ["cond.a"]);
+        var talent = new TalentDefinition(File, "talent.a", Wave.M1, ["stand.free"], EffectSubject.Self, EffectTrigger.OnHit, "option.a", "pool.a", ["cond.a"], SharesToppleCount: false);
@@ -136,0 +151 @@
+            talent with { SharesToppleCount = true },
```

- [ ] **Step 2: Run them.** The build fails: `TalentDefinition` has no `SharesToppleCount`.

- [ ] **Step 3: The record.**

```diff
=== content/classes/talents.json
@@ -3 +3 @@
-   "pool": "pool.drive_through"},
+   "pool": "pool.drive_through", "sharesToppleCount": true},
```

  In the row of `content/README.md` on `classes/talents.json` (l.17), four replacements; each old text occurs once in the file.

`content/README.md`:

```diff
-modifies?, pool?, ends?}`. `modifies` is the feature
+modifies?, pool?, ends?, sharesToppleCount?}`. `modifies` is the feature
```

```diff
-and an empty list counts as none. Refused at `$.talents[i].<k
+and an empty list counts as none. `sharesToppleCount` (M1-21d) says that the Prone of the free Shove counts with Topple's, once per round per target (VG 6.4 rule 6); it stands beside the kind `shove.free` and only there. Refused at `$.talents[i].<k
```

```diff
-repeats or names no record of `conditions/conditions.json`; a talent without its string
+repeats or names no record of `conditions/conditions.json`; `shove.free` without a `pool`; `sharesToppleCount: true` without `shove.free`; a talent without its string
```

```diff
-`requires` and `sharesToppleCount` among them. The record names
+`requires` among them. The record names
```

  `TalentDefinition` gets the parameter, last; the canonical form becomes `BeginRecord(9)` with `w.Bool(8, SharesToppleCount)`; the DTO gets `[JsonPropertyName("sharesToppleCount")] public bool? SharesToppleCount`, and null reads as false. In `ReadTalent`, directly after the line that reads `pool` (l.196) and before the check of `ends`; the `return` (l.205) passes `sharesToppleCount` last:

```csharp
        bool shoves = kinds.Contains(ClassEffectKinds.ShoveFree);
        if (shoves && pool is null)
        {
            throw Fail(Member(at, "pool"), "a talent that names shove.free spends a turn allowance on it (VG 7.6).");
        }

        bool sharesToppleCount = t.SharesToppleCount ?? false;
        if (sharesToppleCount && !shoves)
        {
            throw Fail(
                Member(at, "sharesToppleCount"), "only a talent that names shove.free may leave a target Prone (VG 6.4 rule 6).");
        }
```

  `ClassEffectKinds.ShoveFree` takes the place of the literal in `Allowed` (l.100). Summaries: the record's parameters (l.18), the optional keys (l.51) and the refusals (after l.60) of `TalentDefinition.cs`.

- [ ] **Step 4: Mutations**

| Break | Test that fails | Failing |
|---|---|---|
| the canonical form leaves the flag out | `TalentRecordTests.Every_field_of_a_talent_record_is_in_the_canonical_bytes` | 3 |
| shove.free is accepted without a pool | `TalentRecordTests.Refusals` | 1 |
| the flag is accepted on a talent without shove.free | `TalentRecordTests.Refusals` | 1 |
| the flag is read as false | `TalentRecordTests.Drive_Through_alone_shares_Topples_count` | 4 |

- [ ] **Step 5: Run the verification set.** Expected Core.Tests: **10,162**. The manifest hash is new here.

- [ ] **Step 6: Commit**

```bash
git add content/README.md content/classes/talents.json src/Core/Classes/ClassEffectKinds.cs src/Core/Classes/TalentDefinition.cs src/Core/Content/ContentHashes.g.cs tests/Core.Tests/TalentRecordTests.cs
git commit -m "M1-21d: Drive Through's Prone shares Topple's count, by record"
```

---

### Task 2: A turn allowance is spent

**Files:**
- Create: `src/Core/Abilities/Allowances.cs`, `tests/Core.Tests/AllowanceTests.cs`
- Modify: `src/Core/Engine/Events.cs`, `src/Core/Abilities/Resolution.cs` (`ChargeOpener`)
- Test: `tests/Core.Tests/EventCoverageTests.cs`

**Interfaces:**
- Produces: `internal static GameState Allowances.Spend(RulesContext rules, GameState s, UnitId unit, string poolId, ImmutableArray<GameEvent>.Builder events)`; `public sealed record TurnAllowanceSpent(UnitId Unit, string PoolId) : GameEvent`; `Resolution.ChargeOpener` is `internal`.
- Consumes: `Pools.Spend`, `PoolSpend`, `Unit.Opener`.

- [ ] **Step 1: Write the failing tests**

`tests/Core.Tests/AllowanceTests.cs`:

```csharp
using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Xunit;
using static Dungeon.Core.Tests.TechniqueKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The turn allowances (M1-21d Task 2; VG 7.9): one is spent through <see cref="Allowances.Spend"/>, told by
/// <see cref="TurnAllowanceSpent"/>, and back at its owner's turn start. The hero is a level-2 Vanguard with Drive Through.
/// </summary>
public class AllowanceTests
{
    private const string Drive = "talent.vanguard.drive_through";
    private const string DrivePool = "pool.drive_through";

    private static GameState Fight() => Scene(7, PivotKit.Hero(Drive, Press));

    private static (GameState Next, GameEvent[] Told) Spend(GameState s)
    {
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        var next = Allowances.Spend(R, s, H, DrivePool, events);
        return (next, [.. events]);
    }

    private static GameState EndTurn(GameState s, UnitId unit)
    {
        var r = Engine.Apply(s, new EndTurnCommand(unit), R);
        Assert.True(r.Ok, r.Error.ToString());
        return r.State;
    }

    [Fact]
    public void An_allowance_is_spent_once_and_told()
    {
        var s = Fight();
        Assert.Equal(1, Pools.Current(R, s, H, DrivePool));

        var (next, told) = Spend(s);

        Assert.Equal([new TurnAllowanceSpent(H, DrivePool)], told);
        Assert.Equal((0, 2), (Pools.Current(R, next, H, DrivePool), Left(next)));
        Assert.Contains("nothing left of the allowance \"pool.drive_through\"", Assert.Throws<InvalidOperationException>(() => Spend(next)).Message, StringComparison.Ordinal);
    }

    /// <summary>The spend is in the save, so no reload gives it back.</summary>
    [Fact]
    public void A_spent_allowance_stays_spent_through_a_save()
    {
        var loaded = Snapshot.Load(Snapshot.Save(Spend(Fight()).Next));
        Assert.Equal(0, Pools.Current(R, loaded, H, DrivePool));
    }

    /// <summary>Only the owner's turn start gives it back: spent on the foe's turn it is there again on the owner's.</summary>
    [Fact]
    public void The_owners_turn_start_gives_it_back()
    {
        var spent = EndTurn(Spend(Fight()).Next, H);
        Assert.Equal(0, Pools.Current(R, spent, H, DrivePool));
        Assert.Equal(1, Pools.Current(R, EndTurn(spent, F), H, DrivePool));

        var offTurn = Spend(EndTurn(Fight(), H)).Next;
        Assert.Equal(1, Pools.Current(R, EndTurn(offTurn, F), H, DrivePool));
    }

    /// <summary>
    /// A spend on the strike that opens a fight is charged to the striker's first turn, whose start does not give it back; the turn
    /// after does.
    /// </summary>
    [Fact]
    public void An_openers_spend_counts_for_its_first_turn()
    {
        static GameState Quiet(ulong seed) => Scene(seed, PivotKit.Hero(Drive, Press)) with { Combat = null };
        var asked = Attack(Quiet(WeaponFixtures.SeedWhere(Quiet, Attack, WeaponFixtures.PlainHit))).State;
        Assert.True(asked.Combat!.BeforeRound1);

        var spent = Spend(asked).Next;
        Assert.Equal([new PoolSpend(DrivePool, 1)], spent.FindUnit(H)!.Opener!.TurnPools.ToArray());

        var s = MomentumKit.Answer(R, spent, Resolution.Decline).State;
        while (!s.Combat!.HoldsTurn(H))
        {
            s = EndTurn(s, s.Combat.CurrentUnit);
        }

        Assert.Equal((1, 0L), (s.Combat.Round, Pools.Current(R, s, H, DrivePool)));
        s = EndTurn(s, H);
        while (!s.Combat!.HoldsTurn(H))
        {
            s = EndTurn(s, s.Combat.CurrentUnit);
        }

        Assert.Equal(1, Pools.Current(R, s, H, DrivePool));
    }
}
```

```diff
=== tests/Core.Tests/EventCoverageTests.cs
@@ -33,0 +34 @@
+        typeof(TurnAllowanceSpent),
```

- [ ] **Step 2: Run them.** The build fails: `Allowances` and `TurnAllowanceSpent` do not exist.

- [ ] **Step 3: Spend, tell, charge.** The event stands after `MomentumCashedIn` (l.210) in `Events.cs`.

```csharp
    internal static GameState Spend(
        RulesContext rules, GameState s, UnitId unit, string poolId, ImmutableArray<GameEvent>.Builder events)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(events);
        var (ok, next) = Pools.Spend(rules, s, unit, poolId, 1);
        if (!ok)
        {
            throw new InvalidOperationException($"Unit {unit.Value} has nothing left of the allowance \"{poolId}\".");
        }

        events.Add(new TurnAllowanceSpent(unit, poolId));
        return Resolution.ChargeOpener(rules, next, unit, [new PoolSpend(poolId, 1)]);
    }
```

  `ChargeOpener` (l.545) becomes `internal`, and its comment (l.543-544) says that an allowance spent at the landing joins the charge as well, and adds: "A spend off the own turn once round 1 has begun joins nothing, though the mark is still there."

- [ ] **Step 4: Mutations**

| Break | Test that fails | Failing |
|---|---|---|
| the spend is not told | `AllowanceTests.An_allowance_is_spent_once_and_told` | 1 |
| the opener is not charged | `AllowanceTests.An_openers_spend_counts_for_its_first_turn` | 1 |
| an empty allowance does not throw | `AllowanceTests.An_allowance_is_spent_once_and_told` | 1 |

- [ ] **Step 5: Run the verification set.** Expected Core.Tests: **10,166**.

- [ ] **Step 6: Commit**

```bash
git add src/Core/Abilities/Allowances.cs src/Core/Abilities/Resolution.cs src/Core/Engine/Events.cs tests/Core.Tests/AllowanceTests.cs tests/Core.Tests/EventCoverageTests.cs
git commit -m "M1-21d: a turn allowance is spent, told and charged to an opener"
```

---

### Task 3: One square more, as a part of step 10

**Files:**
- Modify: `src/Core/Abilities/WeaponAttack.cs` (`StepTenOf`)
- Test: `tests/Core.Tests/StepTenTests.cs`

**Interfaces:**
- Produces: `WeaponAttack.StepTenOf(…, AbilityDefinition? charge = null, TechniqueMove? move = null, bool farther = false)`.
- Consumes: `ForcedPart(ForcedKind Kind, int Squares, bool VerbSourced, bool TechniquePush = false)`.

- [ ] **Step 1: Write the failing tests**

```diff
=== tests/Core.Tests/StepTenTests.cs
@@ -100,0 +101,51 @@
+    /// <summary>
+    /// M1-21d: the square a free Shove adds comes after the last part that is no verb's and before every verb part, with a charge's
+    /// parts and without, and the two indices still name Push's part and the charge's own.
+    /// </summary>
+    [Fact]
+    public void The_extra_square_comes_before_the_verb_parts()
+    {
+        var one = new ForcedPart(ForcedKind.Push, 1, false);
+        var (s, attack, record) = (Scene(), R.Ability(Attack), R.Ability(PushTwoId));
+
+        // No charge's part, as with Empower: the attack's own parts, then the weapon's Push.
+        var bare = WeaponAttack.StepTenOf(R, s, H, F, attack, PlanOf(s, attack), farther: true);
+        Assert.Equal(new[] { one, PushOneV }, bare.Parts.ToArray());
+        Assert.Equal(1, bare.PushPart);
+        Assert.Empty(bare.ChargeParts);
+        var own = WeaponAttack.StepTenOf(R, s, H, F, record, PlanOf(s, record), farther: true);
+        Assert.Equal(new[] { PushTwoNv, one, PushOneV }, own.Parts.ToArray());
+        Assert.Equal(2, own.PushPart);
+
+        // A charge with a part of either kind, on a record with one of either kind.
+        var mixed = record with { ForcedMovement = [PushOneV, PushTwoNv] };
+        var both = WeaponAttack.StepTenOf(R, s, H, F, mixed, PlanOf(s, record), Charge(PushOneV, PushTwoNv), farther: true);
+        Assert.Equal(new[] { PushTwoNv, PushTwoNv, one, PushOneV, PushOneV, PushOneV }, both.Parts.ToArray());
+        Assert.Equal(5, both.PushPart);
+        Assert.Equal(new[] { 1, 4 }, both.ChargeParts.ToArray());
+    }
+
+    /// <summary>
+    /// The sums of VG 6.4 rule 6 with the extra square: the weapon's Push alone goes 2 and now collides; two squares of a charge leave
+    /// the Push none, so it does not fire.
+    /// </summary>
+    [Fact]
+    public void The_extra_square_collides_and_is_not_the_part_cut()
+    {
+        var (s, attack) = (Scene(), R.Ability(Attack));
+        var plan = PlanOf(s, attack);
+        ForcedPlan Forced(WeaponAttack.StepTen ten, GameState at) => Resolution.ForcedPlanOf(R, at, H, ten.Parts, F)!;
+
+        var bare = WeaponAttack.StepTenOf(R, s, H, F, attack, plan, farther: true);
+        Assert.Equal(2, Forced(bare, s).Path.Length);
+        Assert.True(WeaponAttack.PushContributes(bare, Forced(bare, s)));
+        var walled = s with { Map = GridMap.Parse("..#.......", "..........", "..........") };
+        Assert.True(Forced(bare, walled).Collides);
+        Assert.False(Forced(WeaponAttack.StepTenOf(R, walled, H, F, attack, plan), walled).Collides);
+
+        var full = WeaponAttack.StepTenOf(R, s, H, F, attack, plan, Charge(PushTwoNv), farther: true);
+        Assert.Equal(3, Forced(full, s).Path.Length);
+        Assert.False(WeaponAttack.PushContributes(full, Forced(full, s)));
+        Assert.True(ForcedMovement.Contributes(Forced(full, s), full.Parts, 1));
+    }
+
```

- [ ] **Step 2: Run them.** The build fails: `StepTenOf` has no parameter `farther`.

- [ ] **Step 3: The part.** The branch that joins the charge's parts to the record's (l.1711) is also taken with `farther` alone (`if (!own.IsEmpty || farther)`). In it, between the loop over the charge's parts that are not verb-sourced and the loop over the record's that are:

```csharp
            if (farther)
            {
                builder.Add(new ForcedPart(ForcedKind.Push, 1, VerbSourced: false));
            }
```

  `marks` does not name it. Summaries: `StepTen` (l.1656: the square is in neither `ChargeParts` nor `PushPart`) and `StepTenOf` (l.1681).

- [ ] **Step 4: Mutations**

| Break | Test that fails | Failing |
|---|---|---|
| the square comes after the verb parts | `StepTenTests.The_extra_square_comes_before_the_verb_parts` | 1 |
| the square is a verb's | `StepTenTests.The_extra_square_collides_and_is_not_the_part_cut` | 2 |
| the square is left out without a charge | `StepTenTests.The_extra_square_collides_and_is_not_the_part_cut` | 2 |
| the square is counted among the charge's parts | `StepTenTests.The_extra_square_comes_before_the_verb_parts` | 1 |

- [ ] **Step 5: Run the verification set.** Expected Core.Tests: **10,168**.

- [ ] **Step 6: Commit**

```bash
git add src/Core/Abilities/WeaponAttack.cs tests/Core.Tests/StepTenTests.cs
git commit -m "M1-21d: one square more, before the verb's part of a push"
```

---

### Task 4: Drive Through on the hero's own turn, on a primary hit and on a Cleave's (rules 45)

**Files:**
- Create: `src/Core/Abilities/FreeShove.cs`, `tests/Core.Tests/DriveKit.cs`, `tests/Core.Tests/DriveThroughTests.cs`, `tests/Core.Tests/DriveThroughCleaveTests.cs`
- Modify: `src/Core/Abilities/Resolution.cs`, `src/Core/Run/Versions.cs`; summaries and comments: `src/Core/Abilities/WeaponAttack.cs`, `src/Core/Engine/Engine.cs`, `src/Core/State/GameState.cs`
- Test: `tests/Core.Tests/GrimResolveReplayTests.cs`, `tests/Core.Tests/PivotTests.cs`, `tests/Core.Tests/RunConfigTests.cs`

**Interfaces:**
- Produces: `internal sealed record ShoveTaken(TalentDefinition Talent, bool Prone)`; `internal static class FreeShove` with the options `None = 0`, `Prone = 1`, `Farther = 2`, and `TalentOf(rules, unit)`, `Options(rules, s, user, target, ability, plan, charge, talent)`, `Of(talent, option)`, `Make(rules, s, user, target, shove, mark, events)` → `(GameState Next, DamageEvent Mark, bool Farther)`, `Gives(talent)`. In the tests, `DriveKit`.
- Consumes: Tasks 1 to 3; `Resolution.OpenHit`, `Finish`, `SkillSetup`, `ForcedPlanOf`; `EmpowerRules.On`; `WeaponAttack.ToppleSave`, `PushContributes`; `ForcedMovement.Contributes`; `Conditions.Would`, `Run`; `Armour.LowStanceOn`, `ShoveId`; `AbilityUse.TooLarge`; `Turns.OwnTurn`; `RoundKeys.Topple`.

- [ ] **Step 1: Write the failing tests**

`tests/Core.Tests/DriveKit.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>What the Drive Through tests share (M1-21d), on the scenes of <see cref="TechniqueKit"/>.</summary>
internal static class DriveKit
{
    public const string Drive = "talent.vanguard.drive_through";
    public const string DrivePool = "pool.drive_through";

    /// <summary>A condition that blocks Prone, as no M1 condition does.</summary>
    public const string Rooted = "test.drive.rooted";

    /// <summary>The shipped content with <see cref="Rooted"/>, and the abilities of <see cref="TechniqueKit"/> that push.</summary>
    public static readonly RulesContext D = RulesOn();

    /// <summary><see cref="D"/> with <paramref name="edits"/> made to the content first.</summary>
    public static RulesContext RulesOn(params (string File, Func<string, string> Edit)[] edits) => RulesContext.Create(
        ItemFixtures.RepositoryWith(
        [
            .. edits,
            EffectsEdit([]),
            ClassRecordKit.Append(
                "conditions/conditions.json",
                $$$"""{"id": "{{{Rooted}}}", "polarity": "beneficial", "duration": [{"turns": 3}], "relations": [{"kind": "blocks", "target": {"condition": "cond.prone"}}]}"""),
            ConditionFixtures.EquivalenceRows(Rooted),
        ]),
        abilities: [PushCharge, Sweep, Shoving],
        items: ItemFixtures.All);

    /// <summary>The level-2 Vanguard at (1,1) with Drive Through and <paramref name="charges"/>.</summary>
    public static Unit Driver(params string[] charges) => PivotKit.Hero(Drive, charges);

    /// <summary>The driver with Press alone, armed with <paramref name="weapon"/>, against the foe, on the driver's turn.</summary>
    public static GameState Make(ulong seed, string weapon = Longsword, Unit? foe = null, Unit? third = null) =>
        Scene(seed, Driver(Press), weapon, foe, third);

    /// <summary>The hero's attack on the foe under <see cref="D"/>.</summary>
    public static StepResult Strike(GameState s) => Use(D, s, H, F);

    /// <summary>
    /// The first plain hit of the scenes <paramref name="make"/> builds, with <paramref name="charge"/> taken as
    /// <paramref name="take"/> says. The events are both commands'.
    /// </summary>
    public static StepResult Asked(
        Func<ulong, GameState> make, string charge = Press, int take = Resolution.Take, RulesContext? rules = null,
        Func<GameState, StepResult>? act = null)
    {
        act ??= s => Use(rules ?? D, s, H, F);
        return Taken(rules ?? D, act(make(SeedWhere(make, act, PlainHit))), charge, take);
    }

    /// <summary><paramref name="hit"/>, which asks about <paramref name="charge"/>, with it taken as <paramref name="take"/> says.</summary>
    public static StepResult Taken(RulesContext rules, StepResult hit, string charge = Press, int take = Resolution.Take)
    {
        Assert.True(hit.Ok, hit.Error.ToString());
        Assert.Equal((DecisionKind.OnHit, charge), (hit.State.Pending!.Kind, hit.State.Resolution!.Candidate));
        var next = Answer(rules, hit.State, take);
        return new StepResult(next.State, [.. hit.Events, .. next.Events], next.Error);
    }

    /// <summary>
    /// The first plain hit with <paramref name="charge"/> taken whose question is answered with <paramref name="option"/> and whose
    /// Shove is then won or lost, as <paramref name="won"/> says: the state that asked, and the answer's result.
    /// </summary>
    public static (GameState Asked, StepResult Result) Shoved(
        Func<ulong, GameState> make, int option, bool won = true, string charge = Press, RulesContext? rules = null)
    {
        for (ulong seed = 1; seed < 2000; seed++)
        {
            var hit = Use(rules ?? D, make(seed), H, F);
            if (!PlainHit(hit))
            {
                continue;
            }

            var asked = Taken(rules ?? D, hit, charge).State;
            var r = Answer(rules ?? D, asked, option);
            if (Contest(r).Success == won)
            {
                return (asked, r);
            }
        }

        throw new InvalidOperationException("No seed gives the wanted Shove.");
    }

    /// <summary>The options of the question about Drive Through that <paramref name="r"/> ends on; none when it asks nothing.</summary>
    public static int[] Options(StepResult r)
    {
        if (r.State.Pending is not { } pending)
        {
            return [];
        }

        Assert.Equal((DecisionKind.OnHitTalent, Drive), (pending.Kind, r.State.Resolution!.Candidate));
        return [.. pending.Options];
    }

    public static SkillContested Contest(StepResult r) => Assert.Single(r.Events.OfType<SkillContested>());

    public static ForcedMoved Moved(StepResult r) => Assert.Single(r.Events.OfType<ForcedMoved>());

    /// <summary>What the hero has left of its allowance: 1 or 0.</summary>
    public static long Allowance(GameState s) => Pools.Current(D, s, H, DrivePool);

    public static bool Prone(GameState s, UnitId unit) => Dungeon.Core.Conditions.Conditions.HoldsProne(s, unit);

    /// <summary><paramref name="s"/> with <paramref name="condition"/> on <paramref name="unit"/>, from itself.</summary>
    public static GameState Holds(GameState s, string condition, UnitId unit) =>
        Dungeon.Core.Conditions.Conditions.Insert(
            D, s, condition, unit, new EffectSource(unit), Dungeon.Core.Conditions.ConditionInsert.None).Next;

    /// <summary><paramref name="s"/> with <paramref name="armour"/> worn by the foe, in a fight that begins anew.</summary>
    public static GameState Wearing(GameState s, string armour) =>
        InFight(ItemFixtures.Seed(D, s with { Combat = null }, (armour, new ArmourSlot(F), 1)).State, [.. s.Combat!.Order]);
}
```

`tests/Core.Tests/DriveThroughTests.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Drive Through (M1-21d Task 4; VG 7.6): once per round a hit of the hero's own turn that pushes with Press or with Empower on Push may
/// Shove the target as well, before the push, for Prone or for one square more. The hero is unit 1 at (1,1), the foe unit 2, at (2,1)
/// unless a test says otherwise. A Cleave's hit is in <see cref="DriveThroughCleaveTests"/>.
/// </summary>
public class DriveThroughTests
{
    private const string Pike = "item.weapon.pike";
    private const string Handaxe = "item.weapon.handaxe";
    private const string Mace = "item.weapon.mace";
    private const string Gatebreaker = "item.weapon.gatebreaker"; // Heavy Push: pushes 2
    private const string Hide = "item.armour.hide"; // Sure-Footed
    private const string BoarHide = "item.armour.boar_hide_coat"; // Low Stance
    private const string Kneeguard = "item.armour.kneeguard_mail"; // Unbowed

    private static GridPos FoeAt(StepResult r) => r.State.FindUnit(F)!.Pos;

    private static GameState WithFoe(GameState s, Func<Unit, Unit> change) =>
        s with { Units = s.Units.Replace(s.FindUnit(F)!, change(s.FindUnit(F)!)) };

    [Fact]
    public void Press_is_paid_and_then_asks_about_the_Shove()
    {
        var hit = Strike(Make(SeedWhere(seed => Make(seed), Strike, PlainHit)));
        var r = Answer(D, hit.State, Resolution.Take);

        Assert.Equal([typeof(DecisionResolved), typeof(AbilityCostPaid), typeof(DecisionRequested)], Types(r));
        var frame = r.State.Resolution!;
        Assert.Equal((Drive, Press, ChargePayer.Paid), (frame.Candidate, frame.Taken, frame.Payer!.Value));
        Assert.Equal((DecisionKind.OnHitTalent, H, new GridPos(1, 1)), (r.State.Pending!.Kind, r.State.Pending.Unit, r.State.Pending.Source));
        Assert.Equal([0, 1, 2], Options(r));

        // The Technique is paid for; the allowance is not until the Shove is made.
        Assert.Equal((1, 1), (Left(r.State), Allowance(r.State)));
    }

    /// <summary>Won for Prone: the damage, the Shove, Prone, and only then the push, which goes as far as it would.</summary>
    [Fact]
    public void A_won_Shove_for_Prone_fells_the_target_before_the_push()
    {
        var (asked, r) = Shoved(seed => Make(seed), FreeShove.Prone);

        Assert.Equal(
            [typeof(DecisionResolved), typeof(DamageRolled), typeof(DamageDealt), typeof(TurnAllowanceSpent), typeof(SkillContested), typeof(ConditionApplied), typeof(UnitMoved), typeof(ForcedMoved), typeof(MomentumGained), typeof(AbilityResolved)],
            Types(r));
        Assert.Equal(new DecisionResolved(asked.Pending!.Id, H, FreeShove.Prone), r.Events[0]);
        Assert.Equal(new TurnAllowanceSpent(H, DrivePool), r.Events[3]);
        var fell = Assert.Single(r.Events.OfType<ConditionApplied>());
        Assert.Equal((Catalogue.Prone, F, new EffectSource(H)), (fell.ConditionId, fell.Holder, fell.Source));
        Assert.Equal(new ForcedMoved(H, F, ForcedKind.Push, new GridPos(2, 1), new GridPos(3, 1), 1, ForcedStop.Full, null), Moved(r));
        Assert.True(Prone(r.State, F) && GameState.RoundMarked(r.State, F, RoundKeys.Topple));
        Assert.Equal((0, 1, new Momentum(F, Momentum.Fresh)), (Allowance(r.State), Left(r.State), Held(r.State)));

        // The Prone keeps the difficulty it was made with, which is saved.
        var prone = Assert.Single(r.State.Effects, e => e.EffectId == Catalogue.Prone && e.Holder == F);
        Assert.Equal((long?)Dungeon.Core.Effects.Effects.Number(D, r.State, H, "abilityDifficulty"), prone.Condition!.RecordedDifficulty);
    }

    /// <summary>Won for distance: one square more, nobody falls, and Topple's count is untouched.</summary>
    [Fact]
    public void A_won_Shove_for_distance_adds_a_square()
    {
        var r = Shoved(seed => Make(seed), FreeShove.Farther).Result;

        Assert.Equal(
            [typeof(DecisionResolved), typeof(DamageRolled), typeof(DamageDealt), typeof(TurnAllowanceSpent), typeof(SkillContested), typeof(UnitMoved), typeof(UnitMoved), typeof(ForcedMoved), typeof(MomentumGained), typeof(AbilityResolved)],
            Types(r));
        Assert.Equal((2, new GridPos(4, 1)), (Moved(r).Squares, FoeAt(r)));
        Assert.False(Prone(r.State, F) || GameState.RoundMarked(r.State, F, RoundKeys.Topple));
        Assert.Equal(0, Allowance(r.State));
    }

    /// <summary>A lost Shove spends the allowance and leaves the push as it was; Topple's count is spent by a Shove that is won.</summary>
    [Theory]
    [InlineData(FreeShove.Prone)]
    [InlineData(FreeShove.Farther)]
    public void A_lost_Shove_leaves_the_push(int option)
    {
        var r = Shoved(seed => Make(seed), option, won: false).Result;
        Assert.Equal((1, new GridPos(3, 1), 0), (Moved(r).Squares, FoeAt(r), Allowance(r.State)));
        Assert.False(Prone(r.State, F) || GameState.RoundMarked(r.State, F, RoundKeys.Topple));
        Assert.Empty(r.Events.OfType<ConditionResisted>());
    }

    /// <summary>
    /// The contest is the universal Shove's: Athletics (Strength 3 and proficiency 2) against 10 and the foe's Fortitude of 2, and the hide
    /// that gives a Shove disadvantage (Sure-Footed) gives it to this one.
    /// </summary>
    [Theory]
    [InlineData(null, RollMode.Normal)]
    [InlineData(Hide, RollMode.Disadvantage)]
    public void The_contest_is_the_universal_Shoves(string? armour, RollMode mode)
    {
        GameState Scened(ulong seed) => armour is null ? Make(seed) : Wearing(Make(seed), armour);
        var (asked, r) = Shoved(Scened, FreeShove.Prone);
        var shoving = Resolution.SkillSetup(D, asked, H, F, (SkillResolve)D.Ability("act.shove").Resolve!, D.Ability("act.shove"));
        var c = Contest(r);
        Assert.Equal((H, F, SkillScope.Target, Skill.Athletics, Defence.Fortitude), (c.User, c.Against!.Value, c.Scope, c.Skill, c.Defence));
        Assert.Equal((mode, c.Natural + 5, 12L), (c.Mode, c.Total, c.Target));
        Assert.Equal((shoving.Mode, shoving.Bonus, shoving.Target), (c.Mode, c.Total - c.Natural, c.Target));
    }

    /// <summary>Without the Shove the hit is that of a hero without the talent, to the byte, but for the question itself.</summary>
    [Theory]
    [InlineData(Longsword)]
    [InlineData(Warhammer)]
    [InlineData(Mace)]
    public void Declined_the_hit_is_the_one_without_the_talent(string weapon)
    {
        ulong seed = SeedWhere(x => Make(x, weapon), Strike, PlainHit);
        var asked = Taken(D, Strike(Make(seed, weapon)));
        var declined = Answer(D, asked.State, FreeShove.None);
        var plain = Taken(D, Strike(Scene(seed, PivotKit.Hero(null, Press), weapon)));

        Assert.Null(plain.State.Pending);
        Assert.Equal(
            HeroReplayTests.Canon([.. plain.Events]),
            HeroReplayTests.Canon([.. asked.Events.SkipLast(1), .. declined.Events.Skip(1)]));
        var hero = declined.State.FindUnit(H)!;
        var bare = declined.State with
        {
            NextDecisionId = plain.State.NextDecisionId,
            Units = declined.State.Units.Replace(hero, hero with { Class = plain.State.FindUnit(H)!.Class }),
        };
        Assert.Equal(Snapshot.Save(plain.State), Snapshot.Save(bare));
        Assert.Equal(1, Allowance(declined.State));
    }

    /// <summary>
    /// The sums of VG 6.4 rule 6, on a field long enough. Press 1 and the Shove 1 go 2; the weapon's push joins them, and what is
    /// over 3 comes off the weapon's part; Empower's line of 2 and the Shove make 3. A target that a verb has moved this round
    /// takes the parts that are no verb's.
    /// </summary>
    [Theory]
    [InlineData(Longsword, Press, false, 1, 2, false)]
    [InlineData(Warhammer, Press, false, 2, 3, true)]
    [InlineData(Gatebreaker, Press, false, 3, 3, true)]
    [InlineData(Warhammer, Empower, false, 2, 3, true)]
    [InlineData(Warhammer, Press, true, 1, 2, false)]
    public void The_parts_sum_to_three_squares(string weapon, string charge, bool verbMoved, int plain, int farther, bool fires)
    {
        GameState Long(ulong seed)
        {
            var s = Scene(seed, Driver(charge), weapon);
            return verbMoved ? GameState.MarkRound(s, F, RoundKeys.VerbMoved) : s;
        }

        Assert.Equal(plain, Moved(Answer(D, Asked(Long, charge).State, FreeShove.None)).Squares);
        if (plain == farther)
        {
            Assert.Equal([0, 1], Options(Asked(Long, charge)));
            return;
        }

        var r = Shoved(Long, FreeShove.Farther, charge: charge).Result;
        Assert.Equal(farther, Moved(r).Squares);
        Assert.Equal(fires, r.Events.Any(e => e is VerbFired { Verb: VerbIds.Push, Result: VerbResult.Applied }));
    }

    /// <summary>
    /// The Shove's square is no verb's, so with it an Empowered push that is stopped collides (VG 7.6, "so the move can collide"),
    /// which the push alone does not.
    /// </summary>
    [Fact]
    public void An_Empowered_push_collides_with_the_extra_square()
    {
        // The foe at (3,1), a third unit at (6,1): the push of 2 is free, the third square is taken.
        GameState Row(ulong seed) => Scene(
            seed, Driver(Empower) with { Pos = new GridPos(2, 1) }, Warhammer, ToughFoe(2, 3, 1), ToughFoe(3, 6, 1));
        var asked = Asked(Row, Empower);
        Assert.Equal([0, 1, 2], Options(asked));
        Assert.Empty(Answer(D, asked.State, FreeShove.None).Events.OfType<Collided>());

        var r = Shoved(Row, FreeShove.Farther, charge: Empower).Result;
        Assert.Equal((2, ForcedStop.Unit), (Moved(r).Squares, Moved(r).Stop));
        Assert.Equal(new Collided(H, F, X, new GridPos(5, 1), 2), Assert.Single(r.Events.OfType<Collided>()));
    }

    /// <summary>A target that falls is pushed into what stands behind it: it takes the collision and stays Prone where it was.</summary>
    [Fact]
    public void A_blocked_push_still_lets_the_Shove_fell_the_target()
    {
        GameState Blocked(ulong seed) => Make(seed, third: ToughFoe(3, 3, 1));
        Assert.Equal([0, 1], Options(Asked(Blocked)));
        var r = Shoved(Blocked, FreeShove.Prone).Result;
        Assert.Equal((0, ForcedStop.Unit, new GridPos(2, 1)), (Moved(r).Squares, Moved(r).Stop, FoeAt(r)));
        Assert.Single(r.Events.OfType<Collided>());
        Assert.True(Prone(r.State, F));
    }

    /// <summary>
    /// Only a push of Press or of Empower's Push line opens the Shove: not a charge declined, not Hew, not the Empower line of another
    /// verb, not gear's push, and not the push of a hero with another talent or with none. The weapon here pushes by itself but for
    /// the mace's row.
    /// </summary>
    [Theory]
    [InlineData(Drive, Warhammer, null)]
    [InlineData(Drive, Warhammer, Hew)]
    [InlineData(Drive, Mace, Empower)]
    [InlineData(Drive, Warhammer, "test.onhit.push")]
    [InlineData("talent.vanguard.grim_resolve", Warhammer, Press)]
    [InlineData(null, Warhammer, Press)]
    public void Nothing_else_asks(string? talent, string weapon, string? taken)
    {
        GameState Armed(ulong seed) => Scene(seed, PivotKit.Hero(talent, taken is null ? [Press] : [taken]), weapon);
        var r = Landed(D, Strike(Armed(SeedWhere(Armed, Strike, PlainHit))), taken is null ? [] : [taken]);
        Assert.Null(r.State.Pending);
        Assert.Equal(taken is null ? 2 : 1, Left(r.State));
        Assert.DoesNotContain(r.Events, e => e is SkillContested or TurnAllowanceSpent);
        Assert.All(r.Events.OfType<DecisionRequested>(), d => Assert.Equal(DecisionKind.OnHit, d.Decision.Kind));
    }

    /// <summary>
    /// The talent is the hitting hero's own: an ally's opens nothing. This hero has the allowance, from another talent, so that it is
    /// not the lack of one that keeps the hit from asking.
    /// </summary>
    [Fact]
    public void An_allys_talent_is_not_the_heros()
    {
        const string Grim = "\"modifies\": \"feature.vanguard.patch_up\"";
        var rules = RulesOn((TalentsKind.File, text => text.Replace(Grim, $"\"pool\": \"{DrivePool}\", {Grim}", StringComparison.Ordinal)));
        var ally = Driver() with { Id = X, Pos = new GridPos(1, 2) };
        var r = Asked(seed => Scene(seed, PivotKit.Hero("talent.vanguard.grim_resolve", Press), Longsword, null, ally), rules: rules);
        Assert.Equal(1, Pools.Current(rules, r.State, H, DrivePool));
        Assert.Null(r.State.Pending);
    }

    /// <summary>Empower's push line asks as Press does.</summary>
    [Fact]
    public void Empower_on_Push_asks()
    {
        var asked = Asked(seed => Scene(seed, Driver(Empower), Warhammer), Empower);
        Assert.Equal([0, 1, 2], Options(asked));
        Assert.Equal(Empower, asked.State.Resolution!.Taken);
        Assert.Single(Answer(D, asked.State, FreeShove.Prone).Events.OfType<EmpowerApplied>());
    }

    /// <summary>
    /// The Shove needs what the universal one does: the target next to the hero, though a pike's hit pushes from 2 squares, and no
    /// more than one size larger. No charge that pushes is offered on a Huge target. A thrown weapon follows the same limits.
    /// </summary>
    [Fact]
    public void The_Shove_has_its_own_reach_and_size()
    {
        var far = Asked(seed => Make(seed, Pike, ToughFoe(2, 3, 1)));
        Assert.Null(far.State.Pending);
        Assert.Equal((new GridPos(4, 1), 1), (FoeAt(far), Allowance(far.State)));

        static StepResult Throw(GameState s) => Use(D, s, H, F, AttackMode.Throw);
        Assert.Equal([0, 1, 2], Options(Asked(seed => Make(seed, Handaxe), act: Throw)));
        var thrown = Asked(seed => Make(seed, Handaxe, ToughFoe(2, 4, 1)), act: Throw);
        Assert.Null(thrown.State.Pending);
        Assert.Equal((new GridPos(5, 1), 1), (FoeAt(thrown), Allowance(thrown.State)));

        Assert.Equal([0, 1, 2], Options(Asked(seed => WithFoe(Make(seed), f => f with { Size = UnitSize.Large }))));
        Assert.Equal([0, 1, 2], Options(Asked(seed => WithFoe(Make(seed), f => f with { Size = UnitSize.Tiny }))));
        Assert.Null(Strike(WithFoe(Make(SeedWhere(x => WithFoe(Make(x), f => f with { Size = UnitSize.Huge }), Strike, PlainHit)), f => f with { Size = UnitSize.Huge })).State.Pending);

        // Nor is Empower, though the weapon's push moves any size. The Shove's own limit holds were it taken.
        int[] Of(UnitSize size)
        {
            var s = WithFoe(Scene(1, Driver(Empower), Warhammer), f => f with { Size = size });
            var plan = WeaponAttack.Plan(D, s, H, D.Ability("act.attack"), AttackMode.Melee, F);
            return [.. FreeShove.Options(D, s, H, F, D.Ability("act.attack"), plan, D.Ability(Empower), D.FindTalent(Drive)!)];
        }

        Assert.Equal([0, 1, 2], Of(UnitSize.Large));
        Assert.Equal([0], Of(UnitSize.Huge));
    }

    /// <summary>
    /// Prone is not offered on a target that has it, that cannot take it, or whose count of Topple is spent this round, nor beside a
    /// Topple of the same hit; one square more is. Armour that stops one Prone (Unbowed) is no bar.
    /// </summary>
    [Fact]
    public void Prone_is_offered_where_it_would_land()
    {
        int[] Offer(Func<GameState, GameState> change, string weapon = Longsword) => Options(Asked(seed => change(Make(seed, weapon))));

        Assert.Equal([0, 1, 2], Offer(s => s));
        Assert.Equal([0, 2], Offer(s => Holds(s, Catalogue.Prone, F)));
        Assert.Equal([0, 2], Offer(s => Holds(s, Rooted, F)));
        Assert.Equal([0, 2], Offer(s => GameState.MarkRound(s, F, RoundKeys.Topple)));
        Assert.Equal([0, 2], Offer(s => s, Mace));
        Assert.Equal([0, 1, 2], Offer(s => Wearing(s, Kneeguard)));

        // The mark of an earlier round, and another unit's, are no bar; the mace's Topple declined leaves the count to the Shove.
        Assert.Equal([0, 1, 2], Offer(s => GameState.MarkRound(s, F, RoundKeys.Topple) with { Combat = s.Combat! with { Round = 2 } }));
        Assert.Equal([0, 1, 2], Offer(s => GameState.MarkRound(s, H, RoundKeys.Topple)));
        static StepResult Declining(GameState s) => Engine.Apply(s, Command(H, F) with { DeclineVerb = true }, D);
        Assert.Equal([0, 1, 2], Options(Asked(seed => Make(seed, Mace), act: Declining)));
    }

    /// <summary>
    /// One square more is not offered where it changes nothing: behind a unit, where Press collides already, before a square that a
    /// forced move stops short of, or beyond the 3 squares of a hit; nor against Low Stance, which no Shove pushes (AR 14.4).
    /// </summary>
    [Fact]
    public void One_square_more_is_offered_where_it_acts()
    {
        Assert.Equal([0, 1], Options(Asked(seed => Make(seed, third: ToughFoe(3, 3, 1)))));
        Assert.Equal([0, 1, 2], Options(Asked(seed => Make(seed, third: ToughFoe(3, 4, 1))))); // it collides there, Press alone does not
        Assert.Equal([0, 1], Options(Asked(seed => Wearing(Make(seed), BoarHide))));
        Assert.Equal([0, 1], Options(Asked(seed => Make(seed), rules: D.WithStopShortSquares([new GridPos(4, 1)]))));
        Assert.Equal([0, 1, 2], Options(Asked(seed => Make(seed), rules: D.WithStopShortSquares([new GridPos(5, 1)]))));

        GameState Sweeping(ulong seed) => Scene(seed, Driver(Press, Sweep.Id));
        static StepResult Act(GameState s) => Engine.Apply(s, new UseAbilityCommand(H, Sweep.Id, new UnitsTarget([F]), null), D);

        // The record's own push of 3 leaves Press no square: it is not asked about, and with it there would be no Shove.
        var r = Act(Sweeping(SeedWhere(Sweeping, Act, PlainHit)));
        Assert.NotEqual(Press, r.State.Resolution?.Candidate);
        int[] Of(AbilityDefinition ability)
        {
            var s = Sweeping(1);
            var plan = WeaponAttack.Plan(D, s, H, ability, AttackMode.Melee, F);
            return [.. FreeShove.Options(D, s, H, F, ability, plan, D.Ability(Press), D.FindTalent(Drive)!)];
        }

        Assert.Equal([0], Of(Sweep));
        Assert.Equal([0, 1, 2], Of(D.Ability("act.attack")));
    }

    /// <summary>With neither Shove to make the hit asks nothing, and the allowance stays.</summary>
    [Fact]
    public void With_no_Shove_to_make_the_push_lands_unasked()
    {
        var r = Asked(seed => Holds(Make(seed, third: ToughFoe(3, 3, 1)), Catalogue.Prone, F));
        Assert.Null(r.State.Pending);
        Assert.Equal((1, 0), (Allowance(r.State), Moved(r).Squares));
        Assert.Single(r.Events.OfType<DecisionRequested>());
    }

    /// <summary>A target that falls to the damage is not Shoved: nothing is rolled and the allowance stays. The Technique is spent.</summary>
    [Theory]
    [InlineData(FreeShove.Prone)]
    [InlineData(FreeShove.Farther)]
    public void A_killing_hit_makes_no_Shove(int option)
    {
        var asked = Asked(seed => WithFoe(Make(seed), f => f with { Hp = 1 }));
        var r = Answer(D, asked.State, option);
        Assert.Null(r.State.FindUnit(F));
        Assert.DoesNotContain(r.Events, e => e is SkillContested or TurnAllowanceSpent or ForcedMoved);
        Assert.Equal((1, 1), (Allowance(r.State), Left(r.State)));
    }

    /// <summary>Unbowed armour stops the Prone of a won Shove for its charge. The count is spent, and the push goes on.</summary>
    [Fact]
    public void Unbowed_stops_the_Prone()
    {
        var r = Shoved(seed => Wearing(Make(seed), Kneeguard), FreeShove.Prone).Result;
        Assert.Equal(PropertyRules.UnbowedId, Assert.Single(r.Events.OfType<ItemChargeSpent>()).Pool);
        Assert.Equal(ConditionResistReason.ArmourVerb, Assert.Single(r.Events.OfType<ConditionResisted>()).Reason);
        Assert.False(Prone(r.State, F));
        Assert.True(GameState.RoundMarked(r.State, F, RoundKeys.Topple));
        Assert.Equal(1, Moved(r).Squares);
    }

    /// <summary>
    /// The count goes both ways (VG 6.4 rule 6): a target the Shove felled this round is not Toppled even once it has stood up, and
    /// next round it is. A mace's Topple comes first and spends it, whatever the save, and one square more is still there.
    /// </summary>
    [Fact]
    public void The_Prone_shares_Topples_count()
    {
        // The foe's Prone taken off and the hero given a mace for the next attack.
        var felled = Shoved(seed => Make(seed), FreeShove.Prone).Result.State;
        var plan = WeaponAttack.Plan(D, Make(1, Mace), H, D.Ability("act.attack"), AttackMode.Melee, F);
        var stood = felled with { Effects = felled.Effects.RemoveAll(e => e.EffectId == Catalogue.Prone) };
        Assert.False(Prone(stood, F));
        Assert.Null(WeaponAttack.ToppleSave(D, stood, H, F, plan));
        Assert.NotNull(WeaponAttack.ToppleSave(D, stood with { Combat = stood.Combat! with { Round = 2 } }, H, F, plan));

        var r = Shoved(seed => Make(seed, Mace), FreeShove.Farther).Result;
        var types = Types(r).ToList();
        Assert.InRange(types.IndexOf(typeof(SaveRolled)), 0, types.IndexOf(typeof(TurnAllowanceSpent)));
        Assert.Equal(2, Moved(r).Squares);
    }

    /// <summary>
    /// The count is the record's to share: with <c>sharesToppleCount</c> false a spent count is no bar and the Shove spends none, but a
    /// Topple of the same hit still comes first.
    /// </summary>
    [Fact]
    public void A_record_that_does_not_share_the_count_neither_reads_nor_spends_it()
    {
        var rules = RulesOn((TalentsKind.File, text => text.Replace("\"sharesToppleCount\": true", "\"sharesToppleCount\": false", StringComparison.Ordinal)));
        Assert.False(rules.FindTalent(Drive)!.SharesToppleCount);
        Assert.Equal([0, 1, 2], Options(Asked(seed => GameState.MarkRound(Make(seed), F, RoundKeys.Topple), rules: rules)));
        Assert.Equal([0, 2], Options(Asked(seed => Make(seed, Mace), rules: rules)));

        // The mace's own count spent, no Topple comes, and Prone is there again.
        Assert.Equal([0, 1, 2], Options(Asked(seed => GameState.MarkRound(Make(seed, Mace), F, RoundKeys.Topple), rules: rules)));
        var r = Shoved(seed => Make(seed), FreeShove.Prone, rules: rules).Result;
        Assert.True(Prone(r.State, F));
        Assert.False(GameState.RoundMarked(r.State, F, RoundKeys.Topple));
    }

    /// <summary>A charge with a save of its own takes the hit's save slot (W 7.2), so the mace has no Topple to come and Prone is offered.</summary>
    [Fact]
    public void A_charge_with_a_save_leaves_the_Prone_to_the_Shove()
    {
        var charge = PushCharge with
        {
            Id = "test.onhit.savepush",
            ForcedMovement = [new ForcedPart(ForcedKind.Push, 1, false, TechniquePush: true)],
            Resolve = new SaveResolve(Save.Fortitude),
        };
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith([EffectsEdit([])]), abilities: [charge], items: ItemFixtures.All);
        Assert.Equal([0, 1, 2], Options(Asked(seed => Scene(seed, Driver(charge.Id), Mace), charge.Id, rules: rules)));
    }

    /// <summary>One damage event, one transform (CO 9.2): the Shove's Prone used it, so the charge's own condition lands untransformed.</summary>
    [Fact]
    public void The_Prone_uses_the_hits_one_transform()
    {
        var charge = PushCharge with
        {
            Id = "test.onhit.chillpush",
            ForcedMovement = [new ForcedPart(ForcedKind.Push, 1, false, TechniquePush: true)],
            Effects = [new AbilityEffect("test.chill2")],
        };
        static string Record(string id, string more = "") =>
            $$"""{"id": "{{id}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 3}]{{more}}}""";
        static string Turns(string by, string into) =>
            $$""", "relations": [{"kind": "transform", "by": {"condition": "{{by}}"}, "into": "{{into}}", "fallback": "none"}]""";
        var rules = RulesContext.Create(
            ItemFixtures.RepositoryWith(
            [
                ClassRecordKit.Append(
                    "conditions/conditions.json", Record("test.a"), Record("test.b"), Record("test.chill2"),
                    Record("test.damp2", Turns("test.chill2", "test.a")), Record("test.slip", Turns(Catalogue.Prone, "test.b"))),
                ConditionFixtures.EquivalenceRows("test.a", "test.b", "test.chill2", "test.damp2", "test.slip"),
                EffectsEdit([]),
            ]),
            abilities: [charge],
            items: ItemFixtures.All);
        GameState Set(ulong seed)
        {
            var s = Scene(seed, Driver(charge.Id));
            foreach (string id in new[] { "test.damp2", "test.slip" })
            {
                s = Dungeon.Core.Conditions.Conditions.Insert(rules, s, id, F, new EffectSource(F), ConditionInsert.None).Next;
            }

            return s;
        }

        var r = Shoved(Set, FreeShove.Prone, charge: charge.Id, rules: rules).Result;
        Assert.Equal(["test.b", "test.chill2"], r.Events.OfType<ConditionApplied>().Select(e => e.ConditionId));
    }

    /// <summary>Once per round: a second Press of the turn does not ask, and one of the hero's next turn does.</summary>
    [Fact]
    public void The_Shove_comes_once_a_round()
    {
        var spent = Shoved(seed => Make(seed), FreeShove.Farther).Result.State;
        spent = Engine.Apply(spent, new UseAbilityCommand(H, "ability.vanguard.onslaught", new SelfTarget()), D).State;
        var beside = WithFoe(spent, f => f with { Pos = new GridPos(2, 1) });

        // Every reseeded roll that hits asks about Press alone.
        GameState Again(GameState s, ulong seed) => s with { Rng = Make(seed).Rng };
        var second = Asked(seed => Again(beside, seed));
        Assert.Null(second.State.Pending);
        Assert.Equal((0, 0), (Left(second.State), Allowance(second.State)));

        var next = Engine.Apply(Engine.Apply(beside, new EndTurnCommand(H), D).State, new EndTurnCommand(F), D).State;
        Assert.Equal(1, Allowance(next));
        Assert.Equal([0, 1, 2], Options(Asked(seed => Again(next, seed))));
    }

    /// <summary>Momentum pays for Press and the talent asks all the same: it costs no Technique and is none of the free effects of VG 6.4 rule 3.</summary>
    [Fact]
    public void Press_taken_free_asks_too()
    {
        var asked = Asked(seed => Holding(Make(seed), new Momentum(F, 1)), take: Resolution.TakeFree);
        Assert.Equal([0, 1, 2], Options(asked));
        Assert.Equal((ChargePayer.Momentum, null, 2), (asked.State.Resolution!.Payer!.Value, Held(asked.State), Left(asked.State)));
        var r = Answer(D, asked.State, FreeShove.Prone);
        Assert.Equal((null, 2, 0), (Held(r.State), Left(r.State), Allowance(r.State)));
    }

    /// <summary>
    /// The strike that opens a fight counts as the hero's own turn, so it may fell its target. The allowance is then spent for round 1 as
    /// well, and back in round 2.
    /// </summary>
    [Fact]
    public void The_openers_strike_asks_and_spends_the_first_turns_allowance()
    {
        static GameState Quiet(ulong seed) => Make(seed) with { Combat = null };
        var (asked, r) = Shoved(Quiet, FreeShove.Prone);
        Assert.True(asked.Combat!.BeforeRound1);
        Assert.Equal([0, 1, 2], asked.Pending!.Options.ToArray());
        Assert.Equal(Snapshot.Save(r.State), Snapshot.Save(Answer(D, Snapshot.Load(Snapshot.Save(asked)), FreeShove.Prone).State));

        var s = r.State;
        long[] left = [-1, -1, -1];
        while (s.Combat!.Round < 3)
        {
            if (s.Combat.HoldsTurn(H))
            {
                left[s.Combat.Round] = Allowance(s);
            }

            s = Engine.Apply(s, new EndTurnCommand(s.Combat.CurrentUnit), D).State;
        }

        Assert.Equal([-1, 0, 1], left);
    }

    /// <summary>Driving follows the push to the square next to where it ends.</summary>
    [Fact]
    public void Driving_follows_the_longer_push()
    {
        var rules = RulesOn(SignatureFixtures.Edits);
        GameState Armed(ulong seed) =>
            InFight(Arm(rules, Make(seed) with { Combat = null, Items = [] }, H, SignatureFixtures.DrivingWarhammer), H, F);
        var r = Shoved(Armed, FreeShove.Farther, rules: rules).Result;
        Assert.Equal((3, new GridPos(5, 1), new GridPos(2, 1)), (Moved(r).Squares, FoeAt(r), r.State.FindUnit(H)!.Pos));
    }

    /// <summary>What the frame holds of the attack goes through the question: the verb declined, and the critical hit.</summary>
    [Fact]
    public void The_attack_is_the_same_after_the_question()
    {
        static StepResult Declining(GameState s) => Engine.Apply(s, Command(H, F) with { DeclineVerb = true }, D);
        var declined = Answer(D, Asked(seed => Make(seed, Warhammer), act: Declining).State, FreeShove.None);
        Assert.Equal(1, Moved(declined).Squares);
        Assert.Empty(declined.Events.OfType<VerbFired>());

        static GameState Plain(ulong seed) => Make(seed);
        var crit = Taken(D, Strike(Plain(SeedWhere(Plain, Strike, r => r.Ok && Rolled(r).Crit))));
        Assert.True(RollOn(Answer(D, crit.State, FreeShove.Prone)).Crit);
    }

    /// <summary>A save at the question goes on as without it, whatever the answer and whatever paid.</summary>
    [Theory]
    [InlineData(Longsword, Press, ChargePayer.Paid)]
    [InlineData(Warhammer, Empower, ChargePayer.Paid)]
    [InlineData(Longsword, Press, ChargePayer.Momentum)]
    public void A_save_at_the_question_goes_on_the_same(string weapon, string charge, ChargePayer payer)
    {
        bool free = payer == ChargePayer.Momentum;
        var s = Asked(
            seed => Holding(Scene(seed, Driver(charge), weapon), free ? new Momentum(F, 1) : null), charge,
            free ? Resolution.TakeFree : Resolution.Take).State;
        string json = Snapshot.Save(s);
        var loaded = Snapshot.Load(json);
        Assert.Equal(json, Snapshot.Save(loaded));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        foreach (int option in new[] { 0, 1, 2 })
        {
            var (kept, again) = (Answer(D, s, option), Answer(D, loaded, option));
            Assert.Equal(HeroReplayTests.Canon([.. kept.Events]), HeroReplayTests.Canon([.. again.Events]));
            Assert.Equal(Snapshot.Save(kept.State), Snapshot.Save(again.State));
            Assert.Equal(free ? 0 : 1, again.Events.OfType<MomentumGained>().Count());
        }
    }

    /// <summary>A saved question that a hand changed so that it still loads throws at the answer, whichever option is given.</summary>
    [Theory]
    [InlineData("an option less")]
    [InlineData("an option more")]
    [InlineData("another option")]
    [InlineData("the allowance spent")]
    [InlineData("a target out of reach")]
    [InlineData("another talent")]
    [InlineData("another charge")]
    public void A_forged_question_throws_at_the_answer(string forged)
    {
        var s = Asked(seed => Scene(seed, Driver(Press, PushCharge.Id))).State;
        var (frame, hero) = (s.Resolution!, s.FindUnit(H)!);
        var bad = forged switch
        {
            "an option less" => s with { Pending = s.Pending! with { Options = [0, 1] } },
            "an option more" => s with { Pending = s.Pending! with { Options = [0, 1, 2, 3] } },
            "another option" => s with { Pending = s.Pending! with { Options = [0, 1, 3] } },
            "the allowance spent" => Pools.Spend(D, s, H, DrivePool, 1).Next,
            "a target out of reach" => WithFoe(s, f => f with { Pos = new GridPos(3, 1) }),
            "another talent" => s with
            {
                Units = s.Units.Replace(hero, hero with { Class = hero.Class! with { Talents = [PivotKit.Pivot] } }),
                Resolution = frame with { Candidate = PivotKit.Pivot },
            },
            "another charge" => s with { Resolution = frame with { Taken = PushCharge.Id } },
            _ => throw new ArgumentException(forged),
        };

        Assert.True(Engine.Apply(Snapshot.Load(Snapshot.Save(s)), new AnswerDecisionCommand(s.Pending!.Id, 0), D).Ok);
        var loaded = Snapshot.Load(Snapshot.Save(bad));
        Assert.Throws<InvalidOperationException>(() => Engine.Apply(loaded, new AnswerDecisionCommand(s.Pending.Id, 0), D));
        Assert.Throws<InvalidOperationException>(() => Engine.Apply(loaded, new AnswerDecisionCommand(s.Pending.Id, 1), D));
    }
}
```

`tests/Core.Tests/DriveThroughCleaveTests.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Drive Through on both hits of a Cleave (M1-21d Task 4; VG 7.6, W 7.5 step 12): one Shove for the two. The hero at (1,1) hits the foe
/// (unit 2, at (2,0)) with a greataxe and cleaves unit 3, at (2,1).
/// </summary>
public class DriveThroughCleaveTests
{
    private static GameState Two(ulong seed) => Make(seed, Greataxe, ToughFoe(2, 2, 0), ToughFoe(3, 2, 1));

    // The attack with its questions answered in turn, as far as `answers` go: the state after the last one, with all events.
    private static StepResult Play(GameState s, params int[] answers)
    {
        var r = Strike(s);
        foreach (int option in answers)
        {
            if (r.State.Pending is null || !r.State.Pending.Options.Contains(option))
            {
                break;
            }

            var next = Answer(D, r.State, option);
            r = new StepResult(next.State, [.. r.Events, .. next.Events], next.Error);
        }

        return r;
    }

    private static bool Hit(StepResult r, UnitId target) => r.Events.OfType<AttackRolled>().Any(a => a.Target == target && a.Result is { Hit: true, Crit: false });

    // The first scene on which `answers` lead to two hits that `wanted` holds of, and its play.
    private static StepResult Played(Func<StepResult, bool> wanted, params int[] answers) =>
        Play(Two(SeedWhere(Two, s => Play(s, answers), r => r.Ok && Hit(r, F) && Hit(r, X) && wanted(r))), answers);

    private static bool Won(StepResult r) => r.Events.OfType<SkillContested>().All(c => c.Success);

    /// <summary>The Cleave's Press asks about the unit the Cleave hit, and its Shove is against that unit alone.</summary>
    [Theory]
    [InlineData(FreeShove.Prone, 3)]
    [InlineData(FreeShove.Farther, 4)]
    public void The_Cleaves_hit_asks_and_Shoves_the_second_target(int option, int x)
    {
        var r = Played(r => Won(r) && r.State.Pending is null, Resolution.Decline, Resolution.Take, option);
        var asked = Play(Two(SeedWhere(Two, s => Play(s, Resolution.Decline, Resolution.Take, option), r => r.Ok && Hit(r, F) && Hit(r, X) && Won(r))), Resolution.Decline, Resolution.Take);
        var frame = asked.State.Resolution!;
        Assert.Equal((Drive, Press, X, F), (frame.Candidate, frame.Taken, frame.Secondary, frame.Locked[frame.Index]));
        Assert.Equal([0, 1, 2], Options(asked));

        Assert.Equal((H, X), (Contest(r).User, Contest(r).Against!.Value));
        Assert.Equal((new GridPos(x, 1), new GridPos(2, 0)), (r.State.FindUnit(X)!.Pos, r.State.FindUnit(F)!.Pos));
        Assert.Equal((option == FreeShove.Prone, false), (Prone(r.State, X), Prone(r.State, F)));
        Assert.Equal((0, new Momentum(X, Momentum.Fresh)), (Allowance(r.State), Held(r.State)));

        // The damage, the Shove, the push, and the attack closed as the Cleave.
        Type[] end = option == FreeShove.Prone
            ? [typeof(DamageDealt), typeof(TurnAllowanceSpent), typeof(SkillContested), typeof(ConditionApplied), typeof(UnitMoved), typeof(ForcedMoved), typeof(MomentumGained), typeof(VerbFired), typeof(AbilityResolved)]
            : [typeof(DamageDealt), typeof(TurnAllowanceSpent), typeof(SkillContested), typeof(UnitMoved), typeof(UnitMoved), typeof(ForcedMoved), typeof(MomentumGained), typeof(VerbFired), typeof(AbilityResolved)];
        Assert.Equal(end, Types(r).TakeLast(end.Length));
    }

    /// <summary>One allowance for the two hits: Shoved on the first, the second takes Press and asks nothing; declined there, it asks.</summary>
    [Fact]
    public void The_two_hits_share_the_allowance()
    {
        var used = Played(_ => true, Resolution.Take, FreeShove.Prone, Resolution.Take);
        Assert.Null(used.State.Pending);
        Assert.Equal(["act.attack", Press, Press], Paid(used));
        Assert.Equal(F, Contest(used).Against);

        var kept = Played(_ => true, Resolution.Take, FreeShove.None, Resolution.Take);
        Assert.Equal([0, 1, 2], Options(kept));
        Assert.Equal((X, 1), (kept.State.Resolution!.Secondary, Allowance(kept.State)));
    }

    /// <summary>Topple's count is each target's own: the first target's is no bar to felling the second, whose own is.</summary>
    [Theory]
    [InlineData(2, new[] { 0, 1, 2 })]
    [InlineData(3, new[] { 0, 2 })]
    public void The_count_is_the_second_targets(int marked, int[] options)
    {
        GameState Marked(ulong seed) => GameState.MarkRound(Two(seed), new UnitId(marked), RoundKeys.Topple);
        StepResult Asks(GameState s) => Play(s, Resolution.Decline, Resolution.Take);
        var r = Asks(Marked(SeedWhere(Marked, Asks, r => r.Ok && Hit(r, F) && Hit(r, X))));
        Assert.Equal(X, r.State.Resolution!.Secondary);
        Assert.Equal(options, Options(r));
    }

    /// <summary>A second target that falls to the Cleave's damage is not Shoved: nothing is rolled and the allowance stays.</summary>
    [Fact]
    public void A_Cleave_that_kills_makes_no_Shove()
    {
        static GameState Frail(ulong seed) => Make(seed, Greataxe, ToughFoe(2, 2, 0), ToughFoe(3, 2, 1) with { Hp = 1 });
        static StepResult Asks(GameState s) => Play(s, Resolution.Decline, Resolution.Take);
        var asked = Asks(Frail(SeedWhere(Frail, Asks, r => r.Ok && Hit(r, F) && Hit(r, X))));
        Assert.Equal([0, 1, 2], Options(asked));

        var r = Answer(D, asked.State, FreeShove.Prone);
        Assert.Null(r.State.FindUnit(X));
        Assert.DoesNotContain(r.Events, e => e is SkillContested or TurnAllowanceSpent);
        Assert.Equal(1, Allowance(r.State));
    }

    /// <summary>
    /// The record's own push of 3 is the primary's: it takes no square of the Cleave's Press, so the Cleave's hit asks. The foe falls
    /// to the first hit, so that the push does not carry the Cleave away.
    /// </summary>
    [Fact]
    public void The_records_own_push_is_not_the_Cleaves()
    {
        static GameState Sweeping(ulong seed) =>
            Scene(seed, Driver(Press, Sweep.Id), Greataxe, ToughFoe(2, 2, 0) with { Hp = 1 }, ToughFoe(3, 2, 1));
        static StepResult Act(GameState s) => Engine.Apply(s, new UseAbilityCommand(H, Sweep.Id, new UnitsTarget([F]), null), D);
        var asked = Taken(D, Act(Sweeping(SeedWhere(Sweeping, Act, r => r.Ok && Hit(r, X)))));
        Assert.Equal([0, 1, 2], Options(asked));
        Assert.Equal(new GridPos(3, 1), Answer(D, asked.State, FreeShove.None).State.FindUnit(X)!.Pos);
    }

    /// <summary>
    /// The Cleave goes from where the first target stands (W 7.5 step 12). Pushed 1 square, from (2,1) to (3,1), it is still beside
    /// unit 3 at (2,2); pushed 2 it is not, and nobody is cleaved.
    /// </summary>
    [Fact]
    public void The_Cleave_goes_from_where_the_longer_push_left_the_target()
    {
        static int Rolls(StepResult r) => r.Events.OfType<AttackRolled>().Count();
        static bool Shoves(StepResult r) => r.Ok && r.Events.OfType<SkillContested>().Any(c => c.Success);
        static GameState Row(ulong seed) => Make(seed, Greataxe, ToughFoe(2, 2, 1), ToughFoe(3, 2, 2));
        var s = Row(SeedWhere(Row, s => Play(s, Resolution.Take, FreeShove.Farther), Shoves));
        Assert.Equal((1, new GridPos(4, 1)), (Rolls(Play(s, Resolution.Take, FreeShove.Farther)), Play(s, Resolution.Take, FreeShove.Farther).State.FindUnit(F)!.Pos));
        Assert.Equal(2, Rolls(Play(s, Resolution.Take, FreeShove.None)));
    }

    /// <summary>The primary's Exploit, carried by the frame, is told at the close, and a save at the Cleave's question changes nothing.</summary>
    [Fact]
    public void The_question_keeps_the_attack_through_a_save()
    {
        var s = Played(_ => true, Resolution.Decline, Resolution.Take).State;
        s = s with { Resolution = s.Resolution! with { PrimaryExploit = 1 } };
        var loaded = Snapshot.Load(Snapshot.Save(s));
        foreach (int option in new[] { 0, 1, 2 })
        {
            var (kept, again) = (Answer(D, s, option), Answer(D, loaded, option));
            Assert.Equal(1, Assert.Single(kept.Events.OfType<ExploitApplied>()).Dice);
            Assert.Equal(HeroReplayTests.Canon([.. kept.Events]), HeroReplayTests.Canon([.. again.Events]));
            Assert.Equal(Snapshot.Save(kept.State), Snapshot.Save(again.State));
        }
    }
}
```

```diff
=== tests/Core.Tests/GrimResolveReplayTests.cs
@@ -88 +88 @@
-    /// No pick does anything yet but Pivot and, on Patch Up, Grim Resolve: the fights of <see cref="MomentumReplayTests"/>, which ask every older
+    /// No pick does anything yet but Pivot, Drive Through and, on Patch Up, Grim Resolve: the fights of <see cref="MomentumReplayTests"/>, which ask every older
@@ -93 +92,0 @@
-    [InlineData(3, "talent.vanguard.drive_through", Master)]
=== tests/Core.Tests/PivotTests.cs
@@ -303 +303,4 @@
-    /// <summary>Only Press asks: not a Press declined, not Hew, not Empower, and not Press of a hero with another talent or none.</summary>
+    /// <summary>
+    /// Only Press asks: not a Press declined, not Hew, not Empower, and not Press of a hero with another talent or none. Drive Through
+    /// has a question of its own (<see cref="DriveThroughTests"/>).
+    /// </summary>
@@ -308 +310,0 @@
-    [InlineData("talent.vanguard.drive_through", Press)]
=== tests/Core.Tests/RunConfigTests.cs
@@ -195 +195 @@
-    public void Gen_version_is_one_and_rules_version_is_forty_four()
+    public void Gen_version_is_one_and_rules_version_is_forty_five()
@@ -199,2 +199,2 @@
-        // M1-21c: Pivot asks how Press moves the target.
-        Assert.Equal(44, RulesVersion.Current);
+        // M1-21d: Drive Through Shoves the target of a push.
+        Assert.Equal(45, RulesVersion.Current);
```

- [ ] **Step 2: Run them.** The build fails: `FreeShove` does not exist.

- [ ] **Step 3: `FreeShove`.** `TalentOf` returns null at once for a unit without talents, so that no other unit reaches `Classes.Picks`; else the first pick for which `Gives` holds (its `EffectKinds` has `ClassEffectKinds.ShoveFree`). `Of` gives null for `None`. The file has `using CoreConditions = Dungeon.Core.Conditions.Conditions;` inside its namespace. The rest:

```csharp
    internal static ImmutableArray<int> Options(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan,
        AbilityDefinition charge, TalentDefinition talent)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(talent);
        var (holder, foe) = (s.FindUnit(user)!, s.FindUnit(target)!);
        if (Pools.CheckSpend(rules, s, user, talent.Pool!, 1) != CommandError.None
            || GridPos.Distance(holder.Pos, foe.Pos) > rules.Ability(Armour.ShoveId).Target!.Range
            || AbilityUse.TooLarge(holder.Size, foe.Size))
        {
            return [None];
        }

        plan = EmpowerRules.On(rules, s, user, target, ability, plan, charge);
        var stepTen = WeaponAttack.StepTenOf(rules, s, user, target, ability, plan, charge);
        if (Resolution.ForcedPlanOf(rules, s, user, stepTen.Parts, target) is not { } move || !Pushes(plan, stepTen, move))
        {
            return [None];
        }

        var options = ImmutableArray.CreateBuilder<int>();
        options.Add(None);
        if (Turns.OwnTurn(s, user)
            && !(talent.SharesToppleCount && GameState.RoundMarked(s, target, RoundKeys.Topple))
            && WeaponAttack.ToppleSave(rules, s, user, target, plan, reserved: charge.Resolve is not null) is null
            && FallsProne(rules, s, user, target))
        {
            options.Add(Prone);
        }

        var farther = Resolution.ForcedPlanOf(
            rules, s, user, WeaponAttack.StepTenOf(rules, s, user, target, ability, plan, charge, farther: true).Parts, target)!;
        if ((farther.Path.Length != move.Path.Length || farther.Collides != move.Collides) && !Armour.LowStanceOn(rules, s, target))
        {
            options.Add(Farther);
        }

        return options.ToImmutable();
    }
```

```csharp
    internal static (GameState Next, DamageEvent Mark, bool Farther) Make(
        RulesContext rules, GameState s, UnitId user, UnitId target, ShoveTaken shove, DamageEvent mark,
        ImmutableArray<GameEvent>.Builder events)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(shove);
        ArgumentNullException.ThrowIfNull(events);
        s = Allowances.Spend(rules, s, user, shove.Talent.Pool!, events);
        var record = rules.Ability(Armour.ShoveId);
        var skill = (SkillResolve)record.Resolve!;
        var setup = Resolution.SkillSetup(rules, s, user, target, skill, record);
        D20Roll roll;
        (roll, s) = CombatDraw.D20(s, setup.Mode);
        var result = Contests.ResolveCheck(setup, roll);
        events.Add(new SkillContested(
            user, target, skill.Scope, skill.Skill, skill.Defence, roll.Kept, result.Total, result.Target, roll.Mode, result.Success));
        if (!result.Success || !shove.Prone)
        {
            return (s, mark, result.Success);
        }

        if (shove.Talent.SharesToppleCount)
        {
            s = GameState.MarkRound(s, target, RoundKeys.Topple);
        }

        var (applied, next, outcome, _) = CoreConditions.Run(rules, s, Falls(rules, s, user, target) with { DamageEvent = mark });
        events.AddRange(applied);
        return (next, new DamageEvent(outcome.TransformUsed), false);
    }
```

```csharp
    // Whether the hit's move has a push part of the Technique itself (Press) or of Push's Empower line that keeps a square, blocked
    // or not. Receive's line pushes too, but a Receive always meets its target 2 squares away or more, past the Shove's range.
    private static bool Pushes(AttackPlan plan, WeaponAttack.StepTen stepTen, ForcedPlan move) =>
        stepTen.ChargeParts.Any(i =>
            stepTen.Parts[i] is { TechniquePush: true, Kind: ForcedKind.Push } && ForcedMovement.Contributes(move, stepTen.Parts, i))
        || (plan.Empowered?.Verb.Id is VerbIds.Push && WeaponAttack.PushContributes(stepTen, move));

    // Whether Prone would land on `target`. Armour that would stop it (Unbowed) is no bar: it spends itself on that, as for
    // Topple's Empower line.
    private static bool FallsProne(RulesContext rules, GameState s, UnitId user, UnitId target) =>
        CoreConditions.Would(rules, s, Falls(rules, s, user, target))
            is not { Kind: ConditionOutcomeKind.Resisted, Reason: not ConditionResistReason.ArmourVerb };

    private static ConditionApplication Falls(RulesContext rules, GameState s, UnitId user, UnitId target) => new(
        CoreConditions.ProneId, target, new EffectSource(user), ConditionEntry.SkillAction,
        RecordedDifficulty: Effects.Effects.Number(rules, s, user, "abilityDifficulty"));
```

- [ ] **Step 4: Ask, and tell the talents apart.** `Resolution.cs` needs `using Dungeon.Core.ClassModel;`. One method finds the question, for `ContinueOnHit` and for `ContinueOnTalent`:

```csharp
    // The question a talent of the user's asks about `hit` with the taken `charge` (VG 7.6), and its options on `s`, the state
    // after the payment: how the push moves the target (Pivot, M1-21c), or whether the hit Shoves it too (Drive Through,
    // M1-21d); null with neither talent. One of them is enough in M1, whose ladder gives one talent.
    private static (TalentDefinition Talent, ImmutableArray<int> Options)? TalentAsks(
        RulesContext rules, GameState s, OpenHit hit, AbilityDefinition charge)
    {
        var user = s.FindUnit(hit.Frame.User)!;
        if (PushChoice.TalentOn(rules, user, charge) is { } mover)
        {
            return (mover, PushChoice.Options(rules, s, user.Id, hit.Target, hit.Attack, hit.Plan, charge, mover));
        }

        return FreeShove.TalentOf(rules, user) is { } shover
            ? (shover, FreeShove.Options(rules, s, user.Id, hit.Target, hit.Attack, hit.Plan, charge, shover))
            : null;
    }
```

  In `ContinueOnHit` (l.398-401) the condition becomes `if (TalentAsks(rules, s, hit, onHit) is (var talent, { Length: > 1 } options))`; the suspension stays as it is. In `ContinueOnTalent` (l.438) it becomes `if (TalentAsks(rules, hit.State, hit, charge) is not var (talent, options) || !string.Equals(talent.Id, frame.Candidate, StringComparison.Ordinal))`, with the text `The asked talent "…" of unit … asks nothing about "…".`; the line that computed Pivot's options goes. Then `Finish` gets the move or the Shove, by `FreeShove.Gives(talent)`:

```csharp
        bool shoves = FreeShove.Gives(talent);
        return Finish(
            rules, hit.State, hit, charge, free: frame.Payer == ChargePayer.Momentum,
            move: shoves ? null : PushChoice.MoveOf(user.Pos, option), shove: shoves ? FreeShove.Of(talent, option) : null,
            ImmutableArray.CreateBuilder<GameEvent>());
```

- [ ] **Step 5: Land it.** `Finish` takes `ShoveTaken? shove` after `move` and hands it to `LandWeapon` and `CleaveLanded`, which take `ShoveTaken? shove = null` last. The two calls of `Finish` in `ContinueOnHit` (l.379, l.411) pass `move: null, shove: null, events`. In `LandWeapon`, where the target stands after step 9 and before the comment on step 10 (l.1641), and with `farther` as the last argument of the `StepTenOf` below it:

```csharp
                // M1-21d (VG 7.6): the talent's Shove, before the movement.
                bool farther = false;
                if (shove is not null)
                {
                    (s, damage, farther) = FreeShove.Make(rules, s, use.User, target, shove, damage, events);
                }
```

  In `CleaveLanded` (l.2036) the same, with the damage event handed on to `LandRest`:

```csharp
            var (damage, farther) = (new DamageEvent(TransformUsed: false), false);
            if (shove is not null)
            {
                (s, damage, farther) = FreeShove.Make(rules, s, use.User, second, shove, damage, events);
            }

            var parts = WeaponAttack.StepTenOf(rules, s, use.User, second, bare.Ability, cleave, charge, move, farther).Parts;
            (s, _) = LandRest(rules, s, bare, second, parts, damage, charge, events, move?.End);
```

- [ ] **Step 6: The version and the summaries.** `RulesVersion.Current` is 45, and its summary gains, before "Version 44": `Version 45 (M1-21d): Drive Through: once per round, an own-turn hit of a hero with it that pushes with Press or with Empower on Push may Shove the target as well, before the push, when it stands next to the hero and is not too large: such a hit asks for no Shove, a Shove for Prone, or a Shove for one square more. A Prone so won counts as Topple's for the round.` Stale summaries and comments: `Resolution.cs`: the class (l.37-38), `ContinueOnHit` (l.331-332, l.398), `ContinueOnTalent` (l.418-425), `Finish` (l.515), `LandWeapon` (l.1602, l.1610, and the comment at l.1641: the free Shove's square is one of the parts), `CleaveLanded` (l.2023), `Suspend` (l.2249: a talent's `options` are those of `TalentAsks`, `PushChoice`'s or `FreeShove`'s); `WeaponAttack.cs`: `ToppleSave` (l.1618-1619: `FreeShove.Options` reads it too, on the step-7 state, before the damage) and `StepTenOf` (l.1688: `PushChoice.Options` and `FreeShove.Options` read it on the step-7 state); `Engine.cs`: `ResolveOnHit` (l.1845-1846), `ResolveOnHitTalent` (l.1861-1863); `GameState.cs`: `RoundKeys.Topple` (l.236: a talent's free Shove for Prone shares the count) and `DecisionKind` (l.257: what the options are for Drive Through), and the check of an on-hit frame (l.997: a talent's option 2 is a move or a Shove, not a free take).

- [ ] **Step 7: Mutations**

| Break | Test that fails | Failing |
|---|---|---|
| any spent allowance passes | `DriveThroughTests.The_Shove_comes_once_a_round` | 3 |
| the Shove has no range | `DriveThroughTests.The_Shove_has_its_own_reach_and_size` | 1 |
| the options are planned without the Empower line | `DriveThroughTests.Empower_on_Push_asks` | 5 |
| any push of the charge opens the Shove, marked or not | `DriveThroughTests.Nothing_else_asks` | 2 |
| the contribution of the marked part is not asked | `DriveThroughTests.One_square_more_is_offered_where_it_acts` | 1 |
| Empower on Push opens no Shove | `DriveThroughTests.Empower_on_Push_asks` | 5 |
| the weapon's own Push opens the Shove | `DriveThroughTests.Nothing_else_asks` | 2 |
| a spent count of Topple is no bar | `DriveThroughCleaveTests.The_count_is_the_second_targets` | 2 |
| the count is read whatever the record says | `DriveThroughTests.A_record_that_does_not_share_the_count_neither_reads_nor_spends_it` | 1 |
| a Topple of the same hit is no bar | `DriveThroughTests.Prone_is_offered_where_it_would_land` | 2 |
| a target that cannot take Prone is offered it | `DriveThroughTests.Prone_is_offered_where_it_would_land` | 2 |
| Unbowed is a bar | `DriveThroughTests.Unbowed_stops_the_Prone` | 2 |
| one square more is offered wherever it is | `DriveThroughTests.One_square_more_is_offered_where_it_acts` | 4 |
| a collision alone is no reason to offer it | `DriveThroughTests.An_Empowered_push_collides_with_the_extra_square` | 2 |
| Low Stance is no bar | `DriveThroughTests.One_square_more_is_offered_where_it_acts` | 1 |
| the allowance is not spent | `DriveThroughTests.A_won_Shove_for_Prone_fells_the_target_before_the_push` | 11 |
| every Shove is won | `DriveThroughTests.A_lost_Shove_leaves_the_push` | 1 |
| a lost Shove adds the square | `DriveThroughTests.A_lost_Shove_leaves_the_push` | 1 |
| a Prone won spends no count | `DriveThroughTests.A_won_Shove_for_Prone_fells_the_target_before_the_push` | 3 |
| the count is spent whatever the record says | `DriveThroughTests.A_record_that_does_not_share_the_count_neither_reads_nor_spends_it` | 1 |
| a won Prone adds the square too | `DriveThroughTests.A_won_Shove_for_Prone_fells_the_target_before_the_push` | 3 |
| the damage event after the Prone is not handed on | `DriveThroughTests.The_Prone_uses_the_hits_one_transform` | 1 |
| the primary landing ignores the square | `DriveThroughTests.A_won_Shove_for_distance_adds_a_square` | 9 |
| the Cleave's landing ignores the square | `DriveThroughCleaveTests.The_Cleaves_hit_asks_and_Shoves_the_second_target` | 1 |
| the Cleave's landing makes no Shove | `DriveThroughCleaveTests.The_Cleaves_hit_asks_and_Shoves_the_second_target` | 2 |
| the primary landing makes no Shove | `DriveThroughTests.A_won_Shove_for_Prone_fells_the_target_before_the_push` | 22 |
| the question is asked with the whole record on a Cleave | `DriveThroughCleaveTests.The_records_own_push_is_not_the_Cleaves` | 1 |
| the options are not compared with the saved ones | `DriveThroughTests.A_forged_question_throws_at_the_answer` | 10 |
| a Cleave reads the first target's count | `DriveThroughCleaveTests.The_count_is_the_second_targets` | 1 |
| the save slot a charge takes is not read | `DriveThroughTests.A_charge_with_a_save_leaves_the_Prone_to_the_Shove` | 1 |
| the Prone records no difficulty | `DriveThroughTests.A_won_Shove_for_Prone_fells_the_target_before_the_push` | 1 |
| a mace is never offered Prone, its count spent or not | `DriveThroughTests.A_record_that_does_not_share_the_count_neither_reads_nor_spends_it` | 2 |
| the size limit is read the wrong way round | `DriveThroughTests.The_Shove_has_its_own_reach_and_size` | 1 |
| any unit's talent opens the Shove | `DriveThroughTests.An_allys_talent_is_not_the_heros` | 1 |
| a Cleave whose target died spends the allowance | `DriveThroughCleaveTests.A_Cleave_that_kills_makes_no_Shove` | 1 |

These changes fail nothing in M1. Keep the code; each has its reader later.
- `Options` without the size limit: no charge that pushes is offered on a target that large, and `EmpowerRules.On` gives no line there, so the push part is missing first. The limit is the Shove's own (VG 7.6).
- `Make` without the hit's damage event at the Prone: only Topple comes before it, beside which Prone is not offered.
- `ContinueOnTalent` without the comparison of the talent with the frame's `Candidate`: a hero has one talent, as with Pivot (M2-04).
- `Pushes` without the kind of the marked part, or with any Empower line: the loader marks pushes alone (`AbilityRules`), and Push's part is there only when Push is the plan's verb.

- [ ] **Step 8: Run the verification set.** Expected Core.Tests: **10,226**.

- [ ] **Step 9: Commit**

```bash
git add src/Core/Abilities/FreeShove.cs src/Core/Abilities/Resolution.cs src/Core/Abilities/WeaponAttack.cs src/Core/Engine/Engine.cs src/Core/Run/Versions.cs src/Core/State/GameState.cs tests/Core.Tests/DriveKit.cs tests/Core.Tests/DriveThroughCleaveTests.cs tests/Core.Tests/DriveThroughTests.cs tests/Core.Tests/GrimResolveReplayTests.cs tests/Core.Tests/PivotTests.cs tests/Core.Tests/RunConfigTests.cs
git commit -m "M1-21d: Drive Through, a Shove before the push on the hero's own turn"
```

---

### Task 5: Off the hero's turn

**Files:**
- Modify: `src/Core/Abilities/FreeShove.cs`, `src/Core/Abilities/Resolution.cs` (`Struck`), `src/Core/Run/Versions.cs`
- Create: `tests/Core.Tests/DriveThroughOffTurnTests.cs`

**Interfaces:**
- Produces: `internal static ShoveTaken? FreeShove.OffTurn(RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan, AbilityDefinition charge)`.
- Consumes: Task 4; `Resolution.OffTurnCharge`, `PayCharge`.

- [ ] **Step 1: Write the failing tests**

`tests/Core.Tests/DriveThroughOffTurnTests.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Drive Through off the hero's turn (M1-21d Task 5; VG 7.6, 6.4 rule 5): a hit that the policy gives a push Shoves for one square more
/// by itself, and never for Prone. The hero (unit 1) stands at (1,1); the foe (unit 2) walks east out of its zone, from (2,1).
/// </summary>
public class DriveThroughOffTurnTests
{
    private const string Pike = "item.weapon.pike";

    private static GameState Leaving(
        ulong seed, OnHitPolicy policy = OnHitPolicy.Always, string weapon = Longsword, string charge = Press, Unit? foe = null, Unit? third = null) =>
        InFight(Scene(seed, Driver(charge) with { OffTurnOnHit = policy }, weapon, foe, third), third is null ? [F, H] : [F, H, X]);

    private static StepResult Leave(GameState s) => Step(D, s, F, Direction.E);

    private static bool Struck(StepResult r) => r.Events.OfType<AttackRolled>().Any() && PlainHit(r);

    // The first step that draws a plain hit of which `wanted` holds.
    private static StepResult Left(Func<ulong, GameState> make, Func<StepResult, bool> wanted) =>
        Leave(make(SeedWhere(make, Leave, r => Struck(r) && wanted(r))));

    private static bool Shoves(StepResult r, bool won) => r.Events.OfType<SkillContested>().Any(c => c.Success == won);

    /// <summary>The Shove is made with no question, after the damage and before the push. Bar the Way then stops the foe where it lands.</summary>
    [Fact]
    public void Under_always_the_push_goes_a_square_farther()
    {
        var r = Left(seed => Leaving(seed), r => Shoves(r, won: true));

        Assert.Null(r.State.Pending);
        Assert.Equal(
            [
                typeof(OpportunityAttacked), typeof(ReactionTaken), typeof(AttackDeclared), typeof(AttackRolled), typeof(AbilityCostPaid),
                typeof(DamageRolled), typeof(DamageDealt), typeof(TurnAllowanceSpent), typeof(SkillContested), typeof(UnitMoved), typeof(UnitMoved),
                typeof(ForcedMoved), typeof(MovementStopped),
            ],
            Types(r));
        Assert.Equal((2, new GridPos(4, 1)), (Moved(r).Squares, r.State.FindUnit(F)!.Pos));
        Assert.Equal((0, null), (Allowance(r.State), Held(r.State)));
    }

    /// <summary>A lost one leaves the push of 1, and the allowance is spent.</summary>
    [Fact]
    public void A_lost_Shove_leaves_the_push()
    {
        var r = Left(seed => Leaving(seed), r => Shoves(r, won: false));
        Assert.Equal((1, new GridPos(3, 1), 0), (Moved(r).Squares, r.State.FindUnit(F)!.Pos, Allowance(r.State)));
        Assert.Single(r.Events.OfType<MovementStopped>());
    }

    /// <summary>A critical hit Shoves as any other does.</summary>
    [Fact]
    public void A_critical_hit_Shoves_too()
    {
        static bool Crit(StepResult r) => r.Events.OfType<AttackRolled>().Any(a => a.Result.Crit);
        static GameState Scened(ulong seed) => Leaving(seed);
        var r = Leave(Scened(SeedWhere(Scened, Leave, r => Crit(r) && Paid(r).Contains(Press))));
        Assert.Equal((H, 0), (Contest(r).User, Allowance(r.State)));
    }

    /// <summary>
    /// VG 6.4 rule 5, "condition-applying options never fire on reaction attacks": over 200 seeds nobody falls, not even where one
    /// square more would do nothing and Prone alone could be had; the allowance then stays.
    /// </summary>
    [Fact]
    public void No_reaction_fells_anybody()
    {
        int free = 0, blocked = 0;
        for (ulong seed = 1; seed <= 200; seed++)
        {
            var open = Leave(Leaving(seed));
            var shut = Step(D, Leaving(seed, third: ToughFoe(3, 3, 1)), F, Direction.NE);
            Assert.False(Prone(open.State, F) || Prone(shut.State, F));
            free += open.Events.OfType<SkillContested>().Count();
            Assert.Empty(shut.Events.OfType<SkillContested>());
            blocked += shut.Events.OfType<Collided>().Any() ? 1 : 0;
            Assert.Equal(1, Allowance(shut.State));
        }

        var off = Leaving(1);
        var plan = WeaponAttack.Plan(D, off, H, D.Ability("act.attack"), AttackMode.Melee, F);
        Assert.Equal([0, 2], FreeShove.Options(D, off, H, F, D.Ability("act.attack"), plan, D.Ability(Press), D.FindTalent(Drive)!).ToArray());
        Assert.True(free >= 50 && blocked >= 50, $"{free} Shoves, {blocked} blocked pushes");
    }

    /// <summary>With no charge taken there is no push to add to, and none is taken by default (VG 7.12) nor for a kill (VG 6.4 rule 5).</summary>
    [Theory]
    [InlineData(OnHitPolicy.Never)]
    [InlineData(OnHitPolicy.IfKills)]
    public void Another_policy_makes_no_Shove(OnHitPolicy policy)
    {
        var r = Left(seed => Leaving(seed, policy), _ => true);
        Assert.DoesNotContain(r.Events, e => e is SkillContested or TurnAllowanceSpent or ForcedMoved);
        Assert.Equal((1, 2), (Allowance(r.State), Pools.Current(D, r.State, H, Pool)));
    }

    /// <summary>Empower's push line opens it too: the warhammer's 2 and the Shove's 1.</summary>
    [Fact]
    public void Empower_on_Push_goes_three_squares()
    {
        var r = Left(seed => Leaving(seed, weapon: Warhammer, charge: Empower), r => Shoves(r, won: true));
        Assert.Equal((3, new GridPos(5, 1)), (Moved(r).Squares, r.State.FindUnit(F)!.Pos));
    }

    /// <summary>
    /// Once per round, whoever's turn it is (CL 3.4): spent on the hero's own turn it is not there for a reaction, and spent on a
    /// reaction it is back at the hero's next turn start.
    /// </summary>
    [Fact]
    public void The_allowance_is_one_for_both()
    {
        var r = Left(seed => Pools.Spend(D, Leaving(seed), H, DrivePool, 1).Next, _ => true);
        Assert.Equal([Press], Paid(r));
        Assert.Empty(r.Events.OfType<SkillContested>());
        Assert.Equal(1, Moved(r).Squares);

        var spent = Left(seed => Leaving(seed), r => Shoves(r, won: true)).State;
        Assert.Equal((0, 1), (Allowance(spent), Allowance(Engine.Apply(spent, new EndTurnCommand(F), D).State)));
    }

    /// <summary>
    /// Between the opener's strike and the striker's first turn the opener's mark is still there, but a reaction is no part of it: the
    /// allowance it spends is back at that first turn.
    /// </summary>
    [Fact]
    public void A_reaction_before_the_openers_first_turn_is_not_charged_to_it()
    {
        static GameState Marked(ulong seed)
        {
            var s = Leaving(seed);
            var hero = s.FindUnit(H)!;
            return s with { Units = s.Units.Replace(hero, hero with { Opener = new OpenerCharge(default, []) }) };
        }

        var spent = Left(Marked, r => Shoves(r, won: true)).State;
        Assert.Empty(spent.FindUnit(H)!.Opener!.TurnPools);
        Assert.Equal((0, 1), (Allowance(spent), Allowance(Engine.Apply(spent, new EndTurnCommand(F), D).State)));
    }

    /// <summary>
    /// The limits of the own turn hold: a pike strikes at 2 squares, past the Shove, whether the foe leaves its zone or enters it (so
    /// Receive's Empower line, which pushes, opens none); Low Stance is not pushed by a Shove; and a foe that falls is not Shoved.
    /// </summary>
    [Fact]
    public void The_Shoves_own_limits_hold()
    {
        void None(StepResult r, int allowance = 1)
        {
            Assert.DoesNotContain(r.Events, e => e is SkillContested or TurnAllowanceSpent);
            Assert.Equal(allowance, Allowance(r.State));
        }

        var far = Left(seed => Leaving(seed, weapon: Pike, foe: ToughFoe(2, 3, 1)), _ => true);
        Assert.Equal(1, Moved(far).Squares);
        None(far);

        GameState Entering(ulong seed) => Leaving(seed, weapon: Pike, charge: Empower, foe: ToughFoe(2, 4, 1));
        static StepResult Enter(GameState s) => Step(D, s, F, Direction.W);
        var received = Enter(Entering(SeedWhere(Entering, Enter, Struck)));
        Assert.Equal(VerbIds.Receive, Assert.Single(received.Events.OfType<EmpowerApplied>()).VerbId);
        Assert.Equal(1, Moved(received).Squares);
        None(received);

        var low = Left(seed => Wearing(Leaving(seed), "item.armour.boar_hide_coat"), _ => true);
        Assert.Equal(1, Moved(low).Squares);
        None(low);

        var dead = Left(seed => Leaving(seed, foe: ToughFoe(2, 2, 1) with { Hp = 1 }), _ => true);
        Assert.Null(dead.State.FindUnit(F));
        None(dead);
    }
}
```

- [ ] **Step 2: Run them.** It builds. These fail: `Under_always_the_push_goes_a_square_farther`, `A_lost_Shove_leaves_the_push`, `No_reaction_fells_anybody`, `Empower_on_Push_goes_three_squares`, `The_allowance_is_one_for_both`, `A_critical_hit_Shoves_too`, `A_reaction_before_the_openers_first_turn_is_not_charged_to_it`. The two cases of `Another_policy_makes_no_Shove` and `The_Shoves_own_limits_hold` pass already: they hold what must not come.

- [ ] **Step 3: The square, unasked.**

```csharp
    internal static ShoveTaken? OffTurn(
        RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition ability, AttackPlan plan, AbilityDefinition charge) =>
        TalentOf(rules, s.FindUnit(user)!) is { } talent
            && Options(rules, s, user, target, ability, plan, charge, talent).Contains(Farther)
            ? Of(talent, Farther)
            : null;
```

  `Struck`'s branch for an off-turn charge (l.1596), after `PayCharge`:

```csharp
            // M1-21d (VG 7.6, 6.4 rule 5): Drive Through's Shove for one square more, never for Prone, with no question.
            var shove = FreeShove.OffTurn(rules, s, use.User, target, use.Ability, plan, charge);
            return LandWeapon(rules, s, use, target, plan, result, events, charge, shove: shove);
```

  `Prone` needs no word here: `Options` lists it on the hero's own turn alone. The comment on `Struck` (l.1550) names the Shove. The summary of `RulesVersion` gains, before "A Prone so won": `Off its turn a hit that the policy gives such a push makes the last by itself.`

- [ ] **Step 4: Mutations**

| Break | Test that fails | Failing |
|---|---|---|
| nothing is done off turn | `DriveThroughOffTurnTests.Under_always_the_push_goes_a_square_farther` | 7 |
| Prone is offered off turn | `DriveThroughOffTurnTests.No_reaction_fells_anybody` | 1 |
| the square is made wherever a Shove may be | `DriveThroughOffTurnTests.The_Shoves_own_limits_hold` | 3 |
| off turn the Shove is for Prone | `DriveThroughOffTurnTests.Empower_on_Push_goes_three_squares` | 3 |
| an off-turn critical hit makes no Shove | `DriveThroughOffTurnTests.A_critical_hit_Shoves_too` | 1 |
| a reaction after round 1 began is charged to the opener (`ChargeOpener` without `BeforeRound1`) | `DriveThroughOffTurnTests.A_reaction_before_the_openers_first_turn_is_not_charged_to_it` | 1 |

`OffTurn` for a hit on the target's own turn alone fails nothing in M1: what strikes off turn and takes a charge is an opportunity attack or a Receive, both on the unit that moves, which holds the turn (`Engine.CheckMove`). A Cleave off the own turn takes no charge (`CleaveStruck`).

- [ ] **Step 5: Run the verification set.** Expected Core.Tests: **10,236**.

- [ ] **Step 6: Commit**

```bash
git add src/Core/Abilities/FreeShove.cs src/Core/Abilities/Resolution.cs src/Core/Run/Versions.cs tests/Core.Tests/DriveThroughOffTurnTests.cs
git commit -m "M1-21d: Drive Through off the hero's turn, one square more"
```

---

### Task 6: The lockout row and whole fights

Tests alone: box 8 of M1-21 on the real record, and Drive Through in long random fights, replayed and saved at every command, against an oracle of the test's own, which keeps the allowance and Topple's count from the events. If one fails, the fault is in the code of Tasks 4 and 5.

**Files:**
- Create: `tests/Core.Tests/DriveThroughReplayTests.cs`
- Test: `tests/Core.Tests/CompositeLockoutTests.cs`

**Interfaces:**
- Consumes: `DriveKit`, `MomentumReplayTests.Play` and `Start`, `PivotKit.Hero`.
- Produces: nothing.

- [ ] **Step 1: Write the tests**

`tests/Core.Tests/DriveThroughReplayTests.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Conditions;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.TechniqueKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// Drive Through in whole fights (M1-21d Task 6), on shipped content with the fights and the random answers of
/// <see cref="MomentumReplayTests"/>: the log replays, a save cut anywhere goes on to the same end, and every question, every one that
/// is not asked and every Shove is what the rule written again here says.
/// </summary>
public class DriveThroughReplayTests
{
    private const string Mace = "item.weapon.mace";
    private const string Pike = "item.weapon.pike";
    private static readonly RulesContext Shipped = ClassFixtures.Rules;

    private static Unit Made(string? talent = Drive) => ClassFixtures.Levelled(1, 1, 1, 2, talent);

    private static MomentumReplayTests.Played Play(string weapon, ulong seed, Action<GameState, StepResult>? look = null) =>
        MomentumReplayTests.Play(weapon, seed, look, Made());

    /// <summary>
    /// For a weapon of each kind, the first fight with a Shove both on the hero's turn, by an answer, and off it; for the greataxe one
    /// on a Cleave's hit instead. The log replays to the same bytes, and so does the fight saved and loaded before any one of its
    /// commands, the answer to the question among them.
    /// </summary>
    [Theory]
    [InlineData(Longsword)]
    [InlineData(MomentumKit.Warhammer)]
    [InlineData(Greataxe)]
    [InlineData(Mace)]
    public void A_fight_with_Drive_Through_replays_and_survives_a_save_at_every_command(string weapon)
    {
        static bool Asks(GameState s) => s.Pending?.Kind == DecisionKind.OnHitTalent;
        bool Wanted(ulong seed)
        {
            bool answered = false, off = false;
            Play(weapon, seed, (before, r) =>
            {
                bool shoves = r.Events.Any(e => e is TurnAllowanceSpent);
                answered |= shoves && Asks(before) && (weapon != Greataxe || before.Resolution!.Secondary is not null);
                off |= shoves && !Asks(before);
            });
            return answered && (off || weapon == Greataxe);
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

        int cuts = 0;
        for (int cut = 0; cut < played.Commands.Count; cut++)
        {
            var (s, events) = (start, new List<GameEvent>());
            for (int i = 0; i < played.Commands.Count; i++)
            {
                cuts += i == cut && Asks(s) ? 1 : 0;
                var r = Engine.Apply(i == cut ? Snapshot.Load(Snapshot.Save(s)) : s, played.Commands[i], Shipped);
                Assert.True(r.Ok, $"{weapon}, cut {cut}, command {i}: {r.Error}");
                events.AddRange(r.Events);
                s = r.State;
            }

            Assert.Equal(HeroReplayTests.Canon(played.Events), HeroReplayTests.Canon(events));
            Assert.Equal(Snapshot.Save(played.Final), Snapshot.Save(s));
        }

        Assert.True(cuts > 0, "no cut at the question");
    }

    /// <summary>
    /// Whatever is answered, over 300 seeds of each weapon. The allowance and Topple's count are kept here from the events alone, and
    /// the squares counted on the open field. On the hero's turn a charge that is taken asks about exactly what
    /// <see cref="Expected"/> says; the answer Shoves if one is chosen and the target stands, for Prone or for the square. Off it,
    /// a policy's charge Shoves when one square more acts, and nobody falls. Each case is met.
    /// </summary>
    [Fact]
    public void Every_question_and_every_Shove_follows_the_rule()
    {
        var met = new SortedDictionary<string, int>(StringComparer.Ordinal);
        void Meet(string what) => met[what] = met.GetValueOrDefault(what) + 1;
        foreach (string weapon in new[] { Longsword, MomentumKit.Warhammer, Greataxe, Mace, Pike })
        {
            for (ulong seed = 1; seed <= 300; seed++)
            {
                string at = $"{weapon}, seed {seed}";
                bool left = true;
                var counted = new SortedSet<int>();
                Play(weapon, seed, (before, r) =>
                {
                    // The Shove of this command, if any, is judged with what was left and counted before it.
                    bool own = Turns.OwnTurn(before, H);
                    var shove = r.Events.OfType<SkillContested>().SingleOrDefault();
                    Assert.Equal(shove is not null, r.Events.Contains(new TurnAllowanceSpent(H, DrivePool)));
                    var frame = before.Resolution;
                    var asked = r.State.Pending is { Kind: DecisionKind.OnHitTalent } p ? p : null;
                    if (own && before.Pending is { Kind: DecisionKind.OnHit }
                        && ((DecisionResolved)r.Events[0]).ChosenOption != Resolution.Decline)
                    {
                        var target = frame!.Secondary ?? frame.Locked[frame.Index];
                        int[] options = Expected(before, target, weapon, frame.Candidate!, left, counted.Contains(target.Value));
                        Assert.Equal(options is [0] ? [] : options, asked is null ? [] : [.. asked.Options]);
                        Meet(options is [0] ? "unasked" : "asked " + string.Join(',', options));
                    }
                    else
                    {
                        Assert.Null(asked);
                    }

                    if (before.Pending?.Kind == DecisionKind.OnHitTalent)
                    {
                        int option = ((DecisionResolved)r.Events[0]).ChosenOption;
                        var target = frame!.Secondary ?? frame.Locked[frame.Index];
                        bool stood = r.Events.OfType<ForcedMoved>().Any(m => m.Moved == target);
                        Assert.True((shove is not null) == (option != 0 && stood), at);
                        if (shove is not null)
                        {
                            Assert.Equal(target, shove.Against);
                            Assert.Equal(
                                option == 1 && shove.Success,
                                weapon != Mace && r.Events.Any(e => e is ConditionApplied { ConditionId: Catalogue.Prone } a && a.Holder == target && a.Source == new EffectSource(H)));
                            Assert.Equal(Squares(before, target, weapon, frame.Taken!, option == 2 && shove.Success), r.Events.OfType<ForcedMoved>().First(m => m.Moved == target).Squares);
                            Meet($"answered {option}, {(shove.Success ? "won" : "lost")}");
                            if (option == 1 && shove.Success)
                            {
                                counted.Add(target.Value);
                            }
                        }
                    }
                    else if (!own && r.Events.OfType<AbilityCostPaid>().SingleOrDefault(e => e.AbilityId is Press or Empower) is { AbilityId: var charge })
                    {
                        var target = r.Events.OfType<AttackRolled>().First().Target;
                        bool stood = r.Events.OfType<ForcedMoved>().Any(m => m.Moved == target);
                        Assert.True((shove is not null) == (stood && Expected(before, target, weapon, charge, left, counted: true).Contains(2)), at);
                        Assert.DoesNotContain(r.Events, e => e is ConditionApplied { ConditionId: Catalogue.Prone, Source: var by } && by == new EffectSource(H) && weapon != Mace);
                        Meet(shove is null ? "off turn, none" : $"off turn, {(shove.Success ? "won" : "lost")}");
                        if (shove is not null)
                        {
                            Assert.Equal(Squares(before, target, weapon, charge, shove.Success), r.Events.OfType<ForcedMoved>().First(m => m.Moved == target).Squares);
                        }
                    }
                    else
                    {
                        Assert.Null(shove);
                    }

                    // What the command leaves of the two: a mace's Topple counts whatever its save, a new round clears them all.
                    left &= shove is null;
                    foreach (var save in r.Events.OfType<SaveRolled>())
                    {
                        counted.Add(save.Target.Value);
                    }

                    if (r.State.Combat is { } fight && before.Combat is { } was)
                    {
                        if (fight.Round != was.Round)
                        {
                            counted.Clear();
                        }

                        left |= fight.CurrentUnit == H && was.CurrentUnit != H;
                        Assert.Equal(left ? 1 : 0, Pools.Current(Shipped, r.State, H, DrivePool));
                    }
                });
            }
        }

        // Coverage only: a change to the draws of the fights may move it.
        string told = string.Join("; ", met.Select(m => $"{m.Key}: {m.Value}"));
        Assert.True(met.Count == 11 && met.Values.All(n => n >= 5), told);
    }

    // What `charge`, taken by the hero on a hit of `target`, may ask, from the squares, the allowance and Topple's count. Press
    // pushes with every weapon, Empower with the warhammer alone.
    private static int[] Expected(GameState s, UnitId target, string weapon, string charge, bool left, bool counted)
    {
        if (!(charge == Press || (charge == Empower && weapon == MomentumKit.Warhammer)) || !left || GridPos.Distance(s.FindUnit(H)!.Pos, s.FindUnit(target)!.Pos) > 1)
        {
            return [0];
        }

        // A mace Topples whom it hits while the count is there, so it leaves the Shove none.
        bool prone = !counted && weapon != Mace && !Dungeon.Core.Conditions.Conditions.HoldsProne(s, target);
        var (n, free) = (Reach(s, target, weapon, charge), Free(s, target));
        return [0, .. prone ? [1] : Array.Empty<int>(), .. free >= n ? [2] : Array.Empty<int>()];
    }

    // How far the push goes: Press 1, a warhammer's 1 more unless a verb moved the target this round, and Empower makes that 2 alone.
    private static int Reach(GameState s, UnitId target, string weapon, string charge) =>
        charge == Empower || weapon == MomentumKit.Warhammer && !GameState.RoundMarked(s, target, RoundKeys.VerbMoved) ? 2 : 1;

    private static int Squares(GameState s, UnitId target, string weapon, string charge, bool farther) =>
        Math.Min(Free(s, target), Reach(s, target, weapon, charge) + (farther ? 1 : 0));

    // The free squares of the field of 7 by 3 straight away from the hero behind `target`.
    private static int Free(GameState s, UnitId target)
    {
        var (hero, at) = (s.FindUnit(H)!.Pos, s.FindUnit(target)!.Pos);
        var (dx, dy) = (Math.Sign(at.X - hero.X), Math.Sign(at.Y - hero.Y));
        for (int n = 0; ; n++)
        {
            at = new GridPos(at.X + dx, at.Y + dy);
            if (at.X is < 0 or > 6 || at.Y is < 0 or > 2 || s.UnitAt(at) is not null)
            {
                return n;
            }
        }
    }

    /// <summary>The preview shows the attack with every charge declined, so Drive Through changes nothing in it.</summary>
    [Theory]
    [InlineData(Longsword)]
    [InlineData(MomentumKit.Warhammer)]
    [InlineData(Greataxe)]
    public void The_preview_is_the_same_with_Drive_Through(string weapon)
    {
        string Shown(string? talent)
        {
            var preview = AbilityUse.Preview(Shipped, MomentumReplayTests.Start(weapon, 1, Made(talent)), H, "act.attack", new UnitsTarget([F]));
            Assert.Equal(CommandError.None, preview.Error); // two refusals would be equal too
            return System.Text.Json.JsonSerializer.Serialize(preview);
        }

        Assert.Equal(Shown(null), Shown(Drive));
    }
}
```

```diff
=== tests/Core.Tests/CompositeLockoutTests.cs
@@ -229,0 +230,59 @@
+    // Drive Through (M1-21d; VG 7.6): the foe felled by the Vanguard's Press lies where the push left it. On open floor that is
+    // outside the zone: it stands and goes, and there is no attack and no stop at all.
+    [Fact]
+    public void Prone_by_Drive_Through_on_open_floor_lies_outside_the_zone()
+    {
+        // It falls, and only then is pushed; the push provokes nothing and stops nobody.
+        var push = Felled();
+        var types = push.Events.Select(e => e.GetType()).ToList();
+        Assert.InRange(types.IndexOf(typeof(ConditionApplied)), 0, types.IndexOf(typeof(ForcedMoved)));
+        Assert.DoesNotContain(push.Events, e => e is OpportunityAttacked or MovementStopped);
+        var felled = push.State;
+        Assert.Equal(new GridPos(3, 1), felled.FindUnit(F)!.Pos);
+        Assert.False(Budget(felled, V).ReactionUsed || Budget(felled, F).Stopped);
+        Assert.True(Conditions.HoldsProne(felled, F));
+
+        var stood = Ok(Ok(felled, new EndTurnCommand(V)), new StandCommand(F));
+        var r = Step(R, stood, F, Direction.E);
+        Assert.True(r.Ok);
+        Assert.DoesNotContain(r.Events, e => e is OpportunityAttacked or MovementStopped);
+        Assert.Equal(new GridPos(4, 1), r.State.FindUnit(F)!.Pos);
+    }
+
+    // The same with a unit behind the foe, which keeps it in the zone: Prone, attacked and stopped as it leaves, it still has its
+    // action and its bonus action, stands, and is free on its next turn.
+    [Fact]
+    public void Prone_by_Drive_Through_in_the_zone_and_stopped_it_can_stand()
+    {
+        var felled = Felled(ToughFoe(4, 3, 1)).State;
+        Assert.Equal(new GridPos(2, 1), felled.FindUnit(F)!.Pos);
+
+        var s = Stopped(Ok(felled, new EndTurnCommand(V)), Direction.NE);
+
+        Assert.True(Conditions.HoldsProne(s, F));
+        Assert.Equal(["action", "bonus"], Legal(s).Select(a => a.Split(' ')[0]).Distinct());
+        s = Ok(s, new StandCommand(F));
+        Assert.False(Conditions.HoldsProne(s, F));
+        Assert.False(Budget(NextTurn(s), F).Stopped);
+    }
+
+    // V's turn over: F, exposed at (2,1), hit with Press and felled by the Shove of Drive Through.
+    private static StepResult Felled(params Unit[] others)
+    {
+        GameState Make(ulong seed)
+        {
+            var s = GameState.Create(Open, [PivotKit.Hero(DriveKit.Drive, TechniqueKit.Press), Acting(ToughFoe(3, 2, 1)), .. others], seed, hero: V);
+            return InFight(Give(Arm(R, s, V, "item.weapon.longsword"), F, AbilityFixtures.Exposed), V, F);
+        }
+
+        static StepResult Fell(GameState s)
+        {
+            var hit = Use(R, s, V, F);
+            return hit.State.Pending is { Kind: DecisionKind.OnHit }
+                ? MomentumKit.Answer(R, MomentumKit.Answer(R, hit.State, Resolution.Take).State, 1)
+                : hit;
+        }
+
+        return Fell(Make(SeedWhere(Make, Fell, r => Conditions.HoldsProne(r.State, F))));
+    }
+
```

- [ ] **Step 2: Run them.** They pass.

- [ ] **Step 3: Run the verification set.** Expected Core.Tests: **10,246**.

- [ ] **Step 4: Commit**

```bash
git add tests/Core.Tests/CompositeLockoutTests.cs tests/Core.Tests/DriveThroughReplayTests.cs
git commit -m "M1-21d: Drive Through's lockout row and whole fights"
```

---

### Task 7: The documents

*As built:* the documents are right where they differ from the texts below. Task 7 corrected five statements against the code (when the off-turn Shove comes, the fourth older test that changed, the carries to M1-21e, M2-04 and about `Taken`), and the final review four more.

**Files:**
- Modify: `content/README.md`, `docs/effects-vocabulary.md`, `docs/roadmap/README.md`, `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/m2-full-run.md`, `docs/superpowers/specs/2026-11-17-weapons-design.md`, `docs/superpowers/specs/2026-11-18-vanguard-class-design.md`

- [ ] **Step 1: Two table cells, by replacement.** Each old text occurs once in its file, inside a long table row.

`content/README.md`:

```diff
-`techniquePush`; elsewhere they load and do nothing |
+`techniquePush`; elsewhere they load and do nothing. `shove.free` acts (M1-21d) on any hit that pushes with a push so marked or with Empower on Push, whatever `trigger` says; of two talents with it the first acts |
```

`docs/effects-vocabulary.md`:

```diff
-no rule in play reads the other two until M1-21d and M1-21e act them. The
+since M1-21d it also reads `shove.free` on a talent (Drive Through, `FreeShove`: code too, which raises `turnAllowanceSpent` and `skillContested`); no rule in play reads `cost.free.empower` until M1-21e acts it. The
```

- [ ] **Step 2: Apply the rest.** The two `<!-- LEAD: … -->` marks in the notes are for the lead, the PR link and the final review: leave them. If a count in your build differs from the notes' "Test numbers", write yours. Done-when box 8 of M1-21 is ticked here, and no other.

```diff
=== docs/roadmap/README.md
@@ -4937 +4937 @@
-| VG 11, 12.1 | the M1 records but Onslaught's | the engine parts: M1-20b, 20c, 20d, 20e and 20f (built); the lockout rows (box 5): M1-20c (built), Drive Through's row: M1-21, the M2 rows: M2-04 |
+| VG 11, 12.1 | the M1 records but Onslaught's | the engine parts: M1-20b, 20c, 20d, 20e and 20f (built); the lockout rows (box 5): M1-20c (built), Drive Through's row: M1-21d (built), the M2 rows: M2-04 |
@@ -4964 +4964 @@
-- To M1-21: Drive Through and Pivot read `techniquePush`. [Pivot: built in M1-21c]
+- To M1-21: Drive Through and Pivot read `techniquePush`. [Pivot: built in M1-21c; Drive Through: in M1-21d]
@@ -5465 +5465 @@
-  M1-21, which builds that talent. The rows that need Square Up, the Redoubt, Topple II, Teetering, Earthshaker, Domino,
+  M1-21, which builds that talent [built in M1-21d]. The rows that need Square Up, the Redoubt, Topple II, Teetering, Earthshaker, Domino,
@@ -5489 +5489 @@
-| VG 12.1 | the invariant over the M1 conditions; the rows M1 can make today, row 1 for `leaveZone` | Drive Through's row: M1-21; the rest of row 1 and the other rows: M2-04 |
+| VG 12.1 | the invariant over the M1 conditions; the rows M1 can make today, row 1 for `leaveZone` | Drive Through's row: M1-21d (built); the rest of row 1 and the other rows: M2-04 |
@@ -5493 +5493 @@
-Carries, each also in its step: M1-20e (Prone by Empower on Topple; built); M1-21 (Drive Through's row, with a box);
+Carries, each also in its step: M1-20e (Prone by Empower on Topple; built); M1-21 (Drive Through's row, with a box; built);
@@ -5608 +5608 @@
-| VG 3.3 D1 | the mark's first reader, and the converse check | Pivot: M1-21c (built); Drive Through: M1-21d |
+| VG 3.3 D1 | the mark's first reader, and the converse check | Pivot: M1-21c (built); Drive Through: M1-21d (built) |
@@ -5787 +5787 @@
-line, Drive Through on Empower's pushes); M1-22 (a foe with a shield part in play and in a save, with a box); M1-24 (marks
+line, Drive Through on Empower's pushes [built in M1-21d]); M1-22 (a foe with a shield part in play and in a save, with a box); M1-24 (marks
@@ -5958 +5958 @@
-| VG 12.1 | the rows that M1's level-1 records can make | Drive Through's: M1-21; the M2 rows: M2-04 |
+| VG 12.1 | the rows that M1's level-1 records can make | Drive Through's: M1-21d (built); the M2 rows: M2-04 |
@@ -6079 +6079 @@
-   The rules come in M1-21c (Pivot, built) and M1-21d.
+   The rules come in M1-21c (Pivot, built) and M1-21d (Drive Through, built).
@@ -6105 +6105 @@
-7. `sharesToppleCount` is on `verb.topple`; a talent refuses it until Drive Through reads it.
+7. `sharesToppleCount` is on `verb.topple`; a talent refuses it until Drive Through reads it. [It does since M1-21d.]
@@ -6159,2 +6159,2 @@
-| VG 7.6 | the three level-2 records and their texts | the effects: M1-21b (Grim Resolve, built), M1-21c (Pivot, built), M1-21d (Drive Through); the menus of level 7 and 10, Low Cut: M2-04 |
-| VG 7.9 | two turn allowances; `TurnAllowanceNoDamage` | their use: M1-21d, M1-21e; the other allowances and the allow-list: M2-04 |
+| VG 7.6 | the three level-2 records and their texts | the effects: M1-21b (Grim Resolve, built), M1-21c (Pivot, built), M1-21d (Drive Through, built); the menus of level 7 and 10, Low Cut: M2-04 |
+| VG 7.9 | two turn allowances; `TurnAllowanceNoDamage` | their use: M1-21d (Drive Through, built), M1-21e; the other allowances and the allow-list: M2-04 |
@@ -6162 +6162 @@
-| VG 6.4 rule 6 | `sharesToppleCount` on Topple | on Drive Through: M1-21d; the other sources: M2-04 |
+| VG 6.4 rule 6 | `sharesToppleCount` on Topple | on Drive Through: M1-21d (built); the other sources: M2-04 |
@@ -6233,2 +6233,2 @@
-| VG 7.6 | Grim Resolve | Pivot: M1-21c (built); Drive Through: M1-21d; Grim Resolve II: M2-04 |
-| VG 7.9 | a turn allowance is held through its pick | its use: M1-21d, M1-21e |
+| VG 7.6 | Grim Resolve | Pivot: M1-21c (built); Drive Through: M1-21d (built); Grim Resolve II: M2-04 |
+| VG 7.9 | a turn allowance is held through its pick | its use: M1-21d (Drive Through, built), M1-21e |
@@ -6291,2 +6291,2 @@
-| VG 7.6 | Pivot on Press, rank I | a shift of 2 from rank II, and Pivot on Ram: M2-04; Drive Through: M1-21d |
-| VG 3.3 D1 | a second reader of `techniquePush` | Drive Through: M1-21d |
+| VG 7.6 | Pivot on Press, rank I | a shift of 2 from rank II, and Pivot on Ram: M2-04; Drive Through: M1-21d (built) |
+| VG 3.3 D1 | a second reader of `techniquePush` | Drive Through: M1-21d (built) |
@@ -6309,0 +6310,70 @@
+### M1-21d notes for owners
+
+M1-21d ([plan](../superpowers/plans/2026-12-31-m1-21d-drive-through.md)). PR: <!-- LEAD: PR link -->. It is the fourth of six PRs for M1-21.
+
+**What was built.** The talent Drive Through. Once per round, when a hero with it hits on its own turn and pushes the target
+with Press, or with Empower on a weapon with Push, the game asks whether the hit also Shoves it: no, for Prone, or for one
+square more. The Shove comes after the damage and before the push. On another unit's turn the hit Shoves for the square by
+itself, and nobody falls. **Nothing changes in play yet:** no hero reaches level 2 before M1-21f, so only tests hold the
+talent, and a hero without it plays as before. Done-when box 8 of M1-21 is ticked (Drive Through's Prone with Bar the Way).
+
+Rules 45; the save format stays at 31, so a save or a command log made under rules 44 still loads. A save goes on under the
+new rules. A log plays the same unless its hero holds Drive Through, which no run's hero does before M1-21f; for such a hero
+it plays differently, or stops at the first hit that now asks. Comparing rules versions is M1-33's.
+
+**Told to the owner, decided by the lead under the owner's standing delegation.** The points below and the plan calls are the
+lead's decisions. The owner has not ruled on them, and each can still be changed.
+1. **The player chooses what the Shove is for before it is rolled,** as with the two Shoves everybody has. The design says "on
+   a success, choose". A question after the roll would stop each such hit a third time.
+2. **The question comes after Press or Empower is paid for and before the damage,** as Pivot's does. If the damage then drops
+   the target, there is no Shove and the once-a-round use is kept; the Technique is spent. A Shove that is lost uses it up.
+3. **Only Shoves that can do something are listed.** Prone is left out on a target that is Prone already, that cannot fall, or
+   whose one Topple of the round is spent, and on a hit that is about to Topple it, as a mace's does. The square is left out
+   where the target cannot go farther and would not collide. If neither is left, the hit asks nothing.
+4. **The target must be next to the hero,** within the Shove's reach. A pike that hits from 2 squares away pushes without it.
+   So Empower on Receive never opens it, though the design counts its push: a Receive always hits at 2 squares or more.
+5. **With the starting warhammer the most is 3 squares:** Press 1, the Shove 1, the weapon 1; or Empower 2 and the Shove 1. The
+   Shove's square also lets an Empowered push collide, which alone it does not. A weapon with Heavy Push goes 3 already, so
+   it is offered Prone alone.
+6. **The strike that opens a fight counts as the hero's own turn,** so it may knock its target Prone before round 1. The use is
+   then gone for round 1 as well.
+7. **Off turn the Shove is automatic** wherever the policy pays for Press or Empower. By default it pays for neither. With Bar
+   the Way the foe is stopped where the longer push leaves it.
+
+Plan calls, in short (the plan gives the reasons):
+1. The question is Pivot's decision, `OnHitTalent`, with options 0 none, 1 Prone and 2 one square more; the save keeps its shape.
+2. The allowance is spent when the Shove is made, not when it is chosen, and `TurnAllowanceSpent` tells it.
+3. Topple's count is spent by a Shove for Prone that is won; one that is lost leaves it.
+4. Armour that stops one Prone (Unbowed) does not hide the option: it spends its charge.
+5. Low Stance hides the square, since no Shove pushes its wearer.
+6. The extra square stands before every part of a verb, so the cut to 3 takes the weapon's push first.
+7. The talent is found by the kind `shove.free`. A record with it needs a turn allowance, and only such a record may have
+   `sharesToppleCount`.
+8. If a hero ever had Pivot and Drive Through on one push, Pivot would ask and Drive Through not (M2-04).
+9. The preview is unchanged: it shows an attack with every charge declined.
+
+Behaviour changes: none for a hero without Drive Through. Every older test keeps its expected values, but for the version pin,
+Drive Through's row in `GrimResolveReplayTests` (no other pick acts) and its row in `PivotTests` (no other talent asks).
+
+Test numbers that moved: Core.Tests 10,160 → 10,246 (by task: 10,162, 10,166, 10,168, 10,226, 10,236, 10,246, 10,246);
+Analyzers.Tests 308, unchanged. New files: `AllowanceTests`, `DriveKit`, `DriveThroughTests`, `DriveThroughCleaveTests`,
+`DriveThroughOffTurnTests`, `DriveThroughReplayTests`. The content manifest hash moved with the talent's `sharesToppleCount`;
+the other two hashes and the name list did not.
+
+| Id | Built in M1-21d | Left |
+|---|---|---|
+| VG 7.6 | Drive Through on Press and on Empower's Push line | on Ram: M2-04 |
+| VG 7.9 | the first turn allowance that is spent | Practised Hand's: M1-21e; the others: M2-04 |
+| VG 6.4 rule 6 | `sharesToppleCount` on Drive Through; its part of the 3-square sum | the other sources and parts: M2-04 |
+| VG 12.1 | the row "Drive Through Prone + Bar the Way" | the M2 rows: M2-04 |
+
+Carries, each also in its step: M1-21e (`Allowances.Spend`; a free Empower may be asked about too); M1-21f (the card's
+text); M1-22 (which monsters can fall); M1-23 (the suggestion's price of each Shove); M1-25 (the question on screen, and a
+choice off turn); M1-30 (a push that stops short); M1-35 (what the options tell of a Hidden unit); M1-38 (the bot's answer);
+M2-04 (Ram, a longer Shove, two talents on one push, the other readers of the count); M2-23 (a saved question that the hit
+does not have).
+
+Final review: <!-- LEAD: outcome of the final review -->
+
+Next step after merge: M1-21e (Practised Hand).
+
@@ -6462 +6532 @@
-**Next step to start:** M1-21d, Drive Through, of [M1-21](m1-vertical-slice.md#m1-21-experience-and-levels-23), once M1-21c is merged.
+**Next step to start:** M1-21e, Practised Hand, of [M1-21](m1-vertical-slice.md#m1-21-experience-and-levels-23), once M1-21d is merged.
=== docs/roadmap/m1-vertical-slice.md
@@ -1550 +1550 @@
-      M1-21d; the other sources: M2-04];
+      M1-21d (built); the other sources: M2-04];
@@ -2972 +2972,2 @@
-  `wardensReach` never do, are M2-04's; Drive Through's row is M1-21's;
+  `wardensReach` never do, are M2-04's; Drive Through's row is M1-21's
+  [built in M1-21d];
@@ -3004 +3005,3 @@
-8). **M1-21e:** Practised Hand (boxes 9 and 10). **M1-21f:** experience,
+8; rules 45). [built in M1-21d,
+[plan](../superpowers/plans/2026-12-31-m1-21d-drive-through.md)]
+**M1-21e:** Practised Hand (boxes 9 and 10). **M1-21f:** experience,
@@ -3016,2 +3019,2 @@
-  M1-21a; the effects: M1-21d, M1-21c (Pivot, built) and M1-21b (Grim
-  Resolve, built);
+  M1-21a; the effects: M1-21d (Drive Through, built), M1-21c (Pivot,
+  built) and M1-21b (Grim Resolve, built);
@@ -3046 +3049 @@
-    and M1-21e]
+    (built) and M1-21e]
@@ -3050 +3053 @@
-    its reader, M1-21d. The record kind is not built: the counts stay
+    its reader, M1-21d (built). The record kind is not built: the counts stay
@@ -3090 +3093,3 @@
-  [Pivot: built in M1-21c; Drive Through: M1-21d; Practised Hand: M1-21e]
+  [Pivot: built in M1-21c; Drive Through: built in M1-21d, for Push's
+  line alone: a Receive always hits past the Shove's reach; Practised
+  Hand: M1-21e]
@@ -3132 +3137,2 @@
-  [Drive Through and the row: M1-21d; Practised Hand's policies: M1-21e]
+  [Drive Through and the row: built in M1-21d; Practised Hand's policies:
+  M1-21e]
@@ -3146 +3152 @@
-    built;
+    built; [built in M1-21d: `TalentRecordTests`, `DriveThroughTests`]
@@ -3160 +3166,2 @@
-    its own pick out of it; [Pivot's row went in M1-21c]
+    its own pick out of it; [Pivot's row went in M1-21c, Drive Through's
+    in M1-21d]
@@ -3178,0 +3186 @@
+    [built in M1-21d: `Resolution.TalentAsks`, which both read]
@@ -3180 +3188,5 @@
-    a weapon's own `onHit` charge cannot stand there;
+    a weapon's own `onHit` charge cannot stand there; [M1-21d: none ever
+    does. Neither talent asks about a push without the mark
+    `techniquePush` (`DriveThroughTests.Nothing_else_asks`), and
+    `content.VG33.TechniquePush` refuses the mark on the ability of a
+    property]
@@ -3185,0 +3198,14 @@
+- Carried from M1-21d:
+  - to M1-21e: `Allowances.Spend` pays an allowance, tells
+    `TurnAllowanceSpent` and charges it to an opener. Practised Hand's
+    goes through it, once it is sure that the free line acts;
+  - to M1-21e: at level 3 a hero may hold Drive Through and Practised
+    Hand. `Resolution.TalentAsks` reads the charge and not what paid, so
+    a free Empower on Push is asked about as a paid one is, and off turn
+    `FreeShove.OffTurn` follows it. The two allowances are two pools.
+    This step tests both on one hit;
+  - to M1-21e: `GrimResolveReplayTests` still has the row of the
+    subclass alone;
+  - to M1-21f: Drive Through's card text does not say that the player
+    chooses Prone or the square before the Shove is rolled; this step
+    rewords it, or relies on the question to say so.
@@ -3229,2 +3255,6 @@
-- [ ] The VG 12.1 row "Drive Through Prone + Bar the Way" is a passing
-  test in `CompositeLockoutTests` (carried from M1-20c).
+- [x] The VG 12.1 row "Drive Through Prone + Bar the Way" is a passing
+  test in `CompositeLockoutTests` (carried from M1-20c). [M1-21d:
+  `Prone_by_Drive_Through_on_open_floor_lies_outside_the_zone`,
+  `Prone_by_Drive_Through_in_the_zone_and_stopped_it_can_stand`; that no
+  reaction knocks Prone:
+  `DriveThroughOffTurnTests.No_reaction_fells_anybody`]
@@ -3477 +3507 @@
-does. The universal Shove's Prone (`act.shove_prone`) does not share it.
+does; since M1-21d a talent may too (Drive Through). The universal Shove's Prone (`act.shove_prone`) does not share it.
@@ -3481,0 +3512,7 @@
+Carried from M1-21d: Drive Through offers its Shove for Prone only where
+Prone would land (`FreeShove.Options` asks the condition pipeline), and
+none on a target more than one size larger than the hero. No M1
+condition blocks Prone, so a test condition stands for one. A monster
+that cannot be knocked Prone must be seen there: this step tests one if
+it ships one.
+
@@ -3644,0 +3682,6 @@
+- Carried from M1-21d: for a hero with Drive Through the same question
+  has the options 0 no Shove, 1 a Shove for Prone and 2 a Shove for one
+  square more (`FreeShove`). The party suggestion prices 1 and 2 by the
+  chance to win the Shove, and knows that the use comes back only at the
+  hero's next turn, and that Prone would spend Topple's count for the
+  round.
@@ -3966,0 +4010,10 @@
+- Carried from M1-21d: the question about Drive Through is the same
+  decision with other options (0 none, 1 Prone, 2 one square more). The
+  panel tells the two apart by the frame's `Candidate`, says that the
+  choice comes before the roll, shows the chance to win the Shove, and
+  says why an option is missing (Topple's count is spent, the target
+  cannot go farther). `Options` holds the values, and the answer gives
+  the place in the list: with Prone missing, option 2 is the second.
+  Once `ask` works off turn, a reaction may choose between the square
+  and none, never Prone (VG 6.4 rule 5). The log line of
+  `TurnAllowanceSpent` names the talent of the pool.
@@ -4172,0 +4226,5 @@
+- Carried from M1-21d: Drive Through offers one square more only where the
+  target would go farther or collide, so not where the push stops short
+  first; a target may still be Shoved Prone there. If Press is no longer
+  offered on such a target, that Shove goes with it, which this step
+  weighs beside Pivot's case above.
@@ -4525,0 +4584,2 @@
+- Carried from M1-21d: Drive Through's square more (`FreeShove.Options`)
+  tells of a Hidden unit in the same way, by being listed or missing.
@@ -4750 +4810,3 @@
-  fight waits for it. Option 0 is always there.
+  fight waits for it. Option 0 is always there. With Drive Through
+  (M1-21d) the options are other ones; the frame's `Candidate` names the
+  talent.
=== docs/roadmap/m2-full-run.md
@@ -410 +410,2 @@
-- No check asks a pick that names `cost.free.empower` or `shove.free` to spend a turn allowance, or two picks to spend
+- No check asks a pick that names `cost.free.empower` or `shove.free` to spend a turn allowance (since M1-21d the loader
+  asks it of a talent with `shove.free`), or two picks to spend
@@ -416 +417,2 @@
-  (`WeaponAttack.ToppleSave`). A second source of the count needs its own reader.
+  (`WeaponAttack.ToppleSave`). A second source of the count needs its own reader; Drive Through has one since M1-21d
+  (`FreeShove`).
@@ -438,0 +441,13 @@
+Carried from M1-21d:
+- Drive Through also follows Ram's push (VG 7.6): it reads the mark `techniquePush`, so Ram's push gets the mark or the
+  talent another way to see it. Ram's own Prone save shares the count with the Shove's Prone.
+- A hero may hold two level-2 talents once the camp or a later level gives one. With Pivot and Drive Through on one Press,
+  Pivot alone asks (`Resolution.TalentAsks`). VG 7.6 forbids neither beside the other, so this step adds a further question or
+  says why not. A frame names one talent.
+- The Shove has the universal Shove's range of 1 square. Whatever gives a Shove a longer reach also opens Drive Through on a
+  Receive's Empower line (`FreeShove`, `Pushes`), which M1 never needs.
+- The Shove is no Shove for `onShoveSuccess` (VG 7.6): it raises `SkillContested` as the universal one does, so the trigger
+  must tell the two apart. `TurnAllowanceSpent` comes just before it.
+- A Shove for Prone that is lost leaves Topple's count, and a Topple that is saved against spends it. If a second Prone source
+  shares the count, this step says which of the two it follows.
+
@@ -992,0 +1008,3 @@
+Carried from M1-21d: the same holds for a question about Drive Through. The answer throws if the allowance is spent, the target
+is out of the Shove's reach, or the options are others (`DriveThroughTests.A_forged_question_throws_at_the_answer`).
+
=== docs/superpowers/specs/2026-11-17-weapons-design.md
@@ -935 +935,3 @@
-   (Pivot, vanguard 7.6).
+   (Pivot, vanguard 7.6). **As built in M1-21d:** or a taken Press or
+   Empower on Push may ask whether the hit also Shoves the target (Drive
+   Through, vanguard 7.6), which it does after step 9, before step 10.
=== docs/superpowers/specs/2026-11-18-vanguard-class-design.md
@@ -1093,0 +1094,19 @@
+**As built in M1-21d** (`FreeShove`), Drive Through: once Press, or
+Empower on Push, is paid for, and before the damage, the hit asks: no
+Shove, a Shove for Prone, or a Shove for one square more. So the choice
+comes before the roll, as with the universal Shove, and not on a success.
+The target must be in that Shove's range, 1 square, and within its size
+limit; a Receive meets its target farther off, so its Empower line opens
+none. Prone is offered where it would land, where Topple's count is
+unspent, and where the hit has no Topple of its own to come; one square
+more where it takes the target farther or makes it collide, and not
+against Low Stance. With neither, nothing is asked. After the damage, on
+a target that stands, the allowance is spent and the Shove is rolled; a
+Prone that is won spends Topple's count; then the push follows. A
+Cleave's hit asks in the same way, from the same allowance. The strike
+that opens a fight asks too. On another unit's turn, where the policy
+pays for such a push, the hit makes the Shove for one square more by
+itself, wherever that square would be offered: the allowance is spent and
+the Shove is rolled as above, and never for Prone. Decided by the lead
+under the owner's standing delegation.
+
@@ -1254,0 +1274,3 @@
+**As built in M1-21d:** `Allowances.Spend` spends one and raises
+`TurnAllowanceSpent`; a spend on the strike that opens a fight also
+counts for its owner's first turn. Drive Through's is the first.
@@ -2345 +2367 @@
-| Composite-lockout test (classes 14) | 12.1 | Partly met: the M1 rows in M1-20c, and Prone by Empower on Topple in M1-20e (`CompositeLockoutTests`); Drive Through's row owed, M1-21; the rest owed, M2-04 |
+| Composite-lockout test (classes 14) | 12.1 | Partly met: the M1 rows in M1-20c, and Prone by Empower on Topple in M1-20e (`CompositeLockoutTests`); Drive Through's row in M1-21d; the rest owed, M2-04 |
@@ -2382 +2404,5 @@
-M1-21's; the rest of row 1 and the other rows are M2-04's.
+M1-21's; the rest of row 1 and the other rows are M2-04's. **As built in
+M1-21d:** the row "Drive Through Prone + Bar the Way". On open floor the
+push takes the foe out of the zone, so that no stop follows; where
+something blocks the push, the foe lies in the zone, may be stopped on
+its own turn, and can stand.
@@ -2446 +2472 @@
-`sharesToppleCount` is on `verb.topple`; Drive Through's comes with its
+`sharesToppleCount` is on `verb.topple`; Drive Through's came with its
```

- [ ] **Step 3: Check.** `grep -c "LEAD:" docs/roadmap/README.md` gives 2. `grep -rn "until M1-21d" docs content --include=*.md | grep -v plans` gives nothing. Every step named under "Carries" in the notes has its line in the two roadmap files.

- [ ] **Step 4: Run the verification set** and the name list. Expected Core.Tests: **10,246**.

- [ ] **Step 5: Commit**

```bash
git add content/README.md docs/effects-vocabulary.md docs/roadmap/README.md docs/roadmap/m1-vertical-slice.md docs/roadmap/m2-full-run.md docs/superpowers/specs/2026-11-17-weapons-design.md docs/superpowers/specs/2026-11-18-vanguard-class-design.md docs/superpowers/plans/2026-12-31-m1-21d-drive-through.md
git commit -m "M1-21d: the documents"
```
