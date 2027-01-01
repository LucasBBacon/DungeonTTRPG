# M1-21e Practised Hand Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** once per round, a hero with the Weaponmaster's Practised Hand takes a hit's Empower line without a Technique: by an answer of its own on the hero's turn, by itself on a Receive's hit.

**Architecture:** the landing of a hit is told what paid for its charge (`ChargePayer?`) in place of a flag `free`. A new `PractisedHand` finds the feature by its kind, says whether it may pay, and spends its turn allowance through `Allowances.Spend`. `NextOnHit` lists option 3 beside the paid take and the cash-in; `ContinueOnHit` takes it. Off the hero's turn `Struck` takes it before the policy for Techniques.

**Tech Stack:** C# 12 / .NET 8 (`src/Core`), xUnit (`tests/Core.Tests`). No content record and no Godot file changes.

**Base:** branch `m1-21e-practised-hand`, HEAD `7e9cda9` (`origin/main`). Rules 45 → **46** (Task 3; its text grows in Task 4). Save 31 → **32** (Task 2). `GenVersion` stays 1. Core.Tests 10,246 → **10,337**; Analyzers.Tests 308, unchanged.

**Prototype:** all of it was built in a scratch clone of `7e9cda9`, one commit a task, and the whole verification set was run on each. The test code and the document edits below are copied from those commits by script, and were applied again to the files of `7e9cda9` and compared with the prototype byte for byte. Every mutation in the tables was run on the full suite of its task's commit.

**One failure is not explained.** In a verification of an earlier build of Task 3, one of the 10,302 tests of Core.Tests failed, and the log did not keep its name. Sixteen further runs of the same commit passed, twelve of them two at a time. A review made 25 more with the names kept (6 under full CPU load, 3 in a series with the generators looping beside it) and all passed. The cause was not found. The failed run overlapped two mutation suites on the same machine. Nothing found points at the code of M1-21e. If a test fails for you once and then passes, keep the trx and report it.

**Spec** (under `docs/superpowers/specs/` unless said otherwise):

| Short | File | Sections |
|---|---|---|
| VG | `2026-11-18-vanguard-class-design.md` | 6.4 rules 3 and 5, 6.6, 6.7, 7.9, 7.12, 7.13, 8.1 |
| W | `2026-11-17-weapons-design.md` | 7.1, 7.2, 7.5 step 7 |
| CL | `2026-11-17-classes-concepts-design.md` | 3.4, 7.3, 8.3 |
| RM | `docs/roadmap/m1-vertical-slice.md` | M1-21, boxes 9 and 10 |

## Global Constraints

- **Analyzers DUN001-DUN012 and warnings are errors** in `src/Core`: no `float`/`double`/`decimal`, no `System.Random`, no `Dictionary` or `HashSet`, no `GetHashCode`, no signed `/`, ordinal string compares only, no `#pragma`. Every public member has an XML doc comment.
- **No feature, subclass or pool id in `src/Core`** for this feature: it is found by the kind `cost.free.empower`.
- **Nothing changes for a hero without the feature.** Every older test keeps its expected values, but for the edits listed in the tasks. If another one fails, stop and report.
- **A task that changes what a type or method does also corrects its XML summary and comments,** in the same commit. The steps name the ones that go stale, by the line before the task.
- **Experience, level-ups and the cards (M1-21f) are not built here.**
- **Diffs** have no context lines: each hunk gives the old lines, then the new. `===` names the file. Line numbers are those of the file before the task. A hunk `-N,0` has no old lines: its text goes directly after line N. A hunk `+N,0` only removes. Apply the hunks of a file from the last to the first.
- **Generated files are never edited by hand.** Never run a generator or a build while tests run in the same tree: the tests that scan `src/` then fail one at a time with an `IOException`.
- **At most two test suites run at a time on this machine,** counting those in other clones.
- **Never touch `dungeon-ttrpg/`,** above all `dungeon-ttrpg/addons/godot_ai`, which holds the user's uncommitted changes. Stage explicit paths only; never `git add -A`, `git add .` or `git commit -a`; never stash or restore. Never run `dotnet build-server shutdown`.
- British spelling, LF line endings. No text may say that the owner approved a point of this plan: write "decided by the lead under the owner's standing delegation".
- Every commit command below also takes a second `-m "Co-Authored-By: <your own model> <noreply@anthropic.com>"`.

### The verification set

Every task ends with this, from the repository root.

```bash
dotnet run --project src/Sim -- content-hashes      # the line below, in every task
dotnet run --project src/Sim -- stream-handles      # "Wrote StreamHandles.g.cs from 42 stream rows."
dotnet build Dungeon.sln                            # 0 Warning(s), 0 Error(s)
dotnet test tests/Core.Tests --no-build --logger "trx;LogFileName=core.trx" --results-directory <scratch folder>   # Failed: 0, Passed: <the task's count>
dotnet test tests/Analyzers.Tests --no-build        # Failed: 0, Passed: 308
grep -rnE "IsWalkable|CheckStep|\.Step\(" dungeon-ttrpg/scripts   # no output, exit code 1
dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental   # 0 Warning(s), 0 Error(s)
dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj             # must FAIL with "error DUN001"
```

Do not pipe the Core.Tests command through `tail`. If a test fails, keep the trx: it has the test's name, its message and its start time. The scratch folder lies outside the repository.

`Wrote ContentHashes.g.cs: manifest c58d84c42857b9d5ba735bcf1a88d7dc, display 5af657b9dd188146ec9fb7be77247aa4, genContent 364abe5305fcbf52c72a12bcc52ca201.` No task moves a hash. After the commit, run the two generators again, then `git diff --exit-code -- . ':!dungeon-ttrpg/addons/godot_ai'`: exit code 0. After Task 6 also `dotnet run --project src/Sim -- name-list`: "Wrote 2897 entries and 344 retired names to content/naming.", with no diff.

| After task | 1 | 2 | 3 | 4 | 5 | 6 |
|---|---|---|---|---|---|---|
| Core.Tests | 10,247 | 10,259 | 10,310 | 10,332 | 10,337 | 10,337 |

A **mutation check** makes one change to the code, sees tests fail, and undoes it. The counts are of failing test cases in the full suite; the named test must be among them. If your code reads differently from the quote, make the change that has the same effect and write down what you changed. A mutation that fails no test is reported, not dropped.

## Review Focus

| # | Failure | Test | Task |
|---|---|---|---|
| 1 | One hit spends two of Technique, Momentum and allowance, or none | `PractisedHandTests.Only_the_payer_taken_is_spent`, `It_takes_the_hits_one_place`, `A_weapons_own_charge_taken_leaves_it_unspent`; `PractisedHandReplayTests.The_payers_follow_the_rule` | 3, 5 |
| 2 | It works twice in a round, above all in round 1 after the strike that opened the fight, or does not come back | `PractisedHandTests.It_is_once_per_round_and_left_for_the_next_hit`, `The_openers_strike_spends_the_first_turns_allowance`; `PractisedHandOffTurnTests.The_next_own_turn_gives_it_back` | 3, 4 |
| 3 | It sets a Momentum, or cashes in or ends the one that is held | `PractisedHandTests.Taken_it_spends_the_allowance_and_applies_the_line`, `It_leaves_a_Momentum_held_against_another` | 3 |
| 4 | It is offered where the line does nothing or may not be paid for, so that the player wastes it | `PractisedHandTests.Where_the_line_does_nothing_it_is_not_offered`, `Only_the_feature_gives_it_and_only_for_a_payable_line` | 3 |
| 5 | With no Technique left the hit no longer asks, or the answer is read by its place in the list and not by its number | `PractisedHandTests.It_is_offered_for_Empower_while_the_allowance_is_left` | 3 |
| 6 | An opportunity attack takes it and pushes the foe that Bar the Way stops, or a reaction asks | `PractisedHandOffTurnTests.An_opportunity_attack_never_takes_it`, `A_Receive_takes_it_by_itself` | 4 |
| 7 | Off turn it takes the place of a charge that would have killed | `PractisedHandOffTurnTests.Only_a_charge_that_could_kill_goes_before_it` | 4 |
| 8 | A save at the question, or at Drive Through's after it, goes on as if a Technique had paid | `OnHitTalentFrameTests`, `PractisedHandReplayTests.A_fight_with_it_replays_and_survives_a_save_at_every_command` | 2, 5 |
| 9 | A Cleave's hit takes it, or is denied its own charge after a first hit that did | `PractisedHandCleaveTests` | 3 |
| 10 | A hero without the feature is asked, or plays differently | `PractisedHandTests.Only_the_feature_gives_it_and_only_for_a_payable_line`, `A_talent_with_the_kind_gives_nothing`, `The_preview_is_the_same_with_it`; `GrimResolveReplayTests.A_fight_without_Patch_Up_is_the_same_with_Grim_Resolve` | 3 |
| 11 | The rule about minions, which is the Receive's alone, takes the option away on the hero's own turn, or takes the line from an Elite or a Boss | `PractisedHandTests.On_the_own_turn_the_rank_of_the_target_does_not_matter`; `PractisedHandOffTurnTests.A_minion_is_not_worth_it` | 3, 4 |

## Plan calls

Every call is **decided by the lead under the owner's standing delegation**. The owner has ruled on none of them, and each can still be changed.

1. **The player's answer names the payer.** The step-7 question about Empower has the options 0 decline, 1 pay, 2 take for Momentum and 3 take with Practised Hand; those that can pay are listed, ascending. So 2 keeps the meaning it has in saves and tests since M1-20f, and the answer stays the place in the list. *If wrong:* one constant and the list.
2. **Save 32.** A saved question may list 3 and a saved frame may say `PractisedHand`; build 45 refuses the one and cannot read the other. Earlier steps moved the save for a new pending kind (versions 8 and 16) and for a new log command alone (22). M1-20d added a policy value without a move; this plan does not follow it, since an older build would then fail on a file that claims its version. The price: saves and command logs of version 31 are refused. *If wrong:* one number and one test.
3. **Rules 46,** once for the step: the same command on the same state now asks more, and a Receive may push.
4. **The allowance is spent at the take,** before Drive Through's question and the damage, as a Technique is. A target that falls uses it up. *If wrong:* `Spend` moves into the landing.
5. **It is offered only where the line would act** (`WeaponAttack.ChargeVoid`, as for a paid Empower) and where the line is `payable`. A crit asks as any hit does.
6. **It takes the hit's one place.** After it neither Hew, Press nor a weapon's charge is asked about; declining Empower goes on to them and keeps the allowance. Practised Hand never pays for Press or Hew (VG 8.1).
7. **Box 9's "on a Cleave's hit too"** is met so: a Cleave's hit has no verb, so no Empower line, and is never offered it; and a first hit that took it leaves the Cleave's hit its own place for a Technique or a cash-in, since that is another hit. So one attack may hold the free Empower and a paid Technique, on two units. The owner is told.
8. **The policies of VG 7.12 are in code,** not fields of the record: nothing else would read them, and M1-25 turns them into the player's setting. The Technique policy `OffTurnOnHit` does not touch them, so a hero on `never` still takes the free line on a Receive. *If wrong:* one condition in `OffTurnHand`.
9. **On an opportunity attack it is `never` for every line.** VG 7.12 names Push alone and gives no default for Cleave, Skewer or the rest. *If wrong:* one condition.
10. **On a Receive that a Technique policy would pay for too, Practised Hand goes first,** a weapon's own charge included, unless the policy is `ifKills` and has found a charge that could make the kill. The spec gives no order; free goes before paid, and "only to kill" keeps its meaning. *If wrong:* one condition in `Struck`.
11. **Not on a minion,** as VG 7.12 says. On shipped content the filter is never reached: `verb.receive`'s own policy passes minions over already. The test lifts that filter.
12. **Drive Through may follow it** on one own-turn hit, as it follows a paid Empower on Push. Each spends its own allowance. Off turn no Shove follows, since a Receive meets its target past the Shove's reach. Once M1-25 lets an opportunity attack take the line, the branch in `Struck` needs `FreeShove.OffTurn`; M1-25 and M2-04 have the carry. The Shove's square may make the push collide, which the free line alone never does (VG 6.4 rule 6, 8.1).
13. **The strike that opens a fight may take it,** and `Allowances.Spend` charges it to the opener, so round 1 has none left. The owner is told.
14. **The feature is found by its kind** (`cost.free.empower`), the class's features before the subclass's, and what it spends is that feature's pool. A talent with the kind gives nothing. Which of two such features acts is M2-04's to pin: no test has two.
15. **A load asks for a class behind option 3, and no more,** since it holds no rules. The rest of the first question is checked at the answer, which throws `InvalidOperationException`, as for a free take. At a talent's question after it the answer throws if `PractisedHand` stands beside a charge that is no Empower. That the feature is held and its allowance spent is trusted there; it decides only whether Momentum is given, and M2-23 has it. *If wrong:* one more check.
16. **`Queries.PractisedHandReady` says that the feature is held and its use left,** not that a hit could use it. The glint and the scorer need the first; the second depends on the target.
17. **The preview is unchanged:** it shows an attack with every charge declined, a Receive on the way included. `DecisionPanel` shows "Take" for option 3 until M1-25; no Godot file is changed.
18. **"Never on granted attacks" has nothing to test:** no effect of M1 grants an attack. M2-04 has the carry.

---

### Task 1: What paid for a charge

No behaviour changes: the flags `take` and `free` become one value.

**Files:**
- Modify: `src/Core/Abilities/Resolution.cs`, `src/Core/Abilities/MomentumRules.cs`, `src/Core/Engine/Engine.cs`
- Test: `tests/Core.Tests/HeldChargeTests.cs`, `tests/Core.Tests/MomentumSetTests.cs`, `tests/Core.Tests/OnHitDecisionTests.cs`, `tests/Core.Tests/PivotTests.cs`

**Interfaces:**
- Produces, all `internal static`: `ChargePayer? Resolution.PayerOf(int option)`; `(ImmutableArray<GameEvent> Events, GameState Next) Resolution.ContinueOnHit(RulesContext rules, GameState s, ChargePayer? payer)`, null for a decline; `GameState MomentumRules.Set(RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition? charge, ChargePayer? payer, ImmutableArray<GameEvent>.Builder events)`.
- Consumes: `ChargePayer { Paid, Momentum }`, `AbilityFrame.Payer`.

- [ ] **Step 1: Write the failing tests**

```diff
=== tests/Core.Tests/HeldChargeTests.cs
@@ -409 +409 @@
-        var e = Assert.Throws<InvalidOperationException>(() => Resolution.ContinueOnHit(R, broken, take));
+        var e = Assert.Throws<InvalidOperationException>(() => Resolution.ContinueOnHit(R, broken, take ? ChargePayer.Paid : null));
=== tests/Core.Tests/MomentumSetTests.cs
@@ -211 +211 @@
-        static (GameState Next, int Events) Set(GameState s)
+        static (GameState Next, int Events) Set(GameState s, ChargePayer? payer = ChargePayer.Paid)
@@ -214 +214 @@
-            return (MomentumRules.Set(R, s, H, F, R.Ability(Press), events), events.Count);
+            return (MomentumRules.Set(R, s, H, F, R.Ability(Press), payer, events), events.Count);
@@ -219,0 +220,4 @@
+
+        // Nor does one that something else paid for (VG 6.7: "never a free effect"), or a hit that names no payer.
+        Assert.Equal((fight, 0), Set(fight, ChargePayer.Momentum));
+        Assert.Equal((fight, 0), Set(fight, null));
=== tests/Core.Tests/OnHitDecisionTests.cs
@@ -399 +399 @@
-        var (events, next) = Resolution.ContinueOnHit(TurnPoolRules, asked, take: true);
+        var (events, next) = Resolution.ContinueOnHit(TurnPoolRules, asked, ChargePayer.Paid);
@@ -448,0 +449,9 @@
+    [Fact]
+    public void Each_option_names_its_payer()
+    {
+        Assert.Null(Resolution.PayerOf(Resolution.Decline));
+        Assert.Equal(ChargePayer.Paid, Resolution.PayerOf(Resolution.Take));
+        Assert.Equal(ChargePayer.Momentum, Resolution.PayerOf(Resolution.TakeFree));
+        Assert.Throws<InvalidOperationException>(() => Resolution.PayerOf(9));
+    }
+
@@ -474 +483 @@
-        Assert.Throws<InvalidOperationException>(() => Resolution.ContinueOnHit(R, broken, take));
+        Assert.Throws<InvalidOperationException>(() => Resolution.ContinueOnHit(R, broken, take ? ChargePayer.Paid : null));
=== tests/Core.Tests/PivotTests.cs
@@ -556 +556 @@
-        Assert.Contains("pending OnHit decision", Assert.Throws<InvalidOperationException>(() => Resolution.ContinueOnHit(R, second, take: true)).Message);
+        Assert.Contains("pending OnHit decision", Assert.Throws<InvalidOperationException>(() => Resolution.ContinueOnHit(R, second, ChargePayer.Paid)).Message);
```

- [ ] **Step 2: Run them.** The build fails: `PayerOf` does not exist, and `Set` takes no payer.

- [ ] **Step 3: The change.** `PayerOf` maps `Decline` to null, `Take` to `Paid`, `TakeFree` to `Momentum`, and throws `InvalidOperationException` ("An on-hit decision has no option {option}.") for another number. `Engine.ResolveOnHit` passes `Resolution.PayerOf(option)`. In `Resolution.cs`:
  - `ContinueOnHit` (l.355): `if (payer is not { } pays)` is the decline; `pays == ChargePayer.Momentum` cashes in; the frame of a talent's question gets `Payer = pays`.
  - `Finish` (l.542), `LandWeapon` (l.1648, default null) and `CleaveLanded` (l.2068) take `ChargePayer? payer` in the place of `bool free`. `ContinueOnTalent` passes `frame.Payer`, the off-turn landing in `Struck` (l.1609) `ChargePayer.Paid`, a hit without a charge null.
  - Both calls of `MomentumRules.Set` pass the charge and the payer; `Set` returns the state unchanged unless `payer` is `Paid`.

  Summaries and comments: `ContinueOnHit` (l.331, 339, 351), `Finish` (l.539), `LandWeapon` (l.1644), `CleaveLanded` (l.2065), `MomentumRules.Set` (l.49).

- [ ] **Step 4: Mutations**

| Break | Test that fails | Failing |
|---|---|---|
| `PayerOf(TakeFree)` is `Paid` | `OnHitDecisionTests.Each_option_names_its_payer` | 40 |
| `PayerOf(Decline)` is `Paid` | `OnHitDecisionTests.Each_option_names_its_payer` | 118 |
| `MomentumRules.Set` does not read the payer | `MomentumSetTests.It_is_given_only_in_a_fight_of_a_run_that_goes_on` | 20 |
| `ContinueOnTalent` passes `Paid`, not `frame.Payer` | `PivotTests.Press_taken_free_asks_too_and_gives_no_Momentum` | 6 |
| the frame of a talent's question always says `Paid` | `PivotTests.Press_taken_free_asks_too_and_gives_no_Momentum` | 6 |
| `CleaveLanded` gives `Set` the payer `Paid` | `MomentumCashInTests.A_Cleave_that_hits_the_target_may_cash_in` | 5 |
| the off-turn landing in `Struck` passes `Momentum` | none: `Set` gives nothing off the user's own turn, whatever paid | 0 |

- [ ] **Step 5: Run the verification set.** Expected Core.Tests: **10,247**.

- [ ] **Step 6: Commit**

```bash
git add src/Core/Abilities/MomentumRules.cs src/Core/Abilities/Resolution.cs src/Core/Engine/Engine.cs tests/Core.Tests/HeldChargeTests.cs tests/Core.Tests/MomentumSetTests.cs tests/Core.Tests/OnHitDecisionTests.cs tests/Core.Tests/PivotTests.cs
git commit -m "M1-21e: what paid for a charge, in place of a free flag"
```

---

### Task 2: The shape of the take, and save 32

**Files:**
- Modify: `src/Core/Abilities/AbilityFrame.cs`, `src/Core/Persistence/Snapshot.cs`, `src/Core/State/GameState.cs`
- Test: `tests/Core.Tests/OnHitFrameTests.cs`, `tests/Core.Tests/OnHitTalentFrameTests.cs`, `tests/Core.Tests/PersistenceTests.cs`

**Interfaces:**
- Produces: `ChargePayer { Paid, Momentum, PractisedHand }`; `Snapshot.CurrentVersion` is 32; an `OnHit` decision may list option 3.
- Consumes: `GameState.Ascends`.

- [ ] **Step 1: Write the failing tests**

```diff
=== tests/Core.Tests/OnHitFrameTests.cs
@@ -87,0 +88,18 @@
+    /// <summary>Every list of options that the first question may have loads as it was saved (M1-21e: 3 joins them).</summary>
+    [Theory]
+    [InlineData(0, 1)]
+    [InlineData(0, 2)]
+    [InlineData(0, 3)]
+    [InlineData(0, 1, 2)]
+    [InlineData(0, 1, 3)]
+    [InlineData(0, 2, 3)]
+    [InlineData(0, 1, 2, 3)]
+    public void Each_list_of_options_loads(params int[] options)
+    {
+        var s = OnHitPending();
+        var hero = s.FindUnit(H)! with { Class = new UnitClass("class.vanguard"), Momentum = new Momentum(F, Momentum.Fresh) };
+        s = s with { Units = s.Units.SetItem(0, hero), Pending = s.Pending! with { Options = [.. options] } };
+        AssertRoundTrips(s);
+        Assert.Equal(options, Snapshot.Load(Snapshot.Save(s)).Pending!.Options);
+    }
+
@@ -144,3 +162,6 @@
-        { "options out of order", "on-hit decision's options are [0, 1], [0, 2] or [0, 1, 2]" },
-        { "an unknown option", "on-hit decision's options are [0, 1], [0, 2] or [0, 1, 2]" },
-        { "a take without a decline", "on-hit decision's options are [0, 1], [0, 2] or [0, 1, 2]" },
+        { "options out of order", "on-hit decision's options are 0 (decline) and one or more of" },
+        { "an option twice", "on-hit decision's options are 0 (decline) and one or more of" },
+        { "a decline alone", "on-hit decision's options are 0 (decline) and one or more of" },
+        { "an unknown option", "on-hit decision's options are 0 (decline) and one or more of" },
+        { "a take without a decline", "on-hit decision's options are 0 (decline) and one or more of" },
+        { "Practised Hand without a class", "offers Practised Hand, but the user 1 has no class" },
@@ -182 +203,4 @@
-            "an unknown option" => Edit("\"options\":[0,1],", "\"options\":[0,3],"),
+            "an option twice" => Edit("\"options\":[0,1],", "\"options\":[0,1,1],"),
+            "a decline alone" => Edit("\"options\":[0,1],", "\"options\":[0],"),
+            "an unknown option" => Edit("\"options\":[0,1],", "\"options\":[0,4],"),
+            "Practised Hand without a class" => Edit("\"options\":[0,1],", "\"options\":[0,3],"),
=== tests/Core.Tests/OnHitTalentFrameTests.cs
@@ -42,0 +43 @@
+    [InlineData(false, ChargePayer.PractisedHand)]
@@ -147,3 +148,8 @@
-    /// <summary>A user that paid with Momentum may not hold one; one that paid the pool may, against any unit (VG 6.7).</summary>
-    [Fact]
-    public void A_Momentum_that_did_not_pay_may_be_held()
+    /// <summary>
+    /// A user that paid with Momentum may not hold one; one that paid the pool, or with Practised Hand, may, against any unit
+    /// (VG 6.7, 6.4 rule 3).
+    /// </summary>
+    [Theory]
+    [InlineData(ChargePayer.Paid)]
+    [InlineData(ChargePayer.PractisedHand)]
+    public void A_Momentum_that_did_not_pay_may_be_held(ChargePayer payer)
@@ -151 +157,2 @@
-        string json = Snapshot.Save(MomentumKit.Holding(Asked(), new Momentum(F, 2)));
+        var s = MomentumKit.Holding(Asked(), new Momentum(F, 2));
+        string json = Snapshot.Save(s with { Resolution = s.Resolution! with { Payer = payer } });
=== tests/Core.Tests/PersistenceTests.cs
@@ -77 +77 @@
-    public void The_save_version_is_thirty_one() => Assert.Equal(31, Snapshot.CurrentVersion);
+    public void The_save_version_is_thirty_two() => Assert.Equal(32, Snapshot.CurrentVersion);
```

- [ ] **Step 2: Run them.** The build fails: `ChargePayer` has no `PractisedHand`.

- [ ] **Step 3: The value and the checks.** `ChargePayer` gets `PractisedHand`, last. In `GameState.CheckResolution` (l.701) the three lists give way to one rule:

```csharp
        if (onHit && !talent && (!Ascends(pending!.Options) || pending.Options[^1] > 3))
```

  with the message "Invalid pending decision: an on-hit decision's options are 0 (decline) and one or more of 1 (take), 2 (take free) and 3 (take with Practised Hand), ascending." `CheckOnHit`, after its check of a free take (l.1006), refuses option 3 on a first question whose user has no class: "Invalid frame: the on-hit decision offers Practised Hand, but the user {id} has no class." The check of Momentum for option 2 stays, and reads option 2 alone. A frame paid with `PractisedHand` may stand beside a held Momentum; one paid with `Momentum` still may not.

  `Snapshot.CurrentVersion` is 32, with "Version 32 (M1-21e)" in its history (after l.57): what is new in the pending kind and in `payer`, and that no field is.

  Summaries and comments: `ChargePayer` (`AbilityFrame.cs` l.9); `DecisionKind` (`GameState.cs` l.254), `CheckResolution` (l.659, 700), the comment on a talent's options in `CheckOnHit` (l.999).

- [ ] **Step 4: Mutations**

| Break | Test that fails | Failing |
|---|---|---|
| option 3 is refused (`> 2`) | `OnHitFrameTests.Each_list_of_options_loads` | 5 |
| option 4 is accepted (`> 4`) | `OnHitFrameTests.Bad_OnHit_frames_are_format_errors` | 1 |
| the options need not ascend from 0 | `OnHitFrameTests.Bad_OnHit_frames_are_format_errors` | 3 |
| a user without a class may be offered option 3 | `OnHitFrameTests.Bad_OnHit_frames_are_format_errors` | 1 |

- [ ] **Step 5: Run the verification set.** Expected Core.Tests: **10,259**.

- [ ] **Step 6: Commit**

```bash
git add src/Core/Abilities/AbilityFrame.cs src/Core/Persistence/Snapshot.cs src/Core/State/GameState.cs tests/Core.Tests/OnHitFrameTests.cs tests/Core.Tests/OnHitTalentFrameTests.cs tests/Core.Tests/PersistenceTests.cs
git commit -m "M1-21e: the shape of Practised Hand's take; save 32"
```

---

### Task 3: On the hero's own turn; rules 46

**Files:**
- Create: `src/Core/Abilities/PractisedHand.cs`, `src/Core/Queries/PractisedHand.cs`, `tests/Core.Tests/HandKit.cs`, `tests/Core.Tests/PractisedHandTests.cs`, `tests/Core.Tests/PractisedHandCleaveTests.cs`
- Modify: `src/Core/Abilities/Resolution.cs`, `src/Core/Classes/EmpowerLine.cs`, `src/Core/Effects/RulesContext.cs`, `src/Core/Engine/Engine.cs`, `src/Core/Engine/Events.cs`, `src/Core/Run/Versions.cs`
- Test: `tests/Core.Tests/GrimResolveReplayTests.cs`, `tests/Core.Tests/MomentumClauseTests.cs`, `tests/Core.Tests/RunConfigTests.cs`

**Interfaces:**
- Consumes: `ChargePayer.PractisedHand`, `Resolution.PayerOf`, `Allowances.Spend(rules, s, unit, poolId, events)`, `Pools.CheckSpend`, `RulesContext.IsEmpower`, `RulesContext.FindEmpowerLine`, `ClassEffectKinds.EmpowerFree`.
- Produces: `internal static class PractisedHand` with `bool Ready(RulesContext rules, GameState s, UnitId user)`, `bool Pays(RulesContext rules, GameState s, UnitId user, AttackPlan plan, AbilityDefinition charge)` and `GameState Spend(RulesContext rules, GameState s, UnitId user, ImmutableArray<GameEvent>.Builder events)`; `internal const int Resolution.TakeWithHand = 3`; `internal IEnumerable<ClassFeature> RulesContext.FeaturesOf(Unit unit)`; `public static bool Queries.PractisedHandReady(RulesContext rules, GameState s, UnitId unit)`. `HandKit` for the tests of Tasks 4 and 5.

- [ ] **Step 1: Write the failing tests**

`tests/Core.Tests/HandKit.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Xunit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>What the Practised Hand tests share (M1-21e), on the scenes of <see cref="TechniqueKit"/> and the rules of <see cref="DriveKit"/>.</summary>
internal static class HandKit
{
    public const string Master = "subclass.vanguard.weaponmaster";
    public const string HandPool = "pool.practised_hand";
    public const string Onslaught = "ability.vanguard.onslaught";
    public const string Mace = "item.weapon.mace";
    public const string Pike = "item.weapon.pike";

    /// <summary>
    /// The level-3 Vanguard (unit 1, at (1,1)) with the Weaponmaster's Practised Hand, unless <paramref name="subclass"/> is null, and
    /// <paramref name="talent"/>, holding <paramref name="charges"/> and no other Technique.
    /// </summary>
    public static Unit Weaponmaster(string[] charges, string? talent = null, string? subclass = Master)
    {
        var made = ClassFixtures.Levelled(1, 1, 1, 3, talent, subclass);
        return made with
        {
            Abilities = [.. made.Abilities.Except([Hew, Press, Empower]).Concat(charges).Order(StringComparer.Ordinal)],
        };
    }

    /// <summary>
    /// The Weaponmaster on its turn against the foe at (2,1), with Empower alone and a warhammer (Push, whose line pushes 2) unless the
    /// arguments say otherwise.
    /// </summary>
    public static GameState Ready(
        ulong seed, string weapon = Warhammer, string[]? charges = null, string? talent = null, Unit? foe = null, Unit? third = null) =>
        Scene(seed, Weaponmaster(charges ?? [Empower], talent), weapon, foe, third);

    /// <summary>What the hero has left of Practised Hand's allowance: 1 or 0.</summary>
    public static long HandLeft(GameState s) => Pools.Current(D, s, H, HandPool);

    /// <summary><paramref name="s"/> with the hero's Practised Hand spent.</summary>
    public static GameState HandSpent(GameState s) => Pools.Spend(D, s, H, HandPool, 1).Next;

    /// <summary>
    /// <paramref name="s"/> in round 2, with the hero's Momentum of the turn before against <paramref name="target"/>: one turn end is
    /// left of it, so that a fresh one shows.
    /// </summary>
    public static GameState WithMomentum(GameState s, UnitId target) =>
        Holding(s with { Combat = s.Combat! with { Round = 2 } }, new Momentum(target, 1));

    /// <summary>The hero's three payers: its Techniques, its Momentum, and Practised Hand's allowance.</summary>
    public static (long Techniques, Momentum? Momentum, long Hand) Purse(GameState s) => (Left(s), Held(s), HandLeft(s));

    /// <summary>The first plain hit of the scenes <paramref name="make"/> builds, up to its first question or its end.</summary>
    public static StepResult HitOf(Func<ulong, GameState> make) => Strike(make(SeedWhere(make, Strike, PlainHit)));

    /// <summary>What the first question of <paramref name="r"/> is about and what it offers; null and none when it asks nothing.</summary>
    public static (string? Candidate, string Options) Question(StepResult r) =>
        r.State.Pending is { Kind: DecisionKind.OnHit } pending
            ? (r.State.Resolution!.Candidate, string.Join(',', pending.Options))
            : (null, "");

    /// <summary>The events that say what paid for a charge or came of it: costs, cash-ins, allowances and Momentum.</summary>
    public static GameEvent[] Payments(StepResult r) =>
        [.. r.Events.Where(e => e is AbilityCostPaid { AbilityId: Empower or Hew or Press } or TurnAllowanceSpent or MomentumCashedIn or MomentumGained)];

    /// <summary><paramref name="r"/>, then <paramref name="option"/> of the question it ends on. The events are both commands'.</summary>
    public static StepResult Then(StepResult r, int option)
    {
        var next = Answer(D, r.State, option);
        return new StepResult(next.State, [.. r.Events, .. next.Events], next.Error);
    }
}
```

`tests/Core.Tests/PractisedHandTests.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.HandKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Practised Hand on the hero's own turn (M1-21e Task 3; VG 8.1, 6.4 rule 3, 6.7): once per round a hit may take Empower with the
/// feature's turn allowance. The hero is unit 1 at (1,1), the foe unit 2, at (2,1) unless a test says otherwise. A Cleave's hit is in
/// <see cref="PractisedHandCleaveTests"/>.
/// </summary>
public class PractisedHandTests
{
    private static GameState Set(ulong seed, string charge, int spent, int? on, bool ready)
    {
        var s = Ready(seed, charges: [charge], third: ToughFoe(3, 6, 2));
        s = on is { } id ? WithMomentum(Spent(s, spent), new UnitId(id)) : Spent(s, spent);
        return ready ? s : HandSpent(s);
    }

    /// <summary>
    /// Option 3 stands on Empower alone and exactly while the allowance is left, whatever the Techniques and the Momentum say; it is
    /// enough by itself. What is asked loads as it was saved.
    /// </summary>
    [Theory]
    [InlineData(Empower, 0, null, true, "0,1,3")]
    [InlineData(Empower, 2, null, true, "0,3")]
    [InlineData(Empower, 0, 2, true, "0,1,2,3")]
    [InlineData(Empower, 2, 2, true, "0,2,3")]
    [InlineData(Empower, 0, 3, true, "0,1,3")]
    [InlineData(Empower, 0, null, false, "0,1")]
    [InlineData(Empower, 0, 2, false, "0,1,2")]
    [InlineData(Empower, 2, 2, false, "0,2")]
    [InlineData(Empower, 2, null, false, "")]
    [InlineData(Press, 0, null, true, "0,1")]
    [InlineData(Press, 0, 2, true, "0,1,2")]
    [InlineData(Press, 2, null, true, "")]
    [InlineData(Hew, 0, 2, true, "0,1")]
    [InlineData(Hew, 2, null, true, "")]
    public void It_is_offered_for_Empower_while_the_allowance_is_left(string charge, int spent, int? on, bool ready, string options)
    {
        var r = HitOf(seed => Set(seed, charge, spent, on, ready));
        Assert.Equal((options.Length == 0 ? null : charge, options), Question(r));
        Assert.Equal(StateDigest.Of(r.State), StateDigest.Of(Snapshot.Load(Snapshot.Save(r.State))));
    }

    /// <summary>Taken, it spends the allowance and nothing else, told before the damage, and the line acts as a paid one does.</summary>
    [Fact]
    public void Taken_it_spends_the_allowance_and_applies_the_line()
    {
        var asked = HitOf(seed => Ready(seed));
        var r = Answer(D, asked.State, Resolution.TakeWithHand);

        Assert.Equal(
            [
                typeof(DecisionResolved), typeof(TurnAllowanceSpent), typeof(DamageRolled), typeof(DamageDealt), typeof(UnitMoved), typeof(UnitMoved),
                typeof(ForcedMoved), typeof(EmpowerApplied), typeof(VerbFired), typeof(AbilityResolved),
            ],
            Types(r));
        Assert.Equal(new DecisionResolved(asked.State.Pending!.Id, H, Resolution.TakeWithHand), r.Events[0]);
        Assert.Equal(new TurnAllowanceSpent(H, HandPool), r.Events[1]);
        Assert.Contains(new EmpowerApplied(H, F, VerbIds.Push), r.Events);
        Assert.Equal((2, new GridPos(4, 1)), (Moved(r).Squares, r.State.FindUnit(F)!.Pos));
        Assert.Equal((2, null, 0), Purse(r.State));
        Assert.Null(r.State.Pending);
    }

    // Weapon, off hand, the foe's square, unit 3's: a scene for five of the lines that act on the hero's own turn.
    public static TheoryData<string, string, string?, int, int, int, int> Lines => new()
    {
        { VerbIds.Push, Warhammer, null, 2, 1, 6, 2 },
        { VerbIds.Topple, Mace, null, 2, 1, 6, 2 },
        { "verb.cleave", Greataxe, null, 2, 1, 0, 1 },
        { VerbIds.Lunge, "item.weapon.rapier", null, 2, 1, 6, 2 },
        { VerbIds.Nick, "item.weapon.dagger", "item.weapon.dagger", 2, 1, 3, 2 },
    };

    /// <summary>
    /// With each line the hit is the one that a paid Empower makes, from the same draws and to the same end: the two differ in what
    /// paid and in the Momentum that only a Technique gives.
    /// </summary>
    [Theory]
    [MemberData(nameof(Lines))]
    public void The_hit_is_the_one_a_paid_Empower_makes(string verb, string main, string? off, int fx, int fy, int xx, int xy)
    {
        static Unit Opponent(int id, int x, int y) => ToughFoe(id, x, y) with { Abilities = ["act.attack", "react.opportunity"] };
        GameState Make(ulong seed)
        {
            var s = GameState.Create(ClassFixtures.Field, [Weaponmaster([Empower]), Opponent(2, fx, fy), Opponent(3, xx, xy)], seed, hero: H);
            return InFight(Arm(D, s, H, main, off), H, F, X);
        }

        // The Cleave's second roll comes after the answer, so the scene is judged on the first command alone.
        var asked = HitOf(Make).State;
        Assert.Equal((Empower, "0,1,3"), (asked.Resolution!.Candidate, string.Join(',', asked.Pending!.Options)));
        var (paid, hand) = (Answer(D, asked, Resolution.Take), Answer(D, asked, Resolution.TakeWithHand));

        static string[] Bare(StepResult r) =>
            HeroReplayTests.Canon(r.Events.Where(e => e is not (DecisionResolved or AbilityCostPaid or TurnAllowanceSpent or MomentumGained))).ToArray();
        Assert.Contains(new EmpowerApplied(H, F, verb), hand.Events);
        Assert.Equal(Bare(paid), Bare(hand));
        Assert.Equal(paid.State.Rng, hand.State.Rng);
        Assert.NotEqual(asked.Rng, hand.State.Rng);
        Assert.Equal([typeof(AbilityCostPaid), typeof(MomentumGained)], Payments(paid).Select(e => e.GetType()));
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(hand));
        Assert.Equal((1, new Momentum(F, Momentum.Fresh), 1), Purse(paid.State));
        Assert.Equal((2, null, 0), Purse(hand.State));
    }

    /// <summary>
    /// Done-when box 10: with all three at hand, each answer spends its own alone, and Practised Hand leaves the Momentum held as it
    /// was, on this target or another.
    /// </summary>
    [Theory]
    [InlineData(Resolution.Decline, 2, 1, 1)]
    [InlineData(Resolution.Take, 1, 2, 1)]
    [InlineData(Resolution.TakeFree, 2, 0, 1)]
    [InlineData(Resolution.TakeWithHand, 2, 1, 0)]
    public void Only_the_payer_taken_is_spent(int option, long techniques, int turnEnds, long hand)
    {
        var asked = HitOf(seed => WithMomentum(Ready(seed), F));
        Assert.Equal((Empower, "0,1,2,3"), Question(asked));
        var r = Answer(D, Snapshot.Load(Snapshot.Save(asked.State)), option);
        Assert.Equal((techniques, turnEnds == 0 ? null : new Momentum(F, turnEnds), hand), Purse(r.State));
        Assert.Equal(Snapshot.Save(Answer(D, asked.State, option).State), Snapshot.Save(r.State));
    }

    [Fact]
    public void It_leaves_a_Momentum_held_against_another()
    {
        var r = Then(HitOf(seed => WithMomentum(Ready(seed, third: ToughFoe(3, 6, 2)), X)), Resolution.TakeWithHand);
        Assert.Equal((2, new Momentum(X, 1), 0), Purse(r.State));
    }

    /// <summary>
    /// Done-when box 9: it takes the hit's one place, so Hew and Press are not asked about after it. Declined, it is not spent, and the
    /// questions go on without it.
    /// </summary>
    [Fact]
    public void It_takes_the_hits_one_place()
    {
        var asked = HitOf(seed => Ready(seed, charges: [Empower, Hew, Press]));
        Assert.Equal((Empower, "0,1,3"), Question(asked));

        var taken = Then(asked, Resolution.TakeWithHand);
        Assert.Null(taken.State.Pending);
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(taken));

        var hew = Then(asked, Resolution.Decline);
        Assert.Equal((Hew, "0,1"), Question(hew));
        var press = Then(hew, Resolution.Decline);
        Assert.Equal((Press, "0,1"), Question(press));
        Assert.Equal((2, null, 1), Purse(press.State));
        var paid = Then(press, Resolution.Take);
        Assert.Equal((1, new Momentum(F, Momentum.Fresh), 1), Purse(paid.State));
    }

    /// <summary>A weapon's own charge is asked about first and takes the same one place, so Empower is not asked about after it.</summary>
    [Fact]
    public void A_weapons_own_charge_taken_leaves_it_unspent()
    {
        const string Thunderous = "ability.item.thunderous";
        var asked = HitOf(seed => Ready(seed, "item.weapon.thudding_greatclub"));
        Assert.Equal(Thunderous, asked.State.Resolution!.Candidate);
        Assert.DoesNotContain(Resolution.TakeWithHand, asked.State.Pending!.Options);
        var taken = Then(asked, Resolution.Take);
        Assert.Null(taken.State.Pending);
        Assert.Equal(1, HandLeft(taken.State));
        Assert.Equal((Empower, "0,1,3"), Question(Then(asked, Resolution.Decline)));
    }

    /// <summary>
    /// Once per round: a second attack in the turn is asked without it if the first took it, and with it if the first declined. It comes
    /// back at the hero's turn start, not at the foe's.
    /// </summary>
    [Fact]
    public void It_is_once_per_round_and_left_for_the_next_hit()
    {
        static bool Both(StepResult r) => r.Ok && r.Events.OfType<AttackRolled>().Count(a => a.Result is { Hit: true, Crit: false }) == 2;
        static StepResult Twice(GameState s, int first)
        {
            var hit = Strike(s);
            if (!PlainHit(hit))
            {
                return hit;
            }

            var r = Then(hit, first);
            var again = Engine.Apply(r.State, new UseAbilityCommand(H, Onslaught, new SelfTarget()), D);
            Assert.True(again.Ok, again.Error.ToString());

            // The push has moved the foe, so it is brought back beside the hero.
            var foe = again.State.FindUnit(F)!;
            var second = Strike(again.State with { Units = again.State.Units.Replace(foe, foe with { Pos = new GridPos(2, 1), RoundMarks = [] }) });
            return new StepResult(second.State, [.. r.Events, .. second.Events], second.Error);
        }

        StepResult Of(int first) => Twice(Ready(SeedWhere(seed => Ready(seed), s => Twice(s, first), Both)), first);
        Assert.Equal((Empower, "0,1"), Question(Of(Resolution.TakeWithHand)));
        Assert.Equal((Empower, "0,1,3"), Question(Of(Resolution.Decline)));

        var s = Then(HitOf(seed => Ready(seed)), Resolution.TakeWithHand).State;
        Assert.Equal(0, HandLeft(s));
        s = Engine.Apply(s, new EndTurnCommand(H), D).State;
        Assert.Equal((F, 0), (s.Combat!.CurrentUnit, HandLeft(s)));
        s = Engine.Apply(s, new EndTurnCommand(F), D).State;
        Assert.Equal((H, 1), (s.Combat!.CurrentUnit, HandLeft(s)));
    }

    /// <summary>
    /// It is offered only where the line would act, as a paid Empower is: not on a target too big to push, one that a verb has moved
    /// this round, a weapon without a line that acts, or a verb that was declined.
    /// </summary>
    [Fact]
    public void Where_the_line_does_nothing_it_is_not_offered()
    {
        Assert.Equal((Empower, "0,1,3"), Question(HitOf(seed => Ready(seed))));
        Assert.Equal((null, ""), Question(HitOf(seed => Ready(seed, foe: ToughFoe(2, 2, 1) with { Size = UnitSize.Huge }))));
        Assert.Equal((null, ""), Question(HitOf(seed => GameState.MarkRound(Ready(seed), F, RoundKeys.VerbMoved))));
        Assert.Equal((null, ""), Question(HitOf(seed => Ready(seed, Longsword))));

        static StepResult Declining(GameState s) => Engine.Apply(s, Command(H, F) with { DeclineVerb = true }, D);
        Assert.Equal((null, ""), Question(Declining(Ready(SeedWhere(seed => Ready(seed), Declining, PlainHit)))));
    }

    /// <summary>
    /// The feature gives it, by its record: a level-3 hero without the subclass has none, and a subclass whose feature names another
    /// kind gives none. (Its level cannot be told apart yet: the loader builds level 3 alone.) A line that is not payable is not taken with it (VG 8.1), though a Technique buys it.
    /// </summary>
    [Fact]
    public void Only_the_feature_gives_it_and_only_for_a_payable_line()
    {
        Assert.Equal((Empower, "0,1"), Question(HitOf(seed => Scene(seed, Weaponmaster([Empower], subclass: null), Warhammer))));

        static (string?, string) Asked(params (string File, Func<string, string> Edit)[] edits)
        {
            var rules = RulesOn(edits);
            StepResult Act(GameState s) => Use(rules, s, H, F);
            return Question(Act(Ready(SeedWhere(seed => Ready(seed), Act, PlainHit))));
        }

        const string PushLine = "\"tags\": [\"position\"], \"payable\": true, \"pushSquares\": [2]";
        Assert.Equal((Empower, "0,1,3"), Asked());
        Assert.Equal((Empower, "0,1"), Asked(Swap("classes/empower.json", PushLine, PushLine.Replace("true", "false", StringComparison.Ordinal))));
        Assert.Equal((Empower, "0,1"), Asked(Swap("classes/subclasses.json", "[\"cost.free.empower\"]", "[\"cost.free.momentum\"]")));
    }

    /// <summary>The kind acts on a feature, not on a talent (content/README.md).</summary>
    [Fact]
    public void A_talent_with_the_kind_gives_nothing()
    {
        const string Kinds = "[\"collision.enable\", \"forcedMovement.push\", \"shove.free\"]";
        var rules = RulesOn(Swap(
            "classes/talents.json", Kinds, Kinds.Replace("\"forcedMovement", "\"cost.free.empower\", \"forcedMovement", StringComparison.Ordinal)));
        GameState Make(ulong seed) => Scene(seed, Weaponmaster([Empower], Drive, subclass: null), Warhammer);
        StepResult Act(GameState s) => Use(rules, s, H, F);
        var s = Make(SeedWhere(Make, Act, PlainHit));
        Assert.False(Queries.PractisedHandReady(rules, s, H));
        Assert.Equal((Empower, "0,1"), Question(Act(s)));
    }

    /// <summary>What it spends is the pool that the feature's record names; Core knows no id.</summary>
    [Fact]
    public void It_spends_the_pool_that_the_feature_names()
    {
        var rules = RulesOn(Swap("classes/subclasses.json", "\"pool\": \"pool.practised_hand\"", "\"pool\": \"pool.drive_through\""));
        StepResult Act(GameState s) => Use(rules, s, H, F);
        var asked = Act(Ready(SeedWhere(seed => Ready(seed), Act, PlainHit)));
        Assert.Equal((Empower, "0,1,3"), Question(asked));
        Assert.Contains(new TurnAllowanceSpent(H, DrivePool), Answer(rules, asked.State, Resolution.TakeWithHand).Events);
    }

    /// <summary>The policy's nonMinion (VG 7.12) is for a Receive alone: on the hero's own turn the target's rank does not matter.</summary>
    [Theory]
    [InlineData(UnitRank.Minion)]
    [InlineData(UnitRank.Elite)]
    [InlineData(UnitRank.Boss)]
    public void On_the_own_turn_the_rank_of_the_target_does_not_matter(UnitRank rank) =>
        Assert.Equal((Empower, "0,1,3"), Question(HitOf(seed => Ready(seed, foe: ToughFoe(2, 2, 1) with { Rank = rank }))));

    /// <summary>A crit asks as any hit does.</summary>
    [Fact]
    public void A_crit_may_take_it()
    {
        static bool Crit(StepResult r) => r.Ok && Rolled(r).Crit;
        var r = Strike(Ready(SeedWhere(seed => Ready(seed), Strike, Crit)));
        Assert.Equal((Empower, "0,1,3"), Question(r));
        Assert.Equal((2, null, 0), Purse(Then(r, Resolution.TakeWithHand).State));
    }

    /// <summary>VG 8.1: "a hit whose verb (or bash Push) can fire". The bash of a shield takes Push's line.</summary>
    [Fact]
    public void The_shield_bash_takes_it()
    {
        static StepResult Bash(GameState s) => Use(D, s, H, F, AttackMode.Bash);
        static GameState Make(ulong seed) => InFight(
            Arm(D, Scene(seed, Weaponmaster([Empower]), null) with { Combat = null }, H, Longsword, "item.shield.shield"), H, F);
        var asked = Bash(Make(SeedWhere(Make, Bash, PlainHit)));
        Assert.Equal((Empower, "0,1,3"), Question(asked));

        var r = Then(asked, Resolution.TakeWithHand);
        Assert.Contains(new EmpowerApplied(H, F, VerbIds.Push), r.Events);
        Assert.Equal((2, null, 0), Purse(r.State));
        Assert.Equal(2, Moved(r).Squares);
    }

    /// <summary>
    /// The price is paid at the take, as a Technique is: a target that falls to the damage uses the allowance up, and the line does not act.
    /// </summary>
    [Fact]
    public void A_target_that_falls_uses_it_up()
    {
        var r = Then(HitOf(seed => Ready(seed, foe: ToughFoe(2, 2, 1) with { Hp = 1 }, third: ToughFoe(3, 6, 2))), Resolution.TakeWithHand);
        Assert.Null(r.State.FindUnit(F));
        Assert.Equal((2, null, 0), Purse(r.State));
        Assert.Empty(r.Events.OfType<EmpowerApplied>());
    }

    /// <summary>
    /// The strike that opens a fight may take it. The allowance is then spent for the hero's first turn as well, and back in round 2.
    /// </summary>
    [Fact]
    public void The_openers_strike_spends_the_first_turns_allowance()
    {
        static GameState Quiet(ulong seed) => Ready(seed) with { Combat = null };
        var asked = HitOf(Quiet).State;
        Assert.True(asked.Combat!.BeforeRound1);
        Assert.Equal([0, 1, 3], asked.Pending!.Options.ToArray());
        var s = Answer(D, asked, Resolution.TakeWithHand).State;
        Assert.Equal(Snapshot.Save(s), Snapshot.Save(Answer(D, Snapshot.Load(Snapshot.Save(asked)), Resolution.TakeWithHand).State));

        long[] left = [-1, -1, -1];
        while (s.Combat!.Round < 3)
        {
            if (s.Combat.HoldsTurn(H))
            {
                left[s.Combat.Round] = HandLeft(s);
            }

            s = Engine.Apply(s, new EndTurnCommand(s.Combat.CurrentUnit), D).State;
        }

        Assert.Equal([-1, 0, 1], left);
    }

    /// <summary>
    /// Beside Drive Through (VG 7.6), whose trigger is the push and not its price: the second question is asked after the allowance is
    /// spent, a save there goes on the same, and the two allowances are spent apart. No answer gives Momentum or ends the one held.
    /// </summary>
    [Theory]
    [InlineData(FreeShove.None)]
    [InlineData(FreeShove.Prone)]
    [InlineData(FreeShove.Farther)]
    public void Drive_Through_asks_after_it(int option)
    {
        var asked = Then(HitOf(seed => WithMomentum(Ready(seed, talent: Drive), F)), Resolution.TakeWithHand);
        Assert.Equal([0, 1, 2], Options(asked));
        Assert.Equal((Empower, ChargePayer.PractisedHand), (asked.State.Resolution!.Taken, asked.State.Resolution.Payer!.Value));
        Assert.Equal((2, new Momentum(F, 1), 0), Purse(asked.State));
        Assert.Equal(1, Allowance(asked.State));

        var loaded = Snapshot.Load(Snapshot.Save(asked.State));
        var (r, again) = (Answer(D, asked.State, option), Answer(D, loaded, option));
        Assert.Equal(HeroReplayTests.Canon([.. r.Events]), HeroReplayTests.Canon([.. again.Events]));
        Assert.Equal(Snapshot.Save(r.State), Snapshot.Save(again.State));
        Assert.Equal((2, new Momentum(F, 1), 0), Purse(r.State));
        Assert.Equal(option == FreeShove.None ? 1 : 0, Allowance(r.State));
        Assert.Equal(option == FreeShove.None ? [] : [new TurnAllowanceSpent(H, DrivePool)], Payments(r));
    }

    /// <summary>A saved question that a hand changed so that it still loads throws when 3 is answered.</summary>
    [Theory]
    [InlineData("the allowance spent")]
    [InlineData("no subclass")]
    [InlineData("another charge")]
    public void A_forged_question_throws_at_the_answer(string forged)
    {
        var s = HitOf(seed => Ready(seed, charges: [Empower, Press])).State;
        var hero = s.FindUnit(H)!;
        var bad = forged switch
        {
            "the allowance spent" => HandSpent(s),
            "no subclass" => s with { Units = s.Units.Replace(hero, hero with { Class = hero.Class! with { Subclass = null } }) },
            "another charge" => s with { Resolution = s.Resolution! with { Candidate = Press } },
            _ => throw new ArgumentException(forged),
        };

        var loaded = Snapshot.Load(Snapshot.Save(bad));
        var ex = Assert.Throws<InvalidOperationException>(() => Answer(D, loaded, Resolution.TakeWithHand));
        Assert.Contains("no Practised Hand ready", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// At Drive Through's question after it, a saved charge that a hand changed to Press throws: Practised Hand pays for Empower alone.
    /// The same question with the charge as it was taken goes on.
    /// </summary>
    [Fact]
    public void A_forged_charge_throws_at_the_second_question()
    {
        var asked = Then(HitOf(seed => Ready(seed, charges: [Empower, Press], talent: Drive)), Resolution.TakeWithHand).State;
        Assert.Equal(ChargePayer.PractisedHand, asked.Resolution!.Payer);
        Assert.True(Answer(D, asked, FreeShove.None).Ok);

        var loaded = Snapshot.Load(Snapshot.Save(asked with { Resolution = asked.Resolution with { Taken = Press } }));
        var ex = Assert.Throws<InvalidOperationException>(() => Answer(D, loaded, FreeShove.None));
        Assert.Contains("Practised Hand does not pay for", ex.Message, StringComparison.Ordinal);
    }

    /// <summary>The query reads the feature and its allowance, whatever the hero holds in its hand; it is false for everyone else.</summary>
    [Fact]
    public void The_query_says_when_it_is_ready()
    {
        var s = Ready(1, Longsword);
        Assert.True(Queries.PractisedHandReady(D, s, H));
        Assert.True(Queries.PractisedHandReady(D, s with { Combat = null }, H));
        Assert.False(Queries.PractisedHandReady(D, HandSpent(s), H));
        Assert.False(Queries.PractisedHandReady(D, Scene(1, Weaponmaster([Empower], subclass: null)), H));
        Assert.False(Queries.PractisedHandReady(D, s, F));
        Assert.False(Queries.PractisedHandReady(D, s, new UnitId(9)));
    }

    /// <summary>The preview shows the attack with every charge declined, so Practised Hand changes nothing in it.</summary>
    [Fact]
    public void The_preview_is_the_same_with_it()
    {
        static string Shown(GameState s)
        {
            var preview = AbilityUse.Preview(D, s, H, "act.attack", new UnitsTarget([F]));
            Assert.Equal(CommandError.None, preview.Error); // two refusals would be equal too
            return System.Text.Json.JsonSerializer.Serialize(preview);
        }

        Assert.Equal(Shown(HandSpent(Ready(1))), Shown(Ready(1)));
    }
}
```

`tests/Core.Tests/PractisedHandCleaveTests.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Xunit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.HandKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Practised Hand and a Cleave (M1-21e Task 3; VG 6.4 rule 3, W 7.5 step 12; Done-when box 9). The hero at (1,1) hits the foe (unit 2, at
/// (2,1)) with a greataxe and cleaves unit 3, at (0,1), which a Cleave reaches only with its Empower line. A Cleave's
/// hit has no verb, so no Empower line: it never takes Practised Hand.
/// </summary>
public class PractisedHandCleaveTests
{
    private static GameState Two(ulong seed) => Ready(seed, Greataxe, [Empower, Press], third: ToughFoe(3, 0, 1));

    private static StepResult Play(GameState s, int[] answers)
    {
        var r = Strike(s);
        foreach (int option in answers)
        {
            if (r.State.Pending?.Options.Contains(option) != true)
            {
                break;
            }

            r = Then(r, option);
        }

        return r;
    }

    // The first scene in which the answers lead to a hit on both, and its play.
    private static StepResult Both(params int[] answers)
    {
        static bool Hit(StepResult r, UnitId target) => r.Events.OfType<AttackRolled>().Any(a => a.Target == target && a.Result is { Hit: true, Crit: false });
        return Play(Two(SeedWhere(Two, s => Play(s, answers), r => r.Ok && Hit(r, F) && Hit(r, X))), answers);
    }

    /// <summary>
    /// Taken on the first hit, it buys the Cleave that the line gives. The Cleave's hit is another hit, with a place of its own: it asks
    /// about a paid Press, which sets its own Momentum.
    /// </summary>
    [Fact]
    public void Taken_on_the_first_hit_it_leaves_the_Cleaves_hit_its_own_place()
    {
        var asked = Both(Resolution.TakeWithHand);
        Assert.Equal((X, Press, "0,1"), (asked.State.Resolution!.Secondary!.Value, asked.State.Resolution.Candidate, string.Join(',', asked.State.Pending!.Options)));
        Assert.Equal((2, null, 0), Purse(asked.State));

        var r = Then(asked, Resolution.Take);
        Assert.Equal((1, new Momentum(X, Momentum.Fresh), 0), Purse(r.State));
        Assert.Equal([typeof(TurnAllowanceSpent), typeof(AbilityCostPaid), typeof(MomentumGained)], Payments(r).Select(e => e.GetType()));
    }

    /// <summary>Offered on the first hit, which pays a Technique, and still unspent, it is not offered on the Cleave's hit and stays left.</summary>
    [Fact]
    public void The_Cleaves_hit_is_never_offered_it()
    {
        var asked = Both(Resolution.Take);
        Assert.Equal((X, Press), (asked.State.Resolution!.Secondary!.Value, asked.State.Resolution.Candidate));
        Assert.Equal(["0,1,3", "0,1"], asked.Events.OfType<DecisionRequested>().Select(d => string.Join(',', d.Decision.Options)));
        Assert.Equal(1, HandLeft(asked.State));
        Assert.Equal(1, HandLeft(Then(asked, Resolution.Take).State));
    }

    /// <summary>A forged question that offers it on the Cleave's hit loads, and throws at the answer.</summary>
    [Fact]
    public void Forged_on_the_Cleaves_hit_it_throws()
    {
        var s = Both(Resolution.Take).State;
        var bad = s with { Resolution = s.Resolution! with { Candidate = Empower }, Pending = s.Pending! with { Options = [0, 3] } };
        var loaded = Snapshot.Load(Snapshot.Save(bad));
        Assert.Throws<InvalidOperationException>(() => Answer(D, loaded, Resolution.TakeWithHand));
    }
}
```

The older tests: the row of the subclass leaves `GrimResolveReplayTests`, since it acts now; the version pin; a comment.

```diff
=== tests/Core.Tests/GrimResolveReplayTests.cs
@@ -88,3 +88,3 @@
-    /// No pick does anything yet but Pivot, Drive Through and, on Patch Up, Grim Resolve: the fights of <see cref="MomentumReplayTests"/>, which ask every older
-    /// question about what a hero's class gives it, give the same commands, events and end for a hero with any other picks as for one of
-    /// its level without, the picks themselves apart: a level-3 hero with both, and a level-2 hero, which has a talent alone.
+    /// Grim Resolve does nothing but on Patch Up: the fights of <see cref="MomentumReplayTests"/>, which ask about what a hero's class gives
+    /// it, give the same commands, events and end for a hero with it as for one of its level without, the pick itself apart. The other three
+    /// picks each act in a fight.
@@ -93,3 +93,3 @@
-    [InlineData(3, Grim, Master)]
-    [InlineData(2, Grim, null)]
-    public void A_fight_without_Patch_Up_is_the_same_with_any_picks(int level, string talent, string? subclass)
+    [InlineData(3)]
+    [InlineData(2)]
+    public void A_fight_without_Patch_Up_is_the_same_with_Grim_Resolve(int level)
@@ -101 +101 @@
-            var picked = MomentumReplayTests.Play("item.weapon.longsword", seed, hero: ClassFixtures.Levelled(1, 1, 1, level, talent, subclass));
+            var picked = MomentumReplayTests.Play("item.weapon.longsword", seed, hero: ClassFixtures.Levelled(1, 1, 1, level, Grim));
@@ -106 +106 @@
-            var bare = hero with { Class = hero.Class! with { Talents = [], Subclass = null } };
+            var bare = hero with { Class = hero.Class! with { Talents = [] } };
=== tests/Core.Tests/MomentumClauseTests.cs
@@ -16,2 +16,2 @@
-/// target or a holder that is Downed, and a target that flees come with M2; Practised Hand comes with M1-21. That an
-/// incapacitated holder loses it is <see cref="MomentumEndTests.It_ends_when_its_holder_is_incapacitated"/>, since nothing on
+/// target or a holder that is Downed, and a target that flees come with M2; Practised Hand's, since M1-21e, are in
+/// <see cref="PractisedHandTests"/>. That an incapacitated holder loses it is <see cref="MomentumEndTests.It_ends_when_its_holder_is_incapacitated"/>, since nothing on
=== tests/Core.Tests/RunConfigTests.cs
@@ -200 +200 @@
-        Assert.Equal(45, RulesVersion.Current);
+        Assert.Equal(46, RulesVersion.Current);
```

- [ ] **Step 2: Run them.** The build fails: `Resolution.TakeWithHand` and `Queries.PractisedHandReady` do not exist.

- [ ] **Step 3: The feature.** `RulesContext.FeaturesOf(unit)`: the class's features up to the unit's level, then its picks' (`Classes.Picks(this, unit).FeaturesBy(level)`); empty for a unit without a class or whose class has no record. `HasFeatureKind` (l.801) reads it, with the same results as before. `PractisedHand`:
  - its pool is that of the first of `FeaturesOf` whose `EffectKinds` contain `ClassEffectKinds.EmpowerFree`;
  - `Ready`: the unit is in the state, has such a pool, and `Pools.CheckSpend(rules, s, user, pool, 1)` is `CommandError.None`;
  - `Pays`: `rules.IsEmpower(charge.Id)`, the plan has a verb whose `FindEmpowerLine` is `Payable`, and `Ready`. Whether the line acts is the caller's to ask;
  - `Spend`: `Allowances.Spend` with that pool.

  `Queries.PractisedHandReady` null-checks and returns `Ready`. Its summary says what it does not say (plan call 16).

- [ ] **Step 4: The question and the answer,** in `Resolution.cs`. `PayerOf` maps `TakeWithHand` to `ChargePayer.PractisedHand`. In `NextOnHit` (l.654) a third way to pay stands beside `paid` and `free`:

```csharp
            bool hand = PractisedHand.Pays(rules, s, user, plan, ability);
            if ((paid || free || hand) && !WeaponAttack.ChargeVoid(rules, s, user, target, attack, plan, ability))
```

  and the options are `Decline`, then `Take`, `TakeFree` and `TakeWithHand`, each if its way is open. In `ContinueOnHit`, between the cash-in and the paid branch (after l.407): with `ChargePayer.PractisedHand`, throw `InvalidOperationException` ("Unit {user} has no Practised Hand ready that takes \"{charge}\" on this hit.") unless `Pays`, then `Spend`. The rest of the hit is a paid Empower's: a talent's question, then the landing with the payer. In `ContinueOnTalent`, after the charge is found (after l.452), throw `InvalidOperationException` ("Practised Hand does not pay for \"{charge}\".") if `frame.Payer` is `PractisedHand` and the charge is not an Empower.

- [ ] **Step 5: The version.** `RulesVersion.Current` is 46. Its text, before "Version 45": "Version 46 (M1-21e): Practised Hand: once per round, a hit of a hero with it, on its own turn, may take Empower with the feature's turn allowance in place of a Technique, by an option of its own, where the weapon's line may be paid for and acts. It sets no Momentum and leaves the one that is held."

  Summaries and comments: `Use` (l.107: the options of the step-7 decision; 3 = take with Practised Hand), `ContinueOnHit` (l.347, 366), `ContinueOnTalent` (l.433: a charge that Momentum or Practised Hand took gives no Momentum, and Practised Hand's allowance was spent at the take; l.438: the new check), `EmpowerLine` (`EmpowerLine.cs` l.14: `Payable` is read by Practised Hand too), `NextOnHit` (l.622), `Suspend` (l.2308), `Engine.ResolveOnHit` (l.1844), `EmpowerApplied` (`Events.cs` l.191: what paid may be any of three events).

- [ ] **Step 6: Mutations**

| Break | Test that fails | Failing |
|---|---|---|
| `Pays` does not ask for Empower | `PractisedHandTests.It_takes_the_hits_one_place` | 8 |
| `Pays` does not read `Payable` | `PractisedHandTests.Only_the_feature_gives_it_and_only_for_a_payable_line` | 1 |
| `Ready` does not ask whether the allowance is left | `PractisedHandTests.It_is_once_per_round_and_left_for_the_next_hit` | 7 |
| `NextOnHit` does not ask when Practised Hand alone can pay | `PractisedHandTests.It_is_offered_for_Empower_while_the_allowance_is_left` | 1 |
| it is offered where the line would do nothing | `PractisedHandTests.Where_the_line_does_nothing_it_is_not_offered` | 1 |
| it is not listed beside the cash-in | `PractisedHandTests.Only_the_payer_taken_is_spent` | 9 |
| `ContinueOnHit` does not check `Pays` | `PractisedHandTests.A_forged_question_throws_at_the_answer` | 4 |
| the allowance is not spent | `PractisedHandTests.Taken_it_spends_the_allowance_and_applies_the_line` | 19 |
| the Technique is paid too | `PractisedHandTests.Only_the_payer_taken_is_spent` | 16 |
| a held Momentum is cashed in too | `PractisedHandTests.It_leaves_a_Momentum_held_against_another` | 5 |
| `MomentumRules.Set` acts for `PractisedHand` too | `PractisedHandTests.Taken_it_spends_the_allowance_and_applies_the_line` | 16 |
| `FeaturesOf` leaves out the subclass's | `PractisedHandTests.Only_the_feature_gives_it_and_only_for_a_payable_line` | 40 |
| `FeaturesOf` takes the class's features of every level | `MomentumSetTests.Only_a_class_with_the_feature_has_it` | 1 |
| the query does not read the allowance | `PractisedHandTests.The_query_says_when_it_is_ready` | 2 |
| a minion is not offered it on the own turn | `PractisedHandTests.On_the_own_turn_the_rank_of_the_target_does_not_matter` | 1 |
| a talent with the kind gives it | `PractisedHandTests.A_talent_with_the_kind_gives_nothing` | 1 |
| `Ready` knows the id `pool.practised_hand` alone | `PractisedHandTests.It_spends_the_pool_that_the_feature_names` | 1 |
| `ContinueOnTalent` does not ask for an Empower behind `PractisedHand` | `PractisedHandTests.A_forged_charge_throws_at_the_second_question` | 1 |

- [ ] **Step 7: Run the verification set.** Expected Core.Tests: **10,310**.

- [ ] **Step 8: Commit**

```bash
git add src/Core/Abilities/PractisedHand.cs src/Core/Abilities/Resolution.cs src/Core/Classes/EmpowerLine.cs src/Core/Effects/RulesContext.cs src/Core/Engine/Engine.cs src/Core/Engine/Events.cs src/Core/Queries/PractisedHand.cs src/Core/Run/Versions.cs tests/Core.Tests/GrimResolveReplayTests.cs tests/Core.Tests/HandKit.cs tests/Core.Tests/MomentumClauseTests.cs tests/Core.Tests/PractisedHandCleaveTests.cs tests/Core.Tests/PractisedHandTests.cs tests/Core.Tests/RunConfigTests.cs
git commit -m "M1-21e: Practised Hand on the hero's own turn; rules 46"
```

---

### Task 4: Off the hero's turn

**Files:**
- Create: `tests/Core.Tests/PractisedHandOffTurnTests.cs`
- Modify: `src/Core/Abilities/Resolution.cs`, `src/Core/Abilities/AbilityDefinition.cs`, `src/Core/Engine/Commands.cs`, `src/Core/State/GameState.cs`, `src/Core/Run/Versions.cs`

**Interfaces:**
- Consumes: `PractisedHand.Pays`, `PractisedHand.Spend`, `HandKit`, `Resolution.OffTurnCharge`.
- Produces: `private static AbilityDefinition? Resolution.OffTurnHand(RulesContext rules, GameState s, UnitId user, UnitId target, AbilityDefinition attack, AttackPlan plan, AttackRole role)`.

- [ ] **Step 1: Write the failing tests**

`tests/Core.Tests/PractisedHandOffTurnTests.cs`:

```csharp
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;
using static Dungeon.Core.Tests.DriveKit;
using static Dungeon.Core.Tests.HandKit;
using static Dungeon.Core.Tests.MomentumKit;
using static Dungeon.Core.Tests.TechniqueKit;
using static Dungeon.Core.Tests.WeaponFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// Practised Hand off the hero's turn (M1-21e Task 4; VG 7.12): on a Receive's hit it applies the line by itself, on a target that is no
/// minion; on an opportunity attack never. The hero (unit 1) stands at (1,1). With a pike it Receives the foe (unit 2) that steps from (4,1)
/// to (3,1), and the line pushes the foe back out.
/// </summary>
public class PractisedHandOffTurnTests
{
    private static GameState Entering(
        ulong seed, OnHitPolicy policy = OnHitPolicy.Never, string[]? charges = null, Unit? foe = null, string? talent = null, Unit? hero = null) =>
        InFight(Scene(seed, (hero ?? Weaponmaster(charges ?? [Empower], talent)) with { OffTurnOnHit = policy }, Pike, foe ?? ToughFoe(2, 4, 1)), F, H);

    private static StepResult Enter(GameState s) => Enter(D, s);

    private static StepResult Enter(RulesContext rules, GameState s) => Step(rules, s, F, Direction.W);

    private static bool Struck(StepResult r) => r.Events.OfType<AttackRolled>().Any() && PlainHit(r);

    // The first Receive of the scenes `make` builds that is a plain hit, or what `wanted` says.
    private static StepResult Received(Func<ulong, GameState> make, RulesContext? rules = null, Func<StepResult, bool>? wanted = null)
    {
        var r = Enter(rules ?? D, make(SeedWhere(make, s => Enter(rules ?? D, s), wanted ?? Struck)));
        Assert.Equal(AttackRole.Receive, r.Events.OfType<AttackDeclared>().Single().Role);
        Assert.Null(r.State.Pending);
        return r;
    }

    /// <summary>Under every policy for Techniques the Receive's hit takes it: no question, no Technique, no Momentum, and one that is held stays.</summary>
    [Theory]
    [InlineData(OnHitPolicy.Never)]
    [InlineData(OnHitPolicy.IfKills)]
    [InlineData(OnHitPolicy.Always)]
    public void A_Receive_takes_it_by_itself(OnHitPolicy policy)
    {
        var r = Received(seed => Entering(seed, policy, [Empower, Hew, Press]));
        Assert.Equal(
            [
                typeof(UnitMoved), typeof(ReactionTaken), typeof(AttackDeclared), typeof(AttackRolled), typeof(TurnAllowanceSpent), typeof(DamageRolled),
                typeof(DamageDealt), typeof(UnitMoved), typeof(ForcedMoved), typeof(EmpowerApplied),
            ],
            Types(r));
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(r));
        Assert.Contains(new EmpowerApplied(H, F, VerbIds.Receive), r.Events);
        Assert.Equal((1, new GridPos(4, 1)), (Moved(r).Squares, r.State.FindUnit(F)!.Pos));
        Assert.Equal((2, null, 0), Purse(r.State));

        var held = Received(seed => WithMomentum(Entering(seed, policy), F));
        Assert.Equal((2, new Momentum(F, 1), 0), Purse(held.State));
    }

    /// <summary>Once it is spent, on the hero's own turn before, the Receive is the policy's again: a Technique under always, nothing under never.</summary>
    [Theory]
    [InlineData(OnHitPolicy.Never, 2)]
    [InlineData(OnHitPolicy.Always, 1)]
    public void Spent_it_leaves_the_hit_to_the_policy(OnHitPolicy policy, long techniques)
    {
        var r = Received(seed => HandSpent(Entering(seed, policy)));
        Assert.Equal((techniques, null, 0), Purse(r.State));
        Assert.Empty(r.Events.OfType<TurnAllowanceSpent>());
        Assert.Equal(policy == OnHitPolicy.Always ? 1 : 0, r.Events.OfType<ForcedMoved>().Count());
    }

    /// <summary>It needs no Technique: with none left the Receive's hit takes it, under always too, whose own charge cannot be paid.</summary>
    [Fact]
    public void With_no_Technique_left_a_Receive_takes_it()
    {
        var r = Received(seed => Spent(Entering(seed, OnHitPolicy.Always), 2));
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(r));
        Assert.Equal((0, null, 0), Purse(r.State));
    }

    /// <summary>A crit takes it as any hit does.</summary>
    [Fact]
    public void A_Receive_that_crits_takes_it()
    {
        var r = Received(seed => Entering(seed), wanted: r => r.Events.OfType<AttackRolled>().Any() && Rolled(r).Crit);
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(r));
        Assert.Contains(new EmpowerApplied(H, F, VerbIds.Receive), r.Events);
    }

    /// <summary>
    /// Under ifKills a charge whose damage could make the kill goes first, and the allowance stays; where none could, Practised Hand takes
    /// the hit. Under always it goes before every charge, the killing one too: the free one first.
    /// </summary>
    [Fact]
    public void Only_a_charge_that_could_kill_goes_before_it()
    {
        // The pike deals 1d10 and 3, so at least 4; 15 HP is past its greatest and within that of Hew's die more.
        static Unit Weak() => ToughFoe(2, 4, 1) with { Hp = 15 };
        var kills = Received(seed => Entering(seed, OnHitPolicy.IfKills, [Empower, Hew], Weak()));
        Assert.Equal([typeof(AbilityCostPaid)], Payments(kills).Select(e => e.GetType()));
        Assert.Contains(Hew, Paid(kills));
        Assert.Equal((1, 1), (Left(kills.State), HandLeft(kills.State)));

        var cannot = Received(seed => Entering(seed, OnHitPolicy.IfKills, [Empower, Hew]));
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(cannot));

        var always = Received(seed => Entering(seed, OnHitPolicy.Always, [Empower, Hew], Weak()));
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(always));
        Assert.Equal(2, Left(always.State));
    }

    /// <summary>A weapon's own charge, which always would pay before Empower, stays too.</summary>
    [Fact]
    public void It_goes_before_a_weapons_own_charge()
    {
        const string KeepBackPike = "item.weapon.test_keep_back_pike";
        var rules = RulesContext.Create(
            ItemFixtures.RepositoryWith([EffectsEdit([]), .. PropertyFixtures.Notable(KeepBackPike, Pike, "common", "prop.keep_back")]),
            items: ItemFixtures.All);
        GameState Make(ulong seed)
        {
            var hero = Weaponmaster([Empower]) with { OffTurnOnHit = OnHitPolicy.Always };
            var s = Arm(rules, GameState.Create(ClassFixtures.Field, [hero, ToughFoe(2, 4, 1)], seed, hero: H), H, KeepBackPike);
            return InFight(Give(s, F, AbilityFixtures.Exposed), F, H);
        }

        var r = Received(Make, rules);
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(r));
        Assert.Empty(r.Events.OfType<ItemChargeSpent>());
        var spent = Received(seed => HandSpent(Make(seed)), rules);
        Assert.Single(spent.Events.OfType<ItemChargeSpent>());
    }

    /// <summary>
    /// An opportunity attack never takes it, whatever the line and the policy; the policy's Technique is paid as before. A foe that leaves
    /// is stopped where the weapon's own push puts it.
    /// </summary>
    [Theory]
    [InlineData(Warhammer, OnHitPolicy.Never, 2)]
    [InlineData(Warhammer, OnHitPolicy.IfKills, 2)]
    [InlineData(Warhammer, OnHitPolicy.Always, 1)]
    [InlineData(Greataxe, OnHitPolicy.Never, 2)]
    [InlineData(Greataxe, OnHitPolicy.Always, 1)]
    public void An_opportunity_attack_never_takes_it(string weapon, OnHitPolicy policy, long techniques)
    {
        // For the greataxe unit 3 stands at (0,1), where only Cleave's line reaches it.
        GameState Leaving(ulong seed) => InFight(
            Scene(seed, Weaponmaster([Empower]) with { OffTurnOnHit = policy }, weapon, third: weapon == Greataxe ? ToughFoe(3, 0, 1) : ToughFoe(3, 6, 2)), F, H, X);
        static StepResult Leave(GameState s) => Step(D, s, F, Direction.E);
        static bool First(StepResult r) => r.Events.OfType<AttackRolled>().FirstOrDefault()?.Result is { Hit: true, Crit: false };

        var r = Leave(Leaving(SeedWhere(Leaving, Leave, First)));
        Assert.Equal(AttackRole.Opportunity, r.Events.OfType<AttackDeclared>().First().Role);
        Assert.Equal((techniques, null, 1), Purse(r.State));
        Assert.Equal(policy == OnHitPolicy.Always ? 1 : 0, r.Events.OfType<EmpowerApplied>().Count());
        Assert.Single(r.Events.OfType<MovementStopped>());
    }

    /// <summary>
    /// Not on a minion (VG 7.12, nonMinion). The shipped Receive never answers one, so the verb's own filter is lifted here.
    /// </summary>
    [Theory]
    [InlineData(UnitRank.Minion, 1)]
    [InlineData(UnitRank.Standard, 0)]
    [InlineData(UnitRank.Elite, 0)]
    [InlineData(UnitRank.Boss, 0)]
    public void A_minion_is_not_worth_it(UnitRank rank, long left)
    {
        var rules = RulesOn(("items/verbs.json", UnfilteredReceive));
        var r = Received(seed => Entering(seed, foe: ToughFoe(2, 4, 1) with { Rank = rank }), rules);
        Assert.Equal(left, HandLeft(r.State));
        Assert.Equal(1 - left, r.Events.OfType<EmpowerApplied>().Count());
    }

    // The verbs with the filter of verb.receive's policy taken off.
    private static string UnfilteredReceive(string text)
    {
        int at = text.IndexOf("\"nonMinion\"", text.IndexOf("\"verb.receive\"", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.True(at > 0);
        return text[..at] + "\"none\"" + text[(at + "\"nonMinion\"".Length)..];
    }

    /// <summary>
    /// It is not spent where the line would not act (the entrant has been moved by a verb this round), where the line is not payable, by a
    /// hero without the subclass, or by one that holds no Empower.
    /// </summary>
    [Fact]
    public void Where_it_may_not_pay_it_is_kept()
    {
        void Kept(Func<ulong, GameState> make, RulesContext? rules = null)
        {
            var r = Received(make, rules);
            Assert.Empty(Payments(r));
            Assert.Empty(r.Events.OfType<ForcedMoved>());
        }

        const string ReceiveLine = "\"payable\": true, \"pushSquares\": [1]";
        Kept(seed => GameState.MarkRound(Entering(seed), F, RoundKeys.VerbMoved));
        Kept(seed => Entering(seed), RulesOn(Swap("classes/empower.json", ReceiveLine, ReceiveLine.Replace("true", "false", StringComparison.Ordinal))));
        Kept(seed => Entering(seed, hero: Weaponmaster([Empower], subclass: null)));
        Kept(seed => Entering(seed, charges: [Hew, Press]));
    }

    /// <summary>An entrant that falls is pushed nowhere, and the allowance is used up, as a Technique would be.</summary>
    [Fact]
    public void An_entrant_that_falls_uses_it_up()
    {
        var r = Received(seed => Entering(seed, foe: ToughFoe(2, 4, 1) with { Hp = 1 }));
        Assert.Null(r.State.FindUnit(F));
        Assert.Equal((2, null, 0), Purse(r.State));
        Assert.Empty(r.Events.OfType<EmpowerApplied>());
    }

    /// <summary>With Drive Through beside it, the Receive's push gets no Shove, and that allowance stays (VG 7.6: a Receive hits past its reach).</summary>
    [Fact]
    public void Drive_Through_does_not_follow_a_Receive()
    {
        var r = Received(seed => Entering(seed, talent: Drive));
        Assert.Equal([new TurnAllowanceSpent(H, HandPool)], Payments(r));
        Assert.Equal((1, 0), (Allowance(r.State), HandLeft(r.State)));
        Assert.Empty(r.Events.OfType<SkillContested>());
    }

    /// <summary>What the Receive spends is back at the hero's turn, so a round may see it once off the turn and once on the next.</summary>
    [Fact]
    public void The_next_own_turn_gives_it_back()
    {
        var s = Received(seed => Entering(seed)).State;
        Assert.Equal(0, HandLeft(s));
        s = Engine.Apply(s, new EndTurnCommand(F), D).State;
        Assert.Equal((H, 1), (s.Combat!.CurrentUnit, HandLeft(s)));
    }
}
```

- [ ] **Step 2: Run them.** They build. Those in which a Receive spends the allowance fail.

- [ ] **Step 3: The policies.** `OffTurnHand` returns null unless `role` is `AttackRole.Receive` and the target's rank is not `UnitRank.Minion`; else the first ability the user holds for which `PractisedHand.Pays` holds and `WeaponAttack.ChargeVoid` does not. In `Struck` (l.1654), where `OffTurnCharge` was asked and taken in one:

```csharp
        var wanted = OffTurnCharge(rules, s, use.User, target, use.Ability, plan, role, result.Crit);
        if (OffTurnHand(rules, s, use.User, target, use.Ability, plan, role) is { } empower
            && (wanted is null || s.FindUnit(use.User)!.OffTurnOnHit != OnHitPolicy.IfKills))
        {
            s = PractisedHand.Spend(rules, s, use.User, events);
            return LandWeapon(rules, s, use, target, plan, result, events, empower, ChargePayer.PractisedHand);
        }

        if (wanted is var (charge, grantor))
```

  The text of version 46 goes on, after "held.": "Off its turn a Receive's hit on a foe that is no minion takes it by itself, before the policy pays for a charge, unless that is ifKills and the charge could make the kill; an opportunity attack never does."

  Summaries and comments in `Resolution.cs`: `NextOnHit` (l.650), `Opportunity` (l.891: it never pays there), `Receive` (l.957: it does, under any policy), `ReactionAttack` (l.1002), the comment above `Struck` (l.1610); `OnHitPolicy` (`AbilityDefinition.cs` l.285: Practised Hand has policies of its own); `SetOnHitPolicyCommand` (`Commands.cs` l.63) and `Unit.OffTurnOnHit` (`GameState.cs` l.50): Practised Hand's free line on a Receive does not follow this policy. The new branch in `Struck` says that no Shove follows, and what M1-25 must add.

- [ ] **Step 4: Mutations**

| Break | Test that fails | Failing |
|---|---|---|
| any off-turn attack takes it | `PractisedHandOffTurnTests.An_opportunity_attack_never_takes_it` | 5 |
| a minion is no exception | `PractisedHandOffTurnTests.A_minion_is_not_worth_it` | 1 |
| it goes before a charge that `ifKills` chose | `PractisedHandOffTurnTests.Only_a_charge_that_could_kill_goes_before_it` | 1 |
| any charge the policy pays for goes before it | `PractisedHandOffTurnTests.It_goes_before_a_weapons_own_charge` | 3 |
| the allowance is not spent | `PractisedHandOffTurnTests.A_Receive_takes_it_by_itself` | 13 |
| `ChargeVoid` is not asked | `PractisedHandOffTurnTests.Where_it_may_not_pay_it_is_kept` | 1 |
| the hit lands without the line | `PractisedHandOffTurnTests.A_Receive_takes_it_by_itself` | 7 |
| the landing is told `Paid` | none: `Set` gives nothing off the user's own turn, whatever paid | 0 |
| only a target of rank Standard is worth it | `PractisedHandOffTurnTests.A_minion_is_not_worth_it` | 2 |

- [ ] **Step 5: Run the verification set.** Expected Core.Tests: **10,332**.

- [ ] **Step 6: Commit**

```bash
git add src/Core/Abilities/AbilityDefinition.cs src/Core/Abilities/Resolution.cs src/Core/Engine/Commands.cs src/Core/Run/Versions.cs src/Core/State/GameState.cs tests/Core.Tests/PractisedHandOffTurnTests.cs
git commit -m "M1-21e: Practised Hand off the hero's turn, on a Receive alone"
```

---

### Task 5: Whole fights

Tests alone: the fights and random answers of `MomentumReplayTests`, played by a hero of level 3 with the subclass and Drive Through. One test replays them and cuts a save before every command; the other holds every spend, every offer and every Receive against the rules written again from the events and the field.

**Files:**
- Create: `tests/Core.Tests/PractisedHandReplayTests.cs`

**Interfaces:**
- Consumes: `MomentumReplayTests.Play`, `MomentumReplayTests.Start`, `HeroReplayTests.Canon`, `HandKit`, `DriveKit`.

- [ ] **Step 1: Write the tests**

`tests/Core.Tests/PractisedHandReplayTests.cs`:

```csharp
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

namespace Dungeon.Core.Tests;

/// <summary>
/// Practised Hand in whole fights (M1-21e Task 5): those of <see cref="MomentumReplayTests"/>, on shipped content, with a level-3 hero that
/// has the subclass and Drive Through.
/// </summary>
public class PractisedHandReplayTests
{
    private static readonly RulesContext Shipped = ClassFixtures.Rules;

    private static Unit Made(string? subclass = Master) => ClassFixtures.Levelled(1, 1, 1, 3, Drive, subclass);

    private static MomentumReplayTests.Played Play(string weapon, ulong seed, Action<GameState, StepResult>? look = null) =>
        MomentumReplayTests.Play(weapon, seed, look, Made());

    private static bool Spends(IEnumerable<GameEvent> events) => events.Contains(new TurnAllowanceSpent(H, HandPool));

    /// <summary>
    /// For a weapon of each kind, the first fight in which Practised Hand is taken by an answer, and for the warhammer Drive Through is then
    /// asked about and Shoves; for the pike the first in which a Receive takes it. The log replays to the same bytes, and so does the fight
    /// saved and loaded before any one of its commands, those at a question that offers it among them.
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
                taken |= Spends(r.Events) && (weapon == Pike || before.Pending is not null);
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

        int cuts = 0;
        for (int cut = 0; cut < played.Commands.Count; cut++)
        {
            var (s, events) = (start, new List<GameEvent>());
            for (int i = 0; i < played.Commands.Count; i++)
            {
                cuts += i == cut && (s.Pending?.Options.Contains(Resolution.TakeWithHand) == true || s.Resolution?.Payer == ChargePayer.PractisedHand) ? 1 : 0;
                var r = Engine.Apply(i == cut ? Snapshot.Load(Snapshot.Save(s)) : s, played.Commands[i], Shipped);
                Assert.True(r.Ok, $"{weapon}, cut {cut}, command {i}: {r.Error}");
                events.AddRange(r.Events);
                s = r.State;
            }

            Assert.Equal(HeroReplayTests.Canon(played.Events), HeroReplayTests.Canon(events));
            Assert.Equal(Snapshot.Save(played.Final), Snapshot.Save(s));
        }

        Assert.True(weapon == Pike || cuts > 0, "no cut at a question that offers it or after it");
    }

    /// <summary>
    /// Whatever is answered, over 1,000 seeds of the warhammer, 300 of the greataxe and 2,000 of the pike, whose Receives are rare,
    /// under every policy: what the hero has left of its Techniques and its allowance is what these rules say, kept here from the
    /// events and the squares of the open field alone. A hit has at most one payer. On the hero's turn the warhammer's Empower is
    /// asked about exactly where its line acts and something can pay for it, with option 3 exactly while the allowance is left; only
    /// that answer spends it, and it neither gives Momentum nor ends one, but for a target that falls. Off the turn a Receive's hit
    /// takes it exactly where it is left and the line acts, but for a hit that ifKills paid for; an opportunity attack never does.
    /// No Cleave's hit is offered it. Each case is met.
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
                var (left, paid) = (true, 0);
                Play(weapon, seed, (before, r) =>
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

                    if (answer == Resolution.TakeWithHand)
                    {
                        // Up to the next attack roll, the Cleave's, no Momentum is given; the one held stays unless its target fell.
                        var hit = before.Resolution!.Locked[before.Resolution.Index];
                        var mine = r.Events.TakeWhile(e => e is not AttackRolled).ToArray();
                        Assert.DoesNotContain(mine, e => e is MomentumGained or MomentumCashedIn);
                        var was = before.FindUnit(H)!.Momentum;
                        Assert.Equal(was is { } m && r.State.FindUnit(m.Target) is null ? null : was, r.State.FindUnit(H)!.Momentum);
                        Meet(was is null ? "taken" : was.Target == hit ? "taken on the Momentum target" : "taken beside another Momentum");
                    }

                    if (!own && r.Events.OfType<AttackDeclared>().FirstOrDefault(a => a.Source == H) is { } strike
                        && r.Events.OfType<AttackRolled>().First(a => a.Attacker == H) is { Result.Hit: true } struck)
                    {
                        bool receives = strike.Role == AttackRole.Receive;
                        bool byPolicy = r.Events.Any(e => e is AbilityCostPaid { AbilityId: Empower or Hew or Press });
                        bool acts = receives && Free(before, struck.Target, r.Events.OfType<UnitMoved>().First().To) >= 1
                            && !GameState.RoundMarked(before, struck.Target, RoundKeys.VerbMoved);
                        Assert.True(spent == (left && acts && !(byPolicy && before.FindUnit(H)!.OffTurnOnHit == OnHitPolicy.IfKills)), at);
                        Meet($"{(receives ? "Receive" : "opportunity attack")}, {(spent ? "takes it" : byPolicy ? "the policy pays" : "nothing")}");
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
        Assert.True(met.Count == 12 && met.Values.All(n => n >= 3), told);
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
```

- [ ] **Step 2: Run them.** All pass. If one does not, the code of Tasks 1 to 4 is wrong, not the test: stop and report. The one exception is the last assertion, which counts the cases met.

- [ ] **Step 3: Mutations,** of the code of Tasks 1 to 4, to see that the whole fights notice them.

| Break | Test that fails | Failing |
|---|---|---|
| any charge the policy pays for goes before it off turn | `PractisedHandReplayTests.The_payers_follow_the_rule` | 4 |
| any off-turn attack takes it | `PractisedHandReplayTests.The_payers_follow_the_rule` | 6 |
| `NextOnHit` does not ask when Practised Hand alone can pay | `PractisedHandReplayTests.The_payers_follow_the_rule` | 2 |
| the frame of a talent's question always says `Paid` | `PractisedHandReplayTests.A_fight_with_it_replays_and_survives_a_save_at_every_command` | 11 |
| option 3 is not offered on a crit | `PractisedHandReplayTests.The_payers_follow_the_rule` | 2 |
| a Receive that crits does not take it | `PractisedHandReplayTests.The_payers_follow_the_rule` | 2 |
| off turn it also asks that the Technique could be paid | `PractisedHandReplayTests.The_payers_follow_the_rule` | 2 |

- [ ] **Step 4: Run the verification set.** Expected Core.Tests: **10,337**.

- [ ] **Step 5: Commit**

```bash
git add tests/Core.Tests/PractisedHandReplayTests.cs
git commit -m "M1-21e: Practised Hand in whole fights"
```

A throwaway fuzz of the prototype, not part of this plan and run before the last changes to tests and comments and the check in `ContinueOnTalent`, played 72,000 random fights (2.06 million commands; 9 sets of weapons, all policies, saves at random points) against controls: the same attack by a hero with full Techniques and no subclass, the same hit paid with a Technique, and the same reaction without the feature. It found no difference that the rules do not name. 12,000 fights of five heroes without the feature ended as they do on `7e9cda9`.

---

### Task 6: The documents

**Files:**
- Modify: `content/README.md`, `docs/effects-vocabulary.md`, `docs/roadmap/README.md`, `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/m2-full-run.md`, `docs/superpowers/specs/2026-11-17-classes-concepts-design.md`, `docs/superpowers/specs/2026-11-17-weapons-design.md`, `docs/superpowers/specs/2026-11-18-vanguard-class-design.md`

- [ ] **Step 1: Two table cells, by replacement.** Each old text occurs once in its file, inside a long table row.

`content/README.md`:

```diff
- (`Unit.Class`; a save is not checked against these records) |
+ (`Unit.Class`; a save is not checked against these records). `cost.free.empower` acts (M1-21e) on a feature of a class or a subclass, not on a talent, whatever `trigger` says; it needs a `pool` |
```

`docs/effects-vocabulary.md`:

```diff
-wanceSpent` and `SkillContested`; neither is a rule event); no rule in play reads `cost.free.empower` until M1-21e acts it. 
+wanceSpent` and `SkillContested`; neither is a rule event); since M1-21e it also reads `cost.free.empower` on a feature of a class or a subclass (Practised Hand, `AbilityModel.PractisedHand`: code too, which raises `TurnAllowanceSpent`). 
```

- [ ] **Step 2: Apply the rest.** The two `<!-- LEAD: … -->` marks in the notes are for the lead, the PR link and the final review: leave them. If a count in your build differs from the notes' "Test numbers", write yours. Done-when boxes 9 and 10 of M1-21 are ticked here, and no other.

```diff
=== docs/roadmap/README.md
@@ -4718 +4718 @@
-| VG 7.10 | the starting kit: gear, 2 potions, 15 coin, both sets with an on-hit verb (M1-19c) | Practised Hand, which reads those verbs: M1-21 |
+| VG 7.10 | the starting kit: gear, 2 potions, 15 coin, both sets with an on-hit verb (M1-19c) | Practised Hand, which reads those verbs: M1-21e (built) |
@@ -5612 +5612 @@
-M1-20f, built (Momentum is set before the Cleave); M1-21 (Practised Hand takes the hit's one place, with a box); M1-22 (the
+M1-20f, built (Momentum is set before the Cleave); M1-21 (Practised Hand takes the hit's one place, with a box; built); M1-22 (the
@@ -5787 +5787 @@
-line, Drive Through on Empower's pushes [built in M1-21d]); M1-22 (a foe with a shield part in play and in a save, with a box); M1-24 (marks
+line [built in M1-21e], Drive Through on Empower's pushes [built in M1-21d]); M1-22 (a foe with a shield part in play and in a save, with a box); M1-24 (marks
@@ -5939,2 +5939,2 @@
-| VG 6.7 | every clause that M1 has content for | a Practised Hand Empower: M1-21; Downed: M2-02; Ram, the signature option, Puncture, Sure Form, Retort Strike: M2-04; a target that flees: M2-10; the scorer's term: M1-23; the glint and the badge: M1-25 |
-| VG 6.4 | rule 3, for the cash-in | Practised Hand: M1-21; the other free effects and the Square Up II pairing: M2-04 |
+| VG 6.7 | every clause that M1 has content for | a Practised Hand Empower: M1-21e (built); Downed: M2-02; Ram, the signature option, Puncture, Sure Form, Retort Strike: M2-04; a target that flees: M2-10; the scorer's term: M1-23; the glint and the badge: M1-25 |
+| VG 6.4 | rule 3, for the cash-in | Practised Hand: M1-21e (built); the other free effects and the Square Up II pairing: M2-04 |
@@ -5949 +5949 @@
-| VG 6.4 | rules 1 to 6 for the level-1 options; `hewUseCap` and the tuning; `HewCeiling`, `TechniquePickerSize` | `ask`: M1-25; the policy on a Cleave's hit off-turn: M1-23; Practised Hand: M1-21; the reader of `hewUseCap`, the rank validators, the other free effects, the Square Up II pairing: M2-04 |
+| VG 6.4 | rules 1 to 6 for the level-1 options; `hewUseCap` and the tuning; `HewCeiling`, `TechniquePickerSize` | `ask`: M1-25; the policy on a Cleave's hit off-turn: M1-23; Practised Hand: M1-21e (built); the reader of `hewUseCap`, the rank validators, the other free effects, the Square Up II pairing: M2-04 |
@@ -5964 +5964 @@
-Carries, each also in its step: M1-21 (Practised Hand beside a cash-in, with a box); M1-23 (the Momentum term, with a box);
+Carries, each also in its step: M1-21 (Practised Hand beside a cash-in, with a box; built); M1-23 (the Momentum term, with a box);
@@ -5997 +5997 @@
-  which ability the charge is, not what paid for it (M1-21e, with Practised Hand).
+  which ability the charge is, not what paid for it (M1-21e, with Practised Hand). [It reads both since M1-21e.]
@@ -6160,2 +6160,2 @@
-| VG 7.9 | two turn allowances; `TurnAllowanceNoDamage` | their use: M1-21d (Drive Through, built), M1-21e; the other allowances and the allow-list: M2-04 |
-| VG 8.1, CL 7.3 | the Weaponmaster's record with Practised Hand | the effect: M1-21e; verb borrow: M2-04 |
+| VG 7.9 | two turn allowances; `TurnAllowanceNoDamage` | their use: M1-21d (Drive Through, built), M1-21e (Practised Hand, built); the other allowances and the allow-list: M2-04 |
+| VG 8.1, CL 7.3 | the Weaponmaster's record with Practised Hand | the effect: M1-21e (built); verb borrow: M2-04 |
@@ -6234 +6234 @@
-| VG 7.9 | a turn allowance is held through its pick | its use: M1-21d (Drive Through, built), M1-21e |
+| VG 7.9 | a turn allowance is held through its pick | its use: M1-21d (Drive Through, built), M1-21e (Practised Hand, built) |
@@ -6320 +6320,2 @@
-Rules 45; the save format stays at 31, so a save or a command log made under rules 44 still loads. A save goes on under the
+Rules 45; the save format stays at 31, so a save or a command log made under rules 44 still loads [since
+M1-21e they do not: save version 32 refuses both]. A save goes on under the
@@ -6367 +6368 @@
-| VG 7.9 | the first turn allowance that is spent | Practised Hand's: M1-21e; the others: M2-04 |
+| VG 7.9 | the first turn allowance that is spent | Practised Hand's: M1-21e (built); the others: M2-04 |
@@ -6386,0 +6388,67 @@
+### M1-21e notes for owners
+
+M1-21e ([plan](../superpowers/plans/2026-12-31-m1-21e-practised-hand.md)). PR: <!-- LEAD: PR link -->. It is the fifth of six PRs for M1-21.
+
+**What was built.** Practised Hand, the Weaponmaster's feature. Once per round, a hit with a verb that has an Empower line may
+take that line without a Technique. On the hero's own turn it is one more answer to the question a hit asks already: no, pay,
+take it for Momentum, take it with Practised Hand. On another unit's turn a Receive's hit takes it by itself. **Nothing changes
+in play yet:** no hero reaches level 3 before M1-21f, so only tests hold the feature, and a hero without it plays as before.
+Done-when boxes 9 and 10 of M1-21 are ticked (the hit's one place; no Momentum, and only the one taken is spent).
+
+Rules 46, save version 32: **older saves and command logs are refused.** A saved question may now list an answer that an older
+build does not know, and a saved hit may name a payer that it does not know.
+
+**Told to the owner, decided by the lead under the owner's standing delegation.** The points below and the plan calls are the
+lead's decisions. The owner has not ruled on them, and each can still be changed.
+1. **The player says which one pays.** Where a hit could take Empower with a Technique, with Momentum or with Practised Hand,
+   each is an answer of its own, and only the one taken is spent. With no Technique left the hit still asks.
+2. **It is offered only where the line does something,** as a paid Empower is: not for Push where the weapon's own push is all
+   the target can move, for example. Declining keeps it for the next hit of the round.
+3. **It is used up when it is taken.** If the damage then drops the target, it is gone for the round, as a Technique would be.
+4. **On a Receive's hit it is automatic, whatever the policy for Techniques says,** also under "never", and not on a minion. It
+   goes before a Technique and before a weapon's own charge, so under "always" the first such hit of a round spends neither; only
+   under "only if it kills", when Hew or another charge could make the kill, does that go first.
+5. **On an opportunity attack it is never used,** with any weapon. The design names Push, which would undo Bar the Way's stop; the
+   other lines follow the same default. So a greataxe's free Cleave line, which the design does not rule out there, is not used
+   either.
+6. **The strike that opens a fight may take it,** and it is then gone for round 1 as well.
+7. **With Drive Through at level 3** one hit may use both: the free Empower on Push, then the Shove. Each has its own use a round.
+   The Shove's square may then make the push collide, which the free Empower alone never does.
+8. **A Cleave's hit is a hit of its own.** It has no verb, so Practised Hand is never offered there. When the first hit took
+   Practised Hand, the Cleave's hit may still pay for Press or Hew, or cash in a Momentum. Box 9 is ticked on that reading:
+   nothing joins Practised Hand on the same hit.
+
+Plan calls, in short (the plan gives the reasons):
+1. The payer of a charge, `ChargePayer` (Paid, Momentum, PractisedHand), goes through the landing in place of a flag `free`.
+2. The question's options are 0 decline, 1 pay, 2 Momentum and 3 Practised Hand, ascending; an answer gives the place in the list.
+3. The two policies of VG 7.12 are in code; M1-25 gives them to the player.
+4. The feature is found by the kind `cost.free.empower`, and what it spends is the pool that its record names.
+5. A load asks that the user of a question with option 3 has a class. The rest is checked at the answer, which throws. At a
+   talent's question after it, only that the charge is an Empower is checked; that Practised Hand paid is trusted (M2-23).
+6. `Queries.PractisedHandReady` says that the feature is held and its use is left, not that a hit could use it.
+7. The preview is unchanged: it shows an attack with every charge declined.
+8. No Godot file changed: `DecisionPanel` shows option 3 as "Take" until M1-25.
+
+Behaviour changes: none for a hero without the feature. Every older test keeps its expected values, but for the two version pins,
+the row with the subclass in `GrimResolveReplayTests`, and the refused lists of options in `OnHitFrameTests`.
+
+Test numbers that moved: Core.Tests 10,246 → 10,337 (by task: 10,247, 10,259, 10,310, 10,332, 10,337, 10,337); Analyzers.Tests
+308, unchanged. New files: `HandKit`, `PractisedHandTests`, `PractisedHandCleaveTests`, `PractisedHandOffTurnTests`,
+`PractisedHandReplayTests`. No content hash moved, and the name list did not.
+
+| Id | Built in M1-21e | Left |
+|---|---|---|
+| VG 8.1, CL 8.3 | Practised Hand on the lines of M1 | the glint: M1-25; Borrowed Form, Sure Form, Arsenal: M2-04 |
+| VG 6.4 rule 3 | one free effect a hit, of two | the other free effects: M2-04 |
+| VG 6.7 | it gives no Momentum and leaves one in place | the scorer's term: M1-23 |
+| VG 7.9 | the second turn allowance that is spent | the others: M2-04 |
+| VG 7.12 | its two defaults | the player's change of them: M1-25 |
+
+Carries, each also in its step: M1-21f (the card; a hero of level 3 in play); M1-23 (the suggestion's value of option 3 and of a
+Momentum beside it); M1-25 (the answer's label, the glint, the two policies); M1-38 (the bot's answer, the signature share);
+M2-04 (what else spends or names it, and attacks that an effect grants); M2-23 (a saved question that the hit does not have).
+
+Final review: <!-- LEAD: outcome of the final review -->
+
+Next step after merge: M1-21f (experience and the level-ups).
+
@@ -6539 +6607 @@
-**Next step to start:** M1-21e, Practised Hand, of [M1-21](m1-vertical-slice.md#m1-21-experience-and-levels-23), once M1-21d is merged.
+**Next step to start:** M1-21f, experience and the level-ups, of [M1-21](m1-vertical-slice.md#m1-21-experience-and-levels-23), once M1-21e is merged.
=== docs/roadmap/m1-vertical-slice.md
@@ -2939 +2939 @@
-  step: a Practised Hand Empower (M1-21), a Downed target or holder
+  step: a Practised Hand Empower (M1-21e, built), a Downed target or holder
@@ -3007 +3007,3 @@
-**M1-21e:** Practised Hand (boxes 9 and 10). **M1-21f:** experience,
+**M1-21e:** Practised Hand (boxes 9 and 10; rules 46, save 32). [built
+in M1-21e, [plan](../superpowers/plans/2026-12-31-m1-21e-practised-hand.md)]
+**M1-21f:** experience,
@@ -3023 +3025,2 @@
-  Hand. [the record: M1-21a; the effect: M1-21e; the card: M1-21f]
+  Hand. [the record: M1-21a; the effect: M1-21e (built); the card:
+  M1-21f]
@@ -3049 +3052 @@
-    (built) and M1-21e]
+    (built) and M1-21e (built)]
@@ -3095 +3098,2 @@
-  Hand: M1-21e]
+  Hand: built in M1-21e. A Cleave's hit has no verb and so no Empower
+  line: it takes a Technique as before and is never offered it]
@@ -3101,4 +3105,5 @@
-  spent. [M1-21e] A free Empower by Practised Hand sets no Momentum:
-  `Resolution.LandWeapon` gives `MomentumRules.Set` no charge for a free
-  take. A hit that takes Practised Hand on the Momentum target leaves
-  the Momentum in place.
+  spent. [built in M1-21e: option 3, `Resolution.TakeWithHand`] A free
+  Empower by Practised Hand sets no Momentum: `MomentumRules.Set` reads
+  the payer since M1-21e, and acts for a paid charge alone. A hit that
+  takes Practised Hand on the Momentum target leaves the Momentum in
+  place.
@@ -3138 +3143 @@
-  M1-21e]
+  built in M1-21e, `never` for every line on an opportunity attack]
@@ -3157 +3162,3 @@
-    Empower must not set Momentum by that path;
+    Empower must not set Momentum by that path; [built in M1-21e: the
+    policies in code (`Resolution.OffTurnHand`), and `Set` reads the
+    payer]
@@ -3167 +3174 @@
-    in M1-21d]
+    in M1-21d, the subclass's in M1-21e]
@@ -3197 +3204 @@
-    so for Practised Hand.
+    so for Practised Hand. [built in M1-21e]
@@ -3201 +3208,2 @@
-    goes through it, once it is sure that the free line acts;
+    goes through it, once it is sure that the free line acts; [built in
+    M1-21e: `PractisedHand.Spend`]
@@ -3206 +3214,4 @@
-    This step tests both on one hit;
+    This step tests both on one hit; [built in M1-21e:
+    `PractisedHandTests.Drive_Through_asks_after_it`. Off turn no Shove
+    follows it yet: it acts on a Receive alone, whose target is past the
+    Shove's reach. Carried to M1-25 and M2-04]
@@ -3208,0 +3220 @@
+    [done in M1-21e]
@@ -3211,0 +3224,5 @@
+- Carried from M1-21e to M1-21f: the first hero that reaches level 3 in a
+  run is the first to hold Practised Hand in play. The card shows the
+  feature's text, which does not say that a Receive's hit takes the line
+  by itself, nor that an opportunity attack never takes it: this step
+  rewords the text, or says why the card need not tell either.
@@ -3261 +3278 @@
-- [ ] Practised Hand's free effect takes the hit's one Technique place,
+- [x] Practised Hand's free effect takes the hit's one Technique place,
@@ -3263,2 +3280,5 @@
-  M1-20d).
-- [ ] A free Empower by Practised Hand sets no Momentum and leaves one
+  M1-20d). [M1-21e: `PractisedHandTests.It_takes_the_hits_one_place`; a
+  Cleave's hit has no Empower line, so there it can never join a charge:
+  `PractisedHandCleaveTests.The_Cleaves_hit_is_never_offered_it`,
+  `Taken_on_the_first_hit_it_leaves_the_Cleaves_hit_its_own_place`]
+- [x] A free Empower by Practised Hand sets no Momentum and leaves one
@@ -3266,0 +3287,4 @@
+  [M1-21e:
+  `PractisedHandTests.Taken_it_spends_the_allowance_and_applies_the_line`,
+  `Only_the_payer_taken_is_spent`,
+  `It_leaves_a_Momentum_held_against_another`]
@@ -3688,0 +3713,8 @@
+- Carried from M1-21e: the step-7 question may have option 3, take with
+  Practised Hand. The party suggestion values it at no cost, and prices
+  the Momentum of a paid Press or Empower at about 0 where the hero's next
+  hit on that target has Practised Hand (VG 6.7).
+  `Queries.PractisedHandReady` says that the use is left now; the
+  allowance is back at the hero's next turn start, before that turn's hit,
+  and whether the line would act is the hit's to say. A foe holds no
+  class, so none is offered it.
@@ -4020,0 +4053,16 @@
+- Carried from M1-21e: the step-7 question may list option 3, take with
+  Practised Hand (`Resolution.TakeWithHand`). `DecisionPanel.Label` shows
+  "Take" for it, as for options 1 and 2: each needs a label that names
+  what pays. The question may have four options, and only the first three
+  have a key. `Queries.PractisedHandReady` drives the glint (VG 8.1), which
+  counts 0. VG 7.12 lets the player change Practised Hand's two policies,
+  on a Receive's hit (`always`, `nonMinion`) and on an opportunity attack
+  (`never`), also to "ask me": they are in code (`Resolution.OffTurnHand`),
+  apart from `Unit.OffTurnOnHit`, and this step makes them the hero's own.
+  The minion filter there is not reached while `verb.receive`'s own
+  policy passes minions over. Once the policy on an opportunity attack may
+  be other than `never`, a free Empower on Push off turn is followed by
+  Drive Through's Shove, as a paid one is: the branch of Practised Hand in
+  `Resolution.Struck` then asks `FreeShove.OffTurn` and passes its Shove
+  to the landing, with a test. It does not today, since a Receive never
+  meets its target within the Shove's reach.
@@ -4813,0 +4862,5 @@
+- Carried from M1-21e: the bot answers option 3 of the step-7 question,
+  take with Practised Hand. For the Weaponmaster the signature share
+  counts such a take, told by `TurnAllowanceSpent` with
+  `pool.practised_hand` (VG 11: Momentum and it compete for one hit at
+  level 3).
=== docs/roadmap/m2-full-run.md
@@ -411 +411 @@
-  asks it of a talent with `shove.free`), or two picks to spend
+  asks it of a talent with `shove.free`; a feature with `cost.free.empower` and no pool loads and is never ready), or two picks to spend
@@ -454,0 +455,15 @@
+Carried from M1-21e:
+- `PractisedHand` takes the first feature that names `cost.free.empower`, the class's before the subclass's, and its pool. No
+  test has two features with the kind: the step that ships the second one pins which acts. Sure
+  Form and Borrowed Form III spend the same allowance (VG 7.9), and Arsenal's per-hit line is a free effect of another limit
+  (VG 6.4 rule 3): each needs a payer of its own in `ChargePayer`, or a pool that the question names. An option number and a
+  payer that an older build does not know move the save version.
+- Practised Hand never works on a granted attack (VG 8.1). M1 has none, so nothing tests it: the first step with an effect that
+  grants an attack leaves option 3 out there, with a test.
+- A line that is not payable (Puncture) is never offered it; the test uses an edited record until one ships.
+- A Cleave's hit has no verb, so no Empower line. If a rank gives it one, the question lists Practised Hand there by itself, but
+  the landing does not apply the line: `Resolution.CleaveLanded` calls neither `EmpowerRules.On` nor `EmpowerRules.Applied`, as
+  `LandWeapon` does. That step adds both, with a test.
+- Off turn, Practised Hand's branch in `Resolution.Struck` asks for no Shove of Drive Through. A Shove with a longer reach needs
+  the call of `FreeShove.OffTurn` there for a Receive's hit (carried from M1-21d).
+
@@ -1011,0 +1027,6 @@
+Carried from M1-21e: a load asks only that the user of a first question with option 3 has a class. Taking it throws where the
+feature is not held, its use is spent or the charge is not Empower (`PractisedHandTests.A_forged_question_throws_at_the_answer`).
+At a talent's question the payer `PractisedHand` throws if the charge is no Empower
+(`PractisedHandTests.A_forged_charge_throws_at_the_second_question`). That the feature is held and its use spent is trusted there; it
+decides only whether Momentum is given. This step decides on such files with those above.
+
=== docs/superpowers/specs/2026-11-17-classes-concepts-design.md
@@ -1256 +1256,2 @@
-    hit's free effect. M2 signature: Borrowed Form (Vanguard design 8.1).
+    hit's free effect (as built in M1-21e: Vanguard design 7.12, 8.1).
+    M2 signature: Borrowed Form (Vanguard design 8.1).
=== docs/superpowers/specs/2026-11-17-weapons-design.md
@@ -937,0 +938,3 @@
+   **As built in M1-21e:** the own-turn decision may have a fourth
+   option, take Empower with Practised Hand (vanguard 8.1); on a
+   Receive's hit that is taken without a decision (vanguard 7.12).
=== docs/superpowers/specs/2026-11-18-vanguard-class-design.md
@@ -484,0 +485,2 @@
+   **As built in M1-21e:** Practised Hand is a further option of that
+   question, so the player picks which one pays.
@@ -771 +773,2 @@
-  Momentum.
+  Momentum. **As built in M1-21e:** so it is, and it leaves a Momentum
+  on the target it hits in place.
@@ -1276,0 +1280 @@
+**As built in M1-21e:** Practised Hand's is the second.
@@ -1401,0 +1406,9 @@
+**As built in M1-21e:** the two defaults of Practised Hand are in code
+and apart from the policy for Techniques, which may be `never` while a
+Receive's hit takes the free line. `never` holds for every line on an
+opportunity attack, not for Push's alone. Where the policy for
+Techniques would pay for one, or for a weapon's own charge, on the same
+Receive, Practised Hand goes first, unless that policy is `ifKills` and
+a charge could make the kill. The player's change of the two is M1-25's.
+Decided by the lead under the owner's standing delegation.
+
@@ -1549,0 +1563,9 @@
+  - **As built in M1-21e** (`PractisedHand`): on the hero's own turn, and
+    on the strike that opens a fight, it is an option of the step-7
+    question wherever the line would act. The allowance is spent when it
+    is taken, also if the damage then drops the target. A Cleave's hit
+    has no verb, so it is not offered there. With Drive Through's square
+    on the same hit the combined move may collide, since that part is not
+    the verb's (6.4 rule 6). Off turn: 7.12. No effect
+    of M1 grants an attack. The glint is M1-25's
+    (`Queries.PractisedHandReady`).
```

- [ ] **Step 3: Check.** `grep -c "LEAD:" docs/roadmap/README.md` gives 2. `grep -rn "until M1-21e" docs content src --include=*.md --include=*.cs | grep -v plans` gives nothing. Every step named under "Carries" in the notes has its line in the two roadmap files.

- [ ] **Step 4: Run the verification set** and the name list. Expected Core.Tests: **10,337**.

- [ ] **Step 5: Commit**

```bash
git add content/README.md docs/effects-vocabulary.md docs/roadmap/README.md docs/roadmap/m1-vertical-slice.md docs/roadmap/m2-full-run.md docs/superpowers/specs/2026-11-17-classes-concepts-design.md docs/superpowers/specs/2026-11-17-weapons-design.md docs/superpowers/specs/2026-11-18-vanguard-class-design.md docs/superpowers/plans/2026-12-31-m1-21e-practised-hand.md
git commit -m "M1-21e: the documents"
```
