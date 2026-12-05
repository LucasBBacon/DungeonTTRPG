# M1-14b Threatened Zones and Opportunity Attacks Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** this plan finishes roadmap step M1-14. It delivers:
- A step that leaves a hostile's threatened zone provokes an opportunity attack (OA). The OA resolves before the step, while the mover still stands on its old square.
- Disengage stops OAs for the rest of the turn.
- A Frightened mover whose source is in sight provokes no OA (O4, D-24).
- A party reactor set to "ask me" is asked before the OA's roll, through a new suspended move frame that saves and loads.

**Architecture:**
- **Where OAs fire.** `Engine.ApplyMove` is split into check, provoke and step. The provoke stage walks the provokers in unit-id order and resolves each OA through a new no-window `Resolution.Opportunity`. It then takes the step on the post-OA state.
- **Which steps provoke.** Only the mover's own `MoveCommand` step provokes. Forced movement and drag follows never reach `ApplyMove`, so they never provoke.
- **The OA record.** It is a held reaction record with the new `leaveZone` trigger. It carries an attack resolve and damage, and has no target; reach 1 is fixed in code (owner ruling 6). This plan ships no content OA record: it is tested with fixture records (owner, 2026-12-05).
- **Disengage** is content (`act.disengage`, hook `disengage`). It sets a new `TurnBudget.Disengaged` bit.
- **"Ask me"** uses a second suspended frame, `MoveFrame`, kept in a new trailing `GameState.Moving` field beside the M1-11 `AbilityFrame`.
- **Versions:** rules 9, save 13.

**Tech Stack:** C# 12 / .NET 8. Builds on the M1-11 reaction machinery (`Reactions`, `AbilityFrame`, `DecisionKind.Reaction`), the M1-08 `Contests.PrepareAttack`, the M1-10 turn budget, M1-13 `Sight`/`Denials`, and the M1-14a action hooks. Tests use xUnit.

**Spec:** [`docs/roadmap/m1-vertical-slice.md`, M1-14](../../roadmap/m1-vertical-slice.md#m1-14-universal-and-skill-actions), the M1-14b half. It implements:
- **W 8** (threatened zone, opportunity attacks, trigger timing) in `docs/superpowers/specs/2026-11-17-weapons-design.md`, at reach 1 (ruling 6);
- **AB 7.2** (Disengage; the opportunity-attack row) and **AB 7.3** (reaction policies, "ask me", no nesting) in `docs/superpowers/specs/2026-11-16-ability-resource-model-design.md`;
- **CO 18.8 Frightened** (no OAs against it, as ruled by D-24) and **CO 10.1** (forced movement never provokes) in `docs/superpowers/specs/2026-11-16-conditions-design.md`;
- **the M1-10 rulings record** 2.1 (reaction budget; a cut-short move keeps its movement).

## Rulings that bind this step

Owner, 2026-12-04:
1. **The split.** 14b covers threatened zones, OAs, Disengage and "ask me" OAs, at rules 9 and save 13.
4. **O4 / D-24.** While its source is in sight, a Frightened mover provokes no opportunity attack from anyone.
6. **The OA record.** The OA comes from a held OA reaction record (reach 1, attack and damage), which M1-16 replaces with W 8's weapon choice. The "ask me" move frame is built in 14b.

Owner, 2026-12-05:
- **Q1, the drag.** When a grappler drags its Grappled unit, the dragged unit gets no OA on its holder for that step. Other hostiles still get OAs on the holder, because the holder's drag step is its own movement.
- **Q2, the record.** No content OA record ships. 14b builds the trigger, the load rules, the engine path and the move frame, and tests them with fixture records. Heroes get the OA in M1-19 and monsters in M1-22, by then from M1-16's weapon choice.

Earlier rulings that still bind:
- **M1-13b carry.** OAs key on the mover's own `MoveCommand` step, never on `UnitMoved`. Forced movement never provokes.
- **RR10 2.1 item 4.** "A move cut short by a reaction keeps its unspent movement for a later move this turn."
- **RR10 2.1 item 9.** The reaction resets only at the unit's own turn start, at fight start, and on each out-of-combat tick.
- **M1-12a.** A suspended command's earlier events are held until the command completes. The reaction policy alone then changes the outcome.
- **M1-13a ruling 4.** Hidden is whole-unit, so a Hidden mover provokes from nobody (CO:2473-2475).

## Global Constraints

- **W 8 (verbatim):**
  - "**Threatened zone:** the squares at distance 1 up to the unit's largest reach that the unit can see (symmetric visibility) ... A trigger fires only if a legal attack on the mover exists at that moment; otherwise the reaction is not taken and not spent." In 14b the largest reach is 1.
  - "An **opportunity attack** triggers when a hostile **leaves** the zone by its own movement."
  - "A **leave** trigger resolves before the step that leaves, with the mover still on its last square inside the zone."
  - "If a reaction displaces the mover, or sets its speed to 0, its current movement segment ends where it stands. It keeps its unspent movement".
  - "a reaction's push or step cannot itself trigger a reaction".
- **AB 7.2:** "Dash, Disengage, Dodge ... | Action"; "Opportunity attack | Reaction"; "Disengage stops both".
- **AB 7.3:**
  - "Every reaction resolves automatically by default; the player can set any reaction to 'ask me'."
  - Monsters have no "ask me" (AB:593).
  - "Reactions do not nest ... a pending decision is at most one level deep".
- **CO 10.1:** push, pull and shift "never provoke opportunity attacks". A drag's follow is forced movement.
- **Determinism:**
  - The DUN001–DUN012 analyzers stay green: no floats, `System.Random` or clocks; no Dictionary/HashSet enumeration; sorts only with `[TotalComparer]`; `IntMath` for signed `/` and `%`.
  - Provokers are walked over `s.Units` in id order.
  - A provoker's candidate OA records are walked over `Unit.Abilities`, which is ordinal-sorted.
- **No dice out of combat.** OAs fire only in combat, because `ApplyMove` is combat-only. A refused step draws nothing.
- **Out of scope:**
  - **M1-16:** weapons and reach 2+; Receive (the enter trigger); a ward window on an OA's roll (Parry); push or Topple on reactions.
  - **M1-19 and M1-22:** granting the OA record and Disengage; the `nonMinion` filter.
  - **M1-20:** Bar the Way's stopped marker.
  - **M1-23:** the AI and its move-without-OAs planning.
  - **M1-25:** the client decision panel.
  - **M2:** Spurred and Skirmisher bonus-action Disengage. **Later:** Charmed.

## Plan-level calls (mine, flagged for review)

1. **The `leaveZone` trigger and the OA record rules.** `ReactionTrigger` gains `LeaveZone`, with the JSON name `leaveZone` (VG:840-852). A `leaveZone` reaction record:
   - must have an attack `resolve` and damage;
   - must have `bonus` 0, no `effects` and no forced movement;
   - keeps the existing rule that a reaction has no `target`;
   - may not use the `ifItChangesOutcome` policy, which needs a roll to judge (AB:551-552). `AbilityRules` refuses it at load, and `Reactions.CheckSetting` refuses it with a new `CommandError.PolicyNeedsRoll`.

   The content check `ReactionHasPolicyCheck` demands a bonus of 1 or more only for wards. A unit may hold more than one `leaveZone` record; each is a separate candidate, walked in ordinal order, and all share one reaction.

   Task 1 also pulls the pool-half test out of the private `Reactions.Fires` into `internal static bool Reactions.PoolAtLeastHalf(RulesContext, GameState, Unit holder, AbilityDefinition ability)`. `Fires` and the walk (call 6) both use it, and each reads a candidate's mode through the existing public `Reactions.Mode(rules, s, unit, abilityId)`.
2. **Disengage.**
   - `act.disengage` is `{"cost": "action", "target": {"shape": "self"}, "hook": "disengage", "combatOnly": true}`, named "Disengage" (approved in `name_list.json`).
   - `ActionHook.Disengage` sets a new trailing `TurnBudget.Disengaged` bit, written like `Dashed`.
   - `AbilityRules.CheckHook` (AbilityRules.cs:216-230) accepts `disengage` the way it accepts `dash`. It is refused beside a `resolve`, and the default message becomes "the hooks are none, dash, rally and disengage."
   - The bit is cleared with the budget at the unit's own turn start and at fight start and end. In effect it lasts the rest of the turn (VG:2218; W:1004-1005).
   - M1 has one action a turn, so a second Disengage in the same turn is refused with `NoActionLeft` at no cost, like a second Dash (`BasicActionTests`). The bit stays set.
   - The bit is never carried in an opener charge (`CheckOpenerCharge`, `Includes`).
   - It is saved in `BudgetDto` and digested in `BudgetRecord`.
3. **Who provokes: the pure query.** `Queries.Provokers(RulesContext rules, GameState s, UnitId mover, Direction dir, bool drag) : ImmutableArray<UnitId>` returns, in id order, every unit H for which all of these hold:
   - H is of the other faction, has `Hp > 0`, and holds at least one legal `leaveZone` reaction: reaction unused, no `noReaction` flag, pool spendable (`Reactions.Legal`, made internal);
   - `from` (the mover's square) is in H's zone: Chebyshev distance 1 and `Sight.CanSee(map, H.Pos, from)`;
   - `to` is not in H's zone: distance greater than 1, or not seen. The code keeps the "not seen" term so it follows W 8 literally. At reach 1, though, a distance-1 `to` reached from an in-zone `from` is always seen, because a sealed diagonal has both orthogonals walled. So the branch stays dormant until reach 2+ arrives in M1-16;
   - when `drag` is set, H is not the unit the mover drags (owner Q1).

   The query returns empty when the mover is exempt:
   - it holds Hidden (`HoldsHidden`);
   - its budget has `Disengaged`;
   - `Conditions.FearExempt(rules, s, mover)` holds (call 4).

   The query reads no policy, draws nothing and ignores party knowledge. It is the rules-true provoker set, used by resolution and by the M1-23 AI. A player-facing move preview (DH 17.6) must filter it through `PartyKnowledge` and leave out "ask me" reactors (AB:690-693, 703-704). That is a Task 7 carry to M1-25.
4. **The O4 reader.** `Conditions.FearExempt` mirrors `StepTowardFear` (Denials.cs:257-279), without the distance test. It holds when the mover has an unsuppressed instance flagged `FearMovement` whose source is a present unit that the mover can see from its own square. The flag's EV row says it carries all of Frightened's source rules (movement and O4). No new `ConditionFlags` member is added, so the conditions canonical golden does not move.
5. **The OA's resolution.** It uses a new internal `Resolution.Opportunity(RulesContext rules, GameState s, UnitId reactor, string abilityId, UnitId mover) : (ImmutableArray<GameEvent>, GameState)`. Ability ids are plain `string`s throughout, as in `ReactionTaken` and `AbilityFrame`. The method:
   1. takes the reaction (`Reactions.Take` without a bonus);
   2. runs `Contests.PrepareAttack` with the reactor as the attacker;
   3. draws the d20 through `CombatDraw.D20`;
   4. emits `AttackRolled`, and on a hit runs `Land`, giving damage, death and `RunEnded`;
   5. ends the reactor's Hidden through `EndHidden`, but only when `s.Ended is null`, as `ResolveFrom` does at Resolution.cs:213. Nothing follows `RunEnded`.

   It does not open a ward window: AB 7.3 says reactions don't nest, and W:1010-1011 agrees. It calls no `Pay` and raises no `AbilityUsed`, `AbilityCostPaid`, `TargetsLocked` or `AbilityResolved`, because `abilityResolved` means "own action resolved" (AB:1235).

   The events, in order:
   1. `OpportunityAttacked(UnitId Reactor, UnitId Mover, string AbilityId)`, a new marker event that is not a rule event. The `AttackRolled` event that follows it carries the hit;
   2. `ReactionTaken`;
   3. `AttackRolled`;
   4. on a hit, `DamageRolled`, `DamageDealt`, and `UnitDied`/`RunEnded` if they follow;
   5. the reactor's Hidden `ConditionEnded`, if it held Hidden and the run has not ended.

   The roll mode is the usual attack fold, so all of these apply:
   - a crawling (Prone) mover gives advantage to the adjacent attacker;
   - a Dodging mover gives disadvantage;
   - a Hidden reactor has advantage;
   - a Frightened reactor whose source is in sight has disadvantage.
6. **`ApplyMove`: check, then provoke, then step.** The step's check runs first, so a refused step provokes and draws nothing. The provoke stage walks the provokers fixed by `Queries.Provokers` at the step's start. For each provoker H, in id order:
   1. Stop the walk if the mover is gone or `s.Ended` is set. `CheckMove` never reads `Ended`, and `Harm.Deal` throws on an ended run.
   2. Re-check H's legality on the current state.
   3. For each `leaveZone` candidate of H, in ordinal order, read its policy:
      - `always`: resolve the OA, and stop with H;
      - `never`: try the next candidate;
      - `askMe` (H is Party): suspend (call 7);
      - `whilePoolAtLeastHalf`: resolve if `Reactions.PoolAtLeastHalf` holds, otherwise try the next candidate;
      - any other mode is judged as `never`: try the next candidate, drawing and spending nothing. That covers `askMe` on a non-Party H and an `ifItChangesOutcome` setting that only a hand-made save can carry, and it mirrors the default branch of `Reactions.Fires`.

   After the walk:
   - If the mover is gone or the run ended, the command ends with no `UnitMoved`, no movement spent and no shrine check.
   - Otherwise the step is taken on the post-OA state. No OA in 14b can displace or slow the mover, so a failed re-check is unreachable; it throws `InvalidOperationException` rather than adding an event with no producer. That throw marks the W 8 segment-end seam. When a later reaction displaces the mover or zeroes its movement, the command must end there: accepted, with no `UnitMoved` and no movement spent (RR10 2.1 item 4). Task 7 carries this to M1-16.
   - The "step" half stays a separate internal method that can run without the provoke half (the M1-23 planner needs that, ENM:2024-2025).
   - Triggers dispatch only at the command's end, after the step, for automatic OAs too. "Never" must equal "ask me, then decline", and "always" must equal "ask me, then take" (the M1-12a rule).
7. **The "ask me" move frame.**
   - It is `sealed record MoveFrame(UnitId Mover, Direction Dir, bool Drag, UnitId Reactor, string Candidate, ImmutableArray<GameEvent> Held)` in `src/Core/Engine/MoveFrame.cs`, kept in a trailing `GameState.Moving` (`MoveFrame?`, default null).
   - At most one of `Resolution` and `Moving` is set, and one is set exactly when a `Reaction` decision is pending.
   - The decision is asked before any d20, with `pending.Unit == Reactor` and `pending.Source == reactor.Pos`.
   - `Engine.Apply` holds events in whichever frame is set, through a new `Engine.HeldOf`.
   - `ResolveReaction` dispatches on which frame is set:
     - **Take:** resolves the OA, then continues the walk with the next provoker.
     - **Decline:** walks on to H's next candidate, then the next provoker.
   - When the walk finishes, the step runs, and the held events and the command's own events dispatch.
   - A party reactor that declined is asked again on a later step that leaves its zone, because each step is judged on its own.
   - In Task 6, `GameState.CheckRunState` and `CheckResolution` gain a `MoveFrame? moving` parameter and the rules-free move-frame invariants. A pending `Reaction` decision then needs exactly one of `resolution` or `moving`. Saving mid-move-frame is not supported until Task 6. The rules-dependent checks (the candidate is a `leaveZone` reaction, the reactor is still in the zone, the mover is not exempt) throw on resume, as `Continue` does.
8. **Persistence and versions.**
   - Save version 13 (Task 2) covers `TurnBudget.Disengaged` and `StateDto.moving` (Task 6). `moving` is a `JsonRequired` nullable, and `StateRecord` gains a field for it.
   - Rules version 9 (Task 4) covers the OA rules.

## Review Focus

1. **The hero is killed by the first of two OAs.**
   - `RunEnded` is the last event.
   - There is no second OA, no `UnitMoved` and no throw.
   - The save loads.
2. **Ask-me equivalence.**
   - A party `askMe` reactor, declined, gives the same final state and events as `never`.
   - Taken, it gives the same as `always`.
   - Each run's held events dispatch exactly once, after the step.
3. **Steps that must not provoke:**
   - a refused step (`NoMovementLeft`, `MovementDenied`, `Occupied`, `NotYourTurn`, `DragBlocked`) provokes nothing and leaves the combat counter unchanged, while a legal `always` holder stands beside it;
   - push, pull, shift, a drag's follow, Stand and Escape never provoke;
   - out of combat, no step provokes.
4. **The reaction budget.**
   - An OA and an M1-11 ward share one reaction, in both orders.
   - A provoker with no legal OA spends nothing. This covers `noReaction`, a used reaction, and a mover that is Hidden, Disengaged or O4-exempt. It is tested through `Engine.Apply` over several steps, and Disengage is checked to last the whole turn.
5. **Preview equals resolution.** Every policy is `always`, and every mover has more HP than every OA can deal, crits included. Then the set of units that attacked equals `Queries.Provokers` for that step, and both equal a hand-written expected set.

---

## Task 1: The `leaveZone` trigger and the OA record rules

**Files:**
- Modify:
  - `src/Core/Abilities/AbilityDefinition.cs` (`ReactionTrigger.LeaveZone`);
  - `src/Core/Abilities/AbilitiesKind.cs` (parse `leaveZone`);
  - `src/Core/Abilities/AbilityRules.cs` (the leave-zone shape rules);
  - `src/Core/Validation/Checks/ReactionHasPolicyCheck.cs` (the bonus rule for wards only);
  - `src/Core/Abilities/Reactions.cs` (`CheckSetting` refuses `ifItChangesOutcome` on `leaveZone`; `Legal` becomes internal; `PoolAtLeastHalf` is pulled out of `Fires`);
  - `src/Core/Engine/Engine.cs` (append `CommandError.PolicyNeedsRoll`);
  - `content/naming/greyed_reasons.json` and `content/strings/en.json` (the `PolicyNeedsRoll` row and `ab.greyed.PolicyNeedsRoll`);
  - `src/Core/Content/ContentHashes.g.cs` (regenerate it);
  - `tests/Core.Tests/AbilityFixtures.cs`. Add `AbilityFixtures.Opportunity(string id = "test.oa", ReactionMode policy = ReactionMode.Always)`: reaction cost, trigger `leaveZone`, bonus 0, an attack resolve and damage `1d4`. It is **not** added to the default `Party`/`Foe` ability sets, so the seed-7 goldens stay unchanged. Also add one shared `AbilityFixtures.OpportunityRules` context for Tasks 3–6. Build it the way `StandTests.cs:37` builds its context: repository content, `pools: PoolTable`, and `abilities: [.. Definitions, .. Wards, Opportunity()]`. Add a test effect with `armourClass` +50 for forced misses.
- Test: `tests/Core.Tests/OpportunityRecordTests.cs`.

**Interfaces:**
- Produces:
  - `ReactionTrigger.LeaveZone`;
  - `CommandError.PolicyNeedsRoll`;
  - `internal static bool Reactions.Legal(RulesContext, GameState, Unit, AbilityDefinition)`;
  - `internal static bool Reactions.PoolAtLeastHalf(RulesContext, GameState, Unit, AbilityDefinition)`;
  - the fixtures `AbilityFixtures.Opportunity(...)` and `AbilityFixtures.OpportunityRules`.

- [ ] **Step 1: Write the failing tests:**
  - `A_leaveZone_record_loads_with_attack_damage_and_bonus_0`
  - `A_leaveZone_record_without_an_attack_resolve_or_damage_is_refused` (one case each)
  - `A_leaveZone_record_with_effects_forced_movement_a_target_or_a_bonus_is_refused` (one case each)
  - `A_leaveZone_record_with_ifItChangesOutcome_is_refused_at_load`
  - `Setting_ifItChangesOutcome_on_a_leaveZone_reaction_is_PolicyNeedsRoll_at_no_cost`. The refusal order is the existing `CheckSetting` order with `PolicyNeedsRoll` last.
  - `A_ward_still_needs_a_bonus_of_1_or_more` (the content check is unchanged for wards).
  - The existing `Every_CommandError_has_a_greyed_row_and_string` covers `PolicyNeedsRoll`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "OpportunityRecordTests|NamingChecksTests"`. Expected: FAIL.
- [ ] **Step 3: Implement call 1.** Then run `dotnet run --project src/Sim -- content-hashes`.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass, with no golden changed.
- [ ] **Step 5: Commit** `M1-14b: the leaveZone trigger and the opportunity-attack record rules`.

## Task 2: Disengage and save version 13

**Files:**
- Modify:
  - `src/Core/Combat/TurnBudget.cs` (a trailing `bool Disengaged = false`);
  - `src/Core/Abilities/AbilityDefinition.cs` (`ActionHook.Disengage`);
  - `src/Core/Abilities/AbilitiesKind.cs` (parse `disengage`);
  - `src/Core/Abilities/AbilityRules.cs` (`CheckHook` accepts `disengage`, refused beside a `resolve`; the new default message);
  - `src/Core/Abilities/Resolution.cs` (`Disengaged` writer beside `Dashed`);
  - `src/Core/State/GameState.cs` (`CheckOpenerCharge` and `Includes` refuse the bit);
  - `src/Core/Persistence/Snapshot.cs` (`BudgetDto.disengaged` `JsonRequired`; `CurrentVersion` 13 and its doc line);
  - `src/Core/State/StateDigest.cs` (`BudgetRecord`: `BeginRecord(7)` → `BeginRecord(8)`, `w.Bool(7, b.Disengaged)`);
  - `content/abilities/abilities.json` (`act.disengage`);
  - `content/strings/en.json` (`ability.act.disengage.name` = "Disengage");
  - `ContentHashes.g.cs`;
  - every test that pins the save-version literal 12. That is 13 files, swept like 14a's 11 → 12, with `PersistenceTests`' "future" version moving to 14.
- Test: `tests/Core.Tests/DisengageTests.cs`.

**Interfaces:**
- Consumes: the 14a hook pattern (`ActionHook`, `Resolution.Hook`, `Dashed`).
- Produces: `TurnBudget.Disengaged`, `ActionHook.Disengage` and the content id `act.disengage`.

- [ ] **Step 1: Write the failing tests:**
  - `Disengage_spends_the_action_and_sets_Disengaged`
  - `Disengage_twice_needs_two_actions`: the second is `NoActionLeft` at no cost (digest unchanged), and `Disengaged` stays true.
  - `A_disengage_record_with_a_resolve_is_refused`, and `An_unknown_hook_message_names_disengage`.
  - `Disengage_refusals`: `NoActionLeft`, `ActionDenied` (Stunned), `NotYourTurn`, and out of combat `NotInCombat` at no cost (state digest, combat counter and tick unchanged).
  - `Disengaged_clears_at_the_units_next_turn_start_and_at_fight_start_and_end`
  - `A_budget_with_Disengaged_saves_loads_and_digests_differently`
  - `A_save_missing_disengaged_is_a_format_error`
  - `A_v12_save_is_refused`
  - `An_opener_charge_carrying_Disengaged_is_refused`
  - `ActionRoutingTests`: `act.disengage` joins both the `Held` array (in ordinal order, between Dash and Dodge) and the self-target loop in `Refused()` (expected `NotInCombat`).
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter "DisengageTests|ActionRoutingTests"`. Expected: FAIL.
- [ ] **Step 3: Implement call 2** and the save-version bump. Regenerate the hashes.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-14b: Disengage; save version 13`.

## Task 3: Threat geometry, exemptions and the provoker query

**Files:**
- Create: `src/Core/Queries/Threat.cs`, beside `Pathfinding.cs`. It is a `public static partial class Queries` in namespace `Dungeon.Core`, with the same declaration `Pathfinding.cs` uses. It holds `Queries.Provokers`, plus an `internal static class Threat` with the zone helpers.
- Modify: `src/Core/Conditions/Denials.cs` (`Conditions.FearExempt`); `docs/effects-vocabulary.md` (the `fearMovement` row: it now also carries O4).
- Test: `tests/Core.Tests/ThreatTests.cs`.

**Interfaces:**
- Consumes: Task 1's `Reactions.Legal` and fixture; Task 2's `TurnBudget.Disengaged`.
- Produces:
  - `Queries.Provokers(RulesContext, GameState, UnitId mover, Direction dir, bool drag) : ImmutableArray<UnitId>`;
  - `internal static bool Threat.InZone(GameState s, Unit holder, GridPos square)`;
  - `internal static bool Conditions.FearExempt(RulesContext, GameState, UnitId)`.

- [ ] **Step 1: Write the failing tests.** Every unit holds the fixture OA unless the test says otherwise.
  - `Leaving_an_adjacent_hostile_provokes_it`, `Entering_does_not`, `An_orbiting_step_that_stays_adjacent_does_not`.
  - `Orbiting_past_a_wall_corner_stays_in_the_zone`: H at a wall corner, the mover steps between two squares adjacent to H, and nothing provokes. This pins call 3's note that at reach 1 a distance-1 `to` is always seen.
  - `An_unseen_from_square_is_not_in_the_zone`: H at (0,0), walls at (1,0) and (0,1), the mover on (1,1) stepping to (2,1). Nothing provokes.
  - `Allies_units_without_the_record_and_dead_units_never_provoke`.
  - `A_noReaction_holder_never_provokes`: covers Dazed, Stunned and Surprised.
  - `A_holder_whose_reaction_is_used_never_provokes`.
  - `A_holder_whose_only_OA_is_whilePoolAtLeastHalf_with_a_below_half_pool_is_still_a_provoker` (a below-half pool that can still be spent; a pool spent to 0 fails `Reactions.Legal`): the query reads no policy.
  - `A_Hidden_mover_provokes_nobody`, `A_Disengaged_mover_provokes_nobody`.
  - `O4_a_Frightened_mover_with_its_source_in_sight_provokes_nobody`: neither the source nor a third hostile.
  - `O4_with_the_source_out_of_sight_suppressed_or_gone_the_mover_provokes`.
  - `A_Frightened_holder_still_provokes`.
  - `A_drag_step_does_not_provoke_the_dragged_unit_but_does_provoke_other_hostiles`: owner Q1.
  - `A_plain_step_away_from_the_unit_it_holds_provokes_it`.
  - `Provokers_are_in_unit_id_order_and_the_query_draws_nothing`: the state is reference-equal before and after the query.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter ThreatTests`. Expected: FAIL.
- [ ] **Step 3: Implement calls 3 and 4.**
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-14b: threatened zones, the O4 exemption and the provoker query`.

## Task 4: Automatic opportunity attacks; rules version 9

**Files:**
- Modify:
  - `src/Core/Engine/Engine.cs` (split `ApplyMove` per call 6);
  - `src/Core/Abilities/Resolution.cs` (`Opportunity`);
  - `src/Core/Abilities/Reactions.cs` (a `Take` overload without a setup; `Fires` uses `PoolAtLeastHalf`);
  - `src/Core/Engine/Events.cs` (`OpportunityAttacked`);
  - `src/Core/Run/Versions.cs` (rules 9);
  - `tests/Core.Tests/RunConfigTests.cs`.
- Test: `tests/Core.Tests/OpportunityAttackTests.cs`.

**Interfaces:**
- Consumes: Tasks 1–3.
- Produces:
  - `Resolution.Opportunity(...)`;
  - the `OpportunityAttacked` event;
  - the internal `Engine.Step(...)` and `Engine.Provoke(...)` halves that Task 5 resumes.

- [ ] **Step 1: Write the failing tests** (Review Focus 1, 3 and 4):
  - `An_OA_that_hits_resolves_with_the_mover_on_its_old_square_then_the_step`. Force a non-crit hit in normal mode, using a seed known to hit or a low-AC mover. Pin the exact event list: `OpportunityAttacked`, `ReactionTaken`, `AttackRolled`, `DamageRolled`, `DamageDealt`, then `UnitMoved`. Also pin movement used and a combat counter delta of exactly 2 (the d20 and the 1d4).
  - `A_missed_OA_still_spends_the_reaction`. Force the miss with the +50 AC effect and check the roll is not a natural 20. The events end `AttackRolled`, `UnitMoved`, and the combat counter delta is exactly 1.
  - `Two_provokers_attack_in_unit_id_order`.
  - `An_OA_that_kills_the_mover_ends_the_command_with_no_second_OA_no_UnitMoved_and_no_movement_spent`. The second provoker's reaction stays unused.
  - `An_OA_that_kills_the_hero_ends_with_RunEnded_last_and_does_not_throw`, and the state saves and loads.
  - `An_OA_from_a_Hidden_holder_that_kills_the_hero_ends_with_RunEnded_last`: no `ConditionEnded` follows it, the foe still holds Hidden, and the state saves and loads.
  - `A_refused_step_provokes_nothing_and_draws_nothing`: `NoMovementLeft`, `MovementDenied` (Grappled), `Occupied`, `NotYourTurn` and `DragBlocked`. In each case a legal `always` holder stands where the step would leave its zone. Assert its `ReactionUsed` stays false, no `OpportunityAttacked` appears, and the combat counter does not change.
  - `Push_pull_shift_drag_follow_Stand_and_Escape_never_provoke`. For each forced move, put a legal `always` holder next to the moved unit's start square and not its end square; for the drag's follow, that holder is a third unit, not the dragger. Assert no `OpportunityAttacked` appears and the holder's reaction stays unused.
  - `Out_of_combat_a_step_leaving_a_hostile_holder_provokes_nothing`: the step's events are exactly `UnitMoved`, the holder's reaction is unused, and `Combat` stays null.
  - `Disengage_then_leaving_provokes_nothing_over_two_steps_and_provokes_again_next_turn`. Run content `act.disengage`, then two steps that each leave a fixture holder's zone. The holder's reaction stays unused and no OA draws. On the mover's next turn, the same kind of step draws an OA.
  - `Hidden_O4_Frightened_and_noReaction_cases_spend_no_reaction_through_Engine_Apply`, a theory: no `OpportunityAttacked` event, the reaction unused, and the combat counter unchanged.
  - `A_crawling_mover_is_attacked_with_advantage`, `A_Dodging_mover_with_disadvantage`.
  - `A_Hidden_holder_attacks_with_advantage_and_its_Hidden_ends`.
  - `A_Frightened_holder_attacks_with_disadvantage_while_its_source_is_in_sight`, with a paired out-of-sight case that rolls normal.
  - `An_OA_and_a_ward_share_one_reaction_both_ways`.
  - `No_ward_window_opens_on_an_OA_roll`: the mover holds `test.ward` and no `ReactionTaken` comes from it.
  - `An_OA_raises_no_AbilityResolved_and_triggers_dispatch_after_the_step`. Provoker A is a Hidden `always` holder, so its OA ends Hidden and raises `ConditionEnded`. Another unit holds a `conditionEnded` trigger (scope any) with an observable output. Assert there is no `AbilityResolved`, and that the trigger's output appears once, after `UnitMoved`.
  - `A_never_policy_provokes_nothing_and_spends_nothing`.
  - `Other_modes_count_as_never`: a Foe holding `Opportunity(policy: AskMe)` is not asked and does not attack, and a hand-built state with an `IfItChangesOutcome` setting on the record steps with no OA and no throw.
  - `The_attackers_equal_Queries_Provokers_and_the_expected_set`: Review Focus 5. All policies are `always`, and every mover has more HP than every OA's maximum damage, crits included. Cover an orbit step, a diagonal leave past two holders, and an ally next to the mover. Assert both sets against a hand-written expected set.
  - `The_seed_7_goldens_are_unchanged`: run the existing `CombatScenarioTests`, `DamageReplayTests` and `OpenerTests` without edits.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter OpportunityAttackTests`. Expected: FAIL.
- [ ] **Step 3: Implement calls 5 and 6.** Set `RulesVersion.Current` to 9 and update `RunConfigTests`.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-14b: automatic opportunity attacks; rules version 9`.

## Task 5: The "ask me" move frame

**Files:**
- Create: `src/Core/Engine/MoveFrame.cs`.
- Modify:
  - `src/Core/State/GameState.cs` (a trailing `MoveFrame? Moving = null`; the invariants come in Task 6);
  - `src/Core/Engine/Engine.cs` (`HeldOf`, the `ResolveReaction` dispatch, the resumed walk, and the shrine check after the step once the frame clears).
- Test: `tests/Core.Tests/AskMeMoveTests.cs`.

**Interfaces:**
- Consumes: Task 4's `Provoke` and `Step` halves.
- Produces: `MoveFrame` and `GameState.Moving`.

- [ ] **Step 1: Write the failing tests** (Review Focus 2):
  - `A_party_askMe_holder_is_asked_before_any_d20`: `DecisionPending` with `Source == reactor.Pos`, combat counter unchanged, mover still on `from`.
  - `A_monster_is_never_asked`: a Foe whose fixture default policy is `AskMe` gives no `DecisionPending` and no OA. Setting `askMe` on a monster is already refused (GameState.cs:836).
  - `Decline_walks_to_the_next_candidate_then_the_next_provoker_then_steps`.
  - `Take_resolves_the_OA_then_continues`.
  - `Declined_equals_never_and_taken_equals_always`. Compare normalized states the way `HeldEventsTests.Outcome` does: `NextDecisionId` set to 1 and the reactor's `Reactions` cleared. For events, join both ask-path commands' events, drop `DecisionRequested`/`DecisionResolved`, and compare the result with the automatic run's events. Use the setup from the next test, so the comparison covers a non-empty held list.
  - `Held_events_dispatch_once_on_completion`. A (lower id) is a Hidden `always` holder; B (higher id) is a party `askMe` holder; a unit holds a `conditionEnded` trigger with an observable output. Assert the frame's `Held` is exactly [A's `ConditionEnded`]. Then, on both Take and Decline, assert the trigger output appears exactly once, after `UnitMoved`.
  - `A_holder_that_declined_is_asked_again_on_a_later_leaving_step`.
  - `While_a_move_frame_is_pending_every_other_command_is_DecisionPending`.
  - `A_take_that_kills_the_mover_ends_the_command_with_no_step`.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter AskMeMoveTests`. Expected: FAIL.
- [ ] **Step 3: Implement call 7.**
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-14b: the ask-me move frame`.

## Task 6: Persisting the move frame

**Files:**
- Modify:
  - `src/Core/Persistence/Snapshot.cs` (`StateDto.moving`, a `MoveFrameDto` with the held events through the existing event DTO path);
  - `src/Core/State/StateDigest.cs` (a `StateRecord` field for `Moving`);
  - `src/Core/State/GameState.cs`. `CheckRunState` and `CheckResolution` gain a `MoveFrame? moving` parameter and the move-frame invariants. A pending `Reaction` decision needs exactly one of `resolution` or `moving`;
  - the callers `src/Core/Persistence/Snapshot.cs:354` and `tests/Core.Tests/StandTests.cs:343`.
- Test: `tests/Core.Tests/MoveFramePersistenceTests.cs`.

**Interfaces:**
- Consumes: Task 5's `MoveFrame`.

- [ ] **Step 1: Write the failing tests:**
  - `A_pending_move_frame_saves_loads_and_resumes_to_the_same_result`: answer before saving and after loading, and compare digests and events.
  - `The_move_frame_changes_the_digest`.
  - `Bad_move_frames_are_format_errors`, one case each:
    - both frames set;
    - a frame with no pending decision;
    - out of combat;
    - before round 1;
    - the mover gone, or not holding the turn;
    - the reactor not Party, or of the mover's faction;
    - the reactor's reaction used;
    - the reactor not holding `Candidate`, or `Candidate` not a valid `ContentId`;
    - the pending source off the reactor's square;
    - a bad held event.
  - `A_resumed_frame_whose_candidate_is_not_a_leaveZone_reaction_throws`.
  - `A_save_missing_moving_is_a_format_error`.
  - A move-frame twin of the `StandTests` held-set guard: the move frame's held set is the same closed set.
- [ ] **Step 2: Run** `dotnet test tests/Core.Tests --filter MoveFramePersistenceTests`. Expected: FAIL.
- [ ] **Step 3: Implement** the DTO, the digest field and the invariants.
- [ ] **Step 4: Run** `dotnet test Dungeon.sln`. Expected: all pass.
- [ ] **Step 5: Commit** `M1-14b: the move frame saves, loads and digests`.

## Task 7: The client, docs and close-out

**Files:**
- Modify:
  - `dungeon-ttrpg/scripts/GameController.cs`: a quiet case for `OpportunityAttacked`. `DamageDealt`, `AttackRolled` and `ReactionTaken` still fall to the default warning; the demo has no monsters, so HP display stays a separate client carry.
  - `docs/roadmap/README.md`:
    - an "M1-14b notes for owners" section covering calls 1–8, the 2026-12-05 answers and the version lines;
    - the D-24 row marked built;
    - the next-step line pointing to M1-15.
  - `docs/roadmap/m1-vertical-slice.md`:
    - in M1-14, tick the Disengage share and the M1-14b Done-when line, with evidence;
    - close the OA keying carry;
    - add carries:
      - M1-16: reach 2+ (which wakes the dormant unseen-`to` branch), Receive on the enter trigger, a ward window on an OA roll (Parry), and push or Topple on reactions, which replace call 6's throw with the W 8 segment end;
      - M1-19 and M1-22: grant the OA record and Disengage;
      - M1-20: Bar the Way's stop applies inside the provoke stage, when the OA hits and before the leaving step (VG 7.4, W 8), not through end-of-command trigger dispatch;
      - M1-22: `nonMinion`;
      - M1-23: the AI moves with `Queries.Provokers`, and plans without OAs through `Engine.Step`;
      - M1-25: the panel answers the move frame, and the DH 17.6 move preview flags OAs from `Queries.Provokers`, filtered through `PartyKnowledge` and leaving out "ask me" reactors (AB:690-693, 703-704).
  - `docs/effects-vocabulary.md`: the `leaveZone` trigger row, the `noReaction` row, and the `abilityResolved` note (no OA raises it).
  - `docs/superpowers/specs/2026-11-16-ability-resource-model-design.md` (AB 7.3): `ifItChangesOutcome` is refused on a leave trigger.

- [ ] **Step 1: Docs and the client case.**
- [ ] **Step 2: Verify.** Run each of these:
  - `dotnet test Dungeon.sln`;
  - `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj`, which must show 0 warnings;
  - `dotnet build tests/AnalyzerSmoke/AnalyzerSmoke.csproj`, which must report `error DUN001`;
  - `dotnet run --project src/Sim -- content-hashes` and `-- stream-handles`, which must show no drift.
- [ ] **Step 3: Commit** `M1-14b: client, docs, roadmap and owner notes`.

## Done when → evidence (M1-14b's share)

- [ ] Each action has a test for success, failure and its greyed reason, now including Disengage: `DisengageTests`, and `OpportunityAttackTests.Disengage_then_leaving_provokes_nothing_over_two_steps_and_provokes_again_next_turn`.
- [ ] M1-14b's threatened zones, opportunity attacks, Disengage, "ask me" opportunity attacks and the O4 exemption (D-24) have their tests: `ThreatTests`, `OpportunityAttackTests`, `AskMeMoveTests`, `MoveFramePersistenceTests`, `DisengageTests`.
