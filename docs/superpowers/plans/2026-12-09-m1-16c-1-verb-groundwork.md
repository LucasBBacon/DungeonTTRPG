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
- **Event order follows W 7.5** (binding):
  - **On a hit:** the primary's landing (steps 8-11), then each step-12 verb's own events (Skewer). Then, at step 15, one `VerbFired` per verb that fired, in pipeline-step order, then `ExploitApplied`, then `AbilityResolved`. In 16c-1 only Skewer raises one, so its `VerbFired` directly follows its events. This is W 7.5 step 15 and W 20.3: `ExploitApplied` comes "immediately before `AbilityResolved`".
  - **Graze**, on a miss: its `DamageRolled`, `DamageDealt` (and any death or run-end events), then `VerbFired`, then the stop. Placing Graze's `VerbFired` at the end of step 6 is a **lead's call**: W 7.5 step 6 stops before step 15 is reached.
  - **Run end:** when the run ends (`s.Ended`), no further `VerbFired`, `ExploitApplied` or `AbilityResolved` is raised. `Resolution.Targets` already returns on `s.Ended` (`Resolution.cs:457-460`).
- **Record equality with arrays.** `VerbFired` and `VerbPreview` hold `ImmutableArray` fields, which compare by reference (`Harm.cs:17-20`). Tests compare these records field by field, never whole, using `.ToArray()` on array fields (the `AbilityShapeTests.cs:198` pattern). For example:

  ```csharp
  var v = Assert.Single(r.Events.OfType<VerbFired>());
  Assert.Equal(("verb.graze", H, VerbResult.Applied), (v.Verb, v.Source, v.Result));
  Assert.Equal(new[] { F }, v.Targets.ToArray());
  ```

  For a preview line, assert `Verb`, `Second`, `Chance` and `ExpectedDamage` separately, and compare `line.Parts.ToArray()` with the expected parts.
- **Reactions:** `VerbOf` answers for an attack made on the wielder's own turn or as an opener only. No reaction makes a weapon attack before M1-16d, which adds W 7.2 rule 3's reaction gate.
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

   Each is a Task 6 row, and the preview line agrees on each (Task 7 box-3 rows).
4. **Once per turn across turns.** A second Graze or Skewer by the same wielder in the same turn does nothing. On the wielder's next own turn it fires again. Keys are per unit, so another unit's verb is independent. An opener that Grazes or Skewers does not stop the same unit's first round-1 attack from doing so (a different `TurnId`). A verb that did not fire spends no key. Pinned in Tasks 4 and 6.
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
  - **The shared `Fixture`** (`VerbRecordTests.cs:32-35`, `verb.test`, wave M1, trigger `onHit`): append `, "hook": "hook.verb.push"` after `"optional": true`. Push's trigger is `onHit`, the fixture's own, so the fixture still loads, and `The_fixture_loads` confirms it. `verb.test` cannot have its own hook id, because `VerbHooks` is closed.
  - **`Verb_file_refusals`:**
    - Rewrite the row at :205 as from `"hook": "hook.verb.push"` to `"hook": "hook.verb.test"` → `$.verbs[0].hook` (an unknown id).
    - New rows, each expecting `$.verbs[0].hook`:
      - a stub verb that gives a hook: from `"wave": "M1"` to `"wave": "M2"`;
      - a built-wave verb with no hook: from `, "hook": "hook.verb.push"` to the empty string;
      - a hook whose trigger differs: from `hook.verb.push` to `hook.verb.graze` (Graze is `onMiss`).
    - Keep each row's existing `Assert.NotEqual(Fixture, text)`, which already shows `from` was in the fixture.
  - **`W211CheckTests.TestVerb`** (:619-622) uses waves M2 and Later, so it needs no hook. Confirm it still passes.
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
  - **Loader rules on `hook`**, each refused at `Member(at, "hook")`. They run **last** in `ReadVerb`, after the `verbSourcedMove` check and just before the constructor, so every existing refusal row keeps its field (the trigger rows at :193-195 and the `onMiss` row at :200 would otherwise report `hook`):
    - a verb whose `wave` is after `Waves.Build` gives no hook;
    - a built-wave verb gives one;
    - the hook is in `VerbHooks.Known`;
    - its trigger equals the record's `trigger`.
  - **`content/items/verbs.json`:** add the six `effectKinds` and the 11 `hook` fields.
  - **`RulesVersion.Current = 14`,** with a history sentence: "Version 14 (M1-16c-1): verb records carry hook ids and open questions ruling 3's effect kinds; a weapon attack's verb is a query; Graze and Skewer resolve."
  - **Summaries:**
    - `VerbsKind` (:217-226): drop `hook` from the strict-JSON example (keep `mastery`), and list the four hook refusals at `$.verbs[i].hook`.
    - `VerbDefinition` (:163-169): `Hook` is the W 20.1 hook id, null for a verb of a later wave, and `Trigger` is now checked against it.
  - **`content/README.md`:** the verbs.json row gains `hook` and the four new effect kinds (add it to the files touched).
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
  | trained hero, Strength 2, greataxe, melee | `verb.cleave` |
  | the same hero untrained (`RulesContext.WithUntrainedUnits`) | null |
  | Strength-0 hero, greataxe (Strained; the `WeaponAttackTests` :173-197 case) | null |
  | pike at distance 1 (haft strike) | null |
  | pike at distance 2 | `verb.receive` |
  | improvised blow with a mace | null |
  | unarmed | null |
  | handaxe thrown, Strength 0 | null (Cleave's modes are `melee` only) |
  | handaxe melee, Strength 0 | `verb.cleave` |
  | dagger melee | `verb.nick` |
  | longsword melee | `verb.parry` |
  | spear thrown | `verb.skewer` |
  | light crossbow | `verb.skewer` |
  | longbow, Strength 0 (threshold 0) | `verb.aim` |
  | flail | `verb.pry` |
  | `NaturalBite` profile | null |
  | profile item: greatsword (`MonsterStrike`), monster Strength 2 | `verb.graze` |
  | minion wielder, mace profile | null (Topple's `conditionsUsed` is not empty, so it is inert on a minion) |
  | minion wielder, warhammer profile | `verb.push` |

  **Profile rows:** use `RulesWith([MonsterStrike, NaturalBite]).WithMonsterProfiles([...])`.
  - Item profiles: `new MonsterAttackProfile(M, MonsterStrike.Id, 0, rules.FindItem("item.weapon.mace" | "item.weapon.warhammer" | "item.weapon.greatsword"), false, null)`.
  - The natural profile: `new MonsterAttackProfile(M, NaturalBite.Id, 0, null, false, new NaturalAttack(DamageType.Piercing, 1))`.
  - The unit: `Foe(...) with { Rank = UnitRank.Minion, Abilities = [MonsterStrike.Id, NaturalBite.Id] }`, with `UnitRank.Standard` for the greatsword and natural rows. Its Strength goes through `Stats` as in `MonsterAttackTests.Monster(level, str:)`.
  - Plan with `AttackMode.Melee` at distance 1. Copy the helper shapes from `MonsterAttackTests.cs:38-62`, and check the record's constructor at HEAD.

  The preview's `Attack.Verb` equals `plan.Verb?.Id` in every row (assert both). **`AttackPlan.Verb` is the wielded weapon's verb when it is not off, whatever its trigger.** Nick, Parry and Receive are reported but nothing in 16c-1 acts on them: Nick is read by 16c-2, Parry and Receive by 16d.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter FullyQualifiedName~VerbAvailabilityTests`. Expected: FAIL to compile (no `Verb`).
- [ ] **Step 3: Implement `VerbOf`.** It returns null when any of these holds:
  - `source.Item` is null (unarmed or natural);
  - `source.Kind == AttackKind.Improvised` (the haft included);
  - `!trained`;
  - `strained`.

  Then it looks the verb up with `var verb = rules.FindVerb(source.Item.Weapon!.Verb)`. That is the item's own verb, a non-null `string` (`WeaponDefinition.cs:84`); W 21.1 rule 1 makes it equal the family's. It returns null when:
  - the verb is null;
  - its wave is inert (`Waves.IsInert(verb.Wave)`);
  - the attack's delivery is not in `verb.Modes` (Melee and Reach → `VerbDelivery.Melee`; Throw → `Thrown`; Launcher → `Launcher`);
  - the user's `Rank == UnitRank.Minion` and `Weapons.InertOnMinion(verb)`.

  Otherwise it returns `verb`.

  `Plan` passes its frame's `Trained`/`Strained` and sets `AttackPlan.Verb`. The preview copies the id. In `Contests.PrepareAttack` (:47-58), add the comment `// M1-17: verb.pry ignores the target's shield bonus and Interpose (W 7.1); no M1 unit has either.`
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
- the miss is not denied. **Denied** means `Contests.ResolveAttack(preWindow, roll).Hit`: the roll would have hit the setup before the reaction window. `preWindow` is `plan.Setup` in `ResolveWeapon` and `frame.Setup` in `DecideWeapon`. This is W 7.6's test exactly: a natural 1 never hits, so it never denies, and a natural 20 never reaches the miss branch.

The Strength gate reads Strength with conditions included, while Strained reads it without (W 10.1). A Strength-1 hero under a −1 Strength condition is therefore not Strained, and its verb is on, but the gate reads 0, so there is no Graze. A profile at Strength 0 has no Graze because it is Strained (its verb is off), not because of the gate.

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
  | a miss on the hero's next own turn (`ExploitTests` :96 pattern) | Graze fires again |
  | an opener that Grazes, then the hero's first round-1 attack misses | Graze fires again (a different `TurnId`) |
  | natural 1 (`SeedWhere`) | Graze fires |
  | a minion target | no Graze, no key |
  | untrained hero | no Graze (the verb is off) |
  | Strength 1 greatsword | Graze 1 |
  | Strength 1 hero under a −1 Strength fixture condition (`ContestKit.Def("test.weak", "condition", ContestKit.Add(StatIds.Number(Ability.Strength), -1))`, added to the rules' effect records) | `plan.Verb` is `verb.graze` (not Strained), but on a miss: no Graze, no key, and no preview line |
  | a profile greatsword (`MonsterStrike`), monster Strength 2 | Graze 2 |
  | the same profile at monster Strength 0 | no Graze (Strained, so the verb is off) |
  | hit | no Graze |
  | a `ShieldWard` that turns a pre-window hit into a miss | no Graze |
  | a ward taken on a roll that missed before the window | Graze fires |
  | a suspended-and-resumed miss | the same result as with no ward, defined below |
  | a monster's profile greatsword (Strength 2) misses `s.Hero` (Hp 1, `Guarded`), and its Graze drops the hero to 0 | events end `DamageRolled`, `DamageDealt`, …, `RunEnded` last; no `VerbFired`, no `AbilityResolved`; the key is written (it was marked before the damage) |
  | the hero's Graze kills the last foe | `DamageRolled`, `DamageDealt`, `UnitDied`, then `VerbFired("verb.graze", hero, [foe], Applied)`, then `AbilityResolved`, then the fight ends exactly as an ordinary killing hit ends it today |

  **Ward rows** use the `WeaponFrameTests.Scene` shape:
  - H at (0,0) with a greatsword at Strength 2;
  - ally A at (1,0) holding `ShieldWard` with AskMe, its AC set through `AcId`;
  - a `ToughFoe` out of reach.

  The attack targets A. Seeds come from `SeedWhere` with predicates on `Rolled`:
  - the deny row: a pre-window total in [AC, AC+1], so the ward's bonus turns the hit into a miss;
  - the allow row: a total below AC.

  The baseline is the same scene with A not holding `ShieldWard`. "The same result" means three things, compared with the baseline:
  - `asked.Events` followed by `answered.Events`, with `DecisionRequested`, `DecisionResolved` and `ReactionTaken` removed, equals the baseline's events, compared with `Describe` (`MonsterAttackTests.cs:494`);
  - every unit's HP is equal;
  - the hero's `LastUsed` is equal.

  In `WeaponPreviewTests`:
  - Replace each `.Single()` on `AttackRolled`/`DamageRolled` with a filter by target: `r.Events.OfType<DamageRolled>().FirstOrDefault(d => d.Target == F)` for the primary.
  - **The miss branch** (:272-283): a Graze line exists iff the miss is followed by exactly one `DamageRolled` on F whose parts equal `line.Parts`, then a `DamageDealt` whose `Total == Damage.Resolve(c.Rules, c.S, F, roll).Total`, then `VerbFired(verb.graze, H, [F], Applied)`. With no Graze line, there is no `DamageRolled` on a miss, as today.
  - **Add `Graze_preview_is_exact`.** For a greatsword hero at Strength 2 against a set AC, `Verbs` has one line, with:
    - `Verb` `verb.graze`;
    - `Second` null;
    - `Chance` = P(miss);
    - parts `[flat 2]`;
    - `ExpectedDamage` = P(miss) × the mean dealt.

    P(miss) = (faces − hits) / faces from `AbilityUse.AttackFaces(plan.Setup)` (hits include crits). Check against brute force: `PreviewKit.Mean(rules, s, t with { Target = F, Parts = line.Parts }, false)` times the exact chance.
  - **Extend `Weapon_preview_odds_are_exact`** to check every generated Graze line against brute force the same way.
  - **`The_property_covers_every_kind`:** add a `graze` flag (some case raised `VerbFired` for `verb.graze`) and assert it. If no generated case Grazes, add seeds or a fixed case. Do not weaken the assert.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "FullyQualifiedName~GrazeTests|FullyQualifiedName~WeaponPreviewTests"`. Expected: FAIL.
- [ ] **Step 3: Implement.**
  - `Struck` gains a `ContestSetup preWindow` parameter.
  - On a miss, apply the rules above before returning.
  - The preview adds a Graze line when `GrazeFlat` is not null. Its chance is P(miss) on `plan.Setup`: the preview models no window, so every miss qualifies. Its parts are `[new DamagePart(type, 0, 0, flat)]`, and its expected damage reuses the private `Expected(rules, paid, unit, parts, normal, crits: 0, faces)` (`Preview.cs:~149`), the same code path as the primary's.
  - `WeaponTargets` always passes `Verbs` (`[]` when there is no line), so a built preview's `Verbs` is never default.
- [ ] **Step 4: Check the `MonsterAttackTests` greatsword rows.** Expect no change: every greatsword profile there is at Strength 0 (Strained, verb off) or only hits. Confirm this, and re-pin only a row that fails, changing only its expected events or HP, with the comment `// M1-16c-1: a greatsword miss now Grazes (W 7.1)`.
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

### Task 6: Skewer at W 7.5 step 12 (resolution)

W 7.1 Skewer, W 7.6, W 7.5 steps 12 and 15; owner answer 4.

**Files:**
- Modify: `src/Core/Abilities/Resolution.cs`:
  - `LandWeapon` (:865-882) and its callers `Struck` (:856) and `ContinueOnHit` (:~291);
  - the new `Skewer.SecondOf` in `src/Core/Combat/Skewer.cs`.
- Test: create `tests/Core.Tests/SkewerTests.cs`
- Test: confirm `MonsterAttackTests` (light crossbow profile rows near :377-414), `WeaponLoadingTests` and `WeaponFrameTests` (:199-221)

**Interfaces:**
- Consumes:
  - `Skewer.NextSquare` and `Skewer.SecondaryEligible` (Task 5);
  - `AttackPlan.Verb` (Task 3);
  - `Spent`, `MarkUsed`, `TurnKeys.Skewer` and `VerbFired` (Task 2).
- Produces:
  - `internal static UnitId? Skewer.SecondOf(RulesContext rules, GameState s, UnitId user, GridPos anchor)`: the unit on `NextSquare(user's square, anchor)` when the line reaches one, else null. Task 7's preview shares it.
  - `LandWeapon` takes `AttackResult result` in place of `bool crit` (crit = `result.Crit`). `Struck` passes its `result`, and `ContinueOnHit` passes the result it rebuilds from the frame's post-window setup and roll.

**`SecondOf` returns null when the next square is any of these, tested in this order:**
1. not walkable, or off the map: `!s.Map.IsWalkable(next)`. Check the exact map query at HEAD; it must cover both the edge and walls.
2. not seen: `!Sight.CanSee(s.Map, userPos, next)`.
3. empty: `s.UnitAt(next)` is null. Use the state's unit-at-square query at HEAD.
4. held by a unit of the user's faction (an ally).
5. held by a unit with `cond.hidden`. This is a **lead's call**: such a unit counts as unseen, so the line leaks no knowledge. The declined alternative was to hit it, as W 7.6's square-sight test literally allows, and end its Hidden. Use the same Hidden test `Resolution.Searched` uses.
6. held by a unit that is not `SecondaryEligible`.

**Step 12 in `LandWeapon`:**
1. Record `int mark = events.Count` before `Land`.
2. After `Land`, and before `ExploitApplied`, the anchor is:
   - `s.FindUnit(target)?.Pos` (its square after step 10);
   - otherwise the `At` of the `UnitDied` with `Unit == target` among the events added since `mark`;
   - otherwise there is no step 12.
3. Step 12 runs iff all of these hold:
   - the run has not ended;
   - the user is present;
   - `plan.Verb` is `verb.skewer`;
   - `!Spent(s, user, TurnKeys.Skewer)`;
   - `SecondOf` gives a unit.
4. When it runs:
   1. `MarkUsed(TurnKeys.Skewer)`. The key is spent when the line reaches an eligible unit, hit or miss (a lead's call).
   2. The second unit is hit iff `result.Roll.Kept == 20 || result.Total >= Contests.PrepareAttack(rules, s, user, second, plan.Spec, plan.Strained || plan.RangedInMelee).Target`. That is the same roll's total, so no new d20 is drawn. AC2 is read after the landing, which equals the paid AC in M1.
   3. On a hit: roll `[new DamagePart(plan.Source.Type, plan.Source.Die.Count, plan.Source.Die.Sides, 0)]`, never a crit (weapon dice only: no ability term, no Exploit, no Precision). Raise `DamageRolled`, then `Harm.Deal` and its events.
   4. If the run has not ended, raise `VerbFired("verb.skewer", user, [second], Applied or Missed)`.
5. Then `ExploitApplied` as today, if the run has not ended.

**Lead's call:** the second unit gets no `AttackDeclared` and no `AttackRolled`. W 7.5 step 12's "re-enters the pipeline at step 2" is read as applying to Cleave only, since Skewer reuses the step-4 roll and W 7.6 gives it no window. `VerbFired.Result` carries the hit or miss. It also gets no window, no step 7, no verb and no effects.

- [ ] **Step 1: Write the failing tests** in `SkewerTests`.
  - **Weapons and maps.** Three weapons: a spear in melee at distance 1, a spear thrown at distance 3, and a light crossbow at distance 4. Maps come from `GridMap.Parse`, with `#` for walls.
  - **Rolls.** `SeedWhere` forces the primary hit; `PlainHit`, `Exposed` and `Guarded` set the second unit's AC. Compare `VerbFired` field by field (Global Constraints).

  | Case | Expected |
  |---|---|
  | foe behind the target, its AC met | after the primary's `DamageDealt`: `DamageRolled` for the second (one part, the weapon's dice, flat 0), its `DamageDealt`, `VerbFired("verb.skewer", hero, [second], Applied)`, then `AbilityResolved`; key written |
  | foe behind, its AC not met | no damage; `VerbFired(..., Missed)`; key written |
  | natural 20 on the primary, second foe `Guarded` beyond the total | the second is hit; dice not doubled |
  | next square empty / a wall / the map edge / an ally / a Hidden foe / a foe missing from `Combat.Order` | no second events, no `VerbFired`, no key |
  | a knight's offset whose next square the attacker cannot see past a wall corner (light crossbow) | no second events, no key. First assert the precondition: `Sight.CanSee(map, hero, target)` is true and `Sight.CanSee(map, hero, next)` is false |
  | the non-participant row | first assert `!s.Combat!.Order.Contains(u)` |
  | a second Skewer in the same turn: spear in melee, `WithAttacksPerAction(2)` (the crossbow's Loading would refuse a second shot) | none |
  | Skewer on the hero's next own turn | fires again |
  | an opener Skewers, then the hero's first round-1 attack hits | fires again |
  | the primary dies to the hit | the line runs from the square it died on; the second is hit |
  | a monster's Skewer profile (light crossbow) hit kills the hero and ends the run | `RunEnded` last; no step 12 |
  | the primary missed | no Skewer |
  | Exploit and Skewer: light crossbow, a Dexterity +3 hero given `KeenId`, Exploit unspent | order: primary `DamageDealt`, Skewer's `DamageRolled`/`DamageDealt`, `VerbFired` (Skewer), `ExploitApplied`, `AbilityResolved` |
  | untrained (`WithUntrainedUnits`) | no Skewer. Strained cannot occur with a Skewer weapon in M1 (strengthClass none); Task 3's greataxe row covers the Strained gate |
  | a suspended-and-resumed hit (spear; ward scene as in Task 4, with an enemy `Foe` at (2,0) behind ally A as the primary) | the same result as the baseline, as Task 4 defines it |
  | a party hit suspended at step 7 (`WeaponFixtures.OnHitFixture` + its pool), declined and taken | Skewer fires with the frame's roll, after the `onHit` effects and before `ExploitApplied`; apart from the decision events, the events equal a run with no `onHit` ability |
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter FullyQualifiedName~SkewerTests`. Expected: FAIL.
- [ ] **Step 3: Implement** `SecondOf` and step 12.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. `MonsterAttackTests`, `WeaponLoadingTests` and `WeaponFrameTests` should need no change, because their next squares are empty. If a row fails, change only its expected events, with the comment `// M1-16c-1: Skewer (W 7.1)`. `WeaponPreviewTests` may now fail on Skewer cases. If so, filter its `DamageRolled`/`DamageDealt` reads to the primary target here (the Task 4 pattern) and leave the preview line to Task 7. Expected: PASS.
- [ ] **Step 5: Commit**: "M1-16c-1: Skewer at W 7.5 step 12".

### Task 7: Skewer's preview line and its box-3 rows

W 7.2 rule 7, box 3.

**Files:**
- Modify: `src/Core/Abilities/Preview.cs` (the Skewer line)
- Test: modify `tests/Core.Tests/WeaponPreviewTests.cs` (`Generate` :104-210; `Preview_equals_resolution`; `Weapon_preview_odds_are_exact`; `The_property_covers_every_kind` :376-433)

**Interfaces:**
- Consumes: `Skewer.SecondOf` (Task 6), `VerbPreview` (Task 4).

The line is added when `plan.Verb` is `verb.skewer`, `!Spent(paid, user, TurnKeys.Skewer)`, and `SecondOf(rules, paid, user, the target's current square)` gives a unit U. It has:
- `Verb` `verb.skewer`;
- `Second` U;
- `Chance` = the sum, over d20 faces, of P(face) × [primary hit] × [U hit]:
  - the primary hits iff the face is 20, or it is not 1 and `total >= AC1`;
  - U is hit iff the face is 20 or `total >= AC2`;
  - advantage and disadvantage use face pairs, as `AbilityUse.AttackFaces` does;
- parts `[dice only]`;
- `ExpectedDamage` = Chance × the mean dealt to U (via `Expected`).

Before step 12, the primary has not moved in any M1 attack, so the target's current square is the anchor. **Lead's call:** the preview does not model a run end, so a hit that would end the run still shows the line.

- [ ] **Step 1: Write the failing tests.**
  - **`Skewer_preview_is_exact`** (spear, light crossbow; a second unit at a set AC). Compare the fields one by one. Check against brute force: `PreviewKit.Mean(rules, s, t with { Target = U, Parts = line.Parts }, false)` times the exact joint chance, capped at `MaxOutcomes` 100_000.
  - **Box-3 stop rows.** The empty, wall, map-edge, unseen, ally, Hidden and non-participant scenes from Task 6 each produce no Skewer line, and each asserts the same preconditions as in Task 6.
  - **`Generate` gains a trailing draw** after all its existing draws:

    ```csharp
    bool behind = rng.Next(2) == 0;
    int behindAc = 6 + rng.Next(17);
    ```

    When `behind` is set and `Skewer.NextSquare(heroPos, targetPos)` is in bounds and walkable:
    - add `Foe(4, next.X, next.Y)` with its AC set to `behindAc` through the `AcId` effects;
    - include unit 4 in the `InFight` order (`InFight(s, H, F, X?, U4)`), so it is a participant.

    Opener cases roll one more initiative d20 per added unit (`Initiative.cs:47`), so their attack d20 moves. Re-check the existing coverage flags, and add seeds if one flips.
  - **`Preview_equals_resolution`:** on a hit, a Skewer line with `Second = U` exists iff resolution raises `VerbFired(verb.skewer, H, [U], _)`. Its result is `Applied` iff `result.Roll.Kept == 20 || result.Total >= Effects.Number(c.Rules, c.S, U, "armourClass")`. On `Applied`, the `DamageRolled` on U has parts equal to `line.Parts`, and its dealt total equals `Damage.Resolve` on U.
  - **`Weapon_preview_odds_are_exact`:** check every generated Skewer line against brute force.
  - **`The_property_covers_every_kind`:** add the flags `skewerApplied`, `skewerMissed` and `skewerStopped` (a Skewer weapon hit with a unit placed and no `VerbFired`), and assert each. If a flag fails, add seeds or fixed cases. Do not weaken the assert.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter FullyQualifiedName~WeaponPreviewTests`. Expected: FAIL.
- [ ] **Step 3: Implement** the Skewer line in the weapon preview.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: PASS.
- [ ] **Step 5: Commit**: "M1-16c-1: Skewer's preview line and box 3".

### Task 8: Owner notes, roadmap and issue text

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
    - `AttackPlan.Verb` reports any non-off verb, whatever its trigger;
    - Graze's `VerbFired` at the end of step 6;
    - Skewer spends its key on reaching an eligible unit, hit or miss;
    - a Hidden or non-participant unit stops Skewer (with the declined alternative);
    - Skewer raises no `AttackDeclared` or `AttackRolled` for the second unit;
    - the preview does not model a run end;
    - Pry does nothing until M1-17.
  - Cite W 7.1 (not a lead's call): Graze deals the Strength modifier only when it is positive. For a monster, that is its own Strength (W 15.2).
  - What players see: a greatsword miss can still deal Strength damage. A spear, thrown spear or light crossbow hit also damages the foe behind the target if the same roll beats that foe's AC, even when the first target dies.
  - Correct "Topple is the first real Prone source": `act.shove_prone` already applies Prone, so Topple will be the first **verb** Prone source.
- [ ] **Step 2: Roadmap.**
  - Split the M1-16c bullet into 16c-1 (this plan, linked) and 16c-2, with the owner answers.
  - Write the split of the carries explicitly:
    - Steps 6 and 12 (Skewer) are built in 16c-1. Steps 9 and 10, and step 12's Cleave, remain for 16c-2.
    - Provisional fields: `modes`, `strengthOnly`, `oncePer` and `effectKinds` are read or settled in 16c-1. `ownTurnOnly`, `previewHint`, `verbSourcedMove` and `optional` stay for 16c-2.
    - `hook` ids, OQ ruling 3's kinds, `VerbFired`, Graze, Skewer test 19 and SK-2, and the untrained verb-off half are built.
    - B11: the `SecondaryEligible` seam is built; the guard is carried to M1-35.

    Keep the unbuilt halves as open carries under 16c-2.
  - Add carries:
    - **M1-16d:** when `Resolution.Opportunity` and Receive run through `WeaponAttack`, Graze, Skewer and Exploit apply on them (W 7.2 rule 3). Test rule 10: a Graze or Skewer spent on the wielder's own turn fires again on an opportunity attack in another unit's turn. `VerbOf` gains a reaction input, so Topple (`conditionsUsed`), Aim and Lunge (`ownTurnOnly`) are off on reactions.
    - **M1-16c-2:** test 18's Skewer-after-push half: a fixture push of 1 plus a spear, with the line running from the pushed square. This pins owner answer 4's "after step 10".
    - **M1-17:** extend the existing Pry carry (RM:~1184) to "Pry against the shield bonus and Interpose, including the AC of Skewer's second unit (W 7.6), with Pry's preview line and box-3 row".
    - **M1-22:** verbs on `natural.*` and profile item attacks follow W 15.2 as built here (an item's verb; none for natural). The preview also tells an inert-on-minion verb, shown greyed per W 15.2, apart from an off verb.
    - **M1-35:** the boss-group guard in `Skewer.SecondaryEligible`. When not every unit joins a fight, `SecondaryEligible` must give the same answer on the combat-start view (`Combat` null) as at `BeforeRound1`, or an opener's Skewer preview and its resolution disagree.
    - **M2:** room terrain (W 7.6: Tall pieces stop Skewer's line; Low pieces, Furnishings and hazards never do), and riders (W 7.2 rule 9's at-will rider bound on Skewer's second unit, and its weak-target rider).
  - Add a W 21.2 "M1-16c-1's share" line: tests 19 and 26, and the 16c-1 halves of 5 and 18 (bounds and order for Graze and Skewer), with the test names. Box 3 for Graze and Skewer goes to `WeaponPreviewTests`.
- [ ] **Step 3: Run** `dotnet test Dungeon.sln` (docs only; still green).
- [ ] **Step 4: Commit**: "M1-16c-1: docs, owner notes and roadmap carries".
