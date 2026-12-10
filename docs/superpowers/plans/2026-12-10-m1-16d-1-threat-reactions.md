# M1-16d-1 Threat and Weapon Reactions Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A unit threatens the squares its weapon can actually hit: reach weapons threaten 2 squares, a pike's haft and an improvised blow threaten 1, and an empty-handed unit still threatens 1 with an unarmed strike (owner answer 9). An opportunity attack (OA) is a real weapon attack. It goes through `WeaponAttack.Plan` with `AttackRole.Opportunity`, so Graze, Skewer, Push, Cleave and Exploit work on it, and Topple, Aim, Lunge and Nick do not. A Push on an OA ends the mover's step. The move frame re-checks itself on resume. Parry (+2 AC against one close attack) is read from the held weapon. It works on own-turn attacks and on Cleave's window, and decides automatically against an enemy's reaction attack, where it is the only reaction offered. One rules bump (15 → 16), in Task 3. No save bump: save stays 17.

**Architecture:**
- **One pick, three readers.** `WeaponAttack.OpportunityWeapon(rules, s, holder, distance)` gives the weapon a holder would strike with at a distance, or null. `Threat.InZone` asks it whether a square is threatened, `Resolution.Opportunity` asks it what to strike with, and `AbilityUse.PreviewReaction` asks it what to preview. They cannot drift apart.
- **The OA is a surrogate own-turn attack.** The pick names `act.attack`, `act.offhand` or a monster at-will ability. The OA uses that ability with `Damage`, `Effects` and `ForcedMovement` emptied (lead's call 4). So the existing `HandOf`, `Source`, `CleaveCandidate`, `LoadingInstance` and `MonsterProfile` all read correctly, with no new hand parameter. The `leaveZone` record becomes a policy carrier only: it says whether and when the unit takes OAs, not what they hit with.
- **The role travels in memory.** `InFlight.Role` and the `role:` argument to `Plan` carry `AttackRole.Opportunity`. `Plan`'s role defaults to `RoleOf(ability)`, so every own-turn caller keeps today's numbers. A reaction attack never suspends into an `AbilityFrame`, so no saved shape changes (lead's call 3).
- **Verb-native Parry.** Parry is not an ability record. It is live while the active set holds a Parry weapon the unit is trained with. Its policy override is keyed by `"verb.parry"` in the existing `Unit.Reactions` list. An ask-me frame names `"verb.parry"` in the existing `Candidate` string. `FrameRecord`, `FrameDto` and `ReactionSettingDto` keep their shapes (lead's call 2).
- **Re-verify, don't store.** The move frame keeps its shape. Each provoker is re-checked when its turn comes and again on resume, through one predicate `Threat.Provokes` (lead's call 1).

**Tech Stack:** C# 12 deterministic core (`src/Core`), xUnit (`tests/Core.Tests`), content JSON (`content/`), Godot 4.7.2 mono client (`dungeon-ttrpg/`).

**Spec:** `docs/superpowers/specs/2026-11-17-weapons-design.md` (W) sections:
- 7.1 (Parry's text; "this weapon"; :676-677 optional verbs), 7.2 rule 3 (:690-696; which verbs apply on reactions), 7.5 step 5 (:847-865; the reaction window), 7.6 (:961; Skewer's second unit gets no window and no verb);
- 8 (:1012-1046; threat, the OA weapon order, displacement ends the step, :1044 "Reactions do not nest");
- 9.5 (:1154-1157; launchers in melee), 11.3 (:1265-1277; off-hand attacks and reactions), 13 (:1323-1325; proficiency on improvised blows);
- 21.1 rule 7 (guard verbs inert on minions), 21.2 (tests 3, 7 and 31, the replay cases :2232-2235, box 3).

Other sources:
- the armour design `docs/superpowers/specs/2026-11-17-armour-design.md` (AR) 10.4 (:911-962; reaction tiers);
- the ability-resource model `docs/superpowers/specs/2026-11-16-ability-resource-model-design.md` (AB) 7.3 (:613-616; reactions do not nest);
- the vanguard class design (VG) 6.4 rule 5 (:476-480; no condition options on reaction attacks);
- the roadmap `docs/roadmap/m1-vertical-slice.md` (RM): the M1-16d bullet (:872-879), the M1-14b carries (:785-811) and the M1-16d carries (:1243-1290);
- `docs/roadmap/README.md` (RMR), "M1-16c-2 notes for owners" (:1261).

Style and precedents: `docs/superpowers/plans/2026-12-10-m1-16c-2-verb-state.md` (P2). Research notes (not in the repo) are in the controller's scratchpad `m116d/` (`synth.md`, the area files, the Critic and `critique.md`).

**Owner answers** (1-7 from the 16c plans, 8-15 of 2026-12-10; binding):
- 1-7 bind only through code 16c already built: the opener counts as an own turn (5), and opener round marks are cleared at round 1 (6). Answer 4 (the Cleave anchor on a kill) also holds for a Cleave that follows an OA.
8. **Two PRs.** This plan is 16d-1, with no save bump: per-holder reach and threat, the OA weapon pick, OAs through `WeaponAttack`, verbs on reactions, Parry and move-frame hardening. 16d-2 (save 18) has Receive and the off-turn `onHit` policy.
9. **An empty-handed unit still threatens adjacent squares.** Its OA is an unarmed strike: 1 + Strength, bludgeoning. Binds Task 3.
10. **`nonMinion` applies from 16d.** A minion's attack is never parried, and the reaction stays unspent. The player-facing filter setting comes with M1-25. Binds Tasks 7-10. (The Receive half is 16d-2.)
11. **Parry may answer an attack that is itself a reaction.** This is the one named exception to "reactions do not nest". There it is decided automatically: a Parry set to ask-me acts as `ifItChangesOutcome`. Binds Task 10. No other reaction answers a reaction attack (lead's call 16).
12. Receive's exemptions: 16d-2 only.
13. The off-turn `onHit` policy: 16d-2 (`never`, `always`) and M1-16e (`ifKills`, `ask`).
14. **Parry's "melee" means every close attack:** adjacent and reach weapons, improvised and unarmed blows, and monster claws and bites. Binds Task 8.
15. **A monster whose only weapon profile has minimum reach 2 still threatens distance 1, from 16d-1** (M1's pike soldier). Like a hero's pike, it uses a haft strike there, or the unarmed punch (answer 9) if no haft strike applies. This follows W 8 and answer 9. Binds Tasks 3, 4 and 11 (lead's call 6).

## Global Constraints

- **Analyzers DUN001-DUN012** (no `#pragma`; `ArchitectureTests`):
  - previews use `Rational`, never floats;
  - every d20 goes through `CombatDraw.D20` (DUN002, DUN012), and nothing reads `Random` or a clock;
  - ordinal string compares (DUN005); `verb.`-prefix tests use `StringComparison.Ordinal`;
  - no `HashSet` or `Dictionary`, even as scratch (DUN006). The pick walks a fixed order and `holder.Abilities` (id-sorted); provokers walk the id-sorted `s.Units`;
  - no ad hoc `OrderBy` (DUN007);
  - `IntMath` division (DUN010);
  - `checked` arithmetic (DUN011).
- **Versions, exactly once:**
  - `RulesVersion.Current` 15 → 16 (`src/Core/Run/Versions.cs:33`, with a history line in :19-32), in **Task 3**, the first task that changes a rules outcome (the zone at reach 2, and the unarmed OA's damage once Task 4 lands);
  - `RunConfigTests.Gen_version_is_one_and_rules_version_is_fifteen` (`tests/Core.Tests/RunConfigTests.cs:195-199`, the pin at :198) becomes `Gen_version_is_one_and_rules_version_is_sixteen`, asserting 16. `PersistenceTests.cs:386` reads `RulesVersion.Current` and needs no edit;
  - `Snapshot.CurrentVersion` stays 17, and no `"version":17` literal, digest count or JSON tail pin moves. `StateDigestTests` stays green untouched: if a task needs a digest change, stop and raise it.
  - `GenVersion` stays 1.
- **Content hashes:** after any `content/` change (Task 7, Parry's modes), run `dotnet run --project src/Sim -- content-hashes`, then `-- stream-handles`, and commit the result.
- **Determinism:** the pick, the zone and the policy readers are pure and draw nothing. A reaction attack draws exactly one d20, then its damage dice on a hit, then any Cleave d20 and dice. An unarmed strike's part has 0 dice and draws nothing (`DamageFunction.Roll`, `src/Core/Damage/DamageFunction.cs:65`).
- **Preview equals resolution.** `PreviewReaction` and `Resolution.Opportunity` call the same `OpportunityWeapon`, the same stripped surrogate and `Plan` with the same role, on the same paid state (the reaction spent). Parry is folded into the preview through the same `Reactions.ParryOffered` and `GuardFires` resolution uses (Task 11).
- **Pending depth stays one.** No reaction attack suspends: the window on an OA roll and on a Cleave after an OA offers Parry only, decided automatically (`reactionAttack: true`). `GameState` keeps "at most one of `Resolution`/`Moving`" (`State/GameState.cs:548-552`). The held set is unchanged: every event this plan raises (`AttackDeclared`, `ReactionTaken`, `VerbFired`, `ExploitApplied`) is a non-rule event (`Effects/Registries.cs:202-211`), so `StandTests` (:337) and `MoveFramePersistenceTests` (:279) stay green unchanged.
- **Event order follows W 7.5** (P2's Global Constraints, unchanged). An OA's events are: `OpportunityAttacked`, `ReactionTaken(reactor, leaveZoneId)`, `AttackDeclared(Role: Opportunity)`, then the mover's `ReactionTaken(mover, "verb.parry")`, if it parries (Task 10), `AttackRolled`, then the W 7.5 hit or miss tail exactly as an own-turn attack. That tail is damage, forced movement, then Skewer and Cleave, then at step 15 the one `VerbFired`, then `ExploitApplied`. The OA ends with `ConditionEnded` if it ends Hidden. No `AbilityResolved` is raised for a reaction (as at HEAD).
- **Test hygiene:**
  - every Replace-then-Throws test first asserts that the text it replaces is there (`Assert.Contains`; 16b-2 risk 6);
  - no assert is weakened to get green. A suite that Parry or the new pick changes is re-pinned deliberately, with a comment naming the cause (Task 4 Step 4, Task 8 Step 1, Task 10 Step 4);
  - a new row that would pass at HEAD carries a positive control that fails without the change, or is marked "pin: passes at HEAD".
- **OA test rules.** The weapon suites' rules hold no `leaveZone` record, so no unit provokes there. Every OA row outside `OpportunityAttackTests` builds its rules with `WeaponFixtures.RulesWith([AbilityFixtures.Opportunity(), …])` (`WeaponFixtures.cs:142`; content from `ItemFixtures.RepositoryWith` where a fixture weapon is needed) and gives the reactor `Abilities = [AbilityFixtures.OpportunityAttack]`. Monster profiles are built inline: `new MonsterAttackProfile(unit, "natural.…", 0, null, false, new NaturalAttack(type, reach))` (a natural id must start with `MonsterWeapons.NaturalPrefix`), or `new MonsterAttackProfile(unit, id, 0, item, false, null)` on a record with a declared `"ability"`, installed with `rules.WithMonsterProfiles([...])` (`RulesContext.cs:279`), as `MonsterAttackTests.With` does (:51).
- **Not touched:** `dungeon-ttrpg/addons/godot_ai/` is not ours (its working-tree changes at the plan's start are the user's). No task stages, edits or reverts anything under it. Every `git add` names paths.
- **Review checkpoints:** after Tasks 3, 6, 10 and 13, run the whole suite and `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` (0 warnings). A reviewer subagent checks each task (the 16c pattern).
- **Done-when:**
  - `dotnet test Dungeon.sln` is all green;
  - `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` gives 0 warnings;
  - the AnalyzerSmoke build reports `error DUN001`;
  - `dotnet run --project src/Sim -- content-hashes` and `-- stream-handles` leave `git diff --exit-code` clean (paths under `dungeon-ttrpg/addons/godot_ai` excluded);
  - the Godot hand-check of Task 13 passes.
- Commits start `M1-16d-1: ` and end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

## Review Focus

1. **The zone and the legal attack drift apart.** `Threat.InZone`, `OpportunityWeapon`, `Resolution.Opportunity` and `PreviewReaction` must share one pick, and the pick must require `Source(...).Error == CommandError.None`. The traps:
   - a pike at distance 1 (the haft: kind `Improvised`, `Haft == true`) and a haftless pike at 1 (an improvised blow);
   - a launcher-only holder (an improvised blow, untrained, no proficiency);
   - a longsword at distance 2 or 3 (`Source` returns `OutOfRange`, not null);
   - a set swap;
   - a monster whose only profile has minimum reach 2 (the haft at 1, or the unarmed punch for a haftless pike: owner answer 15), and the `leaveZone` record itself in a monster's abilities (skipped).

   Pinned by the `ThreatTests` zone rows and `OpportunityWeaponTests` pick rows (Task 3) and `Opportunity_preview_equals_resolution` (Task 11).
2. **Verbs leaking onto reactions.** Watch for:
   - Topple, Aim, Lunge or Nick not null through `VerbOf(reaction: true)`;
   - a reaction touching `TurnKeys.OffHand`, `LightAttackAction`, `AttacksDeclared` or `LungeUsed`;
   - an `act.offhand` surrogate inheriting the own-turn off-hand flat (lead's call 7), or an own-turn caller losing it because it passed no role;
   - an OA keyed on the reactor's own `TurnId` instead of the global `s.TurnId`.

   Pinned in Tasks 2 and 4.
3. **Nesting and pending depth.** Watch for:
   - any ability ward walked on an OA roll or on a Cleave after an OA;
   - an ask on a reaction attack;
   - `Resolution` set while `Moving` is set;
   - a Parry frame whose `Held` carries `AttackDeclared`.

   Pinned in Tasks 9 and 10 (`No_ward_window_opens_on_an_OA_roll` stays unchanged).
4. **The segment end and the walk.** A displacing OA must leave no `UnitMoved` after the push's own, spend no movement, call no `CountOwnStep`, move no dragged unit, run no shrine check, and draw no later OA. An OA that leaves the step impossible without moving the mover (the dragged unit killed) also ends the walk. A 0-square blocked push must not end the step. `Walked` must never reach the `Step` throw (`Engine.cs:926-930`). Pinned in Task 6.
5. **Resume hardening.** `ResolveMoveReaction` captures `start` before the answer, re-checks the drag exclusion, the faction, the reactor's HP, the zone, exemption and `CheckMove` through `Threat.Provokes`, and recomputes only provokers with an id above the reactor's. Pinned by the extended `MoveFramePersistenceTests.A_resumed_frame_whose_candidate_is_not_a_leaveZone_reaction_throws` and `A_resume_asks_no_provoker_at_or_below_the_reactor` (Task 6).
6. **Parry's blast radius and candidate validation.** Watch for:
   - Parry changing outcomes in existing suites (the Task 8 audit; `GuardVerb` throwing through `Weapons.FamilyOf` on the fixture `item.test.longsword`);
   - a minion wielder parrying (W 21.1 rule 7) or a minion attacker being parried (owner answer 10);
   - `CheckReactor` or `Continue` accepting `verb.parry` outside a weapon AttackRoll frame;
   - the decline walk after `"verb.parry"` skipping or repeating a ward;
   - Graze reading the warded setup;
   - a natural 20 spending an `ifItChangesOutcome` Parry.

   Pinned in Tasks 7-10.
7. **Preview of a folded Parry.** `TargetPreview.Setup` is the warded setup whenever Parry is folded, and every line that reads the primary's hit (Topple, Push, Skewer, Cleave) uses it, while Graze uses the plain setup's misses. Pinned by `Weapon_preview_odds_are_exact`, `Preview_equals_resolution` and `Opportunity_preview_equals_resolution` (Task 11).
8. **Persistence pins.** 16d-1 must move no save literal and no digest count. The replay split at every command (mid-frame included, and across two fights) must give identical digests. Pinned by `StateDigestTests` (unchanged) and `ReactionReplayTests` (Task 12).

## Lead's calls

Each is an engineering call, not an owner question. The declined alternative is given where it matters. Task 13 copies them into the README.

1. **Move-frame hardening by re-verifying, not storing** (synth G1; RM :802-811). `Provoke` re-checks each provoker when its turn comes, through one predicate `Threat.Provokes` (faction, drag exclusion, HP, zone, exemption, record). `ResolveMoveReaction` re-checks the reactor on resume and recomputes later provokers, filtered to ids above the reactor's. W 8 asks for "a legal attack … at that moment", and in M1 the set can only shrink. Declined: storing the later list in `MoveFrame` (a save change).
2. **Parry is verb-native** (G2). It is live from the active set's weapon (main hand, then off hand). Its policy override is keyed by `"verb.parry"` in `Unit.Reactions`, and an ask-me frame's `Candidate` is `"verb.parry"`. `CheckReactor` and `Continue` accept a `verb.` candidate only on a weapon AttackRoll frame. W 7.1 ties the reaction to the weapon. Declined: a derived `act.parry` record held in `Unit.Abilities`. That would duplicate the verb's policy, leave heroes without Parry until M1-19, and need a load rule. The OA stays record-gated (RMR 14b answer Q2): it is not a weapon verb.
3. **The role is in memory only** (G3). `InFlight` gains `AttackRole? Role`, and `DeclaredRole` prefers it. It is never saved, because a reaction attack never suspends into an `AbilityFrame`. Declined: deriving the role from `use.Ability.Reaction`, which the surrogate does not have.
4. **The OA's ability is a stripped surrogate** (G4). `act.attack`, `act.offhand` or a monster at-will, with `Damage`, `Effects` and `ForcedMovement` emptied. `AttackDeclared` carries the roll ability (the `Ability` enum), the attack kind, the weapon item id (`Weapon`, null for unarmed) and the role; the surrogate's ability id is on no event, and the `leaveZone` id stays on `OpportunityAttacked` and `ReactionTaken`. A monster at-will's extras (a claw's Bleeding, a push) are dropped on an OA, as on Cleave (P2 :488); the claw case carries to M1-22. Declined: threading a `Hand?` override through `Ready`, `Source`, `Plan`, `FrameOf` and `CleaveCandidate`. That would break P2 lead's call 10, "the hand is read from the ability".
5. **The OA weapon order** (W 8 :1012-1026; owner answer 9). Each step requires `WeaponAttack.Source(rules, s, holder, ability, mode, distance, loading: false)` to return `Error == CommandError.None` (`Source` returns `OutOfRange`, not null, past the weapon's reach: WeaponAttack.cs:302-306). A hero tries, in order:
   1. `act.attack` with `Melee`, when the source is of kind Melee or Reach (not a launcher, not the haft);
   2. `act.offhand` with `Melee`, likewise;
   3. at distance 1, the haft: `act.attack` with `Melee`, when the source is kind `Improvised` with `Haft == true`;
   4. at distance 1, an improvised blow: `act.attack` with `Improvised` (a launcher included, untrained and without proficiency, REC ruling 3, W 9.5);
   5. at distance 1, the unarmed strike: `act.attack` with `Unarmed`.

   A focus or shield holder falls to the unarmed strike: the focus bash (W 14) and the shield bash (W 17.9) are not built (carries). A monster (`IsMonster`) walks `holder.Abilities` ordinally, skipping abilities of kind `Reaction`, and takes the first profile whose `Melee` source is error-free and of kind Melee or Reach (G5); at distance 1 with no such profile it falls back as call 6 says. M1-22 owns the real monster order. Strained and untrained weapons still count: they carry penalties only (W 10.1).
6. **A monster falls back at distance 1 like a hero** (owner answer 15; W 8 :1014-1017, :1024-1026; answer 9). It reverses the synthesis's G6. When no profile reaches distance 1, the monster walk tries, in order:
   1. the haft: the first item profile (ordinal) whose item's family has `haftStrike`. `Profiled` (`WeaponAttack.cs:340`), at a distance below the item's minimum reach, returns the haft source a hero's pike gets: kind `Improvised`, `Haft == true`, the family's improvised dice and damage type (as `Improvised`, :379), main hand, the profile kept. The pick is `(profile ability, Melee)`;
   2. the unarmed punch: `(act.attack, Unarmed)`, 1 + Strength bludgeoning (answer 9). `Ready` (:109-171) accepts it, because no profile is keyed to `act.attack`. If a monster's profile is keyed to `act.attack` itself, `Ready`'s profile branch (:128-131) accepts `Unarmed` as well and `Source` builds the unarmed source, not `Profiled`.

   A launcher-only monster therefore punches at distance 1 (answer 15's "or the unarmed punch"); a monster's improvised blow with its launcher is not built (M1-22 carry). Declined: the synthesis's G6 (no threat at 1), which answer 15 overrules.
7. **The off-hand flat is keyed on the role, and the role defaults from the ability** (G7; W 11.3 :1265-1269). `Plan`'s parameter becomes `AttackRole? role = null`, resolved as `role ?? RoleOf(ability)` (today's `DeclaredRole` rule), so every own-turn caller, test helpers included, keeps today's numbers without passing a role. `OptionOf` adds no positive modifier only when the resolved role is `OffHand`. An OA made with the off-hand weapon is not "the off-hand attack" (the bonus-action attack), so it adds the full ability modifier; W 7.5 step 1 lists OA and off-hand as distinct modes. An off-hand OA also spends no off-hand key, unlocks nothing and gets no Nick (W 11.3 :1277; call 21). Declined: keying on the hand, which would give an off-hand OA no positive modifier; and keeping `Primary` as the default, which would silently break every off-hand caller that passes no role (`OffHandAttackTests.cs:70-71`).
8. **"Displaced" means the position changed** (G8; W 8 :1034). A 0-square blocked push does not end the step. A displacing OA ends the walk: `Provoke` stops asking provokers once the mover is off its start square, or the step has become illegal (`CheckMove`), and `Walked` takes the step only if the mover is still on that square and `CheckMove` passes. There is no segment state and no segment event; the client stops its walk instead (Task 6). `Step`'s throw stays for the planner's direct call and is reworded.
9. **Monster Parry: never in 16d** (G9). A unit with a monster attack profile never parries (`GuardVerb` returns null for `IsMonster`; no M1 monster parries, W 15.3 :1475). A profile-less unit of any faction holding a Parry weapon parries; no M1 monster content is profile-less. Carry to M1-22/M2.
10. **No opt-out on reactions** (G10). Push and Cleave fire on automatic and asked OAs when they qualify; `DeclineVerb` stays false. This departs from W 7.1 :676-677 ("optional", the player may decline) on reaction attacks until M1-25 adds a third ask option (P2 :1318). The README lists it under behaviour changes.
11. **The filter is data only** (G15). `nonMinion` (owner answer 10) is read from the verb record and applied before any ask: a minion attack never prompts, never fires Parry and spends nothing. A minion *wielder* never parries either, by W 21.1 rule 7 (guard verbs are inert on minions, `Weapons.InertOnMinion`). The per-unit override (`ReactionRecord` 2 → 3) carries to M1-25.
12. **Parry's place in the window is settled by AR 10.4, not a call** (Critic 6; AR :911-962; W 7.5 step 5). The target's own pool-free reactions come in tier 1, and Parry is one. Pool-paid wards are 3a, and the first reaction that fires closes the window. Within tier 1, Parry is walked first, then the unit's pool-free ability wards in ordinal id order (`AbilityFixtures.ShieldWard`). That order inside tier 1 is the lead's call: the spec leaves it open, and M1 ships no pool-free ability ward. Pool-paid wards follow in id order, as today. The full 1/3a split, and the skip for gear-sourced disadvantage, are M1-17's.
13. **Parry's delivery and faction** (G16). Parry's `modes` become `["melee"]`: the deliveries it answers, per owner answer 14, where "melee" means every close roll (kind Melee, Reach, Improvised or Unarmed, natural attacks and the haft included; `WeaponAttack.IsMeleeRoll`). It answers only an attacker of another faction. It raises `ReactionTaken(defender, "verb.parry")` and no `VerbFired`.
14. **`ParryBonus = 2` is a constant** beside `PushSquares`, and Parry's fire test is `Reactions.GuardFires(mode, setup, roll, ParryBonus)`, sharing `WithBonus` and the outcome compare with `Fires` (Parry has no `AbilityDefinition` or `ReactionSpec`). Data could carry the bonus later; 16d does not need it (PA D10).
15. **The policy reader accepts reaction verb ids** (Critic 11). `Reactions.Mode` (signature unchanged) and `Reactions.CheckSetting` accept a built-wave verb with `IsReaction` whether or not the unit holds that weapon now: AB 7.3 says a setting lasts for the run. The default is the verb's data policy. The refusals, in order after `UnknownUnit`:
    - `NotAReaction` for a non-reaction verb;
    - `AskMeIsPartyOnly` as today;
    - `PolicyNeedsPool` for `whilePoolAtLeastHalf` on any verb;
    - `PolicyNeedsRoll` for `ifItChangesOutcome` on an `enemyEntersZone` verb.

    `CommandLog`'s `setReactionPolicy` parse already accepts any id string (`Persistence/CommandLog.cs:330-339`). No code change there; a replay row pins it.
16. **Only Parry answers a reaction attack** (owner answer 11: "the one named exception"; AB 7.3). On an OA roll, and on a Cleave that follows an OA, the window walks Parry only and returns; no ability ward is walked, so HEAD's `No_ward_window_opens_on_an_OA_roll` keeps pinning that a ShieldWard does not fire. An ask-me Parry there reads as `ifItChangesOutcome`. Declined: letting automatic ability wards answer too, which would be a second, unnamed exception (an owner decision; not asked, since 16d needs only Parry).
17. **A Cleave that follows an OA opens a Parry-only automatic window** (owner answer 11; area-parry D3 (a)). It is not the synthesis's "no window": the second target's Parry answers automatically. Its ability wards do not, and nothing suspends.
18. **Skewer's second unit gets no window on any attack** (W 7.6 :961: "It gets no reaction window and no verb"). No code change: `Skewered` (`Resolution.cs:1145`) already opens none. The RM :1247-1248 carry closes with that cite.
19. **The unarmed OA under owner answer 9.** An itemless 14b fixture unit now threatens through the unarmed strike. Its zone ({1}) and its one d20 per OA are unchanged. Its damage becomes 1 + Strength bludgeoning with no dice, where it was 1d4 piercing from the record (`AbilityFixtures.Opportunity`, :221-224); fixture Strength is 0 (`Fixtures.cs:15-16`), so it deals exactly 1. Only `OpportunityAttackTests` re-pins (events, indexes and two RNG counters, Task 4 Step 4). Owner answer 9 is the synthesis's (a), so no 14b suite has to `Arm` its units.
20. **No new `GameEvent` and no client event case.** The existing `AttackDeclared`, `ReactionTaken` and `VerbFired` cover everything (P2 lead's call 19 precedent).
21. **Nick is off on reactions** (spec W 7.2 rule 3 lists the verbs that apply on reactions, and Nick is not one; W 11.3: a reaction attack is never the Attack action). `VerbOf(reaction: true)` also returns null for a verb with trigger `OffHandAttack`.
22. **A folded Parry previews as one warded setup.** A crit is a natural 20, which hits either setup, and `ifItChangesOutcome` fires exactly where the plain setup hits and the warded one misses. So under `Always` and `IfItChangesOutcome` the attack's hit and crit faces are exactly those against `Target + ParryBonus`, and `TargetPreview.Setup` is the warded setup. A party ask-me Parry on an own-turn attack previews as `IfItChangesOutcome` (the answer can only match one of the two runs); a non-party ask-me Parry (set directly, since the command refuses it) resolves as `IfItChangesOutcome`. Ability wards keep today's behaviour (a non-party ask-me ward never fires) and stay out of the preview.

## Open (not 16d-1's)

- **The two open 16c-2 questions.** Does a Cleave second attack keep a Hidden attacker's advantage? Do spell attacks spend Aim or use up Lunge? Both are own-turn rules that nothing here reads. A Cleave after an OA from Hidden inherits whatever the own-turn answer is. Ask them separately.
- **16d-2:** Receive (critique B4, C3, C4) with its exemptions (owner answer 12) and its `nonMinion` half (owner answer 10: a minion entering is never struck, the reaction is kept); C4's distance-1 weapon (the haft, or none for a haftless pike), to be argued from W 7.1 "this weapon" plus W 8 or asked of the owner; the off-turn `onHit` policy `never`/`always` (`Unit.OffTurnOnHit`, `SetOnHitPolicyCommand`) with the VG 6.4 rule 5 guard (the off-turn reader skips condition-applying `onHit` abilities on reaction attacks, tested on a fixture); `MoveFrame.Phase`; the save-18 pins; the `Received` event decision; test 7's enter and shared-reaction (Receive + OA) rows; box 3 for Receive and `zoneRing`; "a Receive hit that pushes the mover" (W 21.2 replay). `AttackRole.Receive` and `VerbIds.Receive` are appended here so the enum moves once.
- **M1-16e:** `ifKills` and `ask` (owner answer 13); Thunderous on a real record under the 16d-2 guard; Short Grip.

---

### Task 1: Vocabulary (no behaviour change)

Synth T1; lead's call 3.

**Files:**
- Modify:
  - `src/Core/Items/AttackMode.cs` (`AttackRole` :54-64; doc :49-52);
  - `src/Core/Items/VerbIds.cs` (:1-11);
  - `src/Core/Abilities/WeaponAttack.cs` (beside `OffHandAbility` :198 and `PushSquares` :830);
  - `src/Core/Abilities/Resolution.cs` (`InFlight` :454-456; `DeclaredRole` :883-884).
- Test: `tests/Core.Tests/VerbRecordTests.cs`.

**Interfaces:**
- Produces:
  - `AttackRole` appends `Opportunity, Receive` (in that order; `Receive` is 16d-2's but the enum moves once). Doc :49-52 loses its "later" wording.
  - `VerbIds.Parry = "verb.parry"`, `VerbIds.Receive = "verb.receive"`.
  - `WeaponAttack.AttackAbility = "act.attack"` (internal const).
  - `internal static bool IsReaction(AttackRole role) => role is AttackRole.Opportunity or AttackRole.Receive;`
  - `internal static AttackRole RoleOf(AbilityDefinition ability)`: `HandOf(ability) == Hand.Off ? AttackRole.OffHand : AttackRole.Primary` (today's `DeclaredRole` body).
  - `internal const int ParryBonus = 2;`
  - `InFlight` appends `AttackRole? Role = null`.
  - `DeclaredRole(InFlight use) => use.Role ?? WeaponAttack.RoleOf(use.Ability)`.

- [ ] **Step 1: Write the failing tests** in `VerbRecordTests`:
  - `Each_verb_id_names_a_shipped_verb`, a theory over every `VerbIds` constant (`Aim`, `Lunge`, `Nick`, `Push`, `Topple`, `Parry`, `Receive`): `rules.FindVerb(id)` is not null, and `IsReaction` is true exactly for `Parry` and `Receive`.
  - `AttackRole_members_are_in_order`: `Enum.GetValues<AttackRole>()` equals `[Primary, OffHand, Cleave, Opportunity, Receive]`.
- [ ] **Step 2: Run** `dotnet test Dungeon.sln --filter "FullyQualifiedName~VerbRecordTests"`. Expected: FAIL, the constants and members do not exist.
- [ ] **Step 3: Implement** the Interfaces above. `DeclaredRole`'s three callers (:297, :820, :854) are unchanged.
- [ ] **Step 4: Run** the whole suite. Expected: PASS, no other change.
- [ ] **Step 5: Commit**: "M1-16d-1: reaction vocabulary".

### Task 2: `VerbOf`'s reaction input and the role default

Synth T2; lead's calls 7, 21; Critic 12. W 7.2 rule 3 (:690-696); RM :1251-1254, :1283-1284.

**Files:**
- Modify `src/Core/Abilities/WeaponAttack.cs`:
  - `Plan` :449-511 (doc :445-447; the role parameter :451; the cleave test :454; `OptionOf` calls :466, :472; `Role:` :508-510);
  - `VerbOf` :556-588 (doc :542-555; the ":553 reaction gate is M1-16d's" line goes);
  - `ChoiceValue` :662-667;
  - `FrameOf` :695-723 (the `VerbOf` call :722);
  - `OptionOf` :768-800 (the off-hand flat arm :786);
  - `ToppleSave` doc :807 ("off on reactions through `VerbOf`").
- Modify `src/Core/Items/VerbDefinition.cs` (doc :183-191).
- Test: `tests/Core.Tests/VerbAvailabilityTests.cs` (`Cases` :30-50, switch :59-82, `The_verb_is_on_or_off` :58-91); `tests/Core.Tests/OffHandAttackTests.cs` (new row only).

**Interfaces:**
- `Plan(..., AttackRole? role = null)`; its first line is `var r = role ?? RoleOf(ability);`, and `r` is used everywhere `role` was (the cleave test, `FrameOf`, `OptionOf`, `AttackPlan.Role`). Explicit callers (`role: AttackRole.Cleave` at `Preview.cs:370`, `Resolution.cs:1197`, `CleaveTests.cs:169`; `DeclaredRole` through `ResolveWeapon` :819 and `Replan` :898) are unchanged. `Preview.cs:216` needs no edit. The `Plan` doc says the role defaults to `RoleOf(ability)` and the off-hand flat is keyed on role `OffHand`.
- `VerbOf(RulesContext rules, GameState paid, UnitId user, AttackSource source, bool trained, bool strained, bool reaction = false)`. After the minion test (:585-586): `if (reaction && (verb.OwnTurnOnly || !verb.ConditionsUsed.IsDefaultOrEmpty || verb.Trigger == VerbTrigger.OffHandAttack)) return null;`. This turns Topple (it applies Prone), Aim and Lunge (`ownTurnOnly`) and Nick (`offHandAttack`) off. Push, Cleave, Skewer and Graze stay on.
- `FrameOf(..., AttackRole role)` passes `reaction: WeaponAttack.IsReaction(role)`.
- `OptionOf(..., AttackRole role)` replaces `bool cleave`. Cleave's arm reads `role == AttackRole.Cleave`, and the off-hand flat arm reads `_ when role == AttackRole.OffHand`.
- `ChoiceValue` passes `RoleOf(ability)` to `FrameOf` and `OptionOf`.

- [ ] **Step 1: Write the failing tests.**
  - `VerbAvailabilityTests`: `Cases` becomes `TheoryData<string, AttackRole, string?>`; each existing row passes `Primary`. The body passes `role: role` to `WeaponAttack.Plan` and runs the `AbilityUse.Preview` half (:87-91) only when `role == AttackRole.Primary`: the own-turn preview has no role, and Task 11's `Opportunity_preview_equals_resolution` covers the reaction preview. New hero cases in the switch:
    - `mace melee` (`item.weapon.mace`), `warhammer melee`, `spear melee`, `greatsword melee`;
    - `rapier melee` (`item.weapon.rapier`, with the Lunge facts met: the hero moved ≥ 2 squares to a new foe this turn, as in `LungeTests`);
    - `aim melee` (a melee fixture weapon with `verb.aim`; the case returns its own `RulesContext` built from `ItemFixtures.RepositoryWith`, `ItemFixtures.cs:65`);
    - `dagger off hand` (`act.offhand`, light main and dagger off, the Nick trigger met).

    New rows: each new case under `Primary` with its own-turn verb (`verb.topple`, `verb.push`, `verb.skewer`, `verb.graze`, `verb.lunge`, `verb.aim`, `verb.nick`), then under `Opportunity` and again under `Receive`: mace → null, rapier → null, aim → null, off-hand dagger → null; warhammer → `verb.push`; greataxe → `verb.cleave`; spear → `verb.skewer`; greatsword → `verb.graze`.
  - `WeaponAttack_Plan_on_a_reaction_has_no_aim_and_no_topple`: `Plan(..., role: AttackRole.Opportunity)` with the Aim fixture gives `plan.Aim == false` and `plan.Verb is null`; with a mace, `plan.Verb is null`. (Critic 12: Aim and Lunge are already off at HEAD through `AimOf`/`LungeOf` :733-734 and :748-750. This pins that they stay off on the plan.)
  - `OffHandAttackTests.An_off_hand_role_adds_no_positive_modifier_but_an_off_hand_reaction_does`: the off-hand dagger of the file's Scene (:51), with Strength +3 and Dexterity 0, through `WeaponAttack.Plan(R, s, H, R.Ability(OffHand), AttackMode.Melee, F, role: …)`: part-0 flat is 0 under `OffHand` (min(0, Str)) and +3 under `Opportunity`; `plan.Spec.Ability == Ability.Strength` and `plan.Source.Hand == Hand.Off` in both. A second row with Strength 0 and Dexterity +3 gives flat 0 under both roles (a reaction adds no Dexterity to a melee flat).
- [ ] **Step 2: Run** the filtered tests. Expected: FAIL (signature).
- [ ] **Step 3: Implement.** Update docs :445-447, :542-555 and :807, and `VerbDefinition.cs:183-191`. "Policy stays provisional until 16d" becomes "read from 16d (Task 7)".
- [ ] **Step 4: Run** the whole suite. Expected: PASS, with `OffHandAttackTests.The_off_hand_adds_no_positive_modifier` (:87-98), `DualWieldTests` (:109), `OffHand_preview_equals_resolution` (`WeaponPreviewTests.cs:677`) and `Preview_equals_resolution` (:370) unchanged. If one moves, a caller resolves the wrong role: fix the caller, not the test.
- [ ] **Step 5: Commit**: "M1-16d-1: VerbOf's reaction input and the off-hand role".

### Task 3: Per-holder zone and the OA weapon pick (rules 16)

Synth T3; lead's calls 1, 5, 6, 19; Critic 9. W 8 :1012-1026, W 9.5 :1154-1157, W 11.3 :1277.

**Files:**
- Create: `tests/Core.Tests/OpportunityWeaponTests.cs`.
- Modify:
  - `src/Core/Abilities/WeaponAttack.cs` (new pick beside `Source` :284-307; `Profiled` :338-365 gains the haft below minimum reach; `Ready` :128-131 accepts `Unarmed` on a profile keyed to `act.attack`);
  - `src/Core/Queries/Threat.cs`:
    - delete `Reach` (:61-62);
    - `InZone` (doc :64-69, body :70-76);
    - new `Provokes`;
    - `Provokers` loop :28-55 (the dragged id :39, the faction/HP/drag skip :43 and the zone and record tests :48 move into `Provokes`; the early exit for a missing or exempt mover, :32, stays as a fast path);
  - `src/Core/Engine/Engine.cs` (`ResolveMoveReaction` :1449-1454: the two `InZone` calls and `Exempt` become one `Threat.Provokes`);
  - `src/Core/Run/Versions.cs` (:33 and a history line in :19-32);
  - `tests/Core.Tests/ThreatTests.cs` (`InZone` calls :72, :73, :76, :118 gain `R`);
  - `tests/Core.Tests/RunConfigTests.cs` (:195-199).

**Interfaces:**
- `internal readonly record struct ReactionWeapon(AbilityDefinition Ability, AttackMode Mode);`
- `internal static ReactionWeapon? OpportunityWeapon(RulesContext rules, GameState s, UnitId holder, int distance)` (lead's calls 5 and 6; owner answer 15). Abilities come from `rules.FindAbility(AttackAbility / OffHandAbility)`; the unit need not hold them. It returns null for `distance < 1 || distance > rules.Weapons.ReachMax`. Every step requires `Source(...).Error == CommandError.None`.
- `internal static bool InZone(RulesContext rules, GameState s, Unit holder, GridPos square)`: `1 <= d <= rules.Weapons.ReachMax` (3, `Items/WeaponsTuning.cs:93`) `&& Sight.CanSee(...) && WeaponAttack.OpportunityWeapon(rules, s, holder.Id, d) is not null`. The doc's unseen-`to` branch becomes live, which is the RM 14b "Reach 2+" carry.
- `internal static bool Provokes(RulesContext rules, GameState s, Unit mover, Unit holder, GridPos from, GridPos to, UnitId? dragged)`. It holds when all of these hold:
  - `holder.Faction != mover.Faction`;
  - `holder.Id != dragged`;
  - `holder.Hp > 0`;
  - `InZone(rules, s, holder, from) && !InZone(rules, s, holder, to)`;
  - `!Exempt(rules, s, mover)`;
  - `HoldsLegalOpportunity(rules, s, holder)`.

  Each caller computes `UnitId? dragged = drag ? ForcedMovement.Dragged(s, moverId)?.Id : null` once per step (Queries/Threat.cs:39; `Dragged(GameState, UnitId)` at `Combat/ForcedMovement.cs:186`): `Provokers` from its `drag` argument (its `mover` is already a `UnitId`), `Provoke` from `move.Drag`, and `ResolveMoveReaction` from `frame.Drag`. It is the one predicate those three share (lead's call 1).

- [ ] **Step 1: Write the failing tests.** Units are armed with `WeaponFixtures.Arm(rules, s, unit, main, off, set)` (`WeaponFixtures.cs:230-246`); monster profiles are built inline (Global Constraints, "OA test rules").
  - **`OpportunityWeaponTests`** (pick rows; expected `(Ability.Id, Mode)` or null, and the `Source` kind where it matters):
    - `A_longsword_picks_the_main_hand`: d1 → `(act.attack, Melee)`; d2 → null; d3 → null (`Source` gives `OutOfRange`).
    - `A_pike_picks_reach_at_2_and_the_haft_at_1`: d2 → `(act.attack, Melee)` with `Source.Kind == AttackKind.Reach`; d1 → `(act.attack, Melee)` with `Source.Kind == AttackKind.Improvised` and `Source.Haft == true`; d3 → null.
    - `A_haftless_pike_picks_an_improvised_blow_at_1` (`WeaponFixtures.HaftlessPikeRules`, :153): d1 → `(act.attack, Improvised)`; d2 → `(act.attack, Melee)`.
    - `A_sling_and_a_dagger_pick_the_off_hand`: d1 → `(act.offhand, Melee)`.
    - `A_longbow_alone_picks_an_improvised_blow`: d1 → `(act.attack, Improvised)`, even when the unit is untrained; d2 → null.
    - `An_empty_hand_picks_the_unarmed_strike`: d1 → `(act.attack, Unarmed)` for a unit holding nothing, a shield only, or a focus only. Comment: "focus bash (W 14) and shield bash (W 17.9) not built: a focus or shield holder falls to the unarmed strike until M1-17 (shield) / M2 (foci)".
    - `A_monster_picks_its_first_reaching_profile`: an item pike profile → d2 `(profile ability, Melee)` with `Source.Kind == Reach`; a natural reach-2 profile → d1 and d2 both its Melee/Reach kind; a monster that also holds the `leaveZone` record (`WeaponAttack: true` from Task 5; here a fixture with the flag) never picks it.
    - Owner answer 15 (the pike soldier). The monster is an enemy unit with a profile on a fixture at-will `test.monster.pike` (`WeaponAttack: true`, `"ability": "strength"`), built `new MonsterAttackProfile(unit, "test.monster.pike", 0, pikeItem, false, null)` with `pikeItem` = `item.weapon.pike` and installed with `rules.WithMonsterProfiles([...])` on `WeaponFixtures.RulesWith([AbilityFixtures.Opportunity(), atWill])`:
      - `A_monster_pike_profile_picks_the_haft_at_1`: d1 → `(test.monster.pike, Melee)` with `Source.Kind == AttackKind.Improvised`, `Source.Haft == true` and part 0 the pike family's improvised die; d2 → its Reach source; d3 → null.
      - `A_haftless_monster_pike_profile_picks_the_unarmed_strike_at_1`: the same profile under `WeaponFixtures.HaftlessPikeRules` (:153) → d1 `(act.attack, Unarmed)`.
      - `A_launcher_only_monster_picks_the_unarmed_strike_at_1`: a profile on a longbow → d1 `(act.attack, Unarmed)`; d2 → null.
      - `A_monster_whose_profile_is_act_attack_punches_at_1`: a haftless pike profile keyed to `act.attack` → d1 `(act.attack, Unarmed)` (the `Ready` branch).
    - `The_pick_draws_nothing`: `s.Rng` and the counter are unchanged after a call.
  - **`ThreatTests`** (zone rows):
    - `A_pike_threatens_1_and_2`; `A_haftless_pike_threatens_1_and_2`; `A_longbow_alone_threatens_only_1`; `A_set_swap_changes_the_zone` (swap from pike to longsword: 2 leaves the zone).
    - `Moving_2_to_1_next_to_a_pike_does_not_provoke`, with the positive control `Assert.True(Threat.InZone(R, s, pike, from))` and `Assert.True(Threat.InZone(R, s, pike, to))`.
    - `Leaving_reach_2_provokes` (2 → 3): `Provokers == [holder]`.
    - `An_unseen_square_at_reach_2_provokes` (`to` behind a wall corner).
    - `Disengage_stops_a_reach_2_leave` (Critic 9): first, the same 2 → 3 step without `Disengaged` gives `Provokers == [holder]`; then with `Budget.Disengaged = true` → `Provokers` is empty.
    - `A_natural_reach_2_profile_threatens_1_and_2`; `A_monster_pike_profile_threatens_1_and_2` (owner answer 15; the Task 3 pike-soldier fixture); `Moving_2_to_1_next_to_a_monster_pike_does_not_provoke`, with the positive control that both squares are in its zone.
    - Existing rows keep their expectations, including `Allies_units_without_the_record_and_dead_units_never_provoke` (:128-142). Itemless units still threaten {1} through the unarmed strike (lead's call 19).
  - `RunConfigTests.Gen_version_is_one_and_rules_version_is_sixteen`: `RulesVersion.Current == 16`.
- [ ] **Step 2: Run** the filtered tests. Expected: FAIL.
- [ ] **Step 3: Implement** the pick, `InZone`, `Provokes`, the `Provokers` loop and the `ResolveMoveReaction` call site. Then bump `Versions.cs:33` to 16, with a history line: "16 (M1-16d-1): per-holder threat zones (reach, haft, improvised, unarmed); OAs are weapon attacks; Parry".
- [ ] **Step 4: Run** the whole suite. Expected: PASS. `OpportunityAttackTests`, `AskMeMoveTests` and `MoveFramePersistenceTests` are unchanged at this point, because the OA still resolves from the record until Task 4.
- [ ] **Step 5: Commit**: "M1-16d-1: per-holder threat zone and the OA weapon pick (rules 16)".

**Checkpoint A:** the whole suite and the client build (0 warnings). Reviewer: Review Focus 1.

### Task 4: OAs through `WeaponAttack`

Synth T5 (its record half moves to Task 5 so each task is green); lead's calls 3, 4, 7, 19, 21. W 7.5, W 9.5, W 11.3 :1277, W 13 :1323-1325; RM :1265-1267, :1278-1280; tests 3 and 31, reaction halves.

**Files:**
- Modify:
  - `src/Core/Abilities/Resolution.cs`:
    - `Opportunity` (doc :398-411, body :412-447): drop the `AttackResolve` requirement (:417-420) and the comment at :436;
    - new `ReactionAttack` beside it;
    - `Cleaved` :1183-1226 (no window when `IsReaction(DeclaredRole(use))`; Task 10 opens the Parry-only one);
    - `LandWeapon` :977-1053 (check: `ExploitApplied` comes before `EndHidden`; if not, make it so here and pin it with `An_OA_from_hiding_ends_Hidden_after_ExploitApplied`);
  - `src/Core/Engine/Engine.cs` (the `Resolution.Opportunity` call in `Provoke` ~:873 and `ResolveMoveReaction` :1480: unchanged signature, re-read only).
- Test:
  - `tests/Core.Tests/OpportunityWeaponTests.cs` (append);
  - re-pins in `OpportunityAttackTests.cs`;
  - `ExploitTests.cs`, `GrazeTests.cs`, `SkewerTests.cs`, `CleaveTests.cs` (test 3 and 31 halves).

**Interfaces:**
- `internal static GameState ReactionAttack(RulesContext rules, GameState s, UnitId reactor, UnitId mover, WeaponAttack.ReactionWeapon pick, AttackRole role, ImmutableArray<GameEvent>.Builder events)`:
  1. `weapon = pick.Ability with { Damage = [], Effects = [], ForcedMovement = [] }`;
  2. `use = new InFlight(reactor, weapon, new UnitsTarget([mover]), [mover], 0, Harmful: false, Mode: pick.Mode, DeclineVerb: false, Role: role)`;
  3. `plan = WeaponAttack.Plan(rules, s, reactor, weapon, pick.Mode, mover, role: role)`; then `AttackDeclared(..., Role: role)`;
  4. `(roll, s) = CombatDraw.D20(s, plan.Setup.Mode)`;
  5. no reaction window in this task (Task 10 adds the Parry-only one; HEAD's `No_ward_window_opens_on_an_OA_roll` stays green for good);
  6. `Struck(rules, s, use, 0, plan, plan.Setup, plan.Setup, roll, events)` (:927).
- `Opportunity(rules, s, reactor, abilityId, mover)` keeps its signature. The record must be `{ Reaction.Trigger: LeaveZone }`, else it throws. It raises `OpportunityAttacked`, calls `Reactions.Take`, and raises `ReactionTaken` (:424-426). Then `pick = WeaponAttack.OpportunityWeapon(rules, s, reactor, GridPos.Distance(s.FindUnit(reactor)!.Pos, s.FindUnit(mover)!.Pos)) ?? throw new InvalidOperationException(...)` (the caller judged `Provokes`), then `ReactionAttack(..., AttackRole.Opportunity, ...)`, then `EndHidden` (:443-446) if the run has not ended.
- `Struck`'s `NextOnHit` gate (:377-380, `!Turns.OwnTurn`) already returns null off-turn, so an OA hit never suspends. `RecordAttackFacts` (:1071-1074) already skips a non-holder. Neither changes.
- Keys: `Spent` (:909-920) and `MarkUsed` (:1324) compare the global `s.TurnId`. An OA during the mover's turn writes `TurnKeyUse(key, s.TurnId)`, which is the mover's turn id. No code change; the tests pin it.
- **Push is unguarded until Task 6, by design.** From this task `VerbOf` leaves Push on for an OA, but the segment end and the provoker re-check arrive in Task 6. No Task 4 or 5 row uses a Push weapon on an OA; Task 6 Step 1 adds the displacement rows first. Reviewers: do not flag this gap in Tasks 4-5.

- [ ] **Step 1: Write the failing tests** (`OpportunityWeaponTests`, with the OA test rules of Global Constraints; the `OpportunityAttackTests` helpers :89-149 shared or copied):
  - `The_OA_is_declared_with_role_Opportunity`: events are `OpportunityAttacked, ReactionTaken, AttackDeclared, AttackRolled, …`; `AttackDeclared.Role == AttackRole.Opportunity`; `.AttackMode == AttackKind.Melee`; `.Weapon == "item.weapon.longsword"`; `.Aim == false`; `.Ability == Ability.Strength` (the reactor's longsword roll ability; drop this assert if the fixture rolls Dexterity).
  - `A_pike_OA_at_reach_2_hits_with_the_pike`: `AttackDeclared.AttackMode == AttackKind.Reach`, `.Weapon == "item.weapon.pike"`.
  - `A_pike_OA_at_1_is_a_haft_strike`: `AttackDeclared.AttackMode == AttackKind.Improvised`, `.Weapon == "item.weapon.pike"`, and `DamageRolled` part 0 is the pike family's improvised die.
  - Owner answer 15, with the Task 3 pike-soldier fixture as the reactor: `A_monster_pike_OA_at_1_is_a_haft_strike` (`AttackDeclared.AttackMode == AttackKind.Improvised`, `.Weapon == "item.weapon.pike"`, `DamageRolled` part 0 is the family's improvised die, not the profile's row die; the counter moves by the d20 plus that die) and `A_haftless_monster_pike_OA_at_1_is_an_unarmed_strike` (`HaftlessPikeRules`: `AttackMode == AttackKind.Unarmed`, `.Weapon` null, one part `(0 dice, Bludgeoning, 1 + Str)`). `A_monster_pike_OA_at_2_uses_its_profile` keeps the row die (`MonsterWeapons.Die`).
  - `An_empty_handed_OA_deals_1_plus_Strength_bludgeoning`: `AttackDeclared.AttackMode == AttackKind.Unarmed`, `.Weapon` null; `DamageRolled` has one part `(0 dice, Bludgeoning, 1 + Str)`; the counter moves by exactly 1 (the d20).
  - Proficiency (W 9.5, W 13; M1-16b ruling 3; closes RM :1265-1267): `A_launcher_only_OA_adds_no_proficiency` (a trained longbow-only reactor: `AttackDeclared.AttackMode == Improvised`, the rolled bonus is Strength only); `A_pike_haft_OA_adds_proficiency_when_trained` (bonus = Strength + proficiency; untrained: Strength only); `An_unarmed_OA_adds_proficiency`.
  - `An_opportunity_attack_never_topples`: mace hit; no save event, no `RoundKeys.Topple` mark, no `VerbFired`.
  - `An_opportunity_attack_never_lunges` (rapier; the reactor moved ≥ 2 to a new foe on its last own turn) and `An_opportunity_attack_never_aims` (Aim fixture): `AttackDeclared.Aim == false`, no `VerbFired(Aim|Lunge)`.
  - `An_off_hand_dagger_OA_raises_no_Nick`: no `VerbFired(verb.nick)`; the reactor's bonus action and `TurnKeys.OffHand` are untouched.
  - `An_opportunity_attack_grazes`: greatsword miss → `VerbFired(verb.graze, Applied)` and the Graze damage.
  - `An_opportunity_attack_skewers`: spear hit; the unit behind takes Skewer damage, with no window (lead's call 18).
  - `An_opportunity_attack_cleaves`: greataxe kill; the second foe beside is attacked (`AttackDeclared(Role: Cleave)`); the second target holds `AbilityFixtures.AskWard` (party, ask-me): no `ReactionTaken` for it, no `DecisionRequested`, `Resolution` null. This stays true after Task 10, which walks Parry only.
  - `An_off_hand_handaxe_reaction_cleaves`: main sling, off handaxe; `AttackDeclared.Weapon == "item.weapon.handaxe"` and `.AttackMode == AttackKind.Melee` (the off hand was picked, not the sling's shot); a distance-2 candidate is refused (`CleaveCandidate` reads `HandOf(act.offhand)` = Off).
  - `An_off_hand_reaction_spends_no_off_hand_attack`: `TurnKeys.OffHand` is absent from `LastUsed`, and on its next own turn the reactor may still `act.offhand` after a light main attack.
  - `A_reaction_writes_no_attack_facts`: the reactor's `AttacksDeclared`, `LightAttackAction` and `Combat.LungeUsed` are unchanged.
  - `An_OA_from_hiding_ends_Hidden_after_ExploitApplied`: the last two events of the OA (before the step's `UnitMoved`) are `ExploitApplied`, `ConditionEnded(Hidden)`.
  - **Test 3, reaction half:** `ExploitTests.Exploit_applies_on_an_opportunity_attack` (a dagger Dex reactor; the mover crawls while Prone, so the reactor has advantage → `ExploitApplied` with band dice) and `ExploitTests.An_own_turn_Exploit_does_not_block_an_Exploit_on_a_reaction` (the reactor Exploits on its own turn, then OAs in the mover's turn → both apply; `LastUsed` holds both turn ids in turn).
  - **Test 31, reaction half:**
    - `GrazeTests.A_Graze_on_the_own_turn_does_not_block_a_Graze_on_an_opportunity_attack`;
    - `SkewerTests.A_Skewer_on_the_own_turn_does_not_block_a_Skewer_on_an_opportunity_attack`;
    - `CleaveTests.A_Cleave_on_the_own_turn_does_not_block_a_Cleave_on_an_opportunity_attack`;
    - `GrazeTests.A_Graze_on_a_reaction_does_not_block_the_next_own_turn_Graze`.

    Each asserts the key after the OA, e.g. `LastUsed` contains `TurnKeyUse(TurnKeys.Graze, <the mover's turn id>)`.
- [ ] **Step 2: Run** the new tests. Expected: FAIL (the OA still resolves the record's 1d4).
- [ ] **Step 3: Implement** `ReactionAttack` and the new `Opportunity` body, and skip the window in `Cleaved` on a reaction. Update docs :398-411 and the `InFlight` doc.
- [ ] **Step 4: Re-pin `OpportunityAttackTests` deliberately** (lead's call 19). Each change gets the comment "M1-16d-1: OAs are weapon attacks (unarmed strike, owner answer 9)".
  - `Kinds` pins :166, :193, :478 gain `typeof(AttackDeclared)` after `ReactionTaken`.
  - Index pins +1: :170 and :194 `Events[2]` → `[3]`; :175 `Events[5]` → `[6]`; :178 `Events[4]` → `[5]`; :480 `Events[2]` → `[3]`; :481 `Events[3]` → `[4]`.
  - RNG counters :184 and :239 go from `2UL` to `1UL` (one d20; the unarmed part draws nothing); :200 stays `1UL`. The comments at :183 and :238 ("the d20 and the 1d4") become "the d20 only".
  - Damage values that relied on 1d4 piercing: re-derive each as 1 bludgeoning (fixture Strength 0). Do not loosen an equality into a range.
  - `AskMeMoveTests` needs no index change (:178-179 and `[^1]` do not move; :186 `>= 2` holds with two d20s). `MoveFramePersistenceTests`: no re-pin expected (its foes are Guarded and miss; `AttackDeclared` is not held, so the :113 pin stays). `DisengageTests` holds no OA record. If any of these moves, stop and explain before re-pinning.
- [ ] **Step 5: Run** the whole suite. Expected: PASS.
- [ ] **Step 6: Commit**: "M1-16d-1: opportunity attacks through WeaponAttack".

### Task 5: The `leaveZone` record as a policy carrier

Synth T4 (critique A4); W 21.1 rule 5 (:2156-2159); RMR 14b answer Q2.

**Files:**
- Modify:
  - `src/Core/Abilities/AbilityRules.cs` (class doc :30-31; `CheckWeaponAttack` :211-259, called at :129; the `leaveZone` call :154-157; `CheckLeaveZone` doc :262-264, body :265-291);
  - `src/Core/Abilities/AbilityDefinition.cs` (`ReactionTrigger.LeaveZone` doc :282-287);
  - `src/Core/Abilities/AbilitiesKind.cs` (doc :41; check that `Target(...)` :146 tolerates a null target, as :90 does; if not, make it so here and pin it with the renamed load test);
  - `src/Core/Effects/RulesContext.cs` (check that `DerivedBoundMessage` :338-350 is empty-safe for a weapon record with no damage; if not, make it so and pin it in `OpportunityRecordTests`);
  - `tests/Core.Tests/AbilityFixtures.cs` (`Opportunity(id, policy)` :221-224).
- Test: `tests/Core.Tests/OpportunityRecordTests.cs` (the `Oa` helper :28-35; :40; theory :59-63; :70-81; :94-102; :151).

**Interfaces:**
- A `leaveZone` record must have:
  - `weaponAttack: true`, cost `reaction`;
  - no target, no resolve, no damage, no effects, no forced movement, no declared ability;
  - bonus 0;
  - a policy other than `ifItChangesOutcome`.
- `CheckWeaponAttack`: after its declared-ability and resolve checks (:213-234), `if (ability.Kind == AbilityKind.Reaction) return ability.Reaction is { Trigger: ReactionTrigger.LeaveZone } ? null : (Member(at, "weaponAttack"), "a weapon reaction is a leaveZone opportunity attack.");`, before the target, hook and cost checks (:236-258), which a carrier would otherwise fail. Its resolve rule (:231-234) reports a carrier's resolve. `CheckLeaveZone` refuses a declared ability at `$.abilities[i].ability`, and `weaponAttack` false or missing at `$.abilities[i].weaponAttack`.
- `AbilityFixtures.Opportunity(id, policy)` drops `AttackResolve` and the 1d4 part, and sets `WeaponAttack = true`.
- `Threat.HoldsLegalOpportunity` (:89-100) is unchanged. A unit OAs only while it holds a legal `leaveZone` record, and no content record ships until M1-19/M1-22.

- [ ] **Step 1: Write the failing tests** in `OpportunityRecordTests`:
  - Change the `Oa` helper (:28-35) to default `resolve = ""` and `damage = ""`, and add `, "weaponAttack": true` to its record text after the cost, so `Oa()` is a valid policy carrier.
  - `A_leaveZone_record_loads_with_attack_damage_and_bonus_0` (:40) is renamed `A_leaveZone_record_loads_as_a_weapon_policy_carrier`: `WeaponAttack` is true, `Resolve` null, `Damage` empty.
  - Replace (do not append to) the :59-63 rows, including the skill-resolve row, and rename the theory `A_leaveZone_record_with_a_resolve_damage_or_declared_ability_or_without_weaponAttack_is_refused`. Its rows (parameter `extra`, built as `Oa(extra: …)` or with the `weaponAttack` text removed):
    - an attack resolve → `$.abilities[0].resolve`;
    - a damage part → `$.abilities[0].damage`;
    - `"ability": "strength"` → `$.abilities[0].ability`;
    - `weaponAttack` false or missing → `$.abilities[0].weaponAttack`.
  - `A_weapon_reaction_that_is_not_leaveZone_is_refused` (an `attackRoll` reaction with `weaponAttack: true`) → `$.abilities[0].weaponAttack`.
  - Then confirm, unchanged: the :70-81 rows still report their own fields (`target` is refused first by the reaction rule at `AbilityRules.cs:82-85`); the :94-102 "every other policy loads" loop and the :151 `ReactionHasPolicyCheck` assertion still load `Oa()`.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~OpportunityRecordTests`. Expected: FAIL.
- [ ] **Step 3: Implement**, then update the fixture and the docs.
- [ ] **Step 4: Run** the whole suite. Expected: PASS. No resolution test moves: Task 4 already ignores the record's parts.
- [ ] **Step 5: Commit**: "M1-16d-1: the leaveZone record carries policy only".

### Task 6: Push on reactions, the segment end and move-frame hardening

Synth T6; lead's calls 1, 8. W 7.2 rule 4, W 8 :1034-1046; RM 14b carries :802-811.

**Files:**
- Modify:
  - `src/Core/Engine/Engine.cs`:
    - `ApplyMove` (doc :770-783, body :784-797);
    - `Walked` :801-812;
    - `Provoke` (doc :814-830, body :831-881);
    - `Step` (doc :912-923, throw :926-930: reworded, kept);
    - `ResolveMoveReaction` (doc :1420-1436, body :1437-1488);
  - `dungeon-ttrpg/scripts/GameController.cs` (`WalkTo` :57-99: `from` at :77-78, the break at ~:94, its comment :92-93).
- Test: `tests/Core.Tests/OpportunityAttackTests.cs`, `AskMeMoveTests.cs`, `MoveFramePersistenceTests.cs` (:252-274), `PushTests.cs`.

**Interfaces:**
- `Provoke(..., GridPos start, ...)`: before each provoker, the walk stops when the run has ended, the mover is gone, `mover.Pos != start`, or `CheckMove(rules, s, move) != CommandError.None`. Then `Threat.Provokes(rules, s, mover, holder, start, start.Step(move.Dir), dragged)` must hold on the current state (`dragged` from `move.Drag`), else the provoker is skipped.
- `Walked(RulesContext rules, GameState s, MoveCommand move, GridPos start, ...)`: the step is taken only if the mover is on `start` and `CheckMove(rules, s, move) == CommandError.None`. Otherwise the command ends accepted: no further `UnitMoved`, no movement spent, no `CountOwnStep`, no drag follow, no shrine check. `ApplyMove` passes `state.FindUnit(move.Unit)!.Pos`.
- `ResolveMoveReaction`: `var start = mover.Pos;` is read from `state` before the answer is applied, and that value goes to `Provoke` and to `Walked`. On the cleared state `s` (`Pending` and `Moving` null), it throws `InvalidOperationException` unless `Threat.Provokes(...)` holds for the reactor (`dragged` from `frame.Drag`) and `CheckMove` passes. Later provokers are recomputed (:1466-1477) and filtered to ids above the reactor's.
- `Step`'s message becomes: "Step is the planner's direct step; Walked ends a displaced or blocked segment before reaching it".
- `GameController.WalkTo`: after an accepted step, stop when `_state.Pending is not null || from is not { } start || _state.FindUnit(DemoLevel.Hero)?.Pos != start.Step(dir)` (it was `?.Pos == from`). This covers the out-of-combat MoveDenied wait, a displacing OA and a dead hero. The comment at :92-93 names displacement (a Push or an OA kill) as well as MoveDenied.

- [ ] **Step 1: Write the failing tests** (OA test rules of Global Constraints):
  - `PushTests.An_opportunity_attack_with_Push_ends_the_movers_segment` (warhammer OA hit; the mover steps away). Expected:
    - exactly one `UnitMoved` for the mover, the push's (`from` = start, `to` = the pushed square), raised before `ForcedMoved`; no `UnitMoved` after the OA's last event (`VerbFired(verb.push, Applied)`);
    - `MovementUsed` and `SquaresMoved` are unchanged from before the command;
    - the `RoundKeys.VerbMoved` mark is set.
  - `OpportunityAttackTests.A_pushed_mover_provokes_no_later_provoker`: two provokers, the first pushes → one `OpportunityAttacked`; the second reactor's `ReactionUsed` is false.
  - `PushTests.A_blocked_Push_on_an_opportunity_attack_lets_the_step_go_on`: the push runs along reactor → mover and a wall sits on that line behind the mover, so the mover steps diagonally away. After `VerbFired(push, Blocked)`, a `UnitMoved(mover, start, start.Step(dir))` (precedent `A_verb_only_push_into_a_wall_is_blocked`, :315).
  - `PushTests.A_second_verb_push_in_the_round_is_dropped_on_a_reaction` (W 7.2 rule 4): the mover was verb-moved earlier this round → no push, and the step's `UnitMoved` follows.
  - `AskMeMoveTests.An_ask_me_opportunity_attack_that_pushes_ends_the_step`: take → as the first row; `AssertRoundTrips`.
  - `OpportunityAttackTests.An_OA_that_kills_the_dragged_unit_ends_the_step`: the mover drags a unit at 1 HP that stands behind it on a spear reactor's line; the spear OA hits the mover and its Skewer kills the dragged unit. A second provoker would provoke too. Before this task `Walked` reached `Step`'s throw (`CheckMove` gives `NothingToDrag`, Engine.cs:1024); now the command is accepted with no step `UnitMoved`, no movement spent, no `CountOwnStep`, and the second provoker draws no OA (`ReactionUsed` false).
  - `MoveFramePersistenceTests.A_resumed_frame_whose_candidate_is_not_a_leaveZone_reaction_throws` (:252-274) gains rows, each `Assert.Throws<InvalidOperationException>` on take and on decline:
    - the reactor is the dragged unit (`Drag`);
    - the reactor is at 0 HP;
    - the reactor is of the mover's faction (hand-edited);
    - `CheckMove` now fails (a unit placed on `to`);
    - the reactor no longer provokes (the mover now on a square where both `from` and `to` are in its zone).
  - `MoveFramePersistenceTests.A_resume_asks_no_provoker_at_or_below_the_reactor` (pin: passes at HEAD, Engine.cs:1470-1476; it guards the filter while `ResolveMoveReaction` is rewritten). Three provokers; the lowest id has policy `never` at the step and so does not fire; the middle one is asked. In the suspended state, hand-edit the lowest's `Reactions` override to `always`. After decline, only the highest id raises `OpportunityAttacked`.
- [ ] **Step 2: Run** the filtered tests. Expected: FAIL for every row except `A_resume_asks_no_provoker_at_or_below_the_reactor`.
- [ ] **Step 3: Implement** the engine changes, then the client fix.
- [ ] **Step 4: Run** the whole suite and the client build. Expected: PASS, 0 warnings.
- [ ] **Step 5: Commit**: "M1-16d-1: Push on reactions ends the segment; move-frame re-checks".

**Checkpoint B:** the whole suite and the client build. Reviewer: Review Focus 2, 4 and 5.

### Task 7: The verb-native reaction policy reader

Synth T7; lead's calls 2, 11, 13, 15; Critic 11.

**Files:**
- Modify:
  - `src/Core/Abilities/Reactions.cs`:
    - `Mode` :31-40 (signature unchanged);
    - `ModeOf` :210-221;
    - `CheckSetting` :268-298 (the held-ability test :275);
  - `src/Core/Engine/Engine.cs` (`ApplySetReactionPolicy` :749-768: check only);
  - `src/Core/Items/VerbDefinition.cs` (`VerbPolicy` doc :169-180; doc :183-191; the loader's policy check :325-346; `Policy()` :472-475);
  - `content/items/verbs.json` (:10, Parry `modes` → `["melee"]`);
  - `docs/effects-vocabulary.md` (:382, the `nonMinion` row: "read from 16d for Parry; Receive 16d-2; the player override M1-25").
- Test:
  - `tests/Core.Tests/ReactionTests.cs` (beside `NotAReaction`, :457-462);
  - `tests/Core.Tests/VerbRecordTests.cs` (:100 Parry row; `Every_field_is_in_the_canonical_bytes` :311-345, the Modes row :321; `Verb_file_refusals` :254).

**Interfaces:**
- `Reactions.Mode(RulesContext rules, GameState s, UnitId unit, string id)` keeps its signature and its 10 callers. Before `rules.Ability(id)` it checks `rules.FindVerb(id) is { IsReaction: true } verb` and returns `ModeOf(holder, id, verb.Policy!.Kind)`. The private `ModeOf` becomes `ModeOf(Unit holder, string id, ReactionMode fallback)` (the override, else the fallback); the ability path calls it with `spec.Policy ?? Never`. `VerbPolicy.Kind` is already a `ReactionMode`.
- `CheckSetting` order: `UnknownUnit`; then `rules.FindVerb(id) is { } verb` → `NotAReaction` unless `verb.IsReaction` and its wave is built, then `AskMeIsPartyOnly`, `PolicyNeedsPool` (`WhilePoolAtLeastHalf`), `PolicyNeedsRoll` (`IfItChangesOutcome` on an `EnemyEntersZone` verb); then the ability path, unchanged. A reaction verb is accepted whether or not the unit holds that weapon now.
- `internal static bool Filtered(RulesContext rules, GameState s, VerbDefinition verb, UnitId other)`: `verb.Policy.Filter == VerbTargetFilter.NonMinion && s.FindUnit(other)?.Rank == UnitRank.Minion`. `UnitRank` is at `GameState.cs:24`.
- Loader: a data policy of `askMe` or `whilePoolAtLeastHalf`, and `ifItChangesOutcome` on an `enemyEntersZone` verb, are refused, each at `$.verbs[i].policy.kind`.

- [ ] **Step 1: Write the failing tests.**
  - `ReactionTests.A_policy_for_Parry_is_accepted`, a theory over `AskMe`, `Never`, `Always` and `IfItChangesOutcome`: `SetReactionPolicyCommand(hero, "verb.parry", mode)` is accepted, and `Reactions.Mode(rules, s, hero, "verb.parry")` reads it back. It is accepted for a hero holding no Parry weapon too.
  - `ReactionTests.Parrys_default_policy_is_ifItChangesOutcome`: a hero with no override reads `IfItChangesOutcome`.
  - `ReactionTests.Policy_refusals_for_verbs`: `verb.topple` → `NotAReaction`; Parry `WhilePoolAtLeastHalf` → `PolicyNeedsPool`; Parry `AskMe` for an enemy → `AskMeIsPartyOnly`; `verb.receive` `IfItChangesOutcome` → `PolicyNeedsRoll`; `verb.unknown` → `UnknownAbility` (unchanged).
  - `VerbRecordTests.Verb_file_refusals` gains three rows: a policy kind of `askMe`, of `whilePoolAtLeastHalf`, and `ifItChangesOutcome` on an `enemyEntersZone` verb, each expecting `$.verbs[0].policy.kind`. Each row first asserts the text it replaces is there.
  - `VerbRecordTests` :100 Parry row: modes `"melee"`.
  - `VerbRecordTests.Every_field_is_in_the_canonical_bytes` (:321): the Modes row becomes `d with { Modes = [VerbDelivery.Melee, VerbDelivery.Thrown] }`, with the comment `// M1-16d-1: Parry's modes are melee only`.
  - `ReactionTests.A_minion_is_filtered_for_Parry`: `Filtered(..., parry, minionId)` is true; for a standard unit it is false.
- [ ] **Step 2: Run** the filtered tests. Expected: FAIL.
- [ ] **Step 3: Implement**, change `verbs.json`, then run `dotnet run --project src/Sim -- content-hashes` and `-- stream-handles`.
- [ ] **Step 4: Run** the whole suite. Expected: PASS. No outcome changes yet, because nothing walks Parry until Task 8.
- [ ] **Step 5: Commit**: "M1-16d-1: reaction verb policies (Parry) and the nonMinion filter".

### Task 8: Automatic Parry on own-turn attacks and Cleave's window

Synth T8 (automatic half); lead's calls 2, 9, 11, 12, 13, 14, 22; owner answers 10 and 14; Critic 6. W 7.1 (:669), W 7.5 step 5 (:847-865), W 11.2 (:1244), W 21.1 rule 7; AR 10.4.

**Files:**
- Create: `tests/Core.Tests/ParryTests.cs`.
- Modify:
  - `src/Core/Abilities/WeaponAttack.cs` (new `GuardVerb`, `IsMeleeRoll`);
  - `src/Core/Abilities/Reactions.cs`:
    - `Window` :56-94;
    - new `ParryOffered`, `GuardFires`;
    - `Take` :104-117 and the private `Take` :119-153 (the Parry take);
  - `src/Core/Abilities/Resolution.cs`:
    - `ResolveWeapon` :815-842 (`Window` :827);
    - `Cleaved` :1183-1226 (`Window` :1205, own-turn primaries only).
- Test: `ParryTests`, `GrazeTests`, `CleaveTests`, and the audit re-pins (Step 1).

**Interfaces:**
- `internal static VerbDefinition? GuardVerb(RulesContext rules, GameState s, UnitId unit, string verbId)`. It returns null for `IsMonster` (lead's call 9). Otherwise it walks the active set's main hand, then off hand (`Weapons.Held`, `Items/Weapons.cs:40-53`), for the first weapon whose verb is `verbId`, in a built wave, `Training.IsTrained`, `!Weapons.IsStrained` (:161), and not (minion and `InertOnMinion`, :191-195: W 21.1 rule 7).
- `internal static bool IsMeleeRoll(AttackSource source) => source.Kind is AttackKind.Melee or AttackKind.Reach or AttackKind.Improvised or AttackKind.Unarmed;` A natural attack takes these kinds through `Profiled` (:340). The haft is kind `Improvised` with the `Haft` flag, so it counts.
- `internal static bool ParryOffered(RulesContext rules, GameState s, UnitId defender, UnitId attacker)`: the attacker is of another faction (lead's call 13), `GuardVerb(..., VerbIds.Parry)` is not null, the defender's reaction is unused, it has no `noReaction`, and `!Filtered(..., parry, attacker)`. Window and the preview's `wardAc` (Task 11) both call it.
- `internal static bool GuardFires(ReactionMode mode, ContestSetup setup, D20Roll roll, int bonus)`: `Always` → true; `IfItChangesOutcome` → the roll hits `setup` and misses `WithBonus(setup, bonus)`; otherwise false. It shares `WithBonus` (:205-208) and the outcome compare with `Fires` (:165-188).
- `Reactions.Window(RulesContext rules, GameState s, UnitId defender, ReactionTrigger trigger, ContestSetup setup, D20Roll roll, string? after = null, UnitId? attacker = null, bool melee = false, bool reactionAttack = false)`.
  - **Parry comes first** (tier 1, lead's call 12), when `trigger == AttackRoll`, `melee`, `after` is null, `attacker is { } a` and `ParryOffered(rules, s, defender, a)`. Its mode is `Reactions.Mode(rules, s, defender, VerbIds.Parry)`. In this task an `AskMe` Parry reads as `IfItChangesOutcome` everywhere (a one-line branch Task 9 replaces). `GuardFires(mode, setup, roll, ParryBonus)` → take.
  - **Then ability wards,** as today, unless `reactionAttack` (Task 10 uses it; lead's call 16): then the walk returns after the Parry step. With `after == VerbIds.Parry` the wards are walked from the start (Task 9); with an ability id, from after it.
- Parry's take: `ReactionUsed = true`, `setup with { Target = Target + ParryBonus }`, `ReactionTaken(defender, VerbIds.Parry)`. No `VerbFired`.
- Call sites pass `attacker` and `melee: WeaponAttack.IsMeleeRoll(plan.Source)`: `ResolveWeapon` and `Cleaved` (own-turn primaries). `ResolveTarget`'s non-weapon window (~:791) passes nothing, so it gets no Parry: no M1 non-weapon attack roll is melee.

- [ ] **Step 1: The audit** (Review Focus 6). Run `grep -rlni "longsword\|verb.parry" tests/Core.Tests --include=*.cs`. A row counts only if a non-monster defender holds a Parry weapon in its active weapon set and is the target of a close attack from another faction. Expected at `04d4782`: no rows (armed units in close-attack tests are attackers, monster profiles, or carry items unwielded). If one appears, decide:
  - **(a)** Parry is the point of the test now: re-pin it, with a comment "M1-16d-1: Parry";
  - **(b)** Parry is not the point: give the defender `Unit.Reactions` `[("verb.parry", Never)]`, with the same comment.

  Also list every wielder of the fixture `ItemFixtures.Longsword` (`item.test.longsword`, which carries `verb.parry`) that is a melee target: `GuardVerb` would throw on it through `Weapons.FamilyOf` (`WeaponQueryTests.cs:265`), so such a test moves to `item.weapon.longsword`. Never loosen an assert. Record the list (or "none") in the task's commit body.
- [ ] **Step 2: Write the failing tests** (`ParryTests`). `ParryTests.R = WeaponFixtures.RulesWith([AbilityFixtures.Reaction(AbilityFixtures.ShieldWard, ReactionTrigger.AttackRoll, null), AbilityFixtures.Reaction(AbilityFixtures.AskWard, ReactionTrigger.AttackRoll, null)])`. A hero holding `item.weapon.longsword` is attacked by an itemless foe (an unarmed strike: `Unarmed` kind, no verb) unless a row says otherwise.
  - `Parry_turns_a_hit_into_a_miss`: a roll that hits AC by 0 or 1 → `ReactionTaken(hero, "verb.parry")` before `AttackRolled`, `AttackRolled.Result.Hit == false`, and `ReactionUsed`.
  - `Parry_stays_unspent_on_a_roll_it_cannot_change`, three cases: a hit by 3; a miss; a natural 20 that the +2 would otherwise beat. Each: no `ReactionTaken`; `ReactionUsed` false.
  - `Parry_set_to_always_spends_on_a_sure_hit`; `Parry_set_to_never_does_nothing`.
  - `Parry_is_off_when` (theory): untrained, Strained, a minion wielder (W 21.1 rule 7), no Parry weapon, reaction used, `noReaction`, an attacker of the same faction, a defender with a monster profile.
  - `An_off_hand_light_parry_weapon_parries` (W 11.2): a fixture light Parry weapon in the off hand (`ItemFixtures.RepositoryWith`; `Inventory.CheckSet`, `Items/Inventory.cs:151-176`, requires a light off-hand weapon), with its family so `FamilyOf` resolves.
  - `Parry_does_not_answer_a_thrown_or_launcher_attack`.
  - `Parry_answers_every_close_attack` (owner answer 14): a pike at reach 2, a haft strike, an improvised blow, an unarmed strike, and a natural claw (a profile built inline).
  - `A_minion_attack_is_not_parried` (owner answer 10): a minion attacker, a roll that Parry would change → it hits, and `ReactionUsed` stays false.
  - `Parry_comes_before_a_pool_free_ward`: the hero also holds `ShieldWard` (always) → Parry fires, the ward does not (the window closed).
  - `GrazeTests.A_Parry_on_a_would_miss_roll_does_not_deny_Graze`: the defender's Parry is set to `Always` (`Unit.Reactions [("verb.parry", Always)]`); a greatsword roll that misses the plain AC → `ReactionTaken(defender, "verb.parry")`, then Graze's `DamageRolled` and `VerbFired(verb.graze, Applied)`.
  - `GrazeTests.A_Parry_that_causes_the_miss_denies_Graze`: default policy; a greatsword roll that hits the plain AC by 0 or 1 → Parry fires, a miss, no Graze (`Grazed` :1300 reads the pre-window setup).
  - `CleaveTests.A_Parry_on_the_Cleave_roll_turns_a_hit_into_a_miss` (the second target holds a longsword).
  - `CleaveTests.A_minion_Cleave_follow_up_is_not_parried` (owner answer 10; the filter is on the attacker): a minion wielding a greataxe kills and cleaves; the second target is a longsword hero; a Cleave roll that Parry would change still hits, no `ReactionTaken`, and the hero's `ReactionUsed` stays false. (A minion *defender* never parries: `Parry_is_off_when` pins that.)
- [ ] **Step 3: Run** the filtered tests. Expected: FAIL.
- [ ] **Step 4: Implement.** Update docs: `Reactions.Window`, `VerbDefinition.cs:169`, and the `Preview.cs` doc ~:136-141, which says "Reactions are left out" (Task 11 changes it again; for now, "Parry is left out of the preview until Task 11").
- [ ] **Step 5: Run** the whole suite. Expected: PASS.
- [ ] **Step 6: Commit**: "M1-16d-1: automatic Parry on own-turn attacks and Cleave's window", with the audit list in the body.

### Task 9: Ask-me Parry (suspend, resume and the decline walk)

Synth T8 (ask half); lead's calls 2, 22. Review Focus 3 and 6.

**Files:**
- Modify:
  - `src/Core/Abilities/Reactions.cs` (`Window`: the ask branch for Parry);
  - `src/Core/Abilities/Resolution.cs` (`Continue` :151-247: the candidate check :185-188; the reactor :197; take :202-203; decline :207);
  - `src/Core/State/GameState.cs` (`CheckReactor` :726-751, the holds-candidate test :741-744).
- Test: `ParryTests`, `CleaveTests`, `WeaponFrameTests` (:87, :123, :144, :224, :304 keep green).

**Interfaces:**
- `Window`: an `AskMe` Parry returns `Ask = VerbIds.Parry` when `!reactionAttack` and the defender is party; otherwise it reads as `IfItChangesOutcome` (lead's call 22). Ability wards keep today's ask rule (a party ask-me ward asks; a non-party one never fires).
- `Continue` accepts `frame.Candidate == VerbIds.Parry` only when the frame is a weapon frame (`frame.Mode` set) on `AttackRoll` and `GuardVerb(..., VerbIds.Parry)` is still on for the reactor. Otherwise it throws `InvalidOperationException`, as for an unknown ability. Take → `Reactions.Take(..., VerbIds.Parry, ...)` (the Parry take of Task 8). Decline → `Window(..., after: VerbIds.Parry)`, which walks the wards from the start; it passes no attacker or melee bit, because after a declined candidate Parry is never re-offered (`after` is not null) and the wards need neither.
- `GameState.CheckReactor` accepts `VerbIds.Parry` only when `f.Window == AttackRoll && f.Mode is not null`. `FrameRecord` (27) and `FrameDto` (22) are unchanged.

- [ ] **Step 1: Write the failing tests.**
  - `ParryTests.An_ask_me_parry_suspends_and_both_answers_finish`: the hero's Parry is `AskMe`; the frame's `Candidate == "verb.parry"` after `AttackDeclared`. Take → a miss; decline → a hit. Each equals the unsuspended run with the same roll under `Always` / `Never`. `Snapshot.Load(Snapshot.Save(...))` across the ask gives the same result.
  - `ParryTests.A_declined_parry_walks_on_to_the_wards`: ask-me Parry and `AskWard` with `Unit.Reactions [(AskWard, AskMe)]` → the first ask's candidate is `"verb.parry"`; decline → the second ask's candidate is the ward.
  - `ParryTests.A_resumed_parry_frame_is_checked`: a hand-edited frame with `Candidate = "verb.parry"` on a non-weapon frame makes `Snapshot.Load` refuse it (`CheckReactor`); on a hero who no longer holds a Parry weapon, `Engine.Apply` of either answer throws.
  - `CleaveTests.An_ask_me_Parry_suspends_the_Cleave_and_resumes_as_an_unsuspended_one` (the frame's `Secondary` is the parrier).
  - `WeaponFrameTests.A_suspended_Parry_frames_Held_holds_no_AttackDeclared` (round-trips; the B5 closure).
- [ ] **Step 2: Run** the filtered tests. Expected: FAIL.
- [ ] **Step 3: Implement.** Update docs: `Resolution.Continue`, `CheckReactor`.
- [ ] **Step 4: Run** the whole suite. Expected: PASS, including `StandTests` :337, `MoveFramePersistenceTests` :279 and `WeaponFrameTests` :87/:123/:144/:224/:304 unchanged.
- [ ] **Step 5: Commit**: "M1-16d-1: ask-me Parry and the decline walk".

### Task 10: Parry on reaction attacks (automatic)

Synth T9; lead's calls 16, 17; owner answer 11; XSPEC B1; RM :793-795; W :1569.

**Files:**
- Modify: `src/Core/Abilities/Resolution.cs` (`ReactionAttack`; `Cleaved` on a reaction role).
- Test: `OpportunityAttackTests.cs` (:506; :532 unchanged), `ParryTests.cs`, `CleaveTests.cs`.

**Interfaces:**
- `ReactionAttack`, between the d20 and `Struck`: `Reactions.Window(rules, s, mover, AttackRoll, plan.Setup, roll, attacker: reactor, melee: IsMeleeRoll(plan.Source), reactionAttack: true)`. With `reactionAttack`, only Parry is walked and an ask-me Parry reads as `IfItChangesOutcome` (Task 9's ask branch requires `!reactionAttack`); `ask` is always null. `fired` adds `ReactionTaken`. `Struck` gets the pre-window and the windowed setups.
- `Cleaved`, when `IsReaction(DeclaredRole(use))`: the same Parry-only window on the second target, with `reactionAttack: true` (lead's call 17).

- [ ] **Step 1: Write the failing tests.**
  - `OpportunityAttackTests.No_ward_window_opens_on_an_OA_roll` (:532) stays unchanged: an always ShieldWard on the mover still does not fire.
  - `ParryTests.Parry_answers_an_opportunity_attack`: a longsword mover, an itemless reactor (its OA is the unarmed strike, lead's call 19), a roll that Parry changes → a miss; both reactions spent (each unit's own).
  - `ParryTests.Only_Parry_answers_an_OA_roll`: the mover holds a longsword and an always `ShieldWard`, on a roll both could change → `ReactionTaken(mover, "verb.parry")` only.
  - `ParryTests.An_ask_me_Parry_on_an_OA_resolves_as_if_it_changes_outcome`: ask-me Parry (party mover) → no `DecisionRequested`, `Moving` null after the command, `Resolution` null, the outcome equals the `ifItChangesOutcome` run. The same row with an unchangeable roll leaves the reaction unspent.
  - `OpportunityAttackTests.An_OA_and_a_Parry_share_the_movers_reaction` (extends `An_OA_and_a_ward_share_one_reaction_both_ways`, :506): the mover parried an OA earlier this round, so it has no reaction for a later OA of its own; and the converse.
  - `CleaveTests.An_opportunity_attack_cleaves_with_a_Parry_only_window`: the second target holds an always `ShieldWard` and an ask-me `AskWard` → no `ReactionTaken` for either, no `DecisionRequested`, `Resolution` null. A second target holding a longsword parries automatically when it changes the outcome. (This replaces the window check that Task 4's `An_opportunity_attack_cleaves` cannot make.)
- [ ] **Step 2: Run** the filtered tests. Expected: FAIL.
- [ ] **Step 3: Implement**, then update the `Opportunity` and `ReactionAttack` docs. The named exception to AB 7.3 is cited there.
- [ ] **Step 4: Run** the whole suite. Expected: PASS. Re-check every OA row from Tasks 4 and 6 (`OpportunityWeaponTests`, `PushTests`, and the Exploit, Graze, Skewer and Cleave OA rows), plus `OpportunityAttackTests`, `AskMeMoveTests` and `MoveFramePersistenceTests`. A mover that is trained and holds a Parry weapon may now parry a narrow hit. If a pin moves, find why, then re-pin it with the comment `M1-16d-1: automatic Parry on reaction attacks`.
- [ ] **Step 5: Commit**: "M1-16d-1: Parry on reaction attacks".

**Checkpoint C:** the whole suite and the client build. Reviewer: Review Focus 3 and 6.

### Task 11: The reaction preview, box 3 for OAs and `wardAc`

Synth T10; lead's calls 10, 16, 22; Global Constraints "preview equals resolution". W 21.2 box 3.

**Files:**
- Modify:
  - `src/Core/Abilities/Preview.cs`:
    - doc ~:136-141;
    - `Preview` :149;
    - `WeaponTargets` :205-290 (`declinable` :211; the `Plan` call :216);
    - the Graze line;
    - `SkewerLine` :311-341;
    - `CleaveLine` :353-374;
    - `TargetPreview` :41-48, `WeaponAttackPreview` :64-75, `VerbPreview` :92-94 (no new fields);
  - `src/Core/Items/VerbDefinition.cs` (`VerbPreviewHint.WardAc` doc).
- Test: `WeaponPreviewTests.cs` (`Generate` :162; `Preview_equals_resolution` :370, its asserts :394 and :428-462; `Weapon_preview_odds_are_exact` :782-835; `Cleave_preview_is_exact` :1188; `The_property_covers_every_kind` :1423), `VerbRecordTests.cs` (:166-178), `ReactionTests.cs` (:187).

**Interfaces:**
- `public static AbilityPreview AbilityUse.PreviewReaction(RulesContext rules, GameState s, UnitId reactor, UnitId mover, AttackRole role)`.
  - Only `AttackRole.Opportunity` is accepted in 16d-1; any other role throws `ArgumentOutOfRangeException`. Receive is 16d-2's.
  - The result is empty, with an `Error`, unless the reactor can take this OA now. The codes: no legal `leaveZone` record → `NotAReaction`; the reactor's reaction used or `noReaction` → `ReactionOnly`; the mover out of zone → `OutOfRange`; the mover exempt or not hostile → `InvalidTarget`. It uses `Threat.InZone(rules, s, reactor, mover.Pos)`, `Threat.Exempt` and `HoldsLegalOpportunity`.
  - The paid state is `Reactions.Take(rules, s, reactor, leaveZoneId, LeaveZone)`.
  - There is one target, from `WeaponTargets` called with the pick's stripped surrogate, its mode and `role`. `WeaponTargets` takes `AttackRole role`; for `IsReaction(role)`, `Declinable` and `declineVerb` are false (lead's call 10).
- `wardAc` (lead's call 22). When `Reactions.ParryOffered(rules, paid, target, user)` holds, the roll is melee, and the target's Parry mode is `Always` or `IfItChangesOutcome` (or ask-me, read as `IfItChangesOutcome`):
  - `TargetPreview.Setup` is the warded setup (`Target + ParryBonus`), and `Chance` and `ExpectedDamage` are its odds;
  - the target gains `VerbPreview(VerbIds.Parry, null, P(fires), [], 0, Setup: plain)`, where `P(fires)` is 1 under `Always` and P(plain hits and warded misses) under `IfItChangesOutcome`;
  - the Graze line's odds use the plain setup's misses;
  - Topple and Push use the warded hit faces (through `hits`); `SkewerLine` tests the primary's hit against the warded setup, and compares the same roll total against the second unit's AC unchanged (that unit gets no window, W 7.6 :961); `CleaveLine` folds the second target's Parry the same way.

  On a reaction role, no ability-ward line appears: only the Parry line. The `Preview` doc reads: "An ability ward on the target is left out; Parry is folded in (`wardAc`)".

- [ ] **Step 1: Write the failing tests.**
  - `WeaponPreviewTests.Opportunity_preview_equals_resolution`, a theory over a shared `OpportunityRows()` with seeds (`Generate`-style):
    - a longsword at d1; a pike at d2; a pike haft at d1; a haftless pike improvised blow at d1;
    - a longbow-only unit at d1 (untrained); sling with off-hand dagger at d1; an empty hand at d1;
    - a Dex dagger against a crawling Prone mover (Exploit); a spear (Skewer), once with a longsword mover (automatic Parry); a greataxe (Cleave); a greatsword miss (Graze); a warhammer (Push landing);
    - a monster item reach-2 profile at d2, and at d1 (the haft, owner answer 15); a haftless monster pike profile at d1 (the unarmed punch); a natural reach-2 profile at d1.

    For each: `AttackDeclared` (`AttackMode`, `Ability`, `Weapon`) equals the preview plan's (`Source.Kind`, `Spec.Ability`, `Source.Item?.Id`); the setup target, mode and bonus equal the rolled result; and the verb lines exist exactly when resolution fires them.
  - `Generate` gains trailing, gated draws after every existing draw (the Task 15 draws of 16c-2 included), so no existing case changes: `parry = rng.Next(4)` (0: no Parry weapon on F; 1: `Never`; 2: `Always`; 3: `IfItChangesOutcome`), written directly to F's `Unit.Reactions`, with F holding `item.weapon.longsword` when non-zero. `AskMe` is not drawn (F is not party; ask-me on a non-party unit resolves as `IfItChangesOutcome`, which row 3 covers). The ask path stays in `ParryTests` and Task 12.
  - `Preview_equals_resolution` (:370): `result.Target == (parried ? t.Setup.Target : parryLine?.Setup?.Target ?? t.Setup.Target)`, where `parried` is a `ReactionTaken(…, "verb.parry")` in the events. Its Graze-on-miss branch (:428-462) runs when the plain setup misses (`!Contests.ResolveAttack(parryLine?.Setup ?? t.Setup, result.Roll).Hit`); a Parry-caused miss asserts no Graze `DamageRolled` and no `VerbFired(verb.graze)`.
  - `Weapon_preview_odds_are_exact` (:782-835): `case VerbIds.Parry: AssertParryLine(c, t, line); withParry++;`, where `AssertParryLine` brute-forces `P(fires)` over the faces of `line.Setup`. When a Parry line is present, `AssertGrazeLine` gets the `PreviewKit.Faces` counts of the Parry line's plain `Setup`. The test asserts `withParry >= 1`.
  - `WeaponPreviewTests.An_opportunity_preview_is_refused_out_of_zone_or_exempt`: out of zone → `OutOfRange`; a Disengaged mover → `InvalidTarget`; a reactor whose reaction is used → `ReactionOnly`; no record → `NotAReaction`. Each is empty.
  - `WeaponPreviewTests.A_reaction_preview_offers_no_opt_out`: a warhammer OA preview has `Declinable == false`.
  - `The_property_covers_every_kind` (:1423) asserts a Parry line was generated in `Rows()`, and also loops `OpportunityRows()` to assert `AttackRole.Opportunity` is covered.
  - `Cleave_preview_is_exact` (:1188) gains a parrying second target.
  - `VerbRecordTests.Each_built_verbs_preview_hint_has_a_reader` (:166-178): the Parry row's comment "M1-16d: the ward's AC" becomes the reader's name (`VerbPreview` with `Verb == "verb.parry"`).
  - `ReactionTests.The_preview_leaves_reactions_out` (:187) is renamed `The_preview_leaves_ability_wards_out`, with its assert unchanged.
- [ ] **Step 2: Run** the filtered tests. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the whole suite. Expected: PASS.
- [ ] **Step 5: Commit**: "M1-16d-1: reaction preview, box 3 for OAs, and Parry's wardAc".

### Task 12: Replay

Synth T11 (replay half); Critic 11; W 21.2 :2232-2235.

**Files:**
- Create: `tests/Core.Tests/ReactionReplayTests.cs` (pattern `ContestReplayTests.A_contest_sequence_continues_identically_after_a_save_and_load`, :83-97; its canonical event text `Canon`/`Canonical` :37-75, shared or copied).

**Interfaces:** none (tests only).

- [ ] **Step 1: Write the tests.** Each builds a `CommandLog`, then compares the live run; `Replay.Run(initial, CommandLog.Load(log.Save()).Commands, rules)` (the rules overload, `Persistence/CommandLog.cs:584`; the two-argument overload uses `RulesContext.Empty`); and, at each split index k, commands [0, k), then `Snapshot.Load(Snapshot.Save(mid))`, then commands [k, n) (an ask-me frame mid-move included). It asserts equal `Snapshot.Save` text, equal `StateDigest.Bytes` and equal canonical event text. Rows:
  - `An_OA_with_Push_replays_identically`: a warhammer reactor; the mover's move command is cut short.
  - `A_Parry_replays_identically`: ask-me Parry, then `new AnswerDecisionCommand(s.Pending!.Id, Resolution.Take)`.
  - `A_parry_policy_command_replays_identically` (Critic 11): `setReactionPolicy` with `"verb.parry"`, then an attack the policy changes.
  - `An_ask_me_OA_that_pushes_replays_identically`: a `MoveFrame` ask, take, push.
  - `A_parry_policy_and_a_push_replay_across_two_fights`: `setReactionPolicy(verb.parry, always)` and an OA with Push in fight 1; the fight ends; fight 2 has a Parry under the same policy (AB 7.3: a setting lasts for the run).
- [ ] **Step 2: Run** `--filter FullyQualifiedName~ReactionReplayTests`. Expected: PASS. If a row fails, the fault is in Tasks 4-11; fix it there (systematic-debugging), not in the test.
- [ ] **Step 3: Commit**: "M1-16d-1: reaction replay tests".

### Task 13: Owner notes, roadmap, spec notes and the client check

Critic 10.

**Files:**
- Modify:
  - `docs/roadmap/README.md` (a new "M1-16d-1 notes for owners" after the 16c-2 notes, before "## All steps in order", :1395; "Next step to start", :1434);
  - `docs/roadmap/m1-vertical-slice.md`:
    - the M1-16d bullet :872-879;
    - the 14b carries :785-811;
    - the M1-16d carries :1243-1290 (including :1265-1267);
    - the forward references :886, :943, :1076, :1080, :1351, :1528, :1630, :1633;
    - the 16e, M1-17, M1-22, M1-23, M1-25 and M2 carries;
  - `docs/superpowers/specs/2026-11-16-ability-resource-model-design.md` (AB 7.3 :613-616, a one-line note on the named exception);
  - `docs/superpowers/specs/2026-11-17-weapons-design.md` (W 7.1 Parry row; W 8 zone bullet :1014-1017, "Which weapon" :1024-1026, :1044);
  - `src/Core/Run/Versions.cs` (re-read the Task 3 history line; edit only if scope changed).

- [ ] **Step 1: README "M1-16d-1 notes for owners".**
  - **What it is:** the plan link; rules 15 → 16; save unchanged at 17.
  - **Owner answers 8-15** as they apply, one line each. Answers 12 and 13 are marked "16d-2/16e".
  - **Lead's calls 1-22**, one line each, with the declined alternatives of calls 1, 2, 3, 4, 7, 16 and 17. Call 12 is named as AR 10.4's, with only the order inside tier 1 being a call. Call 6 says it follows owner answer 15 (a pike-profile monster threatens distance 1 with its haft, or the unarmed punch).
  - **Behaviour changes:**
    - an itemless fixture unit's OA is now an unarmed strike (1 + Str bludgeoning, no dice; one draw fewer per OA hit);
    - every OA raises `AttackDeclared`;
    - Parry can now change outcomes for a Parry-weapon target (the Task 8 audit list);
    - RMR 14b "opens no ward window" (:494) is kept for ability wards and amended for Parry (owner answer 11);
    - lead's call 10: on reaction attacks Push and Cleave are not optional, departing from W 7.1 "optional" until M1-25 adds a third ask option; automatic OAs fire Push and Cleave when they qualify.
  - **What players see:**
    - a pike threatens 2 squares, and its haft 1;
    - stepping away from a pike's reach draws an attack;
    - a bare-handed or bow-only fighter still swings at a foe leaving;
    - OAs graze, skewer, push and cleave, but never topple, aim, lunge or nick;
    - a warhammer OA can stop a foe's step;
    - a longsword wielder parries (+2 AC) a close attack when it changes the outcome, never against minions, and automatically against opportunity attacks;
    - the reaction-settings screen can set Parry (M1-25 UI).
  - **Versions and evidence:** rules 16; save 17 (unchanged); digest counts unchanged; box 3 in `WeaponPreviewTests.Opportunity_preview_equals_resolution`.
  - **Open:** the two 16c-2 questions (Cleave second attack and Hidden; spell attacks and Aim/Lunge), to be asked separately.
  - **Next step to start** (:1434): "M1-16d-2 (Receive and the off-turn onHit policy), once M1-16d-1 is merged".
- [ ] **Step 2: Roadmap.**
  - **Split the M1-16d bullet** (:872-879) into M1-16d-1 (built, with the plan link) and M1-16d-2 (Receive and the off-turn `onHit` policy; save 18).
  - **Close the 14b carries** built here (:785-811):
    - Reach 2+ zones: `ThreatTests.Leaving_reach_2_provokes`;
    - the displacing OA, i.e. the segment end: `PushTests.An_opportunity_attack_with_Push_ends_the_movers_segment`;
    - the resumed frame's provokers, re-verified, not stored (lead's call 1; :802-806): `MoveFramePersistenceTests.A_resume_asks_no_provoker_at_or_below_the_reactor`, `OpportunityAttackTests.A_pushed_mover_provokes_no_later_provoker`;
    - the resume hardening (:807-811): `MoveFramePersistenceTests.A_resumed_frame_whose_candidate_is_not_a_leaveZone_reaction_throws`;
    - Parry against OAs: `ParryTests.Parry_answers_an_opportunity_attack`;
    - the 14b Receive carry (:791-792) → "carried to M1-16d-2".
  - **Close the M1-16d carries** (:1243-1290) built here, each with its test. The Skewer second-unit carry (:1247-1248) closes by W 7.6 :961 (lead's call 18), with no code. The launcher-only OA carry (:1265-1267) closes with `A_launcher_only_OA_adds_no_proficiency`, `A_pike_haft_OA_adds_proficiency_when_trained` and `An_unarmed_OA_adds_proficiency`; the unarmed-threat amendment there closes with owner answer 9 and Step 4's W 8 note.
  - **Re-point the M1-16d references:**
    - :943 → "reactions: opportunity attacks and Parry built in 16d-1 (`Opportunity_preview_equals_resolution`); Receive remains (16d-2)";
    - :886, :1351, :1528 → "M1-16d-2";
    - :1076 → "Parry built in 16d-1; Receive 16d-2"; :1080 `zoneRing` → 16d-2;
    - :1630/:1633 → "`nonMinion`: built for Parry in M1-16d-1 (owner answer 10), Receive in 16d-2; on the opportunity attack it stays here".
  - **Add "M1-16d-1's share of W 21.2"** (built; tests in `tests/Core.Tests`). Before writing it, grep each name against the test files; a renamed test is renamed here too.
    - **test 3, reaction half:** `ExploitTests.Exploit_applies_on_an_opportunity_attack`, `ExploitTests.An_own_turn_Exploit_does_not_block_an_Exploit_on_a_reaction`;
    - **test 7, leave half:**
      - `ThreatTests`: `Leaving_reach_2_provokes`, `Moving_2_to_1_next_to_a_pike_does_not_provoke`, `An_unseen_square_at_reach_2_provokes`, `Disengage_stops_a_reach_2_leave`, `A_set_swap_changes_the_zone`;
      - `OpportunityWeaponTests` (the pick rows);
      - (enter and shared-reaction rows: M1-16d-2);
    - **test 31, reaction half:** `GrazeTests.A_Graze_on_the_own_turn_does_not_block_a_Graze_on_an_opportunity_attack`, `GrazeTests.A_Graze_on_a_reaction_does_not_block_the_next_own_turn_Graze`, `SkewerTests.A_Skewer_on_the_own_turn_does_not_block_a_Skewer_on_an_opportunity_attack`, `CleaveTests.A_Cleave_on_the_own_turn_does_not_block_a_Cleave_on_an_opportunity_attack`;
    - **Parry:** `ParryTests` (`Parry_turns_a_hit_into_a_miss`, `Parry_answers_every_close_attack`, `Parry_answers_an_opportunity_attack`, `Only_Parry_answers_an_OA_roll`, `An_ask_me_parry_suspends_and_both_answers_finish`), `OpportunityAttackTests.An_OA_and_a_Parry_share_the_movers_reaction`;
    - **replay:** `ReactionReplayTests` (OA with Push, Parry, the policy command, the ask-me push, two fights);
    - **box 3:** `WeaponPreviewTests.Opportunity_preview_equals_resolution`, `Weapon_preview_odds_are_exact` and the Parry cases of `Preview_equals_resolution`.
  - **Carries:**
    - **M1-16d-2:** as in this plan's "Open" section, verbatim.
    - **M1-16e:** `ifKills` and `ask` (owner answer 13); Thunderous on a real record under the 16d-2 guard; Short Grip.
    - **M1-17:** the full AR 10.4 tier 1/3a split; the skip for gear-sourced disadvantage; the shield bash as the OA pick before unarmed (W 17.9).
    - **M1-22:** monster Parry (lead's call 9); the real monster OA order (5); a monster's improvised blow with a launcher at distance 1 (16d-1 gives it the unarmed punch, lead's call 6); the haft fallback when a monster holds several item profiles (16d-1 takes the first in id order); a claw's extras on an OA (4). The pike soldier's distance-1 threat is built (owner answer 15): its M1-22 record only needs the `leaveZone` carrier.
    - **M1-23:** the AI's reaction policies.
    - **M1-25:** the filter override (`ReactionRecord` 2 → 3); the opt-out on reactions (10); the Parry policy UI; the `wardAc` badge.
    - **M2:** the focus bash as the OA pick before unarmed (W 14).
- [ ] **Step 3: AB 7.3 note** (:613-616): "Named exception (M1-16d-1, owner answer 11): Parry answers a reaction attack, automatically; ask-me reads as ifItChangesOutcome. No other reaction does."
- [ ] **Step 4: W notes** (each marked "agreed 2026-12-10, M1-16d owner answer N"):
  - W 8's zone bullet, after "its improvised attack or its haft strike": ", or, with nothing usable in hand, its unarmed strike (1 + Strength bludgeoning) (answer 9)";
  - "Which weapon": end the list with "…, the haft strike, the improvised attack or the unarmed strike, in that order";
  - the W 7.1 Parry row: "("melee": every close attack, reach, improvised, unarmed and natural included; answer 14)";
  - W 8 :1044, after "Reactions do not nest (ability model 7.3)": "One named exception: Parry answers a reaction attack, automatically (answer 11)".
- [ ] **Step 5: Client check.**
  - `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` gives 0 warnings. No new `GameEvent` exists, so `GameController.cs` (the switch at ~:181-183) needs no case; confirm with a grep of `Events.cs` against the switch.
  - **Godot hand-check:**
    1. Open `dungeon-ttrpg/` in Godot 4.7.2 mono.
    2. Run the main scene.
    3. Walk the hero several squares with a click (`WalkTo`), end a turn, and load a save made by the build.
    4. Expected: no errors in the Output panel, no unknown-event warning, and the walk stops where the core stops it.
- [ ] **Step 6: Run the done-when set** (Global Constraints). Expected: all as stated there.
- [ ] **Step 7: Commit**: "M1-16d-1: owner notes, roadmap split and the W 21.2 share".

**Checkpoint D (final):** the whole suite, the client build, the analyzer smoke, the content hashes and `git diff --exit-code`. Reviewer: all of Review Focus.

## Done when

1. `dotnet test Dungeon.sln` is all green, with no test deleted except the renamed and replaced ones listed in Tasks 3, 5 and 11.
2. `dotnet build dungeon-ttrpg/DungeonTTRPG.csproj --no-incremental` gives 0 warnings.
3. The AnalyzerSmoke build reports `error DUN001`.
4. `dotnet run --project src/Sim -- content-hashes` and `-- stream-handles` leave `git diff --exit-code` clean (`dungeon-ttrpg/addons/godot_ai` excluded and untouched).
5. `RulesVersion.Current == 16`; `Snapshot.CurrentVersion == 17`; `StateDigestTests` unchanged.
6. The RM M1-16d bullet is split, with 16d-1 marked built; the "M1-16d-1's share of W 21.2" line is written; the M1-16d forward references (README :1434; RM :791-792, :886, :943, :1076, :1080, :1351, :1528, :1630, :1633) are re-pointed.
7. The README "M1-16d-1 notes for owners" lists owner answers 8-15 and lead's calls 1-22.
8. The AB 7.3 and W 7.1/W 8 notes are written.
9. The Godot hand-check passes.

## Self-review

- **Spec coverage:** every 16d-1 item from the brief has a task:
  - per-holder reach and threat, with `Provokes` shared: Task 3;
  - the OA pick, unarmed last per owner answer 9: Task 3;
  - the `leaveZone` record: Task 5;
  - OAs through `Plan` with `Opportunity`, proficiency, and the test 3 and 31 halves: Task 4;
  - `VerbOf`'s reaction input (Topple, Aim, Lunge, Nick) and the off-hand flat: Task 2;
  - Push ending the segment, the client fix and the hardening: Task 6;
  - the Parry policy reader, the loader and the filter: Task 7;
  - automatic Parry on own turns and the Cleave window, with the audit: Task 8;
  - ask-me Parry: Task 9;
  - Parry, and only Parry, on reactions: Task 10;
  - `wardAc` and box 3: Task 11;
  - replay, including the policy command and two fights: Task 12;
  - docs, the RM split, the re-pointing, the share line, the carries and the spec notes: Task 13.

  Synth Critic items 6, 9, 10, 11, 12 and 14 are folded in; 1, 3, 4, 5, 7, 8 and 13 are 16d-2's. The plan critique's real blocking and should-fix findings are folded in (`m116d/critique.md`).
- **Step scan:** each code task has failing tests, a run with the expected failure, the implementation, a full-suite run and a commit. Pins that pass at HEAD are marked.
- **Line cites:** re-verified at HEAD `04d4782`. `CheckLeaveZone` is :265, `WalkTo` :57-99, `CleaveCandidate` :882, `Reactions.Mode` :31 (signature kept), `AttackDeclared` `Events.cs:112-113`.
- **Type consistency:** `ReactionWeapon`, `OpportunityWeapon`, `Provokes(…, UnitId? dragged)`, `ReactionAttack`, `GuardVerb`, `IsMeleeRoll`, `ParryOffered`, `GuardFires`, `RoleOf`, `ParryBonus`, `Filtered`, `Window(…, attacker, melee, reactionAttack)` and `PreviewReaction` are named the same everywhere they appear. `AttackDeclared` asserts use its real fields (`AttackMode`, `Ability` enum, `Weapon` item id, `Role`).
- **Review Focus:** each of the eight items names the tests that pin it.
- **Proportion:** signatures, test names and expected values; no method bodies beyond one-line conditions.
- **Departures from the synthesis**, each recorded above:
  - the haftless pike threatens 1 and 2 (an improvised blow at 1), not 2 alone (Task 3);
  - a Cleave after an OA opens a Parry-only automatic window, not none (lead's call 17);
  - only Parry answers a reaction attack (lead's call 16; owner answer 11);
  - `Plan`'s role defaults to `RoleOf(ability)` (lead's call 7);
  - Nick is off on reactions (lead's call 21);
  - the record and resolution halves of synth T4/T5 are swapped, so every task stays green (Tasks 4 and 5);
  - synth T8 is split into automatic Parry (Task 8) and ask-me Parry (Task 9);
  - the rules bump is in Task 3, not synth T11.
