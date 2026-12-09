# M1-16b-1 Attack Groundwork Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the pure and loader half of the M1-16b weapon attack: the dice and tuning bounds, the Precision term, the attack ability by mode, the training query and the natural-attack die. There is no state, save or play change.

**Architecture:** Every change is either a load-time refusal or a pure static query beside M1-16a's `Weapons` and `MonsterWeapons`. M1-16b-2 builds the attack itself on these queries. One `RulesContext` test seam (the untrained units) is added on the existing copy-constructor pattern.

**Tech Stack:** C# 12, .NET 8, xUnit. Deterministic core: the DUN001–DUN012 analyzers apply.

**Spec:**
- The binding record is `docs/superpowers/specs/2026-12-09-m1-16b-rulings-design.md` (REC). Rulings 1–3, change rows WA-14, WA-17, WA-23, WA-53, WA-54 and WA-56, and lead's calls 4, 11 and 14 apply. Lead's call 13 (the monster-attack profile seam) is cited for context only: the seam is built in 16b-2.
- The rules are in `docs/superpowers/specs/2026-11-17-weapons-design.md` (W): 6.2 table (W:421-422), 6.5, 9.3, 10.2, 13, 15.1 and 17.10.
- The roadmap is `docs/roadmap/m1-vertical-slice.md` (RM), M1-16. The owner answers of 2026-12-09 are below.

## Owner answers that bind this plan (2026-12-09)

1. **16b ships as two PRs with one save bump.**
   - 16b-1, this plan, is pure and loader work only, with no save change.
   - 16b-2 carries all state under one save bump: `turnId`, the open Attack action, `act.attack` and the `onHit` decision.
2. **The step-7 `onHit` choice is offered on an opener,** as a pending decision. This is built in 16b-2; this plan records it as a carry.
3. **AI scoring of improvised and unarmed attacks is carried to M1-23.** 16b makes both modes legal and previewable.
4. **Settled without the owner** (critique 4): a `natural.*` attack never takes Exploit, even when its template declares Dexterity (REC:97-98, WA-14). 16b-2's Exploit gate tests `natural.*` by id, not by the roll ability.

No combat code reads anything this plan builds until 16b-2, as with 16a's queries (`Weapons.cs:12-13`). Each new query's doc comment says so.

## Global Constraints

- **No state change.**
  - `Snapshot.CurrentVersion` stays 15.
  - `RulesVersion.Current` stays 12: no rule a playing unit meets changes, because nothing in combat reads the new queries yet. This is plan call 1.
  - `StateDigest` and the save format are untouched.
- **No content change.**
  - `ContentHashes.g.cs` must not change. Running `dotnet run --project src/Sim -- content-hashes` and then `git diff --exit-code` must exit 0.
  - The same holds for `-- stream-handles`.
- **Goldens.** Combat goldens and every pinned digest are unchanged.
- **Analyzers.**
  - No floats, `Random` or clocks.
  - No `Dictionary` or `HashSet` enumeration.
  - Sorts need `[TotalComparer]`.
  - Signed `/` and `%` go through `IntMath`.
  - Arithmetic is `checked`.
- **Refusals.** A `ContentLoadException` names the file and the JSON path of the offending value, in the existing message style.
- **Commits.** Every commit message ends with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Verification commands:**
  - `dotnet test Dungeon.sln`;
  - `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` (0 warnings);
  - `dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj`, which must report `error DUN001`.

## Plan-level calls

1. **No rules version bump.**
   - These queries have no combat reader until 16b-2, which bumps the rules version with the save version.
   - The new load refusals reject no shipped record.
2. **The family improvised dice list also refuses more than one group** (WA-53 names only the item `dice`). Every family has one group, and no design gives several groups a meaning (lead's call 4).
3. **`PrecisionAt(level)` returns 0 when `PrecisionEnabled` is false.**
   - The level is still checked first: it throws outside 0..12, as `ExploitDiceAt` does.
   - This lets callers add it without a separate gate.
4. **`BandEvPermille` adds Precision only when the attack is a Dexterity-rolled launcher attack.**
   - The term is `PrecisionAt(level) × 1000`, flat and not doubled (lead's call 14).
   - The new `bool launcher` parameter comes right after `dexterityRolled`.
5. **`AttackMode` holds the four input modes only:** `Melee`, `Throw`, `Improvised` and `Unarmed` (WA-4). When 16b-2 serializes it, it uses the lower-camel names (`melee`, `throw`, `improvised`, `unarmed`), never the ordinal.
   - A melee-mode attack with a launcher is a shot.
   - The derived event values (`launcher`, `reach`) are 16b-2's, with `AttackDeclared`.
6. **`Training.IsTrained` takes the family. A `natural.*` attack has no family,** so 16b-2's attack builder answers "trained" for it (ruling 1). The query's doc comment says so.
7. **A family with no `training` throws `ArgumentException`.** A weapon family always has one (W 20.1). Most focus families have none (the staff has `simple`), and a focus's bash is M2.

## Review Focus

1. **A content author writes `"21d6"` or two dice groups.**
   - The load is refused at the exact path (`$.items[i].weapon.dice[j]`, `versatileDice`, or the family `improvised.dice[j]`).
   - Shipped content still loads.
   - Pinned in Task 1.
2. **Precision is disabled in shipped tuning,** so every existing `BandEvPermille` value is unchanged with `launcher: true`. Pinned in Task 2.
3. **`AttackAbilities` with `Throw` on a weapon with no thrown range,** or with `Melee`, `Throw` or `Improvised` and no weapon (or a non-weapon such as a shield), throws `ArgumentException`. It never returns a list for an impossible attack. Only `Unarmed` needs no weapon. Pinned in Task 3.
4. **`IsTrained` for a unit that is not in the state** throws `ArgumentException`, as `Weapons.Held` does. Pinned in Task 4.
5. **The new `RulesContext` seam keeps every table.**
   - `WithUntrainedUnits` keeps the stop-short squares.
   - `WithStopShortSquares` keeps the untrained units.
   - Pinned in Task 4.
6. **The README W 21.1 row 6 rewrite** keeps exactly 4 cells, the Kind `deferral` and `M1-22` in the Where cell. `W211CheckTests.Every_W_21_1_rule_is_a_refusal_a_check_or_a_named_deferral` parses that table. Pinned in Task 6.
7. **A default `RulesContext`** (`RulesContext.Empty`, `RulesContext.Create`) answers `IsTrained` true. An unset `UntrainedUnits` must read as empty, never as a default array that throws. Pinned in Task 4.

---

### Task 1: Die-count and band bounds (WA-53, loader half; lead's call 4)

**Files:**
- Modify: `src/Core/Items/WeaponDefinition.cs:27-33` (`WeaponDice.Read`)
- Modify: `src/Core/Items/ItemsKind.cs:391-402` (weapon `dice`), `:194-210` (family `improvised.dice`)
- Modify: `src/Core/Items/WeaponsTuning.cs:268-285` (`Bands`) and its two callers at `:199` and `:209`
- Test: `tests/Core.Tests/WeaponRecordTests.cs`, `tests/Core.Tests/FamilyRecordTests.cs`, `tests/Core.Tests/WeaponsTuningTests.cs`

**Interfaces:**
- Produces: `public const int MaxDiceCount = AbilityUse.MaxPartDice;` on `WeaponDice` (20, the M1-11 damage-part bound at `src/Core/Abilities/Preview.cs:58`; RM:934-936 ties the two). If the Items-to-Abilities reference is refused, keep the literal 20 and add a test asserting `WeaponDice.MaxDiceCount == AbilityUse.MaxPartDice`. The doc comment names the tie.

- [ ] **Step 1: Write the failing tests.** Use each file's existing refusal helper (`Load(...)` and `Assert.Throws<ContentLoadException>`), and assert both the field path and a message fragment.
  - **`WeaponRecordTests`:**
    - `A_weapon_die_count_above_20_is_refused`: longsword `dice: ["21d8"]`, refused at `$.items[0].weapon.dice[0]`, message contains `"at most 20"`.
    - `A_weapon_die_count_of_20_loads`: `["20d8"]` loads.
    - `A_versatile_die_count_above_20_is_refused`: `versatileDice: "21d10"`, refused at `...weapon.versatileDice`.
    - `Two_weapon_die_groups_are_refused`: `dice: ["1d8", "1d6"]`, refused at `...weapon.dice`, message contains `"one die group"`.
  - **`FamilyRecordTests`:** add rows to the existing improvised-dice refusal theory on the `Pike` constant (`FamilyRecordTests.cs:178-180`), which asserts the path:
    - `[InlineData(Pike, "[\"1d6\"]", "[\"21d6\"]", "$.families[0].improvised.dice[0]")]`;
    - `[InlineData(Pike, "[\"1d6\"]", "[\"1d6\", \"1d4\"]", "$.families[0].improvised.dice")]`.
  - **`WeaponsTuningTests`:** the `Weapons_file_refusals(from, to, field)` theory (`:86-98`) asserts only the file and field, and the fixture JSON writes arrays with spaces. Both band arrays read `[1, 2, 3]`, so the replaced text includes the key:
    - `[InlineData("\"exploitDiceByBand\": [1, 2, 3]", "\"exploitDiceByBand\": [1, 2, 21]", "$.exploitDiceByBand")]`;
    - `[InlineData("\"byBand\": [1, 2, 3]", "\"byBand\": [1, 2, 4]", "$.precisionLaunchers.byBand")]`;
    - Facts `Exploit_band_above_20_is_refused` (message contains `"at most 20"`) and `Precision_band_above_the_cap_is_refused` (message contains `"at most [1, 2, 3]"`);
    - Facts `Precision_bands_at_or_below_the_cap_load` (`"byBand": [1, 1, 1]`) and `Exploit_bands_of_20_load` (`"exploitDiceByBand": [20, 20, 20]`).

- [ ] **Step 2: Run them and see them fail.** `dotnet test tests/Core.Tests --filter "FullyQualifiedName~WeaponRecordTests|FullyQualifiedName~FamilyRecordTests|FullyQualifiedName~WeaponsTuningTests"`. The new refusal cases should fail with "no exception thrown"; the "loads" cases pass.

- [ ] **Step 3: Implement.**
  - **`WeaponDice.Read`:** refuse `count > MaxDiceCount` at `field`, with the message `$"a weapon die group has at most {MaxDiceCount} dice, not {count}."`. This covers `dice[j]`, `versatileDice` and `improvised.dice[j]`, because all three use the one reader.
  - **`ItemsKind.Weapon` and `Improvised`:** refuse `items.Length > 1` at the list field, with the message "a weapon has one die group; several groups have no meaning yet (M1-16b lead's call 4)."
  - **`Bands`:** gains a `ReadOnlySpan<int> caps` parameter, or an `int[] caps` argument: `[20, 20, 20]` for Exploit and `[1, 2, 3]` for Precision. It refuses any `v > caps[i]` with "entry i is v; at most [c0, c1, c2]". Make the message wording match the tests exactly. For Exploit the test fragment is `"at most 20"`, so render the cap as `20` when all three caps are equal. Otherwise render it as `[1, 2, 3]`.

- [ ] **Step 4: Run the full suite and see it pass.** `dotnet test Dungeon.sln`. Shipped content loads, and the content hashes do not change.

- [ ] **Step 5: Commit.** Message: "M1-16b-1: die count at most 20, one die group, band caps (WA-53)".

### Task 2: Precision (WA-53; lead's call 14)

**Files:**
- Modify: `src/Core/Items/WeaponsTuning.cs`: add `PrecisionAt` beside `ExploitDiceAt` (`:104-112`).
- Modify: `src/Core/Items/MonsterWeapons.cs:5-9` (rewrite the class comment's "The Precision term (W 6.5) is not built…" sentence as built) and `:70-113` (`BandEvPermille`).
- Test: `tests/Core.Tests/WeaponsTuningTests.cs`, `tests/Core.Tests/MonsterWeaponTests.cs` (helper `Ev` at `:24`).

**Interfaces:**
- Produces:
  - `public int PrecisionAt(int level)` on `WeaponsTuning`.
  - `MonsterWeapons.BandEvPermille(WeaponsTuning tuning, int level, int dieSides, int flat, string? verb, bool dexterityRolled, bool launcher, bool selfAdvantage, int strength, int hitPermille)`.

- [ ] **Step 1: Write the failing tests.**
  - **`WeaponsTuningTests.PrecisionAt_is_0_while_disabled`:**
    - `WeaponsTuning.Default.PrecisionAt(L)` is 0 for L in {0, 4, 5, 8, 9, 12}.
    - L = -1 and L = 13 throw `ArgumentOutOfRangeException`.
  - **`WeaponsTuningTests.PrecisionAt_reads_the_band_when_enabled`:** with `on = WeaponsTuning.Default with { PrecisionEnabled = true }`, levels 0 and 4 give 1, levels 5 and 8 give 2, and levels 9 and 12 give 3.
  - **`MonsterWeaponTests.Precision_off_leaves_every_band_value_unchanged`:** a Dexterity launcher at L1, d4, flat 2, `verb.push`, with `launcher: true`, is still 5125 (the W 15.1 sling).
  - **`MonsterWeaponTests.Precision_on_adds_a_flat_per_band`** (test 4 "on"; the tuning is built in code because the loader refuses `enabled: true`):
    - With `on`, the same sling is 5125 + 1000 = 6125.
    - A L5 Dex launcher at d4, flat 0 is 2500 + 2×625 + 2000 = 5750.
    - A Strength-rolled or non-launcher attack with `on` gets no Precision term.
  - The `Ev` helper (`MonsterWeaponTests.cs:22-24`) is `BandEvPermille`'s only caller. Give it two new optional parameters, `bool launcher = false` (after `dex`) and `WeaponsTuning? tuning = null` (`tuning ?? Tuning`), and have it pass the three bools by name: `dexterityRolled: dex, launcher: launcher, selfAdvantage: self`. Every existing call passes `dex:` and later arguments by name, so none breaks.

- [ ] **Step 2: Run the tests and see them fail.** They fail to compile: `PrecisionAt` is not defined, and the argument count is wrong.

- [ ] **Step 3: Implement `PrecisionAt(int level)`, then the new `BandEvPermille` parameter.**
  - `PrecisionAt` checks the level first, as in `ExploitDiceAt`. It returns 0 when `!PrecisionEnabled`, and otherwise `PrecisionByBand[level <= 4 ? 0 : level <= 8 ? 1 : 2]`.
  - `BandEvPermille` adds `checked(PrecisionAt(level) * 1000L)` when `dexterityRolled && launcher`.
  - Extend the doc comment's formula with the Precision term.

- [ ] **Step 4: Run the full suite and see it pass.** `dotnet test Dungeon.sln`. Every existing `MonsterWeaponTests` pin is unchanged.

- [ ] **Step 5: Commit.** Message: "M1-16b-1: PrecisionAt and the Precision band term (W 6.5, lead's call 14)".

### Task 3: The attack ability by mode (WA-54, first sentence) and the stale Strained texts (WA-56)

**Files:**
- Create: `src/Core/Items/AttackMode.cs`.
- Modify: `src/Core/Items/Weapons.cs:60-73` (`AttackAbilities`) and `:121-123` (the stale text: "(plan call 7; open owner question (a))" becomes "(open questions ruling 1)").
- Modify: `tests/Core.Tests/WeaponQueryTests.cs`, including the stale case at `:145-147`.

**Interfaces:**
- Produces:
  - `public enum AttackMode { Melee, Throw, Improvised, Unarmed }` in `Dungeon.Core.Items`. The doc comment cites WA-4: reach and launcher follow from the weapon.
  - `public static ImmutableArray<Ability> AttackAbilities(ItemDefinition? weapon, AttackMode mode)`. It replaces the one-parameter overload, so update the existing callers.

- [ ] **Step 1: Write the failing tests** (a `[Theory]` over the shipped items, `WeaponQueryTests.Attack_abilities_by_mode`). Each row gives the item, the mode and the expected abilities, from W 6.2's table (W:421-422):
  - sling, Melee → [Dex] (a launcher; there is no shortbow item);
  - dagger, Melee → [Str, Dex] (light);
  - rapier, Melee → [Str, Dex] (finesse);
  - longsword, Melee → [Str];
  - dagger, Throw → [Str, Dex] (a light throw);
  - spear, Throw → [Str] (a non-light throw);
  - a thrown rapier, Throw → [Str], and Melee → [Str, Dex] (a thrown, finesse, non-light weapon; no shipped item is one). Build it in code: `var r = Record("rapier"); var thrownRapier = r with { Weapon = r.Weapon! with { ThrownRange = 5 } };`;
  - longsword, Improvised → [Str];
  - null, Unarmed → [Str];
  - longsword, Unarmed → [Str] (unarmed ignores what is held).

  Add the refusals:
  - `AttackAbilities_throws_for_a_throw_with_no_thrown_range`: longsword, Throw throws `ArgumentException`.
  - `AttackAbilities_throws_for_a_melee_throw_or_improvised_with_no_weapon`: null with Melee, Throw or Improvised throws.
  - `AttackAbilities_throws_for_a_non_weapon`: a shield with Melee throws, as today, and a shield with Improvised throws (the shield bash is M1-17, a focus's bash M2).

  The only caller of the old overload is `WeaponQueryTests.cs:91-92` (`Attack_abilities_follow_W_20_1`). Change it to `Weapons.AttackAbilities(Record(family), AttackMode.Melee)` and keep its 11 rows, which are all Melee answers.

  WA-56: at `:145` keep the sentence "Gear counts (…)" and change its cite to "(open questions ruling 1)". Delete only the sentence "This flips if the owner picks AR 7.1's 'no gear' Strength (open owner question (a))." Rename the case at `:147` to `strength_0_with_plus_1_gear`.

- [ ] **Step 2: Run the tests and see them fail.** They fail to compile: `AttackMode` is not defined.

- [ ] **Step 3: Implement.**
  - `Unarmed` returns [Str] whatever is held.
  - `Improvised` needs a weapon (`WeaponOf(weapon)`, so null or a shield throws) and returns [Str]. 16b-2 reads its family's `improvised` block.
  - `Melee` follows today's rule.
  - `Throw` needs `ThrownRange` and returns `Light ? [Str, Dex] : [Str]`.
  - Fix the WA-56 text in `Weapons.cs`.

- [ ] **Step 4: Run the full suite and see it pass.**

- [ ] **Step 5: Commit.** Message: "M1-16b-1: AttackMode and the attack ability by mode (WA-54); stale Strained texts (WA-56)".

### Task 4: The training query (WA-17; ruling 2)

**Files:**
- Create: `src/Core/Items/Training.cs`.
- Modify: `src/Core/Effects/RulesContext.cs:49-106` (the primary constructor sets `UntrainedUnits` to empty beside `StopShortSquares` at `:81`; the private copy constructor is widened) and `:200-209` (the property and `WithUntrainedUnits`, beside `StopShortSquares` and `WithStopShortSquares`).
- Test: `tests/Core.Tests/TrainingTests.cs` (new).

**Interfaces:**
- Produces:
  - `public static bool Training.IsTrained(RulesContext rules, GameState s, UnitId unit, FamilyDefinition family)`.
  - `internal ImmutableArray<UnitId> UntrainedUnits { get; }` on `RulesContext`. It is empty by default.
  - `internal RulesContext WithUntrainedUnits(ImmutableArray<UnitId> units)`. It is a test-only seam: M1-19 and M1-22 replace it with data.

- [ ] **Step 1: Write the failing tests** (`TrainingTests`).
  - Base the tests on `ItemFixtures.Rules()`, and declare `private static GridPos P(int x, int y) => new(x, y);` locally.
  - `Every_unit_is_trained_in_simple_and_martial_families`: the dagger family (simple) and the longsword family (martial) are both true for a hero and for an enemy.
  - `A_default_context_has_no_untrained_units`: `RulesContext.Empty.UntrainedUnits` is empty, and `IsTrained` on an unmodified context returns true.
  - `An_exotic_family_is_untrained_by_default`: `family.bolas` (shipped, exotic) is false.
  - `A_fixture_untrained_unit_is_untrained_in_every_family`: under `WithUntrainedUnits([hero])`, the hero is false for the dagger family and the other unit is still true.
  - `IsTrained_throws_for_an_unknown_unit`: throws `ArgumentException`.
  - `IsTrained_throws_for_a_family_with_no_training`: `family.holy_symbol` (shipped focus family, no training) throws `ArgumentException`.
  - `The_untrained_seam_keeps_every_table`:
    - `rules.WithStopShortSquares([P(1, 1)]).WithUntrainedUnits([u])` keeps the stop-short squares, and the reverse order keeps the untrained units;
    - `Weapons`, `Inventory`, `FindFamily("family.dagger")` and `rules.Ability` on one shipped ability id still resolve on the copy.

  There is no "training is never stored" test: `IsTrained` is a static function over an immutable state, so such a test could not fail. The Global Constraints (save version 15, no digest change) and the goldens cover ruling 2.

- [ ] **Step 2: Run the tests and see them fail.** They fail to compile.

- [ ] **Step 3: Implement.**
  - **`IsTrained`:**
    - Look the unit up with `s.FindUnit(unit) ?? throw new ArgumentException(...)`, as `Inventory.UnitOf` does (`Inventory.cs:204-208`, which is private).
    - Return `false` if `rules.UntrainedUnits.Contains(unit)`.
    - Otherwise answer `family.Training switch { WeaponTraining.Simple or WeaponTraining.Martial => true, WeaponTraining.Exotic => false, null => throw new ArgumentException(...), _ => throw new ArgumentOutOfRangeException(...) }`. The bare enum names do not resolve, because `FamilyDefinition` has a property named `Training`.
    - The doc comment cites ruling 2 and WA-15. It says that `natural.*` attacks have no family and are answered "trained" by the attack builder (16b-2, ruling 1), and that M1-19 (class `weaponTraining`) and M1-22 (loadouts) replace the default.
    - The name `Training.IsTrained` does not clash with `Stats.IsTrained(Skill)`, because the two are on different classes. Say so in a comment only if the compiler or analyzers object.
  - **`RulesContext`:**
    - The primary constructor sets `UntrainedUnits = ImmutableArray<UnitId>.Empty` next to `StopShortSquares` (`:81`).
    - There is one private copy constructor, `(RulesContext other, ImmutableArray<GridPos> stopShortSquares, ImmutableArray<UnitId> untrainedUnits)`. It maps a default array to empty, as `:105` does. Keep the "keep in step" comment.
    - `WithStopShortSquares` passes `other.UntrainedUnits`, and `WithUntrainedUnits` passes `other.StopShortSquares`.
    - The doc comments of `IsTrained`, `NaturalDie` and `PrecisionAt` say "No combat code reads this until M1-16b-2." Change `Weapons.cs:12-13` to "No combat code reads these in 16a or 16b-1." 

- [ ] **Step 4: Run the full suite and see it pass.**

- [ ] **Step 5: Commit.** Message: "M1-16b-1: Training.IsTrained, a query never stored (WA-17, ruling 2)".

### Task 5: The natural-attack die (WA-14, pure half; W 17.10)

**Files:**
- Modify: `src/Core/Items/MonsterWeapons.cs`: add the query beside `Die` (`:37-58`).
- Test: `tests/Core.Tests/MonsterWeaponTests.cs`.

**Interfaces:**
- Consumes: `WeaponsTuning.RowDieSides(int level)` and `MonsterWeapons.SmallerDie(int sides)`.
- Produces: `public static int NaturalDie(WeaponsTuning tuning, int level, bool minion)`. It returns the row die at `level`, stepped down one size for a minion (W 17.10; ruling 1). 16b-2's monster-attack profile reads it.

- [ ] **Step 1: Write the failing test** `MonsterWeaponTests.Natural_attacks_take_the_row_die_stepped_down_for_minions` (`[Theory]`; the shipped row dice are levels 0–1 d4, 2–3 d6, 4–6 d8, 7–9 d10 and 10–12 d12). Each row gives the level, whether the unit is a minion, and the expected die:
  - L0, minion: 4;
  - L1, minion: 4;
  - L2, minion: 4;
  - L5, minion: 6;
  - L8, minion: 8;
  - L11, minion: 10;
  - L0, standard: 4;
  - L5, standard: 8;
  - L10, standard: 12.

  Add a fact that a negative level throws `ArgumentOutOfRangeException`, through `RowDieSides`.

- [ ] **Step 2: Run the test and see it fail.** It fails to compile.

- [ ] **Step 3: Implement.** The body is `minion ? SmallerDie(tuning.RowDieSides(level)) : tuning.RowDieSides(level)`. The doc comment says:
  - natural attacks count as trained (ruling 1);
  - they never take Exploit, even when the template declares Dexterity; 16b-2's Exploit gate tests `natural.*` by id (owner answers, item 4);
  - both rules are enforced by 16b-2's attack builder, not here.

- [ ] **Step 4: Run the full suite and see it pass.**

- [ ] **Step 5: Commit.** Message: "M1-16b-1: MonsterWeapons.NaturalDie (W 17.10, ruling 1)".

### Task 6: Docs, carries and owner notes

**Files:**
- Modify: `docs/roadmap/m1-vertical-slice.md`: the M1-16 split entry for M1-16b (~:831-843), the M1-16b carries (~:889-940), the M1-23 Delivers or carries, and box 1's share list (~:869-880).
- Modify: `docs/roadmap/README.md`: M1-16a ruling 1 (~:826-827), the rule 6 row of the W 21.1 table (~:998), the M1-16a notes line that says the Precision term is not built (~:878), "Next step to start" (~:1056), and a new "M1-16b-1 notes for owners" section placed directly before `## All steps in order` (~:1017), after the W 21.1 table.

- [ ] **Step 1: RM split entry.**
  - Under M1-16b, add: "**Ships as two PRs, one save bump (owner answer, 2026-12-09):** 16b-1 ([plan](../superpowers/plans/2026-12-09-m1-16b-1-attack-groundwork.md)) is the pure and loader half (WA-53's loader bounds and `PrecisionAt`, `AttackAbilities` by mode, `Training.IsTrained`, `MonsterWeapons.NaturalDie`, WA-56) with no save change; 16b-2 is the attack and all 16b state under one save bump."
  - After RM:817 ("M1-16 ships as four PRs, each with its own plan") add: "16b ships as two PRs, 16b-1 and 16b-2, under one save bump (owner answer, 2026-12-09)."
  - Box 2's partial halves (RM:884-885): "rule 6's Precision term (16b, test 4)" becomes "rule 6's Precision term (built in M1-16b-1: `PrecisionAt` and `BandEvPermille`'s launcher input; its runtime half, test 4, in 16b-2)".
  - In box 1's share list, under an "M1-16b-1's share" sub-bullet, name test 4's pure "on" half (`MonsterWeaponTests.Precision_on_adds_a_flat_per_band`) and test 25's natural-die half (`MonsterWeaponTests.Natural_attacks_take_the_row_die_stepped_down_for_minions`).
  - Leave every box unticked.
- [ ] **Step 2: RM carries.**
  - **The M1-16b carries.** Mark the pure halves as built, each worded as a partial so the carry stays open:
    - the die-count carry (RM:934-936): "(loader bounds built in 16b-1; the part-list check or static worst-case test stays in 16b-2)";
    - the Precision carry: "(`PrecisionAt` and the launcher input built in 16b-1; test 4's runtime half in 16b-2)";
    - the training carry: "(`Training.IsTrained` and its fixture seam built in 16b-1; its callers in 16b-2)";
    - RM:903-904: "(lead's call 11, the thrown ability: built in 16b-1)". Calls 8 and 12 stay open;
    - the WA-14 / test-15 carry: "(`NaturalDie` built in 16b-1; the profile seam, lead's call 13, stays in 16b-2)".
  - **Add to the 16b carries:**
    - "the step-7 `onHit` choice is offered on an opener as a pending decision; widen the before-round-1 check (`GameState.CheckRunState`) to the new kind; fixture-only in 16b (owner answer, 2026-12-09)";
    - "the `StrengthThreshold` warning query (M1-15b carry, RM:811-813) shows in the attack preview as a warning, never a refusal, with an untrained-weapon warning beside it (a new warning id, not `CommandError.Untrained`) (lead's call; critique 7)". At RM:811 append "(assigned to M1-16b-2)";
    - "the Exploit gate refuses `natural.*` by id, not by the roll ability (owner answers 2026-12-09, item 4)".
  - **Add to M1-22:** "a Dexterity-declared natural template's band value passes `dexterityRolled: false` to `BandEvPermille` (no Exploit; M1-16b-1 owner answers, item 4)".
  - **Add to M1-23:** "the scorer scores the improvised and unarmed attack modes (M1-16b lead's call 10; owner answer, 2026-12-09)".
- [ ] **Step 3: README.**
  - **M1-16a ruling 1** (~:826-827): append "16b ships as two PRs, 16b-1 and 16b-2, under one save bump (owner answer, 2026-12-09)."
  - **Rule 6 row** (~:998): replace "the Precision term is carried to M1-16b" with "the Precision term is built in M1-16b-1 (`PrecisionAt`, `BandEvPermille`'s launcher input)".
  - **The M1-16a notes line** (~:878): change it to the same effect.
  - **"Next step to start":** change it to "M1-16b-2 (the weapon attack), once M1-16b-1 is merged."
  - **New section "M1-16b-1 notes for owners":**
    - the three owner answers;
    - plan calls 1–7, one line each;
    - "no version, save, digest, content-hash or golden change";
    - "recorded command logs and saves stay valid";
    - "no combat code reads the new queries until 16b-2";
    - item 4 of the owner answers (`natural.*` never takes Exploit).
  - The rule 6 row rewrite keeps exactly 4 cells, the Kind `deferral` and `M1-22` in the Where cell (Review Focus 6). Run `dotnet test tests/Core.Tests --filter FullyQualifiedName~W211CheckTests`.
- [ ] **Step 4: Verify.**
  - Run `dotnet test Dungeon.sln`.
  - Run `dotnet run --project src/Sim -- content-hashes` and `dotnet run --project src/Sim -- stream-handles`, then `git diff --exit-code` (exit 0).
  - Build the client: `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` (0 warnings).
  - Run `dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj` (`error DUN001`).
- [ ] **Step 5: Commit.** Message: "M1-16b-1: docs, carries and owner notes".
