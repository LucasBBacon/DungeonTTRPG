# M1-16b-2 Weapon Attack Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the weapon attack and all M1-16b state: `turnId` and the per-unit last-used turn ids, the open Attack action, the derived Attack ability `act.attack` with its mode input, the shared weapon-attack builder (targeting, ability choice, parts, Exploit, Precision, Strained, ranged in melee, Loading), the `onHit` step-7 pending decision, the monster-attack profile seam with `natural.*` attacks, and the preview-equals-resolution property for every shipped weapon. One save bump (15 to 16) and one rules bump (12 to 13).

**Architecture:** One builder, `src/Core/Abilities/WeaponAttack.cs`, has two stages. `Ready`/`Source` (no paid state, no draw) serve `Targetable`. `Plan` (the paid state, per target) serves `Preview`, `ResolveTarget` and every resume. Preview and resolution read the same paid state and the same builder. The step-7 suspension reuses `GameState.Resolution`/`AbilityFrame` with a new `DecisionKind.OnHit`. Test seams (attacks per action, actions per turn, weapons tuning, monster profiles) live on `RulesContext` in one private record. Nothing in the seams is saved.

**Tech Stack:** C# 12, .NET 8, xUnit. Deterministic core: the DUN001–DUN012 analyzers apply. Godot client (`dungeon-ttrpg/`) for two small switch edits.

**Spec:**
- The binding record is `docs/superpowers/specs/2026-12-09-m1-16b-rulings-design.md` (REC): rulings 1–6; code rows WA-13, WA-14, WA-17 (callers), WA-23, WA-33, WA-38, WA-51, WA-52, WA-53 (the runtime part-list half), WA-54 and WA-55; lead's calls 1–17 (call 18 is M2-22's, no 16b-2 work). Every REC document row (WA-1..WA-12, WA-15, WA-16, WA-18..WA-32, WA-34..WA-37, WA-39..WA-43, WA-45..WA-50, WA-57..WA-61) is already applied at HEAD.
- The rules are in `docs/superpowers/specs/2026-11-17-weapons-design.md` (W): 6.2–6.6, 7.5 steps 1–15, 9.1–9.4, 10.1, 13, 15.1, 17.10, 20.3 and 21.2. The ability resource model is AB: 7.1 (the `onHit` row, AB:433; the open Attack action, AB:450-456) and 14.3.
- The roadmap is `docs/roadmap/m1-vertical-slice.md` (RM): the M1-16b entry (RM:832-848) and its carries (RM:901-962). The W 21.2 tests assigned to 16b are 1, 2, 3 (its "by band, once per turn" half), 4, 8, 9, 10, 11, 12, 13, 15, 16, 22, 23 (its Exploit half), 25 and 27 (runtime halves where 16a/16b-1 built the pure half), plus box 3 for the attack.
- Survey notes (line numbers at HEAD `4cbc4d9`, branch `m1-16b2-weapon-attack`) back every file:line below.

## Owner answers that bind this plan (2026-12-09)

1. **One PR for all 16b state, one save bump and one rules bump.** 16b-1 shipped the pure and loader half with no save change. 16b-2 carries `turnId`, the open Attack action, `act.attack` and the `onHit` decision under save 16 and rules 13 (REC:400-404).
2. **The step-7 `onHit` choice is offered on an opener** as a pending decision (the opener is the striker's own turn). The before-round-1 check widens to the new kind. Fixture-only in 16b (RM:959-961).
3. **AI scoring of improvised and unarmed attacks is M1-23's.** The carry exists at RM:1379-1380. 16b-2 makes both modes legal and previewable and adds no duplicate carry.
4. **Settled without the owner:** a `natural.*` attack never takes Exploit, even when its record declares Dexterity. The Exploit gate tests the `natural.` id prefix, not the roll ability (REC:97-98).
5. **New, 2026-12-09: `act.attack` may target any unit, allies included.** Its target spec omits `who`, as `act.shove` does. Out of combat, `combatOnly` still refuses an attack on an ally (`NotInCombat`: it opens no fight).

**Owner answers of 2026-12-09 on the step-7 choice (plan calls 18 and 19):**
- **Party only for now.** Only party users are asked the own-turn step-7 `onHit` choice. A foe's own-turn step 7 is skipped (`never`) until M1-23's scorer answers it. Ruling 4 and WA-25 name no faction; this is the owner's narrowing for M1, and Task 20 adds the M1-23 carry "the scorer answers a foe's own-turn step-7 `onHit` choice".
- **One per hit.** At most one `onHit` ability is taken per hit, offered in ordinal id order. Recorded as provisional in the README; M1-16e and M1-20 reread it (Task 20 carries).

## Global Constraints

- **Versions: one save bump and one rules bump, both in Task 2.**
  - `Snapshot.CurrentVersion` 15 → 16 (`src/Core/Persistence/Snapshot.cs:82`). The command log shares it (`CommandLog.cs:61`), so every recorded version-15 save and log is refused.
  - `RulesVersion.Current` 12 → 13 (`src/Core/Run/Versions.cs:33`).
  - Task 2 writes the v16 history line (Snapshot.cs:56-81, house style: "v16 (M1-16b-2) adds …; version 15 (M1-15b) added …") and the version-13 summary sentence (Versions.cs:19-32).
  - Tasks 3, 5, 9, 15 and 16 change the format. Each one **extends the v16 history line in place** and changes no version literal.
  - Tasks 4, 13, 14, 17 and 18 change behaviour. Each extends the version-13 sentence in place.
  - `GenVersion.Current` stays 1. `ContentHashes.GenContent` must not move.
- **Content hashes** regenerate in Tasks 6 and 7, with `dotnet run --project src/Sim -- content-hashes`. Never hand-edit `ContentHashes.g.cs`. From Task 8 on, running it must leave `git diff --exit-code src/Core/Content/ContentHashes.g.cs` at exit 0. `dotnet run --project src/Sim -- stream-handles` never changes anything.
- **Format rules.**
  - New positional parameters are trailing optionals with defaults (`UseAbilityCommand`, `AbilityFrame`, `TurnBudget`, `Unit`, `GameState`, `AbilityDefinition`, `TargetPreview`, `InFlight`, `Resolution.Use`, `Targetable`, `CheckTarget`, `Preview`, `Pay`), so every existing call site compiles unedited.
  - New save fields are appended at the next `JsonPropertyOrder`. They are `JsonRequired` and written as `null`/`false` where absent. The log's `attackMode` is written only when set.
  - `TurnBudget` stays a `readonly record struct` of scalars: `Turns.cs:254` compares with `!=` and `Turns.cs:333-334` with `== default`.
  - Where a test edits JSON with `Replace` and then expects `Throws`, add `Assert.Contains(find, json)` before the `Replace`, so a silent no-op cannot pass.
- **Never key on `Faction.Enemy`** (lead's call 13). Enemies hold no items (`GameState.cs:808-821`). Faction tests are limited to three: the existing party-only reaction ask (AB 7.3), the new onHit party-only rule (plan call 19, owner answer 2026-12-09), and `HostileAdjacent`'s other-faction test (W 9.2 "hostile", as `AbilityUse.SeenByEnemy` at `AbilityUse.cs:540`).
- **`AttackDeclared`, `ExploitApplied` and steps 7+ run only on the `weaponAttack` path.** `AttackResolve` records are untouched, so every existing event-sequence pin stays green unedited.
- **Goldens:** none moves. These stay green unedited: `OpenerTests.cs:237-256` (`Seed7OpenerD20 = 3`), `CombatScenarioTests.cs:200-221`, `DamageReplayTests.cs:60-95`, `ContestReplayTests.cs:95-104` and `DecisionTests.cs:54-73`. If one moves, stop: the `turnId` raise must draw nothing.
- **Analyzers.**
  - No floats, `Random` or clocks.
  - No `Dictionary` or `HashSet` enumeration.
  - Sorts need `[TotalComparer]`. This plan sorts nothing: inputs that must be sorted are checked, not sorted.
  - Signed `/` and `%` go through `IntMath`.
  - Arithmetic is `checked`.
- **Commits.** Every commit message ends with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Verification commands** (run all four at the end of every task):
  - `dotnet test Dungeon.sln`;
  - `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` (0 warnings);
  - `dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj`, which must report `error DUN001`;
  - `dotnet run --project src/Sim -- content-hashes && git diff --exit-code src/Core/Content/ContentHashes.g.cs`, which must exit 0 after the task's own regeneration is committed.
- **Intended `NotSupportedException` paths.** These are deliberate, so reviewers should expect them:
  - From Task 7 to Task 10, `AbilityUse.Targetable` (and so `CheckTarget` and `Preview`) throws `NotSupportedException("weapon targeting is built in M1-16b-2 Task 10")` for a `weaponAttack` ability.
  - From Task 10 to Task 12, `Preview` throws `NotSupportedException("the weapon preview is built in M1-16b-2 Task 12")` once `Targetable` accepts a weapon attack.
  - From Task 7 to Task 13, `Resolution.Use` throws `NotSupportedException("weapon resolution is built in M1-16b-2 Task 13")` for a `weaponAttack` ability.
  - From Task 13 to Task 15, a weapon attack whose `AttackRoll` window returns an `askMe` candidate throws `NotSupportedException("suspending a weapon attack is built in M1-16b-2 Task 15")`. Fired wards work from Task 13.
  - From Task 10 to Task 18, `WeaponAttack.Ready` returns `InvalidOption` for a `natural.*` id or a record with `DeclaredAbility`. Task 18 replaces this with the profile branch.
  - From Task 16 to Task 17, nothing raises an OnHit decision. `Engine.ApplyAnswer` gains its OnHit arm in Task 17, so until then a hand-built OnHit decision is answered with the existing unsupported-kind throw.
  - `Resolution.Prepare` throws `InvalidOperationException` for a `weaponAttack` ability **permanently** (plan call 24).
  - No shipped unit holds `act.attack` in any scenario before Task 13.

## Plan-level calls

Each call gives its recommendation first, then its source. "DECISION" marks a call the rulings do not settle.

1. **Input to `AttackKind`.** The new enum is `AttackKind { Melee, Reach, Throw, Launcher, Improvised, Unarmed }`; 16c and 16d append. The mapping:
   - a melee input with a `Range` weapon is `Launcher`;
   - a melee input at distance ≥ 2 is `Reach`;
   - the haft strike is `Improvised`, with `Haft` true;
   - a profile (always the `Melee` input) follows the same mapping: an item with `Range` is `Launcher`, distance ≥ 2 is `Reach`, otherwise `Melee`; a natural attack is `Melee` at distance 1 and `Reach` at distance ≥ 2, with `Natural` true.

   `AttackMode` stays the closed four-value input (16b-1 plan call 5). Tasks 10 and 18.
2. **Pike at distance 1.** Both the `melee` and the `improvised` input give the haft strike automatically (lead's call 10). `TooClose` comes only from a `MinReach ≥ 2` weapon whose family has no `haftStrike`. No shipped weapon is one: that case is a `RepositoryWith` fixture (call 29). Task 10.
3. **The mode input.**
   - A null mode on a `weaponAttack` means `Melee`. It is normalised once, in `Resolution.Use` and in `Preview`.
   - In `Targetable`, straight after `Usable`, in this order: (1) a non-null mode that is not a defined `AttackMode` throws `ArgumentOutOfRangeException(nameof(mode))`; (2) a non-null mode on a non-`weaponAttack` ability is `InvalidOption`. Both run before the weaponAttack `NotSupportedException` (Tasks 7 to 10).
   - There is no silent fallback to unarmed. A weaponless `melee` is `NoWeapon` (WA-4).

   Task 9.
4. **DECISION O1: the refusal order.**
   - `Usable`: UnknownUnit, UnknownAbility, the profile `InvalidOption`s (Task 18), ReactionOnly, OnHitOnly, NotYourTurn, Payable.
   - `Targetable`: the undefined-mode throw, then the mode `InvalidOption` (call 3); `NoWeapon`; `LoadingSpent`; shape `InvalidTarget`; per named unit, `TooClose` then `OutOfRange`; `NoLineOfSight`; `TargetHidden`; `NotInCombat`; the M1-14a refusals.

   `NoWeapon` and `LoadingSpent` are target-free and cost-like (AB 14.3 step 2), so they come before shape. They never grey the bar: `CheckUsable` stays mode-free, because unarmed is always legal. Tasks 10 and 18.
5. **`act.attack` omits `who`** (owner answer 5). It also has `combatOnly: true`. Task 7.
6. **The `weaponAttack` record shape** (lead's call 1):
   - `range` is forbidden: the loader refuses it and stores `Range = 0`, and `AbilityRules` requires `Range == 0`;
   - `count` is 1, there is no `resolve` and no hook;
   - the cost is `attack`, `action` or `bonus`;
   - stored damage parts, effects and forced movement are allowed (they follow part 0 and Exploit);
   - the declared ability is Strength or Dexterity only.

   **Departure** from REC lead's call 1 / WA-13 ("target spec allowed"), made because M1 has no multi-target or ranged weaponAttack content. Stored dead data is refused now, and widening later needs no save change. Flagged to the owner in the README notes (Task 20), with an M1-19 carry to lift `AbilityRules.CheckWeaponAttack` rules 4-6 when a class weaponAttack ability needs its own target spec. Task 7.
7. **Names.**
   - The record field is `AbilityDefinition.DeclaredAbility` (JSON `ability`).
   - The frame field is `AbilityFrame.AttackAbility`: the chosen or declared roll ability.
   - The command field is `UseAbilityCommand.Mode`. The log and frame JSON key is `attackMode`.

   Tasks 7, 9 and 15.
8. **The derived-part bound is checked twice** (lead's call 4):
   - at load, `CheckPreviewable([20d12 + MaxPartFlat, 20d12, ..stored])` (Task 7);
   - at build time, `CheckPreviewable(plan.Parts)`, which throws `InvalidOperationException` (Task 11).
9. **The ability choice** (W 6.2, lead's call 2, WA-45):
   - faces are scaled to 400 (k = 400 / Faces), and Hits include crits;
   - raw linear averages, with no min-1 clamp and no ladder (ruling 6), so a resistant target gives identical E;
   - Exploit counts only when unspent and the folded mode is Advantage;
   - ties go to Dexterity;
   - profile records and `pinned` resumes skip the choice.

   Task 11.
10. **Part order** `[part0, exploit?, ..record.Damage]`.
    - Every flat (the ability term and Precision) is on part 0.
    - Exploit is dice-only, with the same type and sides as part 0 (lead's call 3; W 7.5 step 8).

    Task 11.
11. **The open-action encoding** (ruling 5; lead's calls 15 and 16):
    - closed is `(AttacksUsed, AttacksAllowed) = (0, 0)`, and open is `1 ≤ used < allowed`;
    - `AbilityCostPaid.Charged` and `OpenerCharge.Charged` hold cost bits only: an opening attack has `ActionsUsed = 1`, and a continuing attack is `default`;
    - the opener closes the action before `MarkOpener` (and in `Preview` when the use opens a fight);
    - nothing is written at turn end (`StartTurn` resets the budget);
    - under `oneOf`, a continuing attack after a bonus action is refused (B9);
    - `TurnBudget.MaxAttacksPerAction = 4`.

    Tasks 3 and 4.
12. **Weapon ids in the budget:** two `int?` fields, `ActionWeapon` and `BonusWeapon` (WA-38, literally).
    - They are written only for a `Loading` weapon's **launcher shot** (`AttackKind.Launcher`). An improvised blow with a crossbow is not Loading-limited. This is a reading of W 9.3 ("at most one attack with that weapon per action") that REC lead's call 8 does not state: Loading limits shots, not blows made with the weapon. Listed in the README notes for the owner.
    - They are never checked against items at load.
    - `BonusWeapon` cannot refuse anything in M1 (`NoBonusActionLeft` comes first), so it is tested by round-trip and load check only.
    - With one stored id, a second Loading weapon in the same action overwrites the first (shoot X, swap sets, shoot Z, swap back, shoot X again needs N ≥ 4, a seam). That is acceptable while no M1 content has more than one attack per action with set swaps. M1-19 (Extra Attack) revisits it (a Task 20 carry).

    Tasks 3 and 14.
13. **`TurnId`** is a `long` on `GameState`, JSON order 30. It is raised in `Turns.FightReady` and at every `StartTurn`, a lost turn included. Its checks live in `GameState.CheckTurnIds`. **Departure (harmless):** `FightReady` also runs on `StartCombat` without an opener, so the raise also happens at a declaration with no opener; W 20.3 (and REC lead's call 5, WA-47) names only the opener. Only monotonicity matters. Listed in the README notes. Task 2.
14. **`lastUsed`:**
    - string keys from the closed set `TurnKeys.All = ["exploit"]` (W 20.3's verb keys are content ids, so a string);
    - absence means never used;
    - ids run `0..TurnId`;
    - never cleared;
    - spent iff an entry for the key has `TurnId == s.TurnId`.

    Task 5.
15. **Seams on `RulesContext`, in one private `Seams` record:** stop-short squares, untrained units, attacks per action, actions per turn, weapons tuning, monster profiles.
    - Bounds: attacks per action `1..TurnBudget.MaxAttacksPerAction` (4). Actions per turn have their own bound, `1..TurnBudget.MaxActionsPerTurn` (2, Onslaught's "one extra action", CL:1172-1173).
    - Profiles are keyed by `(unit, abilityId)`.
    - Seams are not saved. Fixture replays must use the same rules.

    Tasks 1 and 18.
16. **Spelling.** The log and the frame use lower-camel modes through `AttackModes` (`melee`, `throw`, `improvised`, `unarmed`; 16b-1 plan call 5). The frame's `attackAbility` uses PascalCase through `ParseEnum`. `DecisionKind` is written by name. Tasks 9 and 15.
17. **The frame.** Step 7 reuses `GameState.Resolution`/`AbilityFrame`, with no new state field. `Window` is nullable, and null only for OnHit. A Reaction frame holds the pre-window setup; an OnHit frame holds the post-window setup. Tasks 15 and 16.
18. **onHit.**
    - The option walk is `[0 decline, 1 take]` over held onHit-cost abilities in ordinal order, at most one per hit. **Provisional:** CL 8.3 (CL:1162) caps only Techniques at one per hit, and W 7.5 step 7 says "onHit charge properties" (plural), so a charge property may join a Technique on one hit. Reread in M1-16e and M1-20 (Task 20 carries).
    - It is offered on the user's own turn or on an opener. Off-turn it is `never` until M1-16d (lead's call 17; the carry exists at RM:1024-1027).
    - The spend raises `AbilityCostPaid(user, id, default, pools)`, with no second `AbilityUsed` or `AbilityResolved`.
    - The onHit record has no target, damage or forced movement: effects only, landing at W 7.5 step 11.
    - An opener's turn-pool spend is merged into `Unit.Opener.TurnPools`.

    Tasks 8 and 17.
19. **Only party users are asked the onHit choice (owner answer, 2026-12-09).** Ruling 4 (REC:197-200) and WA-25 (W:866-868) say "the user's own turn" and name no faction, so this is a departure from the ruling, not a gap it leaves open. M1 has no foe controller (M1-23), and AB 7.3 asks only the party (`Reactions.cs:76-79`). A foe's own-turn step 7 is skipped (`never`). Task 20 adds an M1-23 carry: "the scorer answers a foe's own-turn step-7 `onHit` choice". The load check (Task 16) and the gate (Task 17) implement it.
20. **Weapon steps 7+ only for `weaponAttack`**, never for `AttackResolve`. Task 13.
21. **The frame's weapon is always a held instance.**
    - A thrown weapon stays with the thrower (call 31), so `Weapon` names the main-hand instance of the active set, or null for unarmed and profile attacks.
    - The load check is structural only (`null or ≥ 1`).
    - Every continuation re-derives `Source` and requires `Source.Instance == frame.Weapon`, for every mode (no Throw exception). Otherwise it throws `InvalidOperationException`.

    Task 15.
22. **`ExploitApplied` has exactly W's fields** `(Source, Dice, DieSides, ViaAim)`, with no target: `act.attack` is single-target.
    - It is raised after `Land` iff `ExploitDice > 0` and `s.Ended is null`, even if the target died.
    - The `exploit` key is written only on a hit with `plan.ExploitDice > 0`, before `Damage.Roll`.

    Task 13.
23. **`AttackDeclared.Weapon` is the item record id** (`string?`): null for unarmed and `natural.*`, and `profile.Item.Id` for item profiles. The frame keeps the instance id. Task 13.
24. **Weapon attacks open the existing `ReactionTrigger.AttackRoll` window** (wards, ask-me). `Resolution.Prepare` throws for a `weaponAttack`, so any missed call site fails loudly. Tasks 7 and 13.
25. **Profiles** (lead's call 13):
    - the declared ability is required, except on `natural.*` (Strength by default); there is no choice;
    - `Melee` only, no auto-haft, no Loading;
    - Strained and training are judged by the item;
    - Precision applies to Dexterity launchers;
    - the flat comes from the profile, with no ability term;
    - `act.attack` never reads a profile.

    Task 18.
26. **Warnings.** The existing const `Weapons.StrainedReason` (`StrengthThreshold`, `Weapons.cs:21`) and the new const `Weapons.UntrainedReason` (`UntrainedWeapon`, doc `items`, no `CommandError`) ride in `WeaponAttackPreview.Warnings`. (`Weapons.StrengthWarning`, `Weapons.cs:166`, is a method; the preview reads `plan.Strained` instead of calling it.) They are never refusals (RM:963-966). Tasks 6 and 12.
27. **Client.**
    - `GameController.Play` gets quiet cases for `AttackDeclared` and `ExploitApplied` (WA-52).
    - `DecisionPanel` gets kind labels: ShrineBoon "Boon n"; Reaction and OnHit "Decline"/"Take". This also fixes today's "Boon 0/1" on reactions.

    Tasks 13 and 17.
28. **Precision on** is tested through `WithWeaponsTuning`. The loader's `precisionLaunchers.enabled` refusal stays (`WeaponsTuning.cs:217-225`). Tasks 1 and 11.
29. **Test infrastructure.**
    - The shared `WeaponFixtures` is built in Task 10 and `PreviewKit` in Task 19.
    - Weapons are real `item.weapon.*` records (`family.test.*` fixtures throw in `Weapons.FamilyOf`).
    - A fixture weapon that no M1 record matches goes through `ItemFixtures.RepositoryWith` (`tests/Core.Tests/ItemFixtures.cs:65-70`). It edits `items/items.json` or `items/families.json` and asserts the result loads. This covers the haft-less pike (TooClose) and the thrown rapier (a thrown, finesse, non-light weapon: WA-54).
    - The profile-pike `TooClose` case (Task 18) needs no edit.
30. **The off-turn step-7 guard** is tested by calling `Resolution.Use` directly (InternalsVisibleTo, `src/Core/CoreAssembly.cs:3`). Task 17.
31. **A thrown weapon stays with the thrower** (W 9.3, W:1104-1106: "The weapon stays with the thrower: no pickup and no count"). A throw moves no item, on a hit or a miss. This replaces the survey's ground-item proposal. Task 13.
32. **DECISION: a focus in the main hand gives `NoWeapon` for the `melee`, `throw` and `improvised` inputs.** Foci carry an `improvised` block (`WeaponRecordTests.cs:29`), but the focus bash is M2 (lead's call 10). No M1 focus item exists, so play does not change (REC:500). Task 10.

## Review Focus

1. **Preview and resolution drift.** The choice, the Exploit allowance, `TurnId`, Loading and the opener close must read the same paid state, and `Plan` runs before the draw. A window's change to `Setup.Target` never feeds back into the choice. `Continue` re-plans on the post-window state, and its `Setup.Mode` equality guard assumes no M1 ward changes a fold input (today's wards change only the setup and the reactor's budget). Pinned in Task 15 (`A_resume_with_a_swapped_weapon_throws`, and `The_resume_plans_what_the_preview_showed`: the resumed `ExploitDice` and parts equal the preview's), Task 12 (`WeaponPreviewBasicsTests`), Task 13 (`AttackDeclared.Ability` equals the preview's) and Task 19 (the property).
2. **A missed `Resolve` switch.** `Prepare` (an auto-land), `Odds` (counted as a save), `Decide`, `Continue` (throws) and `ResolveTarget` each need the weapon arm. Pinned in Task 7 (`Prepare_throws_for_a_weapon_attack`), Task 12 (odds kind `Attack`) and Task 15 (`Continue` on a weapon frame).
3. **Chained suspension.** A ward ask, then an onHit ask: `Continue` must stop on re-suspension and write `Harmful`. There is no `AbilityResolved` while a decision is pending, no double pay, no redraw, and no re-raised `AttackDeclared` or `AttackRolled`. Pinned in Task 17 (`A_ward_ask_then_an_onHit_ask_are_two_decisions`).
4. **Budget semantics.**
   - Scalar equality, and closed = (0, 0).
   - All four action writers close the open action, and the readers use the query.
   - The opener charge is closed, and `oneOf` refuses a continuing attack.

   Pinned in Tasks 3 and 4.
5. **Load validation gaps.** Every new field is refused when malformed. OnHit and Reaction frame checks are split. Before-round-1 is widened only for OnHit, and `CheckMoving` stays Reaction-only. Pinned in Tasks 2, 3, 5, 15 and 16.
6. **Version and pin churn.** About 16 test files carry version literals, plus JSON tails. A `Replace` that silently no-ops would pass a `Throws` test. Pinned in Tasks 2, 3, 5, 15 and 16 (the `Assert.Contains` guards).
7. **Profile seam leakage.** Watch for:
   - any `Faction.Enemy` test, or a faction test beyond the three in Global Constraints;
   - a profile read for `act.attack`;
   - `Weapons.Held` on enemies;
   - a natural record calling `Training.IsTrained` (it throws for null training) or getting Exploit.

   Pinned in Task 18.
8. **A thrown weapon stays held**, and Exploit is spent only by a Dexterity advantage hit. Pinned in Task 13.

---

### Task 1: The `RulesContext` seams record and the per-unit count queries (no behaviour change)

**Files:**
- Modify: `src/Core/Effects/RulesContext.cs`:
  - the primary ctor `:49-83` (seams set at `:81-82`);
  - the copy ctor `:85-111`, today `private RulesContext(RulesContext other, ImmutableArray<GridPos> stopShortSquares, ImmutableArray<UnitId> untrainedUnits)`;
  - `WithStopShortSquares` `:214-215` and `WithUntrainedUnits` `:225`;
  - the `Weapons` property `:249`, set from content at `:199` (`Create`) and `:78` (the primary ctor), and copied at `:106`.
- Modify: `src/Core/Combat/TurnBudget.cs` (constants only), `src/Core/Combat/Turns.cs` (two queries).
- Test: `tests/Core.Tests/TrainingTests.cs` (`The_untrained_seam_keeps_every_table`, `:77-~92`) and a new `tests/Core.Tests/RulesSeamTests.cs`.

**Interfaces:**
- Produces:
  - `private sealed record Seams(ImmutableArray<GridPos> StopShortSquares, ImmutableArray<UnitId> UntrainedUnits, int AttacksPerAction, int ActionsPerTurn, WeaponsTuning Weapons)`. Task 18 appends `ImmutableArray<MonsterAttackProfile> MonsterProfiles`.
  - One copy ctor, `private RulesContext(RulesContext other, Seams seams)`, keeping the "keep in step" comment.
  - `internal int AttacksPerActionSeam { get; }` and `internal int ActionsPerTurnSeam { get; }`. The primary ctor sets both to 1, and `Weapons` from content as today.
  - `internal RulesContext WithAttacksPerAction(int n)` throws `ArgumentOutOfRangeException` unless `1 ≤ n ≤ TurnBudget.MaxAttacksPerAction`.
  - `internal RulesContext WithActionsPerTurn(int n)` throws `ArgumentOutOfRangeException` unless `1 ≤ n ≤ TurnBudget.MaxActionsPerTurn`.
  - `internal RulesContext WithWeaponsTuning(WeaponsTuning tuning)` replaces `Weapons`.
  - `WithStopShortSquares` and `WithUntrainedUnits` keep their signatures and pass the other seams through.
  - `public const int MaxAttacksPerAction = 4;` and `public const int MaxActionsPerTurn = 2;` on `TurnBudget`.
  - `internal static int Turns.AttacksPerAction(RulesContext rules, GameState s, UnitId unit)` and `internal static int Turns.ActionsPerTurn(RulesContext rules, GameState s, UnitId unit)`. They return the seam values and are their only readers. The doc says M1-19 (Extra Attack) and M1-20 (Onslaught) replace them, which is why they take the unit. If an analyzer flags the unread parameters, discard them with `_ =`.

- [ ] **Step 1: Write the failing tests.**
  - Extend `TrainingTests.The_untrained_seam_keeps_every_table`, or add a sibling there, `Every_seam_keeps_every_table_and_every_other_seam`. Chain all five `With*` in two orders:
    - `WithStopShortSquares([P(1,1)]).WithUntrainedUnits([u]).WithAttacksPerAction(2).WithActionsPerTurn(2).WithWeaponsTuning(on)`, and the reverse order.
    - Each seam value survives the others.
    - `Assert.Same` holds for every table (`Inventory`, `FindFamily("family.dagger")`, `rules.Ability("act.shove")`).
  - `RulesSeamTests`:
    - `Default_counts_are_one`: `Turns.AttacksPerAction(rules, s, u) == 1` and `Turns.ActionsPerTurn(rules, s, u) == 1` on `ItemFixtures.Rules()`.
    - `Attacks_per_action_is_bounded` (`[Theory]` 0, 5 → throws; 1, 4 → ok).
    - `Actions_per_turn_is_bounded` (0, 3 → throws; 1, 2 → ok).
    - `The_tuning_seam_switches_Precision_on`: `rules.WithWeaponsTuning(WeaponsTuning.Default with { PrecisionEnabled = true }).Weapons.PrecisionAt(5) == 2`, while the original `rules.Weapons.PrecisionAt(5) == 0`.
- [ ] **Step 2: Run them and see them fail.** `dotnet test tests/Core.Tests --filter "FullyQualifiedName~TrainingTests|FullyQualifiedName~RulesSeamTests"`. They fail to compile.
- [ ] **Step 3: Implement.** Store the `Seams` instance in a private field. The properties read from it. The primary ctor builds `new Seams([], [], 1, 1, weaponsFromContent)`.
- [ ] **Step 4: Run the full suite and the verification commands.** Everything is green with no other edits.
- [ ] **Step 5: Commit.** "M1-16b-2: RulesContext seams record; attacks-per-action and actions-per-turn queries (WA-38)".

### Task 2: `GameState.TurnId`; save 15 → 16 and rules 12 → 13

**Files:**
- Modify: `src/Core/State/GameState.cs:142-166`: append `long TurnId = 0` after `FightCount` (`:166`), with a doc near `:135-137`. Add `internal static void CheckTurnIds(long turnId, ImmutableArray<Unit> units)`.
- Modify: `src/Core/Combat/Turns.cs`:
  - `FightReady` `:155-156`: `TurnId = checked(s.TurnId + 1)` on the state it returns;
  - `StartTurn` `:244`: beside `Phase + 1`;
  - docs at `:38-52`, `:139-145`, `:150-154` and `:220-221`.
- Modify: `src/Core/Persistence/Snapshot.cs`:
  - `StateDto` `[JsonPropertyName("turnId"), JsonPropertyOrder(30), JsonRequired] public long? TurnId` after `:549`;
  - write beside `:192`, read beside `:374` with `Need`, and apply in the `with` at `:401`;
  - call `GameState.CheckTurnIds(turnId, units)` beside `:380`;
  - the history comment `:56-81`, and the const `:82` → 16.
- Modify: `src/Core/State/StateDigest.cs`: `StateRecord` `BeginRecord(24)` → 25 (`:72`), and `w.Int64(24, s.TurnId)` after `:96`. Update the summary `:12-27`.
- Modify: `src/Core/Run/Versions.cs:33` → 13, with the summary sentence at `:19-32`: "Version 13 (M1-16b-2): `turnId` rises at each turn start and once at combat declaration; …".
- Modify (literal moves; nothing else in these tests changes):
  - `"version":15` → 16 in:
    - `AbilityShapeTests.cs:357`;
    - `AskMeTests.cs:429`;
    - `CombatStartTests.cs:311,332`;
    - `CommandLogTests.cs:16`;
    - `DisengageTests.cs:202,225`;
    - `HeldEventsTests.cs:286,329`;
    - `HitPointStateTests.cs:67,81`;
    - `ItemPersistenceTests.cs:78,263,265,307,407,409`;
    - `LockoutStateTests.cs:162,163`;
    - `MovementCostTests.cs:338,367`;
    - `PersistenceTests.cs:67,74,104,134,137,250,264,269,285-293,347,355,363`;
    - `ReactionTests.cs:424`;
    - (not JSON) the header pin `PersistenceTests.cs:384` in `The_header_reads_without_loading_the_state`: `Assert.Equal(15, header.SaveVersion)` → `Assert.Equal(16, header.SaveVersion)`. Keep the literal; do not write `Snapshot.CurrentVersion`, which would stop the test pinning the number written;
    - `RunStateTests.cs:99,200`;
    - `TurnTests.cs:350-353`;
    - `UnitStateTests.cs:170,171`;
    - `UseAbilityTests.cs:503`.
  - The messages "it reads version 15" → 16 at `DisengageTests.cs:228`, `MovementCostTests.cs:370` and `PersistenceTests.cs:86`, and "reads up to version 15" → 16 at `PersistenceTests.cs:77`.
  - The newer-version literals 16 → 17 at `PersistenceTests.cs:74,76,142-143,250` (`"\"version\":17,\"version\":16"`) and `:299-300`.
  - `RunConfigTests.cs:195-199`: rename `Gen_version_is_one_and_rules_version_is_twelve` → `Gen_version_is_one_and_rules_version_is_thirteen`, with `Assert.Equal(13, RulesVersion.Current)`.
  - The state tails `ItemPersistenceTests.cs:86,99,312`: `"fightCount":N}` → `"fightCount":N,"turnId":M}`, where M is the test state's `TurnId` (0 for states built with `ItemFixtures.Fight` or without combat).
- Test: new `tests/Core.Tests/TurnIdTests.cs`; `StateDigestTests.cs`.

**Interfaces:**
- Produces: `GameState.TurnId` (`long`) and `GameState.CheckTurnIds(long turnId, ImmutableArray<Unit> units)`. Task 2 refuses `turnId < 0` with `ArgumentException("Invalid save: the turn id is negative.")`. Task 5 adds the `lastUsed` bound.

- [ ] **Step 1: Write the failing tests** (`TurnIdTests`; use `TurnTests` fixtures `:24-50` and `CombatStartTests` fixtures).
  - `Each_turn_start_raises_the_turn_id_by_one`: `Turns.Advance` (or `EndTurnCommand` through `Engine.Apply`) from slot 0 to slot 1 raises it by exactly 1. (`Turns.EndTurn` alone vacates the turn without starting the next, `Turns.cs:303-314`, so it raises nothing.) A lost turn still raises it by 1: use the lost-turn fixture of `LockoutStateTests`/`ClockTests` (`TurnTests` has no lost-turn case).
  - `Starting_combat_raises_it_at_declaration_and_at_the_first_turn`: `Turns.StartCombat(rules, s).Next.TurnId == s.TurnId + 2` (`StartCombat` returns `(Events, Next)`, `Turns.cs:30`).
  - `The_opener_view_and_the_fight_see_one_id`: `Turns.CombatStartView(rules, s).TurnId == s.TurnId + 1`, and it equals `Turns.BeginCombat(rules, s).Next.TurnId`.
  - `It_rises_across_two_fights`: the second fight's first turn id is greater than the first fight's last.
  - `Ticks_and_combat_end_leave_it`: an out-of-combat tick (`TurnTests.cs:292` pattern) and `CombatEnd` leave `TurnId` unchanged.
  - `TurnId_round_trips_and_reaches_the_digest` (template `ItemPersistenceTests.FightCount_round_trips_and_reaches_the_digest`, `:315-326`).
  - `A_negative_turn_id_is_refused`: replace `"turnId":0` with `-1`. Guard it with `Assert.Contains`, then expect `SnapshotFormatException`.
  - `A_save_without_turnId_is_refused`.
  - `A_version_15_save_is_refused` (template `ItemPersistenceTests.cs:403-412`): `Found == 15`.
  - `StateDigestTests.Every_field_reaches_the_digest` (`:85-129`): add the row `with { TurnId = 1 }`.
  - These must stay green unedited: `CombatStartConditionTests.cs:283`, `SurpriseGrantTests.cs:356-358`, `CombatStartTests.cs:122-142` and `OpenerTests.cs:237-256`.
- [ ] **Step 2: Run them and see them fail** (they fail to compile).
- [ ] **Step 3: Implement** the field, both raises, DTO, digest and check, then the versions, then the literal moves.
- [ ] **Step 4: Run the full suite and the verification commands.**
- [ ] **Step 5: Commit.** "M1-16b-2: GameState.TurnId raised at turn start and combat declaration (WA-51, lead's call 5); save version 16; rules version 13".

### Task 3: The `TurnBudget` attack fields: shape, save, digest and load checks (extends v16)

**Files:**
- Modify: `src/Core/Combat/TurnBudget.cs`:
  - `:14-16`: append `int AttacksUsed = 0, int AttacksAllowed = 0, int? ActionWeapon = null, int? BonusWeapon = null`;
  - the doc `:5-13` (closed = (0, 0); open iff `AttacksAllowed > 0`);
  - the `OpenerCharge` doc `:21-30` ("counters and weapon ids are never in a charge").
- Modify: `src/Core/Persistence/Snapshot.cs` `BudgetDto` `:825-859`: orders 8–11 `attacksUsed`, `attacksAllowed` (`int?`, JsonRequired), and `actionWeapon`, `bonusWeapon` (`int?`, JsonRequired, written `null`), in `From` and `ToBudget`. `OpenerDto.Charged` (`:815-823`) grows with it.
- Modify: `src/Core/State/StateDigest.cs` `BudgetRecord` `:203-218`: `BeginRecord(8)` → 12, with `Int32(8, AttacksUsed)`, `Int32(9, AttacksAllowed)`, `OptionalInt32(10, ActionWeapon)` and `OptionalInt32(11, BonusWeapon)` after `:215`.
- Modify: `src/Core/State/GameState.cs`: `CheckTurnState` (`:1000-1119`), `CheckOpenerCharge` (`:1149-1201`) and `Includes` (`:1203-1215`).
- Pins: `CombatStartTests.cs:313-316` (the full opener JSON), `DisengageTests.cs:203` and `:248-252` (the `Charged` const), `MovementCostTests.cs:389-392`.
- Test: new `tests/Core.Tests/TurnBudgetStateTests.cs`; `StateDigestTests.cs`; `RunStateTests.cs`.

**Interfaces:**
- Produces on `TurnBudget`:
  - `public bool IsAttackOpen => AttacksAllowed > 0;`
  - `internal TurnBudget WithActionSpent()`: `ActionsUsed` + 1 (checked), counters (0, 0), `ActionWeapon` null;
  - `internal TurnBudget Closed()`: counters (0, 0), `ActionWeapon` null, everything else kept.

  Nothing writes the new fields at runtime yet: they are always 0/null until Task 4.

- [ ] **Step 1: Write the failing tests.**
  - `A_budget_with_attack_fields_round_trips`: an open `(ActionsUsed 1, 1, 2, ActionWeapon 7)` loads equal and saves byte-identical.
  - `StateDigestTests.Run_state_and_turn_fields_reach_the_digest` (`:133-181`) gains one row per field, each on a valid state: `AttacksUsed = 1, AttacksAllowed = 2` (with `ActionsUsed = 1`); `AttacksAllowed = 3`; `ActionWeapon = 5`; `BonusWeapon = 5` (with `BonusUsed`).
  - `RunStateTests.cs:20-25` `AssertRejected` cases at `GameState.Create`, each naming the field:
    - a negative `AttacksUsed`;
    - a negative `AttacksAllowed`;
    - `(2, 2)`, because used ≥ allowed while open;
    - `(0, 2)`, because open needs used ≥ 1;
    - `(1, 5)`, because allowed exceeds `MaxAttacksPerAction`;
    - `(1, 2)` with `ActionsUsed = 0`;
    - `ActionWeapon = 3` while closed;
    - `ActionWeapon = 0`;
    - `BonusWeapon = 3` without `BonusUsed`;
    - `BonusWeapon = 0`.
  - `A_hand_edited_budget_is_refused` (`[Theory]` of `(from, to)` pairs on a saved state, each guarded by `Assert.Contains`): `"attacksUsed":0` → `-1`, and `"attacksAllowed":0` → `5`.
  - Charge refusals, through `Turns.MarkOpener` (throws `ArgumentException`) and through load (`SnapshotFormatException`), on the templates `DisengageTests.cs:232-253` and `MovementCostTests.cs:373-404`:
    - a charge with `AttacksUsed = 1, AttacksAllowed = 2`;
    - a charge with `ActionWeapon = 4`;
    - a charge with `BonusWeapon = 4`.

    The message contains "an opener charge holds an open Attack action or a weapon id".
  - `Closed_and_default_counters_are_equal`: `new TurnBudget(0,1,false,false,false,false) == new TurnBudget(0,1,false,false,false,false, AttacksUsed: 1, AttacksAllowed: 2).Closed()`. Also `WithActionSpent()` on an open budget gives `ActionsUsed + 1` with counters (0, 0).
  - Re-pin the JSON tails listed above, and add `Assert.Contains` before every Replace-then-Throws in `DisengageTests` and `MovementCostTests`.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement the load rules, in this order, in `CheckTurnState`:**
  - the counters and weapon ids are not negative;
  - either `(AttacksUsed, AttacksAllowed) == (0, 0)` or `1 ≤ AttacksUsed < AttacksAllowed ≤ TurnBudget.MaxAttacksPerAction`;
  - open implies `ActionsUsed ≥ 1`;
  - a non-null `ActionWeapon` implies open and is `≥ 1`;
  - a non-null `BonusWeapon` implies `BonusUsed` and is `≥ 1`.

  `CheckOpenerCharge` refuses any nonzero counter or non-null weapon id. `Includes` gains `>=` terms on the two counters, for uniformity.
- [ ] **Step 4: Run the full suite and the verification commands.**
- [ ] **Step 5: Commit.** "M1-16b-2: TurnBudget attack counters and weapon ids; saved, digested, load-checked (WA-38); extends save v16".

### Task 4: The open Attack action: the Pay transitions, closers, readers and the opener close

**Files:**
- Modify: `src/Core/Abilities/AbilityUse.cs`:
  - delete `ActionsPerTurn` (`:21-22`);
  - `Payable` `:263-290`: split the arms (Step 3; the switch is at `:274`), and rewrite the comment `:272`;
  - `Denied` `:292-317`: no change;
  - the WA-55 texts `:21`, `:272` and `:291`.
- Modify: `src/Core/Abilities/Resolution.cs`:
  - `Pay` `:403-440`: explicit transitions; rewrite the doc `:409`;
  - `Use` `:73-90`: under `opener`, `paid` gets the user's budget `.Closed()` before `MarkOpener` (`:82`).
- Modify: `src/Core/Abilities/Preview.cs:108`: when `!view.CombatActive`, apply the same `.Closed()` to the user's budget on `paid`.
- Modify: `src/Core/Engine/Engine.cs`: the Stand action route `:1039-1041` and Escape `:1119-1122` use `WithActionSpent()`; `CheckStand` `:1092` and `CheckEscape` `:1182` read `Turns.ActionsPerTurn(rules, s, unit)`.
- Modify: `src/Core/Items/CombatItems.cs`: `SpendAction` `:332-340` uses `WithActionSpent()`; `CheckAction` `:329` reads `Turns.ActionsPerTurn`.
- Modify: `src/Core/Abilities/AbilityDefinition.cs:45-49`: the `CostKind.Attack` doc says the open Attack action is built here (WA-55).
- Modify: `src/Core/Run/Versions.cs`: extend the version-13 sentence ("an `attack`-cost use opens or continues one Attack action; another action closes it").
- Test: new `tests/Core.Tests/OpenAttackActionTests.cs`. Copy the helpers `ShoveGrappleTests.Fight/Apply/On/AssertRefused` (`:39-75`) as private helpers, with these changes:
  - units hold `[act.dodge, act.grapple, act.shove, act.shove_prone, test.free_poke, AbilityFixtures.Jab]` (ordinal order; `ShoveGrappleTests.Held`, `:49`, holds neither dodge nor a bonus ability);
  - the rules are `RulesContext.Create(ConditionFixtures.Content, pools: AbilityFixtures.PoolTable, abilities: [.. AbilityFixtures.Definitions, FreePoke])`, as `ControlGuardTests.AbilityRules` (`:510-518`) combines them. They hold the content actions, `AbilityFixtures.Jab` (cost `bonus`), the `ConditionFixtures.Daze` record (denies `oneOf`) and `FreePoke`: a private fixture `test.free_poke` (cost `free`, single target, range 1). No content ability has cost `free`, so this is the free interaction.
  - The bonus action is `AbilityFixtures.Jab`, not `act.rally`: the rally is refused `NothingToCure` unless its target holds a condition it cures (`AbilityUse.cs:430-447`).

**Interfaces:**
- Consumes: `Turns.AttacksPerAction` and `Turns.ActionsPerTurn` (Task 1); `IsAttackOpen`, `WithActionSpent` and `Closed` (Task 3).
- Produces: `Resolution.Pay` semantics (below). `Charged` holds cost bits only (call 11).

- [ ] **Step 1: Write the failing tests** (`OpenAttackActionTests`; `act.shove` and `act.grapple` are attack-cost; `act.dodge` is action-cost; `AbilityFixtures.Jab` is bonus-cost; `test.free_poke` is free).
  - `At_one_attack_per_action_a_shove_spends_the_action_as_today`: after `act.shove`, `ActionsUsed == 1` and counters (0, 0). A second `act.shove` is refused `NoActionLeft`. These stay green unedited: `ShoveGrappleTests.cs:196-197`, `AbilityShapeTests.cs:251`, `BasicActionTests.cs:213,329` and every `ActionRoutingTests` pin.
  - `Two_attacks_share_one_action`: with `WithAttacksPerAction(2)`, the first shove gives `ActionsUsed 1` and counters (1, 2), with `AbilityCostPaid.Charged.ActionsUsed == 1`. The second gives `ActionsUsed 1` and counters (0, 0), with `AbilityCostPaid.Charged == default`. A third is refused `NoActionLeft`.
  - `Movement_a_bonus_action_and_a_free_interaction_keep_it_open` (lead's call 16): at N=2, a shove; then a move, `AbilityFixtures.Jab` (bonus) and `test.free_poke` (free interaction); then a shove. It stays one action and is closed after.
  - `The_turn_end_lapses_it`: at N=2, a shove and then `EndTurn`. On the unit's next own turn the budget is fresh, and `ActionsUsed` is 0 at that turn's start.
  - `Another_action_closes_it` (`[Theory]` over Dodge, the Stand action route, Escape and Retrieve; uses `WithAttacksPerAction(2).WithActionsPerTurn(2)`): a shove, then the other action. After it, `ActionsUsed == 2` and counters (0, 0). A further shove is refused `NoActionLeft`. Fixtures: `StandTests.cs:122,142`, `EscapeReleaseTests`, `RetrieveTests.cs:133`.
  - `An_action_cost_use_never_opens_it`: at N=2 and 2 actions per turn, `act.dodge` gives counters (0, 0) and `ActionsUsed 1`. Task 13 repeats this for an `action`-cost `weaponAttack`.
  - `OneOf_refuses_a_continuing_attack_after_a_bonus_action` (`WithAttacksPerAction(2)`). `oneOf` is a condition denial (`ConditionFixtures.Daze`, `ConditionFixtures.cs:148`), not an ability property.
    - With no condition held: `act.shove` opens the action (counters (1, 2), `ActionsUsed 1`), then `AbilityFixtures.Jab` spends the bonus action.
    - Then put Daze on the user with `Conditions.Insert(rules, s, ConditionFixtures.Daze, user, new EffectSource(other), ConditionInsert.None).Next`, as `ControlGuardTests.Hampered` does (`:623-624`).
    - The continuing `act.shove` is refused `ActionDenied` (`AbilityUse.Denied`: `otherSpent` at `:309`, the code returned at `:312`), with the state `Assert.Same`.
    - Control: with Daze held and no bonus spent, the continuing shove is `Ok`.
    - Converse: with Daze held from the start, the first shove is `Ok` and `Jab` is then refused `BonusActionDenied`.

    This test is green at HEAD and stays green through Step 2: `Payable` calls `Denied` (`:267`) before the cost switch, so the denial wins before `NoActionLeft`. It is a regression pin, not a failing-first test: it pins that the new `IsAttackOpen` arm stays after the `Denied` call.
  - `An_opener_closes_the_action`: at N=2, an `act.shove` opener. `Unit.Opener.Charged` has counters (0, 0) and `ActionsUsed 1`. On the first turn, `act.shove` and `act.dodge` are both refused `NoActionLeft`. The preview is not asserted for the close: no preview output reads the budget. The `.Closed()` in `Preview` is kept only so that the preview's `paid` equals resolution's paid state; Task 19's property covers it indirectly.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.**
  - **`Payable`:**
    - `CostKind.Attack => budget.IsAttackOpen ? None : budget.ActionsUsed >= Turns.ActionsPerTurn(rules, s, user) ? NoActionLeft : None`;
    - `CostKind.Action => budget.ActionsUsed >= Turns.ActionsPerTurn(rules, s, user) ? NoActionLeft : None`;
    - the default throw names "(M1-16b-2 Task 8, M1-20)" until Task 8, which narrows it to M1-20.
  - **`Pay`, by cost:**
    - Attack, open: `AttacksUsed + 1`; if that reaches `AttacksAllowed`, `.Closed()`. Charged is `default`.
    - Attack, closed: `ActionsUsed + 1`, `AttacksUsed = 1`, `AttacksAllowed = Turns.AttacksPerAction(...)`; if that is 1, `.Closed()`. Charged is `new TurnBudget(0, 1, false, false, false, false)`.
    - Action: `WithActionSpent()`. Charged as today.
    - Bonus, Free, Move and None leave the counters alone.
- [ ] **Step 4: Run the full suite and the verification commands.**
- [ ] **Step 5: Commit.** "M1-16b-2: the open Attack action; another action closes it; the opener spends it (ruling 5, WA-38, lead's calls 15-16)".

### Task 5: `Unit.LastUsed` (extends v16; its writer comes in Task 13)

**Files:**
- Modify: `src/Core/State/GameState.cs`:
  - add `public readonly record struct TurnKeyUse(string Key, long TurnId);`;
  - add `public static class TurnKeys { public const string Exploit = "exploit"; public static ImmutableArray<string> All { get; } = [Exploit]; }`;
  - `Unit` (`:44-61`): append `ImmutableArray<TurnKeyUse> LastUsed = default` after `ActiveSet` (`:61`), with the `IsDefault ? []` normaliser (the `:63-102` pattern);
  - `CheckTurnState`: the shape check;
  - `CheckTurnIds`: every `LastUsed` id `≤ turnId`.
- Modify: `src/Core/Persistence/Snapshot.cs` `UnitDto` (`:609-642`): order 18, `lastUsed`, an array of `{key, turnId}`, JsonRequired. Write it at `~:120-142` and read it at `~:232-251`.
- Modify: `src/Core/State/StateDigest.cs` `UnitRecord` (`:101-126`): `BeginRecord(18)` → 19, with `w.List(18, u.LastUsed, (e, k) => e.Record(0, new TurnKeyRecord(k)))`. `TurnKeyRecord` is a new 2-field record (`String(0, Key)`, `Int64(1, TurnId)`).
- Pin: `ItemPersistenceTests.cs:87` (`"activeSet":"B"}` → `"activeSet":"B","lastUsed":[]}`).
- Test: new `tests/Core.Tests/LastUsedStateTests.cs`; `StateDigestTests.cs`.

**Interfaces:**
- Produces: `Unit.LastUsed`, `TurnKeyUse`, `TurnKeys.Exploit` and `TurnKeys.All`. Shape rules: sorted ordinal by key, each key once, the key in `TurnKeys.All`, and the id `≥ 0`.

- [ ] **Step 1: Write the failing tests.**
  - `LastUsed_round_trips`: `[("exploit", 3)]` with `TurnId = 3`.
  - The digest row in `Every_field_reaches_the_digest`.
  - `AssertRejected` at `Create` for each shape rule: unsorted (needs a second key, so build it with a duplicate instead), duplicate `exploit`, unknown key `"graze"`, and id -1.
  - Hand-edited loads refused: `"lastUsed":[]` → `[{"key":"exploit","turnId":9}]` while `turnId` is 3 (above the turn id), and an unknown key. Each is guarded by `Assert.Contains`.
  - The sort rule is enforced but has no separate test until a second key exists (M1-16c verbs): with one key, "unsorted" cannot be built apart from "duplicate".
  - The reference-identity check moves to Task 13, where `LastUsed` is first written (`An_Exploit_hit_rebuilds_only_the_attacker`). A move never touched `LastUsed`, so a test here could not fail.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the full suite and the verification commands.**
- [ ] **Step 5: Commit.** "M1-16b-2: Unit.LastUsed turn ids per key (WA-51, W 20.3); extends save v16".

### Task 6: The new refusals and the warning id (Display and Manifest hashes move)

**Files:**
- Modify: `src/Core/Engine/Engine.cs`: append after `HardRequirement` (`:232`), under `// M1-16b-2: the weapon attack's refusals (REC WA-13, lead's calls 8 and 10) and the onHit refusal (ruling 4). Greyed rows use doc "ab".`, the members `TooClose`, `NoWeapon`, `LoadingSpent` and `OnHitOnly`, each with a one-line doc (survey 3.1).
- Modify: `content/naming/greyed_reasons.json`: after `:44`, four rows `{"id": "<Id>", "doc": "ab"}`; after `StrengthThreshold` (`:57`, the array's last element, with no trailing comma: add a comma after it), `{"id": "UntrainedWeapon", "doc": "items"}`.
- Modify: `content/strings/en.json`: after `:44`:
  - `ab.greyed.TooClose` "Too close for this weapon";
  - `ab.greyed.NoWeapon` "No weapon for that attack";
  - `ab.greyed.LoadingSpent` "Needs reloading";
  - `ab.greyed.OnHitOnly` "Only after a hit".

  Beside `:57`: `items.greyed.UntrainedWeapon` "Not trained with this weapon". All have field `label`.
- Modify: `src/Core/Items/Weapons.cs:21`: `public const string UntrainedReason = "UntrainedWeapon";` beside `StrainedReason` (the const at `:21`; `StrengthWarning` at `:166` is a method).
- Regenerate: `src/Core/Content/ContentHashes.g.cs` (Manifest and Display move; GenContent does not).
- Test: `tests/Core.Tests/NamingChecksTests.cs`.

**Interfaces:**
- Produces: the `CommandError` members `TooClose`, `NoWeapon`, `LoadingSpent` and `OnHitOnly` (no reader yet), and `Weapons.UntrainedReason`.

- [ ] **Step 1: Write the failing tests.**
  - Add the enum members first: `NamingChecksTests.Every_CommandError_has_a_greyed_row_and_string` (`:456-472`) then fails.
  - New `Untrained_weapon_has_a_greyed_row_and_string` beside `Strength_threshold_has_a_greyed_row_and_string` (`:474-488`). It asserts `Weapons.UntrainedReason == "UntrainedWeapon"`, the row (doc `items`), the string, and `!Enum.IsDefined(typeof(CommandError), "UntrainedWeapon")`.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement** the rows and strings, then regenerate the hashes. `Strings_table_text_is_nfc` (`:245`) and `ContentHashTests.Embedded_hashes_match_content` (`:93`) pass.
- [ ] **Step 4: Run the full suite and the verification commands.**
- [ ] **Step 5: Commit.** "M1-16b-2: TooClose, NoWeapon, LoadingSpent, OnHitOnly and the UntrainedWeapon warning id (WA-13); content hashes".

### Task 7: The `weaponAttack` record: schema, structural rules, `Draws` and the `act.attack` content (Manifest moves)

**Files:**
- Modify: `src/Core/Abilities/AbilityDefinition.cs`:
  - `:342-355`: append `bool WeaponAttack = false, Ability? DeclaredAbility = null`;
  - the canonical bytes `:366-383`: `BeginRecord(12)` → 14, `w.Bool(12, WeaponAttack)` and `w.OptionalString(13, DeclaredAbility?.ToString())`;
  - the doc `:336-341`.
- Modify: `src/Core/Abilities/AbilitiesKind.cs`:
  - `AbilityDto` `:387-401`: `[JsonPropertyName("weaponAttack")] bool? WeaponAttack` and `[JsonPropertyName("ability")] string? Ability`;
  - `ReadAbility` `:65-88` reads both before `Target(...)`. `ability` is read through `ParseLowerEnum<Ability>` (as `:213`) and refused when `weaponAttack` is not true, at `$.abilities[i].ability`;
  - `Target` `:131-170` gains `bool weaponAttack`. Its single arm (`:139-145`) refuses `range` under weaponAttack at `target.range` ("a weapon attack's range comes from the weapon") and stores 0;
  - the header `:14-37`.
- Modify: `src/Core/Abilities/AbilityRules.cs`: new `CheckWeaponAttack(AbilityDefinition ability, …)`, called after the default-damage and default-effects checks (`:111-119`), which follow `CheckHook` (`:106-109`). Rule 9 spreads `..ability.Damage`, which throws on a default list, so it must run after `:111`. The header `:7-31`.
- Modify: `src/Core/Abilities/AbilityUse.cs`:
  - `Draws` (`:468-484`): its first line is `if (ability.WeaponAttack) return true;`;
  - `Targetable` (`:320`): right after `Usable`, `if (ability.WeaponAttack) throw new NotSupportedException(...)` (removed in Task 10).
- Modify: `src/Core/Abilities/Resolution.cs`:
  - `Prepare` (`:326-337`): throw `InvalidOperationException($"\"{ability.Id}\" is a weapon attack; WeaponAttack.Plan prepares it.")` for a weaponAttack;
  - `Use` (`:73`): throw `NotSupportedException` for a weaponAttack (removed in Task 13).
- Modify: `content/abilities/abilities.json`: as the first line, `{"id": "act.attack", "kind": "atWill", "cost": "attack", "target": {"shape": "single"}, "weaponAttack": true, "combatOnly": true},`.
- Modify: `content/strings/en.json`: before `:58`, `{"key": "ability.act.attack.name", "text": "Attack", "field": "name"}`.
- Regenerate the hashes.
- Test: `tests/Core.Tests/BasicActionTests.cs`, `AbilityRecordTests.cs`, `AbilityShapeTests.cs`, and the new `tests/Core.Tests/WeaponRecordShapeTests.cs`.

**Interfaces:**
- Produces: `AbilityDefinition.WeaponAttack` and `AbilityDefinition.DeclaredAbility`. The structural rules, in this order and at these field suffixes:
  1. `DeclaredAbility` without `WeaponAttack` → `ability`;
  2. `DeclaredAbility` not Strength or Dexterity → `ability` ("a weapon attack rolls strength or dexterity (W 6.2)");
  3. a `Resolve` present → `resolve`;
  4. the shape not `Single` → `target.shape`;
  5. `Count != 1` → `target.count`;
  6. `Range != 0` → `target.range`;
  7. `Hook != None` → `hook`;
  8. a cost not in {attack, action, bonus} → `cost`;
  9. `AbilityUse.CheckPreviewable([new DamagePart(DamageType.Bludgeoning, 20, 12, AbilityUse.MaxPartFlat), new DamagePart(DamageType.Bludgeoning, 20, 12, 0), ..ability.Damage])` fails → `damage` ("the derived weapon parts and the stored parts exceed the preview bound (lead's call 4)").

  Effects and forced movement are allowed.

- [ ] **Step 1: Write the failing tests.**
  - `BasicActionTests.Every_action_record_loads_and_has_a_name_string` (`:236-262`): add `act.attack` to `Actions` (`:49-50`). Assert:
    - `Target == new TargetSpec(TargetShape.Single, 0, 1, 0, false)` (`Who` is `Any`);
    - `WeaponAttack`, `Resolve is null`, `Damage.IsEmpty`, `CombatOnly` and `DeclaredAbility is null`.

    Check that no `BasicActionTests` test counts held abilities. `Held` (`:68`) gains it.
  - `AbilityRecordTests.BrokenBuilds` (`:415-453`): one row per rule 1–9 above, with the expected field suffix. For rule 9, build the record in the test by appending k copies of `new DamagePart(DamageType.Fire, 20, 100, 9999)`. The sides are even, so `DenominatorBound` (`Preview.cs:203-212`) gives L = 4 for both m and each copy multiplies the bound by 16. (An odd-sided part, such as 99, gives sides^m: one copy already fails the per-list check, and no k exists.)
    - Find the smallest k ≤ 16 for which the per-list `CheckPreviewable(k copies)` passes but `CheckPreviewable([new DamagePart(DamageType.Bludgeoning, 20, 12, AbilityUse.MaxPartFlat), new DamagePart(DamageType.Bludgeoning, 20, 12, 0), ..k copies])`, the rule-9 list exactly, fails.
    - Assert that such a k exists and `Assert.Equal(8, k)`, so a change to the bound shows up, and use it. By hand: alone, 400·16^8·(8·27999) ≈ 3.85e17 passes; combined, 400·16^10·(21920 + 8·27999) ≈ 1.08e20 fails; at k = 7 the combined list still passes (≈ 6.0e18).
  - `WeaponRecordShapeTests`:
    - `Range_under_weaponAttack_is_refused` (`target.range`);
    - `Ability_without_weaponAttack_is_refused` (`ability`);
    - `A_presence_ability_is_refused` (`"ability": "presence"` → `ability`);
    - `A_weapon_attack_with_a_stored_effect_loads`;
    - `A_dexterity_declaring_weapon_attack_loads`;
    - `Prepare_throws_for_a_weapon_attack` (call `Resolution.Prepare` directly);
    - `Draws_is_true_for_a_weapon_attack`.
  - `AbilityShapeTests.Each_new_field_changes_the_canonical_bytes` (`:143-178`) gains these pairs:
    - plain weaponAttack versus `+ "ability": "dexterity"`;
    - a plain `{shape: single}` record without weaponAttack (with range 1) versus the same record with `"weaponAttack": true` and no range;
    - `"weaponAttack": false` equals absent.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement**, then regenerate the hashes. GenContent must not move.
- [ ] **Step 4: Run the full suite and the verification commands.**
- [ ] **Step 5: Commit.** "M1-16b-2: weaponAttack records and act.attack (ruling 1, lead's calls 1 and 4); content hashes".

### Task 8: The `onHit` cost unreserved and refused by command

**Files:**
- Modify: `src/Core/Abilities/AbilityRules.cs`:
  - `CheckCost` `:271-284`: remove `:275` and accept `OnHit` (no count, no event id); the list `:282`; the header `:14-15`;
  - new `CheckOnHit`, called right after `CheckCost`. The "target required" rule (`:80-83`) skips onHit records.
- Modify: `src/Core/Abilities/AbilitiesKind.cs:19,101,120` (the WA-55 texts).
- Modify: `src/Core/Abilities/AbilityDefinition.cs:33,57` (the `CostKind` summary and `OnHit`: "spent after a hit is known and before damage; a pending decision on the user's own turn (M1-16b ruling 4)").
- Modify: `src/Core/Abilities/AbilityUse.cs`:
  - `Usable` (`:242-245`): `OnHitOnly` right after `ReactionOnly`, with its doc at `:89`;
  - `Payable`: `CostKind.OnHit => CommandError.None` (the pool check at `:288` still runs); the default throw names only M1-20.
- Modify: `src/Core/Abilities/Resolution.cs`: `Pay` `CostKind.OnHit => default`; the throw at `:415` names only M1-20.
- Test: `tests/Core.Tests/AbilityRecordTests.cs` and the new `tests/Core.Tests/OnHitRecordTests.cs`.

**Interfaces:**
- Produces: onHit records load. `CheckOnHit` checks, in this order and at these fields:
  1. a reaction block → `reaction`, checked inside `CheckOnHit` itself, before the target rule (the generic "only a reaction ability has a reaction block" rule is at `:75-78`, after this call);
  2. a target → `target` ("an onHit ability has no target; it acts on the unit the attack hit");
  3. a resolve → `resolve`;
  4. a hook → `hook`;
  5. `WeaponAttack` → `weaponAttack`;
  6. damage parts → `damage` ("… until M1-20 (Hew)");
  7. forced movement → `forcedMovement` ("… until M1-16e (Thunderous)").

  Rules 3, 6 and 7 are provisional: Thunderous (M1-16e) needs a save resolve and forced movement on an onHit record, and Hew (M1-20) needs damage parts. Task 20 adds the carries that lift them.

  Effects only. The `OnHitOnly` refusal.

- [ ] **Step 1: Write the failing tests.**
  - Delete `AbilityRecordTests.cs:151` `[InlineData("onHit", "M1-16b")]`. The theory keeps its `onEvent` row.
  - Replace `:421` with `{ "onHit cost with a target", Built with { Cost = new AbilityCost(CostKind.OnHit) }, "target" }`.
  - `OnHitRecordTests`:
    - `A_target_less_onHit_record_loads`: cost onHit, pool `pool.fight`, one effect.
    - One refusal per rule 1–7.
    - `A_command_use_of_an_onHit_ability_is_refused_OnHitOnly` (`[Theory]` over `CheckUsable`, `CheckTarget`, `Preview` and `Engine.Apply`, on the `UseAbilityTests.Case` pattern `:82-118`). The unit holds the fixture onHit ability `test.onhit`, which is defined in `OnHitRecordTests` and kept out of `AbilityFixtures.Definitions`/`AllIds` (`:93-125`). Do not add the code to `UseAbilityTests.Codes` (`:121-127`).
    - `OnHitOnly_comes_after_ReactionOnly_and_before_NotYourTurn`: off-turn, the unit's onHit ability is refused `OnHitOnly`.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the full suite and the verification commands.**
- [ ] **Step 5: Commit.** "M1-16b-2: the onHit cost loads; OnHitOnly by command (ruling 4, WA-33, WA-55)".

### Task 9: The mode input: the command, the log's `attackMode` and the threading (extends v16)

**Files:**
- Modify: `src/Core/Engine/Commands.cs:32`: `public sealed record UseAbilityCommand(UnitId User, string AbilityId, AbilityModel.AbilityTarget Target, AttackMode? Mode = null) : Command;`, and the doc `:25-31` (call 3).
- Modify: `src/Core/Items/AttackMode.cs`: the doc `:5` (combat now reads it), plus `internal static class AttackModes { internal static string Name(AttackMode mode); internal static bool TryParse(string text, out AttackMode mode); }`. It matches the lower-camel names exactly and refuses every other text, numbers included. `Name` throws `ArgumentOutOfRangeException` for an undefined value.
- Modify: `src/Core/Persistence/CommandLog.cs`:
  - `CommandDto`: `[JsonPropertyName("attackMode"), JsonPropertyOrder(18), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string? AttackMode`, after `index` (`:484-486`);
  - `UseDto` (`:150-177`): throw `InvalidOperationException` for an undefined mode, and write `AttackModes.Name`;
  - `FromDto`: beside `:192-195`, refuse `attackMode` on a non-useAbility type ("Invalid save: a {type} command carries an attack mode."). Keep `mode` refused on useAbility;
  - `UseFromDto` (`:358-387`): parse with `TryParse`, and throw `SnapshotFormatException` on failure.
- Modify (threading, each with a trailing `AttackMode? mode = null`):
  - `AbilityUse.CheckTarget` (`:149-155`) passes it on;
  - `AbilityUse.Targetable` (`:320-321`): its first checks after `Usable`, in the call-3 order (the undefined-mode throw, then `InvalidOption`);
  - `AbilityUse.Preview` (`Preview.cs:95-101`) passes it to `Targetable`;
  - `Resolution.Use` (`:73-74`, after `opener`) carries it into `InFlight` (`:234-235`, which gains `AttackMode? Mode = null`).
  - `Engine.ApplyOpener` (`:461`, `:479`), `ApplyUseAbility` (`:511`), `ApplyTick` (`:613`) and `CheckUse` (`:698-699`) pass `use.Mode`.
  - `Opens`, `View`, `Usable`, `Payable` and `CheckUsable` stay mode-free.
- Modify: `Snapshot.cs` history line (extends v16: "the log's `attackMode`").
- Test: `tests/Core.Tests/CommandLogTests.cs`, `UseAbilityTests.cs`, `ReactionTests.cs`.

**Interfaces:**
- Consumes: `act.attack` (Task 7), and the `NotSupportedException` in `Targetable` for weaponAttack (it stays until Task 10).
- Produces: `UseAbilityCommand.Mode` and `AttackModes.Name/TryParse`. The `Targetable` mode checks, in this order, straight after `Usable`:
  1. `if (mode is { } m && !Enum.IsDefined(m)) throw new ArgumentOutOfRangeException(nameof(mode));`
  2. `if (mode is not null && !ability.WeaponAttack) return CommandError.InvalidOption;`
  3. then (Tasks 7 to 10) the weaponAttack `NotSupportedException`.

- [ ] **Step 1: Write the failing tests.**
  - `An_attack_mode_round_trips_through_the_log` (`[Theory]` over the four modes). The pinned line for throw is `{"type":"useAbility","unit":1,"ability":"act.attack","targets":[2],"attackMode":"throw"}`. Load, then save, gives the same bytes.
  - `A_plain_use_line_is_unchanged`: `UseAbilityTests.cs:484-486` and `AbilityShapeTests.cs:350` are green unedited.
  - `A_bad_attack_mode_is_refused` (`[Theory]` over `"Throw"`, `"0"`, `"reach"`, `"launcher"` and `""`): `SnapshotFormatException`.
  - `Attack_mode_on_another_command_is_refused` (`[Theory]` over move, answer, endTurn, stand, release, escape, setReactionPolicy, moveItem, retrieve, pickUp and swapWeaponSets, built on the `:79-97` list). Also add `"\"attackMode\":\"throw\""` to the InlineData of `:99-111` and `:174-185`.
  - `ReactionTests.cs:418` (`"mode"` on useAbility) is still refused, unedited.
  - `An_undefined_mode_refuses_to_save`: `(AttackMode)99` throws `InvalidOperationException`.
  - `A_mode_on_a_non_weapon_ability_is_InvalidOption`: `act.shove` with `AttackMode.Throw` is refused `InvalidOption` in `CheckTarget`, `Preview` and `Engine.Apply`.
  - `An_undefined_mode_throws`: `CheckTarget(..., (AttackMode)99)` on `act.shove` throws `ArgumentOutOfRangeException`.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the full suite and the verification commands.**
- [ ] **Step 5: Commit.** "M1-16b-2: the attack mode input on UseAbilityCommand and the log's attackMode (WA-4, WA-13); extends save v16".

### Task 10: The builder's stage A (`Ready`, `Source`), the `Targetable` weapon branch, and `WeaponFixtures`

**Files:**
- Modify: `src/Core/Items/AttackMode.cs`: add `public enum AttackKind { Melee, Reach, Throw, Launcher, Improvised, Unarmed }`, with a doc saying 16c and 16d append to it.
- Create: `src/Core/Abilities/WeaponAttack.cs` (namespace `Dungeon.Core.AbilityModel`; `internal static class WeaponAttack`).
- Modify: `src/Core/Abilities/AbilityUse.cs` `Targetable` (`:320-461`): replace the `NotSupportedException` with the weapon branch. The non-weapon range loop (`:338-345`) is unchanged. `Preview` now throws its own `NotSupportedException` for a weaponAttack after `Targetable` passes (removed in Task 12).
- Create: `tests/Core.Tests/WeaponFixtures.cs` and `tests/Core.Tests/WeaponTargetingTests.cs`.

**Interfaces:**
- Consumes:
  - `Weapons.Held`, `Reach`, `DamageDice`, `ThrownDice`, `Improvised`, `Unarmed` and `FamilyOf`;
  - `Inventory.At` and `Inventory.Active`;
  - the Task 6 codes;
  - `TurnBudget.ActionWeapon`/`BonusWeapon` (Task 3);
  - `AttackModes` (Task 9).
- Produces:
  - `internal sealed record AttackSource(AttackKind Kind, AttackMode Input, ItemDefinition? Item, int? Instance, WeaponDice Die, DamageType Type, int MinRange, int MaxRange, bool Haft, bool Natural)`.
    - `Instance` is the active set's main-hand instance id for any item attack, and null for unarmed and profile attacks.
    - For unarmed, `Die` is `new WeaponDice(0, 0)` and the type is Bludgeoning.
    - For improvised blows and the haft, the type is Bludgeoning (W 13).
    - There is no `Profile` field yet. Task 18 creates `MonsterAttackProfile` and appends `MonsterAttackProfile? Profile = null` as the last parameter.
  - `internal static CommandError Ready(RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, AttackMode mode)`: target-free. In order: `NoWeapon`, then `LoadingSpent`. Until Task 18 it returns `InvalidOption` for a `natural.*` id or a record with `DeclaredAbility`.
  - `internal static int? LoadingInstance(RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, AttackMode mode)`: the main-hand instance id when the attack is a `Launcher` shot with a `Loading` weapon, otherwise null.
  - `internal static (CommandError Error, AttackSource? Source) Source(RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, AttackMode mode, int distance)`: first `Ready`, then the selection table, then `TooClose` or `OutOfRange`. On `None` and on `OutOfRange` it returns the selected source with the error (so a caller can tell which kind was refused); on the `Ready` refusals and `TooClose` the source is null.
  - `WeaponFixtures` (internal static):
    - `Wand = ItemFixtures.Gear("item.test.wand", ItemCategory.Focus, EquipSlot.MainHand, 1)`: a main-hand focus fixture (no M1 focus item exists).
    - `EffectRecords(params string[] extraEffects)` is `[Exposed, Guarded, Keen, Shaky, Open, Clumsy, ..extraEffects]`. `ItemFixtures.Repository(effects)` replaces the whole effects file (`ItemFixtures.cs:55-58`), so every fixture effect a weapon test applies must be in this list.
    - `Rules(params string[] extraEffects)` is `RulesContext.Create(ItemFixtures.Repository([.. EffectRecords(extraEffects)]), pools: AbilityFixtures.PoolTable, items: [.. ItemFixtures.All, Wand])`, where:
      - `Exposed` is `ContestKit.Def(AbilityFixtures.Exposed, "condition", ContestKit.Add("armourClass", -50))`;
      - `Guarded` is `ContestKit.Def(AbilityFixtures.Guarded, "condition", ContestKit.Add("armourClass", 50))`;
      - `Keen` is `"test.keen"` with `ContestKit.Roll("attackRoll", "advantage")`;
      - `Shaky` is `"test.shaky"` with `ContestKit.Roll("attackRoll", "disadvantage")`;
      - `Open` is `"test.open"` with `ContestKit.Roll("attacksAgainst", "advantage")` (on a target: attacks against it have advantage);
      - `Clumsy` is `ContestKit.Def(AbilityFixtures.Clumsy, "condition", ContestKit.Add("reflex", -50))`, as `AbilityFixtures.cs:130` defines it. It is an effect definition, not a condition record, so applying it raises `EffectApplied`, never `ConditionApplied` (`Resolution.cs:706-710`). Tasks 13 and 17 apply it from ability records.

      Every one is a `"condition"` definition, applied to a unit with the `AbilityFixtures.With` pattern (`:148`).
    - `RulesWith(ImmutableArray<AbilityDefinition> extra, ContentSet? content = null)` takes the same `EffectRecords()` list.
    - `Hero(int id, int x, int y, int str = 0, int dex = 0, int level = 1)`: a party unit holding `act.attack` and `act.*`, with stats from `ContestKit.Block`.
    - `Foe(int id, int x, int y)`.
    - `Arm(RulesContext rules, GameState s, UnitId unit, string? main, string? off = null, WeaponSetId set = WeaponSetId.A)` seeds the items through `ItemFixtures.Seed` (`:105`).
    - `InFight(GameState s, params UnitId[] order)` is `ItemFixtures.Fight` (`:129`), never a bare `CombatState`.
    - `Use(RulesContext rules, GameState s, UnitId user, UnitId target, AttackMode? mode = null)` returns the `StepResult` from `Engine.Apply`. Until Task 13 builds resolution, only refused cases go through it.
    - `Ok(RulesContext, GameState, UnitId user, UnitId target, AttackMode? mode = null)` asserts `AbilityUse.CheckTarget(..., mode) == CommandError.None`, not an `Engine.Apply` result: `Engine.Apply` reaches `Resolution.Use`, which throws for a weaponAttack until Task 13.
    - `AssertRefused(RulesContext, GameState, UseAbilityCommand, CommandError)` goes through `Engine.Apply` (state `Assert.Same`); a refusal returns before `Resolution.Use`.
    - `HaftlessPikeRules(params string[] extraEffects)` is `RulesContext.Create(ItemFixtures.RepositoryWith(("items/families.json", t => t.Replace("\"improvised\": {\"dice\": [\"1d6\"], \"haftStrike\": true}", "\"improvised\": {\"dice\": [\"1d6\"]}")), ("effects/effects.json", _ => "{\"effects\": [" + string.Join(", ", EffectRecords(extraEffects)) + "]}")), pools: AbilityFixtures.PoolTable, items: [.. ItemFixtures.All, Wand])`. `ItemFixtures.RepositoryWith` (`:65-70`) takes only file edits, so the effects go in as an edit of `effects/effects.json`; the edit changes the text, so its changed-text check holds.
    - `ThrownRapierRules(params string[] extraEffects)` is built the same way, editing `items/items.json` to replace `"finesse": true, "reach": 1, "verb": "verb.lunge"` with `"finesse": true, "reach": 1, "thrown": {"range": 5}, "verb": "verb.lunge"`, plus the same effects edit.

- [ ] **Step 1: Write the failing tests** (`WeaponTargetingTests`, with real `item.weapon.*` records). Accepted cases go through `AbilityUse.CheckTarget(..., mode)` (`WeaponFixtures.Ok`) and `WeaponAttack.Source` for the kind. `Engine.Apply` is used only for refused cases, asserting the code and `Assert.Same` on the state, until Task 13 builds resolution; Task 13 re-runs the accepted cases through `Engine.Apply`.
  - `Reach_attacks_over_a_unit` (test 8): a pike holder at (0,0), an ally at (1,0) and a foe at (2,0) gives `None`.
  - `The_pike_hafts_at_1_reaches_at_2_and_is_out_of_range_at_3` (test 9): `Source(...).Source!.Kind` is `Improvised` with `Haft` true at distance 1, `Reach` at 2, and `OutOfRange` at 3. The `improvised` input at 1 gives the haft as well; at 2 it gives `OutOfRange`.
  - `A_haftless_minReach_2_weapon_is_TooClose_at_1` (`HaftlessPikeRules`): `TooClose`, and `None` at 2.
  - `NoWeapon_matrix` (`[Theory]`): each of three hands, crossed with melee, throw and improvised, gives `NoWeapon`:
    - an empty main hand;
    - an empty main hand with `ItemFixtures.Shield` in the off hand (a shield cannot sit in the main hand, `Inventory.cs:188-193`);
    - a main-hand focus, `WeaponFixtures.Wand`.

    A throw with a longbow or with a longsword also gives `NoWeapon`.
  - `Unarmed_with_an_empty_hand_is_ok` at distance 1; at distance 2 it is `OutOfRange`.
  - `A_longbow_reaches_its_range`: `None` at 14, and `OutOfRange` at 15.
  - `A_dagger_throws_to_its_thrown_range`: `None` at 5, `OutOfRange` at 6.
  - `The_refusal_order` (`[Theory]` on one state that breaks two rules at once):
    - an empty hand and no target unit: `NoWeapon` before `InvalidTarget`;
    - a pike at distance 1 in `HaftlessPikeRules` behind a wall: `TooClose` before `NoLineOfSight`;
    - a dagger thrown at 6 out of combat on a non-opener: `OutOfRange` before `NotInCombat`.
  - `The_bar_never_greys_act_attack_for_a_weaponless_hero`: `CheckUsable` gives `None`.
  - `Attack_on_an_ally_is_legal_in_combat_and_NotInCombat_outside` (owner answer 5): `None` through `CheckTarget` in combat; `NotInCombat` through `Engine.Apply` out of combat.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement the selection table** (survey table, `area-pipeline.md` section 3), reading the main hand of `Unit.ActiveSet` through `Weapons.Held`:

  | Input and weapon | Kind | Die | Range |
  |---|---|---|---|
  | melee, with `Range` | Launcher | `DamageDice(Main)[0]` | `[1, Range]` |
  | melee, a reach weapon at d ≥ `Min` | Melee (d = 1) or Reach (d ≥ 2) | `DamageDice(Main)[0]`, versatile when the off hand is empty | `Reach` |
  | melee, `MinReach` 2 at d = 1 with `haftStrike` | Improvised, Haft | `Improvised(...).Dice[0]` | `[1, 1]` |
  | melee, `MinReach` 2 at d = 1 without `haftStrike` | — | — | `TooClose` |
  | throw, with `ThrownRange` | Throw | `ThrownDice(item)[0]` | `[1, ThrownRange]` |
  | improvised, any weapon | Improvised | `Improvised(...).Dice[0]` (Haft iff the family's `haftStrike`; the pike at distance 1 is the haft) | `[1, 1]` |
  | unarmed | Unarmed | (0, 0), Bludgeoning | `[1, 1]` |

  `NoWeapon` (plan call 32) applies:
  - for melee, throw or improvised with `Held` null (an empty hand, a shield or a focus);
  - for a throw with no `ThrownRange`, or with a launcher.

  `LoadingSpent` applies when:
  - `LoadingInstance` is non-null; and
  - either the cost is `attack`, `budget.IsAttackOpen` and `budget.ActionWeapon == instance`, or the cost is `bonus` and `budget.BonusWeapon == instance`.

  Sight, Hidden and NotInCombat run unchanged after the weapon range checks.
- [ ] **Step 4: Run the full suite and the verification commands.**
- [ ] **Step 5: Commit.** "M1-16b-2: weapon targeting: reach, minReach, the haft strike, thrown and launcher range (WA-13, lead's call 10)".

### Task 11: The builder's stage B (`Plan`): the fold, the choice, training, the parts, the Exploit gate and Precision

**Files:**
- Modify: `src/Core/Stats/Contests.cs`: add `internal static ContestSetup PrepareAttack(RulesContext rules, GameState s, UnitId attacker, UnitId defender, AttackSpec spec, bool extraDisadvantage)`. It keeps both the `attackRoll` and `attacksAgainst` pairs and seeds through `Effects.RollModeOf(..., extraDisadvantage)` (`Effects.cs:184-220`). The public 5-arg overload (`:34-43`) delegates with `false`.
- Modify: `src/Core/Abilities/Preview.cs`:
  - factor the counting loop (`:228-253`) into `internal static (long Hits, long Crits, long Faces) AttackFaces(ContestSetup setup)` (Hits includes crits);
  - replace `Odds(AbilityDefinition, ContestSetup?)` (`:216-256`) with `Odds(ContestKind kind, ContestSetup? setup)`. The caller derives the kind from `Resolve`, as today, so non-weapon previews are unchanged.
- Modify: `src/Core/Abilities/WeaponAttack.cs`: add `AttackPlan`, `Plan` and `HostileAdjacent`.
- Modify docs as built: `src/Core/Items/Weapons.cs:12-13,66`, `src/Core/Items/Training.cs:7-8`, `src/Core/Items/WeaponsTuning.cs:119`.
- Test: new `tests/Core.Tests/WeaponAttackTests.cs`, pure on `Plan`, with no engine.

**Interfaces:**
- Consumes: `Source` (Task 10); `Training.IsTrained`; `Weapons.IsStrained` and `AttackAbilities`; `WeaponsTuning.ExploitDiceAt` and `PrecisionAt`; `Unit.LastUsed` and `TurnKeys.Exploit` (Task 5); `GameState.TurnId` (Task 2); `WithWeaponsTuning` and `WithUntrainedUnits`.
- Produces:
  - `internal sealed record AttackPlan(AttackSource Source, AttackSpec Spec, bool Strained, bool RangedInMelee, ContestSetup Setup, ImmutableArray<DamagePart> Parts, int ExploitDice)`. `Spec.Trained` is the trained flag.
  - `internal static AttackPlan Plan(RulesContext rules, GameState paid, UnitId user, AbilityDefinition ability, AttackMode mode, UnitId target, Ability? pinned = null)`. It throws `InvalidOperationException` when `Source` refuses: the caller's `Targetable` has already accepted.
  - `internal static bool HostileAdjacent(RulesContext rules, GameState s, UnitId user)`.
- The rules `Plan` applies:
  - **Trained.** Weapon, reach, throw and launcher: `Training.IsTrained(rules, paid, user, Weapons.FamilyOf(rules, item))`. Improvised: `Haft && IsTrained(...)`. Unarmed: true.
  - **Strained** is `Source.Item is not null && Weapons.IsStrained(rules, paid, user, Source.Item)`. That covers every item attack, the haft and improvised included, and never unarmed.
  - **RangedInMelee** is `Kind is Throw or Launcher && !item.Weapon!.PointBlank && HostileAdjacent(...)`.
  - **HostileAdjacent** is true iff some unit `h` has:
    - `h.Faction != user.Faction`;
    - `h.Hp > 0`;
    - `!Conditions.Incapacitated(rules, s, h.Id)` (`Denials.cs:193`);
    - `GridPos.Distance(h.Pos, user.Pos) == 1`;
    - `Sight.CanSee(s.Map, h.Pos, user.Pos)`.

    The W 21.2 test 10 exceptions with no M1 content stay deferred (RM:1336-1338): the predicate still reads `PointBlank`, and there is no hand-crossbow case.
  - **extraDisadvantage** is `Strained || RangedInMelee`.
  - **Candidates** are `ability.DeclaredAbility`, else `pinned`, else `Weapons.AttackAbilities(item, mode)`. For each candidate, `setup_a = PrepareAttack(..., new AttackSpec(a, trained), extraDisadvantage)`.
  - **flat0_a** is:
    - Strength-rolled: `checked((int)Effects.Number(rules, paid, user, StatIds.Number(Ability.Strength)))`;
    - Dexterity-rolled melee or throw: `Math.Min(0, strength)`;
    - Launcher: `0 + rules.Weapons.PrecisionAt(level)`;
    - improvised and haft: Strength;
    - unarmed: part 0 is `DamagePart(Bludgeoning, 0, 0, 1 + strength)`.
  - **Exploit is eligible** iff:
    - `Kind is Melee or Reach or Throw or Launcher`;
    - `!ability.Id.StartsWith(MonsterWeapons.NaturalPrefix, StringComparison.Ordinal)` (the const lands in Task 18; until then use the literal `"natural."` in a private const);
    - the candidate is Dexterity;
    - `setup.Mode == RollMode.Advantage`;
    - and no `LastUsed` entry is `(TurnKeys.Exploit, paid.TurnId)`.

    Then `e = rules.Weapons.ExploitDiceAt(level)`, else 0.
  - **The choice**, when there are two candidates (n, s from `Source.Die`):
    - `(Hits, Crits, Faces) = AttackFaces(setup_a)` and `k = 400 / Faces`;
    - `avgHitX2 = (n + e_a)(s + 1) + 2·flat0_a`;
    - `critExtraX2 = (n + e_a)(s + 1)`;
    - `E_a = checked(k·Hits·avgHitX2 + k·Crits·critExtraX2)` as a `long`;
    - the higher E wins; a tie goes to Dexterity.
  - **Parts** are `[DamagePart(Source.Type, n, s, flat0), (e > 0 ? DamagePart(Source.Type, e, s, 0)), ..ability.Damage]`. Then `AbilityUse.CheckPreviewable(parts)` must be null, else `InvalidOperationException`.

- [ ] **Step 1: Write the failing tests** (`WeaponAttackTests`). Units come from `WeaponFixtures.Hero` at level 1 (proficiency 2, attack number 0), against a target whose AC is 15. Set it with a fixture condition `test.ac15` = `ContestKit.Def("test.ac15", "condition", ContestKit.Add("armourClass", 15 - b))` passed to `WeaponFixtures.Rules`, where `b` is the target's unmodified `armourClass` number (`Effects.Number`, read once on default rules in the test's static setup). Each test first asserts the target's AC is 15. Each test asserts `plan.Spec.Ability`, `plan.Parts` and `plan.ExploitDice`.
  - `The_ability_choice` (test 1; rapier; `[Theory]`, values E_Str / E_Dex):
    - Str +1, Dex +3: 2160 / 2160, Dex chosen;
    - Str +2, Dex +3: 2780 / 2160, Str;
    - Str -1, Dex +3: 1160 / 1720, Dex;
    - Str +1, Dex +3 with `test.keen` and Exploit unspent: 3420 / 6444, Dex;
    - the same with Exploit spent (`LastUsed = [("exploit", s.TurnId)]`): 3420 / 3222, Str.

    Expose E through an `internal static long ChoiceValue(...)` used by `Plan`, so the test pins the numbers.
  - `A_resistant_target_gives_identical_choice_values` (ruling 6): the same E with a fixture resistance on the target.
  - `Dexterity_damage_with_negative_Strength` (test 2): a rapier at Str -2, Dex +3 gives part 0 flat -2. A sling at Str -2 gives flat 0.
  - `Precision_off_and_on` (test 4): a longbow at Dex +3, levels 1, 5 and 9. Off, part 0 flat is 0. With `WithWeaponsTuning(on)` it is 1, 2 and 3. A thrown dagger (Dex) and an improvised blow with the longbow get no Precision.
  - `Strained_is_one_disadvantage` (test 12): a unit below the greataxe family threshold (built as `WeaponQueryTests.cs:203` does).
    - `plan.Setup.Mode == Disadvantage`;
    - with `test.keen`, the mode is `Normal` (one advantage and one disadvantage cancel). No Exploit assert here: a greataxe is Strength-only and can never take Exploit, so `ExploitDice == 0` would be vacuous (`Advantage_and_disadvantage_cancel_Exploit` covers the Exploit half);
    - a Strained greataxe holder's unarmed plan is not Strained;
    - a Strained pike's haft is Strained.
  - `Versatile_follows_the_off_hand` (test 13): a longsword with the off hand empty gives part 0 `1d10`; with a shield, `1d8`. A thrown spear is `1d6` even with the off hand empty.
  - `Improvised_and_unarmed` (test 16; Str +1, Dex +3):
    - an improvised longsword: part 0 `DamagePart(Bludgeoning, 1, 6, 1)`, `Spec.Ability == Strength`, `Spec.Trained == false`;
    - an improvised greatsword: part 0 `DamagePart(Bludgeoning, 2, 4, 1)` (the family's `2d4`);
    - the pike's haft at distance 1: `DamagePart(Bludgeoning, 1, 6, 1)` with `Spec.Trained == true`; under `WithUntrainedUnits([hero])`, `Spec.Trained == false`;
    - unarmed: `DamagePart(Bludgeoning, 0, 0, 2)` with `Spec.Trained == true`;
    - with `test.keen`, none of the three has Exploit (`ExploitDice == 0`).
  - `The_hostile_test_for_shooting_in_melee` (tests 10 and 27; `[Theory]` on `HostileAdjacent` and `plan.RangedInMelee` with a sling):
    - an adjacent foe gives true;
    - an adjacent ally gives false;
    - a foe at Hp 0 gives false;
    - a Stunned foe gives false;
    - a Surprised foe gives true;
    - a Hidden attacker gives true;
    - a diagonal crack gives false: `SightTests.Room((1, 0), (0, -1))` with the user at the room's centre `O` (6, 6) and the foe at `O + (1, -1)` (`SightTests.A_diagonal_crack_blocks_sight`, `:48-53`). Two units at distance 1 can be cut off only this way; either wall alone gives true (one corner lets sight glance past, `:41-45`);
    - a foe at distance 2 gives false;
    - a point-blank launcher: `PointBlankRules()`, a private helper in `WeaponAttackTests` built like `WeaponFixtures.ThrownRapierRules` (an `ItemFixtures.RepositoryWith` edit of `items/items.json`, replacing the light crossbow's `"loading": true, "verb": "verb.skewer"` with `"loading": true, "pointBlank": true, "verb": "verb.skewer"`, plus the `WeaponFixtures.EffectRecords()` edit) with an adjacent foe gives `plan.RangedInMelee == false` while `HostileAdjacent` stays true. No M1 launcher sets `pointBlank`, so without this row the branch goes untested.
  - `Exploit_by_band` (tests 3 and 22): a rapier at Dex +3 with `test.keen`. Levels 1, 5 and 9 give `ExploitDice` 1, 2 and 3, with part 1 `DamagePart(Piercing, e, 8, 0)`. A dagger gives part 1 sides 4: Exploit's sides always equal part 0's. No M1 hero weapon is both versatile and Dexterity-rollable, so Exploit on a versatile die is pinned on a profile (Task 18, `A_Dexterity_profile_takes_Exploit_on_its_versatile_die`). The crit-doubling half is in Task 13.
  - `Advantage_and_disadvantage_cancel_Exploit` (test 23): `test.keen` plus `test.shaky` gives mode `Normal` and `ExploitDice == 0`.
  - `Untrained_drops_proficiency`: the `setup.Bonus` difference between trained and `WithUntrainedUnits` is exactly the proficiency (2).
  - `A_thrown_rapier_rolls_Strength` (`ThrownRapierRules`; WA-54): the `Throw` input has one candidate, Strength.
  - `Reach_against_a_Prone_target_has_disadvantage`: a pike holder at `Hero(str: 1)`, so not Strained (`family.pike` is `heavy`, threshold 1; the default Str 0 is Strained and already has Disadvantage), at distance 2. Without Prone, `plan.Setup.Mode == Normal` (the control); against a Prone target, `Disadvantage` (`cond.prone`'s `attacksAgainst … when: notAdjacent`).
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement** `PrepareAttack`, `AttackFaces`, `Odds(ContestKind, …)`, `Plan`, `ChoiceValue` and `HostileAdjacent`. Then rewrite the docs as built.
- [ ] **Step 4: Run the full suite and the verification commands.** `PreviewTests` stays green unedited.
- [ ] **Step 5: Commit.** "M1-16b-2: WeaponAttack.Plan: ability choice, parts, Exploit gate, Precision, Strained, ranged in melee (W 6.2-6.6, 9.2; lead's calls 2, 3, 9, 12, 14)".

### Task 12: The preview's weapon branch and the warnings carrier

**Files:**
- Modify: `src/Core/Abilities/Preview.cs`:
  - `TargetPreview` (`:36-42`): append `WeaponAttackPreview? Attack = null`, and update the parts doc `:30-35`;
  - new `public sealed record WeaponAttackPreview(AttackKind Kind, Ability Ability, string? Weapon, int ExploitDice, bool Strained, bool Trained, bool RangedInMelee, ImmutableArray<string> Warnings)`;
  - in `Preview` (`:95-141`), remove the Task 10 `NotSupportedException`. For a weaponAttack: normalise `mode ?? Melee`; for each target, `plan = WeaponAttack.Plan(rules, paid, user, ability, mode, unit)`; `setup = plan.Setup`; `Odds(ContestKind.Attack, plan.Setup)`; `Mean(..., plan.Parts, ...)`; `Parts = plan.Parts`; and `Attack = new WeaponAttackPreview(...)`.
- Test: new `tests/Core.Tests/WeaponPreviewBasicsTests.cs`.

**Interfaces:**
- Consumes: `Plan` and `AttackFaces` (Task 11).
- Produces: `TargetPreview.Attack` and `WeaponAttackPreview`.
  - `Warnings` holds `Weapons.StrainedReason` iff `plan.Strained`, and `Weapons.UntrainedReason` iff `!plan.Spec.Trained && (Source.Kind is not (AttackKind.Improvised or AttackKind.Unarmed) || Source.Haft)`, in that order. Improvised blows are untrained by rule, not by the unit; the haft is the exception, because it is a trained blow of the pike (ruling 3, WA-23) and loses proficiency only when the unit is untrained in the pike's family.
  - `Weapon` is `Source.Item?.Id`.
  - `Pay` here gets no weapon instance until Task 14.

- [ ] **Step 1: Write the failing tests.**
  - `Each_kind_previews_its_ability_parts_and_Exploit` (`[Theory]`: melee rapier, reach pike at 2, haft pike at 1, throw dagger, launcher longbow, improvised longsword, unarmed). It asserts `Attack.Kind`, `Attack.Ability`, `Attack.Weapon`, `Parts` and `ExploitDice`, against `WeaponAttack.Plan` on the same paid state.
  - `Strained_and_untrained_warn_but_do_not_refuse`: `Error == None`; `Warnings == ["StrengthThreshold"]` for a Strained unit; `["UntrainedWeapon"]` under `WithUntrainedUnits`; both in that order when both apply. A pike haft at distance 1 (`Hero(str: 1)`, not Strained) under `WithUntrainedUnits` warns `["UntrainedWeapon"]`; an improvised longsword with the unit trained warns nothing.
  - `Weapon_odds_are_attack_odds`: `Kind == ContestKind.Attack` and the `Chance` equals `AttackFaces`' hits over faces.
  - `PreviewTests` stays green unedited.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the full suite and the verification commands.**
- [ ] **Step 5: Commit.** "M1-16b-2: the weapon attack preview, with the StrengthThreshold and UntrainedWeapon warnings (RM:963-966)".

### Task 13: The resolution's weapon branch, the events, the Exploit write, and the client's quiet cases

**Files:**
- Modify: `src/Core/Abilities/Resolution.cs`:
  - `Use` (`:73-90`): remove the `NotSupportedException`. Normalise `mode ?? Melee` for a weaponAttack. (`Pay` gets its weapon instance in Task 14.)
  - `ResolveTarget` (`:445-500`): a weapon branch before `:455`, in this order:
    1. `plan = WeaponAttack.Plan(rules, s, use.User, use.Ability, use.Mode!.Value, target)`;
    2. raise `AttackDeclared(user, target, plan.Source.Kind, plan.Setup.Mode, false, plan.Spec.Ability, plan.Source.Item?.Id)`;
    3. `CombatDraw.D20(s, plan.Setup.Mode)`;
    4. the existing `ReactionTrigger.AttackRoll` window (`:475-496`). An `askMe` candidate throws the Task 15 `NotSupportedException`;
    5. the weapon decide: `Contests.ResolveAttack(windowSetup, roll)`, then `AttackRolled`, then, on a hit, `LandWeapon`.
  - New `private static GameState LandWeapon(…, AttackPlan plan, bool crit, …)` (Task 17 appends a trailing `extraEffects` parameter):
    1. if `plan.ExploitDice > 0`, write the attacker's `LastUsed` entry `exploit = s.TurnId` (rebuild only the attacker's unit);
    2. `Land` with `plan.Parts`: `Land` (`:672-732`) takes a parts argument, and the record path passes `ability.Damage`;
    3. then `ExploitApplied(user, plan.ExploitDice, plan.Source.Die.Sides, false)` iff `ExploitDice > 0 && s.Ended is null`.
  - The doc `:41-45`: the `Use` event list, with `AttackDeclared` and `ExploitApplied` placed (WA-52).
- Modify: `src/Core/Engine/Events.cs`, beside `AttackRolled` (`:102`):
  - `public sealed record AttackDeclared(UnitId Source, UnitId Target, AttackKind AttackMode, RollMode RollMode, bool Aim, Ability Ability, string? Weapon) : GameEvent;`
  - `public sealed record ExploitApplied(UnitId Source, int Dice, int DieSides, bool ViaAim) : GameEvent;`

  Neither is in `Dispatchable` (`Engine.cs:386-398`).
- Modify: `dungeon-ttrpg/scripts/GameController.cs` `Play`: beside `:179-182`, `case AttackDeclared: case ExploitApplied: return false; // M1-16b's attack markers; the demo shows no rolls yet`.
- Modify: `src/Core/Run/Versions.cs`: extend the version-13 sentence ("`act.attack` resolves through W 7.5 with Exploit once per turn").
- Test: new `tests/Core.Tests/WeaponResolutionTests.cs` and `tests/Core.Tests/ExploitTests.cs`; `tests/Core.Tests/WeaponTargetingTests.cs` (the re-runs below).

**Interfaces:**
- Consumes: Tasks 2–5 and 9–12.
- Produces: the weapon resolution path, the two events, and `LandWeapon`. Its event order for one target is (Resolution.cs: `Use` `:79-87`, the window `:491-494`, `Land` `:686-704`, `Targets` `:276-277`):
  `AbilityUsed` → `AbilityCostPaid` → `TargetsLocked` → `AttackDeclared` → [`ReactionTaken`] → `AttackRolled` → `DamageRolled` → harm events → [forced-movement events, from a stored `forcedMovement`] → effects → `ExploitApplied` → `AbilityResolved` → [the Hidden end's `ConditionEnded`].

- [ ] **Step 1: Write the failing tests.** Forced hits use `Exposed` and forced misses `Guarded` on the target. Seeds are picked with the `SeedWhere` pattern (`AskMeTests.cs:109-120`), and each test asserts its precondition (hit, miss or crit).
  - **`WeaponTargetingTests` re-runs** (Task 10 checked these through `CheckTarget` only): `Reach_attacks_over_a_unit`, `Unarmed_with_an_empty_hand_is_ok`, `A_longbow_reaches_its_range`, `A_dagger_throws_to_its_thrown_range`, `A_haftless_minReach_2_weapon_is_TooClose_at_1` (at 2) and the in-combat half of `Attack_on_an_ally_is_legal_in_combat_and_NotInCombat_outside` each gain an `Engine.Apply` (`WeaponFixtures.Use`) assert of `None`.
  - **`WeaponResolutionTests`:**
    - `A_hit_raises_the_events_in_order`: the event types via `UseAbilityTests.Types` (`:77`) equal the order above, with no `ReactionTaken`, no forced movement, no Hidden end and no `ExploitApplied` in a Normal-mode hit.
    - `A_miss_has_no_damage_and_no_Exploit`: `… AttackDeclared, AttackRolled, AbilityResolved`.
    - `The_declared_ability_equals_the_preview`: `AttackDeclared.Ability`, `.AttackMode` and `.Weapon` equal the preview's `Attack`.
    - `A_thrown_weapon_stays_with_the_thrower` (plan call 31): a dagger thrown at distance 3 on a hit seed and on a miss seed. After each:
      - the main-hand slot of set A holds the same instance id;
      - `InventoryAssert.Holds` (`InventoryAssert.cs:25`) passes;
      - no `ItemMoved` or `ItemCreated` event is raised.

      A second throw in a new action (`WithActionsPerTurn(2)`) is `Ok`.
    - `Attacks_read_the_active_set` (M1-15b carry, RM:813-815): set A holds a dagger and set B a longsword with an empty off hand.
      - `SwapWeaponSetsCommand`, then `act.attack` at distance 1: the preview and `AttackDeclared.Weapon == "item.weapon.longsword"`, and part 0 is `1d10`.
      - The same with a shield in set B's off hand gives `1d8`.
      - A longsword in set B at distance 2 is refused `OutOfRange`.
    - `A_non_loading_weapon_attacks_twice_in_one_action`: a dagger at N=2.
    - `An_action_cost_weapon_attack_closes_and_never_opens`: a fixture `test.weapon_action` (weaponAttack, cost `action`), registered with `WeaponFixtures.RulesWith`, at N=2 gives counters (0, 0) and `ActionsUsed 1`.
    - `A_weapon_attack_stored_effect_lands_on_a_hit`: a fixture weaponAttack with one stored effect, `AbilityFixtures.Clumsy` (an effect definition in `WeaponFixtures.EffectRecords`, not a condition record). The hit case asserts `EffectApplied(_, AbilityFixtures.Clumsy, foe, new EffectSource(hero))`; the miss case asserts no `EffectApplied`.
    - `An_act_attack_opener_starts_the_fight_and_hits`: out of combat, a hero at distance 1 from a foe. The events contain `CombatStarted`, then `AttackDeclared`, `AttackRolled` and `DamageRolled`, then round 1's `TurnStarted`.
    - `Null_and_explicit_melee_replay_identically`: two command logs, one without `attackMode` and one with `"attackMode":"melee"`, replay to equal digests.
    - **Minimum damage** (Told plainly 1, WA-46; test 2's resolution half):
      - `An_Exploit_hit_deals_at_least_2`: a dagger at Str -3, Dex +3, `test.keen`, over seeds 0–63. Every hitting seed has `DamageDealt.Total >= 2`. At least one seed has part 0 `Raw ≤ 0`; assert that such a seed exists.
      - `A_crit_doubles_dice_not_flats`: a dagger at Str -1, Dex +3, `test.keen`, on a crit seed. Part 0 `Faces.Length == 2` and `Raw == Faces.Sum() - 1`. The Exploit part has `Faces.Length == 2 * ExploitDice`.
      - `A_dagger_rolling_1_at_Str_minus_1_deals_1`: Normal mode, on a seed whose part-0 faces are `[1]`; `DamageDealt.Total == 1`.
    - `Level_5_and_9_units_attack` (WA-13): a rapier at Dex +3 with `test.keen` at levels 5 and 9 gives `ExploitApplied.Dice` 2 and 3.
    - These event pins stay green unedited: `UseAbilityTests.cs:247`, `OpenerTests.cs:229,298,413`, `ReactionTests.cs:134,507`, `AskMeTests.cs:179,223,231,317`, `HeldEventsTests.cs:162`, `OpportunityAttackTests.cs:166,193,478`.
  - **`ExploitTests`** (test 3's "once per turn" half; test 22; WA-51; rapier at Dex +3 with `test.keen` unless named):
    - `Exploit_once_per_turn` (N=2): hit 1 has `ExploitApplied`; hit 2 in the same action has none, and its preview shows `ExploitDice == 0`.
    - `An_Exploit_hit_rebuilds_only_the_attacker` (moved from Task 5): after an Exploit hit, every unit but the attacker and the target is `Assert.Same` as before.
    - `The_next_own_turn_is_fresh`: hit on turn 1; `EndTurn` through the round; on the unit's next turn a hit has `ExploitApplied`.
    - `A_miss_does_not_spend_it` (N=2; the attacker has no roll-mode effect): attack 1 targets foe A (`Guarded` and `test.open`, a miss seed); attack 2 targets foe B (`Exposed` and `test.open`) and hits with `ExploitApplied`.
    - `A_hit_without_advantage_does_not_spend_it` (N=2; the attacker has no roll-mode effect): attack 1 hits foe A (`Exposed` only: Normal mode, no Exploit, no `exploit` entry in `LastUsed`); attack 2 hits foe B (`Exposed` and `test.open`) with `ExploitApplied`.
    - `A_Strength_advantage_hit_does_not_spend_it` (N=2): set A is a longsword (Strength only), set B a rapier. Attack 1 is the longsword with `test.keen` and hits: no Exploit, and `LastUsed` has no `exploit` entry. `SwapWeaponSetsCommand`, then attack 2 with the rapier hits with `ExploitApplied`.
    - `An_opener_Exploit_does_not_block_the_first_turn_Exploit`: an opener hit with Exploit writes `LastUsed = [("exploit", T_decl)]` with `T_decl == CombatStartView(...).TurnId`. The striker's first own turn's hit has `ExploitApplied`.
    - `Exploit_rides_the_part_0_die`: `ExploitApplied.DieSides == plan.Source.Die.Sides` (rapier 8; dagger 4).
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the full suite and the verification commands** (the client build included).
- [ ] **Step 5: Commit.** "M1-16b-2: weapon attack resolution, AttackDeclared and ExploitApplied, Exploit once per turn (W 7.5; WA-49, WA-51, WA-52; lead's call 6)".

### Task 14: The Loading write: the `Pay` weapon instance and one shot per action

**Files:**
- Modify: `src/Core/Abilities/Resolution.cs`:
  - `Use` (`:73-90`): compute `WeaponAttack.LoadingInstance(...)` before `Pay` and pass it.
  - `Pay(RulesContext rules, GameState s, UnitId user, AbilityDefinition ability, int? weaponInstance = null)`:
    - an Attack use that stays open writes `ActionWeapon = weaponInstance` (when non-null); on close it is cleared;
    - a bonus-cost weaponAttack writes `BonusWeapon = weaponInstance`.
- Modify: `src/Core/Abilities/Preview.cs:108`: `Pay(rules, view, user, ability, WeaponAttack.LoadingInstance(...))` for a weaponAttack.
- Modify: `src/Core/Run/Versions.cs`: extend the version-13 sentence ("a Loading weapon shoots once per action").
- Test: new `tests/Core.Tests/WeaponLoadingTests.cs`.

**Interfaces:**
- Consumes: `TurnBudget.ActionWeapon`/`BonusWeapon` (Task 3); `WeaponAttack.LoadingInstance` and the `LoadingSpent` refusal (Task 10); the resolution path (Task 13).
- Produces: the `Pay` weapon-instance parameter (plan call 12).

- [ ] **Step 1: Write the failing tests** (`WeaponLoadingTests`; light crossbow; target adjacent).
  - `Loading_refuses_a_second_shot_in_one_action` (test 11; `WithAttacksPerAction(2).WithActionsPerTurn(2)`):
    1. shot 1 is `Ok`, and the budget has `ActionWeapon == crossbowInstance` and counters (1, 2);
    2. shot 2 is refused `LoadingSpent` (state `Assert.Same`);
    3. an `unarmed` attack is `Ok`; it closes the action, with counters (0, 0) and `ActionWeapon` null;
    4. a shot in the second action is `Ok`.
  - `An_improvised_crossbow_blow_writes_no_weapon_id` (plan call 12): at N=2, an `improvised` blow with the crossbow leaves `ActionWeapon` null, and a shot after it in the same action is `Ok`. This one is green before Step 3 (nothing writes the id yet); it pins that the new write is for launcher shots only.
  - `A_bonus_cost_crossbow_shot_writes_BonusWeapon`: a fixture `test.weapon_bonus` (weaponAttack, cost `bonus`), registered with `WeaponFixtures.RulesWith`, gives `BonusUsed` and `BonusWeapon == crossbowInstance`; the state saves and loads.
  - `The_preview_refuses_the_spent_shot`: after shot 1, the preview of shot 2 reports `Error == LoadingSpent`, as `Engine.Apply` does. (The `Preview.cs:108` weapon id is kept so that the preview's `paid` equals resolution's; no preview output reads it, so Task 19's property covers it only indirectly.)
- [ ] **Step 2: Run them and see them fail.** Before this task nothing writes `ActionWeapon`, so shot 2 is `Ok`.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the full suite and the verification commands.**
- [ ] **Step 5: Commit.** "M1-16b-2: Loading: one shot per action through the budget's weapon ids (W 9.3; WA-38; lead's call 8)".

### Task 15: The frame's weapon fields; suspending and resuming a weapon attack in the reaction window (extends v16)

**Files:**
- Modify: `src/Core/Abilities/AbilityFrame.cs:23-35`: append `AttackMode? Mode = null, int? Weapon = null, Ability? AttackAbility = null, bool Aim = false`. The doc `:6-22` says a Reaction frame's `Setup` is pre-window, and that `Weapon` is always a held instance (call 21).
- Modify: `src/Core/Abilities/Resolution.cs`:
  - `ResolveTarget`: replace the Task 13 `NotSupportedException`. The ask builds the frame with `Mode = use.Mode`, `Weapon = plan.Source.Instance`, `AttackAbility = plan.Spec.Ability` and `Aim = false`.
  - `Continue` (`:107-179`):
    - the window derivation (`:119-124`) gains `_ when ability.WeaponAttack => ReactionTrigger.AttackRoll`;
    - after the window, rebuild `InFlight` with `Mode = frame.Mode` and `PinnedAbility = frame.AttackAbility` (`InFlight` gains `Ability? PinnedAbility = null`);
    - run the weapon decide with `Plan(..., pinned: frame.AttackAbility)` and the window's resulting setup for the hit test;
    - throw `InvalidOperationException` if `plan.Source.Instance != frame.Weapon` or `plan.Setup.Mode != frame.Roll.Mode`;
    - do not raise `AttackDeclared` again.
- Modify: `src/Core/Persistence/Snapshot.cs` `FrameDto` (`:1155-1270`): orders 15–18, all JsonRequired:
  - `attackMode` (string, through `AttackModes`; null for a non-weapon frame);
  - `weapon` (`int?`);
  - `attackAbility` (string, PascalCase `ParseEnum<Ability>`; null);
  - `aim` (`bool?`, written `false`).

  Update `From` and `ToFrame`, and extend the history line.
- Modify: `src/Core/State/StateDigest.cs` `FrameRecord` (`:306-340`): `BeginRecord(20)` → 24, with `OptionalString(20, mode name)`, `OptionalInt32(21, Weapon)`, `OptionalString(22, AttackAbility?.ToString())` and `Bool(23, Aim)`; the comment `:302-305`.
- Modify: `src/Core/State/GameState.cs` `CheckResolution` (`:427-560`):
  - if `Mode` is non-null: `AttackAbility` is Strength or Dexterity, `Weapon` is null or ≥ 1, and `Aim` is false;
  - if `Mode` is null: `Weapon`, `AttackAbility` and `Aim` are null, null and false.
- Pins: `AbilityShapeTests.cs:373,382-385` and `HiddenTests.cs:343,351` (the `"self":…}` tails gain `,"attackMode":null,"weapon":null,"attackAbility":null,"aim":false}`). Add `Assert.Contains` before each Replace-then-Throws (`AbilityShapeTests.cs:383-385`).
- Test: new `tests/Core.Tests/WeaponFrameTests.cs` (helpers copied from `AskMeTests` `:34-127`).

**Interfaces:**
- Consumes: Task 13's branch.
- Produces: the `AbilityFrame` weapon fields, `InFlight.PinnedAbility`, and the weapon arm of `Continue`. Task 16 adds the OnHit frame shape and Task 17 the step-7 suspension in the same decide.

- [ ] **Step 1: Write the failing tests** (owner answer 5: a hero's longsword `act.attack` on a party ally who holds an ask-me ward, `AskMeTests.Asking`, so the frame carries a weapon instance).
  - `A_weapon_attack_suspends_on_a_ward_ask`: the events end `AttackDeclared, DecisionRequested`. The frame has `Mode == Melee`, `Weapon == longswordInstance`, `AttackAbility == Strength` and `Aim == false`.
  - `Save_and_load_across_a_suspended_weapon_attack` (WA-13; pattern `AskMeTests.Save_and_load_across_a_pending_reaction`, `:349-375`):
    - `Save(Load(json)) == json`;
    - answering from the loaded state and from the original gives equal digests and equal events;
    - a CommandLog replay gives an equal digest;
    - `AttackDeclared` appears once across both commands.
  - `Take_and_decline_both_finish_the_attack`: after the answer, `AttackRolled` and, on a hit, `DamageRolled` and `AbilityResolved`.
  - `The_resume_plans_what_the_preview_showed`: a rapier at Dex +3 with `test.keen` against the warded ally. On decline, the resumed hit's `ExploitApplied.Dice` (and its part list) equals the preview's `ExploitDice` (and `Parts`) taken before the use: `Continue` re-plans on the post-window state, and no M1 ward changes a fold input.
  - `Each_frame_field_reaches_the_digest` (template `HiddenTests.cs:336-356`): one row each for `Mode`, `Weapon`, `AttackAbility` and `Aim`.
  - `Bad_weapon_frames_are_format_errors` (`[Theory]`, each guarded by `Assert.Contains`):
    - `attackMode` set with `attackAbility` null;
    - `"aim":true`;
    - `"weapon":0`;
    - `"attackAbility":"Presence"`;
    - `attackMode` null with `"weapon":3`;
    - `"attackMode":"Melee"` (wrong case).
  - `A_resume_with_a_swapped_weapon_throws`: a hand-edited frame whose `weapon` names another instance throws `InvalidOperationException` on answer.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the full suite and the verification commands.**
- [ ] **Step 5: Commit.** "M1-16b-2: the frame's attack fields; a suspended weapon attack saves and resumes (WA-13, lead's call 7); extends save v16".

### Task 16: `DecisionKind.OnHit`, the nullable window and the OnHit load checks (extends v16)

**Files:**
- Modify: `src/Core/State/GameState.cs`:
  - `:112`: append `OnHit` (written by name; no DTO or digest field change);
  - the docs `:107-111`, `:127` and `:130-132`;
  - before-round-1 (`:296-303`, doc `:274-276`): `pending?.Kind is not (DecisionKind.Reaction or DecisionKind.OnHit)`, with the message "…no pending reaction or on-hit decision…";
  - `CheckResolution`: per-kind checks (Step 3). The Reaction-only window checks (`:515-520`, `Enum.IsDefined(f.Window)` and the `OwnSave` pairing) run only under `reaction`, on `f.Window!.Value`. `CheckMoving` (`:575-578`) still requires `Reaction`.
- Modify: `src/Core/Abilities/AbilityFrame.cs`: `ReactionTrigger Window` → `ReactionTrigger? Window`; the doc says an OnHit frame has a null window and the post-window setup.
- Modify: `src/Core/Persistence/Snapshot.cs`:
  - `FrameDto.From` (`:1183`, the window at `:1196`) writes `Window = f.Window?.ToString()`, so an OnHit frame writes `"window":null`. (`Nullable<T>.ToString()` returns `""` for null, which would then fail to parse.)
  - `FrameDto.ToFrame` (`:1255`) parses `window` only when it is non-null;
  - the pending comment `:335-341` names OnHit;
  - extend the history line.
- Modify: `src/Core/State/StateDigest.cs` `FrameRecord` field 9 (today `w.Enum(9, f.Window)`, `:328`): `w.OptionalString(9, f.Window is { } window ? Enum.GetName(window) ?? throw new ArgumentException($"Unknown window {window}.", nameof(f)) : null);`, copying the aim field's pattern at `:325`. (The pattern variable must not be `w`, the writer parameter at `:308`: CS0136. `Enum.GetName` returns `string?`, so an undefined value must throw, as `CanonicalWriter.Enum` does at `CanonicalWriter.cs:166-169`.) This adds a `01` presence tag before the window name (`CanonicalWriter.cs:200-213`), so a Reaction frame's digest bytes change. Task 15 already changes every frame record (20 → 24 fields) and no frame digest is pinned, so this is accepted.
- Modify: `src/Core/Abilities/Resolution.cs`: `Continue` passes `frame.Window!.Value` to `Reactions.Take` (`:151`) and to its window reads, after its kind check. No behaviour change.
- Test: new `tests/Core.Tests/OnHitFrameTests.cs`; `CombatStartTests.cs`.

**Interfaces:**
- Consumes: the Task 15 frame fields; the `test.onhit` shape from Task 8.
- Produces:
  - `DecisionKind.OnHit`, the nullable `AbilityFrame.Window`, and the per-kind `CheckResolution`.
  - `WeaponFixtures.OnHitFixture`: `test.onhit` redefined on `WeaponFixtures` (cost onHit, pool `pool.fight`, one effect applying `AbilityFixtures.Clumsy`, which `WeaponFixtures.EffectRecords` holds). Register it through `RulesWith`. Task 17 uses it too.
  - `OnHitFrameTests.OnHitPending(...)`: a hand-built valid OnHit state. A hero holding `act.attack`, a dagger and `test.onhit` holds the turn; the foe is `Exposed`; `Pending` is an OnHit decision (`Unit == hero`, `Source == hero.Pos`, options `[0, 1]`); the frame has `Window == null`, a setup and roll that hit, `Candidate == "test.onhit"`, `Mode == Melee`, `Weapon == daggerInstance` and `AttackAbility` set.

Plan call 19 is answered (party only, 2026-12-09): the foe-user row below follows it.

- [ ] **Step 1: Write the failing tests** (`OnHitFrameTests`, on `OnHitPending`).
  - `A_hand_built_OnHit_state_loads_and_round_trips`: `GameState.Create` accepts it; the JSON contains `"kind":"OnHit"` and `"window":null`; `Save(Load(json)) == json`; the digest is equal.
  - `A_marker_with_an_OnHit_decision_loads`: the same before round 1, with the hero's `Unit.Opener` set and `Combat.BeforeRound1`.
  - `CombatStartTests`' "marker with nothing pending" row (`~:373`) still refuses, unedited.
  - `Bad_OnHit_frames_are_format_errors` (`[Theory]`, each a hand edit of the `OnHitPending` JSON guarded by `Assert.Contains`):
    - an OnHit decision with no frame;
    - an OnHit frame with a window;
    - with a save difficulty;
    - with `attackMode` null;
    - with a setup and roll that miss;
    - the decision unit ≠ the user;
    - the source off the user's square;
    - a user not holding the candidate;
    - a user that holds neither the turn nor the opener;
    - a foe user (plan call 19, per the owner's answer: drop this row if the owner rejects the proposal);
    - options `[0, 1, 2]`;
    - an OnHit decision with a `Moving` frame.
  - `Each_frame_field_reaches_the_digest` (Task 15) gains a row: `Window` null versus `AttackRoll`.
  - Every `AskMeTests` and `WeaponFrameTests` save-and-load test stays green unedited (the Reaction frame still writes its window by name).
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.** **`CheckResolution` per kind** (`reaction`, `onHit`, `asking = reaction || onHit`):
  - Reaction keeps today's checks.
  - OnHit requires:
    - `Window == null` and `SaveDifficulty == null`;
    - `Mode` non-null;
    - `Contests.ResolveAttack(f.Setup, f.Roll).Hit`;
    - the user holds `Candidate`, and is party (plan call 19, per the owner's answer);
    - the user holds the turn, or `BeforeRound1` and `user.Opener != null`;
    - `pending.Unit == f.User` and `pending.Source == user.Pos`;
    - options `[0, 1]`.
- [ ] **Step 4: Run the full suite and the verification commands.**
- [ ] **Step 5: Commit.** "M1-16b-2: DecisionKind.OnHit, the nullable frame window and the OnHit load checks (ruling 4, owner answer 2); extends save v16".

### Task 17: The step-7 suspension: `ContinueOnHit`, chained asks, the opener and the client labels

Task 16 waits for the owner's answer to plan call 19, so this task follows it.

**Files:**
- Modify: `src/Core/Abilities/Resolution.cs`:
  - the class doc `:17-26` (suspension: Reaction or OnHit; WA-52);
  - `Suspend` (`:551-558`) gains `DecisionKind kind` and `UnitId decider` (`Locked[Index]` for Reaction, `User` for OnHit);
  - the weapon decide: after `AttackRolled` on a hit, suspend at step 7 (Step 3);
  - `Continue` stops and writes `Harmful` (as at `:257-261`) when the weapon continuation re-suspends, and does not run `Targets` on;
  - new `internal static (ImmutableArray<GameEvent> Events, GameState Next) ContinueOnHit(RulesContext rules, GameState s, bool take)`, the same shape as `Continue` (`:107`), so `ResolveOnHit` builds the `StepResult` as `ResolveReaction` does;
  - factor `Land`'s effect loop (`:701-732`) into `private static GameState ApplyEffects(…, ImmutableArray<AbilityEffect> effects, …, DamageEvent mark, …)`;
  - `LandWeapon` (Task 13) gains a trailing `ImmutableArray<AbilityEffect> extraEffects = default`. After `Land` applies `ability.Effects` through `ApplyEffects`, it applies `extraEffects` (when not default) through `ApplyEffects` with the same `DamageEvent` mark, then raises `ExploitApplied`. The decline path and the no-ask path pass `default`.
- Modify: `src/Core/Engine/Engine.cs`:
  - `ApplyAnswer` (`:1339-1344`): `DecisionKind.OnHit => ResolveOnHit(state, pending, answer.OptionIndex, rules)`;
  - new `ResolveOnHit`, mirroring `ResolveReaction` (`:1354-1366`) and returning `[DecisionResolved(pending.Id, pending.Unit, option), .. events]`;
  - the `ApplyOpener` doc `:438-457`.
- Modify: `dungeon-ttrpg/scripts/DecisionPanel.cs:27-39`: a kind switch. ShrineBoon gives `$"Boon {n}"`; Reaction and OnHit give option 0 "Decline" and option 1 "Take".
- Modify: `src/Core/Run/Versions.cs`: extend the version-13 sentence ("the own-turn `onHit` choice at W 7.5 step 7").
- Test: new `tests/Core.Tests/OnHitDecisionTests.cs`; `DecisionTests.cs`.

**Interfaces:**
- Consumes:
  - `WeaponFixtures.OnHitFixture` and `DecisionKind.OnHit` (Task 16);
  - the Task 15 frame;
  - `AbilityFixtures.PoolTable` (`:85-90`).
- Produces: `ContinueOnHit`, `Engine.ResolveOnHit`, the generalised `Suspend`, and `LandWeapon`'s `extraEffects`.

- [ ] **Step 1: Write the failing tests** (`OnHitDecisionTests`; a hero with `act.attack`, a dagger and `test.onhit`, against an `Exposed` foe).
  - `An_own_turn_hit_asks`:
    - the events end `AttackDeclared, AttackRolled, DecisionRequested`, with no `DamageRolled`;
    - `Pending.Kind == OnHit`, `Unit == hero`, `Source == hero.Pos` and `Options == [0, 1]`;
    - the frame has `Window == null`, `Candidate == "test.onhit"`, the post-window `Setup` and the weapon fields set.
  - `Take_pays_and_lands_the_effect`: the events are `DecisionResolved, AbilityCostPaid(hero, "test.onhit", default, [pool.fight spend]), DamageRolled, …harm…, EffectApplied(_, AbilityFixtures.Clumsy, foe, new EffectSource(hero)), [ExploitApplied], AbilityResolved`. (`test.clumsy` is an effect definition, so `Land` raises `EffectApplied`, not `ConditionApplied`.) The pool is spent by 1. There is no second `AttackRolled` or `AbilityUsed`.
  - `Decline_equals_not_holding_it`: the same seed and a twin state without `test.onhit` give equal `DamageRolled`, an equal final `Rng` and equal HP.
  - `No_ask` (`[Theory]`):
    - a miss;
    - an empty `pool.fight`;
    - off-turn: a direct `Resolution.Use` while another unit holds the turn (plan call 30);
    - an `AttackResolve` hit (`test.strike`, which holds `test.onhit`);
    - a foe user given `test.onhit`, attacking with `AttackMode.Unarmed` (enemies hold no items, so a foe's `melee` is `NoWeapon`): no decision and damage lands. This row follows the owner's answer to plan call 19.
  - `A_ward_ask_then_an_onHit_ask_are_two_decisions` (the hero attacks a warded ally, owner answer 5):
    - answer the ward with decline: the next events end `AttackRolled, DecisionRequested` (OnHit), with no `AbilityResolved`;
    - `Resolution.Held` is the concatenation of both commands' dispatchables;
    - `Harmful` is true;
    - answer take: it ends `AbilityResolved`.
  - `An_opener_hit_asks_before_round_1` (owner answer 2):
    - an `act.attack` opener that hits suspends with `Combat.BeforeRound1` and `Unit.Opener` set;
    - a move is refused `DecisionPending`;
    - the answer's events end `AbilityResolved`, then `TurnStarted` for slot 0, round 1.
  - `An_opener_turn_pool_onHit_spend_merges_into_the_charge`: with the fixture on `pool.turn`, after take `Unit.Opener.TurnPools` holds the merged spend, and the state loads.
  - `Save_and_load_while_OnHit_is_pending`: the JSON contains `"kind":"OnHit"` and `"window":null`; `Save(Load(json)) == json`; the digest is equal; the answer from the loaded state equals the answer from the original; the CommandLog replay is equal.
  - `ContinueOnHit_throws_for_a_bad_candidate`: a candidate whose cost is not onHit, and a frame ability that is not a weapon attack, each throw `InvalidOperationException`.
  - `DecisionTests.Answer_to_an_unsupported_decision_kind_throws` (`:91-97`) stays green.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.**
  - **The step-7 gate.** It requires:
    - the user is a party unit (plan call 19, per the owner's answer); and
    - `s.Combat.HoldsTurn(user)`, or (`Combat.BeforeRound1` and `user.Opener != null`); and
    - the first held ability, in ordinal order, with cost `OnHit` and `AbilityUse.Payable(...) == None`.

    If all hold, `Suspend(OnHit, decider: user)`. Otherwise go straight to `LandWeapon`.
  - **`ContinueOnHit`:**
    1. the rules checks; clear `Pending`/`Resolution`;
    2. decline: suspend again on the next payable onHit candidate after `frame.Candidate`, or else `LandWeapon` (no `extraEffects`);
    3. take: `Pay` (OnHit) and the pool spend; then `AbilityCostPaid`; then `LandWeapon(..., extraEffects: onHit.Effects)`, which applies them after the weapon's own effects (W 7.5 step 11) with the same `DamageEvent` mark and then raises `ExploitApplied`; then `Targets(..., Index + 1, ...)`.

    An opener's `RefillTag.Turn` pool spend is merged (sorted by pool id, summed) into `Unit.Opener.TurnPools`.
- [ ] **Step 4: Run the full suite and the verification commands** (the client build included).
- [ ] **Step 5: Commit.** "M1-16b-2: the onHit step-7 pending decision; opener and chained asks (ruling 4, WA-33, owner answer 2)".

### Task 18: The monster-attack profile seam and `natural.*` (rules only; no save change)

**Files:**
- Create: `src/Core/Items/MonsterAttackProfile.cs`:
  - `public sealed record NaturalAttack(DamageType Type, int Reach);`
  - `public sealed record MonsterAttackProfile(UnitId Unit, string AbilityId, int Flat, ItemDefinition? Item, bool OffHandEmpty, NaturalAttack? Natural);`

  Its ctor throws `ArgumentException` unless:
  - exactly one of `Item`/`Natural` is set;
  - `Natural` is set iff `AbilityId` starts with `MonsterWeapons.NaturalPrefix`;
  - `MonsterWeapons.FlatOk(Flat)`;
  - `Item` is a weapon (`Category == Weapon`, `Weapon` non-null);
  - `1 ≤ Natural.Reach ≤ WeaponsTuning.Default.ReachMax`.
- Modify: `src/Core/Items/MonsterWeapons.cs`: `public const string NaturalPrefix = "natural.";` and the `NaturalDie` doc `:60-65`, rewritten as built.
- Modify: `src/Core/Effects/RulesContext.cs`:
  - `Seams` appends `ImmutableArray<MonsterAttackProfile> MonsterProfiles`;
  - `internal ImmutableArray<MonsterAttackProfile> MonsterProfiles { get; }`;
  - `internal RulesContext WithMonsterProfiles(ImmutableArray<MonsterAttackProfile> profiles)`. It throws `ArgumentException` unless:
    - the input is sorted by `(Unit.Value, AbilityId ordinal)` with no duplicates;
    - each ability exists and is `weaponAttack`;
    - an item profile's record declares an ability (so `act.attack` can never have a profile);
    - an item profile's family resolves;
  - `internal MonsterAttackProfile? MonsterProfile(UnitId unit, string abilityId)` (a linear scan).
- Modify: `src/Core/Abilities/AbilityUse.cs` `Usable`: after UnknownAbility (`:240`), `InvalidOption` when:
  - (a) `ability.WeaponAttack && ability.DeclaredAbility is not null && rules.MonsterProfile(user, id) is null` (the hero-held refusal, lead's call 1); or
  - (b) the id starts with `NaturalPrefix` and there is no profile.
- Modify: `src/Core/Abilities/WeaponAttack.cs`:
  - `AttackSource` appends `MonsterAttackProfile? Profile = null`;
  - `Ready` replaces the Task 10 stub with: a profile use whose mode is not `Melee` → `InvalidOption`;
  - `Source`'s profile branch:
    - die `MonsterWeapons.Die(rules.Weapons, item.Weapon!, level, unit.Rank == UnitRank.Minion, profile.OffHandEmpty)` or `MonsterWeapons.NaturalDie(rules.Weapons, level, minion)`, count 1;
    - the type is the item's `DamageType` or `Natural.Type`;
    - the range is `Weapons.Reach` (or `[1, Range]` for a launcher), or `[1, Natural.Reach]`;
    - no auto-haft (`TooClose`);
    - `Instance` null;
    - the kind follows the plan call 1 mapping on the `Melee` input: an item with `Range` is `Launcher`; otherwise distance ≥ 2 is `Reach` and distance 1 is `Melee`. A natural attack is `Melee` at distance 1 and `Reach` at distance ≥ 2, with `Natural` true, `Item` null and `Die = new WeaponDice(1, NaturalDie(...))`. So a crossbow profile gets the W 9.2 shooting-in-melee disadvantage, and `AttackDeclared.AttackMode` reports `Launcher` for its shot;
  - `LoadingInstance` is null for a profile;
  - `Plan`'s profile branch:
    - the ability is `DeclaredAbility ?? Strength`, with no choice;
    - trained is `true` for natural, else `Training.IsTrained(rules, paid, user, FamilyOf(item))`;
    - Strained is judged by the item, never on natural;
    - part 0 is `DamagePart(type, 1, die, Flat + (launcher && Dexterity ? PrecisionAt(level) : 0))`, with no ability term;
    - Exploit follows the Task 11 rule (the id gate excludes natural).
- Modify: `src/Core/Abilities/Resolution.cs`: `AttackDeclared.Weapon = plan.Source.Item?.Id`, which already holds for a profile item.
- Modify: `src/Core/State/GameState.cs:20-21`: the `UnitRank` doc (the profile die reads it, M1-16b-2).
- Modify: `src/Core/Items/Training.cs:15-19` (natural is answered trained, as built).
- Modify: `src/Core/Run/Versions.cs`: extend the version-13 sentence ("monster profile and `natural.*` attacks (fixture seam)").
- Modify: `tests/Core.Tests/WeaponFixtures.cs`: add these records as public fixtures (`MonsterStrike`, `MonsterShot`, `NaturalBite`, `NaturalDexBite`), so Task 19 can reuse them:
  - `test.monster.strike` (weaponAttack, cost `attack`, declares Strength);
  - `test.monster.shot` (declares Dexterity);
  - `natural.bite` (no declared ability);
  - `natural.test_dex_bite` (declares Dexterity).
- Test: new `tests/Core.Tests/MonsterAttackTests.cs`. Fixtures are `WeaponFixtures.RulesWith([...])` plus the four records above.

  The foe is `WeaponFixtures.Foe(...) with { Rank, Stats = Fixtures.EnemyStats with { Level = L }, Abilities = [...] }`.

**Interfaces:**
- Consumes: Tasks 1 and 10–17.
- Produces: `MonsterAttackProfile`, `NaturalAttack`, `MonsterWeapons.NaturalPrefix`, `RulesContext.WithMonsterProfiles` and `RulesContext.MonsterProfile`.

- [ ] **Step 1: Write the failing tests** (`MonsterAttackTests`; each asserts plan part 0, and the resolution `DamageRolled.Roll.Parts[0].Part` agrees).
  - `A_profile_attack_rolls_one_die_from_the_row_and_the_row_flat` (test 15):
    - L4 standard greatsword, flat 2: `1d6+2`;
    - L10 greataxe: `1d12`;
    - L7 longsword with `OffHandEmpty` true: `d10`, and false: `d8`.
  - `A_minion_profile_steps_its_die_down` (test 25): L2 minion longsword `d4`; L4 minion greataxe `d6`.
  - `Natural_bites_by_level_and_rank` (test 25): L0 minion `d4` flat 0; L2 minion `d4`; L5 minion `d6`; L5 standard `d8`.
  - `Profile_damage_has_no_ability_term`: monster Strength -2 and +3 both give part 0 flat = the profile flat.
  - `A_Dexterity_profile_takes_Exploit_with_its_one_die`: an L1 dagger profile, `test.monster.shot`, `test.keen`. Exploit is `1d4` at L1, 2 dice at L5 and 3 at L9, once per turn. `test.monster.strike` gets none.
  - `A_Dexterity_profile_takes_Exploit_on_its_versatile_die` (test 22's versatile half): an L7 longsword profile on `test.monster.shot` with `OffHandEmpty` true and `test.keen`. Part 0 is `1d10` and part 1 is `DamagePart(Slashing, ExploitDiceAt(7), 10, 0)`.
  - `A_natural_attack_never_takes_Exploit_even_declared_Dexterity` (owner answer 4): `natural.test_dex_bite` with `test.keen` has `ExploitDice == 0`.
  - `Natural_attacks_count_as_trained`: under `WithUntrainedUnits([monster])`, `natural.bite` keeps proficiency while the same monster's item profile loses it.
  - `The_profile_is_keyed_on_presence_not_faction` (lead's call 13): a Party unit with a profile uses `test.monster.strike` with the one-die rule. An Enemy without one is refused `InvalidOption` on `test.monster.strike` and on `natural.bite`.
  - `A_hero_held_weapon_attack_that_declares_an_ability_is_refused`: `InvalidOption` in `CheckUsable`, `CheckTarget`, `Preview` and `Engine.Apply`.
  - `A_profile_pike_is_TooClose_at_1`: no haft for profiles (call 25).
  - `A_profile_throws_nothing`: the `throw`, `improvised` and `unarmed` modes on `test.monster.strike` are `InvalidOption`.
  - `WithMonsterProfiles_refuses_bad_profiles` (`[Theory]`):
    - a negative flat;
    - both of item and natural, or neither;
    - natural on a non-`natural.` id;
    - an unsorted list;
    - a duplicate `(unit, ability)`;
    - an unknown ability;
    - a non-weaponAttack ability;
    - an item profile on `act.attack`;
    - a non-weapon item (a shield);
    - natural reach 0 and 4.
  - `A_Dexterity_crossbow_profile_takes_Precision` (test 4, profile half): a light-crossbow profile, `test.monster.shot`, flat 1, at L1 with `WithWeaponsTuning(on)`: part 0 flat 2. Off: 1.
  - `A_crossbow_profile_shooting_in_melee_has_disadvantage`: a light-crossbow profile on `test.monster.shot` with a hostile adjacent gives `plan.Source.Kind == Launcher`, `plan.RangedInMelee` true, `Setup.Mode == Disadvantage` and `AttackDeclared.AttackMode == Launcher`.
  - `A_natural_attack_kind_follows_the_distance`: `natural.bite` with `Natural.Reach` 2 is `Melee` at distance 1 and `Reach` at 2, with `Item` null and `Natural` true.
  - `A_suspended_profile_attack_round_trips`: a foe's `test.monster.strike` on a hero with an ask-me ward. Save and load with the **same** seam'd rules; the answers are equal. The frame has `Weapon == null` and `AttackAbility == Strength`.
  - `Every_seam_keeps_every_table_and_every_other_seam` (Task 1): `WithMonsterProfiles` joins both chain orders.
- [ ] **Step 2: Run them and see them fail.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the full suite and the verification commands.**
- [ ] **Step 5: Commit.** "M1-16b-2: the monster-attack profile seam and natural.* attacks (ruling 1, WA-14, lead's call 13)".

### Task 19: The box-3 property: the preview equals the resolution for every shipped weapon and mode

**Files:**
- Create: `tests/Core.Tests/PreviewKit.cs` (`internal static class PreviewKit`).
  - Move `Faces`, `Outcomes`, `Product` and `Ratio` there from `PreviewTests.cs:592,641,652,671` with their bodies unchanged and their access changed from `private static` to `internal static`.
  - Move `Mean` (`:622`) as `internal static Rational Mean(RulesContext rules, GameState s, TargetPreview t, bool crit)`, with `Damage.Resolve(rules, ...)` in place of `Rules` (`PreviewTests`' private field, `:76`).
  - In `PreviewTests`, delete the five methods and call `PreviewKit.Faces`, `PreviewKit.Mean(Rules, ...)` and `PreviewKit.Ratio`; that is its only other edit.
- Create: `tests/Core.Tests/WeaponPreviewTests.cs`.

**Interfaces:**
- Consumes: everything above. Production code does not change in this task; if the property finds a drift, fix it in the task that owns the code, as a separate commit named for it.

- [ ] **Step 1: Write the test.**
  - **Generator.** `public static TheoryData<string, AttackMode, int> Cases()` over the 15 `item.weapon.*` records plus `"none"`, crossed with the four modes and seeds 0–7. Each case uses a `System.Random` in the test only, seeded with the fixed integer `itemIndex * 1000 + (int)mode * 100 + seed` (never `string.GetHashCode`, which is randomised per process). It randomises:
    - Strength and Dexterity in -3..+5, and the level from {0, 1, 4, 5, 8, 9, 12};
    - the off hand: empty, a shield, or a dagger, only when the main hand is one-handed or versatile; a two-handed main (`equip.slot` `twoHand`) always has an empty off hand;
    - the distance: 1, 2, 3, the item's range, or range + 1;
    - an adjacent hostile, present or absent;
    - roll-mode effects: none, `test.keen`, `test.shaky`, or both;
    - Exploit spent or fresh (`LastUsed`);
    - `WithUntrainedUnits` on or off;
    - Strength below the family threshold, on or off;
    - the target AC.

    One bucket (seed 7) uses `WithWeaponsTuning(on)`. Add one `[Theory]` row group for the profile item (`WeaponFixtures.MonsterShot` with a light crossbow) and one for `WeaponFixtures.NaturalBite` (Task 18).
  - **`Preview_equals_resolution(item, mode, seed)`.**
    - `p.Error == r.Error`.
    - On `Ok`:
      - the preview `Attack.Kind`, `.Ability` and `.Weapon` equal `AttackDeclared`'s;
      - the preview `Setup` matches `AttackRolled.Result` (`AttackResult(Roll, Total, Target, Hit, Crit)`, `Contests.cs:18`; the property has no wards): `Result.Target == Setup.Target`, `Result.Roll.Mode == Setup.Mode` and `Result.Total - Result.Roll.Kept == Setup.Bonus`;
      - `Parts` equals `DamageRolled.Roll.Parts.Select(x => x.Part)` on a hit;
      - the Exploit part is present iff `ExploitApplied` is raised;
      - `DamageDealt.Total == Damage.Resolve(...)`;
      - the warnings never change `Error`.
  - **`Weapon_preview_odds_are_exact`.** For cases whose brute-force outcome count is ≤ 100 000, where the count is the product over `t.Parts` of `part.Sides^(2·part.Dice)` (the crit count, the larger one; `PreviewKit.Product` is the iterator, not a count), the preview `Chance` and `ExpectedDamage` equal `PreviewKit`'s brute force. Assert at least one such case per mode.
  - **`The_property_covers_every_kind`**: one `[Fact]` that loops `Cases()` itself (the pattern of `PreviewTests.cs:587-588`). Do not collect flags across the theory: xUnit has no default test order. These are each seen `Ok`: melee, reach, throw, launcher, improvised, haft and unarmed. These are each seen refused with `OutOfRange`, the kind taken from `WeaponAttack.Source` (which returns the selected source with `OutOfRange`, Task 10): melee, reach, throw, launcher, improvised and unarmed. The haft is never range-refused, because it exists only at d = 1. These are each seen at least once: a crit, advantage, disadvantage, Exploit applied, an untrained use, a Strained use and Precision on.
- [ ] **Step 2: Run it and see it pass.** If it fails, the failure is a drift: fix it in the owning code under its own commit, then rerun.
- [ ] **Step 3: Run the full suite and the verification commands.** Keep the run time of `WeaponPreviewTests` under 30 s. If it is slower, cut the seeds from 8 to 4.
- [ ] **Step 4: Commit.** "M1-16b-2: preview equals resolution for every shipped weapon and mode (box 3 for the attack)".

### Task 20: Docs, carries and evidence

**Files:**
- Modify: `docs/roadmap/README.md`: a new "M1-16b-2 notes for owners" section after "M1-16b-1 notes for owners" (`:1018-1035`); the W 21.1 table's rule-5 row (`:998`); "Next step to start" (`:1076`).
- Modify: `docs/roadmap/m1-vertical-slice.md`: box 1's share list (`:875-889`); box 3 (`:898`); the M1-16b carries (`:901-962`); the M1-16c, M1-16d, M1-16e, M1-19, M1-20, M1-22 and M1-23 carry lists.
- Modify: `docs/effects-vocabulary.md:379`: the costs row says `onHit` loads and is built in M1-16b-2 (the own-turn choice), the off-turn policy is M1-16d and M1-16e's, and `onEvent` is M1-20's.

- [ ] **Step 1: README notes for owners.**
  - The five owner answers.
  - Plan calls 1–32, one line each.
  - Versions:
    - save 16 and rules 13;
    - the record field counts `StateRecord` 25, `UnitRecord` 19, `BudgetRecord` 12 and `FrameRecord` 24;
    - content hashes regenerated (Manifest and Display; GenContent unchanged).
  - Every re-pinned literal, by test name (the Task 2, 3, 5 and 15 lists).
  - The departures and readings flagged for the owner: plan call 6 (weaponAttack records accept only `{shape: single}`, against REC lead's call 1 / WA-13), call 12 (Loading limits shots, not blows), call 13 (the `turnId` raise at a declaration with no opener), call 18 (one onHit take per hit: owner answer 2026-12-09, provisional) and call 19 (party-only onHit asks: owner answer 2026-12-09, narrowing ruling 4 for M1).
  - "Goldens moved: none" (name the five from Global Constraints).
  - "Recorded version-15 saves and logs are refused."
  - The intended `NotSupportedException` steps no longer exist at the end of the PR.
  - Test 22's versatile-Exploit half: no M1 hero weapon is both versatile and Dexterity-rollable, so it is pinned on a monster profile (`MonsterAttackTests.A_Dexterity_profile_takes_Exploit_on_its_versatile_die`).
  - `FrameRecord` field 9 is `OptionalString` (tag `01` + the name for a Reaction frame, `00` for OnHit; Task 16), so every Reaction frame's digest bytes moved.
- [ ] **Step 2: README W 21.1 rule-5 row.** Append to the Where cell: "; a `weaponAttack` record that declares `ability` is refused when held by a unit with no monster profile (`AbilityUse.Usable`, `InvalidOption`; `MonsterAttackTests.A_hero_held_weapon_attack_that_declares_an_ability_is_refused`)". Keep 4 cells and the Kind `check + refusal`. Run `dotnet test tests/Core.Tests --filter FullyQualifiedName~W211CheckTests`.
- [ ] **Step 3: RM done-when.**
  - Under box 1 add "M1-16b-2's share:", with one line per test naming its class.method:
    - 1: `WeaponAttackTests.The_ability_choice`;
    - 2: `Dexterity_damage_with_negative_Strength`, and `WeaponResolutionTests` minimum damage;
    - 3 half: `ExploitTests.*`;
    - 4: `Precision_off_and_on`, `A_Dexterity_crossbow_profile_takes_Precision`;
    - 8: `Reach_attacks_over_a_unit`;
    - 9: `The_pike_hafts_at_1_reaches_at_2_and_is_out_of_range_at_3`, `A_haftless_minReach_2_weapon_is_TooClose_at_1`;
    - 10 and 27: `The_hostile_test_for_shooting_in_melee`;
    - 11: `WeaponLoadingTests.Loading_refuses_a_second_shot_in_one_action`;
    - 12: `Strained_is_one_disadvantage`;
    - 13: `Versatile_follows_the_off_hand`;
    - 15: `MonsterAttackTests.A_profile_attack_rolls_one_die_from_the_row_and_the_row_flat`;
    - 16: `Improvised_and_unarmed`;
    - 22: `Exploit_by_band`, `A_crit_doubles_dice_not_flats`, `A_Dexterity_profile_takes_Exploit_on_its_versatile_die`;
    - 23 half: `Advantage_and_disadvantage_cancel_Exploit`;
    - 25: `A_minion_profile_steps_its_die_down`, `Natural_bites_by_level_and_rank`.
  - Under box 3 add a note: "the attack itself: `WeaponPreviewTests.Preview_equals_resolution` (every shipped family and mode, profile and natural); verbs (16c) and reactions (16d) remain".
  - **Tick neither box.**
- [ ] **Step 3b: RM carries.**
  - In the M1-16b carry list, mark each carry built, with its task's test name.
  - Add to M1-22:
    - the natural attack's type and reach source (the profile in 16b-2);
    - throw, Loading and the haft strike on profiles;
    - the monster at-will cost (16b-2 fixtures use `attack`);
    - `RulesContext.WithMonsterProfiles` is the seam data replaces.

    Do **not** re-add the test-10 exceptions: cite RM:1336-1338.
  - If the owner took the plan call 19 proposal, add to M1-23: "the scorer answers a foe's own-turn step-7 `onHit` choice (M1-16b-2 plan call 19; 16b-2 skips it, `never`)". Do **not** re-add the improvised and unarmed scoring carry: cite RM:1379-1380.
  - Add to M1-19 (or the first step with a class weaponAttack ability):
    - "weaponAttack records accept only `{shape: single}` with no range or count (M1-16b-2 plan call 6); lift `AbilityRules.CheckWeaponAttack` rules 4-6 when a class weaponAttack ability needs its own target spec (REC lead's call 1)";
    - "the budget stores one `ActionWeapon` id, so a second Loading weapon in the same action overwrites the first (M1-16b-2 plan call 12); revisit if Extra Attack lets two Loading weapons share an action".
  - Add to M1-16e: "lift `AbilityRules.CheckOnHit` rules 3 (resolve) and 7 (forcedMovement) for Thunderous's push and Fortitude save at W 7.5 steps 10-11 (M1-16b-2 Task 8). Revisit plan call 18's 'at most one onHit taken per hit': CL 8.3 caps Techniques only, so a charge property may join a Technique on one hit."
  - Add to M1-20: "lift `CheckOnHit` rule 6 (damage parts) for Hew, a separate damage part doubled on a crit (CL 8.3; M1-16b-2 Task 8)".
  - Add to M1-16c: "the off-hand trigger needs its own record of an Attack-action attack this turn: the 16b-2 budget closes to (0, 0) (plan call 11)".
  - Add to M1-16d: "`Resolution.Opportunity` runs through `WeaponAttack` (16b-2 left it `AttackResolve`), where the step-7 off-turn guard (16b-2: `never`) reads the policy". Cite, and do not repeat, the existing off-turn policy carry at RM:1024-1027.
- [ ] **Step 4: "Next step to start":** "M1-16c (verbs and dual wielding), once M1-16b-2 is merged."
- [ ] **Step 5: Verify.** Run the four verification commands, then `dotnet run --project src/Sim -- stream-handles` and `git diff --exit-code` (exit 0).
- [ ] **Step 6: Commit.** "M1-16b-2: docs, carries and owner notes".
