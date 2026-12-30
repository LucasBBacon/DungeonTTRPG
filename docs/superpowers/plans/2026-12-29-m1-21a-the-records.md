# M1-21a The Records and Checks Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** the Vanguard's three level-2 talents and its level-3 subclass exist as content records, with their player texts, and every static check that the design asks of them passes and has a failing fixture. Nothing in play changes.

**Architecture:** two new content kinds, `TalentsKind` (`classes/talents.json`) and `SubclassesKind` (`classes/subclasses.json`), which the class's ladder names. A subclass's features are read by the reader of a class's, moved to `ClassFeatures`. The two once-a-round picks spend `turnAllowance` pools that no class lists, so every unit holds 0 of them. `sharesToppleCount` moves the owner of Topple's count from the code to the verb's record. Three new checks are in `PickChecks.cs`; the existing class-layer checks read the new records; `KitProblemKind.NoOnHitVerb` is the open half of V21 (d).

**Tech Stack:** C# 12 / .NET 8 (`src/Core`), xUnit (`tests/Core.Tests`), JSON content (`content/`), a Godot 4 C# client (`dungeon-ttrpg/`, not touched).

**Base:** branch `m1-21a-records`, HEAD `2e5db8b` (`origin/main`). Rules stay **42**, save stays **29**, `GenVersion` stays 1. Core.Tests 9,787 → **9,928**; Analyzers.Tests 308, unchanged.

**Split of M1-21, six PRs** (decided by the lead under the owner's standing delegation): **21a (this plan, 7 tasks): the records and checks; it ticks Done-when boxes 4, 6 and 7.** 21b: the picks and Grim Resolve. 21c: Pivot. 21d: Drive Through (box 8). 21e: Practised Hand (boxes 9 and 10). 21f: experience and level-ups (boxes 1, 2, 3, 5).

**Prototype:** every signature, JSON row, text and test below was compiled and passed, task by task, in a scratch clone of `2e5db8b`, one commit a task, with the full Core.Tests suite at each commit; the document edits of Task 7 were applied there too. The build, the analyzer tests, the three generators, the Godot build and the AnalyzerSmoke failure were run on the last commit. Every mutation in the tables was run and fails at least one test.

**Spec** (under `docs/superpowers/specs/` unless said otherwise):

| Short | File | Sections |
|---|---|---|
| VG | `2026-11-18-vanguard-class-design.md` | 6.4 (rules 3, 5, 6, 8), 7.1, 7.6, 7.9, 7.13, 8, 8.1, 13.1, 13.2, 18.1 |
| CL | `2026-11-17-classes-concepts-design.md` | 6.3, 7.3, 7.4, 10, 12.1, 12.2, 14 |
| AB | `2026-11-16-ability-resource-model-design.md` | 6.2, 10.3, 14.5 |
| SK | `2026-11-23-starting-kits-design.md` | 4.2, 9.2 (d) |
| RM, RMR | `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/README.md` | M1-21; the V21 table and the M1-19a, M1-19c, M1-20a-2 notes |

## Global Constraints

- **Analyzers DUN001-DUN012 and warnings are errors** in `src/Core`: no `float`/`double`/`decimal`, no `System.Random`, no `Dictionary` or `HashSet`, no `GetHashCode`, no signed `/`, ordinal string compares and sorts only, `checked` arithmetic, no `#pragma`. Every public member has an XML doc comment.
- **Versions do not move:** `RulesVersion.Current` 42, `Snapshot.CurrentVersion` 29 (plan call 1). If a replay, digest or version test fails, stop and report: an outcome has changed.
- **No field ships without code that reads it.** An unknown JSON key is refused at load, and stays refused.
- **Ids are snake_case content ids.** Player texts and JSON rows are exact, byte for byte: a manifest prefix that differs from the table below means that one differs.
- **A check reads only the files in its `Reads`,** and lists each. The test helpers `Run` and `Fails` of the check tests refuse a fixture that edits an undeclared file; a file edited only so that a fixture loads is named through `RunWith`.
- **A check never throws on content that loads.** `Find` with `!` is allowed only on a reference that the loader resolves.
- **Every failure text ends with its spec section in parentheses** and names ids in double quotes.
- **Diffs** have no context lines: each hunk gives the old lines, then the new. `===` names the file. Line numbers are those of the file before the task. Find a hunk with old lines by those lines. A hunk `-N,0` has none: its text goes directly after line N. Apply the hunks of a file from the last to the first, so that the numbers hold.
- **A task that changes what a type does also corrects its XML summary and comments,** in the same commit. The steps name the ones that go stale.
- **Generated files are never edited by hand:** `src/Core/Content/ContentHashes.g.cs`, `src/Core/Random/StreamHandles.g.cs`, `content/naming/*.json`. Never run a generator while tests run in the same tree: they read `content/`.
- **Never touch `dungeon-ttrpg/`,** above all `dungeon-ttrpg/addons/godot_ai`, which holds the user's uncommitted changes. Stage explicit paths only; never `git add -A`, `git add .` or `git commit -a`; never stash or restore. Never run `dotnet build-server shutdown`.
- British spelling, LF line endings. No document may say that the owner approved a point of this plan: write "decided by the lead under the owner's standing delegation".
- Every commit message ends with a Co-Authored-By line: each commit command below also takes a second `-m "Co-Authored-By: <your own model> <noreply@anthropic.com>"`.

### The verification set

Every task ends with this, from the repository root. The expected Core.Tests count is given in the task.

```bash
dotnet run --project src/Sim -- content-hashes      # "Wrote ContentHashes.g.cs: manifest ..., display ..., genContent ..."
dotnet run --project src/Sim -- stream-handles      # "Wrote StreamHandles.g.cs from 42 stream rows."
dotnet build Dungeon.sln                            # 0 Warning(s), 0 Error(s)
dotnet test tests/Core.Tests --no-build             # Failed: 0, Passed: <the task's count>
dotnet test tests/Analyzers.Tests --no-build        # Failed: 0, Passed: 308
grep -rnE "IsWalkable|CheckStep|\.Step\(" dungeon-ttrpg/scripts   # no output, exit code 1
dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental   # 0 Warning(s), 0 Error(s)
dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj             # must FAIL with "error DUN001"
```

After the commit, run the two generators again, then `git diff --exit-code -- . ':!dungeon-ttrpg/addons/godot_ai'`: exit code 0. After Tasks 2 and 6 also run `dotnet run --project src/Sim -- name-list`: "Wrote 2897 entries and 344 retired names to content/naming.", with no diff (the five pick names are on the list already).

| After task | 1 | 2 | 3 | 4 | 5 | 6 | 7 |
|---|---|---|---|---|---|---|---|
| Core.Tests | 9,824 | 9,852 | 9,855 | 9,885 | 9,918 | 9,928 | 9,928 |
| manifest begins | `f442aabd` | `e9d3e4aa` | `db77a0ab` | `ddecc21a` | `ddecc21a` | `ddecc21a` | `ddecc21a` |
| display begins | `4962018f` | `bb044115` | `bb044115` | `bb044115` | `bb044115` | `bb044115` | `bb044115` |

The last line in full: `Wrote ContentHashes.g.cs: manifest ddecc21ab51208cd9ba332f0a2f672de, display bb0441150dd69b4cba4bc7c8c0af97e4, genContent 364abe5305fcbf52c72a12bcc52ca201.` The generation hash is the same in every task.

A **mutation check** makes one change to the code, sees tests fail, and undoes it. The counts were taken over the test classes whose name holds one of Class, Pick, Vanguard, Talent, Subclass, PoolRecord, OptionRecord, Kit, V21, Verb, Topple, Hero, StaticCheck, Architecture, Creation, RunStart or ContentRepo, and may differ by one or two; the named test must be among the failures. A change under `content/` needs `content-hashes` before the test run and again after it is undone; before the commit, the manifest must begin as the table says. The left column quotes the prototype: if your code reads differently, make the change that has the same effect (drop the same condition, record or source) and write down what you changed. Do not reshape the code to match the quote. A mutation that fails no test is reported, not dropped.

## Review Focus

Six ways this PR could be wrong while the ordinary tests still pass.

| # | Failure | Test | Task |
|---|---|---|---|
| 1 | An outcome changes: a unit can spend an allowance, or Topple's count moves | `PoolRecordTests.The_turn_allowances_of_the_picks_hold_one_and_no_Vanguard_has_a_use_yet`; `ToppleTests` and `EmpowerToppleTests`, unedited but for one added test; `RunConfigTests.Gen_version_is_one_and_rules_version_is_forty_two`, `PersistenceTests.The_save_version_is_twenty_nine` and every replay test, unedited | 1-3 |
| 2 | The shared feature reader loosens a rule for a class | `ClassRecordTests.Feature_refusals`, its rows unedited, and one new row, `techniquePaid` → `onHit`, which the reader refuses for a class and takes for a subclass | 2 |
| 3 | A check passes because it does not read a pick | `PickCheckTests`, one failing fixture for each check and each new file, and `A_subclass_that_no_class_offers_is_read` and its talent twin | 4, 5 |
| 4 | A check reads a file it does not declare, so a cached pass outlives an edit | `PickCheckTests.Each_check_declares_the_files_it_reads`, `VanguardCheckTests.Each_check_declares_the_files_it_reads`, `ClassNameTests.The_check_reads_every_class_kind_that_names_its_records`; the assertion in `RunWith` | 4, 5 |
| 5 | `HewCeiling` fixtures of the class's own uses pass or fail because of a talent | the helper `Hew` in `VanguardCheckTests` leaves out the failures at `classes/talents.json`, and `PickCheckTests` holds those | 5 |
| 6 | The on-hit clause of V21 (d) reports a set twice, or asks a class that has no such pick | `KitProblemTests.A_verb_counts_where_the_weapon_is_held`, `An_on_hit_verb_is_asked_where_a_free_line_is_applied`, `Set_A_is_asked_too`, `A_subclass_that_the_class_does_not_offer_asks_nothing` | 6 |

## Plan calls

Every call is **decided by the lead under the owner's standing delegation**. The owner has ruled on none of them, and each can still be changed.

1. **The versions do not rise.** No reachable outcome changes: no unit has a pick, the allowances hold 0 for every unit (`Classes.PoolMax` reads the class's own list), and `verb.topple`, the one verb that counted, is the one that shares. No saved shape changes. *If wrong:* a bump of rules to 43 and a line in the notes.
2. **A talent and a subclass name no class.** The ladder says who offers them, so two classes may offer one record. *If wrong:* a `classId` field and one rule.
3. **A talent that modifies a record has that record's trigger;** without `modifies` it is `onHit`, `ownTurn` or `techniquePaid`. It keeps the data of VG 7.13 true when Press or Patch Up changes. *If wrong:* the rule is deleted; two test rows.
4. **`modifies` and `ends` must name records, and nothing more.** The class that offers the talent need not have what it modifies. *If wrong:* one check over the ladder.
5. **A talent's pool is a `turnAllowance`; a `named` one is refused** (VG 7.9). The class does not list the allowances of its picks, since `ClassPools` asks a feature for every listed pool and since "no subclass adds a pool" (VG 8). M1-21b makes the pick give the pool. *If wrong:* `PoolMax` of 21b reads another list.
6. **The order of `ends` is the order in which they are tried:** Dazed, Frightened, Bleeding. *If wrong:* one JSON line.
7. **`sharesToppleCount` ships on `verb.topple` alone.** The design gives it to Drive Through's Prone too (VG 6.4 rule 6), but nothing reads a talent's until M1-21d, so the talent record refuses it. On a verb it needs `conditionsUsed`, not `cond.prone` itself, because fixtures load verbs with unresolved conditions. *If wrong:* one field in 21a instead of 21d.
8. **No `perTargetRoundCount` record kind,** though the roadmap's Delivers names one. The two counts stay engine state (`RoundKeys.Topple`, `RoundKeys.VerbMoved`): nothing but a parity test would read a record. *If wrong:* one small kind, one task.
9. **A subclass's features are read by the class's reader** with four differences: level 3 or later, no `tags`, any pool record, and `onHit` without an ability. The last is Practised Hand's: it adds to a hit's choices and is no use of its own. A feature id is unique over classes and subclasses. Limit: a subclass grants no ability, and `UngrantedClassLink`, `UnlinkedClassGrant`, `ClassPools` and `AreaCapByLevel` read a class's own links, so none sees the ability of a subclass's option. No M1 record has one (M2-04, with a box). *If wrong:* a reader of its own, about 100 lines.
10. **`level1MechanicIds` is required, and holds what M1 has:** `hold_the_line`, `momentum`, `second_wind_full`, `surge`, `techniques`. The specs write camelCase; content ids are snake_case. `shieldwall` waits for its stance (M2-04). *If wrong:* one JSON line.
11. **`SubclassAddsPool` fails any ability that a subclass feature links.** The loader lets a feature link only an ability used as a bonus action or at no cost, which is a button; whether "a trigger would do" (CL 12.2) is a judgement no check can make. An option joins the class's others, so it passes where the class spends the option's pool on a feature or option of the same trigger, and fails elsewhere: a bonus action paid from Techniques would be a new button. *If wrong:* the first Art (M2-04) changes the check, as its summary says.
12. **`TurnAllowanceNoDamage` has an empty allow-list, and matches a kind that starts `damage.` or ends `.damage`.** The ids of the list (VG 7.9) belong to records of M2-04 and the Shade; the first, `collision.damage`, is of the second form. No fixture can write that form yet, since the vocabulary has no such kind, so `AddsDamage` is public and asked directly. It does not read options, whose loader refuses an allowance. *If wrong:* a list with no user.
13. **The condition budget (CL 6.3) is asked of `ends`,** in `ForbiddenClassGrant`: an engine state of `ConditionBudgetCheck.EngineStates` fails. `ends` is the first class field that names conditions. *If wrong:* the clause moves to a check of its own.
14. **`HewCeiling` measures each pick alone, and a pull collides as a push does.** Drive Through and Pivot name `collision.enable`, so each is one collision. This is more than VG 7.13 lists for them, and gets an as-built note there. Each adds 1,600 thousandths a use, 2,000 to one unit, against Hew's 2,692. They pass at the shipped 400 permille and up to 673, and fail at 674 ("adds 2696 … over the 2692"), as Press does. Not measured: Drive Through's square on top of Press's push (still one collision), what Prone or an ended condition is worth later, both M2-04. *If wrong:* a sum over a talent and its option, one test.
15. **A kit answers for the picks its class offers,** not for one already made: the kit is given at level 1 and Practised Hand arrives at level 3 (SK 9.2 (d)). The clause is a kind of its own, `NoOnHitVerb`, so a set with no working verb is reported once, as `NoVerb`. *If wrong:* one condition in `Kits`.
16. **`ClassNames` reads every kind of `classes/` that names its records,** so the two new kinds, and any later one, join by themselves; a name that clashes in and outside the class layer gives two failures. *If wrong:* a hand-kept list again.
17. **Not built, on purpose:** the rank validators and `CampOptionBound`, which no M1-21 record needs, since none has a rank or an Art; a check that some record names each allowance (AC 3.3 asks for none at build time), that a pick naming `cost.free.empower` or `shove.free` spends one, or that two picks spend different ones (the record tests pin the M1 picks); a check of the menus' size, which a repository test pins (`The_records_are_the_level_2_menu`, `The_records_are_the_level_3_menu`). The fields `requires`, `barredFor`, `offerLaneAdjust`, `artId`, `standFastRiderId` and any policy wait for their readers. *If wrong:* each is one field or check in its step.
18. **The SRD 5.2.1 check (CL 14) is made,** on 2026-12-29 against the text copy of the PDF that VG 18.1 names, before any record is committed. Its four rows, with pages, go into VG 18.1 (Task 7). None of the four mechanics or their names is in the SRD, and what they build on (the Shove, Patch Up, the masteries) is in `CREDITS.md` already. *If wrong:* one sentence in `CREDITS.md`.
19. **The texts state three limits that VG 7.6 does not.** Pivot works on the hero's own turn only, because a reaction cannot ask a question before M1-25. A pull or a shift by Pivot declines the weapon's own Push, which would otherwise cancel it (W 7.2 rule 4). Drive Through needs the target within the Shove's reach, 1 square. M1-21c and M1-21d build them. The owner is told (Task 7). *If wrong:* a text, and the rule in its PR.

## Carries out

Each goes into its step's section in Task 7, in the words given there.

- **To M1-21b:** the engine reads `effectKinds` of a class's features only (`RulesContext.HasFeatureKind`) and the pools of the class only (`Classes.PoolMax`); the picks join both. The order of `ends`.
- **To M1-21c:** Pivot's record names no distance, and its text already says that the weapon does not also push.
- **To M1-21d:** `sharesToppleCount` for Drive Through's Prone, with its reader.
- **To M1-21e:** Practised Hand's two policies (VG 7.12), in the record or in code; `MomentumRules.Set` must not take its free Empower for a paid one.
- **To M1-21f, and to M1-37:** the cards' texts ship already; `CardFit` measures Drive Through's, the longest.
- **To M1-25:** Pivot on a reaction attack, once `ask` works off turn.
- **To M1-22:** whether a monster's own ability that knocks Prone shares Topple's count.
- **To M2-04, with a Done-when box:** which buttons `SubclassAddsPool` allows, how a subclass grants an ability and the four checks that then read it, a talent that adds an option (Low Cut) in `TechniquePickerSize`, `LeanSpread`, the level-2 menu, the allow-list of `TurnAllowanceNoDamage`, a pick measured with the option it changes and the value of Prone in `HewCeiling`, the fields still refused, `shieldwall`, Grim Resolve II's `cond.staggered`.
- **To M2-06:** the Shade's `level1MechanicIds`, and the two Opening terms on the allow-list.

The carries that later PRs of M1-21 create (experience, the picker, the cards' order) are written by those PRs.

## File map

| File | Holds | Task |
|---|---|---|
| `src/Core/Classes/TalentDefinition.cs` (new), `content/classes/talents.json` (new) | the talent record, its loader, the three talents | 1 |
| `src/Core/Classes/SubclassDefinition.cs` (new), `content/classes/subclasses.json` (new) | the subclass record, its loader, the Weaponmaster | 2 |
| `src/Core/Classes/ClassFeatures.cs` (new) | the one reader of features, moved from `ClassesKind` | 2 |
| `src/Core/Classes/ClassesKind.cs`, `ClassEffectKinds.cs`, `ClassDefinition.cs` | the ladder's links, the six new effect kinds, the shared JSON helpers, `Level1MechanicIds` | 1, 2, 4 |
| `src/Core/Content/ContentKind.cs` | the two kinds in the load order | 1, 2 |
| `content/classes/pools.json`, `content/strings/en.json` | the two allowances, the texts | 1, 2 |
| `src/Core/Items/VerbDefinition.cs`, `src/Core/Abilities/{WeaponAttack,Resolution}.cs`, `content/items/verbs.json` | `sharesToppleCount` | 3 |
| `src/Core/Validation/Checks/PickChecks.cs` (new), `StaticChecks.cs`, `content/registry/checks.json`, `content/classes/classes.json` | the three new checks and the class's mechanic ids | 4 |
| `src/Core/Validation/Checks/ClassChecks.cs`, `VanguardChecks.cs` | the existing checks read the picks | 4, 5 |
| `src/Core/Classes/Kits.cs`, `src/Core/Effects/RulesContext.cs`, `src/Core/Validation/Checks/V21Checks.cs` | `NoOnHitVerb`, the two finders | 6 |
| `tests/Core.Tests/{TalentRecordTests,SubclassRecordTests,PickCheckTests}.cs` (new) | their tests | 1, 2, 4, 5 |

---

### Task 1: The talent records

**Files:**
- Create: `src/Core/Classes/TalentDefinition.cs`, `content/classes/talents.json`, `tests/Core.Tests/TalentRecordTests.cs`
- Modify: `content/classes/pools.json`, `content/strings/en.json`; `src/Core/Classes/ClassEffectKinds.cs`, `ClassesKind.cs`; `src/Core/Content/ContentKind.cs`; `tests/Core.Tests/{ClassCheckTests,ClassFlagTests,ClassNameTests,ClassRecordTests,ClassesTests,OptionRecordTests,PoolRecordTests,VanguardCheckTests}.cs`
- Generated: `src/Core/Content/ContentHashes.g.cs`

**Interfaces:**
- Consumes: `ClassEffectKinds.Read`, `ClassJson.{Wave, Ids, NeedString, Named, Token}`, `ItemsKind.PrefixedId`, `PoolKind.TurnAllowance`, `LadderChoice.Talent`, `ConditionDefinition`.
- Produces:

```csharp
// Dungeon.Core.ClassModel
public sealed record TalentDefinition(
    string File, string Id, Wave Wave, ImmutableArray<string> EffectKinds, EffectSubject Subject, EffectTrigger Trigger,
    string? Modifies, string? Pool, ImmutableArray<string> Ends) : ContentRecord(File, Id);   // canonical: BeginRecord(8), in this order
public sealed class TalentsKind : ContentKind, INamedRecordSource { public const string File = "classes/talents.json"; }
public static class ClassEffectKinds { public const string EndCondition = "condition.end"; }
```

- [ ] **Step 1: Write the failing tests.**

```diff
=== tests/Core.Tests/ClassCheckTests.cs
@@ -83 +82,0 @@
-    [InlineData("\"bonusAction\", \"ability\": \"ability.vanguard.patch_up\"", "\"ownTurn\"", "ability", "links no ability with a heal block")]
@@ -86,0 +86,11 @@
+    // Grim Resolve has the trigger of the feature it modifies, so its file changes too; the check does not read that file.
+    [Fact]
+    public void A_rest_tool_without_an_ability_fails_at_its_ability()
+    {
+        var failure = Assert.Single(new MissingRestDefensiveToolCheck().Run(ItemFixtures.RepositoryWith(
+            Swap(Classes, "\"bonusAction\", \"ability\": \"ability.vanguard.patch_up\"", "\"ownTurn\""), Ungranted(PatchUp),
+            Swap(TalentsKind.File, "\"bonusAction\"", "\"ownTurn\""))));
+        Assert.Equal((Classes, "$.classes[0].features[0].ability"), (failure.File, failure.Field));
+        Assert.Contains("links no ability with a heal block", failure.Problem, StringComparison.Ordinal);
+    }
+
=== tests/Core.Tests/ClassFlagTests.cs
@@ -149 +149 @@
-            () => ContentLoader.Load(ItemFixtures.EditedRepository().Where(f => f.Name != "conditions/conditions.json")));
+            () => ContentLoader.Load(ItemFixtures.EditedRepository(EndsNothing).Where(f => f.Name != "conditions/conditions.json")));
@@ -153,0 +154,7 @@
+    // Grim Resolve names conditions, and its file resolves first.
+    private static readonly (string File, Func<string, string> Edit)[] EndsNothing =
+    [
+        Swap(TalentsKind.File, "\"condition.end\", ", ""),
+        Swap(TalentsKind.File, ", \"ends\": [\"cond.dazed\", \"cond.frightened\", \"cond.bleeding\"]", ""),
+    ];
+
=== tests/Core.Tests/ClassNameTests.cs
@@ -23 +23 @@
-            ["Vanguard", "Patch Up", "Techniques", "Onslaught", "Momentum", "Empower", "Hew", "Press", "Bar the Way"],
+            ["Vanguard", "Patch Up", "Techniques", "Onslaught", "Momentum", "Empower", "Hew", "Press", "Bar the Way", "Drive Through", "Grim Resolve", "Pivot"],
@@ -25 +25 @@
-        Assert.Equal(["class", .. Enumerable.Repeat("ability", 8)], names.Select(n => n.Category));
+        Assert.Equal(["class", .. Enumerable.Repeat("ability", 11)], names.Select(n => n.Category));
=== tests/Core.Tests/ClassRecordTests.cs
@@ -107 +107 @@
-        Assert.Equal(3, copy.Pools.Length);
+        Assert.Equal(4, copy.Pools.Length);
@@ -226 +226 @@
-    [InlineData("\"talent.vanguard.pivot\"", "\"talent.vanguard.turn\"", "ladder[1].options[1]", "there is no name string")] // no name string
+    [InlineData("\"talent.vanguard.pivot\"", "\"talent.vanguard.turn\"", "ladder[1].options[1]", "names no record of classes/talents.json")]
=== tests/Core.Tests/ClassesTests.cs
@@ -48 +48 @@
-        Assert.Equal(3, Rules.Pools.Length);
+        Assert.Equal(4, Rules.Pools.Length);
=== tests/Core.Tests/OptionRecordTests.cs
@@ -143 +143 @@
-        // VG 7.13, and the kinds of the Empower lines (VG 6.6).
+        // VG 7.13 with the talents and the Weaponmaster, and the kinds of the Empower lines (VG 6.6).
@@ -146,3 +146,4 @@
-                "action.extra", "attack.noAdjacentDisadvantage", "cleave.anyAdjacent", "collision.enable", "cost.free.momentum", "damage.extraDice",
-                "forcedMovement.push", "heal.recovery", "momentum.load", "movement.remainingZero", "opportunityAttack.deny", "reactionAc.ally",
-                "save.disadvantage", "skewer.pastAlly", "verb.empower", "verb.pry.turn",
+                "action.extra", "attack.noAdjacentDisadvantage", "cleave.anyAdjacent", "collision.enable", "condition.end", "cost.free.momentum",
+                "damage.extraDice", "forcedMovement.pull", "forcedMovement.push", "forcedMovement.shift", "heal.recovery", "momentum.load",
+                "movement.remainingZero", "opportunityAttack.deny", "reactionAc.ally", "save.disadvantage", "shove.free", "skewer.pastAlly", "stand.free",
+                "verb.empower", "verb.pry.turn",
=== tests/Core.Tests/PoolRecordTests.cs
@@ -22 +22 @@
-        var pools = ItemFixtures.Repository().All<PoolRecord>();
+        var pools = ItemFixtures.Repository().All<PoolRecord>().Where(p => p.Kind == PoolKind.Named).ToList();
@@ -26 +25,0 @@
-        Assert.All(pools, p => Assert.Equal(PoolKind.Named, p.Kind));
@@ -57 +56 @@
-        Assert.Equal(["pool.rest", "pool.second_wind", "pool.surge", "pool.techniques"], rules.Pools.Select(p => p.Id));
+        Assert.Equal(["pool.drive_through", "pool.rest", "pool.second_wind", "pool.surge", "pool.techniques"], rules.Pools.Select(p => p.Id));
@@ -72 +71 @@
-        Assert.Equal(3, rules.Pools.Length);
+        Assert.Equal(4, rules.Pools.Length);
@@ -171,0 +171,15 @@
+    /// <summary>VG 7.9: each per-round pick has its own, of 1, and the class does not hold it, so no unit has a use yet (M1-21d, M1-21e).</summary>
+    [Fact]
+    public void The_turn_allowances_of_the_picks_hold_one_and_no_Vanguard_has_a_use_yet()
+    {
+        var pools = ItemFixtures.Repository().All<PoolRecord>().Where(p => p.Kind == PoolKind.TurnAllowance).ToList();
+        Assert.Equal(["pool.drive_through"], pools.Select(p => p.Id));
+        Assert.All(pools, p => Assert.Equal((RefillTag.Turn, "1,1,1"), (p.Refill, string.Join(',', p.MaxByLevel))));
+
+        for (int level = 1; level <= ClassLevels.Built; level++)
+        {
+            var s = GameState.Create(GridMap.Parse("..."), [ClassFixtures.Vanguard(1, 0, 0, level)], 7);
+            Assert.All(pools, p => Assert.Equal(0, Pools.Max(ClassFixtures.Rules, s, Hero, p.Id)));
+        }
+    }
+
@@ -184 +198 @@
-        RefusedSaying(File, "$.pools[3].refill", "and only one, has the refill", Append(File, Allowance.Replace("\"turn\"", "\"rest\"", StringComparison.Ordinal)));
+        RefusedSaying(File, "$.pools[4].refill", "and only one, has the refill", Append(File, Allowance.Replace("\"turn\"", "\"rest\"", StringComparison.Ordinal)));
@@ -188 +202 @@
-        RefusedSaying(File, "$.pools[3].max.byLevel[2]", "holds exactly 1", Append(File, Allowance.Replace("[1, 1, 1]", "[1, 1, 2]", StringComparison.Ordinal)));
+        RefusedSaying(File, "$.pools[4].max.byLevel[2]", "holds exactly 1", Append(File, Allowance.Replace("[1, 1, 1]", "[1, 1, 2]", StringComparison.Ordinal)));
=== tests/Core.Tests/TalentRecordTests.cs (new)
@@ -0,0 +1,118 @@
+using Dungeon.Core.Canonical;
+using Dungeon.Core.ClassModel;
+using Dungeon.Core.Content;
+using Dungeon.Core.Items;
+using Dungeon.Core.Validation;
+using Xunit;
+using static Dungeon.Core.Tests.ClassRecordKit;
+
+namespace Dungeon.Core.Tests;
+
+/// <summary>M1-21a Task 1: the talent records (<c>classes/talents.json</c>; VG 7.6, 7.9, 7.13).</summary>
+public class TalentRecordTests
+{
+    private const string File = TalentsKind.File;
+    private const string Drive = "\"subject\": \"hitTarget\", \"trigger\": \"onHit\",\n   \"pool\": \"pool.drive_through\"";
+    private const string Grim = "\"subject\": \"self\", \"trigger\": \"bonusAction\",\n   \"modifies\": \"feature.vanguard.patch_up\"";
+    private const string Ends = "\"ends\": [\"cond.dazed\", \"cond.frightened\", \"cond.bleeding\"]";
+
+    [Theory]
+    [InlineData("talent.vanguard.drive_through", "collision.enable,forcedMovement.push,shove.free", EffectSubject.HitTarget, EffectTrigger.OnHit, null, "pool.drive_through", "")]
+    [InlineData("talent.vanguard.grim_resolve", "condition.end,stand.free", EffectSubject.Self, EffectTrigger.BonusAction, "feature.vanguard.patch_up", null, "cond.dazed,cond.frightened,cond.bleeding")]
+    [InlineData("talent.vanguard.pivot", "collision.enable,forcedMovement.pull,forcedMovement.shift", EffectSubject.HitTarget, EffectTrigger.OnHit, "option.vanguard.press", null, "")]
+    public void The_three_talents_load(string id, string kinds, EffectSubject subject, EffectTrigger trigger, string? modifies, string? pool, string ends)
+    {
+        var talent = ItemFixtures.Repository().Find<TalentDefinition>(id)!;
+
+        Assert.Equal((Wave.M1, subject, trigger, modifies, pool), (talent.Wave, talent.Subject, talent.Trigger, talent.Modifies, talent.Pool));
+        Assert.Equal(kinds, string.Join(',', talent.EffectKinds));
+        Assert.Equal(ends, string.Join(',', talent.Ends)); // in the record's order, which is the order of choice
+    }
+
+    /// <summary>The menu of VG 7.6 is whole: every talent is offered at level 2, and nothing else is.</summary>
+    [Fact]
+    public void The_records_are_the_level_2_menu()
+    {
+        var set = ItemFixtures.Repository();
+        Assert.Equal(
+            set.Find<ClassDefinition>("class.vanguard")!.Ladder[1].Options.Order(StringComparer.Ordinal), set.All<TalentDefinition>().Select(t => t.Id));
+    }
+
+    [Fact]
+    public void The_kind_names_its_records_and_generation_does_not_read_it()
+    {
+        var kind = Assert.Single(ContentKinds.All, k => k is TalentsKind);
+        Assert.Equal((File, "talents", true, false), (kind.FileName, kind.ArrayName, kind.IdsAreContentIds, kind.ReadByGeneration));
+        var names = ((INamedRecordSource)kind).NamedRecords(ItemFixtures.Repository());
+        Assert.Equal(["Drive Through", "Grim Resolve", "Pivot"], names.Select(n => n.DisplayName));
+        Assert.All(names, n => Assert.Equal("ability", n.Category));
+        Assert.Equal((File, "$.talents[0].id"), (names[0].File, names[0].Field));
+    }
+
+    [Theory]
+    [InlineData("\"talent.vanguard.pivot\"", "\"vanguard.pivot\"", "talents[2].id", "does not start with \"talent.\"")]
+    [InlineData("pivot\", \"wave\": \"M1\"", "pivot\", \"wave\": \"M9\"", "talents[2].wave", "unknown wave")]
+    [InlineData("\"stand.free\"", "\"stand.fast\"", "talents[1].effectKinds[1]", "unknown class effect kind")]
+    [InlineData("\"stand.free\"", "\"condition.end\"", "talents[1].effectKinds[1]", "appears twice")]
+    [InlineData("\"stand.free\"", "\"movement.speedZero\"", "talents[1].effectKinds[1]", "only beside a flag block")]
+    [InlineData("[\"collision.enable\", \"forcedMovement.push\", \"shove.free\"]", "[]", "talents[0].effectKinds", "a talent names what it does")]
+    [InlineData("\"subject\": \"self\"", "\"subject\": \"mover\"", "talents[1].subject", "self or hitTarget")]
+    [InlineData("\"subject\": \"self\"", "\"subject\": \"perLine\"", "talents[1].subject", "self or hitTarget")]
+    [InlineData("\"option.vanguard.press\"", "\"option.vanguard.shove\"", "talents[2].modifies", "names no feature of classes/classes.json and no record of classes/options.json")]
+    [InlineData("\"feature.vanguard.patch_up\"", "\"feature.vanguard.techniques\"", "talents[1].modifies", "does nothing but offer options")]
+    [InlineData("\"feature.vanguard.patch_up\"", "\"option.vanguard.press\"", "talents[1].trigger", "\"option.vanguard.press\" has the trigger onHit")]
+    [InlineData(Grim, "\"subject\": \"self\", \"trigger\": \"onHit\",\n   \"modifies\": \"feature.vanguard.patch_up\"", "talents[1].trigger", "\"feature.vanguard.patch_up\" has the trigger bonusAction")]
+    [InlineData(Grim, "\"subject\": \"self\", \"trigger\": \"bonusAction\"", "talents[1].trigger", "the talent modifies none")]
+    [InlineData(Drive, "\"subject\": \"hitTarget\", \"trigger\": \"keyedHit\",\n   \"pool\": \"pool.drive_through\"", "talents[0].trigger", "the talent modifies none")]
+    [InlineData("\"pool.drive_through\"", "\"pool.techniques\"", "talents[0].pool", "a talent adds no named pool")]
+    [InlineData("\"pool.drive_through\"", "\"pool.nobody\"", "talents[0].pool", "names no turn allowance")]
+    [InlineData(", " + Ends, "", "talents[1].ends", "and only one, lists the conditions it ends")]
+    [InlineData(Ends, "\"ends\": []", "talents[1].ends", "and only one, lists the conditions it ends")]
+    [InlineData("\"modifies\": \"option.vanguard.press\"", "\"modifies\": \"option.vanguard.press\", \"ends\": [\"cond.dazed\"]", "talents[2].ends", "and only one, lists the conditions it ends")]
+    [InlineData("\"cond.bleeding\"", "\"cond.dazed\"", "talents[1].ends[2]", "appears twice")]
+    [InlineData("\"cond.bleeding\"", "\"cond.staggered\"", "talents[1].ends[2]", "names no record of conditions/conditions.json")]
+    [InlineData("\"cond.bleeding\"", "\"cond.steeled\"", "talents[1].ends[2]", "names no record of conditions/conditions.json")] // defined in code
+    [InlineData("\"cond.bleeding\"", "\"bleeding\"", "talents[1].ends[2]", "does not start with \"cond.\"")]
+    [InlineData(Drive, Drive + ", \"requires\": \"stance.bar_the_way\"", "talents[0].requires", "")] // a field without a reader
+    [InlineData(Drive, Drive + ", \"sharesToppleCount\": true", "talents[0].sharesToppleCount", "")] // M1-21d, with its reader
+    public void Refusals(string from, string to, string field, string says) => RefusedSaying(File, "$." + field, says, Swap(File, from, to));
+
+    [Theory]
+    [InlineData("name")]
+    [InlineData("text")]
+    public void A_talent_has_a_name_and_a_text(string part) =>
+        RefusedSaying(File, "$.talents[2].id", $"\"talent.vanguard.pivot.{part}\"", Swap("strings/en.json", $"\"talent.vanguard.pivot.{part}\"", $"\"talent.vanguard.pivot.{part}.gone\""));
+
+    /// <summary>The text is of the field <c>line</c>: a key of another field is not enough.</summary>
+    [Fact]
+    public void A_talents_text_is_a_line() =>
+        RefusedSaying(
+            File, "$.talents[2].id", "there is no line string \"talent.vanguard.pivot.text\"",
+            ("strings/en.json", text =>
+            {
+                int key = text.IndexOf("\"talent.vanguard.pivot.text\"", StringComparison.Ordinal);
+                int field = text.IndexOf("\"line\"", key, StringComparison.Ordinal);
+                return text[..field] + "\"name\"" + text[(field + "\"line\"".Length)..];
+            }));
+
+    [Theory]
+    [InlineData(EffectTrigger.OwnTurn, "ownTurn")]
+    [InlineData(EffectTrigger.TechniquePaid, "techniquePaid")]
+    public void A_talent_that_modifies_nothing_may_act_on_its_own_turn_or_on_a_paid_Technique(EffectTrigger trigger, string token) =>
+        Assert.Equal(
+            trigger,
+            ItemFixtures.RepositoryWith(Swap(File, Drive, Drive.Replace("onHit", token, StringComparison.Ordinal))).Find<TalentDefinition>("talent.vanguard.drive_through")!.Trigger);
+
+    [Fact]
+    public void Every_field_of_a_talent_record_is_in_the_canonical_bytes()
+    {
+        var talent = new TalentDefinition(File, "talent.a", Wave.M1, ["stand.free"], EffectSubject.Self, EffectTrigger.OnHit, "option.a", "pool.a", ["cond.a"]);
+        TalentDefinition[] others =
+        [
+            talent with { Id = "talent.b" }, talent with { Wave = Wave.M2 }, talent with { EffectKinds = ["shove.free"] },
+            talent with { Subject = EffectSubject.HitTarget }, talent with { Trigger = EffectTrigger.OwnTurn }, talent with { Modifies = null },
+            talent with { Pool = null }, talent with { Ends = [] },
+        ];
+        Assert.All(others, o => Assert.NotEqual(Digest.Of(talent), Digest.Of(o)));
+    }
+}
=== tests/Core.Tests/VanguardCheckTests.cs
@@ -670,2 +670,3 @@
-        Assert.Empty(Run(
-            new TechniquePushCheck(), Swap(Abilities, PressRecord, bonus), Swap(Options, Trigger + "\"onHit\"", Trigger + "\"bonusAction\"")));
+        Assert.Empty(RunWith(
+            new TechniquePushCheck(), [TalentsKind.File], Swap(Abilities, PressRecord, bonus), Swap(Options, Trigger + "\"onHit\"", Trigger + "\"bonusAction\""),
+            Swap(TalentsKind.File, "\"onHit\",\n   \"modifies\"", "\"bonusAction\",\n   \"modifies\""))); // Pivot has Press's trigger
```

- [ ] **Step 2: Run them and see them fail.** `dotnet build tests/Core.Tests`: CS0103 for `TalentsKind`.
- [ ] **Step 3: Write the content.** The pool goes last in the file, after `pool.techniques`; each text goes after its talent's name.

```diff
=== content/classes/pools.json
@@ -4 +4,2 @@
-  {"id": "pool.techniques", "kind": "named", "refill": "rest", "max": {"byLevel": [2, 2, 2]}}
+  {"id": "pool.techniques", "kind": "named", "refill": "rest", "max": {"byLevel": [2, 2, 2]}},
+  {"id": "pool.drive_through", "kind": "turnAllowance", "refill": "turn", "max": {"byLevel": [1, 1, 1]}}
=== content/classes/talents.json (new)
@@ -0,0 +1,8 @@
+{"talents": [
+  {"id": "talent.vanguard.drive_through", "wave": "M1", "effectKinds": ["collision.enable", "forcedMovement.push", "shove.free"], "subject": "hitTarget", "trigger": "onHit",
+   "pool": "pool.drive_through"},
+  {"id": "talent.vanguard.grim_resolve", "wave": "M1", "effectKinds": ["condition.end", "stand.free"], "subject": "self", "trigger": "bonusAction",
+   "modifies": "feature.vanguard.patch_up", "ends": ["cond.dazed", "cond.frightened", "cond.bleeding"]},
+  {"id": "talent.vanguard.pivot", "wave": "M1", "effectKinds": ["collision.enable", "forcedMovement.pull", "forcedMovement.shift"], "subject": "hitTarget", "trigger": "onHit",
+   "modifies": "option.vanguard.press"}
+]}
=== content/strings/en.json
@@ -286,0 +287 @@
+    {"key": "talent.vanguard.drive_through.text", "text": "Once per round, when Press or Empower pushes a target you hit, you may also Shove it if your Shove can reach it. If the Shove succeeds, the push goes 1 square farther or, on your own turn, the target falls Prone instead.", "field": "line"},
@@ -287,0 +289 @@
+    {"key": "talent.vanguard.grim_resolve.text", "text": "Patch Up also ends one of Dazed, Frightened or Bleeding on you, and you stand up from Prone at no movement cost.", "field": "line"},
@@ -288,0 +291 @@
+    {"key": "talent.vanguard.pivot.text", "text": "On your own turn, Press may instead pull the target, or shift it 1 square around you. Your weapon then does not also push it.", "field": "line"},
```

- [ ] **Step 4: Write the code.**
  - `ClassEffectKinds.Allowed` gains, in ordinal place: `condition.end`, `forcedMovement.pull`, `forcedMovement.shift`, `shove.free`, `stand.free`.
  - `ContentKinds.All`: `new TalentsKind()` after `new StancesKind()`. Its category for the name registry is `"ability"`; `IdsAreContentIds` is true; `ReadByGeneration` stays false.
  - `ClassesKind.Resolve`: a ladder option of the choice `talent` names a record of `classes/talents.json`, else `"{id}" names no record of classes/talents.json.` Its strings are the talent kind's to ask for.
  - The refusals of the talent kind, at `$.talents[i].<key>`:

| Key | When | Text |
|---|---|---|
| `effectKinds` | empty (an unknown, repeated or condition's kind is refused by `ClassEffectKinds.Read`) | `a talent names what it does.` |
| `wave` | not a wave | `ClassJson.Wave`'s |
| `subject` | not `self` or `hitTarget` | `a talent's subject is self or hitTarget.` |
| `modifies` | no feature of any class and no option | `"{id}" names no feature of classes/classes.json and no record of classes/options.json.` |
| `modifies` | a feature with options | `"{id}" does nothing but offer options; a talent modifies one of them.` |
| `trigger` | not that of what it modifies | `"{id}" has the trigger {token}; what modifies it has the same.` |
| `trigger` | no `modifies`, and not `onHit`, `ownTurn` or `techniquePaid` | `the trigger {token} is another record's, and the talent modifies none.` |
| `pool` | not a `turnAllowance` record | `"{pool}" names no turn allowance of classes/pools.json; a talent adds no named pool (VG 7.9).` |
| `ends` | present without `condition.end`, or the reverse | `a talent that names condition.end, and only one, lists the conditions it ends.` |
| `ends[j]` | no condition record | `"{id}" names no record of conditions/conditions.json.` |
| `id` | no `<id>.name` (field `name`) or `<id>.text` (field `line`) | `ClassJson.NeedString`'s |

- [ ] **Step 5: Run the verification set.** Expected Core.Tests: **9,824**.
- [ ] **Step 6: Mutation checks.** All in `TalentDefinition.cs` unless a file is named.

| Change | Fails | One of them |
|---|---|---|
| `TalentDefinition.cs`: `if (kinds.IsEmpty)` → `if (false)` | 1 | `TalentRecordTests.Refusals` |
| `TalentDefinition.cs`: `if (subject is not (EffectSubject.Self or EffectSubject.HitTarget))` → `if (false)` | 2 | `TalentRecordTests.Refusals` |
| `TalentDefinition.cs`: `if (modifies is null && trigger is not` → `if (false && trigger is not` | 2 | `TalentRecordTests.Refusals` |
| `TalentDefinition.cs`: `if (ends.IsEmpty == kinds.Contains(ClassEffectKinds.EndCondition))` → `if (false)` | 3 | `TalentRecordTests.Refusals` |
| `TalentDefinition.cs`: `trigger != talent.Trigger)` → `false && trigger != talent.Trigger)` | 2 | `TalentRecordTests.Refusals` |
| `TalentDefinition.cs`: `is not { Kind: PoolKind.TurnAllowance })` → `is null)` | 1 | `TalentRecordTests.Refusals` |
| `TalentDefinition.cs`: `if (talent.Pool is { } pool &&` → `if (talent.Pool is { } pool && false &&` | 2 | `TalentRecordTests.Refusals` |
| `TalentDefinition.cs`: `if (set.Find<ConditionDefinition>(talent.Ends[j]) is null)` → `if (false)` | 2 | `TalentRecordTests.Refusals` |
| `TalentDefinition.cs`: `ClassJson.NeedString(set, FileName, Member(at, "id"), talent.Id + ".name", StringField.Name);` → removed | 1 | `TalentRecordTests.A_talent_has_a_name_and_a_text` |
| `TalentDefinition.cs`: `ClassJson.NeedString(set, FileName, Member(at, "id"), talent.Id + ".text", StringField.Line);` → removed | 2 | `TalentRecordTests.A_talent_has_a_name_and_a_text` |
| `ClassesKind.cs`: `NeedRecord<TalentDefinition>(set, at, option, TalentsKind.File);` → removed | 1 | `ClassRecordTests.Ladder_refusals` |
| `TalentDefinition.cs`: `IdsAreContentIds => true` → `IdsAreContentIds => false` | 1 | `TalentRecordTests.The_kind_names_its_records_and_generation_does_not_read_it` |
| `TalentDefinition.cs`: `w.List(7, Ends, (iw` → `w.List(7, EffectKinds, (iw` | 1 | `TalentRecordTests.Every_field_of_a_talent_record_is_in_the_canonical_bytes` |
| `classes.json`: `"pool.techniques", "pool.surge"],` → `"pool.techniques", "pool.surge", "pool.drive_through"],` | 28 | `ClassCheckTests.A_class_without_a_camp_pool_fails` |
| `talents.json`: `"cond.dazed", "cond.frightened"` → `"cond.frightened", "cond.dazed"` | 4 | `ClassFlagTests.A_table_without_the_conditions_file_is_refused` |
| `classes.json`: `"talent.vanguard.pivot",` → removed | 6 | `ClassCheckTests.An_item_naming_a_class_layer_id_fails` |
| `TalentDefinition.cs`: `ClassJson.NeedString(set, FileName, Member(at, "id"), talent.Id + ".text", StringField.Line);` → `if (set.Find<StringEntry>(talent.Id + ".text") is null) { throw Fail(Member(at, "id"), "\"" + talent.Id + ".text\""); }` | 1 | `TalentRecordTests.A_talents_text_is_a_line` |
| `TalentDefinition.cs`: `ClassJson.Wave(file, Member(at, "wave"), t.Wave)` → `Wave.M1` | 1 | `TalentRecordTests.Refusals` |

- [ ] **Step 7: Commit.**

```bash
git add content/classes/talents.json content/classes/pools.json content/strings/en.json src/Core/Classes/TalentDefinition.cs src/Core/Classes/ClassEffectKinds.cs src/Core/Classes/ClassesKind.cs src/Core/Content/ContentKind.cs src/Core/Content/ContentHashes.g.cs tests/Core.Tests/TalentRecordTests.cs tests/Core.Tests/ClassCheckTests.cs tests/Core.Tests/ClassFlagTests.cs tests/Core.Tests/ClassNameTests.cs tests/Core.Tests/ClassRecordTests.cs tests/Core.Tests/ClassesTests.cs tests/Core.Tests/OptionRecordTests.cs tests/Core.Tests/PoolRecordTests.cs tests/Core.Tests/VanguardCheckTests.cs
git commit -m "M1-21a: the talent records and their turn allowance"
```

### Task 2: The Weaponmaster's record

**Files:**
- Create: `src/Core/Classes/SubclassDefinition.cs`, `src/Core/Classes/ClassFeatures.cs`, `content/classes/subclasses.json`, `tests/Core.Tests/SubclassRecordTests.cs`
- Modify: `content/classes/pools.json`, `content/strings/en.json`; `src/Core/Classes/ClassEffectKinds.cs`, `ClassesKind.cs`, `TalentDefinition.cs`; `src/Core/Content/ContentKind.cs`; `tests/Core.Tests/{ClassNameTests,ClassRecordTests,ClassesTests,OptionRecordTests,PoolRecordTests,TalentRecordTests}.cs`
- Generated: `src/Core/Content/ContentHashes.g.cs`

**Interfaces:**
- Consumes: Task 1's `TalentsKind`; `ClassFeature`, `FeatureTag`, `LinkOnce` and the feature code of `ClassesKind`.
- Produces:

```csharp
public sealed record SubclassDefinition(
    string File, string Id, Wave Wave, ImmutableArray<string> MechanicIds, ImmutableArray<ClassFeature> Features)
    : ContentRecord(File, Id);   // canonical: BeginRecord(4), in this order
public sealed class SubclassesKind : ContentKind, INamedRecordSource { public const string File = "classes/subclasses.json"; }
internal static class ClassFeatures
{
    public const int SubclassLevel = 3;
    public static ImmutableArray<ClassFeature> Read(ContentFile file, string field, FeatureDto?[]? items, ImmutableArray<string>? pools); // null: a subclass's
    public static void Resolve(ContentSet set, string file, string field, ImmutableArray<ClassFeature> features);
}
public static class ClassEffectKinds { public const string EmpowerFree = "cost.free.empower"; }
internal static class ClassJson
{
    public static ImmutableArray<T> Enums<T>(ContentFile file, string field, string?[] items) where T : struct, Enum;
    public static int Level(ContentFile file, string field, int? value, int from = 1);
    public static T NeedRecord<T>(ContentSet set, string file, string at, string id, string recordFile) where T : ContentRecord;
    public static ImmutableArray<string> MechanicIds(ContentFile file, string field, string?[]? items);
}
```

- [ ] **Step 1: Write the failing tests.**

```diff
=== tests/Core.Tests/ClassNameTests.cs
@@ -23 +23 @@
-            ["Vanguard", "Patch Up", "Techniques", "Onslaught", "Momentum", "Empower", "Hew", "Press", "Bar the Way", "Drive Through", "Grim Resolve", "Pivot"],
+            ["Vanguard", "Patch Up", "Techniques", "Onslaught", "Momentum", "Empower", "Hew", "Press", "Bar the Way", "Weaponmaster", "Practised Hand", "Drive Through", "Grim Resolve", "Pivot"],
@@ -25 +25 @@
-        Assert.Equal(["class", .. Enumerable.Repeat("ability", 11)], names.Select(n => n.Category));
+        Assert.Equal(["class", .. Enumerable.Repeat("ability", 8), "subclass", .. Enumerable.Repeat("ability", 4)], names.Select(n => n.Category));
=== tests/Core.Tests/ClassRecordTests.cs
@@ -107 +107 @@
-        Assert.Equal(4, copy.Pools.Length);
+        Assert.Equal(5, copy.Pools.Length);
@@ -173,0 +174 @@
+    [InlineData("\"trigger\": \"techniquePaid\"", "\"trigger\": \"onHit\"", "features[3].trigger", "the feature links no ability")] // a subclass's may
@@ -226,0 +228 @@
+    [InlineData("[\"subclass.vanguard.weaponmaster\"], \"recommended\": \"subclass.vanguard.weaponmaster\"", "[\"subclass.nobody\"], \"recommended\": \"subclass.nobody\"", "ladder[2].options[0]", "names no record of classes/subclasses.json")]
@@ -236 +237,0 @@
-    [InlineData("subclass.vanguard.weaponmaster.preview", "ladder[2].options[0]", "there is no line string")]
=== tests/Core.Tests/ClassesTests.cs
@@ -48 +48 @@
-        Assert.Equal(4, Rules.Pools.Length);
+        Assert.Equal(5, Rules.Pools.Length);
=== tests/Core.Tests/OptionRecordTests.cs
@@ -146 +146 @@
-                "action.extra", "attack.noAdjacentDisadvantage", "cleave.anyAdjacent", "collision.enable", "condition.end", "cost.free.momentum",
+                "action.extra", "attack.noAdjacentDisadvantage", "cleave.anyAdjacent", "collision.enable", "condition.end", "cost.free.empower", "cost.free.momentum",
=== tests/Core.Tests/PoolRecordTests.cs
@@ -56 +56 @@
-        Assert.Equal(["pool.drive_through", "pool.rest", "pool.second_wind", "pool.surge", "pool.techniques"], rules.Pools.Select(p => p.Id));
+        Assert.Equal(["pool.drive_through", "pool.practised_hand", "pool.rest", "pool.second_wind", "pool.surge", "pool.techniques"], rules.Pools.Select(p => p.Id));
@@ -71 +71 @@
-        Assert.Equal(4, rules.Pools.Length);
+        Assert.Equal(5, rules.Pools.Length);
@@ -176 +176 @@
-        Assert.Equal(["pool.drive_through"], pools.Select(p => p.Id));
+        Assert.Equal(["pool.drive_through", "pool.practised_hand"], pools.Select(p => p.Id));
@@ -198 +198 @@
-        RefusedSaying(File, "$.pools[4].refill", "and only one, has the refill", Append(File, Allowance.Replace("\"turn\"", "\"rest\"", StringComparison.Ordinal)));
+        RefusedSaying(File, "$.pools[5].refill", "and only one, has the refill", Append(File, Allowance.Replace("\"turn\"", "\"rest\"", StringComparison.Ordinal)));
@@ -202 +202 @@
-        RefusedSaying(File, "$.pools[4].max.byLevel[2]", "holds exactly 1", Append(File, Allowance.Replace("[1, 1, 1]", "[1, 1, 2]", StringComparison.Ordinal)));
+        RefusedSaying(File, "$.pools[5].max.byLevel[2]", "holds exactly 1", Append(File, Allowance.Replace("[1, 1, 1]", "[1, 1, 2]", StringComparison.Ordinal)));
=== tests/Core.Tests/SubclassRecordTests.cs (new)
@@ -0,0 +1,110 @@
+using Dungeon.Core.Canonical;
+using Dungeon.Core.ClassModel;
+using Dungeon.Core.Content;
+using Dungeon.Core.Items;
+using Dungeon.Core.Validation;
+using Xunit;
+using static Dungeon.Core.Tests.ClassRecordKit;
+
+namespace Dungeon.Core.Tests;
+
+/// <summary>M1-21a Task 2: the subclass records (<c>classes/subclasses.json</c>; CL 7.4, 12.1; VG 8, 8.1).</summary>
+public class SubclassRecordTests
+{
+    private const string File = SubclassesKind.File;
+    private const string Strings = "strings/en.json";
+    private const string Hand = "\"pool\": \"pool.practised_hand\", \"effectKinds\": [\"cost.free.empower\"], \"subject\": \"hitTarget\", \"trigger\": \"onHit\"";
+
+    [Fact]
+    public void The_Weaponmaster_loads_with_Practised_Hand_at_level_3()
+    {
+        var subclass = Assert.Single(ItemFixtures.Repository().All<SubclassDefinition>());
+        Assert.Equal(("subclass.vanguard.weaponmaster", Wave.M1), (subclass.Id, subclass.Wave));
+        Assert.Equal(["free_empower"], subclass.MechanicIds.ToArray());
+
+        var hand = Assert.Single(subclass.Features);
+        Assert.Equal(("feature.vanguard.practised_hand", 3, "pool.practised_hand"), (hand.Id, hand.Level, hand.Pool));
+        Assert.Equal([ClassEffectKinds.EmpowerFree], hand.EffectKinds.ToArray());
+        Assert.Equal((EffectSubject.HitTarget, EffectTrigger.OnHit), (hand.Subject, hand.Trigger));
+        Assert.Null(hand.Ability);
+        Assert.Null(hand.Flag);
+        Assert.Empty(hand.Options);
+    }
+
+    [Fact]
+    public void The_records_are_the_level_3_menu()
+    {
+        var set = ItemFixtures.Repository();
+        Assert.Equal(set.Find<ClassDefinition>("class.vanguard")!.Ladder[2].Options, set.All<SubclassDefinition>().Select(s => s.Id));
+    }
+
+    [Fact]
+    public void The_kind_names_its_records_and_generation_does_not_read_it()
+    {
+        var kind = Assert.Single(ContentKinds.All, k => k is SubclassesKind);
+        Assert.Equal((File, "subclasses", true, false), (kind.FileName, kind.ArrayName, kind.IdsAreContentIds, kind.ReadByGeneration));
+        var names = ((INamedRecordSource)kind).NamedRecords(ItemFixtures.Repository());
+        Assert.Equal([("Weaponmaster", "subclass"), ("Practised Hand", "ability")], names.Select(n => (n.DisplayName, n.Category)));
+        Assert.Equal(["$.subclasses[0].id", "$.subclasses[0].features[0].id"], names.Select(n => n.Field));
+    }
+
+    [Theory]
+    [InlineData("\"subclass.vanguard.weaponmaster\"", "\"vanguard.weaponmaster\"", "id", "does not start with \"subclass.\"")]
+    [InlineData("\"wave\": \"M1\"", "\"wave\": \"M9\"", "wave", "unknown wave")]
+    [InlineData("[\"free_empower\"]", "[]", "mechanicIds", "the list is empty")]
+    [InlineData("[\"free_empower\"]", "[\"free_empower\", \"free_empower\"]", "mechanicIds[1]", "appears twice")]
+    [InlineData("[\"free_empower\"]", "[\"Free Empower\"]", "mechanicIds[0]", "is not a content id")]
+    [InlineData("\"level\": 3", "\"level\": 2", "features[0].level", "the built levels are 3 to 3")]
+    [InlineData("\"level\": 3", "\"level\": 4", "features[0].level", "the built levels are 3 to 3")]
+    [InlineData("\"level\": 3", "\"level\": 3, \"tags\": [\"chassisOnly\"]", "features[0].tags", "a tag marks a class's own feature")]
+    [InlineData("\"pool.practised_hand\"", "\"pool.nobody\"", "features[0].pool", "names no record of classes/pools.json")]
+    [InlineData("\"onHit\"", "\"bonusAction\"", "features[0].trigger", "is an ability's cost, and the feature links no ability")]
+    [InlineData("\"onHit\"", "\"keyedHit\"", "features[0].trigger", "is an ability's cost, and the feature links no ability")]
+    [InlineData("\"feature.vanguard.practised_hand\"", "\"feature.vanguard.patch_up\"", "features[0].id", "is already a feature of a class")]
+    [InlineData("\"mechanicIds\"", "\"lean\": \"damage\", \"mechanicIds\"", "lean", "")] // a field without a reader
+    public void Refusals(string from, string to, string field, string says) =>
+        RefusedSaying(File, "$.subclasses[0]." + field, says, Swap(File, from, to));
+
+    [Fact]
+    public void A_subclass_without_a_feature_is_refused() =>
+        RefusedSaying(File, "$.subclasses[1].features", "gives at least one feature", Append(File, "{\"id\": \"subclass.test\", \"wave\": \"M1\", \"mechanicIds\": [\"a\"], \"features\": []}"));
+
+    [Fact]
+    public void A_feature_of_two_subclasses_is_refused() =>
+        RefusedSaying(
+            File, "$.subclasses[1].features[0].id", "or of another subclass",
+            Append(File, "{\"id\": \"subclass.test\", \"wave\": \"M1\", \"mechanicIds\": [\"a\"], \"features\": [{\"id\": \"feature.vanguard.practised_hand\", \"level\": 3, " + Hand + "}]}"),
+            Append(Strings, Row("subclass.test.name", "Fixture subclass", "name"), Row("subclass.test.preview", "Fixture.", "line")));
+
+    [Theory]
+    [InlineData("subclass.vanguard.weaponmaster.name", "id")]
+    [InlineData("subclass.vanguard.weaponmaster.preview", "id")]
+    [InlineData("feature.vanguard.practised_hand.name", "features[0].id")]
+    [InlineData("feature.vanguard.practised_hand.text", "features[0].id")]
+    public void A_missing_string_is_refused_at_the_record_that_needs_it(string key, string field) =>
+        RefusedSaying(File, "$.subclasses[0]." + field, $"\"{key}\"", Swap(Strings, $"\"{key}\"", $"\"{key}.gone\""));
+
+    /// <summary>What a static check refuses must load: a named pool, a button and an option, each on a subclass's feature.</summary>
+    [Theory]
+    [InlineData("\"pool\": \"pool.techniques\", \"options\": [\"option.vanguard.hew\"]")]
+    [InlineData("\"pool\": \"pool.surge\", \"effectKinds\": [\"action.extra\"], \"subject\": \"self\", \"trigger\": \"ownTurn\", \"ability\": \"ability.vanguard.onslaught\"")]
+    public void A_feature_may_offer_an_option_or_link_an_ability(string body) =>
+        Assert.Single(ItemFixtures.RepositoryWith(Swap(File, Hand, body)).All<SubclassDefinition>());
+
+    [Fact]
+    public void A_feature_whose_ability_spends_another_pool_is_refused_as_a_classs_is() =>
+        RefusedSaying(
+            File, "$.subclasses[0].features[0].ability", "spends \"pool.surge\"",
+            Swap(File, Hand, "\"effectKinds\": [\"action.extra\"], \"subject\": \"self\", \"trigger\": \"ownTurn\", \"ability\": \"ability.vanguard.onslaught\""));
+
+    [Fact]
+    public void Every_field_of_a_subclass_record_is_in_the_canonical_bytes()
+    {
+        var subclass = Assert.Single(ItemFixtures.Repository().All<SubclassDefinition>());
+        SubclassDefinition[] others =
+        [
+            subclass with { Id = "subclass.b" }, subclass with { Wave = Wave.M2 }, subclass with { MechanicIds = ["b"] }, subclass with { Features = [] },
+        ];
+        Assert.All(others, o => Assert.NotEqual(Digest.Of(subclass), Digest.Of(o)));
+    }
+}
=== tests/Core.Tests/TalentRecordTests.cs
@@ -61,0 +62 @@
+    [InlineData("\"option.vanguard.press\"", "\"feature.vanguard.practised_hand\"", "talents[2].modifies", "names no feature of classes/classes.json")] // a subclass's
```

- [ ] **Step 2: Run them and see them fail.** `dotnet build tests/Core.Tests`: CS0103 for `SubclassesKind`.
- [ ] **Step 3: Write the content.**

```diff
=== content/classes/pools.json
@@ -5 +5,2 @@
-  {"id": "pool.drive_through", "kind": "turnAllowance", "refill": "turn", "max": {"byLevel": [1, 1, 1]}}
+  {"id": "pool.drive_through", "kind": "turnAllowance", "refill": "turn", "max": {"byLevel": [1, 1, 1]}},
+  {"id": "pool.practised_hand", "kind": "turnAllowance", "refill": "turn", "max": {"byLevel": [1, 1, 1]}}
=== content/classes/subclasses.json (new)
@@ -0,0 +1,5 @@
+{"subclasses": [
+  {"id": "subclass.vanguard.weaponmaster", "wave": "M1", "mechanicIds": ["free_empower"],
+   "features": [
+     {"id": "feature.vanguard.practised_hand", "level": 3, "pool": "pool.practised_hand", "effectKinds": ["cost.free.empower"], "subject": "hitTarget", "trigger": "onHit"}]}
+]}
=== content/strings/en.json
@@ -124,0 +125,2 @@
+    {"key": "feature.vanguard.practised_hand.name", "text": "Practised Hand", "field": "name"},
+    {"key": "feature.vanguard.practised_hand.text", "text": "Once per round, when you hit with a verb that has an Empower line, you may apply that line without spending a Technique.", "field": "line"},
```

- [ ] **Step 4: Move the feature code.** `FeatureDto`, `ReadFeature`, the features half of `Resolve` and `LinkOnce` go from `ClassesKind` to `ClassFeatures`; `Enums`, `Level` and `NeedRecord` to `ClassJson`. No text changes for a class. For a subclass (`pools` null): the level starts at 3; `tags` is refused with `a tag marks a class's own feature; a subclass's has none.`; the pool is not held against a class; the trigger `onHit` needs no ability. In `TalentsKind.Resolve` the lookup of each `ends[j]` becomes `ClassJson.NeedRecord<ConditionDefinition>(set, FileName, Item(Member(at, "ends"), j), talent.Ends[j], "conditions/conditions.json")`; its text does not change.
- [ ] **Step 5: Write the kind.** `new SubclassesKind()` goes before `new TalentsKind()` in `ContentKinds.All`. It names each subclass (category `"subclass"`), then its features (`"ability"`). It refuses an empty `mechanicIds` (`the list is empty.`), an empty `features` (`a subclass gives at least one feature.`), a feature id that a class or an earlier subclass has (`"{id}" is already a feature of a class or of another subclass.`), a feature `pool` that is no record (`"{id}" names no record of classes/pools.json.`, by `ClassJson.NeedRecord<PoolRecord>`, at `features[j].pool`), and a missing `<id>.name` or `<id>.preview`. A ladder option of the choice `subclass` names a record of `classes/subclasses.json`. Correct the summary of `ClassesKind` (each ladder option names a record of `TalentsKind` or `SubclassesKind`, which need their own strings) and that of its `NamedRecords`.
- [ ] **Step 6: Run the verification set** and the name list. Expected Core.Tests: **9,852**.
- [ ] **Step 7: Mutation checks.**

| Change | Fails | One of them |
|---|---|---|
| `ClassFeatures.cs`: `from: pools is null ? SubclassLevel : 1` → `from: 1` | 2 | `SubclassRecordTests.Refusals` |
| `ClassFeatures.cs`: `if (pools is null && f.Tags is not null)` → `if (false)` | 1 | `SubclassRecordTests.Refusals` |
| `ClassFeatures.cs`: `&& !(pools is null && trigger == EffectTrigger.OnHit))` → `)` | 1093 | `AR171CheckTests.Rule_12_an_armour_verb_without_a_price_fails` |
| `ClassFeatures.cs`: `&& !(pools is null && trigger == EffectTrigger.OnHit))` → `&& !(trigger == EffectTrigger.OnHit))` | 1 | `ClassRecordTests.Feature_refusals` |
| `ClassFeatures.cs`: `&& !(pools is null && trigger == EffectTrigger.OnHit))` → `&& pools is not null)` | 2 | `SubclassRecordTests.Refusals` |
| `SubclassDefinition.cs`: `if (feature.Pool is { } pool)` → `if (feature.Pool is { } pool && false)` | 1 | `SubclassRecordTests.Refusals` |
| `SubclassDefinition.cs`: `set.All<ClassDefinition>().SelectMany(c => c.Features).Select(f => f.Id).ToList()` → `new System.Collections.Generic.List<string>()` | 1 | `SubclassRecordTests.Refusals` |
| `SubclassDefinition.cs`: `taken.Add(feature.Id);` → removed | 1 | `SubclassRecordTests.A_feature_of_two_subclasses_is_refused` |
| `SubclassDefinition.cs`: `subclass.Features.IsEmpty ? throw Fail(featuresField, "a subclass gives at least one feature.") : subclass` → `subclass` | 1 | `SubclassRecordTests.A_subclass_without_a_feature_is_refused` |
| `SubclassDefinition.cs`: `ClassJson.NeedString(set, FileName, Member(at, "id"), subclass.Id + ".name", StringField.Name);` → removed | 1 | `SubclassRecordTests.A_missing_string_is_refused_at_the_record_that_needs_it` |
| `SubclassDefinition.cs`: `ClassJson.NeedString(set, FileName, Member(at, "id"), subclass.Id + ".preview", StringField.Line);` → removed | 1 | `SubclassRecordTests.A_missing_string_is_refused_at_the_record_that_needs_it` |
| `SubclassDefinition.cs`: `ClassFeatures.Resolve(set, FileName, featuresField, subclass.Features);` → removed | 3 | `SubclassRecordTests.A_feature_whose_ability_spends_another_pool_is_refused_as_a_classs_is` |
| `ClassEffectKinds.cs`: `return ids.IsEmpty ?` → `return false ?` | 1 | `SubclassRecordTests.Refusals` |
| `SubclassDefinition.cs`: `w.List(2, MechanicIds,` → `w.List(2, ImmutableArray<string>.Empty,` | 1 | `SubclassRecordTests.Every_field_of_a_subclass_record_is_in_the_canonical_bytes` |
| `ClassesKind.cs`: `ClassJson.NeedRecord<SubclassDefinition>(set, File, at, option, SubclassesKind.File);` → removed | 1 | `ClassRecordTests.Ladder_refusals` |
| `SubclassDefinition.cs`: `subclass.Id, "subclass")` → `subclass.Id, "class")` | 2 | `ClassNameTests.The_class_kinds_name_their_records` |
| `pools.json`: `"pool.practised_hand", "kind": "turnAllowance", "refill": "turn"` → `"pool.practised_hand", "kind": "named", "refill": "rest"` | 5 | `ClassCheckTests.A_rest_tool_whose_pool_does_not_serve_it_fails` |
| `SubclassDefinition.cs`: `ClassJson.Wave(file, Member(at, "wave"), row.Wave)` → `Wave.M1` | 1 | `SubclassRecordTests.Refusals` |
| `TalentDefinition.cs`: `.SelectMany(c => c.Features)` → `.SelectMany(c => c.Features).Concat(set.All<SubclassDefinition>().SelectMany(s => s.Features))` | 1 | `TalentRecordTests.Refusals` |

- [ ] **Step 8: Commit.**

```bash
git add content/classes/subclasses.json content/classes/pools.json content/strings/en.json src/Core/Classes/SubclassDefinition.cs src/Core/Classes/ClassFeatures.cs src/Core/Classes/ClassEffectKinds.cs src/Core/Classes/ClassesKind.cs src/Core/Classes/TalentDefinition.cs src/Core/Content/ContentKind.cs src/Core/Content/ContentHashes.g.cs tests/Core.Tests/SubclassRecordTests.cs tests/Core.Tests/ClassNameTests.cs tests/Core.Tests/ClassRecordTests.cs tests/Core.Tests/ClassesTests.cs tests/Core.Tests/OptionRecordTests.cs tests/Core.Tests/PoolRecordTests.cs tests/Core.Tests/TalentRecordTests.cs
git commit -m "M1-21a: the Weaponmaster record and the ladder's links"
```

### Task 3: Topple's count belongs to the verbs that share it

**Files:**
- Modify: `content/items/verbs.json`; `src/Core/Items/VerbDefinition.cs`; `src/Core/Abilities/WeaponAttack.cs` (`ToppleSave`), `Resolution.cs` (where `RoundKeys.Topple` is marked); `tests/Core.Tests/{ToppleTests,VerbRecordTests}.cs`
- Generated: `src/Core/Content/ContentHashes.g.cs`

**Interfaces:**
- Produces: `VerbDefinition`'s last parameter, `bool SharesToppleCount` (canonical field 19, `BeginRecord(20)`); JSON key `sharesToppleCount`, optional, default false.

- [ ] **Step 1: Write the failing tests.**

```diff
=== tests/Core.Tests/ToppleTests.cs
@@ -2,0 +3 @@
+using Dungeon.Core.Content;
@@ -224,0 +226,28 @@
+    /// <summary>
+    /// VG 8.1 (M1-21a): the count belongs to the verbs that share it, by their records, and not to one verb's id. Without
+    /// <c>sharesToppleCount</c> an attempt adds nothing to it and does not read it.
+    /// </summary>
+    [Fact]
+    public void A_verb_that_does_not_share_the_count_neither_adds_to_it_nor_reads_it()
+    {
+        var rules = RulesWith([MonsterStrike, OnHitFixture], ContentLoader.Load(ItemFixtures.EditedRepository(
+            ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", EffectRecords(Fumbling, Mighty)) + "]}"),
+            ClassRecordKit.Swap(VerbsKind.File, "\"sharesToppleCount\": true, ", ""))));
+        StepResult Then(GameState x)
+        {
+            var first = Use(rules, x, H, F);
+            return !PlainHit(first) ? first : Use(rules, TurnOf(rules, first.State, A2), A2, F);
+        }
+
+        GameState Make(ulong seed) => Scene(rules, seed, fortitude: SturdyId, ally: true);
+        var s = Make(SeedWhere(Make, Then, PlainHit));
+
+        var first = Use(rules, s, H, F);
+        Assert.True(Saved(first, F));
+        Assert.False(GameState.RoundMarked(first.State, F, RoundKeys.Topple));
+
+        var second = Use(rules, GameState.MarkRound(TurnOf(rules, first.State, A2), F, RoundKeys.Topple), A2, F);
+        Assert.True(PlainHit(second));
+        Assert.True(Saved(second, F));
+    }
+
=== tests/Core.Tests/VerbRecordTests.cs
@@ -347,0 +348,11 @@
+    // VG 8.1 (M1-21a): the one count of saves to knock Prone that a target has each round.
+    [Fact]
+    public void Topple_and_no_other_verb_shares_its_count() =>
+        Assert.Equal(["verb.topple"], ItemFixtures.Repository().All<VerbDefinition>().Where(v => v.SharesToppleCount).Select(v => v.Id));
+
+    [Fact]
+    public void Topples_count_is_refused_on_a_verb_that_applies_no_condition() =>
+        ClassRecordKit.RefusedSaying(
+            VerbsKind.File, "$.verbs[1].sharesToppleCount", "only a verb with conditionsUsed",
+            ClassRecordKit.Swap(VerbsKind.File, "\"id\": \"verb.cleave\"", "\"id\": \"verb.cleave\", \"sharesToppleCount\": true"));
+
@@ -407,0 +419 @@
+            d with { SharesToppleCount = true },
```

- [ ] **Step 2: Run them and see them fail.** `dotnet build tests/Core.Tests`: CS1061 and CS0117 for `SharesToppleCount`.
- [ ] **Step 3: Write the content.**

```diff
=== content/items/verbs.json
@@ -16 +16 @@
-    {"id": "verb.topple", "kind": "position", "wave": "M1", "oncePer": "round", "trigger": "onHit", "modes": ["melee", "thrown", "launcher"], "previewHint": "none", "conditionsUsed": ["cond.prone"], "effectKinds": ["condition"], "optional": true, "srd": true, "srdSource": "SRD 5.2.1, Weapon Mastery Properties (p. 90): Topple", "adapted": true, "hook": "hook.verb.topple"},
+    {"id": "verb.topple", "kind": "position", "wave": "M1", "oncePer": "round", "trigger": "onHit", "modes": ["melee", "thrown", "launcher"], "previewHint": "none", "conditionsUsed": ["cond.prone"], "sharesToppleCount": true, "effectKinds": ["condition"], "optional": true, "srd": true, "srdSource": "SRD 5.2.1, Weapon Mastery Properties (p. 90): Topple", "adapted": true, "hook": "hook.verb.topple"},
```

- [ ] **Step 4: Write the code.** `ToppleSave` refuses for a marked round only if the verb shares the count, and the mark is set only if it does. The save slot and every other condition stay. At `$.verbs[i].sharesToppleCount`, true without `conditionsUsed` is refused: `only a verb with conditionsUsed, such as Topple, shares Topple's count (VG 8.1).` No existing Topple test is edited.
- [ ] **Step 5: Run the verification set.** Expected Core.Tests: **9,855**.
- [ ] **Step 6: Mutation checks.**

| Change | Fails | One of them |
|---|---|---|
| `Resolution.cs`: `if (plan.Verb!.SharesToppleCount)` → `if (true)` | 1 | `ToppleTests.A_verb_that_does_not_share_the_count_neither_adds_to_it_nor_reads_it` |
| `WeaponAttack.cs`: `(verb.SharesToppleCount && GameState.RoundMarked(s, target, RoundKeys.Topple))` → `GameState.RoundMarked(s, target, RoundKeys.Topple)` | 1 | `ToppleTests.A_verb_that_does_not_share_the_count_neither_adds_to_it_nor_reads_it` |
| `Resolution.cs`: `if (plan.Verb!.SharesToppleCount)` → `if (plan.Verb!.SharesToppleCount && plan.Verb!.Id == "x")` | 15 | `EmpowerToppleTests.Empower_gives_the_save_disadvantage` |
| `WeaponAttack.cs`: `(verb.SharesToppleCount && GameState.RoundMarked(s, target, RoundKeys.Topple))` → `false` | 3 | `EmpowerToppleTests.Empower_is_offered_where_the_save_is_rolled_worse` |
| `verbs.json`: `"sharesToppleCount": true,` → removed | 18 | `EmpowerToppleTests.Empower_gives_the_save_disadvantage` |
| `VerbDefinition.cs`: `if (sharesToppleCount && conditions.IsEmpty)` → `if (false)` | 1 | `VerbRecordTests.Topples_count_is_refused_on_a_verb_that_applies_no_condition` |
| `VerbDefinition.cs`: `w.Bool(19, SharesToppleCount);` → `w.Bool(19, false);` | 1 | `VerbRecordTests.Every_field_is_in_the_canonical_bytes` |

- [ ] **Step 7: Commit.**

```bash
git add content/items/verbs.json src/Core/Items/VerbDefinition.cs src/Core/Abilities/WeaponAttack.cs src/Core/Abilities/Resolution.cs src/Core/Content/ContentHashes.g.cs tests/Core.Tests/ToppleTests.cs tests/Core.Tests/VerbRecordTests.cs
git commit -m "M1-21a: Topple's count belongs to the verbs that share it"
```

### Task 4: `SubclassCopiesBaseLean`, `SubclassAddsPool`, `TurnAllowanceNoDamage`

**Files:**
- Create: `src/Core/Validation/Checks/PickChecks.cs`, `tests/Core.Tests/PickCheckTests.cs`
- Modify: `content/classes/classes.json`, `content/registry/checks.json`; `src/Core/Classes/ClassDefinition.cs`, `ClassesKind.cs`; `src/Core/Validation/StaticChecks.cs`, `src/Core/Validation/Checks/ClassChecks.cs`; `tests/Core.Tests/{ClassFixtures,ClassRecordTests}.cs`
- Generated: `src/Core/Content/ContentHashes.g.cs`

**Interfaces:**
- Consumes: Task 2's `SubclassDefinition`, `ClassJson.MechanicIds`; Task 1's `TalentDefinition`.
- Produces:

```csharp
public sealed record ClassDefinition(/* … */ ImmutableArray<int> HewUseCap, ImmutableArray<string> Level1MechanicIds);   // canonical field 28, BeginRecord(29)
public abstract class ClassLayerCheck
{
    // The subclasses that c's ladder offers, each with its path "$.subclasses[i]" and in ladder order.
    private protected static IEnumerable<(string At, SubclassDefinition Subclass)> Subclasses(ContentSet content, ClassDefinition c);
}
public sealed class SubclassCopiesBaseLeanCheck : ClassLayerCheck;   // content.CL122.SubclassCopiesBaseLean: classes, subclasses
public sealed class SubclassAddsPoolCheck : ClassLayerCheck;         // content.CL122.SubclassAddsPool: classes, subclasses, pools, options
public sealed class TurnAllowanceNoDamageCheck : ClassLayerCheck     // content.VG132.TurnAllowanceNoDamage: classes, pools, subclasses, talents, abilities
{
    public static bool AddsDamage(string kind);   // starts "damage." or ends ".damage"
}
```

- [ ] **Step 1: Write the failing tests.**

```diff
=== tests/Core.Tests/ClassFixtures.cs
@@ -75 +75,2 @@
-               "fallbackDamageTypes": ["piercing"]}
+               "fallbackDamageTypes": ["piercing"],
+               "level1MechanicIds": ["other"]}
=== tests/Core.Tests/ClassRecordTests.cs
@@ -202,0 +203,12 @@
+    // CL 7.3: what no subclass of the class may introduce again. Shieldwall is VG 7.1's sixth; its rule is M2-04's.
+    [Fact]
+    public void The_Vanguards_level_1_mechanics_are_the_five_that_M1_has() =>
+        Assert.Equal(["hold_the_line", "momentum", "second_wind_full", "surge", "techniques"], Vanguard().Level1MechanicIds.ToArray());
+
+    [Theory]
+    [InlineData("[\"hold_the_line\", \"momentum\", \"second_wind_full\", \"surge\", \"techniques\"]", "[]", "level1MechanicIds", "the list is empty")]
+    [InlineData("\"hold_the_line\", \"momentum\"", "\"momentum\", \"momentum\"", "level1MechanicIds[1]", "appears twice")]
+    [InlineData("\"hold_the_line\"", "\"holdTheLine\"", "level1MechanicIds[0]", "is not a content id")]
+    [InlineData(",\n   \"level1MechanicIds\": [\"hold_the_line\", \"momentum\", \"second_wind_full\", \"surge\", \"techniques\"]", "", "level1MechanicIds", "")]
+    public void Mechanic_id_refusals(string from, string to, string field, string says) => RefusedSaying(File, C + field, says, Swap(File, from, to));
+
@@ -292,0 +305 @@
+            c with { Level1MechanicIds = ["other"] },
=== tests/Core.Tests/PickCheckTests.cs (new)
@@ -0,0 +1,205 @@
+using System.Collections.Immutable;
+using Dungeon.Core.ClassModel;
+using Dungeon.Core.Content;
+using Dungeon.Core.Validation;
+using Dungeon.Core.Validation.Checks;
+using Xunit;
+using static Dungeon.Core.Tests.ClassRecordKit;
+
+namespace Dungeon.Core.Tests;
+
+/// <summary>
+/// M1-21a: the checks on the talents and the subclasses (CL 12.2; VG 7.9, 13.2). Each passes on the repository's content and
+/// fails on a fixture that still loads, so the check is what catches it.
+/// </summary>
+public class PickCheckTests
+{
+    private const string Abilities = "abilities/abilities.json";
+    private const string Classes = ClassesKind.File;
+    private const string Subclasses = SubclassesKind.File;
+    private const string Talents = TalentsKind.File;
+    private const string Hand = "\"pool\": \"pool.practised_hand\", \"effectKinds\": [\"cost.free.empower\"], \"subject\": \"hitTarget\", \"trigger\": \"onHit\"";
+
+    [Theory]
+    [InlineData("content.CL122.SubclassCopiesBaseLean")]
+    [InlineData("content.CL122.SubclassAddsPool")]
+    [InlineData("content.VG132.TurnAllowanceNoDamage")]
+    public void Each_check_is_registered_and_passes_on_the_repository_content(string id)
+    {
+        var check = Assert.Single(StaticChecks.All, c => c.Id.Value == id);
+        Assert.NotNull(Catalogue.Content.Find<CheckRow>(id));
+        Assert.Empty(check.Run(Catalogue.Content));
+    }
+
+    // A result is cached by the digest of the files a check declares, so each names every file it looks at.
+    [Fact]
+    public void Each_check_declares_the_files_it_reads()
+    {
+        Assert.Equal<string>([Classes, Subclasses], new SubclassCopiesBaseLeanCheck().Reads);
+        Assert.Equal<string>([Classes, Subclasses, PoolsKind.File, OptionsKind.File], new SubclassAddsPoolCheck().Reads);
+        Assert.Equal<string>([Classes, PoolsKind.File, Subclasses, Talents, Abilities], new TurnAllowanceNoDamageCheck().Reads);
+    }
+
+    // --- SubclassCopiesBaseLean ---
+
+    [Theory]
+    [InlineData("\"surge\"", 0)]
+    [InlineData("\"free_empower\", \"momentum\"", 1)]
+    public void A_subclass_that_introduces_a_mechanic_of_its_class_fails(string ids, int at) =>
+        Fails(
+            new SubclassCopiesBaseLeanCheck(), Subclasses, $"$.subclasses[0].mechanicIds[{at}]", "which \"class.vanguard\" has at level 1 (CL 7.3)",
+            Swap(Subclasses, "\"free_empower\"", ids));
+
+    /// <summary>Each class that offers the subclass is held to its own list: the second one alone has the mechanic.</summary>
+    [Fact]
+    public void A_subclass_is_compared_with_every_class_that_offers_it() =>
+        Fails(
+            new SubclassCopiesBaseLeanCheck(), Subclasses, "$.subclasses[0].mechanicIds[0]", "which \"class.test\" has at level 1",
+            SecondClass(c => c.Replace("\"hold_the_line\"", "\"free_empower\"", StringComparison.Ordinal)));
+
+    [Fact]
+    public void A_subclass_that_no_class_offers_is_not_compared() =>
+        Assert.Empty(RunWith(new SubclassCopiesBaseLeanCheck(), [], Spare("\"surge\"", Hand)));
+
+    // --- SubclassAddsPool ---
+
+    [Fact]
+    public void A_subclass_feature_with_a_named_pool_its_class_lacks_fails() =>
+        Fails(
+            new SubclassAddsPoolCheck(), Subclasses, "$.subclasses[0].features[0].pool", "spends \"pool.test\", which \"class.vanguard\" does not have",
+            Append(PoolsKind.File, "  {\"id\": \"pool.test\", \"kind\": \"named\", \"refill\": \"rest\", \"max\": {\"byLevel\": [1, 1, 1]}}"),
+            Swap(Subclasses, "\"pool.practised_hand\"", "\"pool.test\""));
+
+    /// <summary>Each class that offers the subclass is asked: the second one alone lacks the pool.</summary>
+    [Fact]
+    public void A_subclass_pool_is_asked_of_every_class_that_offers_it() =>
+        Fails(
+            new SubclassAddsPoolCheck(), Subclasses, "$.subclasses[0].features[0].pool", "which \"class.test\" does not have",
+            [
+                Append(PoolsKind.File, "  {\"id\": \"pool.test\", \"kind\": \"named\", \"refill\": \"rest\", \"max\": {\"byLevel\": [1, 1, 1]}}"),
+                Swap(Classes, "\"pool.techniques\", \"pool.surge\"],", "\"pool.techniques\", \"pool.surge\", \"pool.test\"],"),
+                .. SecondClass(),
+                Swap(Subclasses, "\"pool.practised_hand\"", "\"pool.test\""),
+            ]);
+
+    [Fact]
+    public void A_subclass_feature_with_a_pool_of_its_class_passes() =>
+        Assert.Empty(RunWith(new SubclassAddsPoolCheck(), [], Swap(Subclasses, "\"pool.practised_hand\"", "\"pool.techniques\"")));
+
+    [Fact]
+    public void A_subclass_feature_with_a_button_fails() =>
+        Fails(
+            new SubclassAddsPoolCheck(), Subclasses, "$.subclasses[0].features[0].ability", "adds the button \"ability.vanguard.onslaught\"",
+            Swap(Subclasses, Hand, "\"pool\": \"pool.surge\", \"effectKinds\": [\"action.extra\"], \"subject\": \"self\", \"trigger\": \"ownTurn\", \"ability\": \"ability.vanguard.onslaught\""));
+
+    [Fact]
+    public void Every_feature_of_a_subclass_is_read() =>
+        Fails(
+            new SubclassAddsPoolCheck(), Subclasses, "$.subclasses[0].features[1].ability", "\"feature.test.button\" adds the button",
+            Swap(Subclasses, Hand + "}", Hand + "}, {\"id\": \"feature.test.button\", \"level\": 3, \"pool\": \"pool.surge\", \"effectKinds\": [\"action.extra\"], \"subject\": \"self\", \"trigger\": \"ownTurn\", \"ability\": \"ability.vanguard.onslaught\"}"),
+            Append("strings/en.json", Row("feature.test.button.name", "Fixture button", "name"), Row("feature.test.button.text", "Fixture.", "line")));
+
+    [Fact]
+    public void An_option_on_a_subclass_feature_is_no_button() =>
+        Assert.Empty(RunWith(new SubclassAddsPoolCheck(), [], Swap(Subclasses, Hand, "\"pool\": \"pool.techniques\", \"options\": [\"option.vanguard.hew\"]")));
+
+    /// <summary>Techniques are spent on hits, so a bonus action that spends one is a new button.</summary>
+    [Fact]
+    public void A_subclass_option_used_as_nothing_of_the_class_is_fails()
+    {
+        var failure = Assert.Single(RunWith(
+            new SubclassAddsPoolCheck(), [Abilities],
+            [
+                Append(Abilities, "  {\"id\": \"ability.test.kick\", \"kind\": \"limited\", \"cost\": \"bonus\", \"pool\": {\"id\": \"pool.techniques\", \"count\": 1}, \"target\": {\"shape\": \"single\", \"range\": 1}}"),
+                .. Option("test.kick", "ability.test.kick", trigger: "bonusAction"),
+                Swap(Subclasses, Hand, "\"pool\": \"pool.techniques\", \"options\": [\"option.vanguard.hew\", \"option.test.kick\"]"),
+            ]));
+        Assert.Equal((Subclasses, "$.subclasses[0].features[0].options[1]"), (failure.File, failure.Field));
+        Assert.Contains("\"option.test.kick\" is used as bonusAction, as nothing of \"class.vanguard\" that spends \"pool.techniques\" is", failure.Problem, StringComparison.Ordinal);
+    }
+
+    /// <summary>The pool of Onslaught has no option yet, but its feature is used on the hero's own turn, and so may an Art be.</summary>
+    [Fact]
+    public void A_subclass_option_used_as_the_feature_of_its_pool_passes() =>
+        Assert.Empty(RunWith(
+            new SubclassAddsPoolCheck(), [Abilities],
+            [
+                Append(Abilities, "  {\"id\": \"ability.test.art\", \"kind\": \"limited\", \"cost\": \"none\", \"pool\": {\"id\": \"pool.surge\", \"count\": 1}, \"target\": {\"shape\": \"self\"}}"),
+                .. Option("test.art", "ability.test.art", trigger: "ownTurn"),
+                Swap(OptionsKind.File, "\"option.test.art\", \"pool\": \"pool.techniques\"", "\"option.test.art\", \"pool\": \"pool.surge\""),
+                Swap(Subclasses, Hand, "\"pool\": \"pool.surge\", \"options\": [\"option.test.art\"]"),
+            ]));
+
+    // --- TurnAllowanceNoDamage ---
+
+    private const string Harm = "  {\"id\": \"ability.test.harm\", \"kind\": \"limited\", \"cost\": \"bonus\", \"pool\": {\"id\": \"pool.practised_hand\", \"count\": 1}, \"target\": {\"shape\": \"single\", \"range\": 1}, \"damage\": [{\"dice\": \"1d4\", \"type\": \"fire\"}]}";
+
+    [Fact]
+    public void A_talent_whose_allowance_pays_for_damage_fails() =>
+        Fails(
+            new TurnAllowanceNoDamageCheck(), Talents, "$.talents[0].effectKinds[1]", "names \"damage.extraDice\" and spends the turn allowance \"pool.drive_through\"",
+            Swap(Talents, "\"collision.enable\", \"forcedMovement.push\", \"shove.free\"", "\"collision.enable\", \"damage.extraDice\", \"shove.free\""));
+
+    [Fact]
+    public void A_subclass_feature_whose_allowance_pays_for_damage_fails() =>
+        Fails(
+            new TurnAllowanceNoDamageCheck(), Subclasses, "$.subclasses[0].features[0].effectKinds[0]", "names \"damage.extraDice\"",
+            Swap(Subclasses, "\"cost.free.empower\"", "\"damage.extraDice\""));
+
+    [Fact]
+    public void A_class_feature_whose_allowance_pays_for_damage_fails() =>
+        Fails(
+            new TurnAllowanceNoDamageCheck(), Classes, "$.classes[0].features[3].effectKinds[0]", "names \"damage.extraDice\"",
+            Swap(Classes, "\"pool.techniques\", \"pool.surge\"],", "\"pool.techniques\", \"pool.surge\", \"pool.drive_through\"],"),
+            Swap(Classes, "\"effectKinds\": [\"momentum.load\", \"cost.free.momentum\"]", "\"pool\": \"pool.drive_through\", \"effectKinds\": [\"damage.extraDice\", \"cost.free.momentum\"]"));
+
+    [Fact]
+    public void An_allowance_whose_ability_deals_damage_fails() =>
+        Fails(
+            new TurnAllowanceNoDamageCheck(), Subclasses, "$.subclasses[0].features[0].ability", "\"ability.test.harm\" deals damage",
+            Append(Abilities, Harm),
+            Swap(Subclasses, "\"hitTarget\", \"trigger\": \"onHit\"", "\"hitTarget\", \"trigger\": \"bonusAction\", \"ability\": \"ability.test.harm\""));
+
+    /// <summary>A named pool may pay for damage, as Techniques does for Hew.</summary>
+    [Fact]
+    public void Damage_from_a_named_pool_passes() =>
+        Assert.Empty(RunWith(
+            new TurnAllowanceNoDamageCheck(), [],
+            Swap(Subclasses, "\"pool.practised_hand\", \"effectKinds\": [\"cost.free.empower\"]", "\"pool.techniques\", \"effectKinds\": [\"damage.extraDice\"]")));
+
+    /// <summary>Asked of the kind itself: no record can name <c>collision.damage</c> yet, since the vocabulary has no such kind.</summary>
+    [Theory]
+    [InlineData("damage.extraDice", true)]
+    [InlineData("collision.damage", true)]
+    [InlineData("damage.overTime", true)]
+    [InlineData("collision.enable", false)]
+    public void A_damage_kind_starts_or_ends_with_the_word(string kind, bool adds) =>
+        Assert.Equal(adds, TurnAllowanceNoDamageCheck.AddsDamage(kind));
+
+    // --- The fixtures ---
+
+    // A second subclass record that no ladder offers.
+    private static (string File, Func<string, string> Edit)[] Spare(string mechanicIds, string body) =>
+    [
+        Append(Subclasses, $"{{\"id\": \"subclass.test\", \"wave\": \"M1\", \"mechanicIds\": [{mechanicIds}], \"features\": [{{\"id\": \"feature.test.spare\", \"level\": 3, {body}}}]}}"),
+        Append(
+            "strings/en.json", Row("subclass.test.name", "Fixture subclass", "name"), Row("subclass.test.preview", "Fixture.", "line"),
+            Row("feature.test.spare.name", "Fixture spare", "name"), Row("feature.test.spare.text", "Fixture.", "line")),
+    ];
+
+    private static void Fails(IStaticCheck check, string file, string field, string says, params (string File, Func<string, string> Edit)[] edits)
+    {
+        var failure = Assert.Single(RunWith(check, [], edits));
+        Assert.Equal((check.Id, file, field), (failure.Check, failure.File, failure.Field));
+        Assert.Contains(says, failure.Problem, StringComparison.Ordinal);
+    }
+
+    // The files of loadOnly are edited only so that a fixture record loads; the check does not read them.
+    private static ImmutableArray<CheckFailure> RunWith(
+        IStaticCheck check, string[] loadOnly, params (string File, Func<string, string> Edit)[] edits)
+    {
+        // An edit that changes the result is of a declared file; the strings only let a fixture record load.
+        Assert.All(edits.Where(e => e.File != "strings/en.json" && !loadOnly.Contains(e.File)), e => Assert.Contains(e.File, check.Reads));
+        return check.Run(ItemFixtures.RepositoryWith(edits));
+    }
+}
```

- [ ] **Step 2: Run them and see them fail.** `dotnet build tests/Core.Tests`: CS0246 (once CS0103) for the three checks, CS1061 and CS0117 for `Level1MechanicIds`.
- [ ] **Step 3: Write the content.** The rows of `checks.json` and the entries of `StaticChecks.All` have the same order.

```diff
=== content/classes/classes.json
@@ -31 +31,2 @@
-   "hewUseCap": {"byLevel": [2, 2, 2]}}
+   "hewUseCap": {"byLevel": [2, 2, 2]},
+   "level1MechanicIds": ["hold_the_line", "momentum", "second_wind_full", "surge", "techniques"]}
=== content/registry/checks.json
@@ -541,0 +542,22 @@
+    {
+      "id": "content.CL122.SubclassCopiesBaseLean",
+      "owner": "classes",
+      "phase": "s",
+      "deps": [],
+      "uses": [],
+      "class": "build",
+      "action": "fail the build",
+      "wave": "M1",
+      "ciTier": "pr"
+    },
+    {
+      "id": "content.CL122.SubclassAddsPool",
+      "owner": "classes",
+      "phase": "s",
+      "deps": [],
+      "uses": [],
+      "class": "build",
+      "action": "fail the build",
+      "wave": "M1",
+      "ciTier": "pr"
+    },
@@ -574,0 +597,11 @@
+    {
+      "id": "content.VG132.TurnAllowanceNoDamage",
+      "owner": "classes",
+      "phase": "s",
+      "deps": [],
+      "uses": [],
+      "class": "build",
+      "action": "fail the build",
+      "wave": "M1",
+      "ciTier": "pr"
+    },
```

- [ ] **Step 4: Write the code.** `level1MechanicIds` is required, not empty and distinct. The checks fail at:

| Check | At | Text |
|---|---|---|
| `SubclassCopiesBaseLean` | `$.subclasses[i].mechanicIds[k]` | `"{subclass}" introduces "{id}", which "{class}" has at level 1 (CL 7.3).` |
| `SubclassAddsPool` | `$.subclasses[i].features[j].pool`, a `named` pool that the class does not list | `"{feature}" spends "{pool}", which "{class}" does not have; a subclass adds no pool (CL 12.2).` |
| `SubclassAddsPool` | `…features[j].ability`, any | `"{feature}" adds the button "{ability}"; a subclass adds none (CL 12.2).` |
| `SubclassAddsPool` | `…features[j].options[k]`, where the class holds the pool and no feature of it that spends the pool, and no option of such a feature, has the option's trigger | `"{option}" is used as {trigger}, as nothing of "{class}" that spends "{pool}" is; a subclass adds no button (CL 12.2).` |
| `TurnAllowanceNoDamage` | `…effectKinds[k]` of a feature or talent whose pool is a `turnAllowance`, a kind that `AddsDamage` | `"{id}" names "{kind}" and spends the turn allowance "{pool}" (VG 7.9).` |
| `TurnAllowanceNoDamage` | `…ability` of such a feature, with damage parts | `"{ability}" deals damage, and "{id}" spends the turn allowance "{pool}" (VG 7.9).` |

  The first two run for each class that offers the subclass; a subclass that no class offers is not compared. The third reads every record.
- [ ] **Step 5: Run the verification set.** Expected Core.Tests: **9,885**.
- [ ] **Step 6: Mutation checks.**

| Change | Fails | One of them |
|---|---|---|
| `PickChecks.cs`: `c.Level1MechanicIds.Contains(subclass.MechanicIds[k],` → `c.Level1MechanicIds.Contains(subclass.MechanicIds[k] + "x",` | 3 | `PickCheckTests.A_subclass_is_compared_with_every_class_that_offers_it` |
| `PickChecks.cs`: `if (c.Level1MechanicIds.Contains(` → `if (content.All<ClassDefinition>().First(x => x.Id == "class.vanguard").Level1MechanicIds.Contains(` | 1 | `PickCheckTests.A_subclass_is_compared_with_every_class_that_offers_it` |
| `ClassChecks.cs`: `return c.Ladder .Where(row => row.Choice == LadderChoice.Subclass) .SelectMany(row => row.Options)` → `return content.All<SubclassDefinition>().Select(x => x.Id)` | 1 | `PickCheckTests.A_subclass_that_no_class_offers_is_not_compared` |
| `PickChecks.cs`: `&& content.Find<PoolRecord>(pool)!.Kind == PoolKind.Named` → removed | 2 | `PickCheckTests.Each_check_is_registered_and_passes_on_the_repository_content` |
| `PickChecks.cs`: `&& !c.Pools.Contains(pool, StringComparer.Ordinal))` → `)` | 7 | `PickCheckTests.A_subclass_feature_with_a_button_fails` |
| `PickChecks.cs`: `if (feature.Pool is { } pool` → `if (false && feature.Pool is { } pool` | 2 | `PickCheckTests.A_subclass_feature_with_a_named_pool_its_class_lacks_fails` |
| `PickChecks.cs`: `if (feature.Ability is { } ability)` → `if (feature.Ability is { } ability && false)` | 2 | `PickCheckTests.A_subclass_feature_with_a_button_fails` |
| `PickChecks.cs`: `if (feature.Ability is { } ability)` → `if ((feature.Ability ?? feature.Options.FirstOrDefault()) is { } ability)` | 3 | `PickCheckTests.A_subclass_option_used_as_nothing_of_the_class_is_fails` |
| `PickChecks.cs`: `if (pool is null \|\| content.Find<PoolRecord>(pool)!.Kind != PoolKind.TurnAllowance)` → `if (pool is null)` | 1 | `PickCheckTests.Damage_from_a_named_pool_passes` |
| `PickChecks.cs`: `if (ability is not null && !` → `if (ability is not null && false && !` | 1 | `PickCheckTests.An_allowance_whose_ability_deals_damage_fails` |
| `PickChecks.cs`: `for (int i = 0; i < talents.Length; i++)` → `for (int i = 0; i < 0; i++)` | 1 | `PickCheckTests.A_talent_whose_allowance_pays_for_damage_fails` |
| `PickChecks.cs`: `for (int i = 0; i < subclasses.Length; i++)` → `for (int i = 0; i < 0; i++)` | 2 | `PickCheckTests.A_subclass_feature_whose_allowance_pays_for_damage_fails` |
| `PickChecks.cs`: `EachClass(content, (at, c) => Features(ClassesKind.File, at, c.Features));` → removed | 1 | `PickCheckTests.A_class_feature_whose_allowance_pays_for_damage_fails` |
| `ClassDefinition.cs`: `w.List(28, Level1MechanicIds,` → `w.List(28, ImmutableArray<string>.Empty,` | 1 | `ClassRecordTests.Every_field_of_a_class_record_is_in_the_canonical_bytes` |
| `StaticChecks.cs`: `new SubclassAddsPoolCheck(),` → removed | 1 | `PickCheckTests.Each_check_is_registered_and_passes_on_the_repository_content` |
| `classes.json`: `"second_wind_full",` → `"second_wind_full", "shieldwall",` | 3 | `ClassRecordTests.Mechanic_id_refusals` |
| `PickChecks.cs`: `&& !c.Pools.Contains(pool, StringComparer.Ordinal))` → `&& !content.All<ClassDefinition>().First().Pools.Contains(pool, StringComparer.Ordinal))` | 1 | `PickCheckTests.A_subclass_pool_is_asked_of_every_class_that_offers_it` |
| `PickChecks.cs`: `&& !c.Pools.Contains(pool, StringComparer.Ordinal))` → `&& !content.All<ClassDefinition>().Any(x => x.Pools.Contains(pool, StringComparer.Ordinal)))` | 1 | `PickCheckTests.A_subclass_pool_is_asked_of_every_class_that_offers_it` |
| `PickChecks.cs`: `for (int j = 0; j < subclass.Features.Length; j++)` → `for (int j = 0; j < 1; j++)` | 1 | `PickCheckTests.Every_feature_of_a_subclass_is_read` |
| `PickChecks.cs`: `if (!used.Contains(option.Trigger))` → `if (used.IsEmpty)` | 1 | `PickCheckTests.A_subclass_option_used_as_nothing_of_the_class_is_fails` |
| `PickChecks.cs`: `.Where(f => string.Equals(f.Pool, feature.Pool, StringComparison.Ordinal))` → removed | 1 | `PickCheckTests.A_subclass_option_used_as_nothing_of_the_class_is_fails` |
| `PickChecks.cs`: `.Append(f.Trigger)` → removed | 1 | `PickCheckTests.A_subclass_option_used_as_the_feature_of_its_pool_passes` |
| `PickChecks.cs`: `f.Options.Select(id => (EffectTrigger?)content.Find<OptionDefinition>(id)!.Trigger).Append(f.Trigger)` → `new[] { f.Trigger }` | 2 | `PickCheckTests.A_subclass_option_used_as_nothing_of_the_class_is_fails` |
| `PickChecks.cs`: `\|\| kind.EndsWith(".damage", StringComparison.Ordinal)` → removed | 1 | `PickCheckTests.A_damage_kind_starts_or_ends_with_the_word` |
| `PickChecks.cs`: `kind.StartsWith("damage.", StringComparison.Ordinal) \|\|` → removed | 5 | `PickCheckTests.A_class_feature_whose_allowance_pays_for_damage_fails` |

- [ ] **Step 7: Commit.**

```bash
git add content/classes/classes.json content/registry/checks.json src/Core/Classes/ClassDefinition.cs src/Core/Classes/ClassesKind.cs src/Core/Validation/Checks/PickChecks.cs src/Core/Validation/Checks/ClassChecks.cs src/Core/Validation/StaticChecks.cs src/Core/Content/ContentHashes.g.cs tests/Core.Tests/PickCheckTests.cs tests/Core.Tests/ClassFixtures.cs tests/Core.Tests/ClassRecordTests.cs
git commit -m "M1-21a: SubclassCopiesBaseLean, SubclassAddsPool and TurnAllowanceNoDamage"
```

### Task 5: The existing checks read the picks

**Files:**
- Modify: `src/Core/Validation/Checks/ClassChecks.cs`, `VanguardChecks.cs`; `tests/Core.Tests/{ClassCheckTests,ClassNameTests,PickCheckTests,VanguardCheckTests}.cs`

**Interfaces:**
- Consumes: Task 4's `Subclasses`; Task 2's `EmpowerFree`; `ConditionBudgetCheck.EngineStates`; `NamedRecords.Collect`.
- Produces, on `ClassLayerCheck`: `private protected static bool AppliesLine(ImmutableArray<string> kinds)` (`verb.empower` or `cost.free.empower`) and `AppliesLine(OptionDefinition option)`, of any rank.

- [ ] **Step 1: Write the failing tests.** In `VanguardCheckTests` the helper `Hew` stands for `Run(new HewCeilingCheck(), …)` without the failures at `classes/talents.json`: a fixture that fails Press fails the two talents too, which `PickCheckTests` holds.

```diff
=== tests/Core.Tests/ClassCheckTests.cs
@@ -49 +49,2 @@
-        Assert.Equal<string>([Classes, OptionsKind.File, StancesKind.File, EmpowerKind.File], new ForbiddenClassGrantCheck().Reads);
+        Assert.Equal<string>(
+            [Classes, OptionsKind.File, StancesKind.File, EmpowerKind.File, SubclassesKind.File, TalentsKind.File], new ForbiddenClassGrantCheck().Reads);
@@ -53 +54,2 @@
-            [Classes, OptionsKind.File, PoolsKind.File, StancesKind.File, EmpowerKind.File, ItemsKind.File], new ClassGatedContentCheck().Reads);
+            [Classes, OptionsKind.File, PoolsKind.File, StancesKind.File, EmpowerKind.File, SubclassesKind.File, TalentsKind.File, ItemsKind.File],
+            new ClassGatedContentCheck().Reads);
@@ -396 +398,3 @@
-    public void A_feature_or_a_stance_that_applies_a_line_needs_one(string file, string beside, string id)
+    [InlineData(TalentsKind.File, "\"stand.free\"", "talent.vanguard.grim_resolve")]
+    [InlineData(null, "", "feature.vanguard.practised_hand")] // by its own kind, cost.free.empower
+    public void A_record_that_applies_a_line_needs_one(string? file, string beside, string id)
@@ -401 +405,3 @@
-            Swap(file, beside, beside + ", \"verb.empower\""));
+            file is null
+                ? Swap("strings/en.json", "\"Drive Through\"", "\"Drive Throughs\"") // changes no rule
+                : Swap(file, beside, beside + ", \"verb.empower\""));
@@ -416 +422 @@
-    // Without an option that applies a line, there is nothing to miss.
+    // Without a record that applies a line, there is nothing to miss.
@@ -418 +424 @@
-    public void No_Empower_line_is_no_fault_where_no_option_applies_one()
+    public void No_Empower_line_is_no_fault_where_nothing_applies_one()
@@ -420 +426,4 @@
-        var files = ItemFixtures.EditedRepository(Swap(OptionsKind.File, "\"verb.empower\"", "\"save.disadvantage\""), Swap(OptionsKind.File, "\"perLine\"", "\"hitTarget\""));
+        var files = ItemFixtures.EditedRepository(
+            Swap(OptionsKind.File, "\"verb.empower\"", "\"save.disadvantage\""),
+            Swap(OptionsKind.File, "\"perLine\"", "\"hitTarget\""),
+            Swap(SubclassesKind.File, "\"cost.free.empower\"", "\"save.disadvantage\""));
@@ -543,0 +553 @@
+    [InlineData("feature.vanguard.practised_hand")]
@@ -558,0 +569,12 @@
+    /// <summary>An ability that only a subclass's feature links is of the class layer too.</summary>
+    [Fact]
+    public void An_item_naming_the_ability_of_a_subclass_feature_fails()
+    {
+        const string ChainMail = "\"id\": \"item.armour.chain_mail\", ";
+        var failure = Assert.Single(new ClassGatedContentCheck().Run(ItemFixtures.RepositoryWith(
+            Append(Abilities, "  {\"id\": \"ability.test.kick\", \"kind\": \"limited\", \"cost\": \"bonus\", \"pool\": {\"id\": \"pool.practised_hand\", \"count\": 1}, \"target\": {\"shape\": \"single\", \"range\": 1}}"),
+            Swap(SubclassesKind.File, "\"hitTarget\", \"trigger\": \"onHit\"", "\"hitTarget\", \"trigger\": \"bonusAction\", \"ability\": \"ability.test.kick\""),
+            Swap(ItemsKind.File, ChainMail, ChainMail + "\"tags\": [\"ability.test.kick\"], "))));
+        Assert.Equal((ItemsKind.File, "$.items[1].tags[0]"), (failure.File, failure.Field));
+    }
+
=== tests/Core.Tests/ClassNameTests.cs
@@ -58,2 +58,32 @@
-    public void A_ladder_name_equal_to_a_feature_name_fails_at_the_ladder() =>
-        Fails(new ClassNamesCheck(), Classes, "$.classes[0].ladder[1].options[1]", Swap(Strings, "\"Pivot\"", "\"Patch up\""));
+    public void A_talent_name_equal_to_a_feature_name_fails_at_the_talent() =>
+        Fails(new ClassNamesCheck(), TalentsKind.File, "$.talents[2].id", Swap(Strings, "\"Pivot\"", "\"Patch up\""));
+
+    [Fact]
+    public void A_name_equal_to_another_layers_and_to_a_class_names_fails_for_each()
+    {
+        var failures = new ClassNamesCheck().Run(ItemFixtures.RepositoryWith(Swap(Strings, "\"Press\"", "\"Hew\""), Swap(Strings, "\"Prone\"", "\"Hew\"")));
+        Assert.Equal(["$.options[1].id", "$.options[2].id", "$.options[2].id"], failures.Select(f => f.Field));
+        Assert.Contains("\"cond.prone.name\"", failures[1].Problem, StringComparison.Ordinal);
+        Assert.Contains("\"option.vanguard.hew.name\"", failures[2].Problem, StringComparison.Ordinal);
+    }
+
+    // Two names of the class layer, neither a feature's: a stance's and an option's.
+    [Fact]
+    public void A_stance_name_equal_to_an_option_name_fails_at_the_stance() =>
+        Fails(new ClassNamesCheck(), StancesKind.File, "$.stances[0].id", Swap(Strings, "\"Bar the Way\"", "\"Press\""));
+
+    /// <summary>A talent or a subclass that two classes offer is one record, so its name is no clash with itself.</summary>
+    [Fact]
+    public void A_pick_that_two_classes_offer_is_one_name() =>
+        Assert.Empty(new ClassNamesCheck().Run(ItemFixtures.RepositoryWith(SecondClass())));
+
+    // Only a string of field name is a name: the same words in a line are no clash.
+    [Fact]
+    public void A_line_with_the_words_of_a_name_is_no_clash() =>
+        Assert.Empty(new ClassNamesCheck().Run(ItemFixtures.RepositoryWith(Append(Strings, Row("zzz.probe.text", "Hew", "line")))));
+
+    /// <summary>The kinds are those of the folder that name their records, so a new one is compared, and its file read, by itself.</summary>
+    [Fact]
+    public void The_check_reads_every_class_kind_that_names_its_records() =>
+        Assert.Equal<string>(
+            [Classes, OptionsKind.File, StancesKind.File, SubclassesKind.File, TalentsKind.File, Strings], new ClassNamesCheck().Reads.Order(StringComparer.Ordinal));
=== tests/Core.Tests/PickCheckTests.cs
@@ -178,0 +179,179 @@
+    // --- HewCeiling ---
+
+    private static (string, Func<string, string>) Rate(int permille) =>
+        Swap(ClassTuningKind.File, "\"collisionRatePermille\": 400", $"\"collisionRatePermille\": {permille}");
+
+    /// <summary>
+    /// VG 10.1: each push of a talent adds what Press's does, 2 to each of 2 units at the collision rate, against 1d4 with crits
+    /// (2692 thousandths). At the tuning's 400 permille that is 1600; 673 permille is the last rate that passes.
+    /// </summary>
+    [Theory]
+    [InlineData(673)]
+    [InlineData(674, "$.talents[0]", "$.talents[2]")]
+    public void Drive_Through_and_Pivot_are_held_to_Hews_expected_damage(int rate, params string[] fields)
+    {
+        var failures = RunWith(new HewCeilingCheck(), [], Rate(rate)).Where(f => f.File == Talents).ToList();
+        Assert.Equal(fields, failures.Select(f => f.Field));
+        Assert.All(failures, f => Assert.Contains("adds 2696 thousandths of a point from level 2, over the 2692 of \"option.vanguard.hew\"", f.Problem, StringComparison.Ordinal));
+    }
+
+    /// <summary>What a subclass offers is had from the feature's level: a feature's own kinds, and an option's ability.</summary>
+    [Theory]
+    [InlineData("\"pool\": \"pool.practised_hand\", \"effectKinds\": [\"collision.enable\"], \"subject\": \"hitTarget\", \"trigger\": \"onHit\"", Subclasses, "$.subclasses[0].features[0]")]
+    [InlineData("\"pool\": \"pool.techniques\", \"options\": [\"option.test.shove\"]", OptionsKind.File, "$.options[3].ranks[0]")]
+    public void A_subclasss_uses_are_held_to_it(string body, string file, string field)
+    {
+        var failures = RunWith(
+            new HewCeilingCheck(), [],
+            [
+                Rate(674),
+                Append(Abilities, "  {\"id\": \"ability.test.shove\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {\"id\": \"pool.techniques\", \"count\": 1}}"),
+                .. Option("test.shove", "ability.test.shove", kinds: "\"collision.enable\""),
+                Swap(Subclasses, Hand, body),
+            ]);
+        var failure = Assert.Single(failures, f => f.File == file && f.Field == field);
+        Assert.Contains("adds 2696 thousandths of a point from level 3,", failure.Problem, StringComparison.Ordinal);
+    }
+
+    /// <summary>A talent is a use of the class that offers it, and of no other: without Pivot in the ladder only Drive Through fails.</summary>
+    [Fact]
+    public void A_talent_that_no_class_offers_is_not_held_to_Hew() =>
+        Assert.Equal(
+            ["$.talents[0]"],
+            RunWith(new HewCeilingCheck(), [], Rate(674), Swap(Classes, ", \"talent.vanguard.pivot\"", "")).Where(f => f.File == Talents).Select(f => f.Field));
+
+    // A push or a pull with no collision beside it, and dice, say nothing of how much: no record of a talent has a number.
+    [Theory]
+    [InlineData("\"collision.enable\", \"forcedMovement.push\"", "\"forcedMovement.push\"", 0, "names \"forcedMovement.push\", and no record says whose move it is")]
+    [InlineData("\"collision.enable\", \"forcedMovement.pull\"", "\"forcedMovement.pull\"", 2, "names \"forcedMovement.pull\", and no record says whose move it is")]
+    [InlineData("\"stand.free\"", "\"damage.extraDice\"", 1, "names \"damage.extraDice\", and no record says how many dice")]
+    public void A_talent_with_no_number_behind_its_kind_fails(string from, string to, int talent, string says) =>
+        Fails(new HewCeilingCheck(), Talents, $"$.talents[{talent}]", says, Swap(Talents, from, to));
+
+    /// <summary>
+    /// Practised Hand applies the lines too, from level 3, where no option of the class does (VG 7.9); a talent that did would
+    /// bring them from level 2.
+    /// </summary>
+    [Theory]
+    [InlineData("\"stand.free\", \"save.disadvantage\"", "from level 3,")]
+    [InlineData("\"stand.free\", \"cost.free.empower\"", "from level 2,")]
+    public void A_pick_that_applies_a_line_brings_them_all_at_its_level(string grimResolve, string says)
+    {
+        const string PushKinds = "\"pushSquares\": [2],\n   \"ranks\": [{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [\"forcedMovement.push\"";
+        var failure = Assert.Single(
+            RunWith(
+                new HewCeilingCheck(), [],
+                Rate(1000),
+                Swap(Talents, "\"stand.free\"", grimResolve),
+                Swap(OptionsKind.File, "\"verb.empower\"", "\"save.disadvantage\""),
+                Swap(OptionsKind.File, "\"perLine\"", "\"hitTarget\""),
+                Swap(EmpowerKind.File, PushKinds, PushKinds + ", \"collision.enable\"")),
+            f => f.File == EmpowerKind.File);
+        Assert.Contains(says, failure.Problem, StringComparison.Ordinal);
+    }
+
+    /// <summary>So does an option of a subclass: with Empower moved to the Weaponmaster, nothing applies a line before level 3.</summary>
+    [Fact]
+    public void An_option_of_a_subclass_brings_the_lines_at_its_level()
+    {
+        const string PushKinds = "\"pushSquares\": [2],\n   \"ranks\": [{\"rank\": 1, \"minClassLevel\": 1, \"effectKinds\": [\"forcedMovement.push\"";
+        var failure = Assert.Single(
+            RunWith(
+                new HewCeilingCheck(), [],
+                Rate(1000),
+                Swap(Classes, ", \"option.vanguard.empower\"]", "]"),
+                Ungranted("ability.vanguard.empower"),
+                Swap(Subclasses, Hand, "\"pool\": \"pool.techniques\", \"options\": [\"option.vanguard.empower\"]"),
+                Swap(EmpowerKind.File, PushKinds, PushKinds + ", \"collision.enable\"")),
+            f => f.File == EmpowerKind.File);
+        Assert.Contains("from level 3,", failure.Problem, StringComparison.Ordinal);
+    }
+
+    // --- TechniquePickerSize ---
+
+    /// <summary>A subclass's options join the class's, so four more are one too many, and the subclass's feature is what fails.</summary>
+    [Theory]
+    [InlineData(3, null)]
+    [InlineData(4, 7)]
+    public void A_subclasss_options_join_those_of_the_class(int extra, int? known)
+    {
+        int[] added = [.. Enumerable.Range(1, extra)];
+        var failures = RunWith(
+            new TechniquePickerSizeCheck(), [Abilities],
+            [
+                Append(Abilities, [.. added.Select(n => $"  {{\"id\": \"ability.test.o{n}\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {{\"id\": \"pool.techniques\", \"count\": 1}}}}")]),
+                .. added.SelectMany(n => Option($"test.o{n}", $"ability.test.o{n}")),
+                Swap(Subclasses, Hand, $"\"pool\": \"pool.techniques\", \"options\": [{string.Join(", ", added.Select(n => $"\"option.test.o{n}\""))}]"),
+            ]);
+        Assert.Equal(known is null ? [] : [(Subclasses, "$.subclasses[0].features[0].options")], failures.Select(f => (f.File, f.Field)));
+        Assert.All(failures, f => Assert.Contains($"\"class.vanguard\" can know {known} options of \"pool.techniques\"", f.Problem, StringComparison.Ordinal));
+    }
+
+    /// <summary>A hero has one subclass: two that each add three options do not add up.</summary>
+    [Fact]
+    public void Two_subclasses_do_not_add_up_in_the_picker()
+    {
+        const string Offered = "[\"subclass.vanguard.weaponmaster\"], \"recommended\"";
+        int[] added = [.. Enumerable.Range(1, 6)];
+        string Feature(IEnumerable<int> options) =>
+            $"\"pool\": \"pool.techniques\", \"options\": [{string.Join(", ", options.Select(n => $"\"option.test.o{n}\""))}]";
+        Assert.Empty(RunWith(
+            new TechniquePickerSizeCheck(), [Abilities],
+            [
+                Append(Abilities, [.. added.Select(n => $"  {{\"id\": \"ability.test.o{n}\", \"kind\": \"limited\", \"cost\": \"onHit\", \"pool\": {{\"id\": \"pool.techniques\", \"count\": 1}}}}")]),
+                .. added.SelectMany(n => Option($"test.o{n}", $"ability.test.o{n}")),
+                Swap(Subclasses, Hand, Feature(added.Take(3))),
+                .. Spare("\"a\"", Feature(added.Skip(3))),
+                Swap(Classes, Offered, Offered.Replace("weaponmaster\"", "weaponmaster\", \"subclass.test\"", StringComparison.Ordinal)),
+            ]));
+    }
+
+    // --- ForbiddenClassGrant ---
+
+    [Theory]
+    [InlineData(Talents, "\"stand.free\"", "$.talents[1].effectKinds[1]")]
+    [InlineData(Subclasses, "\"cost.free.empower\"", "$.subclasses[0].features[0].effectKinds[0]")]
+    public void A_pick_that_grants_what_no_class_may_fails(string file, string kind, string field) =>
+        Fails(new ForbiddenClassGrantCheck(), file, field, "grants \"movement.teleport\", which no class may grant", Swap(file, kind, "\"movement.teleport\""));
+
+    /// <summary>The condition budget (CL 6.3; CO 16) leaves out the engine states; the two of them that have a record load.</summary>
+    [Theory]
+    [InlineData("cond.incapacitated")]
+    [InlineData("cond.grappling")]
+    public void A_talent_that_ends_an_engine_state_fails(string id) =>
+        Fails(
+            new ForbiddenClassGrantCheck(), Talents, "$.talents[1].ends[1]", $"ends \"{id}\", an engine state outside the condition budget",
+            Swap(Talents, "\"cond.frightened\"", $"\"{id}\""));
+
+    // --- FlagNotCondition ---
+
+    [Fact]
+    public void A_flag_of_a_subclass_feature_that_does_what_a_condition_does_fails() =>
+        Fails(
+            new FlagNotConditionCheck(), Subclasses, "$.subclasses[0].features[0].effectKinds[1]", "as \"cond.incapacitated\" does",
+            Swap(Subclasses, "[\"cost.free.empower\"], \"subject\": \"hitTarget\", \"trigger\": \"onHit\"", "[\"cost.free.empower\", \"action.deny\"], \"subject\": \"hitTarget\", \"trigger\": \"onHit\", \"flag\": {\"heldBy\": \"source\", \"display\": \"glint\"}"));
+
+    // --- Picks that no ladder offers ---
+
+    /// <summary>These three read every record, since what no class offers today may be offered by a later one.</summary>
+    [Theory]
+    [InlineData("content.CL122.ForbiddenClassGrant", "movement.teleport", "")]
+    [InlineData("content.VG132.TurnAllowanceNoDamage", "damage.extraDice", "")]
+    [InlineData("content.VG132.FlagNotCondition", "action.deny", ", \"flag\": {\"heldBy\": \"source\", \"display\": \"glint\"}")]
+    public void A_subclass_that_no_class_offers_is_read(string id, string kind, string flag) =>
+        Fails(
+            Check(id), Subclasses, "$.subclasses[1].features[0].effectKinds[0]", $"\"{kind}\"",
+            Spare("\"a\"", Hand.Replace("cost.free.empower", kind, StringComparison.Ordinal) + flag));
+
+    /// <summary>As above; a talent has no <c>flag</c>.</summary>
+    [Theory]
+    [InlineData("content.CL122.ForbiddenClassGrant", "movement.teleport")]
+    [InlineData("content.VG132.TurnAllowanceNoDamage", "damage.extraDice")]
+    public void A_talent_that_no_class_offers_is_read(string id, string kind) =>
+        Fails(
+            Check(id), Talents, "$.talents[3].effectKinds[0]", $"\"{kind}\"",
+            Append(Talents, $"  {{\"id\": \"talent.test.spare\", \"wave\": \"M1\", \"effectKinds\": [\"{kind}\"], \"subject\": \"hitTarget\", \"trigger\": \"onHit\", \"pool\": \"pool.drive_through\"}}"),
+            Append("strings/en.json", Row("talent.test.spare.name", "Fixture spare", "name"), Row("talent.test.spare.text", "Fixture.", "line")));
+
+    private static IStaticCheck Check(string id) => Assert.Single(StaticChecks.All, c => c.Id.Value == id);
+
=== tests/Core.Tests/VanguardCheckTests.cs
@@ -44,3 +44,3 @@
-        Assert.Equal<string>([Classes, Options, Stances, Lines, Tuning, Abilities], new HewCeilingCheck().Reads);
-        Assert.Equal<string>([Classes, Options], new TechniquePickerSizeCheck().Reads);
-        Assert.Equal<string>([Classes, Options, Stances, Lines, Equiv], new FlagNotConditionCheck().Reads);
+        Assert.Equal<string>([Classes, Options, Stances, Lines, Tuning, SubclassesKind.File, TalentsKind.File, Abilities], new HewCeilingCheck().Reads);
+        Assert.Equal<string>([Classes, Options, SubclassesKind.File], new TechniquePickerSizeCheck().Reads);
+        Assert.Equal<string>([Classes, Options, Stances, Lines, SubclassesKind.File, TalentsKind.File, Equiv], new FlagNotConditionCheck().Reads);
@@ -55,0 +56,5 @@
+    // The class's own uses. Drive Through and Pivot stand at Press's figure, so a fixture that fails Press fails them too, and
+    // PickCheckTests holds them.
+    private static ImmutableArray<CheckFailure> Hew(params (string File, Func<string, string> Edit)[] edits) =>
+        [.. Run(new HewCeilingCheck(), edits).Where(f => f.File != TalentsKind.File)];
+
@@ -80 +85 @@
-        Assert.Equal([PressRank, PressRank], Run(new HewCeilingCheck(), Swap(Abilities, ", \"damage\": [{\"type\": \"weapon\", " + HewDice + "}]", "")).Select(f => f.Field));
+        Assert.Equal([PressRank, PressRank], Hew(Swap(Abilities, ", \"damage\": [{\"type\": \"weapon\", " + HewDice + "}]", "")).Select(f => f.Field));
@@ -95 +100 @@
-            Enumerable.Repeat("$.options[3].ranks[0]", failures), Run(new HewCeilingCheck(), Strike(part, level)).Select(f => f.Field));
+            Enumerable.Repeat("$.options[3].ranks[0]", failures), Hew(Strike(part, level)).Select(f => f.Field));
@@ -104 +109 @@
-        var found = Run(new HewCeilingCheck(), Strike(part, 1, "\"damage.extraDice\"", first));
+        var found = Hew(Strike(part, 1, "\"damage.extraDice\"", first));
@@ -116 +121 @@
-            Run(new HewCeilingCheck(), [.. Strike($"\"flat\": {flat}", 1), Swap(Tuning, "\"critPermille\": 50", "\"critPermille\": 650")]).Length);
+            Hew([.. Strike($"\"flat\": {flat}", 1), Swap(Tuning, "\"critPermille\": 50", "\"critPermille\": 650")]).Length);
@@ -134,2 +139 @@
-            Run(
-                new HewCeilingCheck(),
+            Hew(
@@ -150,2 +154 @@
-            Run(
-                new HewCeilingCheck(),
+            Hew(
@@ -169,2 +172 @@
-        var failures = Run(
-            new HewCeilingCheck(),
+        var failures = Hew(
@@ -203,2 +205 @@
-        var failures = Run(
-            new HewCeilingCheck(),
+        var failures = Hew(
@@ -226,2 +227 @@
-        Assert.Empty(Run(
-            new HewCeilingCheck(),
+        Assert.Empty(Hew(
@@ -251,2 +251 @@
-        var failures = Run(
-            new HewCeilingCheck(),
+        var failures = Hew(
@@ -277,2 +276 @@
-            Run(
-                new HewCeilingCheck(),
+            Hew(
@@ -293,2 +291 @@
-            Run(
-                new HewCeilingCheck(),
+            Hew(
@@ -305 +302 @@
-            Run(new HewCeilingCheck(), Rate(1000), Swap(Lines, PushLine, PushLine.Replace("Level\": 1", "Level\": 4", StringComparison.Ordinal) + ", \"collision.enable\""))
+            Hew(Rate(1000), Swap(Lines, PushLine, PushLine.Replace("Level\": 1", "Level\": 4", StringComparison.Ordinal) + ", \"collision.enable\""))
@@ -327,2 +324 @@
-        var failures = Run(
-            new HewCeilingCheck(),
+        var failures = Hew(
@@ -338 +334 @@
-    /// Where nothing does, no unit has them.
+    /// Where nothing does, no unit has them; Practised Hand, which applies them too, names another kind here.
@@ -348,2 +344 @@
-            Run(
-                new HewCeilingCheck(),
+            Hew(
@@ -353,0 +349 @@
+                    Swap(SubclassesKind.File, "\"cost.free.empower\"", "\"save.disadvantage\""),
@@ -362,2 +358 @@
-            Run(
-                new HewCeilingCheck(),
+            Hew(
@@ -385 +380 @@
-            Run(new HewCeilingCheck(), Swap(Tuning, "[1, 4, 5, 10]", levels)).Select(f => f.Field));
+            Hew(Swap(Tuning, "[1, 4, 5, 10]", levels)).Select(f => f.Field));
@@ -390 +385 @@
-        var failures = Run(new HewCeilingCheck(), Rate(1000), Swap(Tuning, "[1, 4, 5, 10]", "[4, 5, 10]"));
+        var failures = Hew(Rate(1000), Swap(Tuning, "[1, 4, 5, 10]", "[4, 5, 10]"));
@@ -399 +394 @@
-        Assert.Equal([(Lines, "$.lines")], Run(new HewCeilingCheck(), (Lines, _ => "{\"lines\": []}")).Select(f => (f.File, f.Field)));
+        Assert.Equal([(Lines, "$.lines")], Hew((Lines, _ => "{\"lines\": []}")).Select(f => (f.File, f.Field)));
@@ -406 +401 @@
-        Assert.Empty(Run(new HewCeilingCheck(), Rate(1000), Swap(Classes, "\"option.vanguard.hew\", ", ""), Ungranted("ability.vanguard.hew"), Swap(Classes, UseCap, "")));
+        Assert.Empty(Hew(Rate(1000), Swap(Classes, "\"option.vanguard.hew\", ", ""), Ungranted("ability.vanguard.hew"), Swap(Classes, UseCap, "")));
@@ -412,2 +407,2 @@
-        var failure = Assert.Single(Run(
-            new HewCeilingCheck(), [.. Strike("\"dice\": \"1d4\"", 1, "\"damage.extraDice\""), Swap(Classes, "\"option.vanguard.hew\", ", ""), Ungranted("ability.vanguard.hew")]));
+        var failure = Assert.Single(Hew(
+            [.. Strike("\"dice\": \"1d4\"", 1, "\"damage.extraDice\""), Swap(Classes, "\"option.vanguard.hew\", ", ""), Ungranted("ability.vanguard.hew")]));
@@ -424 +419 @@
-            Run(new HewCeilingCheck(), Rate(1000), Swap(Tuning, "\"critPermille\": 50", "\"critPermille\": 0"), Swap(Abilities, "\"weapon\", " + HewDice, "\"weapon\", \"dice\": \"1d2\""), Swap(Options, "damage.extraDice", "save.disadvantage"), Swap(Classes, UseCap, ""))
+            Hew(Rate(1000), Swap(Tuning, "\"critPermille\": 50", "\"critPermille\": 0"), Swap(Abilities, "\"weapon\", " + HewDice, "\"weapon\", \"dice\": \"1d2\""), Swap(Options, "damage.extraDice", "save.disadvantage"), Swap(Classes, UseCap, ""))
@@ -429 +424 @@
-        var failures = Run(new HewCeilingCheck(), edits);
+        var failures = Hew(edits);
```

- [ ] **Step 2: Run them and see them fail.** The build passes. `dotnet test tests/Core.Tests --filter "FullyQualifiedName~PickCheckTests|FullyQualifiedName~ClassNameTests|FullyQualifiedName~ClassCheckTests|FullyQualifiedName~VanguardCheckTests"`: 34 cases fail, among them `Each_check_declares_the_files_it_reads` of `ClassCheckTests` and of `VanguardCheckTests`. The rest of the changed tests pin what holds already, so the mutation checks are their proof.
- [ ] **Step 3: Write the code.** The files each check declares, in this order:

| Check | `Reads` |
|---|---|
| `ForbiddenClassGrant` | classes, options, stances, empower, subclasses, talents |
| `ClassGatedContent` | classes, options, pools, stances, empower, subclasses, talents, items |
| `HewCeiling` | classes, options, stances, empower, tuning, subclasses, talents, abilities |
| `TechniquePickerSize` | classes, options, subclasses |
| `FlagNotCondition` | classes, options, stances, empower, subclasses, talents, equiv |
| `ClassNames` | every kind of `ContentKinds.All` under `classes/` that is an `INamedRecordSource`, then the strings |

  - "No Empower line at all" is a failure where any option, feature, stance, talent or subclass feature applies one, by `AppliesLine`.
  - `ForbiddenClassGrant`: every talent and subclass feature, offered or not; and at `$.talents[i].ends[k]`, `"{talent}" ends "{condition}", an engine state outside the condition budget (CL 6.3).`
  - `HewCeiling`: each talent that the ladder offers is one use, from its row's level; each offered subclass's features are uses as a class's are. The lines are had from the lowest level at which anything the class has or is offered applies them. `forcedMovement.pull` without a measured part fails as a push does; the failure's words are now `whose move it is` for both.
  - `TechniquePickerSize`: a subclass's options are added to its class's, one subclass at a time, and the failure is at the subclass feature that passes 6.
  - `FlagNotCondition`: the features of subclasses.
  - `ClassGatedContent`: the ids of subclasses, their features and linked abilities, and talents; the ladder is no longer read for them.
  - `ClassNames`: the ladder's names go. A name fails once for a clash outside the class layer and once for one with an earlier name inside it.
  - Correct the summaries of these checks to what they now read: in that of `TechniquePickerSize` the words "options that a talent or a subclass adds (M1-21)" go, and in that of `ClassNames` "One failure per name" becomes one for each of the two clashes.
- [ ] **Step 4: Run the verification set.** Expected Core.Tests: **9,918**; no hash moves.
- [ ] **Step 5: Mutation checks.**

| Change | Fails | One of them |
|---|---|---|
| `VanguardChecks.cs`: `foreach (var (level, talent) in Talents(content, c))` → `foreach (var (level, talent) in Talents(content, c).Take(0))` | 5 | `PickCheckTests.A_talent_that_no_class_offers_is_not_held_to_Hew` |
| `VanguardChecks.cs`: `talent.Id, level, talent.EffectKinds` → `talent.Id, 1, talent.EffectKinds` | 1 | `PickCheckTests.Drive_Through_and_Pivot_are_held_to_Hews_expected_damage` |
| `VanguardChecks.cs`: `foreach (var (subclassAt, subclass) in Subclasses(content, c)) { foreach` → `foreach (var (subclassAt, subclass) in Subclasses(content, c).Take(0)) { foreach` | 2 | `PickCheckTests.A_subclasss_uses_are_held_to_it` |
| `VanguardChecks.cs`: `Unseen(Pull, ForcedKind.Pull) ? Pull : null` → `null` | 1 | `PickCheckTests.A_talent_with_no_number_behind_its_kind_fails` |
| `VanguardChecks.cs`: `return Unseen(Push, ForcedKind.Push) ? Push :` → `return` | 6 | `PickCheckTests.A_talent_with_no_number_behind_its_kind_fails` |
| `ClassChecks.cs`: `kinds.Contains(ClassEffectKinds.Empower) \|\| kinds.Contains(ClassEffectKinds.EmpowerFree)` → `kinds.Contains(ClassEffectKinds.Empower)` | 3 | `ClassCheckTests.A_record_that_applies_a_line_needs_one` |
| `VanguardChecks.cs`: `.Concat(Subclasses(content, c).SelectMany(offered => offered.Subclass.Features))` → removed | 2 | `PickCheckTests.A_pick_that_applies_a_line_brings_them_all_at_its_level` |
| `VanguardChecks.cs`: `.Concat(Talents(content, c).Where(offered => AppliesLine(offered.Talent.EffectKinds)).Select(offered => offered.Level))` → removed | 1 | `PickCheckTests.A_pick_that_applies_a_line_brings_them_all_at_its_level` |
| `VanguardChecks.cs`: `levels.Min()` → `levels.Max()` | 2 | `PickCheckTests.A_pick_that_applies_a_line_brings_them_all_at_its_level` |
| `ClassChecks.cs`: `?? content.All<TalentDefinition>().FirstOrDefault(talent => AppliesLine(talent.EffectKinds))?.Id` → removed | 1 | `ClassCheckTests.A_record_that_applies_a_line_needs_one` |
| `ClassChecks.cs`: `?? content.All<SubclassDefinition>().SelectMany(s => s.Features).FirstOrDefault(f => AppliesLine(f.EffectKinds))?.Id` → removed | 1 | `ClassCheckTests.A_record_that_applies_a_line_needs_one` |
| `VanguardChecks.cs`: `Hold(SubclassesKind.File, subclassAt, c, before: c.Features, subclass.Features);` → removed | 1 | `PickCheckTests.A_subclasss_options_join_those_of_the_class` |
| `VanguardChecks.cs`: `before: c.Features, subclass.Features` → `before: [], subclass.Features` | 1 | `PickCheckTests.A_subclasss_options_join_those_of_the_class` |
| `ClassChecks.cs`: `CheckKinds(TalentsKind.File, at, talent.Id, talent.EffectKinds, fail);` → removed | 2 | `PickCheckTests.A_pick_that_grants_what_no_class_may_fails` |
| `ClassChecks.cs`: `CheckFeatures(SubclassesKind.File, Item("$.subclasses", i), ((SubclassDefinition)subclasses[i]).Features, fail);` → removed | 2 | `PickCheckTests.A_pick_that_grants_what_no_class_may_fails` |
| `ClassChecks.cs`: `EngineStates.Contains(talent.Ends[k],` → `EngineStates.Contains(talent.Ends[k] + "x",` | 2 | `PickCheckTests.A_talent_that_ends_an_engine_state_fails` |
| `ClassChecks.cs`: `.Concat(subclasses.SelectMany(s => s.Features))` → removed | 2 | `ClassCheckTests.An_item_naming_a_class_layer_id_fails` |
| `ClassChecks.cs`: `.Concat(subclasses.Select(s => s.Id))` → removed | 1 | `ClassCheckTests.An_item_naming_a_class_layer_id_fails` |
| `ClassChecks.cs`: `.Concat(content.All<TalentDefinition>().Select(t => t.Id))` → removed | 1 | `ClassCheckTests.An_item_naming_a_class_layer_id_fails` |
| `VanguardChecks.cs`: `OfFeatures(SubclassesKind.File, Item("$.subclasses", i), ((SubclassDefinition)subclasses[i]).Features);` → removed | 2 | `PickCheckTests.A_flag_of_a_subclass_feature_that_does_what_a_condition_does_fails` |
| `ClassChecks.cs`: `Report(names.Take(i).FirstOrDefault(` → `if (!others.Any(o => SameText(o.Text, name.DisplayName))) Report(names.Take(i).FirstOrDefault(` | 1 | `ClassNameTests.A_name_equal_to_another_layers_and_to_a_class_names_fails_for_each` |
| `ClassChecks.cs`: `entry.Field == StringField.Name && !` → `!` | 1 | `ClassNameTests.A_line_with_the_words_of_a_name_is_no_clash` |
| `ClassChecks.cs`: `kind is INamedRecordSource && kind.FileName` → `kind is INamedRecordSource and not TalentsKind && kind.FileName` | 2 | `ClassNameTests.A_talent_name_equal_to_a_feature_name_fails_at_the_talent` |
| `ClassChecks.cs`: `Report(names.Take(i).FirstOrDefault(n => SameText(n.DisplayName, name.DisplayName))?.DisplayKey);` → removed | 3 | `ClassNameTests.A_name_equal_to_another_layers_and_to_a_class_names_fails_for_each` |
| `PickChecks.cs`: `Hold(TalentsKind.File, Item("$.talents", i),` → `if (content.All<ClassDefinition>().Any(c => c.Ladder.Any(row => row.Options.Contains(talent.Id)))) Hold(TalentsKind.File, Item("$.talents", i),` | 1 | `PickCheckTests.A_talent_that_no_class_offers_is_read` |
| `PickChecks.cs`: `Features(SubclassesKind.File, Item("$.subclasses", i),` → `if (content.All<ClassDefinition>().Any(c => c.Ladder.Any(row => row.Options.Contains(subclasses[i].Id)))) Features(SubclassesKind.File, Item("$.subclasses", i),` | 1 | `PickCheckTests.A_subclass_that_no_class_offers_is_read` |
| `ClassChecks.cs`: `CheckKinds(TalentsKind.File, at, talent.Id,` → `if (content.All<ClassDefinition>().Any(c => c.Ladder.Any(row => row.Options.Contains(talent.Id)))) CheckKinds(TalentsKind.File, at, talent.Id,` | 1 | `PickCheckTests.A_talent_that_no_class_offers_is_read` |
| `ClassChecks.cs`: `CheckFeatures(SubclassesKind.File, Item("$.subclasses", i),` → `if (content.All<ClassDefinition>().Any(c => c.Ladder.Any(row => row.Options.Contains(subclasses[i].Id)))) CheckFeatures(SubclassesKind.File, Item("$.subclasses", i),` | 1 | `PickCheckTests.A_subclass_that_no_class_offers_is_read` |
| `VanguardChecks.cs`: `OfFeatures(SubclassesKind.File, Item("$.subclasses", i),` → `if (content.All<ClassDefinition>().Any(c => c.Ladder.Any(row => row.Options.Contains(subclasses[i].Id)))) OfFeatures(SubclassesKind.File, Item("$.subclasses", i),` | 1 | `PickCheckTests.A_subclass_that_no_class_offers_is_read` |
| `VanguardChecks.cs`: `foreach (var (level, talent) in Talents(content, c))` → `foreach (var (level, talent) in content.All<TalentDefinition>().Select(t => (2, t)))` | 1 | `PickCheckTests.A_talent_that_no_class_offers_is_not_held_to_Hew` |
| `VanguardChecks.cs`: `before: c.Features, subclass.Features` → `before: [.. c.Features, .. Subclasses(content, c).Where(o => o.Subclass != subclass).SelectMany(o => o.Subclass.Features)], subclass.Features` | 1 | `PickCheckTests.Two_subclasses_do_not_add_up_in_the_picker` |
| `ClassChecks.cs`: `.Concat(features.Select(f => f.Ability).OfType<string>())` → `.Concat(classes.SelectMany(c => c.Features).Select(f => f.Ability).OfType<string>())` | 1 | `ClassCheckTests.An_item_naming_the_ability_of_a_subclass_feature_fails` |
| `VanguardChecks.cs`: `\|\| feature.Options.Any(id => AppliesLine(content.Find<OptionDefinition>(id)!)))` → `\|\| (c.Features.Contains(feature) && feature.Options.Any(id => AppliesLine(content.Find<OptionDefinition>(id)!))))` | 1 | `PickCheckTests.An_option_of_a_subclass_brings_the_lines_at_its_level` |

- [ ] **Step 6: Commit.**

```bash
git add src/Core/Validation/Checks/ClassChecks.cs src/Core/Validation/Checks/VanguardChecks.cs tests/Core.Tests/ClassCheckTests.cs tests/Core.Tests/ClassNameTests.cs tests/Core.Tests/PickCheckTests.cs tests/Core.Tests/VanguardCheckTests.cs
git commit -m "M1-21a: the checks on the class layer read the talents and the subclasses"
```

### Task 6: V21 (d), the on-hit half

**Files:**
- Modify: `src/Core/Classes/Kits.cs`, `src/Core/Effects/RulesContext.cs`, `src/Core/Validation/Checks/V21Checks.cs`; `docs/roadmap/README.md` (one row of the V21 table, which `V21CheckTests` parses); `tests/Core.Tests/{ArchitectureTests,ClassRecordTests,CreationPreviewTests,KitFixtures,KitIssueTests,KitProblemTests,KitRecordTests,RunStartTests,V21CheckTests}.cs`

**Interfaces:**
- Consumes: Task 2's `EmpowerFree` and `SubclassDefinition`; Task 1's `TalentDefinition`; `RulesContext.FindEmpowerLine(string verbId)`, `EmpowerLine.Payable`.
- Produces:

```csharp
public enum KitProblemKind { /* … */ NoVerb, NoOnHitVerb, NoFallbackDamage, /* … */ }   // the order is the order of Kits.Problems
public sealed class RulesContext
{
    public SubclassDefinition? FindSubclass(string id);
    public TalentDefinition? FindTalent(string id);
    // ContentFiles: 17 → 19, the two files after classes/stances.json
}
```

- [ ] **Step 1: Write the failing tests.** The second class's kit needs an on-hit verb in set B, since its ladder is a copy of the Vanguard's: a handaxe (Cleave) beside the dagger. A greatclub (Push, bludgeoning) replaces the flail, whose Pry is not on a hit.

```diff
=== tests/Core.Tests/ArchitectureTests.cs
@@ -218 +218 @@
-        Assert.Equal(17, files.Count);
+        Assert.Equal(19, files.Count);
=== tests/Core.Tests/ClassRecordTests.cs
@@ -106,0 +107,2 @@
+        Assert.NotNull(copy.FindSubclass("subclass.vanguard.weaponmaster"));
+        Assert.NotNull(copy.FindTalent("talent.vanguard.pivot"));
=== tests/Core.Tests/CreationPreviewTests.cs
@@ -74 +74 @@
-                new KitSetLine(WeaponSetId.B, "item.weapon.dagger", "item.weapon.dagger", 15, 6),
+                new KitSetLine(WeaponSetId.B, "item.weapon.handaxe", "item.weapon.dagger", 15, 6),
=== tests/Core.Tests/KitFixtures.cs
@@ -25 +25 @@
-    /// <paramref name="armour"/>, a mace and a dagger beside a dagger, one potion. AC 15 in leather at the suggested array (Dexterity +3).
+    /// <paramref name="armour"/>, a mace and a handaxe beside a dagger, one potion. AC 15 in leather at the suggested array (Dexterity +3).
@@ -30 +30 @@
-        string setB = "{\"main\": \"item.weapon.dagger\", \"off\": \"item.weapon.dagger\"}",
+        string setB = "{\"main\": \"item.weapon.handaxe\", \"off\": \"item.weapon.dagger\"}",
=== tests/Core.Tests/KitIssueTests.cs
@@ -100 +100 @@
-                Made(2, "item.weapon.dagger", new WeaponSetSlot(H, WeaponSetId.B, Hand.Main)),
+                Made(2, "item.weapon.handaxe", new WeaponSetSlot(H, WeaponSetId.B, Hand.Main)),
=== tests/Core.Tests/KitProblemTests.cs
@@ -39 +39 @@
-    [InlineData(KitsFile, SetB, "\"B\": {\"main\": \"item.weapon.flail\"}",
+    [InlineData(KitsFile, SetB, "\"B\": {\"main\": \"item.weapon.greatclub\"}",
@@ -42,0 +43,4 @@
+    [InlineData(KitsFile, SetB, "\"B\": {\"main\": \"item.weapon.longsword\"}",
+        NoOnHitVerb, "sets.B", "no weapon of the set has an on-hit verb with a payable Empower line, which \"feature.vanguard.practised_hand\" applies.")]
+    [InlineData(EmpowerKind.File, "\"verb.cleave\", \"wave\": \"M1\", \"tags\": [\"geometry\", \"accuracy\"], \"payable\": true", "\"verb.cleave\", \"wave\": \"M1\", \"tags\": [\"geometry\", \"accuracy\"], \"payable\": false",
+        NoOnHitVerb, "sets.B", "no weapon of the set has an on-hit verb with a payable Empower line, which \"feature.vanguard.practised_hand\" applies.")]
@@ -85 +89,2 @@
-    /// is the same dagger where its verb works.
+    /// is the same dagger where its verb works, but Nick is of the off-hand attack, and a longbow's Aim of the attack: neither
+    /// is on a hit. Beside a Cleave the dagger's set has one.
@@ -88,7 +93,48 @@
-    [InlineData("{\"main\": \"item.weapon.dagger\"}", false)]
-    [InlineData("{\"main\": \"item.weapon.dagger\", \"off\": \"item.shield.shield\"}", false)]
-    [InlineData("{\"main\": \"item.weapon.dagger\", \"off\": \"item.weapon.dagger\"}", true)]
-    [InlineData("{\"main\": \"item.weapon.handaxe\"}", true)]
-    [InlineData("{\"main\": \"item.weapon.longbow\"}", true)]
-    public void A_verb_counts_where_the_weapon_is_held(string setB, bool works) =>
-        Assert.Equal(works ? [] : [(NoVerb, "sets.B")], KindsOf(Kit(SetB, "\"B\": " + setB)));
+    [InlineData("{\"main\": \"item.weapon.dagger\"}", NoVerb)]
+    [InlineData("{\"main\": \"item.weapon.dagger\", \"off\": \"item.shield.shield\"}", NoVerb)]
+    [InlineData("{\"main\": \"item.weapon.dagger\", \"off\": \"item.weapon.dagger\"}", NoOnHitVerb)]
+    [InlineData("{\"main\": \"item.weapon.longbow\"}", NoOnHitVerb)]
+    [InlineData("{\"main\": \"item.weapon.handaxe\"}", null)]
+    [InlineData("{\"main\": \"item.weapon.handaxe\", \"off\": \"item.weapon.dagger\"}", null)]
+    [InlineData("{\"main\": \"item.weapon.dagger\", \"off\": \"item.weapon.handaxe\"}", null)]
+    public void A_verb_counts_where_the_weapon_is_held(string setB, KitProblemKind? problem) =>
+        Assert.Equal(problem is { } kind ? [(kind, "sets.B")] : [], KindsOf(Kit(SetB, "\"B\": " + setB)));
+
+    /// <summary>
+    /// The on-hit verb is asked of a class that applies a free line, itself or by a pick its ladder offers (VG 7.10), whichever
+    /// record names the kind.
+    /// </summary>
+    [Theory]
+    [InlineData(null, null, false)]
+    [InlineData(ClassesKind.File, "\"cost.free.momentum\"", true)]
+    [InlineData(TalentsKind.File, "\"stand.free\"", true)]
+    public void An_on_hit_verb_is_asked_where_a_free_line_is_applied(string? file, string? beside, bool asked) =>
+        Assert.Equal(
+            asked ? [(NoOnHitVerb, "sets.B")] : [],
+            KindsOf(
+                [
+                    Kit(SetB, "\"B\": {\"main\": \"item.weapon.longsword\"}"),
+                    Swap(SubclassesKind.File, "\"cost.free.empower\"", "\"save.disadvantage\""),
+                    .. file is null ? [] : new[] { Swap(file, beside!, beside + ", \"cost.free.empower\"") },
+                ]));
+
+    /// <summary>Set A is asked as set B is, and a set with an on-hit verb answers for itself alone.</summary>
+    [Fact]
+    public void Set_A_is_asked_too() =>
+        Assert.Equal(
+            [(NoOnHitVerb, "sets.A")],
+            KindsOf(Kit(Hammer, "\"main\": \"item.weapon.longsword\""), Kit(SetB, "\"B\": {\"main\": \"item.weapon.greatclub\"}")));
+
+    /// <summary>The Weaponmaster is no pick of a class whose ladder offers another subclass, so its Practised Hand asks nothing.</summary>
+    [Fact]
+    public void A_subclass_that_the_class_does_not_offer_asks_nothing()
+    {
+        const string Offered = "[\"subclass.vanguard.weaponmaster\"], \"recommended\": \"subclass.vanguard.weaponmaster\"";
+        Assert.Empty(KindsOf(
+            Kit(SetB, "\"B\": {\"main\": \"item.weapon.longsword\"}"),
+            Append(SubclassesKind.File, "{\"id\": \"subclass.test\", \"wave\": \"M1\", \"mechanicIds\": [\"a\"], \"features\": [{\"id\": \"feature.test.spare\", \"level\": 3, \"pool\": \"pool.practised_hand\", \"effectKinds\": [\"save.disadvantage\"], \"subject\": \"hitTarget\", \"trigger\": \"onHit\"}]}"),
+            Append(
+                "strings/en.json", Row("subclass.test.name", "Fixture subclass", "name"), Row("subclass.test.preview", "Fixture.", "line"),
+                Row("feature.test.spare.name", "Fixture spare", "name"), Row("feature.test.spare.text", "Fixture.", "line")),
+            Swap(ClassesKind.File, Offered, Offered.Replace("vanguard.weaponmaster", "test", StringComparison.Ordinal))));
+    }
@@ -102 +148 @@
-                Kit(SetB, "\"B\": {\"main\": \"item.weapon.flail\"}"),
+                Kit(SetB, "\"B\": {\"main\": \"item.weapon.greatclub\"}"),
=== tests/Core.Tests/KitRecordTests.cs
@@ -47,2 +47,2 @@
-    /// SK 4.2: each set's verb is on-hit, which the Vanguard's Practised Hand reads (VG 7.10). The check of it is M1-21's, where
-    /// the feature's record ships; until then this pins the content.
+    /// SK 4.2: each set's verb is on-hit, which the Vanguard's Practised Hand reads (VG 7.10). <c>V21.KitVerbPerSet</c>
+    /// checks it; this names the two verbs.
=== tests/Core.Tests/RunStartTests.cs
@@ -167 +167 @@
-        Assert.Equal(["item.weapon.mace", "item.weapon.dagger", "item.weapon.dagger", "item.armour.leather", "item.potion.healing"], s.Items.Select(i => i.Record));
+        Assert.Equal(["item.weapon.mace", "item.weapon.handaxe", "item.weapon.dagger", "item.armour.leather", "item.potion.healing"], s.Items.Select(i => i.Record));
=== tests/Core.Tests/V21CheckTests.cs
@@ -189 +189 @@
-            [Kit(SetB, "\"B\": {\"main\": \"item.weapon.flail\"}")],
+            [Kit(SetB, "\"B\": {\"main\": \"item.weapon.greatclub\"}")],
@@ -198,0 +199,7 @@
+    /// <summary>VG 7.10: both sets carry an on-hit verb, since Practised Hand applies its line. Skewer's is one; Parry is a guard.</summary>
+    [Fact]
+    public void A_set_without_an_on_hit_verb_fails_KitVerbPerSet() =>
+        Fails(
+            [Kit(SetB, "\"B\": {\"main\": \"item.weapon.longsword\"}")],
+            ("KitVerbPerSet", "$.kits[0].sets.B", "no weapon of the set has an on-hit verb with a payable Empower line, which \"feature.vanguard.practised_hand\" applies."));
+
@@ -296 +303 @@
-                ("(d) `KitTwoTypes`", "check"), ("(d) `KitVerbPerSet`", "check"), ("(d) `KitVerbPerSet`, on-hit", "deferral"),
+                ("(d) `KitTwoTypes`", "check"), ("(d) `KitVerbPerSet`", "check"), ("(d) `KitVerbPerSet`, on-hit", "check"),
@@ -310 +317 @@
-            Assert.Equal(row[2] == "deferral", Regex.IsMatch(row[3], "^M(1-21|2-09|2-21) "));
+            Assert.Equal(row[2] == "deferral", Regex.IsMatch(row[3], "^M(2-09|2-21) "));
```

- [ ] **Step 2: Run them and see them fail.** `dotnet build tests/Core.Tests`: CS0103 for `NoOnHitVerb`.
- [ ] **Step 3: Write the code.**
  - `RulesContext` holds both tables: the constructor (after `stances`), the copy constructor, `Empty`, `Create` and `ContentFiles`. The copy constructor is the one that is easy to forget; `ClassRecordTests` asks a copy.
  - `Kits.Problems`, after the `NoVerb` problems, for sets A and B: where something names `cost.free.empower` (a feature of the class; then the features of each subclass and each talent that its ladder offers, in ladder order), a set that has a working verb needs one that has the trigger `onHit` and a payable Empower line. Field `sets.A` or `sets.B`; text `no weapon of the set has an on-hit verb with a payable Empower line, which "{id}" applies.`, `{id}` being the first record that names the kind. "Working" is `HasVerb`'s rule, unchanged: Nick works in the off hand alone.
  - `V21.KitVerbPerSet` reports both kinds; correct the summary of `KitVerbPerSetCheck`, which says that the on-hit half is M1-21's. `Kits.Issue` refuses a kit with either, as with any problem.
  - In the V21 table of `docs/roadmap/README.md`, the row "(d) `KitVerbPerSet`, on-hit" becomes:

```markdown
| (d) `KitVerbPerSet`, on-hit | on-hit where a class feature reads it | check | `V21.KitVerbPerSet`: where the class, or a talent or subclass its ladder offers, names `cost.free.empower`, each set has a weapon verb that works in its hand, acts on a hit and has a payable Empower line |
```

- [ ] **Step 4: Run the verification set** and the name list. Expected Core.Tests: **9,928**; no hash moves.
- [ ] **Step 5: Mutation checks.**

| Change | Fails | One of them |
|---|---|---|
| `Kits.cs`: `v.Trigger == VerbTrigger.OnHit &&` → removed | 6 | `KitProblemTests.A_verb_counts_where_the_weapon_is_held` |
| `Kits.cs`: `is { Payable: true }` → `is not null` | 1 | `KitProblemTests.Each_problem_is_reported_alone` |
| `Kits.cs`: `if (!verbs.IsEmpty && !verbs` → `if (!verbs` | 7 | `KitIssueTests.A_kit_with_problems_is_refused_with_each_text` |
| `Kits.cs`: `&& !verbs.Any(v => v.Trigger == VerbTrigger.OnHit && rules` → `&& !verbs.All(v => v.Trigger == VerbTrigger.OnHit && rules` | 8 | `CreationPreviewTests.The_preview_reads_the_kit_and_the_tuning` |
| `Kits.cs`: `if (AppliesFreeLine(rules, held) is { } reader)` → `if ((AppliesFreeLine(rules, held) ?? "x") is { } reader)` | 2 | `KitProblemTests.A_subclass_that_the_class_does_not_offer_asks_nothing` |
| `Kits.cs`: `return held.Features` → `return held.Features.Take(0)` | 1 | `KitProblemTests.An_on_hit_verb_is_asked_where_a_free_line_is_applied` |
| `Kits.cs`: `.Concat(offered.Select(rules.FindTalent).OfType<TalentDefinition>().Select(talent => (talent.Id, talent.EffectKinds)))` → removed | 1 | `KitProblemTests.An_on_hit_verb_is_asked_where_a_free_line_is_applied` |
| `Kits.cs`: `.Concat(offered.Select(rules.FindSubclass).OfType<SubclassDefinition>().SelectMany(subclass => subclass.Features))` → removed | 6 | `KitProblemTests.A_verb_counts_where_the_weapon_is_held` |
| `V21Checks.cs`: `, KitProblemKind.NoOnHitVerb` → removed | 1 | `V21CheckTests.A_set_without_an_on_hit_verb_fails_KitVerbPerSet` |
| `RulesContext.cs`: `_subclasses = other._subclasses;` → `_subclasses = [];` | 1 | `ClassRecordTests.A_copied_context_keeps_the_class_tables` |
| `RulesContext.cs`: `_talents = other._talents;` → `_talents = [];` | 1 | `ClassRecordTests.A_copied_context_keeps_the_class_tables` |
| `RulesContext.cs`: `TalentsKind.File,` → removed | 1 | `ArchitectureTests.ContentFiles_names_every_file_the_rules_are_built_from` |
| `RulesContext.cs`: `SubclassesKind.File,` → removed | 1 | `ArchitectureTests.ContentFiles_names_every_file_the_rules_are_built_from` |
| `Kits.cs`: `if (!verbs.IsEmpty` → `if (set == WeaponSetId.B && !verbs.IsEmpty` | 1 | `KitProblemTests.Set_A_is_asked_too` |
| `Kits.cs`: `held.Ladder.SelectMany(row => row.Options).ToImmutableArray();` → `held.Ladder.SelectMany(row => row.Options).Append("subclass.vanguard.weaponmaster").ToImmutableArray();` | 1 | `KitProblemTests.A_subclass_that_the_class_does_not_offer_asks_nothing` |
| `Kits.cs`: `weapons.Where(p => p.Set == set).Select` → `weapons.Where(p => p.Set == set && p.Hand == Hand.Main).Select` | 2 | `KitProblemTests.A_verb_counts_where_the_weapon_is_held` |

- [ ] **Step 6: Commit.**

```bash
git add src/Core/Classes/Kits.cs src/Core/Effects/RulesContext.cs src/Core/Validation/Checks/V21Checks.cs docs/roadmap/README.md tests/Core.Tests/ArchitectureTests.cs tests/Core.Tests/ClassRecordTests.cs tests/Core.Tests/CreationPreviewTests.cs tests/Core.Tests/KitFixtures.cs tests/Core.Tests/KitIssueTests.cs tests/Core.Tests/KitProblemTests.cs tests/Core.Tests/KitRecordTests.cs tests/Core.Tests/RunStartTests.cs tests/Core.Tests/V21CheckTests.cs
git commit -m "M1-21a: each weapon set of a kit has a verb that Practised Hand can apply"
```

### Task 7: Close-out docs

**Files:**
- Modify: `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/m2-full-run.md`, `docs/roadmap/README.md`, `docs/effects-vocabulary.md`, `content/README.md`, and under `docs/superpowers/specs/`: `2026-11-18-vanguard-class-design.md` (VG 7.1, 7.6, 7.9, 7.13, 8.1, 13.1, 13.2, 18.1), `2026-11-17-classes-concepts-design.md` (the header, 12.1, 12.2), `2026-11-23-starting-kits-design.md` (SK 9.2)

**Interfaces:** none. Line numbers are those after Task 6; the Diffs rule of the header applies. The specs get "As built" notes; no rule changes. `content/README.md` is not hashed content.

- [ ] **Step 1: The roadmap step and the specs.** This holds the six-PR split, the PR that takes each carry, boxes 4, 6 and 7, the carries out, and the SRD rows of VG 18.1.

```diff
=== docs/roadmap/m1-vertical-slice.md
@@ -1159 +1159,2 @@
-    (`sharesToppleCount` is M2's);
+    (`sharesToppleCount` is on `verb.topple` since M1-21a; the
+    universal Shove has none);
@@ -1545 +1546,2 @@
-    - `sharesToppleCount`;
+    - `sharesToppleCount` [on `verb.topple`: M1-21a; on Drive Through:
+      M1-21d; the other sources: M2-04];
@@ -2502 +2504 @@
-  pool kind that no record uses until M1-21. `perTargetRoundCount` is
+  pool kind that no record uses until M1-21a. `perTargetRoundCount` is
@@ -2504 +2506,2 @@
-  kind moves to M1-21 with `sharesToppleCount` (M1-19a plan call 4).
+  kind moves to M1-21 with `sharesToppleCount` (M1-19a plan call 4)
+  [M1-21a built the mark on Topple, and no record kind].
@@ -2921 +2924 @@
-  options of talents and subclasses (M1-21); `TechniquePickerSize` does
+  options of talents and subclasses (M1-21a, built); `TechniquePickerSize` does
@@ -2985,0 +2989,15 @@
+In six PRs, decided by the lead under the owner's standing delegation.
+**M1-21a
+([plan](../superpowers/plans/2026-12-29-m1-21a-the-records.md)):** the
+talent and subclass records and the checks that read them (boxes 4, 6
+and 7; rules 42, save 29: nothing in play changes). **M1-21b:** the
+picks on `UnitClass`, and Grim Resolve (no box). **M1-21c:** the second
+question of a hit, and Pivot (no box). **M1-21d:** Drive Through (box
+8). **M1-21e:** Practised Hand (boxes 9 and 10). **M1-21f:** experience,
+the Top-up and the level-ups (boxes 1, 2, 3 and 5; 3 and 5 in part,
+since no command sets the flag before M1-35, which then gets a Done-when
+box for it), and the close. Each later PR takes the next free version if
+it changes an outcome or a saved shape. No play can raise a level before
+M1-21f, so no pick is ever offered and inert. A carry below ends with
+the PR that takes it, in brackets.
+
@@ -2988 +3006,3 @@
-- Level 2 talent card: Drive Through, Pivot, Grim Resolve.
+  [M1-21f]
+- Level 2 talent card: Drive Through, Pivot, Grim Resolve. [the records:
+  M1-21a; the effects: M1-21d, M1-21c and M1-21b; the card: M1-21f]
@@ -2990 +3010 @@
-  Hand.
+  Hand. [the record: M1-21a; the effect: M1-21e; the card: M1-21f]
@@ -2992 +3012 @@
-  once; several levels resolve in level order; HP 21/31/41.
+  once; several levels resolve in level order; HP 21/31/41. [M1-21f]
@@ -2997 +3017 @@
-  (Its trigger is wired in M1-35.)
+  (Its trigger is wired in M1-35.) [M1-21f]
@@ -3000,0 +3021 @@
+  [M1-21f]
@@ -3003 +3024 @@
-  an inner method of `Healing` that raises no event.
+  an inner method of `Healing` that raises no event. [M1-21f]
@@ -3010,2 +3031,6 @@
-    names from them instead of from the ladder;
-  - the first `turnAllowance` pool records;
+    names from them instead of from the ladder; [built in M1-21a:
+    `TalentRecordTests`, `SubclassRecordTests`; `ClassNames` reads every
+    class kind that names its records]
+  - the first `turnAllowance` pool records; [built in M1-21a:
+    `pool.drive_through` and `pool.practised_hand`; first spent in M1-21d
+    and M1-21e]
@@ -3013 +3038,4 @@
-    (M1-19a plan call 4).
+    (M1-19a plan call 4). [M1-21a builds `sharesToppleCount` on
+    `verb.topple`, which the engine reads; Drive Through's own comes with
+    its reader, M1-21d. The record kind is not built: the counts stay
+    engine state (`RoundKeys`), and nothing would read a record of one]
@@ -3020 +3048 @@
-  layer's kinds.
+  layer's kinds. [all built in M1-21a: `ClassNameTests`]
@@ -3024 +3052 @@
-    in `Unit.Abilities`;
+    in `Unit.Abilities`; [M1-21f]
@@ -3026 +3054 @@
-    bump;
+    bump; [M1-21b]
@@ -3029 +3057 @@
-    but is refused at load, and throws on a class pool question.
+    but is refused at load, and throws on a class pool question. [M1-21f]
@@ -3035 +3063 @@
-    is ticked without it;
+    is ticked without it; [built in M1-21a: `V21.KitVerbPerSet`]
@@ -3037,0 +3066 @@
+    [M1-21f]
@@ -3050,0 +3080 @@
+  [Pivot: M1-21c; Drive Through: M1-21d; Practised Hand: M1-21e]
@@ -3056 +3086 @@
-  spent. A free Empower by Practised Hand sets no Momentum:
+  spent. [M1-21e] A free Empower by Practised Hand sets no Momentum:
@@ -3068 +3098,2 @@
-  13.2) arrives with the first `turnAllowance` records.
+  13.2) arrives with the first `turnAllowance` records. [all built in
+  M1-21a: `PickCheckTests`]
@@ -3074,0 +3106 @@
+  [M1-21b]
@@ -3087,0 +3120,20 @@
+  [Drive Through and the row: M1-21d; Practised Hand's policies: M1-21e]
+- Carried from M1-21a:
+  - to M1-21b: the engine reads `effectKinds` of a class's features only
+    (`RulesContext.HasFeatureKind`), and `Classes.PoolMax` the pools of
+    the class. The unit's picks join both: until they do, an allowance
+    holds 0 for everyone. `ends` is in the order in which Grim Resolve
+    ends a condition when the player names none;
+  - to M1-21c: `talent.vanguard.pivot` names no distance and says
+    nothing of the weapon's own push; its text already says that the
+    weapon does not also push;
+  - to M1-21d: `sharesToppleCount` for Drive Through's Prone (VG 8.1,
+    6.4 rule 6). The talent record refuses the field until its reader is
+    built;
+  - to M1-21e: Practised Hand's two policies, own turn and reaction (VG
+    7.12), as fields of the record or in code; the record has none.
+    `MomentumRules.Set` reads which ability the charge is, not what paid
+    for it (M1-20f, a deferred minor of its Task 3), so a Practised Hand
+    Empower must not set Momentum by that path;
+  - to M1-21f: the cards show `<talent>.text`, `<subclass>.preview` and
+    `<feature>.text`, which ship already.
@@ -3097 +3149,9 @@
-- [ ] `SubclassCopiesBaseLean`, `SubclassAddsPool` pass.
+- [x] `SubclassCopiesBaseLean`, `SubclassAddsPool` pass. [M1-21a:
+  `PickCheckTests.Each_check_is_registered_and_passes_on_the_repository_content`;
+  the failing fixtures:
+  `A_subclass_that_introduces_a_mechanic_of_its_class_fails`,
+  `A_subclass_feature_with_a_named_pool_its_class_lacks_fails`,
+  `A_subclass_feature_with_a_button_fails`,
+  `A_subclass_option_used_as_nothing_of_the_class_is_fails`. Limits: the
+  first compares ids, which a person writes; the second fails every
+  button, since "where a trigger would do" (CL 12.2) is a judgement]
@@ -3099 +3159 @@
-- [ ] V21 (d) `KitVerbPerSet`'s on-hit clause: each set of a kit whose
+- [x] V21 (d) `KitVerbPerSet`'s on-hit clause: each set of a kit whose
@@ -3103 +3163,5 @@
-- [ ] `HewCeiling` and `TechniquePickerSize` read the talent and
+  [M1-21a:
+  `V21CheckTests.A_set_without_an_on_hit_verb_fails_KitVerbPerSet`,
+  `KitProblemTests.An_on_hit_verb_is_asked_where_a_free_line_is_applied`,
+  `V21CheckTests.Every_V21_M1_clause_is_a_check_a_refusal_or_a_named_deferral`]
+- [x] `HewCeiling` and `TechniquePickerSize` read the talent and
@@ -3105 +3169,10 @@
-  M1-20a-2).
+  M1-20a-2). [M1-21a: `PickCheckTests`
+  (`Drive_Through_and_Pivot_are_held_to_Hews_expected_damage`,
+  `A_subclasss_options_join_those_of_the_class`,
+  `A_talent_whose_allowance_pays_for_damage_fails`). Limits:
+  `TechniquePickerSize` reads the subclasses only, since a talent record
+  has no field for an option and no M1 talent adds one (M2-04); a talent
+  that changes an option is measured alone, not on top of it; what Prone
+  or another condition is worth later is not measured (M2-04); the rank
+  validators and `CampOptionBound` are not needed by any M1-21 record,
+  since none has a rank or an Art (M2-04)]
@@ -3350,0 +3424,8 @@
+Carried from M1-21a: a target has one count a round of saves to knock it
+Prone, whoever makes them (`RoundKeys.Topple`; VG 6.4 rule 6, 8.1).
+Today a verb joins it by `sharesToppleCount`, and only `verb.topple`
+does. The universal Shove's Prone (`act.shove_prone`) does not share it.
+A monster's attack with the Topple verb shares it. If a monster's own
+ability knocks Prone in another way, this step decides whether it shares
+the count and gives its record the field.
+
@@ -3814,0 +3896,3 @@
+- Carried from M1-21a: when `ask` works off turn, Pivot may be offered
+  on a reaction attack too, and `talent.vanguard.pivot.text` then loses
+  "On your own turn".
@@ -4526,0 +4611,5 @@
+- Carried from M1-21a: the level-up cards show a talent's `<id>.name`
+  and `<id>.text`, and a subclass's `<id>.name` and `<id>.preview` with
+  the name and text of each of its features. All of them ship
+  (`content/strings/en.json`), and Drive Through's text is the longest,
+  so `CardFit` measures it.
@@ -4648 +4737 @@
-Done-when box there. (d)'s on-hit half is closed by M1-21's Done-when box
+Done-when box there. (d)'s on-hit half is built (M1-21a)
=== docs/roadmap/m2-full-run.md
@@ -247,3 +247,4 @@
-  `triggerMenu`, `leans`, `level1MechanicIds`, `signatureEvents`,
-  `signatureVerb`, `seedTarget`, `companionMainAbility`, `scalesBy`,
-  `rankOverride`, weapon-training filter expressions) arrive with the
+  `triggerMenu`, `leans`, `level1MechanicIds` [built in M1-21a],
+  `signatureEvents`, `signatureVerb`, `seedTarget`,
+  `companionMainAbility`, `scalesBy`, `rankOverride`, weapon-training
+  filter expressions) arrive with the
@@ -377,0 +379,25 @@
+Carried from M1-21a:
+- `level1MechanicIds` of the Vanguard gains `shieldwall` with that stance. A subclass record gains `verb_borrow` (VG
+  8.1), `offerLaneAdjust`, `artId` and `standFastRiderId` (VG 13.1), each refused as an unknown field until its reader
+  is built; so are `requires` and `barredFor` on a talent.
+- `content.CL122.SubclassAddsPool` fails every subclass feature that links an ability, and every subclass option that
+  is used as nothing of the class that spends the same pool is. A subclass that needs either says so in the check.
+- A subclass gives no ability yet, and `ClassLinks.Of` reads a class's own features only. The first subclass option
+  (Borrowed Form, Square Up, Ram) needs a way to grant its ability with the pick; `UngrantedClassLink`,
+  `UnlinkedClassGrant`, `ClassPools` (what the ability costs) and `AreaCapByLevel` then read the links of the
+  subclasses that a class offers.
+- Low Cut is a talent that adds an option to `pool.techniques` (VG 6.8). The talent record gains the field for it, and
+  `content.VG132.TechniquePickerSize` then reads `classes/talents.json`.
+- The level-2 menu changes (VG 7.6): Low Cut joins it and Grim Resolve moves to level 7.
+  `TalentRecordTests.The_records_are_the_level_2_menu` changes with it.
+- `LeanSpread` (CL 6.2, 12.2) is not built: it reads `leans`, which is refused until its reader exists. This step adds
+  both, or names the later step that does.
+- `content.VG132.TurnAllowanceNoDamage` has an empty allow-list. Battering Force's `collision.damage` is its first id
+  (VG 7.9): the check fails a kind that ends `.damage` already. The other turn allowances (Twin Verb, Square Up and
+  the rest) come as pool records.
+- No check asks a pick that names `cost.free.empower` or `shove.free` to spend a turn allowance, or two picks to spend
+  different ones, or that some pick spends each allowance (AC 3.3). The record tests pin the M1 picks.
+- `content.VG132.HewCeiling` measures a talent that changes an option by itself, and counts nothing for Prone. The
+  first talent, rank or signature option that lengthens another's push measures the two together.
+- A talent's `ends` is the first condition of its list that is held. Grim Resolve II adds `cond.staggered`.
+
@@ -405,0 +432,4 @@
+- [ ] `SubclassAddsPool`, `TurnAllowanceNoDamage`, `HewCeiling` and `TechniquePickerSize` read the level 4 to 10
+  records: which buttons and which allowance damage are allowed, a pick measured with the option it changes, and a
+  talent that adds an option. `UngrantedClassLink`, `UnlinkedClassGrant`, `ClassPools` and `AreaCapByLevel` read the
+  abilities that a subclass's options link (carried from M1-21a).
@@ -447,0 +478,7 @@
+Carried from M1-21a: each class lists its `level1MechanicIds` (required;
+the Shade's has `opening`, CL 7.3), and
+`content.CL122.SubclassCopiesBaseLean` compares them with its
+subclasses' `mechanicIds`. The Opening terms `damage.extraDice.opening`
+and `damage.flat.opening` join the allow-list of
+`content.VG132.TurnAllowanceNoDamage` (VG 7.9).
+
=== docs/superpowers/specs/2026-11-17-classes-concepts-design.md
@@ -75,0 +76,3 @@
+**(M1-21a, SRD check 2026-12-29)** The Vanguard's level-2 talents and
+Practised Hand are checked: Vanguard design 18.1.
+
@@ -1980,4 +1983,7 @@
-  `offerExcludes`, `triggerMenu`, `leans`, `level1MechanicIds`,
-  `signatureEvents`, `signatureVerb`, `seedTarget`,
-  `companionMainAbility`, `scalesBy` and, on options, `rankOverride`
-  (M2).
+  `offerExcludes`, `triggerMenu`, `leans`, `signatureEvents`,
+  `signatureVerb`, `seedTarget`, `companionMainAbility`, `scalesBy`
+  and, on options, `rankOverride` (M2).
+
+**As built in M1-21a:** `level1MechanicIds` on the class and
+`mechanicIds` on each subclass, as snake_case ids. `offerLaneAdjust`
+waits for M2-04.
@@ -2047,2 +2053,3 @@
-    `ClassEffectKinds.Forbidden`. The condition budget has no check yet,
-    because no class field names a condition;
+    `ClassEffectKinds.Forbidden`. The condition budget is read since
+    M1-21a, for the one class field that names conditions, a talent's
+    `ends`: an engine state fails;
@@ -2068,0 +2076,7 @@
+  **As built in M1-21a** (`PickChecks.cs`):
+  `content.CL122.SubclassCopiesBaseLean` compares the two lists of ids;
+  `content.CL122.SubclassAddsPool` fails a named pool that the class does
+  not hold, any linked ability, since "where a trigger would do" is a
+  judgement, and an option used as nothing of the class that spends the
+  pool is. `ForbiddenClassGrant` and `ClassGatedContent` read the
+  talents and the subclasses too.
=== docs/superpowers/specs/2026-11-18-vanguard-class-design.md
@@ -845 +845 @@
-| `level1MechanicIds` | techniques, holdTheLine, shieldwall, secondWindFull, surge, momentum |
+| `level1MechanicIds` | techniques, holdTheLine, shieldwall, secondWindFull, surge, momentum. **As built in M1-21a:** snake_case, and `shieldwall` comes with that stance (M2-04) |
@@ -1060,0 +1061,9 @@
+**As built in M1-21a:** the three records and their texts. Each has the
+trigger of what it modifies, or `onHit` and an allowance of its own. No
+unit has a talent before M1-21b, and play offers none before M1-21f. The
+texts state three limits that this section does not, decided by the lead
+under the owner's standing delegation: Pivot is for the hero's own turn;
+a pull or a shift by Pivot declines the weapon's own Push on that hit;
+Drive Through needs the target within the Shove's reach, 1 square.
+M1-21c and M1-21d build them.
+
@@ -1217,0 +1227,5 @@
+**As built in M1-21a:** `pool.drive_through` and `pool.practised_hand`
+are the first two `turnAllowance` records. They are no pools of the
+class: each belongs to the pick that spends it. The validator is
+`content.VG132.TurnAllowanceNoDamage`; its allow-list is empty in M1.
+
@@ -1409,0 +1424,6 @@
+**As built in M1-21a:** Drive Through also names `forcedMovement.push`
+and `collision.enable`, for its extra square, and Pivot
+`collision.enable`, for its pull; without them `HewCeiling` would
+measure neither. The conditions that Grim Resolve ends are the record's
+`ends`, beside the kind `condition.end`.
+
@@ -1468 +1488,2 @@
-- `mechanicIds [freeEmpower, verbBorrow]`; M1: `[freeEmpower]`.
+- `mechanicIds [freeEmpower, verbBorrow]`; M1: `[freeEmpower]`. **As
+  built in M1-21a:** `free_empower`, snake_case as every content id.
@@ -2380,4 +2401,4 @@
-  M1-21;
-- there is no `perTargetRoundCount` record yet: the counts are engine
-  state (`RoundKeys.Topple`, `RoundKeys.VerbMoved`), and the record kind
-  comes with `sharesToppleCount` (M1-21);
+  M1-21a;
+- there is no `perTargetRoundCount` record: the counts are engine
+  state (`RoundKeys.Topple`, `RoundKeys.VerbMoved`), and M1-21a, which
+  built `sharesToppleCount`, left them so;
@@ -2397,0 +2419,9 @@
+**As built in M1-21a:** the talent and subclass records are
+`classes/talents.json` and `classes/subclasses.json` (fields in
+`content/README.md`); which class offers one is the ladder's to say.
+`sharesToppleCount` is on `verb.topple`; Drive Through's comes with its
+reader (M1-21d). `perTargetRoundCount` is not a record kind: the counts
+of 7.9 stay engine state. `requires`, `barredFor`, `offerLaneAdjust`,
+`artId` and `standFastRiderId` are refused as unknown fields until
+M2-04.
+
@@ -2434 +2464,7 @@
-(M1-21, M2-04).
+(M1-21a, M2-04).
+
+**As built in M1-21a:** `content.VG132.TurnAllowanceNoDamage`, with an
+empty allow-list; `HewCeiling`, `TechniquePickerSize` and
+`FlagNotCondition` read the talents and the subclass features. No M1-21
+record has a rank or an Art, so `RankAddsNoDice`, `RankKeepsBounds` and
+`CampOptionBound` stay M2-04's.
@@ -2770,0 +2807,15 @@
+**(M1-21a, SRD check 2026-12-29)** Checked before the records of the
+level-2 talents and of Practised Hand were committed. Source: the text
+copy of 2026-12-24 of the same PDF.
+
+| Project | SRD 5.2.1 (paraphrased) | Verdict |
+|---|---|---|
+| **Drive Through** (VG 7.6; `talent.vanguard.drive_through`) | Nearest: Monk, Open Hand Technique, p. 52: a Flurry of Blows hit may also push up to 15 feet on a failed Strength save, or knock Prone on a failed Dexterity save. Barbarian, Brutal Strike with Forceful Blow, p. 29: a hit that gave up Advantage also pushes 15 feet. Rogue, Cunning Strike with Trip, p. 63: a Sneak Attack that gives up a die may knock Prone. Shove, p. 190 | **Not in the SRD.** The same family: a hit that also pushes or trips. The trigger, the contest, the limit of once a round and the extra square are the project's. It builds on the Shove, which `CREDITS.md` names |
+| **Pivot** (VG 7.6; `talent.vanguard.pivot`) | Nearest: the Push mastery, p. 90, and Fighter, Tactical Master, p. 48: Push, Sap or Slow in place of a weapon's own mastery. Pulls on a hit are monsters': balor, p. 261; merrow, p. 308; shambling mound, p. 323. The spell Telekinesis, p. 167, moves a creature in any direction | **Not in the SRD.** No class feature, feat or mastery pulls or shifts the target of a hit, and nothing shifts a target around the attacker. The text copy was searched for pull, drag, slide, swap, reposition, "toward", "closer to" and "moves the target". It changes Press, the project's own |
+| **Grim Resolve** (VG 7.6; `talent.vanguard.grim_resolve`) | Nearest: Monk, Self-Restoration, p. 52: at the end of each of your turns, end Charmed, Frightened or Poisoned on yourself. Lesser Restoration, p. 144: a touch ends Blinded, Deafened, Paralyzed or Poisoned. Second Wind, p. 48, restores Hit Points only | **Not in the SRD.** It adds to Patch Up, which `CREDITS.md` names |
+| **Practised Hand** (VG 8.1; `feature.vanguard.practised_hand`) | Nearest: Fighter, Weapon Mastery, p. 48, and the mastery properties, p. 90: they cost nothing to use and have no stronger form to pay for | **Not in the SRD.** It fires an Empower line, the project's own, and builds on the masteries, which `CREDITS.md` names |
+
+The names Drive Through, Pivot, Grim Resolve, Practised Hand and
+Weaponmaster do not occur in the text copy. Nothing new to credit:
+`CREDITS.md` does not change.
+
```

- [ ] **Step 2: The one-line edits.** Each old text occurs once.

- `docs/roadmap/README.md`: replace
  ```text
  talent and subclass picks, `sharesToppleCount` and the `perTargetRoundCount` record: M1-21;
  ```
  with
  ```text
  the talent and subclass records and `sharesToppleCount` on Topple: M1-21a (built); the picks: M1-21b; no `perTargetRoundCount` record (M1-21a);
  ```
- `docs/roadmap/README.md`: replace
  ```text
  | `perTargetRoundCount` as a record: M1-21; the rank validators
  ```
  with
  ```text
  | `perTargetRoundCount` as a record: not built, the counts stay engine state (M1-21a); the rank validators
  ```
- `docs/roadmap/README.md`: replace
  ```text
  (d) on-hit: M1-21; (d) focus
  ```
  with
  ```text
  (d) on-hit: M1-21a (built); (d) focus
  ```
- `docs/roadmap/README.md`: replace
  ```text
  - To M1-21: the on-hit half of `KitVerbPerSet`, with a Done-when box;
  ```
  with
  ```text
  - To M1-21 (built in M1-21a): the on-hit half of `KitVerbPerSet`, with a Done-when box;
  ```
- `docs/roadmap/README.md`: replace
  ```text
  the talent and subclass records and `TurnAllowanceNoDamage`: M1-21;
  ```
  with
  ```text
  the talent and subclass records and `TurnAllowanceNoDamage`: M1-21a (built);
  ```
- `docs/roadmap/README.md`: replace
  ```text
  - To M1-21: the talent and subclass records that `HewCeiling`
  ```
  with
  ```text
  - To M1-21 (built in M1-21a): the talent and subclass records that `HewCeiling`
  ```
- `docs/roadmap/README.md`: replace
  ```text
  Talents and the subclass are read from M1-21.
  ```
  with
  ```text
  Talents and the subclass are read since M1-21a.
  ```
- `docs/roadmap/README.md`: replace
  ```text
  **Next step to start:** [M1-21](m1-vertical-slice.md#m1-21-experience-and-levels-23), experience and levels 2 and 3, once M1-20f is merged.
  ```
  with
  ```text
  **Next step to start:** M1-21b, the picks and Grim Resolve, of [M1-21](m1-vertical-slice.md#m1-21-experience-and-levels-23), once M1-21a is merged.
  ```
- `docs/superpowers/specs/2026-11-23-starting-kits-design.md`: replace
  ```text
  "On-hit where a class feature reads it" is M1-21's, with Practised Hand's record.
  ```
  with
  ```text
  "On-hit where a class feature reads it" is built in M1-21a: where the class, or a talent or subclass its ladder offers, applies an Empower line at no Technique (Practised Hand), each set needs a verb that acts on a hit and has a payable line. A kit is given before a pick is made, so an offered pick counts.
  ```
- `content/README.md`: replace
  ```text
  fallbackDamageTypes, hewUseCap? {byLevel}}`; every key
  ```
  with
  ```text
  fallbackDamageTypes, hewUseCap? {byLevel}, level1MechanicIds}`; every key
  ```
- `content/README.md`: replace
  ```text
  The ladder's talents and subclass (ids starting `talent.` and `subclass.`) are not records until M1-21, so only their strings are checked.
  ```
  with
  ```text
  Each talent and subclass of the ladder is a record of `classes/talents.json` or `classes/subclasses.json` (M1-21a). `level1MechanicIds` (not empty) holds short ids of what makes the class itself at level 1; only `content.CL122.SubclassCopiesBaseLean` reads them.
  ```
- `content/README.md`: replace
  ```text
  , a feature without its line `<id>.text`, or a subclass option without its line `<id>.preview`;
  ```
  with
  ```text
  , or a feature without its line `<id>.text`;
  ```
- `content/README.md`: replace
  ```text
  a class, feature or ladder option without its string `<id>.name`
  ```
  with
  ```text
  a class or feature without its string `<id>.name`
  ```
- `content/README.md`: replace
  ```text
  and 0 for any other (M1-19b) |
  ```
  with
  ```text
  and 0 for any other (M1-19b). `pool.drive_through` and `pool.practised_hand` (M1-21a) are the first turn allowances; no class lists them, since each belongs to a pick |
  ```
- `content/README.md`: replace
  ```text
  previewHint?, conditionsUsed?, effectKinds?,
  ```
  with
  ```text
  previewHint?, conditionsUsed?, sharesToppleCount?, effectKinds?,
  ```
- `content/README.md`: replace
  ```text
  `conditionsUsed` is not resolved at load (rule 2 of W 21.1 checks it).
  ```
  with
  ```text
  `conditionsUsed` is not resolved at load (rule 2 of W 21.1 checks it). `sharesToppleCount` (M1-21a; only beside `conditionsUsed`) says that the verb's save is of the one count a target has each round (VG 6.4 rule 6): `verb.topple` alone has it.
  ```
- `docs/effects-vocabulary.md`: replace
  ```text
  Kit records (M1-19c) add none. |
  ```
  with
  ```text
  Kit records (M1-19c) add none. The talent and subclass records (M1-21a) name kinds of the same list, which gains `condition.end`, `cost.free.empower`, `forcedMovement.pull`, `forcedMovement.shift`, `shove.free` and `stand.free`; no rule in play reads any of the six until M1-21b to M1-21e act them. The kit's rules (`Kits.Problems`) and the checks that look for the Empower lines read `cost.free.empower`, `content.VG132.HewCeiling` reads `forcedMovement.pull`, and the talent loader ties `condition.end` to `ends`. |
  ```
- `docs/roadmap/README.md`: replace
  ```text
     `sharesToppleCount` (M1-21).
  ```
  with
  ```text
     `sharesToppleCount` (M1-21). [M1-21a: the mark is built; no record of the count is]
  ```
- `docs/roadmap/README.md`: replace
  ```text
  no record yet; M1-21 ships the first.
  ```
  with
  ```text
  no record yet; M1-21 ships the first. [built in M1-21a]
  ```
- `docs/roadmap/README.md`: replace
  ```text
  Only their strings exist and are checked.
  ```
  with
  ```text
  Only their strings exist and are checked.
      [records since M1-21a]
  ```
- `docs/roadmap/README.md`: replace
  ```text
  - To M1-21: the talent and subclass records; the turn allowances; the `perTargetRoundCount` record kind.
  ```
  with
  ```text
  - To M1-21: the talent and subclass records; the turn allowances; the `perTargetRoundCount` record kind. [M1-21a: built,
    but for the last, which has no reader]
  ```
- `docs/roadmap/README.md`: replace
  ```text
  M1-21, when the ladder's records arrive.
  ```
  with
  ```text
  M1-21, when the ladder's records arrive.
    [built in M1-21a]
  ```
- `docs/roadmap/README.md`: replace
  ```text
    list of the class layer's kinds: M1-21.
  ```
  with
  ```text
    list of the class layer's kinds: M1-21. [built in M1-21a]
  ```
- `docs/roadmap/README.md`: replace
  ```text
  the subclass record and its choice: M1-21; two more
  ```
  with
  ```text
  the subclass record: M1-21a (built); its choice: M1-21b, M1-21f; two more
  ```
- `docs/roadmap/README.md`: replace
  ```text
  talent and subclass records: M1-21; the class fields
  ```
  with
  ```text
  talent and subclass records: M1-21a (built); the class fields
  ```
- `docs/roadmap/README.md`: replace
  ```text
  the first `turnAllowance` records: M1-21;
  ```
  with
  ```text
  the first `turnAllowance` records: M1-21a (built);
  ```
- `docs/roadmap/README.md`: replace
  ```text
  not what paid for it (M1-21, with Practised Hand).
  ```
  with
  ```text
  not what paid for it (M1-21e, with Practised Hand).
  ```

- [ ] **Step 3: The two new rows of `content/README.md`,** before the row of `classes/tuning.json`:

```markdown
| `classes/subclasses.json` | `{"subclasses": [...]}`: the subclass records (CL 7.4, 12.1; VG 8.1; M1-21a), one `SubclassDefinition` per subclass, ids starting `subclass.`: `{id, wave, mechanicIds, features}`, every key required. A feature is written as a class's (`classes/classes.json`), with these differences: its level is 3; it has no `tags`; its `pool` is any record of `classes/pools.json`; it may act `onHit` without an ability. Refused at `$.subclasses[i].<key>`: no mechanic id or a repeated one; no feature; what a class's feature refuses; a feature id that a class or an earlier subclass has; a subclass without its string `<id>.name` or its line `<id>.preview`. The record names no class: a class's ladder offers it. Static checks: `content.CL122.SubclassCopiesBaseLean`, `content.CL122.SubclassAddsPool`, `content.VG132.TurnAllowanceNoDamage`, and those that read a class's features. No unit has a subclass before M1-21b |
| `classes/talents.json` | `{"talents": [...]}`: the talent records (VG 7.6, 7.13; M1-21a), one `TalentDefinition` per talent, ids starting `talent.`: `{id, wave, effectKinds, subject, trigger, modifies?, pool?, ends?}`. `modifies` is the feature or option the talent changes, and `trigger` is then that record's; without it the trigger is `onHit`, `ownTurn` or `techniquePaid`. `pool` is a `turnAllowance`. `ends` lists the conditions of which the talent ends one, in the order in which they are tried; it stands beside the kind `condition.end` and only there. Refused at `$.talents[i].<key>`: no effect kind, an unknown or repeated one, or a condition's; a subject other than `self` or `hitTarget`; a `modifies` that names no feature or option, or a feature with options (the class that offers the talent need not have it); a `named` pool; an `ends` id that repeats or names no record of `conditions/conditions.json`; a talent without its string `<id>.name` or its line `<id>.text`; any other key, `requires` and `sharesToppleCount` among them. The record names no class: a class's ladder offers it. No unit has a talent before M1-21b |
```

- [ ] **Step 4: The notes.** Insert this after the M1-20f notes and before `### AR 17.1 on the M1 data`. The text is final but for the places "(filled in by the lead…)". Correct a test number if the build moved it.

```markdown
### M1-21a notes for owners

M1-21a ([plan](../superpowers/plans/2026-12-29-m1-21a-the-records.md)). PR: (filled in by the lead). It is the first of six
PRs for M1-21.

**What was built.** The Vanguard's three level-2 talents (Drive Through, Grim Resolve, Pivot) and its level-3 subclass, the
Weaponmaster with Practised Hand, are content records, with their texts in the game's words and the checks that hold them to
the design. **Nothing changes on screen or in play:** no hero can reach level 2 before M1-21f, and no rule acts a talent
before M1-21b. Rules stay 42 and save stays 29, so saves and command logs still load. Done-when boxes 4, 6 and 7 of M1-21 are
ticked.

The texts, for a read by the owner:

| Pick | Text |
|---|---|
| Drive Through | "Once per round, when Press or Empower pushes a target you hit, you may also Shove it if your Shove can reach it. If the Shove succeeds, the push goes 1 square farther or, on your own turn, the target falls Prone instead." |
| Grim Resolve | "Patch Up also ends one of Dazed, Frightened or Bleeding on you, and you stand up from Prone at no movement cost." |
| Pivot | "On your own turn, Press may instead pull the target, or shift it 1 square around you. Your weapon then does not also push it." |
| Practised Hand | "Once per round, when you hit with a verb that has an Empower line, you may apply that line without spending a Technique." |

**Told to the owner, decided by the lead under the owner's standing delegation.** The points below, the plan calls and the
carries are the lead's decisions. The owner has not ruled on them, and each can still be changed.
1. **M1-21 is six PRs:** the records (this one), Grim Resolve, Pivot, Drive Through, Practised Hand, and experience with the
   level-ups. The picks can be made in play only with the last.
2. **There is no record of a count per target and round,** which the design lists beside the turn allowances. The two counts
   that exist stay part of the engine, since nothing would read a record of one. What the design needs from it is built:
   Topple's record says that it shares the count, and the engine reads that.
3. **A subclass may add no button at all.** The design forbids one "where a trigger would do", which a check cannot judge.
4. **A kit needs an on-hit verb in each set as soon as its class offers a pick that uses one,** since the kit is given before
   the pick is made. The Vanguard's kit passes: Push on the warhammer, Cleave on the greataxe.
5. **Drive Through and Pivot pass Hew's limit as Press does:** 1.6 a use and 2 to one unit, against 2.7. Like Press, they
   would fail if more than 67.3% of pushes collided (the figure in the data is 40%). What falling Prone is worth is not
   counted (M2-04).
6. **The texts of Pivot and Drive Through say more than the design.** Pivot works on the hero's own turn only, because a
   reaction cannot ask a question before M1-25. A pull or a shift by Pivot also declines the weapon's own Push; without that,
   Pivot would do nothing with the starting warhammer. Drive Through needs a target that the Shove can reach, 1 square away.
   The rules come in M1-21c and M1-21d.

**The SRD check** that classes concepts 14 asks for was made on 2026-12-29 against the text copy of the SRD 5.2.1 PDF, before
any of these records was committed. The four mechanics, their nearest SRD entries and the pages are in Vanguard design 18.1.
None of the four is an SRD feature, and none of their names, nor Weaponmaster, occurs in the SRD. What they build on (the
Shove, Patch Up, the weapon masteries) is in `CREDITS.md` already, which does not change.

Plan calls (the plan gives the reasons):
1. The versions do not rise.
2. A talent and a subclass name no class: a class's ladder offers them.
3. A talent has the trigger of the feature or option it modifies.
4. What a talent modifies or ends must exist; the class that offers it need not have it.
5. A talent's pool is a turn allowance, and a class does not list the allowances of its picks.
6. The order of `ends` is the order in which they are tried.
7. `sharesToppleCount` is on `verb.topple`; a talent refuses it until Drive Through reads it.
8. There is no `perTargetRoundCount` record.
9. A subclass's features are read by the class's own reader, with four differences. A subclass grants no ability yet: the
   checks on what a class links do not see a subclass's options (M2-04, with a box).
10. `level1MechanicIds` is required and snake_case; `shieldwall` waits for its stance.
11. `SubclassAddsPool` fails any linked ability, and an option used as nothing of the class that spends the pool is.
12. `TurnAllowanceNoDamage` has an empty allow-list, and fails a kind that starts `damage.` or ends `.damage`.
13. The condition budget is asked of `ends`, in `ForbiddenClassGrant`.
14. `HewCeiling` measures each pick alone, and a pull collides as a push does.
15. A pick counts for the kit's on-hit verb once the class offers it.
16. `ClassNames` reads every class kind that names its records.
17. The rank validators, `CampOptionBound`, checks that each allowance is spent and that a free pick spends one, and a check of
    the menus' size are not built, and no field ships without a reader.
18. The SRD check is recorded in Vanguard design 18.1; nothing new to credit.
19. The texts of Pivot and Drive Through state three limits that the design does not (point 6 above).

Rulings made while building: (filled in by the lead; "none" if none).

Behaviour changes: none in play. New refusals at load: a ladder option that is no record; a class without
`level1MechanicIds`; what `content/README.md` lists for the two new files.

Test numbers that moved: Core.Tests 9,787 → 9,928 (by task: 9,824, 9,852, 9,855, 9,885, 9,918, 9,928, 9,928); Analyzers.Tests
308, unchanged. The fixture kit of the second class has a handaxe and a dagger in set B, where it had two daggers. Two tests
of `KitProblemTests` and one of `V21CheckTests` use a greatclub for a flail, since a flail's verb is not on a hit.
New files: `TalentRecordTests`, `SubclassRecordTests`, `PickCheckTests`. The name list did not move (2,897 entries, 344
retired).

| Id | Built in M1-21a | Left |
|---|---|---|
| VG 7.6 | the three level-2 records and their texts | the effects: M1-21b (Grim Resolve), M1-21c (Pivot), M1-21d (Drive Through); the menus of level 7 and 10, Low Cut: M2-04 |
| VG 7.9 | two turn allowances; `TurnAllowanceNoDamage` | their use: M1-21d, M1-21e; the other allowances and the allow-list: M2-04 |
| VG 8.1, CL 7.4 | the Weaponmaster's record with Practised Hand | the effect: M1-21e; verb borrow: M2-04 |
| VG 6.4 rule 6 | `sharesToppleCount` on Topple | on Drive Through: M1-21d; the other sources: M2-04 |
| VG 13.1, 13.2 | the records above; `HewCeiling`, `TechniquePickerSize` and `FlagNotCondition` over the picks | the rank validators, `CampOptionBound` and the remaining fields: M2-04 |
| CL 7.3, 12.2 | `SubclassCopiesBaseLean`, `SubclassAddsPool`; `ForbiddenClassGrant` and `ClassGatedContent` over the picks | `LeanSpread`: waits for the `leans` field (M2-04) |
| SK 9.2 (d) | the on-hit half of `KitVerbPerSet` | the focus verb and `fallbackOnly`: M2-09 |

Carries, each also in its step: M1-21b to M1-21f (in M1-21); M1-22 (a monster's own Prone and Topple's count); M1-37 (the
cards' texts); M1-25 (Pivot on a reaction attack); M2-04 (the buttons and the allowance damage that the checks then allow, a
pick measured with its option, a subclass's abilities, a talent that adds an option, `LeanSpread`, the refused fields, with a
box); M2-06 (`level1MechanicIds` of the Shade, the Opening terms).

Deferred, no step named: (filled in by the lead; "none" if none).

Deferred minors of the task reviews, by task. None changes what ships: (filled in by the lead from each task's review).

Final review: (filled in by the lead).

Next step after merge: M1-21b (the picks and Grim Resolve).
```

- [ ] **Step 5: Look for stale lines.**

```bash
grep -rnE "M1-21('s)?\b" --include=*.md --include=*.cs --include=*.json src tests content docs/effects-vocabulary.md docs/roadmap docs/superpowers/specs | grep -vE "M1-21[a-f]"
grep -rnE "are not records until M1-21|no class field names a condition|comes with .sharesToppleCount. \(M1-21\)" content docs/roadmap docs/superpowers/specs
grep -rnE "sharesToppleCount|perTargetRoundCount" docs/roadmap content/README.md
```

  Each hit of the first in the documents names the step as a whole, names something that 21b to 21f build, or is a history line that sent work to M1-21 and has its answer on the next line or in the V21 table (`m1-vertical-slice.md`: the M1-19a line on `perTargetRoundCount` and the M1-19c line on `KitVerbPerSet`; `README.md`: point 11 of the M1-19a notes, the `ClassNames` minor, point 2 of the M1-19c notes). In `src` and `tests` it finds only `CombatEnd.cs:63`, `Healing.cs:19` and `MomentumClauseTests.cs:16`; any other hit there is a comment that an earlier task missed: fix it and stage that file too. The second finds nothing. But for the first of those history lines, no hit of the third says that the field or the record is still to come, except for Drive Through (M1-21d) and the M2 sources.
- [ ] **Step 6: Run the verification set.** Expected Core.Tests: **9,928**, unchanged; no hash moves.
- [ ] **Step 7: Commit.**

```bash
git add docs/roadmap/m1-vertical-slice.md docs/roadmap/m2-full-run.md docs/roadmap/README.md docs/effects-vocabulary.md content/README.md docs/superpowers/specs/2026-11-18-vanguard-class-design.md docs/superpowers/specs/2026-11-17-classes-concepts-design.md docs/superpowers/specs/2026-11-23-starting-kits-design.md
# and, if the lead has not committed it: git add docs/superpowers/plans/2026-12-29-m1-21a-the-records.md
git status --short   # every line left is under dungeon-ttrpg/addons/godot_ai
git commit -m "M1-21a: close-out docs"
```

The lead fills in the marked places and opens the PR with the "told to the owner" list, the four texts and the SRD result. The PR refers to the issue of M1-21 and does not close it: boxes 1, 2, 3, 5, 8, 9 and 10 stay open. The user merges.
