# M1-16c-1 Verb Groundwork Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Weapon verbs start to run. Verb records gain their hook ids and the four effect kinds of open questions ruling 3. A query tells whether a weapon attack's verb is on. Graze (W 7.5 step 6) and Skewer (step 12) resolve and preview exactly. This ships with a rules bump and no save change.

**Architecture:**
- **Verb choice.** `WeaponAttack.Plan` reads the weapon family's verb and puts it on `AttackPlan.Verb`, or null when the verb is off (W 7.2 rule 5). Preview and resolution both read that one field, so they cannot disagree on whether a verb is on.
- **Graze** runs on the miss branch of `Resolution.Struck`.
- **Skewer** runs in `Resolution.LandWeapon`, between the primary target's landing and `ExploitApplied`.
- **Once-per-turn limits.** Both verbs use `Unit.LastUsed` string keys (WA-51), which need no new saved fields.
- **Preview.** The preview gains one `VerbPreview` line per verb. The box-3 property test (`WeaponPreviewTests`) covers both verbs.

**Tech Stack:** C# 12 deterministic core (`src/Core`), xUnit (`tests/Core.Tests`), content JSON (`content/`), Godot 4.7.2 mono client (`dungeon-ttrpg/`).

**Spec:** `docs/superpowers/specs/2026-11-17-weapons-design.md` (W): 7.1, 7.2, 7.5, 7.6, 20.1, 20.3, 21.2. Rulings:
- `docs/superpowers/specs/2026-12-09-m1-16b-rulings-design.md` (REC);
- `docs/superpowers/specs/2026-12-09-open-questions-rulings-design.md` (OQ; ruling 3);
- roadmap `docs/roadmap/m1-vertical-slice.md` (RM), the M1-16c bullet (:850) and the `M1-16c:` carries (:1035).

Research notes (not in the repo) are in the controller's scratchpad `m116c/`.

**Owner answers (2026-12-09):**
1. M1-16c ships as two PRs. This plan is 16c-1: verb data, the verb-on query, Graze and Skewer, with a rules bump and no save change. 16c-2 carries all new saved state under one save bump.
2. Off-hand and Nick: only an Attack-action attack with the main-hand light weapon unlocks them (16c-2).
3. Cleave's second target is picked automatically in M1 (16c-2).
4. **Cleave and Skewer fire on a kill.** The anchor is the square where the first target fell, or the target's square after step 10 if it still stands. This binds Task 6.
5. The opener counts as an own turn, and nothing is carried from it (16c-2).

## Global Constraints

- **Analyzers DUN001-DUN012** (no `#pragma`; `ArchitectureTests`):
  - no floats (previews use `Rational`);
  - no `Random`, no clocks;
  - no `Dictionary` or `HashSet` enumeration, even as scratch: walk the id-sorted `s.Units`;
  - integer division through `IntMath.FloorDiv`/`FloorMod`;
  - `checked` arithmetic;
  - ordinal string compares;
  - every d20 through `CombatDraw.D20`.
- **No save change in this PR:**
  - save version stays 16 (`Snapshot.cs`);
  - `StateDigest` field counts stay `StateRecord` 25, `UnitRecord` 19, `BudgetRecord` 12 and `FrameRecord` 24.
- **Rules version 13 → 14, exactly once,** in Task 1 (the first rules change: new `EffectKind` members, `VerbDefinition.cs` summary). `RunConfigTests.Gen_version_is_one_and_rules_version_is_thirteen` becomes `..._fourteen`.
- **Content hashes:** every content change runs `dotnet run --project src/Sim -- content-hashes`, then `-- stream-handles`, and commits the result. `ContentHashTests` guards it.
- **Preview equals resolution.** Every verb gate is decided in `WeaponAttack.Plan`, or in a helper that both the preview and resolution call on the paid state. The preview never reads post-draw state.
- **Event order follows W 7.5 literally** (binding):
  - **Graze**, on a miss: its `DamageRolled`, `DamageDealt` (and any death or run-end events), then `VerbFired`, then the stop.
  - **On a hit:** the primary's landing (step 8, plus the record's steps 10-11), then Skewer's events (step 12), then `VerbFired` for Skewer, then `ExploitApplied`, then `AbilityResolved`. This is W 7.5 step 15 and W 20.3: `ExploitApplied` comes "immediately before `AbilityResolved`".
- **Keys:** a verb's once-per-turn key is the string `verb.<name>` (`verb.graze`, `verb.skewer`) in `Unit.LastUsed`, compared with `GameState.TurnId` (W 20.3; W 7.2 rule 10, so it may fire again on another unit's turn). A key is written only when the verb fires.
- **Done-when:** `dotnet test Dungeon.sln` is all green. `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` gives 0 warnings. The AnalyzerSmoke build reports `error DUN001`. content-hashes and stream-handles leave `git diff --exit-code` clean.
- Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **A Graze after a ward.** A ward (`AbilityFixtures.ShieldWard`) turns a hit before the window into a miss: Graze must not fire. A ward taken on a roll that missed anyway: Graze fires. A suspended-and-resumed attack must give the same result as the same attack unsuspended, because Graze reads the pre-window setup (`frame.Setup` in `DecideWeapon`). Pinned in Task 4.
2. **Skewer on a killing hit.** The line runs from the square the primary died on (`UnitDied.At`), and a run that ends on the primary's death skips step 12. Pinned in Task 6.
3. **Skewer's stop squares.** The line stops, spending no key, on:
   - the map edge or a wall;
   - a square the attacker cannot see, such as a knight's offset past a wall corner;
   - an empty square;
   - an ally;
   - a unit Hidden from the attacker;
   - a unit not in `Combat.Order`.

   Each is a Task 6 row, and the preview line agrees on each (Task 6 box-3 rows).
4. **Once per turn across turns.** A second Graze or Skewer in the same turn does nothing. One on the next unit's turn fires again. A verb that did not fire spends no key. Pinned in Tasks 4 and 6.
5. **A verb that is off.** The verb is null when the attack is:
   - untrained or Strained;
   - an improvised blow, including the haft;
   - unarmed or `natural.*`;
   - a delivery outside the verb's `modes` (a thrown handaxe has no Cleave);
   - made with an inert verb by a minion wielder.

   The verb is also null when it is of a later wave. An off verb fires nothing and shows no preview line. Pinned in Task 3, and through the resolution rows of Tasks 4 and 6.

---

### Task 1: Verb records: effect kinds, hook ids, `oncePer` text, rules 14

W 20.1 (verb records hold `hook`; OQ ruling 3's kinds), RM:1036-1041.

**Files:**
- Modify: `src/Core/Items/VerbDefinition.cs` (`EffectKind` :103-138 and its summary; `OncePer` summary :30-41; `VerbDefinition` :170-215; `VerbsKind.ReadVerb` and `VerbDto` :281-458)
- Create: `src/Core/Abilities/VerbHooks.cs`
- Modify: `content/items/verbs.json`
- Modify: `src/Core/Run/Versions.cs` (`RulesVersion.Current` 13 → 14, plus a history sentence)
- Test: `tests/Core.Tests/VerbRecordTests.cs`, `tests/Core.Tests/RunConfigTests.cs:195`
- Regenerate: content hashes, stream handles

**Interfaces:**
- Produces:
  - `EffectKind` appends `Condition`, `SecondTarget`, `ExtraAttack`, `MissDamage` in that order (JSON `condition`, `secondTarget`, `extraAttack`, `missDamage`);
  - `VerbDefinition` appends `string? Hook` as its last positional parameter, written as canonical field 18 (`BeginRecord(19)`);
  - `internal static class VerbHooks` with `internal static VerbTrigger? TriggerOf(string hookId)` (null when the id is unknown) and `internal static ImmutableArray<string> Known` (ordinal-sorted).

- [ ] **Step 1: Write the failing tests** in `VerbRecordTests`.
  - **`Each_verb_matches_W_7_1` rows:** add the `effectKinds` the six verbs now declare:

    | Verb | `effectKinds` |
    |---|---|
    | Topple | `condition` |
    | Cleave | `secondTarget` |
    | Skewer | `secondTarget` |
    | Nick | `extraAttack` |
    | Aim | `advantage` |
    | Graze | `missDamage` |

    Push stays `forcedMove`, Lunge `advantage`, Parry and Receive `reaction`, and Pry `acIgnore`.
  - **New `Each_built_verb_names_its_hook`.** Each M1 verb's `Hook` is `hook.` + its id:
    - `verb.aim` → `hook.verb.aim`;
    - the same rule for `cleave`, `graze`, `lunge`, `nick`, `parry`, `pry`, `push`, `receive`, `skewer` and `topple`.
  - **The stub test:** each `StubVerbs` entry (`verb.flourish`, `verb.hook`, `verb.puncture`, `verb.vex`) has `Hook == null`.
  - **`Verb_file_refusals`:**
    - The row at :205 is a `hook` row today. It now expects the message for an unknown hook id at `$.verbs[0].hook`, and passes since the key now exists.
    - New rows, each at `$.verbs[i].hook`:
      - a stub verb that gives a hook;
      - a built-wave verb with no hook;
      - a hook whose trigger differs from the record's `trigger` (for example `hook.verb.graze` on an `onHit` verb).
    - Each Replace-then-Throws row first asserts `Assert.Contains(from, text)`.
  - **`Every_field_is_in_the_canonical_bytes`:** `Hook` changes the bytes.
  - **`RunConfigTests`:** rename to `Gen_version_is_one_and_rules_version_is_fourteen`, asserting `14`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "FullyQualifiedName~VerbRecordTests|FullyQualifiedName~RunConfigTests"`. Expected: FAIL (unknown members, rules 13).
- [ ] **Step 3: Implement.**
  - **`EffectKind`:** add the four members. Its summary becomes: "the closed list of W 20.1, extended by open questions ruling 3. A new member is a rules-version change."
  - **`OncePer` summary:**
    - `Turn` is the wielder's `verb.<id>` key in `Unit.LastUsed`, compared with `TurnId` (Cleave, Skewer, Graze). Nick's limit is the off-hand key (16c-2).
    - `Round` is per-target round state: Topple's attempt, and for Push the verb-moved mark (16c-2).
    - Aim's and Lunge's limits come from W 7.6's movement facts, not from this field.
  - **`VerbHooks`:** a fixed table of `(hook id, VerbTrigger)` for the 11 built verbs. Each verb's trigger is the one in `verbs.json`: aim `OnAttack`, cleave `OnHit`, graze `OnMiss`, lunge `OnAttack`, nick `OffHandAttack`, parry `EnemyMeleeRoll`, pry `OnAttack`, push `OnHit`, receive `EnemyEntersZone`, skewer `OnHit`, topple `OnHit`. Look ids up by ordinal linear search, not with a Dictionary.
  - **Loader rules on `hook`**, each refused at `Member(at, "hook")`:
    - a verb whose `wave` is after `Waves.Build` gives no hook;
    - a built-wave verb gives one;
    - the hook is in `VerbHooks.Known`;
    - its trigger equals the record's `trigger`.
  - **`content/items/verbs.json`:** add the six `effectKinds` and the 11 `hook` fields.
  - **`RulesVersion.Current = 14`,** with a history sentence: "Version 14 (M1-16c-1): verb records carry hook ids and open questions ruling 3's effect kinds; a weapon attack's verb is a query; Graze and Skewer resolve."
  - **`VerbDefinition`'s summary:** `hook` is no longer refused.
- [ ] **Step 4: Regenerate.** Run `dotnet run --project src/Sim -- content-hashes` and `dotnet run --project src/Sim -- stream-handles`.
- [ ] **Step 5: Run** `dotnet test Dungeon.sln`. Expected: all PASS.
- [ ] **Step 6: Commit**: "M1-16c-1: verb records carry hook ids and ruling 3's effect kinds; rules 14".

### Task 2: Turn keys, the `Spent` query and the `VerbFired` event

W 20.3, W 7.2 rule 10.

**Files:**
- Modify: `src/Core/State/GameState.cs` (`TurnKeys` :121-128)
- Modify: `src/Core/Abilities/WeaponAttack.cs` (`ExploitSpent` :530-541)
- Modify: `src/Core/Abilities/Resolution.cs` (`MarkUsed` :884-904)
- Modify: `src/Core/Engine/Events.cs` (beside `ExploitApplied` :121)
- Modify: `dungeon-ttrpg/scripts/GameController.cs` (the event switch beside `case ExploitApplied:` :184)
- Test: `tests/Core.Tests/LastUsedStateTests.cs`

**Interfaces:**
- Produces:
  - `TurnKeys.Graze = "verb.graze"`, `TurnKeys.Skewer = "verb.skewer"`, and `TurnKeys.All = [Exploit, Graze, Skewer]`. That order is ordinal-sorted: `exploit`, `verb.graze`, `verb.skewer`.
  - `internal static bool WeaponAttack.Spent(GameState s, UnitId user, string key)`, replacing `ExploitSpent`. It is true iff the user's `LastUsed` holds `key` at `s.TurnId`.
  - `internal static GameState Resolution.MarkUsed(GameState s, UnitId user, string key)`, now internal.
  - `public enum VerbResult { Applied, Missed }`. 16c-2 appends members.
  - `public sealed record VerbFired(string Verb, UnitId Source, ImmutableArray<UnitId> Targets, VerbResult Result) : GameEvent`.

- [ ] **Step 1: Write the failing tests** in `LastUsedStateTests`.
  - `A_verb_key_round_trips_and_reaches_the_digest`: copy the `TurnId` round-trip pattern with `verb.graze` and `verb.skewer` entries. Saving and loading gives an equal state, and changing one entry's turn id changes `StateDigest`.
  - `TurnKeys_are_sorted_and_named`: `TurnKeys.All` equals `["exploit", "verb.graze", "verb.skewer"]`.
  - The existing unknown-key rows keep `"graze"`, which stays unknown: the key is `verb.graze`. Leave them as they are.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter FullyQualifiedName~LastUsedStateTests`. Expected: FAIL (`verb.graze` refused as unknown).
- [ ] **Step 3: Implement** the produced interfaces.
  - `Plan`'s Exploit check calls `Spent(paid, user, TurnKeys.Exploit)`.
  - `VerbFired` triggers no rule and is never held: check `Engine.Dispatchable` (`Engine.cs:~400`) and `StateDigest.HeldRecord`, and keep it out of both.
  - The client switch gets a quiet `case VerbFired:` beside `ExploitApplied`.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln` and `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental`. Expected: PASS, with 0 warnings.
- [ ] **Step 5: Commit**: "M1-16c-1: verb turn keys, the Spent query and VerbFired".

### Task 3: A weapon attack's verb, and when it is off

W 7.2 rule 5, W 10.1, W 10.2, W 13, W 21.1 rule 7, W 15.2.

**Files:**
- Modify: `src/Core/Abilities/WeaponAttack.cs` (`AttackPlan` :43-51; `Plan` :314-360)
- Modify: `src/Core/Abilities/Preview.cs` (`WeaponAttackPreview` :56-64 and where it is built)
- Modify: `src/Core/Stats/Contests.cs` (`PrepareAttack` :42-53: a seam comment only)
- Test: create `tests/Core.Tests/VerbAvailabilityTests.cs`

**Interfaces:**
- Consumes: `RulesContext.FindVerb(string id)` (`RulesContext.cs:488`), `Weapons.FamilyOf(rules, item)`, `Weapons.InertOnMinion(VerbDefinition)` (`Weapons.cs:191`), `Waves.IsInert(Wave)`.
- Produces:
  - `AttackPlan` appends `VerbDefinition? Verb = null`.
  - `internal static VerbDefinition? WeaponAttack.VerbOf(RulesContext rules, GameState paid, UnitId user, AttackSource source, bool trained, bool strained)`.
  - `WeaponAttackPreview` appends `string? Verb = null`, the verb id when it is on.

- [ ] **Step 1: Write the failing test** `VerbAvailabilityTests.The_verb_is_on_or_off`, a theory over `WeaponFixtures`. Its expected `plan.Verb?.Id` values:

  | Case | Expected |
  |---|---|
  | trained hero, greataxe, melee | `verb.cleave` |
  | the same hero untrained (`RulesContext.WithUntrainedUnits`) | null |
  | Strength-0 hero, greataxe (Strained; the `WeaponAttackTests` :173-197 case) | null |
  | pike at distance 1 (haft strike) | null |
  | improvised blow with a mace | null |
  | unarmed | null |
  | handaxe thrown | null (Cleave's modes are `melee` only) |
  | handaxe melee | `verb.cleave` |
  | spear thrown | `verb.skewer` |
  | light crossbow | `verb.skewer` |
  | longbow | `verb.aim` |
  | flail | `verb.pry` |
  | `NaturalBite` profile | null |
  | profile item: greatsword (`MonsterStrike`) | `verb.graze` |
  | minion wielder, mace profile | null (Topple's `conditionsUsed` is not empty, so it is inert on a minion) |
  | minion wielder, warhammer profile | `verb.push` |

  The preview's `Attack.Verb` equals `plan.Verb?.Id` in every row (assert both).
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter FullyQualifiedName~VerbAvailabilityTests`. Expected: FAIL to compile (no `Verb`).
- [ ] **Step 3: Implement `VerbOf`.** It returns null when any of these holds:
  - `source.Item` is null (unarmed or natural);
  - `source.Kind == AttackKind.Improvised` (the haft included);
  - `!trained`;
  - `strained`;
  - the verb's wave is inert (`Waves.IsInert`);
  - the attack's delivery is not in `verb.Modes` (Melee and Reach → `VerbDelivery.Melee`; Throw → `Thrown`; Launcher → `Launcher`);
  - the user's `Rank == UnitRank.Minion` and `Weapons.InertOnMinion(verb)`.

  Otherwise it returns `rules.FindVerb(Weapons.FamilyOf(rules, source.Item).Verb)`.

  `Plan` passes its frame's `Trained`/`Strained` and sets `AttackPlan.Verb`. The preview copies the id. In `Contests.PrepareAttack`, add the comment `// M1-17: verb.pry ignores the target's shield bonus and Interpose (W 7.1); no M1 unit has either.`
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: PASS. No existing test changes, because nothing reads `Verb` yet.
- [ ] **Step 5: Commit**: "M1-16c-1: a weapon attack's verb is a query on the plan".

### Task 4: Graze at W 7.5 step 6, its preview line and its box-3 rows

W 7.1 Graze, W 7.6 "Graze's reaction test", W 7.5 step 6.

**Files:**
- Modify: `src/Core/Abilities/Resolution.cs` (`Struck` :834-857; its callers `ResolveWeapon` :772 and `DecideWeapon` :803)
- Modify: `src/Core/Abilities/Preview.cs` (a new `VerbPreview`; `WeaponAttackPreview.Verbs`)
- Test: create `tests/Core.Tests/GrazeTests.cs`
- Test: modify `tests/Core.Tests/WeaponPreviewTests.cs` (:241-302, :316-389)
- Test: modify `tests/Core.Tests/MonsterAttackTests.cs` (the greatsword profile rows near :147, :221, :461)

**Interfaces:**
- Consumes: `AttackPlan.Verb` (Task 3); `WeaponAttack.Spent`, `Resolution.MarkUsed`, `TurnKeys.Graze`, `VerbFired` (Task 2).
- Produces:
  - `public sealed record VerbPreview(string Verb, UnitId? Second, Rational Chance, ImmutableArray<DamagePart> Parts, Rational ExpectedDamage)`;
  - `WeaponAttackPreview` appends `ImmutableArray<VerbPreview> Verbs = default` (empty when none);
  - `internal static int? Resolution.GrazeFlat(RulesContext rules, GameState paid, AttackPlan plan, UnitId user, UnitId target)` (or the same helper on `WeaponAttack`): Graze's flat when Graze can fire on a miss of this attack, else null. Preview and resolution share it.

**Graze fires on a miss iff all of these hold:**
- `plan.Verb` is `verb.graze`;
- `plan.Spec.Ability == Ability.Strength` (read from `verb.StrengthOnly`);
- the user's Strength, `Effects.Number(rules, s, user, StatIds.Number(Ability.Strength))`, is greater than 0;
- the target is present and not a `UnitRank.Minion`;
- `!Spent(s, user, TurnKeys.Graze)`;
- the miss is not denied. **Denied** means `roll.Kept != 1 && total >= preWindow.Target`, where `preWindow` is the setup before the reaction window: `plan.Setup` when resolved straight through, `frame.Setup` on a resume. A natural 1 never denies.

**When it fires:**
1. `MarkUsed(TurnKeys.Graze)`.
2. Roll the part `new DamagePart(plan.Source.Type, 0, 0, strength)` through `Damage.Roll` (no crit), and raise `DamageRolled`.
3. Deal it with `Harm.Deal` (the ladder, floors, death and run end apply), raising its events.
4. If the run has not ended, raise `VerbFired("verb.graze", user, [target], Applied)`.
5. Return; the miss stops.

There is no Exploit, no step 7 and no record effects.

- [ ] **Step 1: Write the failing tests** in `GrazeTests` (test 26). The fixtures are a hero with a greatsword (`WeaponFixtures.Arm`, `Hero(id,x,y,str,dex,level)`), a foe with `WeaponFixtures.Guarded` or a high AC so the roll misses, and `SeedWhere` to choose the d20.

  | Case | Expected |
  |---|---|
  | miss, Strength +2 | events after `AttackRolled` (miss): `DamageRolled` (one part, slashing, flat 2), `DamageDealt` total 2 against a foe with no resistances, `VerbFired("verb.graze", hero, [foe], Applied)`, `AbilityResolved`; the hero's `LastUsed` holds `verb.graze` at the current `TurnId` |
  | a second miss in the same turn, with two attacks (`RulesContext.WithAttacksPerAction(2)`) | no second Graze |
  | a miss on a later turn (after `EndTurn` round the order, `ExploitTests` :96 pattern) | Graze fires again |
  | natural 1 (`SeedWhere`) | Graze fires |
  | a minion target | no Graze, no key |
  | untrained hero | no Graze (the verb is off) |
  | Strength 1 greatsword | Graze 1 |
  | a profile greatsword (`MonsterStrike`) | Graze from the monster's own Strength when it is above 0; none when it is 0 or below |
  | hit | no Graze |
  | a `ShieldWard` that turns a pre-window hit into a miss (`WeaponFrameTests.Asked`/`Answered` pattern) | no Graze |
  | a ward taken on a roll that missed before the window | Graze fires |
  | a suspended-and-resumed miss | identical events to the unsuspended run with the same seed and the ward declined |
  | Graze kills the last party unit | the run ends; no `VerbFired`; no `AbilityResolved` beyond what a run end already allows (match the existing run-end pattern) |

  In `WeaponPreviewTests`:
  - Replace each `.Single()` on `AttackRolled`/`DamageRolled` with a filter by target and by the primary's events.
  - The miss branch (:272-283) allows exactly the Graze `DamageRolled` when the case's plan has Graze.
  - Add `Graze_preview_is_exact`: for a greatsword hero at Strength 2 against a set AC, `Verbs` is `[VerbPreview("verb.graze", null, P(miss), [flat 2], P(miss) × E[dealt])]`. P(miss) = (faces − hits) / faces from `AbilityUse.AttackFaces(plan.Setup)` (hits include crits). Check the exact `Rational` against brute force over the d20 faces with `PreviewKit`.
  - `Preview_equals_resolution` gains: the observed Graze damage over the generated cases matches each case's `VerbPreview` with the case's seed (the same face-by-face pattern the primary uses).
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "FullyQualifiedName~GrazeTests|FullyQualifiedName~WeaponPreviewTests"`. Expected: FAIL.
- [ ] **Step 3: Implement.**
  - `Struck` gains a `ContestSetup preWindow` parameter.
  - On a miss, apply the rules above before returning.
  - The preview adds a Graze line when `GrazeFlat` is not null. Its chance is P(miss) on `plan.Setup`: the preview models no window, so every miss qualifies. Its parts are `[new DamagePart(type, 0, 0, flat)]`, and its expected damage is `Chance × mean dealt`, computed exactly as the primary's expected damage is.
- [ ] **Step 4: Re-pin the `MonsterAttackTests` greatsword rows** whose seeds now miss into a Graze. Change only the expected events or HP, and name the reason in a comment: `// M1-16c-1: a greatsword miss now Grazes (W 7.1)`.
- [ ] **Step 5: Run** `dotnet test Dungeon.sln`. Expected: PASS.
- [ ] **Step 6: Commit**: "M1-16c-1: Graze at W 7.5 step 6, previewed exactly".

### Task 5: Skewer's next square and who a second target may be

W 7.6 "Skewer's line", synth SK-2, B11, SCOPE item 5.

**Files:**
- Create: `src/Core/Combat/Skewer.cs`
- Test: create `tests/Core.Tests/SkewerLineTests.cs`

**Interfaces:**
- Produces:
  - `internal static GridPos Skewer.NextSquare(GridPos from, GridPos target)`.
  - `internal static bool Skewer.SecondaryEligible(GameState s, UnitId unit)`: true iff `s.Combat` is null or `s.Combat.Order` holds the unit. It ends with a named seam for M1-35's boss-group guard, which returns "not guarded" until then.

`NextSquare` uses integers only. Take `(dx, dy) = target − from`; then `next = target + (|dx| >= |dy| ? sign(dx) : 0, |dy| >= |dx| ? sign(dy) : 0)`. This is W 7.6's "first square the extended line enters after leaving the target's square; exactly through a corner, the diagonal square". Throws `ArgumentException` when `from == target`.

- [ ] **Step 1: Write the failing test** `SkewerLineTests.Next_square_follows_the_line` (test 19), with these rows (from is (0,0)):

  | target | next |
  |---|---|
  | (1,0) | (2,0) |
  | (-1,0) | (-2,0) |
  | (0,1) | (0,2) |
  | (0,-1) | (0,-2) |
  | (1,1) | (2,2) |
  | (-1,1) | (-2,2) |
  | (1,-1) | (2,-2) |
  | (-1,-1) | (-2,-2) |
  | (5,2) | (6,2) |
  | (2,5) | (2,6) |
  | (-2,5) | (-2,6) |
  | (-5,2) | (-6,2) |
  | (-5,-2) | (-6,-2) |
  | (-2,-5) | (-2,-6) |
  | (2,-5) | (2,-6) |
  | (5,-2) | (6,-2) |
  | (2,1) | (3,1) |
  | (1,2) | (1,3) |
  | (-2,1) | (-3,1) |
  | (-1,2) | (-1,3) |
  | (2,-1) | (3,-1) |
  | (1,-2) | (1,-3) |
  | (-2,-1) | (-3,-1) |
  | (-1,-2) | (-1,-3) |
  | (3,3) | (4,4) |
  | (3,2) | (4,2) |
  | (2,3) | (2,4) |

  Also `From_offset_origin` with from (3,4) and target (4,6) gives (4,7), and `Same_square_throws`.

  **Before committing the rows, check each against W 7.6's geometry.** For the line from (0,0) through the target's centre, find which square boundary it crosses first after leaving the target's square, in doubled coordinates. For (5,2), the line leaves at x = 5.5 with y = 2.2, so the next square is (6,2). If any row disagrees with the formula, the geometry wins, and the formula and this plan's table get a ledger ruling.

  `Secondary_eligible_reads_the_order`: a unit in `Combat.Order` → true; a hand-built `Combat.Order` without the unit → false; no combat → true.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter FullyQualifiedName~SkewerLineTests`. Expected: FAIL to compile.
- [ ] **Step 3: Implement** both, DUN001 and DUN010 safe (`Math.Sign` on ints, `Math.Abs` checked against `int.MinValue` via `checked`).
- [ ] **Step 4: Run** the filter, then `dotnet test Dungeon.sln`. Expected: PASS.
- [ ] **Step 5: Commit**: "M1-16c-1: Skewer's next square and the second-target predicate".

### Task 6: Skewer at W 7.5 step 12, its preview line and its box-3 rows

W 7.1 Skewer, W 7.6, W 7.5 steps 12 and 15; owner answer 4.

**Files:**
- Modify: `src/Core/Abilities/Resolution.cs` (`LandWeapon` :865-882)
- Modify: `src/Core/Abilities/Preview.cs` (the Skewer line)
- Test: create `tests/Core.Tests/SkewerTests.cs`
- Test: modify `tests/Core.Tests/WeaponPreviewTests.cs` (`Generate` :104-210: a trailing draw; new exact test)
- Test: modify `tests/Core.Tests/MonsterAttackTests.cs` (the light crossbow profile rows near :377-414), if a seed now puts a unit on the next square

**Interfaces:**
- Consumes: `Skewer.NextSquare` and `Skewer.SecondaryEligible` (Task 5); `AttackPlan.Verb` (Task 3); `Spent`, `MarkUsed`, `TurnKeys.Skewer` and `VerbFired` (Task 2); `VerbPreview` (Task 4).
- Produces: `internal static UnitId? Skewer.SecondOf(RulesContext rules, GameState s, UnitId user, GridPos anchor)`. It returns the unit on `NextSquare(user.Pos, anchor)` when the line reaches one, else null. Preview and resolution share it.

**`SecondOf` returns null when the next square is any of these:**
- off the map, or not passable as a wall (use the map's tile query that `Sight` and movement use);
- a square the user cannot see (`Sight.CanSee(s.Map, user.Pos, next)` is false);
- empty;
- held by a unit of the user's faction (an ally);
- held by a unit with `cond.hidden` that is hidden from the user. This is a lead's call: it is treated as unseen, so no knowledge leaks. Use the same Hidden test `Resolution.Searched` uses;
- held by a unit that is not `SecondaryEligible`.

**Step 12 in `LandWeapon`:**
1. Before `Land`, record the primary's square.
2. After `Land`, and before `ExploitApplied`, the anchor is:
   - the primary's square if it is still present;
   - otherwise the `At` of a `UnitDied` for the primary raised during this landing;
   - otherwise there is no step 12.
3. Step 12 runs iff all of these hold:
   - the run has not ended;
   - the user is present;
   - `plan.Verb` is `verb.skewer`;
   - `!Spent(s, user, TurnKeys.Skewer)`;
   - `SecondOf` gives a unit.
4. When it runs:
   1. `MarkUsed(TurnKeys.Skewer)`.
   2. The second unit is hit iff `roll.Kept == 20` or the primary roll's `Total >= Contests.PrepareAttack(rules, s, user, second, plan.Spec, plan.Strained || plan.RangedInMelee).Target`. That is the same roll's total, so no new d20 is drawn and no `AttackRolled` is raised.
   3. On a hit: roll `[new DamagePart(plan.Source.Type, plan.Source.Die.Count, plan.Source.Die.Sides, 0)]`, never a crit (weapon dice only: no ability term, no Exploit, no Precision). Raise `DamageRolled`, then `Harm.Deal`.
   4. If the run has not ended, raise `VerbFired("verb.skewer", user, [second], Applied or Missed)`.
5. Then `ExploitApplied` as today, if the run has not ended.

The second unit gets no window, no `AttackDeclared`, no step 7, no verb and no effects.

- [ ] **Step 1: Write the failing tests** in `SkewerTests`.
  - **Weapons and maps.** Use three weapons: a spear in melee at distance 1, a spear thrown at distance 3, and a light crossbow at distance 4. Build maps with `GridMap.Parse`, using `#` for walls.
  - **Rolls.** `SeedWhere` forces a hit on the primary, and `PlainHit`/`Exposed`/`Guarded` set the second unit's AC.

  | Case | Expected |
  |---|---|
  | foe behind the target, its AC met | after the primary's `DamageDealt`: `DamageRolled` for the second (one part, the weapon's dice, flat 0), its `DamageDealt`, `VerbFired("verb.skewer", hero, [second], Applied)`, then `AbilityResolved`; key written |
  | foe behind, its AC not met | no damage; `VerbFired(..., Missed)`; key written |
  | natural 20 on the primary, second foe `Guarded` beyond reach of the total | hit on the second, dice not doubled |
  | next square empty / a wall / the map edge / an ally / a Hidden foe / a foe missing from `Combat.Order` | no second events, no key |
  | a knight's offset whose next square the attacker cannot see past a wall corner (light crossbow) | no second events, no key |
  | a second Skewer in the same turn (`WithAttacksPerAction(2)`) | none |
  | Skewer on a later turn | fires again |
  | the primary dies to the hit | the line runs from the square it died on; the second is hit |
  | the primary's death ends the run | no step 12 |
  | the primary missed | no Skewer |
  | Exploit taken and Skewer fires | order: primary `DamageDealt` … `VerbFired` (Skewer) … `ExploitApplied` … `AbilityResolved` |
  | untrained or Strained | no Skewer |
  | a suspended-and-resumed hit (`ShieldWard` declined) | same events as unsuspended |

  In `WeaponPreviewTests`:
  - **`Generate` gains a trailing draw** after all existing draws, so existing cases keep their values. With some probability it places a foe on `Skewer.NextSquare(hero, target)` when that square is free floor.
  - **`Preview_equals_resolution` compares the Skewer line** against resolution for the generated cases, including the expected second-target damage.
  - **New `Skewer_preview_is_exact`.**
    - Chance = Σ over d20 faces of P(face) × [primary hit] × [second hit], where the primary hits iff the face is 20, or not 1 and `total >= AC1`, and the second hits iff the face is 20 or `total >= AC2`. Advantage and disadvantage use face pairs, as `AbilityUse.AttackFaces` does.
    - Expected damage = chance × the mean dealt to the second unit of the dice-only part.
    - Check against brute force with `PreviewKit` (cap `MaxOutcomes` at 100_000).
  - **Box-3 stop rows.** The empty, wall, ally, Hidden and non-participant cases produce no Skewer line.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "FullyQualifiedName~SkewerTests|FullyQualifiedName~WeaponPreviewTests"`. Expected: FAIL.
- [ ] **Step 3: Implement** step 12 and the preview line. The preview reads `SecondOf` on the paid state, with the target's current square as the anchor (the primary has not moved before step 12 in any M1 attack).
- [ ] **Step 4: Re-pin any `MonsterAttackTests`, `WeaponLoadingTests` or `WeaponFrameTests` rows** that now Skewer. Change only the expected events, each with the comment `// M1-16c-1: Skewer (W 7.1)`. Expect none, since their next squares are empty; confirm.
- [ ] **Step 5: Run** `dotnet test Dungeon.sln`. Expected: PASS.
- [ ] **Step 6: Commit**: "M1-16c-1: Skewer at W 7.5 step 12, previewed exactly".

### Task 7: Owner notes, roadmap and issue text

**Files:**
- Modify: `docs/roadmap/README.md` (a new section "M1-16c-1 notes for owners" after the 16b-2 notes)
- Modify: `docs/roadmap/m1-vertical-slice.md` (the M1-16c bullet :850 and the `M1-16c:` carries :1035)

- [ ] **Step 1: README notes.**
  - The owner answers 1-5.
  - Every lead's call this plan made:
    - `VerbHooks` as a closed table;
    - the `oncePer` readings;
    - key names `verb.<id>`;
    - `VerbResult` with two members for now;
    - a Hidden or non-participant unit stops Skewer;
    - Skewer raises no `AttackRolled`;
    - Graze's minimum (Strength > 0);
    - Pry does nothing until M1-17.
  - What players see: a greatsword miss can still deal Strength damage. A spear, thrown spear or light crossbow hit can also damage the foe behind the target, if the same roll beats that foe's AC.
  - Correct "Topple is the first real Prone source": `act.shove_prone` already applies Prone, so Topple will be the first **verb** Prone source.
- [ ] **Step 2: Roadmap.**
  - Mark built: the `hook` ids, the OQ ruling 3 kinds, `VerbFired`, Graze, Skewer test 19 and SK-2, and the untrained verb-off half.
  - Split the M1-16c bullet into 16c-1 (this plan, linked) and 16c-2, with the owner answers.
  - Add carries:
    - M1-35: the boss-group guard in `Skewer.SecondaryEligible`;
    - M1-17: Pry against shields and Interpose;
    - M1-22: verbs on `natural.*` and profile item attacks follow W 15.2 as built here (an item's verb; none for natural).
  - Add a W 21.2 "M1-16c-1's share" line: tests 19 and 26, and the 16c-1 halves of 5 and 18 (bounds and order for Graze and Skewer), with the test names.
- [ ] **Step 3: Run** `dotnet test Dungeon.sln` (docs only; still green).
- [ ] **Step 4: Commit**: "M1-16c-1: docs, owner notes and roadmap carries".
