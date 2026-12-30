# M1-21b Picks and Grim Resolve Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** a hero carries its talents and its subclass in the state, the engine reads them for what the unit can do, and Grim Resolve acts: Patch Up also ends one of Dazed, Frightened or Bleeding on the hero and stands it up from Prone at no movement cost.

**Architecture:** `UnitClass` gains `Talents` and `Subclass`, saved and digested. `Classes.Picks` is the one reader of their records and the place that refuses a pick the class does not offer; `RulesContext.HasFeatureKind` and `Classes.PoolMax` ask it. `HealRider` reads from the talents' records what they add to a heal. `Resolution.Heal` applies it, and both the resolution and the preview call that one function. `UseAbilityCommand.Cure` names the condition to end.

**Tech Stack:** C# 12 / .NET 8 (`src/Core`), xUnit (`tests/Core.Tests`). No content row and no Godot file changes.

**Base:** branch `m1-21b-grim-resolve`, HEAD `2e3d9e5` (`origin/main`). Save 29 → **30** (Task 1), rules 42 → **43** (Task 3), `GenVersion` stays 1. Core.Tests 9,971 → **10,054**; Analyzers.Tests 308, unchanged.

**Prototype:** all of it was built in a scratch clone of `2e3d9e5`, one commit a task, with the build, the two generators, the full Core.Tests suite and the analyzer tests at each. The Godot build, the AnalyzerSmoke failure and the name list were run once, on the last task. The test code and document edits below are copied from those commits by script. Every mutation in the tables was run on the full suite.

**Spec** (under `docs/superpowers/specs/` unless said otherwise):

| Short | File | Sections |
|---|---|---|
| VG | `2026-11-18-vanguard-class-design.md` | 7.2, 7.6, 7.9, 7.13, 8.1, 13.1 |
| CL | `2026-11-17-classes-concepts-design.md` | 7.3, 7.4 |
| CO | `2026-11-16-conditions-design.md` | 6.7, 18.1, 18.2, 18.4 |
| RM | `docs/roadmap/m1-vertical-slice.md` | M1-21 |

## Global Constraints

- **Analyzers DUN001-DUN012 and warnings are errors** in `src/Core`: no `float`/`double`/`decimal`, no `System.Random`, no `Dictionary` or `HashSet`, no `GetHashCode`, no signed `/`, ordinal string compares only, `checked` arithmetic, no `#pragma`. Every public member has an XML doc comment.
- **No talent, subclass or condition id in `src/Core`** for this feature: the records say it all.
- **A task that changes what a type does also corrects its XML summary and comments,** in the same commit. The steps name the ones that go stale.
- **`PatchUpTests`, `MomentumTests` and every replay test keep each expected value.** If one fails, stop and report: a hero without picks has changed.
- **Diffs** have no context lines: each hunk gives the old lines, then the new. `===` names the file. Line numbers are those of the file before the task. A hunk `-N,0` has no old lines: its text goes directly after line N. Apply the hunks of a file from the last to the first.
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

`Wrote ContentHashes.g.cs: manifest ddecc21ab51208cd9ba332f0a2f672de, display 5af657b9dd188146ec9fb7be77247aa4, genContent 364abe5305fcbf52c72a12bcc52ca201.` No task moves a hash. After the commit, run the two generators again, then `git diff --exit-code -- . ':!dungeon-ttrpg/addons/godot_ai'`: exit code 0. After Task 6 also `dotnet run --project src/Sim -- name-list`: "Wrote 2897 entries and 344 retired names to content/naming.", with no diff.

| After task | 1 | 2 | 3 | 4 | 5 | 6 |
|---|---|---|---|---|---|---|
| Core.Tests | 9,986 | 10,003 | 10,031 | 10,048 | 10,054 | 10,054 |

A **mutation check** makes one change to the code, sees tests fail, and undoes it. The counts are of failing test cases in the full suite; the named test must be among them. If your code reads differently from the quote, make the change that has the same effect and write down what you changed. A mutation that fails no test is reported, not dropped.

## Review Focus

| # | Failure | Test | Task |
|---|---|---|---|
| 1 | A hero without picks, or with a pick that does nothing yet, plays differently | `GrimResolveReplayTests.A_fight_without_Patch_Up_is_the_same_with_any_picks`, `ClassPickTests.Picks_change_no_question_that_was_asked_before`, `GrimResolveTests.Without_the_talent_nothing_is_added`; `PatchUpTests` unedited | 2, 3, 5 |
| 2 | The player names Bleeding, the heal ends it, and the use is refused or a second condition goes | `GrimResolveTests.The_named_condition_ends_and_no_other`, `Out_of_combat_a_name_is_met_after_the_ticks_damage` | 4 |
| 3 | A refused use has spent the bonus action or the pool | `GrimResolveTests.A_condition_that_cannot_be_ended_is_refused`, `A_named_condition_that_the_tick_itself_ends_refuses_the_use`, `At_full_HP_a_condition_that_the_tick_itself_ends_refuses_the_use` | 4 |
| 4 | The preview promises what the use does not do | `GrimResolveTests.Preview_equals_resolution`, `GrimResolveReplayTests.Whatever_the_hero_holds_the_rules_give_the_outcome` | 3, 5 |
| 5 | A save or a log drops a pick or the named condition, and the run goes on differently | `UnitClassStateTests.The_picks_round_trip`, `CommandLogTests.A_named_cure_round_trips_through_the_log`, `GrimResolveReplayTests.A_run_with_picks_replays_and_survives_a_save_at_every_command` | 1, 4, 5 |
| 6 | An attack that opens a fight carries a `Cure` and is let through | `GrimResolveTests.A_name_is_refused_where_no_talent_ends_a_condition` | 4 |
| 7 | A condition that only the foe holds lets the hero use Patch Up for nothing, or can be named | `GrimResolveTests.A_condition_of_the_foe_does_not_count` | 4 |

## Plan calls

Every call is **decided by the lead under the owner's standing delegation**. The owner has ruled on none of them, and each can still be changed.

1. **Save 30 and rules 43.** The saved shape changes, so the save must rise. No run that starts today can reach the changed outcome before M1-21f, and no state that rules 42 could hold plays differently. Rules rise all the same, in the task where a command first does something new on a state this build loads, which is what `RulesVersion` says it counts. It costs nothing more: save 30 already refuses every older file. The lead's PR table gives this PR 43 / 30; the sentence under it, that a PR with no reachable outcome keeps the rules version, is read as "no command does anything new on a state that loads", which held for M1-21a and does not hold here. M1-21c to M1-21e are read the same way. *Alternative:* wait for M1-21f. *If wrong:* one number and one test.
2. **What a load checks:** the form of the ids, talents in ordinal order and each once, no talent below level 2, no subclass below level 3. It does not ask for a pick that is missing, since a level-up that waits for its choice must be saved (M1-21f). *If wrong:* one refusal in `CheckClass`.
3. **What only the rules can check:** that an id names a record and that the class's ladder offers it by the unit's level, and no more talents than the ladder gives. `Classes.Picks` throws `InvalidOperationException` at the first question, as `Classes.Of` does for an unknown class. *Alternative:* a typed refusal at load, which has no rules (M2-23 decides). *If wrong:* the exception becomes another.
4. **`HasFeatureKind` stays false, and does not throw, for a class without a record,** as before; with a record it reads the picks and may throw by call 3. Its two callers ask for Momentum's kinds, which no pick names. *If wrong:* one line.
5. **The talent is found through its `modifies`:** the class feature it names, held at the unit's level, whose `ability` is the one used. `HasFeatureKind` would not do: it cannot say which ability the kind belongs to. *If wrong:* `HealRider.Of`.
6. **A talent with `condition.end` or `stand.free` that modifies no healing feature loads and does nothing.** A load refusal would break the fixtures of M1-21a and guard against no M1 record. `content/README.md` says so (M2-04). *If wrong:* one refusal.
7. **At full HP, Patch Up is allowed when the talent would act** (Q5): a condition of its list or Prone is held. In a fight such a heal gives 0, and a heal of 0 ends no Bleeding, so the talent ends it. *If wrong:* one condition in `Usable`.
8. **A named `Cure` is checked on the state before the heal** (S2): on the list and held. If the heal then ends it, the clause is met and nothing else ends. **Unnamed, it is the first of the record's `ends` (Dazed, Frightened, Bleeding) still held after the heal,** so the Bleeding that the heal ends does not use up the talent, and a hurt hero who is Bleeding and Frightened loses both. VG 7.6 gives neither the order nor this count. *If wrong:* one line in `HealRider.Apply`, or the order in the record.
9. **A bad `Cure` is `InvalidOption`,** at the place of a bad mode: after every reason of the button (`FullHealth`, `NoUsesLeft`, the denials) and before the target's. *If wrong:* the order of two checks.
10. **The free stand has no check of its own.** At speed 0 a paid stand costs the action (CO 6.7, 8, 18.4, agreed as D-18); the talent's stand costs neither movement nor that action, so a Grappled hero stands and stays Grappled. VG 7.6 says only "at no movement cost"; this is the lead's reading beside D-18, the owner is told in plain words, and can change it. What bars own movement (Stunned, Surprised) also bars the bonus action, so Patch Up is refused first. A hero at 0 HP is dead and the run has ended, so every command is `RunEnded`; Downed is M2-02's. *If wrong:* one condition.
11. **The events:** `HealApplied`, the ends the heal causes, the end the talent causes (`ConditionEndReason.Cured`, with Composed after Dazed in a fight and the frightener remembered, as after any end), `UnitStood` with `StandRoute.Free`, `AbilityResolved`. Prone then ends on dispatch, by its own trigger. *If wrong:* the order of a list.
12. **A tick checks its command again after its turn-start step.** If a condition ended there, a use that names it is refused `InvalidOption`; and an unnamed use at full HP that had only that condition to end is refused `FullHealth`. Nothing is spent. The preview, which does not run that step, says yes in both cases, so this is a known exception to the aim of S2 (a preview never says yes where the command always says no). No M1 record gives one of the three such a window. *Alternative:* go on as if unnamed, or as if the clause were met. *If wrong:* two pinned tests (M2-04).
13. **The preview's `Cures` stays what the heal ends;** `Ends` and `Stands` are new and are the talent's. Out of combat both are before the tick's own damage, as the numbers are since M1-20b. *If wrong:* the client joins two fields.
14. **No client and no policy changes.** Nothing in `dungeon-ttrpg/scripts` or `src/Sim` uses Patch Up, builds a `UnitClass` or reads a `HealPreview`; the picker is M1-25's and the price M1-23's.
15. **No frame field for `Cure`.** A use that heals rolls nothing, so it never suspends. *If wrong:* one field of `AbilityFrame` and a save bump.

---

### Task 1: The picks in the state (save 30)

**Files:**
- Modify: `src/Core/State/GameState.cs` (`UnitClass`, `CheckClass`), `src/Core/State/StateDigest.cs` (`UnitClassRecord`), `src/Core/Persistence/Snapshot.cs` (`UnitClassDto`, `CurrentVersion`), `src/Core/Classes/PoolRecord.cs` (`ClassLevels`)
- Test: `tests/Core.Tests/UnitClassStateTests.cs`, `tests/Core.Tests/PersistenceTests.cs`

**Interfaces:**
- Produces: `UnitClass(string Id, ImmutableArray<string> Stances = default, ImmutableArray<string> Talents = default, string? Subclass = null)`; `ClassLevels.FirstTalent` (`public const int`, 2).
- Consumes: `ClassFeatures.SubclassLevel` (3, exists).

- [ ] **Step 1: Write the failing tests**

```diff
=== tests/Core.Tests/PersistenceTests.cs
@@ -77 +77 @@
-    public void The_save_version_is_twenty_nine() => Assert.Equal(29, Snapshot.CurrentVersion);
+    public void The_save_version_is_thirty() => Assert.Equal(30, Snapshot.CurrentVersion);
@@ -120,0 +121 @@
+    [InlineData("{\"version\":29}", 29)]
=== tests/Core.Tests/UnitClassStateTests.cs
@@ -9 +9 @@
-/// checks of <see cref="GameState.Create"/>, which a load shares. Nothing reads the class yet.
+/// checks of <see cref="GameState.Create"/>, which a load shares. M1-21b Task 1 (save version 30): the same of its picks.
@@ -14,0 +15 @@
+    private static readonly UnitClass Picked = Vanguard with { Talents = ["talent.a", "talent.b"], Subclass = "subclass.a" };
@@ -16 +17 @@
-    private const string VanguardJson = "\"class\":{\"id\":\"class.vanguard\",\"stances\":[\"stance.bar_the_way\"]},\"empowerMarks\":[],\"momentum\":null}";
+    private const string VanguardJson = "\"class\":{\"id\":\"class.vanguard\",\"stances\":[\"stance.bar_the_way\"],\"talents\":[],\"subclass\":null},\"empowerMarks\":[],\"momentum\":null}";
@@ -27 +28,3 @@
-    private static string LoadRefuses(string from, string to)
+    private static string LoadRefuses(string from, string to) => LoadRefuses(Classed(Vanguard), from, to);
+
+    private static string LoadRefuses(Unit unit, string from, string to)
@@ -29 +32 @@
-        string json = Snapshot.Save(State(Classed(Vanguard)));
+        string json = Snapshot.Save(State(unit));
@@ -63,0 +67,2 @@
+            new("class.a", [], ["stance.a"]), new("class.a", [], ["talent.a"]), new("class.a", [], ["talent.a", "talent.b"]),
+            new("class.a", [], [], "talent.a"), new("class.a", [], [], "subclass.a"),
@@ -65 +70 @@
-        var digests = held.Select(c => StateDigest.Of(State(Classed(c)))).ToArray();
+        var digests = held.Select(c => StateDigest.Of(State(Classed(c, level: 3)))).ToArray();
@@ -70 +75 @@
-    public void An_uninitialised_stance_list_reads_as_empty()
+    public void An_uninitialised_stance_or_talent_list_reads_as_empty()
@@ -73 +78 @@
-        Assert.False(bare.Stances.IsDefault);
+        Assert.False(bare.Stances.IsDefault || bare.Talents.IsDefault);
@@ -74,0 +80 @@
+        Assert.False((Picked with { Talents = default }).Talents.IsDefault);
@@ -77 +83 @@
-        Assert.Contains("\"class\":{\"id\":\"class.vanguard\",\"stances\":[]},\"empowerMarks\":[],\"momentum\":null}", json, StringComparison.Ordinal);
+        Assert.Contains("\"class\":{\"id\":\"class.vanguard\",\"stances\":[],\"talents\":[],\"subclass\":null},\"empowerMarks\":[],\"momentum\":null}", json, StringComparison.Ordinal);
@@ -84,0 +91,4 @@
+    [InlineData(",\"talents\":[]", "")]
+    [InlineData("\"talents\":[]", "\"talents\":null")]
+    [InlineData("\"talents\":[]", "\"talents\":[null]")]
+    [InlineData(",\"subclass\":null", "")]
@@ -117,0 +128,43 @@
+    [Fact]
+    public void The_picks_round_trip()
+    {
+        var s = State(Classed(Picked, level: 3));
+        string json = Snapshot.Save(s);
+        Assert.Contains(
+            "\"stances\":[\"stance.bar_the_way\"],\"talents\":[\"talent.a\",\"talent.b\"],\"subclass\":\"subclass.a\"},", json, StringComparison.Ordinal);
+
+        var loaded = Snapshot.Load(json);
+        var held = loaded.FindUnit(P1)!.Class!;
+        Assert.Equal("talent.a,talent.b subclass.a", $"{string.Join(',', held.Talents)} {held.Subclass}");
+        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
+        Assert.Equal(json, Snapshot.Save(loaded));
+    }
+
+    [Theory]
+    [InlineData("[\"talent.a\",\"talent.b\"]", "[\"talent.b\",\"talent.a\"]", "unit 1 must list its talents in ordinal order, each once ('talent.b' then 'talent.a').")]
+    [InlineData("[\"talent.a\",\"talent.b\"]", "[\"talent.a\",\"talent.a\"]", "unit 1 must list its talents in ordinal order, each once ('talent.a' then 'talent.a').")]
+    [InlineData("\"talent.b\"", "\"Talent B\"", "unit 1 has talent 'Talent B', which is not a content id ([a-z0-9_.:-]).")]
+    [InlineData("\"subclass.a\"", "\"Subclass A\"", "unit 1 has subclass 'Subclass A', which is not a content id ([a-z0-9_.:-]).")]
+    [InlineData("\"subclass.a\"", "\"\"", "unit 1 has subclass '', which is not a content id ([a-z0-9_.:-]).")]
+    [InlineData("\"level\":3", "\"level\":2", "unit 1 has a subclass at level 2; it is chosen at level 3.")]
+    [InlineData("\"level\":3", "\"level\":1", "unit 1 has a talent at level 1; the first is chosen at level 2.")]
+    public void A_pick_that_no_unit_could_hold_is_refused(string from, string to, string text) =>
+        Assert.Contains(text, LoadRefuses(Classed(Picked, level: 3), from, to), StringComparison.Ordinal);
+
+    /// <summary>A pick may come at its level and not before, a unit may lack the picks of its level, and Create refuses as a load does.</summary>
+    [Fact]
+    public void The_first_talent_is_of_level_2_and_a_subclass_of_level_3()
+    {
+        UnitClass talent = Vanguard with { Talents = ["talent.a"] }, subclass = Vanguard with { Subclass = "subclass.a" };
+        Assert.Contains("has a talent at level 1", CreateRefuses(Classed(talent, level: 1)), StringComparison.Ordinal);
+        Assert.Contains("has a subclass at level 1", CreateRefuses(Classed(subclass, level: 1)), StringComparison.Ordinal);
+        Assert.Contains("has a subclass at level 2", CreateRefuses(Classed(subclass, level: 2)), StringComparison.Ordinal);
+        Assert.NotNull(State(Classed(talent, level: 2)));
+        Assert.NotNull(State(Classed(subclass, level: 3)));
+    }
+
+    [Fact]
+    public void Every_neighbour_of_a_list_is_compared() =>
+        Assert.Contains(
+            "('talent.c' then 'talent.b')", CreateRefuses(Classed(Vanguard with { Talents = ["talent.a", "talent.c", "talent.b"] }, level: 3)), StringComparison.Ordinal);
+
@@ -150 +203 @@
-    public void A_class_id_that_names_no_record_still_loads()
+    public void A_class_or_pick_id_that_names_no_record_still_loads()
@@ -152,2 +205,3 @@
-        string json = Snapshot.Save(State(Classed(new UnitClass("class.nobody", ["stance.nothing"]))));
-        Assert.Equal("class.nobody", Snapshot.Load(json).FindUnit(P1)!.Class!.Id);
+        string json = Snapshot.Save(State(Classed(new UnitClass("class.nobody", ["stance.nothing"], ["talent.nothing"], "subclass.nothing"), level: 3)));
+        var held = Snapshot.Load(json).FindUnit(P1)!.Class!;
+        Assert.Equal(("class.nobody", "talent.nothing", "subclass.nothing"), (held.Id, Assert.Single(held.Talents), held.Subclass));
```

- [ ] **Step 2: Run them.** `dotnet build Dungeon.sln` fails: `UnitClass` has no `Talents`.

- [ ] **Step 3: The state.** `Talents` is held as `Stances` is: a backing field, and an uninitialised array reads as empty. In `CheckClass`, move the stance loop to `CheckIds(ImmutableArray<string> ids, string what, string who, string units)` and call it with `"stance"` and `"talent"`; the texts stay `{who}has {what} '…', which is not a content id ([a-z0-9_.:-]).` and `{who}must list its {what}s in ordinal order, each once ('a' then 'b').` Then the subclass id: `{who}has subclass '…', which is not a content id ([a-z0-9_.:-]).` Last in `CheckClass`, after the check of the built levels:

```csharp
        if (!held.Talents.IsEmpty && st.Level < ClassLevels.FirstTalent)
        {
            throw new ArgumentException(
                $"{who}has a talent at level {st.Level}; the first is chosen at level {ClassLevels.FirstTalent}.", units);
        }

        if (held.Subclass is not null && st.Level < ClassFeatures.SubclassLevel)
        {
            throw new ArgumentException(
                $"{who}has a subclass at level {st.Level}; it is chosen at level {ClassFeatures.SubclassLevel}.", units);
        }
```

The summaries of `UnitClass` and the comment on `CheckClass` say: the picks are of the unit's level-ups (M1-21b; CL 7.3); a unit may lack a pick of its level; that an id names a record, and that the class offers it, needs the rules.

- [ ] **Step 4: Digest and save.** `UnitClassRecord` becomes `BeginRecord(4)`: field 2 the list of `Talents` written as the stances are, field 3 `OptionalString` of `Subclass`. `UnitClassDto` gains `talents` (`string[]?`, order 2) and `subclass` (`string?`, order 3), both `JsonRequired`; `From` and `ToClass` carry them, `ToClass` with `PersistenceJson.Need(Talents, "unit class talents")`. `subclass` is written as `null` when there is none. `CurrentVersion` is 30, and its version list begins: "Version 30 (M1-21b): a unit's `class` carries `talents` and `subclass`, null or an id."

- [ ] **Step 5: Mutations**

| Break | Test that fails | Failing |
|---|---|---|
| the digest writes `Stances` in the place of `Talents` | `UnitClassStateTests.The_class_id_and_each_stance_reach_the_digest` | 1 |
| the digest writes no subclass | `UnitClassStateTests.The_class_id_and_each_stance_reach_the_digest` | 1 |
| `UnitClassDto.From` drops the subclass | `UnitClassStateTests.The_picks_round_trip` | 5 |
| no `CheckIds` of the talents | `UnitClassStateTests.A_pick_that_no_unit_could_hold_is_refused` | 4 |
| `CheckIds` lets an id repeat (`> 0`) | `UnitClassStateTests.A_pick_that_no_unit_could_hold_is_refused` | 2 |
| the subclass id is refused only if empty | `UnitClassStateTests.A_pick_that_no_unit_could_hold_is_refused` | 1 |
| a talent at level 1 (`st.Level < 1`) | `UnitClassStateTests.The_first_talent_is_of_level_2_and_a_subclass_of_level_3` | 2 |
| a subclass at level 2 (`< ClassLevels.FirstTalent`) | `UnitClassStateTests.The_first_talent_is_of_level_2_and_a_subclass_of_level_3` | 2 |
| the `init` of `Talents` keeps an uninitialised array | `UnitClassStateTests.An_uninitialised_stance_or_talent_list_reads_as_empty` | 1 |
| `subclass` not `JsonRequired` | `UnitClassStateTests.A_save_without_a_class_member_is_a_format_error` | 1 |
| `CheckIds` compares only the first pair (`k == 1`) | `UnitClassStateTests.Every_neighbour_of_a_list_is_compared` | 1 |

One change is equivalent and fails nothing: `talents` without `JsonRequired`, since `Need` refuses the null too.

- [ ] **Step 6: Run the verification set.** Expected Core.Tests: **9,986**.

- [ ] **Step 7: Commit**

```bash
git add src/Core/State/GameState.cs src/Core/State/StateDigest.cs src/Core/Persistence/Snapshot.cs src/Core/Classes/PoolRecord.cs tests/Core.Tests/UnitClassStateTests.cs tests/Core.Tests/PersistenceTests.cs
git commit -m "M1-21b: a unit's class carries its talents and its subclass (save 30)"
```

---

### Task 2: What the picks give

**Files:**
- Modify: `src/Core/Classes/Classes.cs`, `src/Core/Effects/RulesContext.cs` (`HasFeatureKind`), `src/Core/State/GameState.cs` (the summary of `UnitClass` names `Classes.Picks`)
- Create: `tests/Core.Tests/ClassPickTests.cs`
- Test: `tests/Core.Tests/ClassFixtures.cs`, `tests/Core.Tests/PoolRecordTests.cs` (one summary)

**Interfaces:**
- Consumes: `UnitClass.Talents`, `UnitClass.Subclass`; `RulesContext.FindTalent`, `FindSubclass`; `ClassDefinition.Ladder` (`LadderRow.Level`, `.Choice`, `.Options`); `LadderChoice.Talent`, `.Subclass`.
- Produces: `public sealed record ClassPicks(ImmutableArray<TalentDefinition> Talents, SubclassDefinition? Subclass)` with `static ClassPicks None` and `IEnumerable<ClassFeature> FeaturesBy(int level)`; `public static ClassPicks Classes.Picks(RulesContext rules, Unit unit)`; in the tests `ClassFixtures.Levelled(int id, int x, int y, int level, string? talent = null, string? subclass = null)`.

- [ ] **Step 1: Write the failing tests**

```diff
=== tests/Core.Tests/ClassFixtures.cs
@@ -41,0 +42,11 @@
+    /// <summary>
+    /// <see cref="Created"/> raised to <paramref name="level"/> with these picks, at full HP (21, 31 and 41): the hero that the
+    /// level-ups of M1-21f give. No play reaches it before.
+    /// </summary>
+    public static Unit Levelled(int id, int x, int y, int level, string? talent = null, string? subclass = null)
+    {
+        var made = Created(id, x, y);
+        var raised = HitPoints.RaiseLevel(Rules, GameState.Create(Field, [made], FieldSeed), made.Id, level).FindUnit(made.Id)!;
+        return raised with { Class = raised.Class! with { Talents = talent is null ? [] : [talent], Subclass = subclass } };
+    }
+
=== tests/Core.Tests/PoolRecordTests.cs
@@ -171 +171,4 @@
-    /// <summary>VG 7.9: each per-round pick has its own, of 1, and the class does not hold it, so no unit has a use yet (M1-21d, M1-21e).</summary>
+    /// <summary>
+    /// VG 7.9: each per-round pick has its own, of 1. The class does not hold it, so a Vanguard without the pick has none; with
+    /// it, see <see cref="ClassPickTests"/> (M1-21b).
+    /// </summary>
```

`tests/Core.Tests/ClassPickTests.cs`, new:

```csharp
using Dungeon.Core.ClassModel;
using Dungeon.Core.Combat;
using Dungeon.Core.Effects;
using Dungeon.Core.Stats;
using Xunit;
using static Dungeon.Core.Tests.ClassRecordKit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-21b Task 2: what a unit's talents and subclass give it (CL 7.3; VG 7.6, 7.9, 8.1): the effect kinds
/// (<see cref="RulesContext.HasFeatureKind"/>) and the pools (<see cref="Classes.PoolMax"/>), read from the records.
/// </summary>
public class ClassPickTests
{
    private const string Drive = "talent.vanguard.drive_through";
    private const string Grim = "talent.vanguard.grim_resolve";
    private const string Pivot = "talent.vanguard.pivot";
    private const string Master = "subclass.vanguard.weaponmaster";
    private const string DrivePool = "pool.drive_through";
    private const string HandPool = "pool.practised_hand";

    private static readonly UnitId H = new(1);
    private static readonly RulesContext R = ClassFixtures.Rules;

    private static Unit Hero(int level, string? talent = null, string? subclass = null) => ClassFixtures.Levelled(1, 1, 1, level, talent, subclass);

    private static long Max(RulesContext rules, Unit unit, string pool) =>
        Pools.Max(rules, GameState.Create(ClassFixtures.Field, [unit], ClassFixtures.FieldSeed), H, pool);

    [Theory]
    [InlineData(1, 21)]
    [InlineData(2, 31)]
    [InlineData(3, 41)]
    public void A_levelled_hero_is_the_created_one_at_full_HP(int level, int hp)
    {
        var s = GameState.Create(ClassFixtures.Field, [Hero(level)], ClassFixtures.FieldSeed);
        Assert.Equal((level, hp, hp), (s.Units[0].Stats.Level, s.Units[0].Hp, HitPoints.Max(R, s, H)));
    }

    [Fact]
    public void A_hero_has_the_kinds_of_its_picks_and_no_others()
    {
        string[] picked = [.. ClassEffectKinds.Allowed.Where(k => !R.HasFeatureKind(Hero(3), k) && R.HasFeatureKind(Hero(3, Grim, Master), k))];
        Assert.Equal(["condition.end", "cost.free.empower", "stand.free"], picked);
        Assert.True(R.HasFeatureKind(Hero(2, Pivot), "forcedMovement.pull"));
        Assert.False(R.HasFeatureKind(Hero(2, Pivot), "condition.end"));
    }

    /// <summary>The carry of M1-21a: a turn allowance is held through the pick, and by nobody else.</summary>
    [Fact]
    public void A_pick_brings_its_turn_allowance()
    {
        Assert.Equal((1, 0), (Max(R, Hero(2, Drive), DrivePool), Max(R, Hero(2, Drive), HandPool)));
        Assert.Equal((0, 1), (Max(R, Hero(3, Grim, Master), DrivePool), Max(R, Hero(3, Grim, Master), HandPool)));
        Assert.Equal((0, 0), (Max(R, Hero(3), DrivePool), Max(R, Hero(3), HandPool)));
        Assert.Equal((1, 1, 2), (Max(R, Hero(3, Drive, Master), "pool.second_wind"), Max(R, Hero(3, Drive, Master), "pool.surge"), Max(R, Hero(3, Drive, Master), "pool.techniques")));
    }

    /// <summary>
    /// A subclass's feature waits for its level. No loaded record has one above level 3, the highest level built, so this one is
    /// made by hand.
    /// </summary>
    [Fact]
    public void A_subclass_feature_waits_for_its_level()
    {
        var record = R.FindSubclass(Master)!;
        var first = Assert.Single(record.Features);
        var picks = new ClassPicks([], record with { Features = [first, first with { Id = "feature.a", Level = 6 }] });
        Assert.Equal([first.Id], picks.FeaturesBy(5).Select(f => f.Id));
        Assert.Equal([first.Id, "feature.a"], picks.FeaturesBy(6).Select(f => f.Id));
    }

    /// <summary>
    /// Every caller of <see cref="RulesContext.HasFeatureKind"/> asks for a kind of Momentum. No pick names one, so a hero with
    /// picks answers as one without, at each level; and with none the answer is the class's alone.
    /// </summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Picks_change_no_question_that_was_asked_before(int level)
    {
        string? talent = level > 1 ? Grim : null, subclass = level > 2 ? Master : null;
        Assert.All(
            new[] { ClassEffectKinds.MomentumFree, ClassEffectKinds.MomentumLoad },
            k => Assert.Equal((true, true), (R.HasFeatureKind(Hero(level), k), R.HasFeatureKind(Hero(level, talent, subclass), k))));
        var record = R.FindClass(ClassFixtures.VanguardId)!;
        Assert.All(ClassEffectKinds.Allowed, k => Assert.Equal(record.Features.Any(f => f.EffectKinds.Contains(k)), R.HasFeatureKind(Hero(level), k)));
    }

    /// <summary>A load has no rules, so these states load, and the first question about the picks fails, naming the pick.</summary>
    [Theory]
    [InlineData(ClassFixtures.VanguardId, 2, "talent.nothing", null, "Unit 1 has talent \"talent.nothing\", which \"class.vanguard\" does not offer by level 2.")]
    [InlineData(ClassFixtures.VanguardId, 3, null, "subclass.nothing", "Unit 1 has subclass \"subclass.nothing\", which \"class.vanguard\" does not offer by level 3.")]
    [InlineData(ClassFixtures.VanguardId, 3, Master, null, "Unit 1 has talent \"subclass.vanguard.weaponmaster\", which \"class.vanguard\" does not offer by level 3.")]
    [InlineData(ClassFixtures.OtherId, 2, Grim, null, "Unit 1 has talent \"talent.vanguard.grim_resolve\", which \"class.other\" does not offer by level 2.")]
    [InlineData(ClassFixtures.VanguardId, 3, Drive + "," + Grim, null, "Unit 1 has 2 talents; \"class.vanguard\" gives 1 by level 3.")]
    [InlineData("class.nobody", 2, Grim, null, "Unit 1 has class \"class.nobody\", which names no class record.")]
    public void A_pick_the_class_does_not_offer_fails_at_the_first_question(string held, int level, string? talents, string? subclass, string text)
    {
        var rules = RulesContext.Create(ItemFixtures.RepositoryWith(ClassFixtures.OtherClass()));
        var unit = Hero(level) with { Class = new UnitClass(held, [], [.. talents?.Split(',') ?? []], subclass) };
        var s = Snapshot.Load(Snapshot.Save(GameState.Create(ClassFixtures.Field, [unit], ClassFixtures.FieldSeed)));

        Assert.Equal(text, Assert.Throws<InvalidOperationException>(() => Classes.Picks(rules, s.Units[0])).Message);
        Assert.Equal(text, Assert.Throws<InvalidOperationException>(() => Pools.Max(rules, s, H, DrivePool)).Message);
    }

    /// <summary>The class's ladder says when: neither pick is offered a level early, though each names a record. No state holds such a unit.</summary>
    [Fact]
    public void A_pick_is_not_offered_before_its_row()
    {
        Assert.Contains("by level 1.", Assert.Throws<InvalidOperationException>(() => Classes.Picks(R, Hero(1, Grim))).Message, StringComparison.Ordinal);
        Assert.Contains("by level 2.", Assert.Throws<InvalidOperationException>(() => Classes.Picks(R, Hero(2, null, Master))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_unit_without_picks_has_none()
    {
        Assert.Same(ClassPicks.None, Classes.Picks(R, Fixtures.U(1, 0, 0)));
        Assert.Same(ClassPicks.None, Classes.Picks(R, Hero(3)));
        // A class with no record: no kind, and no exception, as before the picks.
        Assert.False(R.HasFeatureKind(Hero(2) with { Class = new UnitClass("class.nobody") }, ClassEffectKinds.MomentumFree));
        var picks = Classes.Picks(R, Hero(3, Drive, Master));
        Assert.Equal((Drive, Master), (Assert.Single(picks.Talents).Id, picks.Subclass!.Id));
    }
}
```

- [ ] **Step 2: Run them.** The build fails: there is no `ClassPicks`.

- [ ] **Step 3: `Classes.Picks`.** `Classes.Of` runs first, so a class with no record throws, with picks or without. Then `ClassPicks.None` (that instance) for a unit without a class or without picks. Otherwise it reads the ladder rows of a level up to the unit's. In this order, each failure an `InvalidOperationException` built with the invariant culture:
  1. each talent, in order, must be an option of a `LadderChoice.Talent` row among them: `Unit 1 has talent "x", which "class.y" does not offer by level 2.`;
  2. no more talents than there are such rows: `Unit 1 has 2 talents; "class.y" gives 1 by level 3.`;
  3. the subclass must be an option of a `LadderChoice.Subclass` row among them: `Unit 1 has subclass "x", which "class.y" does not offer by level 3.`

  The loader has resolved each option of a ladder, so `FindTalent(id)!` is safe after the check. `FeaturesBy(level)` gives the subclass's features of a level up to `level`, or none.

- [ ] **Step 4: The two readers.** `PoolMax` is `pool.MaxAt(level)` if the class lists the pool, or a talent's `Pool` or the `Pool` of a feature of `FeaturesBy(level)` is its id; else 0. `HasFeatureKind` returns false for no class or a class with no record, before it asks for the picks; then it is true if a class feature of a level up to the unit's, a feature of `FeaturesBy(level)`, or a talent names the kind. Correct both summaries.

- [ ] **Step 5: Mutations**

| Break | Test that fails | Failing |
|---|---|---|
| `HasFeatureKind` reads no talent | `ClassPickTests.A_hero_has_the_kinds_of_its_picks_and_no_others` | 1 |
| `HasFeatureKind` reads no subclass feature | `ClassPickTests.A_hero_has_the_kinds_of_its_picks_and_no_others` | 1 |
| `HasFeatureKind` reads class features of every level | `MomentumSetTests.Only_a_class_with_the_feature_has_it` | 1 |
| `PoolMax` reads no talent | `ClassPickTests.A_pick_brings_its_turn_allowance` | 1 |
| `PoolMax` reads no subclass feature | `ClassPickTests.A_pick_brings_its_turn_allowance` | 1 |
| `FeaturesBy` ignores the level | `ClassPickTests.A_subclass_feature_waits_for_its_level` | 1 |
| `Picks` reads rows of every level | `ClassPickTests.A_pick_is_not_offered_before_its_row` | 1 |
| `Picks` ignores a row's choice | `ClassPickTests.A_pick_the_class_does_not_offer_fails_at_the_first_question` | 1 |
| `Picks` does not check a talent | `ClassPickTests.A_pick_the_class_does_not_offer_fails_at_the_first_question` | 3 |
| `Picks` does not check the subclass | `ClassPickTests.A_pick_the_class_does_not_offer_fails_at_the_first_question` | 2 |
| one talent too many is let through | `ClassPickTests.A_pick_the_class_does_not_offer_fails_at_the_first_question` | 1 |
| `HasFeatureKind` throws for a class with no record (`Classes.Of`) | `ClassPickTests.A_unit_without_picks_has_none` | 1 |

One change is equivalent and fails nothing: either caller of `FeaturesBy(level)` asking for every level, since a subclass feature starts at level 3, the highest built.

- [ ] **Step 6: Run the verification set.** Expected Core.Tests: **10,003**. `PoolRecordTests.The_turn_allowances_of_the_picks_hold_one_and_no_Vanguard_has_a_use_yet` keeps its assertions: its Vanguards have no picks.

- [ ] **Step 7: Commit**

```bash
git add src/Core/Classes/Classes.cs src/Core/Effects/RulesContext.cs src/Core/State/GameState.cs tests/Core.Tests/ClassFixtures.cs tests/Core.Tests/ClassPickTests.cs tests/Core.Tests/PoolRecordTests.cs
git commit -m "M1-21b: the engine reads a unit's picks for its effect kinds and its pools"
```

---

### Task 3: Grim Resolve acts (rules 43)

**Files:**
- Create: `src/Core/Abilities/HealRider.cs`, `tests/Core.Tests/GrimResolveTests.cs`
- Modify: `src/Core/Abilities/AbilityUse.cs` (`Usable`), `src/Core/Abilities/Resolution.cs` (`Heal`, `ResolveTarget`), `src/Core/Abilities/Preview.cs` (`HealPreview`, `HealOf`), `src/Core/Classes/ClassEffectKinds.cs`, `src/Core/Run/Versions.cs`; comments alone in `src/Core/Abilities/AbilityDefinition.cs` (`HealSpec`), `src/Core/Engine/Engine.cs` (`CommandError.FullHealth`) and `src/Core/Engine/Events.cs` (`UnitStood`, `StandRoute.Free`)
- Test: `tests/Core.Tests/RunConfigTests.cs`

**Interfaces:**
- Consumes: `Classes.Picks(rules, unit).Talents`, `Classes.Of`; `Conditions.Held`, `Conditions.End`, `Conditions.HoldsProne`; `ClassFixtures.Levelled`.
- Produces: `internal sealed record HealRider(ImmutableArray<string> Ends, bool Stands)` with `static HealRider Of(RulesContext rules, Unit unit, string abilityId)`, `bool Acts(GameState s, UnitId unit)` and `Apply` (below); `ClassEffectKinds.StandFree` (`"stand.free"`); `Resolution.Heal(rules, s, user, AbilityDefinition ability, HealSpec heal)` returning `(AbilityHeal Result, GameState Next)`, with `internal sealed record AbilityHeal(HealResult Heal, string? Ended, bool Stood, ImmutableArray<GameEvent> Events)`; `HealPreview` with two more fields at its end, `string? Ends, bool Stands`.

- [ ] **Step 1: Write the failing tests**

```diff
=== tests/Core.Tests/RunConfigTests.cs
@@ -195 +195 @@
-    public void Gen_version_is_one_and_rules_version_is_forty_two()
+    public void Gen_version_is_one_and_rules_version_is_forty_three()
@@ -199,2 +199,2 @@
-        // M1-20f: a paid Press or Empower gives Momentum.
-        Assert.Equal(42, RulesVersion.Current);
+        // M1-21b: Grim Resolve acts on Patch Up.
+        Assert.Equal(43, RulesVersion.Current);
```

`tests/Core.Tests/GrimResolveTests.cs`, new:

```csharp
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
/// M1-21b: Grim Resolve (VG 7.6), a talent on Patch Up. After the heal it ends one of Dazed, Frightened or Bleeding, in that
/// order, and stands the hero from Prone at no movement. Unit 1 is the level-2 Vanguard with it (31 HP, Recovery 10) at (1,1);
/// unit 2 a tough foe on its east side. <see cref="PatchUpTests"/> holds the same ability without the talent.
/// </summary>
public class GrimResolveTests
{
    private const string PatchUp = "ability.vanguard.patch_up";
    private const string Pool = "pool.second_wind";
    private const string Grim = "talent.vanguard.grim_resolve";

    private static readonly UnitId H = new(1);
    private static readonly UnitId F = new(2);
    private static readonly RulesContext R = ClassFixtures.Rules;

    private static UseAbilityCommand Use => new(H, PatchUp, new SelfTarget());

    private static GameState Calm(int hp, string? talent = Grim) =>
        GameState.Create(
            ClassFixtures.Field, [ClassFixtures.Levelled(1, 1, 1, 2, talent) with { Hp = hp }, ToughFoe(2, 2, 1)], ClassFixtures.FieldSeed, hero: H);

    // The hero, on its turn in a fight, holding the named conditions of the catalogue from the foe; Bleeding at 2.
    private static GameState Scene(int hp, string held, string? talent = Grim) => With(InFight(Calm(hp, talent), H, F), held);

    private static GameState With(GameState s, string held)
    {
        foreach (string id in held.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            int? value = id == "bleeding" ? 2 : null;
            s = Conditions.Insert(R, s, "cond." + id, H, new EffectSource(F), new ConditionInsert(Value: value)).Next;
        }

        return s;
    }

    private static StepResult Ok(GameState s, RulesContext? rules = null, UseAbilityCommand? command = null)
    {
        var r = Engine.Apply(s, command ?? Use, rules ?? R);
        Assert.True(r.Ok, r.Error.ToString());
        return r;
    }

    private static string Held(GameState s) =>
        string.Join(' ', s.Effects.Where(e => e.Holder == H).Select(e => e.EffectId.Replace("cond.", "", StringComparison.Ordinal)).Order(StringComparer.Ordinal));

    private static string Ended(StepResult r) =>
        string.Join(' ', r.Events.OfType<ConditionEnded>().Select(e => $"{e.ConditionId.Replace("cond.", "", StringComparison.Ordinal)}:{e.Reason}"));

    /// <summary>The whole order: the heal and its own cure, then one condition, then the stand; Prone ends as it does after an Escape.</summary>
    [Fact]
    public void It_heals_then_ends_one_condition_then_stands()
    {
        var s = Scene(5, "bleeding frightened dazed prone");

        var r = Ok(s);

        var types = Types(r).ToList();
        int heal = types.IndexOf(typeof(HealApplied)), stood = types.IndexOf(typeof(UnitStood));
        Assert.Equal([typeof(AbilityUsed), typeof(AbilityCostPaid), typeof(TargetsLocked), typeof(HealApplied)], types[..4]);
        Assert.Equal([typeof(ConditionEnded), typeof(ConditionEnded)], types[(heal + 1)..(heal + 3)]);
        Assert.True(stood > heal + 2 && types.IndexOf(typeof(AbilityResolved)) == stood + 1);
        Assert.Equal("bleeding:Cured dazed:Cured prone:Triggered", Ended(r));
        Assert.Equal(new UnitStood(H, StandRoute.Free), r.Events.OfType<UnitStood>().Single());
        Assert.Equal(new HealApplied(H, HealSource.Ability, 10, 10, 0, 15), r.Events.OfType<HealApplied>().Single());
        // An end of Dazed in a fight brings Composed (CO 18.2), here as elsewhere.
        Assert.Equal("composed frightened", Held(r.State));
        Assert.Equal(new TurnBudget(0, 0, true, false, false, false), r.State.FindUnit(H)!.Budget);
        Assert.Equal(0, Pools.Current(R, r.State, H, Pool));
        Assert.Equal(s.Rng, r.State.Rng);
    }

    /// <summary>One condition, the first of the record's order still held after the heal, whatever order they came in.</summary>
    [Theory]
    [InlineData("", "")]
    [InlineData("dazed", "dazed:Cured")]
    [InlineData("frightened", "frightened:Cured")]
    [InlineData("bleeding", "bleeding:Cured")]
    [InlineData("bleeding frightened", "bleeding:Cured frightened:Cured")]
    [InlineData("frightened dazed", "dazed:Cured")]
    [InlineData("prone", "prone:Triggered")]
    [InlineData("grappled", "")]
    public void The_first_condition_still_held_ends(string held, string ended)
    {
        var r = Ok(Scene(5, held));

        Assert.Equal(ended, Ended(r));
        Assert.Equal(held.Contains("prone", StringComparison.Ordinal) ? 1 : 0, r.Events.OfType<UnitStood>().Count());
    }

    /// <summary>A hero of the same level without the talent has Patch Up as it was, another talent held or none.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("talent.vanguard.pivot")]
    public void Without_the_talent_nothing_is_added(string? talent)
    {
        var shown = AbilityUse.Preview(R, Scene(5, "dazed prone", talent), H, PatchUp, new SelfTarget()).Heal!;
        Assert.Equal((null, false), (shown.Ends, shown.Stands));
        Assert.Equal("bleeding:Cured", Ended(Ok(Scene(5, "bleeding frightened dazed prone", talent))));
        AssertRefused(R, Scene(31, "dazed prone", talent), Use, CommandError.FullHealth);
    }

    /// <summary>
    /// Decided by the lead under the owner's standing delegation (Q5): at full HP the use is refused unless the talent would act.
    /// It then costs what it always does and heals nothing, so the heal itself ends no Bleeding: the talent may.
    /// </summary>
    [Theory]
    [InlineData("", false)]
    [InlineData("grappled", false)]
    [InlineData("dazed", true)]
    [InlineData("frightened", true)]
    [InlineData("bleeding", true)]
    [InlineData("prone", true)]
    public void At_full_HP_it_is_used_only_where_the_talent_acts(string held, bool acts)
    {
        var s = Scene(31, held);
        Assert.Equal(acts ? CommandError.None : CommandError.FullHealth, AbilityUse.CheckUsable(R, s, H, PatchUp));
        if (!acts)
        {
            AssertRefused(R, s, Use, CommandError.FullHealth);
            return;
        }

        var r = Ok(s);
        Assert.Equal(new HealApplied(H, HealSource.Ability, 10, 0, 10, 31), r.Events.OfType<HealApplied>().Single());
        Assert.Equal((true, 0), (r.State.FindUnit(H)!.Budget.BonusUsed, Pools.Current(R, r.State, H, Pool)));
        Assert.DoesNotContain(held, Held(r.State).Split(' '));
    }

    /// <summary>The stand gives no reaction, uses no movement, and needs none: a grappled hero (speed 0) stands and stays held.</summary>
    [Fact]
    public void It_stands_at_speed_0_and_provokes_nothing()
    {
        // The foe can react: it does to a step out of its reach.
        static GameState Watched(string held)
        {
            var scene = Scene(5, held);
            var foe = scene.FindUnit(F)!;
            return scene with { Units = scene.Units.SetItem(scene.Units.IndexOf(foe), foe with { Abilities = ["react.opportunity"] }) };
        }

        var step = Engine.Apply(Watched(""), new MoveCommand(H, Direction.W), R);
        Assert.True(step.State.Pending is not null || step.Events.OfType<ReactionTaken>().Any());

        var s = Watched("prone grappled");
        Assert.Equal(0, Dungeon.Core.Effects.Effects.Number(R, s, H, "speed"));

        var r = Ok(s);

        Assert.Null(r.State.Pending);
        Assert.Empty(r.Events.OfType<ReactionTaken>());
        Assert.Equal("grappled", Held(r.State));
        Assert.Equal(0, r.State.FindUnit(H)!.Budget.MovementUsed);
    }

    /// <summary>What an end brings comes with it: the frightener is remembered, and the end of Dazed gives back the action beside the bonus.</summary>
    [Fact]
    public void An_ended_condition_takes_its_riders_with_it()
    {
        Assert.Equal(F, Assert.Single(Ok(Scene(5, "frightened")).State.FindUnit(H)!.FrightenedBy));

        var s = Scene(5, "dazed");
        var dodge = new UseAbilityCommand(H, "act.dodge", new SelfTarget());
        // Dazed is the action or the bonus action, not both (CO 18.2).
        AssertRefused(R, Ok(s, command: dodge).State, Use, CommandError.BonusActionDenied);
        Assert.Equal("composed dodging", Held(Ok(Ok(s).State, command: dodge).State));
    }

    /// <summary>A hero that may take no bonus action has no Patch Up, so the talent never ends Stunned, nor acts under it.</summary>
    [Fact]
    public void An_incapacitated_hero_cannot_use_it()
    {
        AssertRefused(R, Scene(5, "stunned dazed prone"), Use, CommandError.BonusActionDenied);
        AssertRefused(R, Scene(31, "stunned prone"), Use, CommandError.BonusActionDenied);
    }

    /// <summary>In a fight the preview is the resolution's own result, field by field, and changes nothing.</summary>
    [Theory]
    [InlineData(5, "bleeding frightened dazed prone", "bleeding", "cond.dazed", true)]
    [InlineData(5, "bleeding prone", "bleeding", null, true)]
    [InlineData(31, "bleeding frightened", "", "cond.frightened", false)]
    [InlineData(31, "bleeding", "", "cond.bleeding", false)]
    [InlineData(5, "", "", null, false)]
    public void Preview_equals_resolution(int hp, string held, string cures, string? ends, bool stands)
    {
        var s = Scene(hp, held);
        string digest = StateDigest.Of(s).ToString()!;

        var shown = AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget()).Heal!;
        var r = Ok(s);

        Assert.Equal((cures, ends, stands), (string.Join(' ', shown.Cures).Replace("cond.", "", StringComparison.Ordinal), shown.Ends, shown.Stands));
        var heal = r.Events.OfType<HealApplied>().Single();
        Assert.Equal((heal.Amount, heal.Healed, heal.Overheal, heal.HpAfter), (shown.Amount, shown.Healed, shown.Overheal, shown.HpAfter));
        string[] cured = [.. r.Events.OfType<ConditionEnded>().Where(e => e.Reason == ConditionEndReason.Cured).Select(e => e.ConditionId)];
        Assert.Equal(cured, ends is null ? [.. shown.Cures] : [.. shown.Cures, ends]);
        Assert.Equal(stands, r.Events.OfType<UnitStood>().Any());
        Assert.Equal(digest, StateDigest.Of(s).ToString());
    }

    /// <summary>
    /// Out of combat the use is a tick, whose own damage comes first: at full HP Bleeding hurts, the heal then ends it, and the
    /// talent ends Dazed. No Composed comes outside a fight. The preview is of the state before that damage, as a potion's is.
    /// </summary>
    [Fact]
    public void Out_of_combat_the_ticks_own_damage_comes_first()
    {
        var s = With(Calm(31), "bleeding dazed");

        var r = Ok(s);

        Assert.Equal(new HealApplied(H, HealSource.Ability, 10, 2, 8, 31), r.Events.OfType<HealApplied>().Single());
        Assert.Equal("bleeding:Cured dazed:Cured", Ended(r));
        Assert.Equal(("", s.Tick + 1), (Held(r.State), r.State.Tick));
        Assert.Equal(0, AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget()).Heal!.Healed);
        AssertRefused(R, Calm(31), Use, CommandError.FullHealth);

        var shown = AbilityUse.Preview(R, With(Calm(31), "bleeding"), H, PatchUp, new SelfTarget()).Heal!;
        Assert.Equal((Catalogue.Bleeding, false, 0), (shown.Ends, shown.Stands, shown.Cures.Length));
    }

    /// <summary>The record decides, not the code: its list and order, its kinds, and the feature it modifies.</summary>
    [Fact]
    public void The_talents_record_says_what_is_added()
    {
        RulesContext Edited(string from, string to) =>
            RulesContext.Create(ItemFixtures.RepositoryWith(ClassRecordKit.Swap("classes/talents.json", from, to)));
        var s = Scene(5, "frightened dazed prone");

        const string Ends = "[\"cond.dazed\", \"cond.frightened\", \"cond.bleeding\"]";
        Assert.Equal("frightened:Cured prone:Triggered", Ended(Ok(s, Edited(Ends, "[\"cond.frightened\", \"cond.dazed\"]"))));
        Assert.Equal("dazed:Cured", Ended(Ok(s, Edited("\"condition.end\", \"stand.free\"", "\"condition.end\""))));
        // A list that names Prone cures it, and leaves nothing to stand from.
        var cured = Ok(Scene(5, "prone"), Edited(Ends, "[\"cond.prone\"]"));
        Assert.Equal(("prone:Cured", 0), (Ended(cured), cured.Events.OfType<UnitStood>().Count()));
        Assert.Equal("", Ended(Ok(s, Edited(
            "\"trigger\": \"bonusAction\",\n   \"modifies\": \"feature.vanguard.patch_up\"", "\"trigger\": \"ownTurn\",\n   \"modifies\": \"feature.vanguard.onslaught\""))));
    }

    /// <summary>It is on Patch Up alone: another heal of the hero ends and stands nothing.</summary>
    [Fact]
    public void Another_heal_has_none_of_it()
    {
        var rules = RulesContext.Create(ItemFixtures.Repository(), abilities: [R.Ability(PatchUp) with { Id = "test.heal" }]);
        var s = Scene(5, "dazed prone");
        var hero = s.FindUnit(H)!;
        s = s with { Units = s.Units.SetItem(s.Units.IndexOf(hero), hero with { Abilities = [.. hero.Abilities, "test.heal"] }) };

        Assert.Equal("", Ended(Ok(s, rules, new UseAbilityCommand(H, "test.heal", new SelfTarget()))));
    }
}
```

- [ ] **Step 2: Run them.** The build fails: `HealPreview` has no `Ends`.

- [ ] **Step 3: `HealRider`** (the file's namespace is `Dungeon.Core.AbilityModel`, with `using CoreConditions = Dungeon.Core.Conditions.Conditions;` inside it; give each member a summary):

```csharp
internal sealed record HealRider(ImmutableArray<string> Ends, bool Stands)
{
    private static readonly HealRider None = new([], false);

    internal static HealRider Of(RulesContext rules, Unit unit, string abilityId)
    {
        var talents = Classes.Picks(rules, unit).Talents;
        if (talents.IsEmpty)
        {
            return None;
        }

        var used = Classes.Of(rules, unit)!.Features
            .Where(f => f.Level <= unit.Stats.Level && string.Equals(f.Ability, abilityId, StringComparison.Ordinal))
            .Select(f => f.Id).ToImmutableArray();
        var on = talents.Where(t => t.Modifies is { } id && used.Contains(id, StringComparer.Ordinal)).ToImmutableArray();
        return new([.. on.SelectMany(t => t.Ends)], on.Any(t => t.EffectKinds.Contains(ClassEffectKinds.StandFree, StringComparer.Ordinal)));
    }

    internal bool Acts(GameState s, UnitId unit) =>
        Ends.Any(id => CoreConditions.Held(s, id, unit) is not null) || (Stands && CoreConditions.HoldsProne(s, unit));

    internal (string? Ended, bool Stood, ImmutableArray<GameEvent> Events, GameState Next) Apply(RulesContext rules, GameState s, UnitId unit)
    {
        var events = ImmutableArray.CreateBuilder<GameEvent>();
        string? ended = Ends.FirstOrDefault(id => CoreConditions.Held(s, id, unit) is not null);
        if (ended is not null)
        {
            (var more, s) = CoreConditions.End(rules, s, CoreConditions.Held(s, ended, unit)!.Seq, ConditionEndReason.Cured);
            events.AddRange(more);
        }

        bool stood = Stands && CoreConditions.HoldsProne(s, unit);
        if (stood)
        {
            events.Add(new UnitStood(unit, StandRoute.Free));
        }

        return (ended, stood, events.ToImmutable(), s);
    }
}
```

- [ ] **Step 4: Use it.** In `Usable`, the last line refuses with `FullHealth` only if also `!HealRider.Of(rules, unit, abilityId).Acts(s, user)`. `Resolution.Heal` runs `Healing.Gain` as before, then `Apply` on the state that left; `AbilityHeal.Heal` is the gain's own result and `Events` its events followed by the rider's. `ResolveTarget` passes the ability. `HealOf` takes the ability too, builds the old fields from `AbilityHeal.Heal` and sets `Ends` and `Stands` from `Ended` and `Stood`. Use `ClassEffectKinds.StandFree` in `Allowed` in place of the literal.

- [ ] **Step 5: Rules 43.** `RulesVersion.Current` is 43. Its summary names version 43 before version 42: "Version 43 (M1-21b): a unit may hold talents and a subclass, and the engine reads what they give; no hero of a new run has one before M1-21f. With Grim Resolve, Patch Up also ends one of Dazed, Frightened or Bleeding and stands its user from Prone free, and may be used at full HP when it would do either." Correct the summaries of `CheckUsable` (`FullHealth`: not when a talent on the heal would act), `HealPreview` (the new fields; out of combat at full HP it may show under `Ends` a Bleeding that the heal ends once the tick has hurt the user; the talent then ends nothing more), `HealSpec` ("and is refused at full HP, unless a talent on the heal would act (M1-20b plan calls 9 and 12; M1-21b)"), `HealRider.Apply` (the stand uses no movement and no action, at speed 0 too), `Resolution.Heal` and `Use`, `CommandError.FullHealth`, `UnitStood` and `StandRoute.Free` (also a talent on a heal).

- [ ] **Step 6: Mutations**

| Break | Test that fails | Failing |
|---|---|---|
| `Usable` as before: full HP always refused | `GrimResolveTests.At_full_HP_it_is_used_only_where_the_talent_acts` | 7 |
| the talent alone lets a hero at full HP use it | `GrimResolveTests.At_full_HP_it_is_used_only_where_the_talent_acts` | 3 |
| `Acts` ignores Prone | `GrimResolveTests.At_full_HP_it_is_used_only_where_the_talent_acts` | 1 |
| no stand | `GrimResolveTests.It_stands_at_speed_0_and_provokes_nothing` | 7 |
| a stand without Prone | `GrimResolveTests.The_first_condition_still_held_ends` | 12 |
| `Stands` whatever the kinds say | `GrimResolveTests.The_talents_record_says_what_is_added` | 1 |
| `StandRoute.Movement` | `GrimResolveTests.It_heals_then_ends_one_condition_then_stands` | 1 |
| `Of` ignores which feature is modified | `GrimResolveTests.Another_heal_has_none_of_it` | 2 |
| `Apply` gets the state before the heal | `GrimResolveTests.It_heals_then_ends_one_condition_then_stands` | 11 |
| the rider's events before the heal's | `GrimResolveTests.It_heals_then_ends_one_condition_then_stands` | 4 |
| the end's reason is `Triggered` | `GrimResolveTests.The_first_condition_still_held_ends` | 10 |
| the preview's `Ends` is always null | `GrimResolveTests.Preview_equals_resolution` | 4 |
| the preview's `Stands` is always false | `GrimResolveTests.Preview_equals_resolution` | 2 |
| the last of `Ends` that is held, not the first | `GrimResolveTests.The_first_condition_still_held_ends` | 5 |
| the preview's `Stands` is whether the user is Prone | `GrimResolveTests.Without_the_talent_nothing_is_added` | 2 |
| the preview's `Ends` is null out of combat | `GrimResolveTests.Out_of_combat_the_ticks_own_damage_comes_first` | 1 |
| whether it stands is asked before the condition ends | `GrimResolveTests.The_talents_record_says_what_is_added` | 1 |

- [ ] **Step 7: Run the verification set.** Expected Core.Tests: **10,031**. `PatchUpTests` passes unedited.

- [ ] **Step 8: Commit**

```bash
git add src/Core/Abilities/HealRider.cs src/Core/Abilities/AbilityUse.cs src/Core/Abilities/AbilityDefinition.cs src/Core/Abilities/Resolution.cs src/Core/Abilities/Preview.cs src/Core/Classes/ClassEffectKinds.cs src/Core/Run/Versions.cs src/Core/Engine/Engine.cs src/Core/Engine/Events.cs tests/Core.Tests/GrimResolveTests.cs tests/Core.Tests/RunConfigTests.cs
git commit -m "M1-21b: Grim Resolve acts on Patch Up (rules 43)"
```

---

### Task 4: The named condition

**Files:**
- Modify: `src/Core/Engine/Commands.cs` (`UseAbilityCommand`), `src/Core/Engine/Engine.cs`, `src/Core/Abilities/{HealRider,AbilityUse,Resolution,Preview}.cs`, `src/Core/Persistence/CommandLog.cs`, `src/Core/Persistence/Snapshot.cs` (the text of version 30: "; the log gains `cure`.")
- Test: `tests/Core.Tests/GrimResolveTests.cs`, `CommandLogTests.cs`, `CommandCoverageTests.cs`

**Interfaces:**
- Consumes: `HealRider`, `Resolution.Heal` of Task 3.
- Produces: `UseAbilityCommand(…, bool DeclineVerb = false, string? Cure = null)`; a last parameter `string? cure = null` on `AbilityUse.CheckTarget`, `AbilityUse.Targetable`, `AbilityUse.Preview` and `Resolution.Use`; a last parameter `string? cure` on `Resolution.Heal`, `HealOf` and `HealRider.Apply`; `bool HealRider.Allows(GameState s, UnitId unit, string cure)`.

- [ ] **Step 1: Write the failing tests**

```diff
=== tests/Core.Tests/CommandCoverageTests.cs
@@ -25 +25 @@
-        new UseAbilityCommand(Hero, "test.guard", new SelfTarget(), AttackMode.Throw, DeclineVerb: true),
+        new UseAbilityCommand(Hero, "test.guard", new SelfTarget(), AttackMode.Throw, DeclineVerb: true, Cure: "cond.dazed"),
=== tests/Core.Tests/CommandLogTests.cs
@@ -150,0 +151 @@
+        Assert.DoesNotContain("cure", json);
@@ -153,0 +155 @@
+        Assert.Null(back.Cure);
@@ -208,0 +211,18 @@
+
+        // The condition a heal is to end (M1-21b) belongs to a use alone too.
+        ex = Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(Log(open + ",\"cure\":\"cond.dazed\"}")));
+        Assert.Contains("carries a cure", ex.Message);
+    }
+
+    // --- The condition a talent on a heal is to end (M1-21b Task 4) ---
+
+    [Fact]
+    public void A_named_cure_round_trips_through_the_log()
+    {
+        string json = new CommandLog(7, [new UseAbilityCommand(Hero, "a.x", new SelfTarget(), Cure: "cond.dazed")]).Save();
+
+        Assert.Contains("{\"type\":\"useAbility\",\"unit\":1,\"ability\":\"a.x\",\"self\":true,\"cure\":\"cond.dazed\"}", json);
+        var loaded = CommandLog.Load(json);
+        Assert.Equal("cond.dazed", Assert.IsType<UseAbilityCommand>(Assert.Single(loaded.Commands)).Cure);
+        Assert.Equal(json, loaded.Save());
+        Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(json.Replace("\"cond.dazed\"", "1", StringComparison.Ordinal)));
=== tests/Core.Tests/GrimResolveTests.cs
@@ -5,0 +6 @@
+using Dungeon.Core.Items;
@@ -263,0 +265,111 @@
+
+    // --- The named condition (Task 4) ---
+
+    private static UseAbilityCommand Naming(string condition) => Use with { Cure = "cond." + condition };
+
+    /// <summary>
+    /// The named condition ends in place of the first, and no other. Decided by the lead under the owner's standing delegation
+    /// (S2): it is checked before the heal, so where the heal itself ends the named Bleeding, the talent ends nothing more. At
+    /// full HP in a fight nothing is gained, so the heal ends no Bleeding and the talent does.
+    /// </summary>
+    [Theory]
+    [InlineData(5, "frightened", "frightened dazed", "frightened:Cured")]
+    [InlineData(5, "dazed", "frightened dazed", "dazed:Cured")]
+    [InlineData(5, "frightened", "bleeding frightened dazed prone", "bleeding:Cured frightened:Cured prone:Triggered")]
+    [InlineData(5, "bleeding", "bleeding frightened dazed prone", "bleeding:Cured prone:Triggered")]
+    [InlineData(31, "bleeding", "bleeding frightened dazed", "bleeding:Cured")]
+    public void The_named_condition_ends_and_no_other(int hp, string named, string held, string ended)
+    {
+        var s = Scene(hp, held);
+
+        var shown = AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget(), cure: "cond." + named).Heal!;
+        var r = Ok(s, command: Naming(named));
+
+        Assert.Equal(ended, Ended(r));
+        string[] cured = [.. r.Events.OfType<ConditionEnded>().Where(e => e.Reason == ConditionEndReason.Cured).Select(e => e.ConditionId)];
+        Assert.Equal(cured, shown.Ends is null ? [.. shown.Cures] : [.. shown.Cures, shown.Ends]);
+    }
+
+    /// <summary>A name that cannot be honoured is refused before anything is paid, in the check, the command and the preview alike.</summary>
+    [Theory]
+    [InlineData("frightened", "dazed")] // on the list, not held
+    [InlineData("prone", "dazed prone")] // held, not on the list: the stand needs no name
+    [InlineData("grappled", "dazed grappled")]
+    [InlineData("", "dazed")]
+    public void A_condition_that_cannot_be_ended_is_refused(string named, string held)
+    {
+        var s = Scene(5, held);
+
+        AssertRefused(R, s, Naming(named), CommandError.InvalidOption);
+        Assert.Equal(CommandError.InvalidOption, AbilityUse.CheckTarget(R, s, H, PatchUp, new SelfTarget(), cure: "cond." + named));
+        Assert.Equal(CommandError.InvalidOption, AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget(), cure: "cond." + named).Error);
+    }
+
+    /// <summary>Only the heal the talent is on takes a name: not Patch Up without it, another ability, or an attack that opens a fight.</summary>
+    [Fact]
+    public void A_name_is_refused_where_no_talent_ends_a_condition()
+    {
+        AssertRefused(R, Scene(5, "dazed", "talent.vanguard.pivot"), Naming("dazed"), CommandError.InvalidOption);
+        AssertRefused(R, Scene(5, "dazed", null), Naming("dazed"), CommandError.InvalidOption);
+        AssertRefused(R, Scene(5, "dazed"), Naming("dazed") with { AbilityId = "act.dodge" }, CommandError.InvalidOption);
+        var attack = new UseAbilityCommand(H, Attack, new UnitsTarget([F]), AttackMode.Unarmed);
+        AssertRefused(R, With(Calm(5), "dazed"), attack with { Cure = Catalogue.Dazed }, CommandError.InvalidOption);
+        Ok(With(Calm(5), "dazed"), command: attack);
+    }
+
+    /// <summary>What another unit holds is not the hero's: it neither allows the use at full HP nor can be named.</summary>
+    [Fact]
+    public void A_condition_of_the_foe_does_not_count()
+    {
+        static GameState FoeDazed(int hp) => Conditions.Insert(R, Scene(hp, ""), Catalogue.Dazed, F, new EffectSource(H), ConditionInsert.None).Next;
+
+        AssertRefused(R, FoeDazed(31), Use, CommandError.FullHealth);
+        AssertRefused(R, FoeDazed(5), Naming("dazed"), CommandError.InvalidOption);
+    }
+
+    /// <summary>The place of a bad mode: after the reasons of the action bar, before those of the target.</summary>
+    [Fact]
+    public void A_bad_name_comes_after_the_action_bar_and_before_the_target()
+    {
+        AssertRefused(R, Scene(31, ""), Naming("dazed"), CommandError.FullHealth);
+        AssertRefused(R, Pools.Spend(R, Scene(5, "dazed"), H, Pool, 1).Next, Naming("prone"), CommandError.NoUsesLeft);
+        AssertRefused(R, Scene(5, "dazed"), Naming("frightened") with { Target = new UnitsTarget([F]) }, CommandError.InvalidOption);
+    }
+
+    /// <summary>
+    /// Out of combat the tick's own damage comes before the heal, so at full HP the heal ends a named Bleeding and the talent
+    /// leaves Dazed to its duration, one turn, which the same tick counts; a named Dazed ends beside it.
+    /// </summary>
+    [Theory]
+    [InlineData("bleeding", "bleeding:Cured dazed:Expired")]
+    [InlineData("dazed", "bleeding:Cured dazed:Cured")]
+    public void Out_of_combat_a_name_is_met_after_the_ticks_damage(string named, string ended) =>
+        Assert.Equal(ended, Ended(Ok(With(Calm(31), "bleeding dazed"), command: Naming(named))));
+
+    /// <summary>
+    /// pin: a tick checks its command again after its turn-start steps. A named condition whose window has ended there refuses
+    /// the use, with nothing spent; unnamed and hurt, the use goes on. No M1 record gives such a window to one of the three.
+    /// </summary>
+    [Fact]
+    public void A_named_condition_that_the_tick_itself_ends_refuses_the_use()
+    {
+        var s = Passing(5);
+        AssertRefused(R, s, Naming("dazed"), CommandError.InvalidOption);
+        Assert.Equal("", Held(Ok(s).State));
+    }
+
+    /// <summary>
+    /// pin: likewise at full HP, unnamed: once the only condition has ended there, the talent has nothing to do. The preview does
+    /// not run that step, so it says yes.
+    /// </summary>
+    [Fact]
+    public void At_full_HP_a_condition_that_the_tick_itself_ends_refuses_the_use()
+    {
+        var s = Passing(31);
+        AssertRefused(R, s, Use, CommandError.FullHealth);
+        Assert.Equal(CommandError.None, AbilityUse.Preview(R, s, H, PatchUp, new SelfTarget()).Error);
+    }
+
+    // Out of combat, Dazed by a window that ends in the next tick's turn-start step.
+    private static GameState Passing(int hp) => Conditions.Insert(
+        R, Calm(hp), Catalogue.Dazed, H, new EffectSource(F), new ConditionInsert(Duration: [new DurationTerm.UntilSourceTurnStart()])).Next;
```

- [ ] **Step 2: Run them.** The build fails: `UseAbilityCommand` has no `Cure`.

- [ ] **Step 3: The check and the act.** `Allows` is true if `Ends` has the id and the unit holds it. In `Targetable`, directly after the refusal of a mode or opt-out:

```csharp
        // M1-21b (VG 7.6): the condition a talent on the heal is to end, held before the heal.
        if (cure is not null && (ability.Heal is null || !HealRider.Of(rules, holder, abilityId).Allows(s, user, cure)))
        {
            return CommandError.InvalidOption;
        }
```

In `Apply`, the condition that ends is the first of `Ends` that is held and, if `cure` is not null, is `cure`. So a named one that the heal has ended leaves nothing to end.

- [ ] **Step 4: Pass it on.** `Engine` passes `use.Cure` in five places: the check of `ApplyOpener`, `CheckUse`, and the three calls of `Resolution.Use` (opener, fight, tick). `Resolution.InFlight` gains a last member `string? Cure = null`, set by `Use` and read by `ResolveTarget`; its comment says that no frame saves it, because a use that heals rolls nothing and never suspends. `Preview` passes it to `Targetable` and to `HealOf`.

- [ ] **Step 5: The log.** `CommandDto` gains `cure` (`string?`, order 20, `JsonIgnore` when null). `UseDto` writes it, `UseFromDto` reads it, and `FromDto` refuses it on any other type, beside the opt-out: `Invalid save: a {type} command carries a cure.` The summaries of `UseAbilityCommand`, `CheckTarget` and `Use` say what `Cure` is, when it is `InvalidOption`, and that nothing else ends if the heal ends it first.

- [ ] **Step 6: Mutations**

| Break | Test that fails | Failing |
|---|---|---|
| `Allows` does not ask whether it is held | `GrimResolveTests.A_condition_that_cannot_be_ended_is_refused` | 4 |
| `Allows` does not ask whether it is on the list | `GrimResolveTests.A_condition_that_cannot_be_ended_is_refused` | 3 |
| `Apply` ignores the name | `GrimResolveTests.The_named_condition_ends_and_no_other` | 5 |
| `Apply` ends another if the heal ended the named one | `GrimResolveTests.The_named_condition_ends_and_no_other` | 2 |
| the name is not passed to the act in a fight | `GrimResolveTests.The_named_condition_ends_and_no_other` | 4 |
| the name is not passed to the act in a tick | `GrimResolveTests.Out_of_combat_a_name_is_met_after_the_ticks_damage` | 1 |
| `CheckUse` does not pass the name | `GrimResolveTests.A_condition_that_cannot_be_ended_is_refused` | 8 |
| the check of an opener does not pass it | `GrimResolveTests.A_name_is_refused_where_no_talent_ends_a_condition` | 1 |
| the preview acts without the name | `GrimResolveTests.The_named_condition_ends_and_no_other` | 4 |
| the preview does not check it | `GrimResolveTests.A_condition_that_cannot_be_ended_is_refused` | 4 |
| the log does not write it | `CommandLogTests.A_named_cure_round_trips_through_the_log` | 2 |
| the log does not read it | `CommandLogTests.A_named_cure_round_trips_through_the_log` | 2 |
| the log lets it stand on another command | `CommandLogTests.Verb_opt_out_on_another_command_is_refused` | 15 |
| `Acts` counts a condition that any unit holds | `GrimResolveTests.A_condition_of_the_foe_does_not_count` | 1 |
| `Allows` takes a condition that any unit holds | `GrimResolveTests.A_condition_of_the_foe_does_not_count` | 1 |
| the name is checked after the shape of the target | `GrimResolveTests.A_bad_name_comes_after_the_action_bar_and_before_the_target` | 1 |
| a tick does not refuse on its second check | `GrimResolveTests.At_full_HP_a_condition_that_the_tick_itself_ends_refuses_the_use` | 4 |

One change is equivalent and fails nothing: `ApplyOpener` not passing the name to `Resolution.Use`, since a heal of the user never opens a fight and any other opener with a name is refused before.

- [ ] **Step 7: Run the verification set.** Expected Core.Tests: **10,048**.

- [ ] **Step 8: Commit**

```bash
git add src/Core/Engine/Commands.cs src/Core/Engine/Engine.cs src/Core/Abilities/HealRider.cs src/Core/Abilities/AbilityUse.cs src/Core/Abilities/Resolution.cs src/Core/Abilities/Preview.cs src/Core/Persistence/CommandLog.cs src/Core/Persistence/Snapshot.cs tests/Core.Tests/GrimResolveTests.cs tests/Core.Tests/CommandLogTests.cs tests/Core.Tests/CommandCoverageTests.cs
git commit -m "M1-21b: a use of Patch Up may name the condition that Grim Resolve ends"
```

---

### Task 5: Whole runs

**Files:**
- Create: `tests/Core.Tests/GrimResolveReplayTests.cs`
- Modify: `tests/Core.Tests/MomentumReplayTests.cs` (`Play` becomes internal and takes a hero; no expected value moves)

**Interfaces:**
- Consumes: everything above; `HeroReplayTests.Canon`.
- Produces: nothing. This task adds no source. If a test fails, the fault is in Tasks 1 to 4: report it.

- [ ] **Step 1: Write the tests**

```diff
=== tests/Core.Tests/MomentumReplayTests.cs
@@ -33 +33 @@
-    private static GameState Start(string weapon, ulong seed)
+    private static GameState Start(string weapon, ulong seed, Unit? made = null)
@@ -36 +36 @@
-        var hero = ClassFixtures.Created(1, 1, 1) with { OffTurnOnHit = random.Next(2) == 0 ? OnHitPolicy.Always : (OnHitPolicy)random.Next(3) };
+        var hero = (made ?? ClassFixtures.Created(1, 1, 1)) with { OffTurnOnHit = random.Next(2) == 0 ? OnHitPolicy.Always : (OnHitPolicy)random.Next(3) };
@@ -46 +46 @@
-    private sealed record Played(List<Command> Commands, List<GameEvent> Events, GameState Final);
+    internal sealed record Played(List<Command> Commands, List<GameEvent> Events, GameState Final);
@@ -52 +52,2 @@
-    /// <paramref name="look"/> sees each accepted command with the state before it and its result.
+    /// <paramref name="look"/> sees each accepted command with the state before it and its result; <paramref name="hero"/> stands
+    /// in for the created one.
@@ -54 +55 @@
-    private static Played Play(string weapon, ulong seed, Action<GameState, StepResult>? look = null)
+    internal static Played Play(string weapon, ulong seed, Action<GameState, StepResult>? look = null, Unit? hero = null)
@@ -57 +58 @@
-        var (s, commands, events) = (Start(weapon, seed), new List<Command>(), new List<GameEvent>());
+        var (s, commands, events) = (Start(weapon, seed, hero), new List<Command>(), new List<GameEvent>());
```

`tests/Core.Tests/GrimResolveReplayTests.cs`, new:

```csharp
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
    /// question about what a hero's class gives it, give the same commands, events and end for a level-3 hero with any picks as for
    /// one without, the picks themselves apart.
    /// </summary>
    [Theory]
    [InlineData("talent.vanguard.drive_through")]
    [InlineData(Grim)]
    [InlineData("talent.vanguard.pivot")]
    public void A_fight_without_Patch_Up_is_the_same_with_any_picks(string talent)
    {
        int cashed = 0;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            var plain = MomentumReplayTests.Play("item.weapon.longsword", seed, hero: ClassFixtures.Levelled(1, 1, 1, 3));
            var picked = MomentumReplayTests.Play("item.weapon.longsword", seed, hero: ClassFixtures.Levelled(1, 1, 1, 3, talent, Master));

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
    /// Over 2,000 seeds: any HP, any of the conditions, in a fight and out of it, and any name or none. The outcome is the one that
    /// the rules below give, a refusal changes nothing, in a fight the preview says the same, and the state loads as it was saved.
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
            if (fight)
            {
                var shown = preview.Heal!;
                Assert.Equal((healed, chosen, prone), (shown.Healed, shown.Ends, shown.Stands));
                Assert.Equal(bled ? [Catalogue.Bleeding] : [], shown.Cures.ToArray());
                Assert.Equal(held.Except(ended).Except([Catalogue.Prone]).Order(), r.State.Effects
                    .Where(e => e.Holder == H && e.EffectId != Conditions.ComposedId).Select(e => e.EffectId).Order());
            }

            string what = $"{(fight ? "fight" : "tick")}, {(hp == 31 ? "full" : "hurt")}, {(named is null ? "first" : "named")}: {(chosen is null ? "none" : "ends")}{(bled && named == Catalogue.Bleeding ? ", the heal ended it" : "")}";
            met[what] = met.GetValueOrDefault(what) + 1;
        }

        // Coverage only: 3 results and 15 kinds of accepted use. A change to the draws or the labels may move it.
        string told = string.Join("; ", met.Select(m => $"{m.Key}: {m.Value}"));
        Assert.True(met.Count == 18 && met.Values.All(n => n >= 5), told);
    }
}
```

- [ ] **Step 2: Run them.** `dotnet test tests/Core.Tests --filter "GrimResolveReplayTests|MomentumReplayTests"`: all pass.

- [ ] **Step 3: Mutations**

| Break | Test that fails | Failing |
|---|---|---|
| another condition ends if the heal ended the named one | `GrimResolveReplayTests.Whatever_the_hero_holds_the_rules_give_the_outcome` | 3 |
| `Acts` ignores Bleeding | `GrimResolveReplayTests.Whatever_the_hero_holds_the_rules_give_the_outcome` | 4 |
| `MomentumRules.Frees` refuses a hero with a subclass | `GrimResolveReplayTests.A_fight_without_Patch_Up_is_the_same_with_any_picks` | 3 |

- [ ] **Step 4: Run the verification set.** Expected Core.Tests: **10,054**.

- [ ] **Step 5: Commit**

```bash
git add tests/Core.Tests/GrimResolveReplayTests.cs tests/Core.Tests/MomentumReplayTests.cs
git commit -m "M1-21b: a hero with picks replays, saved at every command"
```

---

### Task 6: The documents

**Files:**
- Modify: `docs/roadmap/README.md`, `docs/roadmap/m1-vertical-slice.md`, `docs/roadmap/m2-full-run.md`, `docs/superpowers/specs/2026-11-18-vanguard-class-design.md`, `docs/effects-vocabulary.md`, `content/README.md`

- [ ] **Step 1: Four table cells, by replacement.** Each old text occurs once in its file, inside a long table row.

`docs/effects-vocabulary.md`:

```diff
-no rule in play reads any of the six until M1-21b to M1-21e act them.
+since M1-21b the engine acts on two of them on a talent (Grim Resolve on Patch Up, `HealRider`: code, not an effect or a trigger; it raises `unitStood`): it reads the kind `stand.free`, and for `condition.end` the talent's `ends`; no rule in play reads the other four until M1-21c to M1-21e act them.
```

`content/README.md`:

```diff
-No unit has a talent before M1-21b
+A unit holds its talents since M1-21b (`Unit.Class`; a save is not checked against these records). `condition.end` and `stand.free` act where `modifies` is a feature whose linked ability heals; on another feature or an option they load and do nothing
```

`content/README.md`:

```diff
-No unit has a subclass before M1-21b
+A unit holds its subclass since M1-21b (`Unit.Class`; a save is not checked against these records)
```

`content/README.md`:

```diff
-and is refused at full HP (M1-20b).
+and is refused at full HP (M1-20b), unless a talent on the heal would end a condition or stand the user (M1-21b).
```

- [ ] **Step 2: Apply the rest.** The two `<!-- LEAD: … -->` marks in the notes are for the lead, the PR link and the final review: leave them. If a count in your build differs from the notes' "Test numbers", write yours.

```diff
=== docs/roadmap/README.md
@@ -4532,2 +4532,2 @@
-- To M1-21: an event that grants abilities in mid-run; the talent and subclass picks on `UnitClass`, with a save bump; the
-  class bound of `HitPoints.RaiseLevel`.
+- To M1-21: an event that grants abilities in mid-run; the talent and subclass picks on `UnitClass`, with a save bump [the
+  picks: built in M1-21b]; the class bound of `HitPoints.RaiseLevel`.
@@ -4711 +4711 @@
-| CL 7.3 | the subclass's place, level 3 only, in the ladder (M1-19a) | the subclass record: M1-21a (built); its choice: M1-21b, M1-21f; two more: M2-04 |
+| CL 7.3 | the subclass's place, level 3 only, in the ladder (M1-19a) | the subclass record: M1-21a (built), held by a unit since M1-21b; its choice: M1-21f; two more: M2-04 |
@@ -4720 +4720 @@
-| VG 13.1 | the records (M1-19a), `stanceIds` on the unit (M1-19b) | rank texts, `hewUseCap`, the Empower lines and `conditions.equiv.json`: M1-20a-1 (built); the talent and subclass records and `sharesToppleCount` on Topple: M1-21a (built); the picks: M1-21b; no `perTargetRoundCount` record (M1-21a); `rankSchedule`: M2-04; the camp re-pick: M2-20 |
+| VG 13.1 | the records (M1-19a), `stanceIds` on the unit (M1-19b) | rank texts, `hewUseCap`, the Empower lines and `conditions.equiv.json`: M1-20a-1 (built); the talent and subclass records and `sharesToppleCount` on Topple: M1-21a (built); the picks: M1-21b (built); no `perTargetRoundCount` record (M1-21a); `rankSchedule`: M2-04; the camp re-pick: M2-20 |
@@ -5246,0 +5247 @@
+   [M1-21b: with that talent it may, if it would end a condition or stand the hero]
@@ -5343 +5344 @@
-| VG 7.2 | Patch Up in play | its pool of 2: M2-04; Grim Resolve: M1-21; Stubborn Breath: M2-04 |
+| VG 7.2 | Patch Up in play | its pool of 2: M2-04; Grim Resolve: M1-21b (built); Stubborn Breath: M2-04 |
@@ -5353 +5354 @@
-- To M1-21: Grim Resolve and the refusal at full HP.
+- To M1-21: Grim Resolve and the refusal at full HP. [built in M1-21b]
@@ -5950 +5951 @@
-| VG 7.2 | Patch Up | Grim Resolve: M1-21; the pool of 2, Stubborn Breath: M2-04 |
+| VG 7.2 | Patch Up | Grim Resolve: M1-21b (built); the pool of 2, Stubborn Breath: M2-04 |
@@ -6156 +6157 @@
-| VG 7.6 | the three level-2 records and their texts | the effects: M1-21b (Grim Resolve), M1-21c (Pivot), M1-21d (Drive Through); the menus of level 7 and 10, Low Cut: M2-04 |
+| VG 7.6 | the three level-2 records and their texts | the effects: M1-21b (Grim Resolve, built), M1-21c (Pivot), M1-21d (Drive Through); the menus of level 7 and 10, Low Cut: M2-04 |
@@ -6184,0 +6186,57 @@
+### M1-21b notes for owners
+
+M1-21b ([plan](../superpowers/plans/2026-12-30-m1-21b-grim-resolve.md)). PR: <!-- LEAD: PR link -->. It is the second of six
+PRs for M1-21.
+
+**What was built.** A hero carries its talents and its subclass, the engine reads what they give, and the first talent acts:
+with Grim Resolve, Patch Up also ends one of Dazed, Frightened or Bleeding on the hero and stands it up from Prone at no
+movement cost. **Nothing changes in play yet:** no hero reaches level 2 before M1-21f, so only tests hold a pick. Rules 43,
+save 30: older saves and command logs no longer load. No Done-when box of M1-21 is ticked.
+
+**Told to the owner, decided by the lead under the owner's standing delegation.** The points below and the plan calls are the
+lead's decisions. The owner has not ruled on them, and each can still be changed.
+1. **At full HP, Patch Up is still refused unless Grim Resolve would do something.** Then it costs its use and bonus action as
+   always and, in a fight, heals nothing.
+2. **The player may choose the condition.** If they do not, it is the first still held of Dazed, Frightened, Bleeding. The
+   button for the choice comes with the combat screen (M1-25).
+3. **The heal comes first, and a heal of at least 1 HP ends Bleeding by itself.** So a hurt hero who is Bleeding and
+   Frightened loses both. One who names Bleeding, which the heal then ends, gets no second condition ended.
+4. **The hero stands even while Grappled, and stays Grappled.** Normally a Grappled hero must spend its action to stand; Grim
+   Resolve's stand is free of that too. The design says only "at no movement cost", so this is the lead's reading, and the
+   owner can change it. Nobody gets a reaction for it.
+5. **A Dazed hero can use it only before its action,** since Dazed allows the action or the bonus action. Once it has ended
+   Dazed, the action is free again. A Stunned hero cannot use it.
+
+Plan calls, in short (the plan numbers them differently and gives the reasons):
+1. Save 30 with the picks; rules 43 with Grim Resolve, though no new run reaches it before M1-21f.
+2. A load refuses a talent at level 1 and a subclass below level 3; it does not ask for a pick that is missing.
+3. Whether the class offers a pick needs the rules: `Classes.Picks` throws at the first question about it.
+4. The talent is found by the feature it modifies and that feature's ability, never by its id.
+5. A talent that ends or stands and modifies no heal loads and does nothing.
+6. The free stand has no check of its own, and at speed 0 costs no action either (point 4 above).
+7. A `Cure` that cannot be honoured is `InvalidOption`, after the button's own reasons, with nothing spent.
+8. Out of combat the preview is before the tick's own damage, as a potion's is.
+9. Out of combat, a condition that the tick's turn-start step ends refuses a use that names it, and an unnamed use at full HP
+   that had only that to end, though the preview says yes. No M1 record reaches either.
+10. The preview's `Cures` stays what the heal ends; `Ends` and `Stands` are the talent's.
+
+Behaviour changes: none for a hero without picks. `MomentumReplayTests` and `PatchUpTests` keep every expected value.
+
+Test numbers that moved: Core.Tests 9,971 → 10,054 (by task: 9,986, 10,003, 10,031, 10,048, 10,054, 10,054); Analyzers.Tests 308,
+unchanged. New files: `ClassPickTests`, `GrimResolveTests`, `GrimResolveReplayTests`. The name list did not move (2,897
+entries, 344 retired).
+
+| Id | Built in M1-21b | Left |
+|---|---|---|
+| VG 7.6 | Grim Resolve | Pivot: M1-21c; Drive Through: M1-21d; Grim Resolve II: M2-04 |
+| VG 7.9 | a turn allowance is held through its pick | its use: M1-21d, M1-21e |
+| VG 13.1, CL 7.3 | the picks in the state, the save and the digest | the choice of them: M1-21f |
+
+Carries, each also in its step: M1-21c to M1-21f (in M1-21); M1-23 (the suggestion's price); M1-25 (the choice of the
+condition); M2-02 (Downed); M2-04 (a talent of another shape, two talents on one heal, the refused name); M2-06 (Clear
+Head); M2-23 (a save with a pick the class does not offer).
+
+Final review: <!-- LEAD: outcome of the final review -->
+
+Next step after merge: M1-21c (the second question of a hit, and Pivot).
+
@@ -6337 +6395 @@
-**Next step to start:** M1-21b, the picks and Grim Resolve, of [M1-21](m1-vertical-slice.md#m1-21-experience-and-levels-23), once M1-21a is merged.
+**Next step to start:** M1-21c, the second question of a hit and Pivot, of [M1-21](m1-vertical-slice.md#m1-21-experience-and-levels-23), once M1-21b is merged.
=== docs/roadmap/m1-vertical-slice.md
@@ -2995 +2995,3 @@
-picks on `UnitClass`, and Grim Resolve (no box). **M1-21c:** the second
+picks on `UnitClass`, and Grim Resolve (no box; rules 43, save 30). [built
+in M1-21b, [plan](../superpowers/plans/2026-12-30-m1-21b-grim-resolve.md)]
+**M1-21c:** the second
@@ -3009 +3011,2 @@
-  M1-21a; the effects: M1-21d, M1-21c and M1-21b; the card: M1-21f]
+  M1-21a; the effects: M1-21d, M1-21c and M1-21b (Grim Resolve, built);
+  the card: M1-21f]
@@ -3055 +3058 @@
-    bump; [M1-21b]
+    bump; [built in M1-21b: `UnitClassStateTests`, `ClassPickTests`]
@@ -3108 +3111,2 @@
-  [M1-21b]
+  [built in M1-21b: it may, where the talent would act;
+  `GrimResolveTests.At_full_HP_it_is_used_only_where_the_talent_acts`]
@@ -3128 +3132,2 @@
-    ends a condition when the player names none;
+    ends a condition when the player names none; [built in M1-21b:
+    `ClassPickTests`, `GrimResolveTests`]
@@ -3141,0 +3147,16 @@
+- Carried from M1-21b:
+  - to M1-21c to M1-21e: a unit's picks are read through `Classes.Picks`,
+    or `RulesContext.HasFeatureKind` for a kind and `Pools` for an
+    allowance; no talent id is in the code.
+    `GrimResolveReplayTests.A_fight_without_Patch_Up_is_the_same_with_any_picks`
+    holds that no pick but Grim Resolve acts: each of these steps takes
+    its own pick out of it;
+  - to M1-21f: the level-up writes `UnitClass.Talents` (sorted by id) and
+    `Subclass`. A load refuses a talent at level 1 and a subclass below
+    level 3, so the level rises before the pick is stored; a unit that
+    lacks a pick of its level loads, and so a pending choice can be
+    saved. `Classes.Picks` throws for a pick that the ladder does not
+    offer. The tests' `ClassFixtures.Levelled` gives way to the real
+    level-up, and Grim Resolve is then first reached in play;
+  - to M1-21f: `HitPoints.RaiseLevel` heals a unit at 0 HP. No unit
+    stands at 0 HP in M1; Downed is M2-02's.
@@ -3590,0 +3612,4 @@
+- Carried from M1-21b: Patch Up with Grim Resolve is worth more than its
+  heal. `AbilityPreview.Heal` gives what the use ends (`Cures`, `Ends`)
+  and `Stands`; the party suggestion prices them, and names a `Cure`
+  where the first of the list is not the best.
@@ -3904,0 +3930,6 @@
+- Carried from M1-21b: Patch Up's button with Grim Resolve needs a way to
+  choose the condition when the hero holds two or more of Dazed,
+  Frightened and Bleeding: it sets `UseAbilityCommand.Cure`; unset, the
+  first still held of the talent's list ends. The heal line shows
+  `AbilityPreview.Heal.Ends` and `.Stands` beside `.Cures`. Out of combat
+  they are before the tick's own damage, as its numbers are.
=== docs/roadmap/m2-full-run.md
@@ -89,0 +90,3 @@
+Carried from M1-21b: a Downed unit cannot use Patch Up (Downed implies Incapacitated, which has no bonus action, CO 18.2), so Grim Resolve never stands it.
+Nothing says so yet, since no M1 unit stands at 0 HP; and `HitPoints.RaiseLevel` heals such a unit. This step tests both.
+
@@ -410,0 +414,9 @@
+Carried from M1-21b:
+- `condition.end` and `stand.free` on a talent whose `modifies` is an option, or a feature that links no healing ability,
+  load and do nothing (`HealRider` reads them on a heal alone). The first talent of another shape brings its reader.
+- Two talents on one heal (Grim Resolve II beside Grim Resolve) join their lists in the order of the talents' ids and end
+  one condition between them. `UseAbilityCommand.Cure` names one. This step says whether rank II replaces rank I.
+- A named `Cure` that the tick's own turn-start step ends refuses the use, with nothing spent. No M1 record gives Dazed,
+  Frightened or Bleeding such a window. An unnamed use at full HP whose only condition ends there is refused `FullHealth` in
+  the same way; the preview says yes in both.
+
@@ -496,0 +509,4 @@
+Carried from M1-21b: Clear Head (Shade design 7.6) needs a talent record alone, with the kinds `condition.end` and
+`stand.free`, `modifies` the Respite feature and `ends` Poisoned and Bleeding: `HealRider` reads it on any feature whose
+linked ability heals, as Respite's does.
+
@@ -950,0 +967,4 @@
+Carried from M1-21b: a load accepts talents and a subclass that the class's ladder does not offer, or more talents than it
+gives. The first question about the unit's picks then throws (`InvalidOperationException` from `Classes.Picks`, naming the
+unit and the pick). This step decides on such files with those above.
+
=== docs/superpowers/specs/2026-11-18-vanguard-class-design.md
@@ -870 +870,2 @@
-  potion is. Out of combat it is a tick.
+  potion is, unless Grim Resolve would act (7.6, M1-21b). Out of combat
+  it is a tick.
@@ -1062,2 +1063,2 @@
-trigger of what it modifies, or `onHit` and an allowance of its own. No
-unit has a talent before M1-21b, and play offers none before M1-21f. The
+trigger of what it modifies, or `onHit` and an allowance of its own. A
+unit holds its talents since M1-21b; play offers none before M1-21f. The
@@ -1069,0 +1071,12 @@
+**As built in M1-21b** (`HealRider`), Grim Resolve, in this order: Patch
+Up heals, and the heal ends Bleeding if it gives at least 1 HP; the
+talent ends one condition; the hero stands. The use may name the
+condition (`UseAbilityCommand.Cure`), which it must hold before the heal;
+if the heal itself ends that one, the talent ends no other. Unnamed, it
+is the first still held of Dazed, Frightened, Bleeding. The stand uses no
+movement and no action, at speed 0 too (a Grappled hero stands and stays
+Grappled), and provokes nothing. At full HP Patch Up is refused unless one of the three
+or Prone is held. A hero whose bonus action is denied has no Patch Up:
+Stunned, or Dazed after its action. Decided by the lead under the owner's
+standing delegation.
+
@@ -2437,0 +2451 @@
+| the picks (7.6, 8) | **As built in M1-21b:** `Unit.Class.Talents`, sorted by id, and `Unit.Class.Subclass` | Never in M1 |
```

- [ ] **Step 3: Check.** `grep -rn "before M1-21b" docs content --include=*.md | grep -v plans` gives only the M1-21a notes in `docs/roadmap/README.md`. `grep -c "LEAD:" docs/roadmap/README.md` gives 2. Every step named under "Carries" in the notes has its line in the two roadmap files.

- [ ] **Step 4: Run the verification set** and the name list. Expected Core.Tests: **10,054**.

- [ ] **Step 5: Commit**

```bash
git add docs/roadmap/README.md docs/roadmap/m1-vertical-slice.md docs/roadmap/m2-full-run.md docs/superpowers/specs/2026-11-18-vanguard-class-design.md docs/effects-vocabulary.md content/README.md docs/superpowers/plans/2026-12-30-m1-21b-grim-resolve.md
git commit -m "M1-21b: the documents"
```
