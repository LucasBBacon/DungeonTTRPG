# M2 Full Run

**Question it answers:** Does a 1–2 hour run hold together? (MAIN 9)

**Scope:** four classes (Vanguard, Shade, Arcanist, Herald) to level 10;
pick-one-of-three offers; companions (cap 3, with the pre-authorised cap-2
fallback); 5 floors drawn from 8 themes with 15 bosses; camps between
floors and a simple hub screen; Curiosities; full exploration; save and
resume through the suspend slot; the profile file (CC-11 moves it here
from M3); the full simulator.

**Shape of this milestone:** build steps M2-01 to M2-24 first, then the
gated balance sequence SV 7 requires (M2-G1 to M2-G4), then sign-off.
SV 7 states that each gate must pass before the next starts. Checks that
need many full runs (offer variety, morale rates, simulator reports) are
read in M2-24 or the gates, not in the step that builds the feature.

**Sign-off checklist:** SV 7 "M2".

Steps in this file are coarser than M1's. Each is still one testable
capability; its task plan will split it further when it starts.

---

## Phase A: Rules breadth

### M2-01 Riders and layers

**Goal:** Damage riders and layers work for every unit.

**Implements:** SM 8.2, 8.5; AB 9.1–9.4; C8, C9.

**Depends on:** M1-END.

**Done when:**
- [ ] AB 16 "every rider bound" passes.
- [ ] One rider per target per use, and at-will riders once per turn
  (tests).

### M2-02 M2 conditions, Downed and movement states

**Goal:** The 22 M2 conditions, Downed, Flying and Jumping work, with
Treat and tonics.

**Implements:** CO 8 (C4), 18.1, 21; DH 11 (DH-11, DH-21); AB 7.2.

**Depends on:** M2-01; decision D-20.

Carried from M1-18a: a Downed unit cannot drink. Healing blocks
(Withered) go after the potion's minimum of 1, with
`HealApplied.blocked`.

Carried from M1-18b (and M1-18a), all in `Rests.Complete`:
- Get up and Treat go before the heals; Slot Renewal goes after the
  `rest` pools.
- `untilRest` ends after Slot Renewal, last in the order. Until it is
  handled, `RestsTests.No_M1_content_lasts_until_a_rest_or_camp` fails on
  any content that uses it.
- Weary clears one level per rest (conditions design 18.10); it does not
  end outright.

Carried from M1-18c: decide whether a Downed member's armour can change
after a rest. The party view does not read HP, so today it can.

Carried from M1-19b: Help (with Helped) gets its SRD 5.2.1 check before
its record ships. The check of the universal actions (Vanguard design
18.1) does not cover it.

Carried from M1-20a-1: each new condition record needs its row in
`conditions/conditions.equiv.json`, which the loader requires (VG 9.2),
and `ClassFlagTests.The_table_has_one_row_for_each_loaded_condition`
counts the rows (11 today). A condition defined in code
(`Conditions.CoreDefinitions`: Steeled, Unyielding, composure) is outside
the table: the loader neither asks for its row nor accepts one. Its row
is in code, `ConditionEquivalence.Core` (M1-20a-2), which
`FlagNotCondition` reads too;
`VanguardCheckTests.Each_condition_defined_in_code_has_a_row` fails
without it. A new kind joins `ClassEffectKinds.Conditions`.

Carried from M1-20c: Chilled halves the speed. If it can land on a mover
in the turn that Bar the Way stops it, the ruling on a movement debt
held at the stop (carried to M2-04, with a box there) is due here first.

Carried from M1-20f (VG 6.7, 13.1): Momentum also ends when its target or
its holder is Downed. Today a target at 0 HP leaves the state
(`Harm.Remove` calls `MomentumRules.TargetGone`), and a holder that is
incapacitated loses it in `Denials.IncapacitationSweep`. A Downed unit
stays in the state, so this step calls both where a unit goes down.

Carried from M1-21b: a Downed unit cannot use Patch Up (Downed implies Incapacitated, which has no bonus action, CO 18.2), so Grim Resolve never stands it.
Nothing says so yet, since no M1 unit stands at 0 HP; and `HitPoints.RaiseLevel` heals such a unit. This step tests both.

Carried from M1-21f: a level-up gives a Downed unit no HP (DH 7.3, 20.5). `HitPoints.RaiseLevel` adds the rise at 0 HP too, and
`Healing.RaiseLevel` then ends Bleeding: both learn of Downed here.

**Done when:**
- [ ] If Chilled can land on a mover in the turn Bar the Way stops it,
  the ruling on a movement debt held at the stop is made here, not in
  M2-04 (carried from M1-20c).
- [ ] CO 20.1 validators pass on the M2 catalogue.
- [ ] Scarred tests pass; DH 21.4 Downed inertness properties pass.
- [ ] `LiftsDownedUnapproved` passes.
- [ ] A Downed unit that gains a level stays at 0 HP (test; DH 20.5; carried from M1-21f).
- [ ] Momentum ends when its target or its holder is Downed (tests; VG
  6.7; carried from M1-20f).

### M2-03 Items, second wave

**Goal:** Rarity tiers, rolled lines, identification, and the M2
weapons, armour, trinkets and consumables exist.

**Implements:** ITEMS 6, 11, 12.4–12.5; W 22; AR 9, 10.2; TK 13–17, 19;
CN 7.3–7.4, 11–16; IR-4; TK-11 to TK-17; DH-41, DH-44.

**Depends on:** M2-02.

**Delivers:** the D-22 step ([M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 1, 6.2 MS-42):
- D-22's halving in the shared damage function (DH 20.3 step 2), lifting
  the load refusal of `half`.
- The per-part save shape (AB 14.1) and Frost Shard (CN 16.4).
- The single D-22 and D-23 refactor of the damage function, and the
  D-23 lift too if this step's consumables can be used out of combat
  without starting a fight (**lead's call**; record 8 items 12 and 17).
- Carried from M1-17b: `CanWear`'s slot parameter and `LocationOccupied`
  (worn pieces; AR 16.3), and the training gate on weapon-set swaps
  beside OD-10.
- Carried from M1-17c: `ActiveReactionProperty` and the `ReactionCap`
  suppression by slot order (AR 5.5, AR 17.2's Requirements row) beside
  `LocationOccupied` (M1 has no reaction-granting armour, shield or
  trinket property); Plated's speed −1 and its `CountsAsHeavy` (AR 6.1,
  12.7); Hushed, which removes both parts of Clatter (AR 7.3).
- Carried from M1-17d-1: plate's PR adds `notFamilies: ["family.plate"]`
  to Adamant (AR 14.2's "not plate"; M1 has no plate family); the
  buckler and reliquary shield kinds and their table rows (`shieldKinds`
  on Guarding, `ShieldKind` widened); Warding Lining, Reprisal, Guarding,
  Bashing Rim, Shelter and the M2-verb signatures as gear property
  records; the piercing reduction after Spiked Boss (AR 9.1). Later:
  `tower` for Hailguard (its `shieldKinds`), and Blued. Hushed ORs into
  `Armour.QuietOf` beside Muffled.
- Carried from M1-17d-2: the focus bash (W 14), the focus holder's OA
  stays the unarmed strike; Bashing Rim's Stagger reads the bash source
  (`AttackKind.Bash`); revisit the Grants and Forestroke exclusion for
  `AttackKind.Bash`.
- Carried from M1-17e (the AR 10.4 reaction window): the party ally's
  "ask me" prompt (Shieldwall, Gatekeeper; M1-17e decides an ally's "ask
  me" Interpose as `ifItChangesOutcome`, with no prompt) and the
  `nonMinion` filter; Staggered switching Interpose off; the window's
  steps 0 and 0b; step 3b, Parrying and allies' Guarding (lifting M1-17e
  lead's call 8's load refusal of a pool on an `allyAttackRoll`
  reaction); Pry Deep skipping Parry. The tower shield's Interpose
  (reading `IsStrainedBy`) is Later, with the tower shield (AR 10.2;
  [m4-breadth.md](m4-breadth.md) "Later").
- Carried from M1-18a: Administer (within 5 feet, an action by CN 18.3;
  the SRD has a Bonus Action) and throw, with their `ItemUseMode`
  members; Hand over and `ItemSplit`; `use.ability` (CN 18.3); further
  `DestroyReason` members with their transition rows.
- Carried from M1-18c: trinkets share armour's rest gate (ITEMS 7.1,
  18.1, 19.2).
  - The worn places join the `ItemEquipped` rows, `PartyView`'s `Move`
    helper, its `RestOnly` check and the worn-armour clause of
    `InventoryAssert.Holds`. `LocationOccupied` goes between `Untrained`
    and `RestOnly` (AR 16.3).
  - The first worn item that changes maximum HP, Recovery, Strength or
    room breaks what
    `ArmourChangeStateTests.No_M1_armour_changes_HP_Recovery_Strength_or_room`
    pins; extend that test to trinkets. Then decide what a change does to
    current HP, compute room after the swap (ITEMS 5.4), and check that
    `PreviewMove` reads Strength after the move.
- Carried from M1-18c: Hungering (DH 12.1; weapons design 18.2, wave M2),
  a small heal when its holder drops a unit. W 22's M2 list does not name
  it.
- Carried from M1-21c: Hook's shift (W 7.1, 7.6) lets the player choose
  the end square. `ForcedMovement.Plan` takes it as `end`; without one the
  engine uses the fixed square order. `PushChoice` acts on a Technique's
  marked push alone, so Hook needs its own question.

**Preconditions:** the AB owner answers whether an area rolls damage
once or per target (record 7 item 14), and whether a Minion that
succeeds attempts a flagged rider (record 7 item 15). The M2 review of
open decisions ruling 1: whether shields, foci and the staff (category
Focus in code, `src/Core/Items/ItemDefinition.cs` line 13) may go to an
empty spare set on pickup. It is decided with Hand over, the Arcanist
and Herald kits and the training gate on swaps (**lead's call** on the
step; [open decisions rulings record](../superpowers/specs/2026-12-09-open-decisions-rulings-design.md) 1.1, 8 item 2)
**(agreed 2026-12-09, open decisions ruling 1)**.

Carried from M1-20b: a scroll read (AB 6.4, change CN-11) and a wand
charge (an item pool tagged `camp`) read and set the user's
`TurnBudget.CampSpent`. Neither passes `Pools.Spend`, and
`ItemPools.CheckSpend` reads no flag today. A test uses the shipped
Onslaught in both orders. An opener's camp spend does not count against
the striker's round-1 turn
(`VanguardKitTests.A_camp_spend_made_as_an_opener_does_not_bar_Onslaught_on_the_round_1_turn`):
decide it before a scroll or a wand can open a fight.

Carried from M1-20d: a weapon property may grant an `onHit` charge that
deals damage (`PropertiesKind.NeedGrant`), and no check measures how
much: `content.VG132.HewCeiling` reads a class's records only. No M1
property grants one. The first that does brings the check, here or in an
earlier step.

Carried from M1-20e: Lunge Guard gives what Empower's Lunge line gives.
When its weapon loads, `EmpowerRules` must not offer the line where the
property acts already, as it does for Paired Throw. Two guards that no
M1 content can meet are owed a test here: `EmpowerRules.Applied` does
nothing once the run has ended (Reprisal is the first effect that harms
an attacker for its own hit, so the hero can fall inside it), and
`EmpowerRules.NickThrowGains` refuses an off-hand Nick weapon that
cannot be thrown (with the first such weapon, here or in a later step).

**Done when:**
- [ ] ITEMS 19.1 rules 14–31, AR 17.2 M2 tests, TK 18.2,
  CN 19.1–19.2 pass.
- [ ] Identification tests pass.
- [ ] Reprieve Phial tests pass, including that the phial cannot be picked
  up in combat ([open-questions rulings](../superpowers/specs/2026-12-09-open-questions-rulings-design.md) OQ-25).
- [ ] The D-22 tests of the [M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 6.3 pass.
- [ ] A scroll read and a wand charge share no turn with Onslaught, in
  both orders (test); a camp spend made as an opener is decided (carried
  from M1-20b).
- [ ] A gear charge's damage is held to a ceiling by a check, or no
  property grants a charge with damage (carried from M1-20d).

### M2-04 Offers and levels 4–10

**Goal:** Pick-one-of-three offers and level-up to 10 work, proven on
the Vanguard.

**Implements:** CL 7.5, 12.3; AB 10.2–10.3; VG 14 (all M2 rows),
VG-4, VG-7, VG-12, VG-17, VG-19, VG-20; SM 7.2.

**Depends on:** M2-03.

**Delivers:** the `attackAgainstOther` trigger kind for the Redoubt's
Retort Strike (level 6), hooked after W 7.5 step 15 as AB 7.2 sets it
(M1-16b ruling 4; [M1-16b rulings record](../superpowers/specs/2026-12-09-m1-16b-rulings-design.md) 1.4).
Carried from M1-17b: AR 6.4's level-up line "AC +1: armour band" at
levels 5 and 9 (bands change only there, which M1 never reaches).
Also carried from M1-17b, through M1-19: the class ceilings
`armourTrainingCeiling` and `shieldTraining` (data since M1-19a) bound
the armour and shield training offers of AB 10.2 (armour design 7.2),
and the check for it is AR 17.1 rule 16's open half
([table](README.md#ar-171-on-the-m1-data)).

Carried from M1-19a:
- Extra Attack (level 5, so M1 never reads it): `Turns.AttacksPerAction`
  becomes a fold over the unit's class and level; a Binding Parry push
  that moves the attacker out of reach forces a re-pick of its next
  attack (M1-16e-2 lead's call 20); the budget stores one `ActionWeapon`,
  so a second Loading weapon in the same action overwrites the first
  (M1-16b-2 plan call 12). Extra Attack joins the `CREDITS.md` sentence
  when its record ships (Vanguard design 18.1).
- The by-level lists of `content/classes/` past level 3
  (`ClassLevels.Built`), and `rankSchedule`.
- `content.ABL145.CapOfEight` counts the named pools a class lists; this
  step adds the offers that create pools (AB 14.5, CL-2).
- The class fields refused in M1-19a (`offerLanes`, `offerExcludes`,
  `triggerMenu`, `leans`, `level1MechanicIds` [built in M1-21a],
  `signatureEvents`, `signatureVerb`, `seedTarget`,
  `companionMainAbility`, `scalesBy`, `rankOverride`, weapon-training
  filter expressions) arrive with the
  step that first reads each. `creationPicks.stance` becomes optional
  with the first class that has no stance.
- `stance.bar_the_way` gains `setHit` and `slipPast` with the Redoubt
  clause and the `onSetHit` and `slipPastProvokes` triggers (Vanguard
  design 7.4, 7.11, 8.2); `StanceTrigger` gains `SlipPast`.
- From M1-16b-2: `weaponAttack` records accept only `{shape: single}`;
  lift `AbilityRules.CheckWeaponAttack` rules 4-6 when a class
  `weaponAttack` ability needs its own target spec (M1-16b-2 plan call 6;
  REC lead's call 1), unless an earlier step writes one.

Carried from M1-19b:
- `Pools.Max` folds items and effects (AB 6.2). Today a content pool's
  maximum comes from its record and the unit's class alone.
- Class and stance waves, with Shieldwall: creation has no refusal for a
  class or stance of a later wave, since M1 ships none (M1-19b plan call
  11).

Carried from M1-20a-1:
- The ability cost `onEvent:<id>` (VG-7), refused at load until here.
- The rank validators `RankAddsNoDice` and `RankKeepsBounds` (VG 6.4 rule 8), and the rank II texts: M1
  has no rank II.
- The Parry Empower line acts, after the VG-18 ruling (VG 6.6). Its record exists; until then Empower is
  greyed on a Parry weapon. The same ruling covers the lines that echo a weapon property [in play such a line
  does not fire where the property acts already: M1-20e call 3; whether the record may stay is still this
  ruling's], and whether Parry's line keeps the kind `reactionAc.ally`, which is also Shieldwall's (VG 7.13).
- `subject` and `trigger` on the Empower line records, read by the copy registry (CL 12.1; VG 7.13 "per
  line"), with a subject for Parry's ally.

Carried from M1-20a-2:
- `content.VG132.TechniquePickerSize` counts every option of a pool that a class can have. With
  `offerExcludes`, offers, and Ram in Press's place, the reachable sets differ: the check counts each.
- `content.VG132.HewCeiling` measures a use once, at the first built level that has it, since nothing it
  reads depends on the level. Hew's die step and the collision band 2 / 3 / 3 do: it then measures at each
  built level, those of `hewCeilingLevels` (1, 4, 5, 10) among them. An Art is `CampOptionBound`'s.
- `HewCeiling` fails an ability with an area or with more than one target. The first option, Art or feature with
  one is summed over the hostiles it can reach (VG 6.4 rule 8).
- `HewCeiling` does not measure what a condition deals later: an option whose ability applies Bleeding passes
  with that damage uncounted. The first Technique that applies a condition which deals damage needs that measure.
- `HewCeiling` does not measure the weapon's own damage in a linked `weaponAttack` ability: such an ability
  passes with only its damage parts counted. The first option, Art or feature with one needs that measure,
  here or in `CampOptionBound`.

Carried from M1-20b: the pools of 2, Onslaught's from level 5 and Patch Up's from level 6 (VG 7.2, 7.3),
as data in `classes/pools.json`. With them the texts `feature.vanguard.onslaught.text` ("Once per camp,
…") and `feature.vanguard.patch_up.text` ("Once per rest, …") are no longer exact and are reworded. An
Art spends `pool.surge` and never comes with the extra action, so it is an ability of its own and not the
`onslaught` hook. The pin
`VanguardKitTests.A_camp_spend_made_as_an_opener_does_not_bar_Onslaught_on_the_round_1_turn` is decided
before an Art or a slot spell can open a fight, since both would then come with the extra action in one
charged turn. `offerExcludes` keeps `timescale:surge` (VG 7.11): the rule that an `onslaught` record
spends a camp pool reads the pool record, not the folded refill tag (AB 6.2), so a retagged `pool.surge`
would let Onslaught share a turn with a camp spend.

Carried from M1-20b (final review), two content checks. Neither has anything to refuse in M1's content.
- An ability that heals is paid from a pool or an item, and that pool is not a `turn` pool (DH 12.1: no free
  healing). Today an `atWill` record of cost `none` with a `heal` loads and heals at every use, in and out of
  combat; `content.DH21.MissingRestDefensiveTool` asks a pool only of a class's rest tool.
  `PatchUpTests.An_unpaid_heal_loads_and_heals_without_limit` pins it.
- The effect kind `action.extra` and the hook `onslaught` go together: a feature or option that declares the
  kind links an ability with the hook, and one that links such an ability declares the kind. Today nothing
  compares them, so a class's budget checks could miss a second action.

Carried from M1-20c:
- `setHit` and `slipPast` stop through the same `Resolution.Stop` and the same marker; `Threat.WouldStop` then
  takes the trigger. A Receive's hit stops nothing until then (`BarTheWayTests.A_Receive_hit_does_not_stop`).
- The first foe that holds the stance stops heroes (`BarTheWayTests.A_foe_with_the_stance_stops_a_party_mover`,
  on a state written by hand: a load refuses a foe with a class until then). The marker lasts until its holder's
  next turn start, not its turn end: read a move granted on another unit's turn (Spurred) with that in mind.
- The rows of VG 12.1 that M1 has no records for join `CompositeLockoutTests`: the rest of row 1 (a Receive hit and
  a slip past stop; Retort Strike, also by `wardensReach`, never does); a Squared-Up unit that Disengages (CL 14's
  "with Challenged"); a slip past a Redoubt; Topple II's push; the single Redoubt; Wrecker with a Redoubt; Square Up
  with a stop on a second hostile; Teetering; Earthshaker; the Domino link; Stance Drill (M1-20c's
  `BarTheWayTests.A_unit_with_two_stances_that_stop_stops_once` is redone on the real second stance); and Spurred and
  the slip past as movement after a stop. A row whose record comes in a later step moves there by name.
- A stop forgives a movement debt. When a slow leaves a unit with more used than its speed and grants, a later Dash pays
  the debt first; after a stop it does not, since the stop counts from its own baselines (VG 7.4), so the stopped unit
  can have more movement than its unstopped twin.
  `StoppedMovementTests.A_debt_held_at_the_stop_is_forgiven_until_M2_04_rules_on_it` pins it: 2 squares against 0. This
  step rules on whether the baseline carries the debt: `StopUsed` = min(`MovementUsed`, speed + `MovementGranted`) at
  the stop. That covers a slow that lands before the stop, the attack's own included; for one that lands after it, the
  same bound would have to be read in `Turns.MovementLeft`. The ruling comes before any effect that lowers a speed can
  land on a mover in the turn it is stopped. Chilled is a condition of M2-02: if it, or an item of M2-03, can do that,
  the ruling moves up to that step.

Carried from M1-20d (from M1-20a-2): `content.VG33.TechniquePush` does not hold that a feature lists the
option of a marked push, nor that the option spends `pool.techniques`. Since M1-20d a rule reads the mark (the
size limit). This step's rank validators close it, or say why no record can reach it.

Carried from M1-20d (from M1-20a-1): the Hew cap of VG 6.4 rule 7. No rule in play reads `hewUseCap`. It holds
only because the cap equals the pool at every built level. Fresh Reserves (level 10) makes the pool larger than the
cap: its use cannot pay for Hew, and a move it pays for deals no collision damage. The reader belongs where a charge is
found payable (`AbilityUse.Payable`), so that neither the question at step 7 nor the off-turn policy offers Hew past
the cap. Until then a cap below the pool loads and does nothing.

Carried from M1-20e: `EmpowerRules.On` takes the highest rank of a line that the class level has reached. Only the
figure of a push is read by rank (`pushSquares`, one for each rank); every other line of rank II (Topple's push,
Cleave's shield, VG 6.6) needs its own code. A line whose rank II cell is "—" has no second rank. The lines of the M2
verbs (Hook, Vex, Flourish, Puncture; VG 6.6) each need a record and an arm in `EmpowerRules.On`, which answers no for
a verb it does not know. A line that leaves a mark (Hook II, Puncture, Parry) needs its verb in `EmpowerMark.Verbs`,
and Parry's lasts to the wielder's next turn start, which a state refuses today: while a turn is held, a mark with the
current turn id is accepted only on its holder; before round 1, when no unit holds the turn, it is accepted on none; and
a mark of an earlier turn is not read. Beside an attack record's own push the Push line can lengthen a move into a
collision; no check charges that to the line, so the first such record of a class measures it (`HewCeiling`). Two guards
that no M1 content can meet are owed a test here: `EmpowerRules.SavesWorse` counts no Topple save when the charge has a
`resolve` of its own, which holds the target's save slot (with the first Empower record that has one), and
`GameState.MarkEmpower` writes no mark twice (with the first mark that outlasts a turn).

Carried from M1-20f, the clauses of Momentum that need this step's records (VG 6.7, 6.5, 6.4):
- Ram stands in for Press: a paid Ram sets Momentum and a cash-in may take Ram. What Momentum is about is the ability
  of a `core` option that names `verb.empower` or `forcedMovement.push` (`RulesContext.IsMomentumOption`): this step
  sees that Ram's option is one and that no other new option is.
- From level 3 a cash-in may take the subclass signature option instead, within that option's own bounds and
  once-a-round limits. `ClassEffectKinds.MomentumFree` today frees Press and Empower alone.
- Puncture's line is the first with `payable: false`: a cash-in does not take it. A fixture line holds that today
  (`MomentumCashInTests.Only_a_payable_line_is_free_and_only_by_the_feature`).
- Sure Form's miss is no hit, so it neither cashes Momentum in nor sets it; a Retort Strike is an attack on another
  unit's turn, so it does neither too. `MomentumRules.Set` asks only whose turn it is, so the first reaction attack that
  can happen on the hero's own turn needs a check of its own there.
- The Square Up II pairing (VG 6.4 rule 2) lets a cash-in join a paid Square Up on one hit. `Resolution.ContinueOnHit`
  ends a hit's questions about its charges at the first take, paid or free. Since M1-21c a taken Press may ask once more, how
  it moves the target (Pivot), and the hit then lands from `Resolution.ContinueOnTalent`. The frame names one `Taken` and one
  `Payer`, so a paired charge needs a place there and an order against that question.
- `naturalHighFree`, `surge.ramFree` and Arsenal's payable line are free effects too: one a hit, the player picks, and
  none of them sets Momentum.

Carried from M1-13a, through M1-20e and M1-20f: a Technique as a real source of a condition record, through the object
form of an ability's `effects`. No rank I Technique applies a condition itself; Empower on Topple only makes the verb's
own Prone likelier. The first Technique that applies one (Low Cut's Staggered, VG 6.5) is this step's.
On a reaction attack `Resolution.OffTurnCharge` skips a condition-applying charge already, and that stays (VG 6.4 rule 5).

Carried from M1-21a:
- `level1MechanicIds` of the Vanguard gains `shieldwall` with that stance, and the Weaponmaster's `mechanicIds` gain
  `verb_borrow` (VG 8.1). A subclass record gains the fields `offerLaneAdjust`, `artId` and `standFastRiderId` (VG
  13.1), each refused as an unknown field until its reader is built; so are `requires` and `barredFor` on a talent.
- `content.CL122.SubclassAddsPool` fails every subclass feature that links an ability, and every subclass option, or
  own-turn feature with a pool and no ability, that is used as nothing of the class that spends the same pool is. A
  subclass that needs one of these says so in the check. It does not see an own-turn feature with no pool and no ability.
- A subclass gives no ability yet, and `ClassLinks.Of` reads a class's own features only. The first subclass option
  (Borrowed Form, Square Up, Ram) needs a way to grant its ability with the pick; `UngrantedClassLink`,
  `UnlinkedClassGrant`, `ClassPools` (what the ability costs) and `AreaCapByLevel` then read the links of the
  subclasses that a class offers.
- Low Cut is a talent that adds an option to `pool.techniques` (VG 6.8). The talent record gains the field for it, and
  `content.VG132.TechniquePickerSize` then reads `classes/talents.json`.
- The level-2 menu changes (VG 7.6): Low Cut joins it and Grim Resolve moves to level 7.
  `TalentRecordTests.The_records_are_the_level_2_menu` changes with it.
- `LeanSpread` (CL 6.2, 12.2) is not built: it reads `leans`, which is refused until its reader exists. This step adds
  both, or names the later step that does.
- `content.VG132.TurnAllowanceNoDamage` has an empty allow-list. Battering Force's `collision.damage` is its first id
  (VG 7.9): the check fails a kind that ends `.damage` already. The other turn allowances (Twin Verb, Square Up and
  the rest) come as pool records.
- `TurnAllowanceNoDamage` does not see the damage of a linked weapon attack: it reads the ability's damage parts, and a
  weapon attack takes its damage from the weapon.
- No check asks a pick that names `cost.free.empower` or `shove.free` to spend a turn allowance (since M1-21d the loader
  asks it of a talent with `shove.free`; a feature with `cost.free.empower` and no pool loads and is never ready), or two picks to spend
  different ones, or that some pick spends each allowance (AC 3.3). The record tests pin the M1 picks.
- `content.VG132.HewCeiling` measures a talent that changes an option by itself, and counts nothing for Prone. The
  first talent, rank or signature option that lengthens another's push measures the two together.
- `HewCeiling` may report twice an option that a class and its subclass both list, or that two of its subclasses list.
- `sharesToppleCount` on a verb other than Topple loads and does nothing: only Topple's save reads it
  (`WeaponAttack.ToppleSave`). A second source of the count needs its own reader; Drive Through has one since M1-21d
  (`FreeShove`).
- A talent's `ends` is tried in the order of its list. Grim Resolve II adds `cond.staggered`. The kind `condition.end`
  is refused on every record but a talent, since no other has `ends`; one that ends a condition gains the list first.

Carried from M1-21b:
- `condition.end` and `stand.free` on a talent whose `modifies` is an option, or a feature that links no healing ability,
  load and do nothing (`HealRider` reads them on a heal alone). The first talent of another shape brings its reader.
- Two talents on one heal (Grim Resolve II beside Grim Resolve) join their lists in the order of the talents' ids and end
  one condition between them. `UseAbilityCommand.Cure` names one. This step says whether rank II replaces rank I.
- A named `Cure` that the tick's own turn-start step ends refuses the use, with nothing spent. No M1 record gives Dazed,
  Frightened or Bleeding such a window. An unnamed use at full HP whose only condition ends there is refused `FullHealth` in
  the same way; the preview says yes in both.

Carried from M1-21c:
- Pivot shifts 1 square (`TechniqueMove.ShiftSquares`) and 2 from rank II (VG 7.6), where one square may be reached in two
  ways. The rank of Press, once an option's rank reaches its ability, gives the figure. From rank II the player also chooses
  the distance of the push and of the pull (VG 6.5, 7.6: "up to"); the options hold one push and one pull today, so they need
  more numbers or a further answer.
- For a Wrecker, Pivot changes Ram (VG 7.6): `PushChoice.TalentOn` finds a talent by the one option its `modifies` names, so
  Ram needs a second name or a rule. A pulled Ram keeps its Prone save if it stops early; a shifted one makes none.
- `PushChoice` acts on the push marked `techniquePush` alone. A talent with `forcedMovement.pull` or `.shift` whose `modifies`
  is a feature, or an option without such a push, loads and does nothing. Of two such talents on one option the first acts.

Carried from M1-21d:
- Drive Through also follows Ram's push (VG 7.6): it reads the mark `techniquePush`, so Ram's push gets the mark or the
  talent another way to see it. Ram's own Prone save shares the count with the Shove's Prone.
- A hero may hold two level-2 talents once the camp or a later level gives one. With Pivot and Drive Through on one Press,
  Pivot alone asks (`Resolution.TalentAsks`). VG 7.6 forbids neither beside the other, so this step adds a further question or
  says why not. A frame names one talent.
- The Shove has the universal Shove's range of 1 square. Whatever gives a Shove a longer reach also brings a Receive's Empower
  line within it, which VG 7.13 counts for Drive Through. `FreeShove.Pushes` leaves that line out, since no M1 Receive is that
  close: it then gains the case.
- The Shove is no Shove for `onShoveSuccess` (VG 7.6): it raises `SkillContested` as the universal one does, so the trigger
  must tell the two apart. `TurnAllowanceSpent` comes just before it.
- A Shove for Prone that is lost leaves Topple's count, and a Topple that is saved against spends it. If a second Prone source
  shares the count, this step says which of the two it follows.

Carried from M1-21e:
- `PractisedHand` takes the first feature that names `cost.free.empower`, the class's before the subclass's, and its pool. No
  test has two features with the kind: the step that ships the second one pins which acts. Sure
  Form and Borrowed Form III spend the same allowance (VG 7.9), and Arsenal's per-hit line is a free effect of another limit
  (VG 6.4 rule 3): each needs a payer of its own in `ChargePayer`, or a pool that the question names. An option number and a
  payer that an older build does not know move the save version.
- Practised Hand never works on a granted attack (VG 8.1). M1 has none, so nothing tests it: the first step with an effect that
  grants an attack leaves option 3 out there, with a test.
- A line that is not payable (Puncture) is never offered it; the test uses an edited record until one ships.
- A Cleave's hit has no verb, so no Empower line. If a rank gives it one, the question lists Practised Hand there by itself, but
  the landing does not apply the line: `Resolution.CleaveLanded` calls neither `EmpowerRules.On` nor `EmpowerRules.Applied`, as
  `LandWeapon` does. That step adds both, with a test.
- Off turn, Practised Hand's branch in `Resolution.Struck` asks for no Shove of Drive Through. A Shove with a longer reach needs
  the call of `FreeShove.OffTurn` there for a Receive's hit (carried from M1-21d).

Carried from M1-21f:
- `ClassLevels.Built` bounds `ExperienceRules.LevelFor`, `HitPoints.RaiseLevel` and the load. A hero keeps the experience it earns
  past level 3. Level 10 costs 540, not 270 (ENM 16): `LevelFor` learns it.
- A load refuses a level that is owed and not asked about. Once `Built` rises, a run saved at level 3 with 810 experience or more
  is such a state. This step either moves the save version, which refuses older runs plainly, or lets the load ask the question.
- `LevelUps.Resolve` knows the choices talent and subclass alone, and stores any other as a talent. An ability rise and an offer
  are choices of their own, and an offer's options are drawn, so they do not come from the ladder's row.
- A talent the hero holds may stand in a later row too (VG 7.6): `LevelUps.Request` lists the whole row.
- `LevelUpCard.Overflow` is the experience past 540 once the Top-up has acted. From level 4 on that is no surplus: it goes there.
- The pools of a level and its grants are listed by the card already (`PoolChange`, `LevelUpOption.Abilities`); proficiency,
  attacks and armour bands are not.

**Done when:**
- [ ] CL-2 cap validator passes; `CampOptionBound` passes.
- [ ] Offer `requires` tags resolve; the offer draw never makes a fifth
  read (test).
- [ ] The cost `onEvent:<id>` loads and fires for its first user (VG-7; carried from M1-20a-1).
- [ ] `RankAddsNoDice` and `RankKeepsBounds` pass on the first options with a rank II (carried from
  M1-20a-1).
- [ ] The Parry Empower line acts, or VG-18 rules it out and its record is removed (carried from M1-20a-1).
- [ ] `HewCeiling` passes at levels 1, 4, 5 and 10, with Hew's die step
  and the band, and measures or fails a condition's later damage and a
  linked `weaponAttack`; `TechniquePickerSize` over every set that
  `offerExcludes` allows (carried from M1-20a-2).
- [ ] Two content checks pass, each with a failing fixture: an ability that heals is paid from a pool or an
  item; `action.extra` and the `onslaught` hook go together (carried from M1-20b).
- [ ] Every row of VG 12.1 is a passing test, or is carried by name to the step that builds its record
  (carried from M1-20c).
- [ ] Hew cannot be paid for past `hewUseCap`, on the own turn or off it, and the use of Fresh Reserves pays for no Hew
  and no collision damage (VG 6.4 rule 7; tests; carried from M1-20d).
- [ ] It is ruled whether a stop's baseline carries a movement debt, before any effect that lowers a speed can
  land on a mover in the turn it is stopped, and the pin test is kept or turned over (carried from M1-20c).
- [ ] Each Empower line with a rank II acts by it from level 5 (test for each; carried from M1-20e).
- [ ] Each Empower line of an M2 verb acts, and a mark that outlasts the turn (Parry's) saves and loads (tests;
  carried from M1-20e).
- [ ] The M2 clauses of Momentum have a test each: a paid Ram sets it and a cash-in takes Ram; a cash-in takes the
  signature option from level 3; Puncture's line is never free; Sure Form's miss and a Retort Strike neither set it nor
  cash it in; a paid Press or Empower on a reaction attack made on the hero's own turn sets none; the Square Up II
  pairing takes a cash-in; `naturalHighFree`, `surge.ramFree` and Arsenal's payable line set none, and a hit that
  could take one of them or a cash-in spends only the one taken (VG 6.7, 6.4 rule 3; carried from M1-20f).
- [ ] `SubclassAddsPool`, `TurnAllowanceNoDamage`, `HewCeiling` and `TechniquePickerSize` read the level 4 to 10
  records: which buttons and which allowance damage are allowed, a pick measured with the option it changes, a
  talent that adds an option, the damage of a weapon attack that an allowance's feature links, and an option of both a
  class and its subclass, reported once. A verb other than Topple with `sharesToppleCount` is read or refused, and so is a
  subclass's own-turn feature with no pool and no ability.
  `UngrantedClassLink`, `UnlinkedClassGrant`, `ClassPools` and `AreaCapByLevel` read the abilities that a subclass's
  options link (carried from M1-21a).
- [ ] A Technique applies a condition record through the object form of `effects`, and the condition names it as its
  source (test; carried from M1-13a through M1-20f).

### M2-05 Shared spellbook

**Goal:** Slots, concentration and spell-card draws work for any caster.

**Implements:** CL 7.4; ARC 7.7; HR 7.5–7.7; AB 6.5.

**Depends on:** M2-04.

Carried from M1-17e, with the first spell attack: the non-weapon attack
preview folds the reaction window, including tier 2's Interpose (M1-17e
lead's call 3: resolution already lets tier 2 answer a non-weapon
ability's attack roll); the weapon preview folds the target's own
ability wards (lead's call 6), with a per-face count if their bonus is
not 2 (lead's call 14: `AbilityUse.Fold` throws on any other bonus).

**Done when:**
- [ ] `DrawSatisfiable`, `StarterDefaultsHaveAnswer`, `SpellTierBound`,
  `SlotlessCastBound` pass.

### M2-06 The Shade

**Goal:** The Shade is playable to level 10 (Cutthroat and Swordsworn).

**Implements:** SH 11, 14; SH-4, SH-9; NM-1, NM-2.

**Depends on:** M2-05.

**Delivers:** the `missedBy` trigger kind for Counterstroke, hooked at
W 7.5 step 6b, after step 6 / 6a in AB 7.2's order (M1-16b ruling 4;
[M1-16b rulings record](../superpowers/specs/2026-12-09-m1-16b-rulings-design.md) 1.4).

Carried from M1-19a, for this step, M2-07 and M2-08: each class's rest
tool is a self heal of at most 500 permille of Recovery, or an effect
kind on the approved defensive list (`restDefensiveKinds`, DH 21.2).
`content.DH21.MissingRestDefensiveTool` accepts only a self heal until
the first class that uses the list adds it. The 500 is built (M1-20a-2):
every rest tool but `feature.vanguard.patch_up` is held to it, so a class
brings its own heal record and cannot link Patch Up's.

Carried from M1-21a: each class lists its `level1MechanicIds` (required;
the Shade's has `opening`, CL 7.3), and
`content.CL122.SubclassCopiesBaseLean` compares them with its
subclasses' `mechanicIds`. The Opening terms `damage.extraDice.opening`
and `damage.flat.opening` join the allow-list of
`content.VG132.TurnAllowanceNoDamage` (VG 7.9). In a class without Hew,
`content.VG132.HewCeiling` does not read the picks for
`damage.extraDice`: it asks only the class's own options.

Carried from M1-21b: Clear Head (Shade design 7.6) needs a talent record alone, with the kinds `condition.end` and
`stand.free`, `modifies` the Respite feature and `ends` Poisoned and Bleeding, if Respite is a class feature with its own
linked ability that heals: that is all `HealRider` reads. Shade design 7.3 lists Respite as an option of Tricks; written
so, the talent loads and does nothing until `HealRider` reads options too.

Carried from M1-19a (final review, deferred;
[README notes](README.md#m1-19a-notes-for-owners)): the class checks have no
test for two failures on one class, a second class, a forbidden kind on
another feature, or a rest pool edited in `pools.json`.

**Done when:**
- [ ] SH 12.1 named tests pass; `OpeningCeiling`, `HideLimit`,
  `TricksPickerSize` pass.
- [ ] The Shade tests of the [M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 6.3 pass: Tumble Clear halves
  per part; Duck III never applies to damage halved by a save (**lead's
  call**).

### M2-07 The Arcanist

**Goal:** The Arcanist is playable to level 10 (Binder, Alembic).

**Implements:** ARC 12, 15; prerequisites EL-1, LM-0, DEP-A1.

**Depends on:** M2-06.

Carried from M1-19a: the rest tool's 500 permille limit and approved
defensive list, as written in [M2-06](#m2-06-the-shade).

**Done when:**
- [ ] ARC 14.2 validators and 13.1 tests pass.
- [ ] `KnownVariantInPair` property test passes.
- [ ] The Arcanist marks count the halved parts (ARC 10.3; D-22,
  [M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 1.4).

### M2-08 The Herald

**Goal:** The Herald is playable to level 10.

**Implements:** HR 12, 15; CL-1; prerequisites HR-14, HR-16 to HR-19,
HR-21, HR-22, HR-24.

**Depends on:** M2-07.

Carried from M1-19a: the rest tool's 500 permille limit and approved
defensive list, as written in [M2-06](#m2-06-the-shade).

**Done when:**
- [ ] HR 14.2 validators and HR 8.9 spell tests pass.
- [ ] `NoHealInDefaults` passes.
- [ ] Toll shows its "on any outcome" marker; Pronouncement (8d8) passes
  the per-record preview check (D-22, [M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 1.3, 1.6).

### M2-09 Starting kits for every class

**Goal:** All six class picks start with their designed kits.

**Implements:** SK 4.5, 10; SK-2, SK-11; SK 4.6; SK-9 (carried from
M1-19a).

**Depends on:** M2-08.

Carried from M1-19a: the player may rearrange the ability array at
creation (character stat model 5.1), which M1 does not offer, with the
creation warnings that need it (SK 4.6, SK-9): a kit item that is
Strained, or an AC below the pick's `kit.acFloor`. A warning never
blocks. SK 4.6 also has `Floor1ClassSpread` gain a "worst legal
rearrangement" arm, reported outside the mean.

Carried from M1-19b: `HeroCreation.Problems` already accepts any
arrangement of the class's array, so this step adds the screen and the
warnings, not a rule.

Carried from M1-19c:
- one kit per creation pick: `creationPickId` on the kit record. A class
  has one kit until then (`RulesContext.FindKitOf`, and a load refusal);
- V21 (d)'s remaining clauses: a focus's verb counts (a set of a focus
  alone has no verb today), and a `fallbackOnly` set is exempt. The
  `fallbackOnly` key is refused at load until then;
- `lootLanes` and the display fields of SK 9.1 (the named piece, the kit
  lines, the Oddment pool, the spare hint and the accents), refused at
  load until then;
- the creation warnings read `Kits.Problems` at the hero's own array. A
  warning never blocks: `Kits.Issue` judges the kit at the class's
  suggested array only;
- a `V7.NameRegistry` dep with V21 (g), the first clause that compares
  names;
- the belt rule of `KitsKind`: a kit needs one belt slot more than its
  stacks when one of them holds two doses or more. That is stricter than
  the fold requires when the stack is not in the last slot; read it again
  if a kit has two belt items.

**Done when:**
- [ ] V21 (g)–(j) pass; `KitDisplayInert` passes; every kit family has a
  `basePrice`.
- [ ] V21 (d) `KitVerbPerSet`'s focus and `fallbackOnly` clauses: a
  focus's verb counts, and a `fallbackOnly` set is exempt; the README
  V21 table row "(d) `KitVerbPerSet`, focus and `fallbackOnly`" becomes
  a check (carried from M1-19c).

---

## Phase B: Enemies and themes

### M2-10 Enemy roster and AI, full

**Goal:** All enemy roles, elites, affixes, morale and intent reading
exist.

**Implements:** ENM 7, 10.6, 11.1, 11.4, 12.4, 13.3–13.4, 14, 17.1–17.2,
21; RT-5.

**Depends on:** M2-09; decision D-21.

Carried from M1-17c: Steal's Stealth carries Clatter (AR 7.3), through
the `stealth` skill base.

Carried from M1-18a: monsters drink: `monsterPotionPermille`, and
`monsterPermille` required when `usableBy.monster` (CN 19.1 rule 13).

Carried from M1-20f (VG 6.7, "The target leaves"): a foe that flees or despawns leaves the fight alive, and Momentum
against it ends as for a dead one (`MomentumRules.TargetGone`). Today a foe leaves the state only through
`Harm.Remove`; the first other way out calls the same method.

Carried from M1-21f (ENM 16): a foe that flees, yields or is cowed pays its experience share as a dead one does. `Harm.Deal`
banks the share of a foe that dies; `Harm.Remove` does not. Each other way out calls `ExperienceBank.Bank` before the unit leaves
the state. A load refuses a banked share whose unit is still in the state, so a foe that yields and stays needs a mark of its own.

Carried from M1-22a: what `MonstersKind` refuses by name on a monster record until here: the roles skirmisher, hinderer, leader
and lurker; the rank elite (its cost too: `MonsterCost.Of` throws) and `promotable`; `traits`, `senses`, `concentrates` and
`mindless` (whose guile goes after a boss's and before the role's, ENM 13.3); an attack with the `offHand` item (a shield bash,
AR 10.5); the morale `steady`; and the behaviours automaton, raider, protector, disruptor, commander, stalker, ambusher,
opportunist and sentinel (ENM 17.3). The kind also refuses a speed outside 3 to 8, so the speed 0 of an `immobile` monster (ENM
5.1) comes here, with the traits. `morale` is on the records and gets its first reader here. The Poacher's Flushing Shot, a
limited area (ENM 17.1: M2), is this step's. The Houndmaster's hunting knife (RS 8.4, slashing) has the printed name of the
Poacher's knife attack (Hunting Knife: a dagger, piercing); this step names or retypes one.

**Done when:**
- [ ] ENM 20.2 morale and guile tests pass.
- [ ] Banned affix pairs fail content validation (fixtures).
- [ ] Volatile's death burst halves per part on a success (ENM 17.2;
  D-22, [M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 1.1).
- [ ] Momentum against a foe that flees or despawns ends when it leaves (test; VG 6.7; carried from M1-20f).
- [ ] A foe that flees, yields or is cowed pays its share once (test; ENM 16; carried from M1-21f).
- [ ] The Poacher's record has Flushing Shot (test; carried from M1-22a).

### M2-11 Themes, grammars and rosters

**Goal:** Eight themes exist with their rosters, Blueprints and room
templates.

**Implements:** RS 6.3, 8, 12; RT-1, RT-2; FL 7 (all grammars), 12.

**Depends on:** M2-10.

Carried from M1-19a: each requirement or gate field on a record this step
ships joins `ClassGatedContentCheck`, with its file in the check's
`Reads` (CL 12.2: no content is gated by class).

Carried from M1-22a: the themes and the families a monster record may
name are closed lists in `MonstersKind` (`theme.kennel_wood`; `hound`).
The theme records of this step replace the first.

**Done when:**
- [ ] V1–V5 and V7 pass; V5 `RouteEnumeration` covers every drawable
  set.
- [ ] Every theme roster is at least half non-fearless.

### M2-12 Layout, terrain and Portals, full

**Goal:** Every M2 layout feature, Portal kind and terrain rule
generates and validates for every theme.

**Implements:** FL 6.6–6.11, 12; FL-7, FL-8, FL-17 to FL-20; ROOM (M2
rows: cover, furnishings, Kegs, Rough, Plank, KP1–KP9, arena phase
sockets).

**Depends on:** M2-11.

Carried from M1-17c: slip-past routes, Planks and Squeezes read Stiff
(`Armour.IsStiff`; AR 7.3; FL-7), as Escape by Acrobatics does in M1.

**Done when:**
- [ ] V8 full passes, including `LayoutDistinct`, `NoSealedPocket`,
  `HairlineCue`, `SecretNeverCritical`.
- [ ] V9 full passes.
- [ ] Keg `reflexHalf` uses the shared halving routine: 4/6/8 → 2/3/4 on
  a success (ROOM 11.1; D-22, [M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 1.2).

### M2-13 Condition terrain and hazards

**Goal:** Hazards and condition terrain generate on floors 2–5 within
their budgets.

**Implements:** CO 10.2–11.5; HZ 1–12 (M2 rows); ROOM TR-10, TR-11,
TR-13, TR-25, TR-26, TR-30; HZ-1, HZ-28; SV-31.

**Depends on:** M2-12; the HZ hazards draw formula published.

Carried from M1-17c: Stiff's named fallback, disadvantage on Reflex saves
against hazards (AR 7.3), if the "Acrobatics checks per floor" report
misses its target.

Carried from M1-20a-1: `contactRatePermille` in `classes/tuning.json`,
with the contact term of `HewCeiling` (room terrain design 6.10, TR-30).
It is refused as an unknown field until here. The per-unit clause of
`HewCeiling` reads the collision band only (VG 6.4 rule 8).

Carried from M1-21f: a Void fall pays as a kill (ENM 16, HZ-10): it
calls `ExperienceBank.Bank`.

**Done when:**
- [ ] V10 `RoomHazards` rows pass (`HazardPointsWithinBudget`,
  `OneClockPerRoom`, `F1NoHazards`, …).
- [ ] `onEnter` fires once per entry; `TrapLethalityBound` passes.
- [ ] Floor-1 golden digests are unchanged (the `hzTagMax` reservation
  held).
- [ ] Gated items (Void and Dream packages) are recorded with their gate
  state.
- [ ] A hazard Strike halves per part in combat (HZ 6.3; D-22,
  [M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 1.1); its Dare room form is M3.
- [ ] `HewCeiling` counts the contact term (TR-30; carried from M1-20a-1).

### M2-14 Traps and locks, full

**Goal:** Trap detection, the full lock set, keys and the Wax Key work.

**Implements:** TL (M2 rows), TP1–TP12, 6.20; TL-8.

**Depends on:** M2-13.

**Delivers** (D-06; [open decisions rulings record](../superpowers/specs/2026-12-09-open-decisions-rulings-design.md) 1.5)
**(agreed 2026-12-09, open decisions ruling 5)**:
- The tin-can lesson trap and the Wire Loop.
- Keys, Keyed locks and key pickup.
- Keybearers and EP's guarantee.
- Padlocked containers (the pen box).
- Hazards in `Drops.Square`.

Carried from M1-19a: each requirement or gate field on a record this step
ships joins `ClassGatedContentCheck`, with its file in the check's
`Reads` (CL 12.2: no content is gated by class).

**Done when:**
- [ ] V11 full passes; `trapDigest` recorded.
- [ ] The Barb halves per part, with its condition on a failure only
  (TL 6.11). A trap's damage dice, and a Botch's, come from the combat
  stream in combat and from `h:roll` out of combat once the D-23 wave
  has lit it (TL 6.22, 6.23; [M1-11 rulings record](../superpowers/specs/2026-11-28-m1-11-rulings-design.md) 1.1, 2.2).

### M2-15 Curiosities

**Goal:** Curiosities draw, place and resolve on every floor.

**Implements:** EV 4, 9, 10; EV-19, EV-20, EV-21.

**Depends on:** M2-14.

**Done when:**
- [ ] V16 full passes (`FixedDrawCount`, `SlotLegal`, `F1HostAlways`,
  `CrashBetweenWrites`, …).

### M2-16 Bosses and arenas

**Goal:** All 15 bosses fight in their arenas with Renditions.

**Implements:** BR 4, 5, 10; BR-1 to BR-40; LE-3.

**Depends on:** M2-15.

Carried from M1-18b: the Sanctum's rest ban (AB 15.1) goes in
`Rests.Check` right after `InCombat`, where a comment marks the place.

Carried from M1-18c: while `sanctumEngaged` is set and the boss lives, a
combat end in the Sanctum does not reset `fight` pools (BR 4.2.5). A
party can still leave, rest elsewhere on the floor, change armour there
and come back, so a second Ringed armour could be a fresh stop against
the same boss: there, per item no longer equals per (unit, property).
Decide whether that is accepted.

**Done when:**
- [ ] V17 full passes; `BossCourtBreakable`, `RenditionParity` pass.
- [ ] `boss9` vector test passes.

### M2-17 Encounter placement, full

**Goal:** Encounters place across all themes, floors and party sizes.

**Implements:** EP 6.6–6.12, 12; EP-9, EP-29, EP-31.

**Depends on:** M2-16.

**Delivers** (D-07; [open decisions rulings record](../superpowers/specs/2026-12-09-open-decisions-rulings-design.md) 1.7)
**(agreed 2026-12-09, open decisions ruling 7)**:
- Scavengers as the F1 patrol.
- Busy, Revel, the Heap and activities.
- `StealthOpenable` in force.
- A `genVersion` bump, and the M1-39 goldens re-recorded.

Carried from M1-19a: each requirement or gate field on a record this step
ships joins `ClassGatedContentCheck`, with its file in the check's
`Reads` (CL 12.2: no content is gated by class).

Carried from M1-22a: `allowedAwareness` on the monster records (EP-9),
which `MonstersKind` refuses by name until here.

**Done when:**
- [ ] V12 full passes; `V12FloorFallback` < 1% over the release set.
- [ ] Every theme × floor × party size × band × tier fills every slot.

### M2-18 Loot, full

**Goal:** The loot economy runs across five floors with every channel.

**Implements:** LE 6, 8.2, 8.3; IR 4.2–4.12; LP 4.2–4.6, 4.10, 5;
LE-3 to LE-20; IR-2 to IR-16, IR-23; LP-8 to LP-28.

**Depends on:** M2-17; the LP HE/Due binding proof (no fallback).

Carried from M1-18c: the sundries of DH-40, in the draw order of DH 12.5
(DH 12.4; CN 10, 18.1):
- `sundriesPerFloor`, `healingSundryMin` and `healingSundryMax` on every
  floor. M1-33 already places floor 1's guaranteed potion.
- The off-path lean for random potions, `healingOffPathPermille` 600.
- From floor 2, `offensiveSundryMin` 1 and `offensiveSundryMax` 2.
- Found supply on floors 2-5, with `supplyMainPathMin` 1 (HE-4). M1-33
  does floor 1.

Carried from M1-19a: each requirement or gate field on a record this step
ships joins `ClassGatedContentCheck`, with its file in the check's
`Reads` (CL 12.2: no content is gated by class).

**Done when:**
- [ ] V13, V14, V15 full pass.
- [ ] `LootBindUnplaceable` on HE/Due = 0; `OfferUsableRate` = 100%.
- [ ] The boss reward card goes live (LE-3, LE-4, IR-8, IR-14): the
  `bossCard` stream row moves to the live wave and draws its 9 × 4;
  `bossCardFallback` registered; F1 Floor VP 12 (D-08).
- [ ] V19t block independence: enabling the `bossCard` block moves no
  other block's draw positions; the F1 golden re-bake is labelled
  expected.

---

## Phase C: The run

### M2-19 Five-floor run

**Goal:** A run draws five floors and moves between them.

**Implements:** RS 6.3–6.4, 9.2, 9.4 (floors 2–5 and the same-tick
order; the floor-1 Top-up shipped in M1, D-03), 9.5; RT-3, RT-7, RT-8,
RT-10, RT-12; SV 4.8 (camp-exit commit); LE-14 (WO5 form); DS14.

**Depends on:** M2-18.

Carried from M1-21f: a share is at most `ExperienceRules.Boss`, 200, and
a state with more is refused. A trimmed floor 4 pays the boss 300, and
a trimmed floor 5 the lair 240 (ENM 16, RT-7): this step raises the
bound.

**Done when:**
- [ ] V6 full passes.
- [ ] Floor N+1 is generated at Travel on and committed by the M1 GS17
  floor-commit routine, unchanged, at WO5 (test; V13 (m) WO5 clause).
- [ ] `route.floorCount` = 5; floor `route.floorCount` has no Downstair
  (validator); Descend on floors 1–4 goes through WO4 to camp, reusing
  the M1 warning and Scrap pipeline (D-08).
- [ ] `AntechamberCatchUpRate` reported per class; the RS 9.4 F1 guard
  and `Floor1ClassSpread` reruns at level 3 per class.

### M2-20 Camp and simple hub

**Goal:** Camps between floors and the simple Stairtop screen work.

**Implements:** CH 4.1–4.8, 4.14–4.16, 7, 10; CH-2, CH-7, CH-13, CH-15,
CH-16, CH-18, CH-19; ITEMS 10.3–10.6.

**Depends on:** M2-19.

Carried from M1-18a: selling and bartering destroy items (ITEMS 18.1).

Carried from M1-18b: a camp gives 1 supply (AB 15.3) through
`Supply.Gain`, with its own `SupplySource` member.

Carried from M1-18c:
- HE-5: the camp top-up of 1 potion, and its `unsellable` camp-issue
  record (DH 13.2; CN 16.1).
- `pegMarginPermille` and the price check P1 (CN 9.3, 18.1), with the
  first vendor prices.
- A camp opens the same armour window as a rest (ITEMS 7.1): set
  `GameState.Rested`, or give the camp its own mark.

Carried from M1-19b: the camp re-pick of a stance, as an event on
`UnitClass.Stances` (Vanguard design 7.5; 13.1 `stanceRepickUsedCampId`).

Carried from M1-20b: a camp refills `pool.surge` and every other `camp`
pool through `Pools.Refill` with `RefillTag.Camp`, which refills the
`rest` pools too. Until then a run has one Onslaught.

Carried from M1-21f: the camp catch-up (ENM 16; companions design 7.11
step 2) raises the experience to at least the next floor's entry level,
before the camp restore. `LevelUps.Request` then asks about each level,
as after the Forecourt Top-up, which is a rule of its own with its own
flag.

**Done when:**
- [ ] V20 M2 rows pass (`CampProbeResistance`, `LoreInert`, …).
- [ ] V19t `SpeculationEquivalence` passes.
- [ ] `DeathPathSeconds` ≤ 20 s (measured by hand, three runs).
- [ ] A camp gives back Onslaught (test; carried from M1-20b).

### M2-21 Companions

**Goal:** Companions are recruited at camp and fight beside the hero.

**Implements:** CMP 7.1–7.11, 8.1–8.6; CL 7.8; AB 11; ITEMS 6, 8.2–8.3;
CMP-1 to CMP-11.

**Depends on:** M2-20.

Carried from M1-19c: companion kits. The kit record's `ownerKind`
`companion`, with `companionKitId`, is refused at load until then. This
step adds `recruitKitPotions` (1), the companion halves of V21 (b)
(1 potion) and (c) (no `coinStart`), and the issue on hire, with
`boundToUnitId` set (SK 4.1, CMP-21).

Carried from M1-20e: `EmpowerRules.Applied` does nothing when the user is
gone. No M1 content can meet that, since the hero's death ends the run;
the first companion that holds Empower can, and the guard is owed a test
here.

Carried from M1-20f: a companion has no Momentum (companions design 8.3,
`heroOnlyFeatureIds`). `RulesContext.HasFeatureKind` asks a unit's class
and level alone, so a companion with the Vanguard's class would have it:
this step makes the reader leave out a hero-only feature.

Carried from M1-21f: `LevelUps.Request` asks for the hero alone, and a
load refuses a `LevelUp` decision of another unit. Companions level with
the hero, hero first (AB 6.9; CMP-16, CMP-17): this step widens both.

**Done when:**
- [ ] CMP 11.2 validators and 11.5 tests pass.
- [ ] `NoFloor1Companion`, `SoloBudgetMonotone` pass.
- [ ] V21 (b) `KitHealing`'s recruit clause (1 potion) and (c)
  `KitCoin`'s companion clause (no `coinStart`); the README V21 table
  rows "(b) `KitHealing`, recruit" and "(c) `KitCoin`, companion" become
  checks (carried from M1-19c).
- [ ] A Vanguard companion that pays for Press or Empower gets no
  Momentum (test; carried from M1-20f).

### M2-22 Exploration, full

**Goal:** Trace, patrols, travel, the full map and the rest of the XI
M2 set work.

**Implements:** XI 10 (M2 rows); XI-4, XI-6, XI-7, XI-9, XI-18, XI-21.

**Depends on:** M2-21.

**Delivers:** Study an enemy (Lore) reveals traits and resistances for
the preview (AB 8.3; M1-16b ruling 6; **lead's call** on the step,
[M1-16b rulings record](../superpowers/specs/2026-12-09-m1-16b-rulings-design.md) 8 item 18).

Carried from M1-18b: the patrol warning before a short rest (AB 15.1, DH
17.11) reads `PatrolForecast` (XI-6) and shows beside `Rests.Preview`. It
never simulates the rest's ticks, which would reveal unknown patrols.

**Done when:**
- [ ] V18 complete passes; `TravelNeverEntersKnownHazard` passes.

### M2-23 Saves, profile and run codes

**Goal:** Runs suspend and resume mid-floor, the profile file exists,
and runs can be shared by code.

**Implements:** SV 4.7–4.10.1; MAIN 6.6; SV-14, SV-15, SV-16, SV-17;
XI-28; CC-11.

**Depends on:** M2-22.

Carried from M1-20d (final review, CLV-1 and CLV-2): a save edited by hand at the question of a Cleave's own hit loads,
because the load holds no rules. With its Technique pool emptied, taking the charge throws; with its Cleave mark gone or
its second target out of reach, either answer throws (`InvalidOperationException` from `Resolution.ContinueOnHit`), and
no typed error names the file. With another foe in reach as the second target, the Cleave's hit moves to that foe. No
honest play reaches either. This step decides whether such a file is refused with a typed error or left as it is.

Carried from M1-20e: a load accepts an Empower mark of the current turn on the unit that holds the turn, whether or
not a paid Empower wrote it: it holds no rules, and no event is kept. On a vacated turn it accepts a live mark on any
unit, and it accepts two units' marks of one turn and a stale mark before round 1; none of these is read by a rule. An
edited frame that names Empower as its candidate where no line fires pays a Technique for nothing, as one that names
Hew or Press does. This step decides on such files with those above.

Carried from M1-20f: a load holds no rules, so it accepts a Momentum that no play wrote, on a unit whose class does not
give it or that is incapacitated, and a rule then reads it. It refuses one outside a fight, on a foe, on a unit without a
class, on oneself, on a unit that is gone, or with turn ends left that the order of turns cannot give. An edited question
that offers a free take of an ability Momentum does not take loads if the user holds Momentum on the unit it hit, and
the free take then throws (`InvalidOperationException` from `Resolution.ContinueOnHit`). This step decides on such files
with those above.

Carried from M1-21b: a load accepts talents and a subclass that the class's ladder does not offer, or more talents than it
gives. The first question about the unit's picks then throws (`InvalidOperationException` from `Classes.Picks`, naming the
unit and the pick, or the two counts). This step decides on such files with those above.

Carried from M1-21c: a load checks a saved question about a talent (`OnHitTalent`) by its shape, so it accepts options that
the hit does not have and a talent that does not change the charge. The answer then throws (`InvalidOperationException` from
`Resolution.ContinueOnTalent`). A payer changed from Momentum to Paid loads and gives Momentum. A first question rewritten as
this one loads too: its Press lands unpaid and gives Momentum. This step decides on such files with those above.

Carried from M1-21d: the same holds for a question about Drive Through. The answer throws if the allowance is spent, the target
is out of the Shove's reach, or the options are others (`DriveThroughTests.A_forged_question_throws_at_the_answer`).

Carried from M1-21e: a load asks only that the user of a first question with option 3 has a class. Taking it throws where the
feature is not held, its use is spent or the charge is not Empower (`PractisedHandTests.A_forged_question_throws_at_the_answer`).
Where the line would do nothing it does not throw: the use is spent for nothing, as a Technique is (M1-20e).
At a talent's question the payer `PractisedHand` throws if the charge is no Empower
(`PractisedHandTests.A_forged_charge_throws_at_the_second_question`). That the feature is held and its use spent is trusted there; it
decides only whether Momentum is given. This step decides on such files with those above.

**Done when:**
- [ ] `SlotEquivalence`, kill-fuzz, `LoadPathKillFuzz`,
  `ProbeResistance` pass.
- [ ] `SaveMigrationGoldens` pass; `ShareCodeErrorDetect` passes.
- [ ] `SeededRunWritesSeenOnly` passes.
- [ ] WO1 and WO6 reach their full forms (`pendingProfile`, slot
  journal result record, `runHistory`, profile write); the
  `RunEnded{cause: unravelled}` path is live with `RunUnravelled` before
  it (SV-10); Grave Goods wording on the run record (LE-15).

### M2-24 Simulator and CI, full

**Goal:** The full simulator and CI tiers exist, and the run-level
reports the earlier steps deferred are produced.

**Implements:** SV 5.8, 6 (all), SV-21 to SV-27; CA 9, 10 (shadow
records); CL 12.3; ENM 14; XI 10.

**Depends on:** M2-23.

Carried from M1-20a-2: a report of the share of non-verb pushes that
collide, per subclass and theme, against `collisionRatePermille` (400)
in `classes/tuning.json` (VG 10.1, 13.3). `content.VG132.HewCeiling`
fails Press above 673.

**Done when:**
- [ ] Nightly, weekly and per-OS jobs green on three OSs and two
  architectures; minimum-spec runner live.
- [ ] Report registry complete: no gate missing threshold, instrument,
  N or sidedness.
- [ ] M2 goldens by set cover; release set `RS-M2.v1` frozen.
- [ ] Deferred reports produced: offer Jaccard distance over 100 runs
  (CL 12.3, target ≥ 0.5); Pack fights ended by morale before round 2
  (target < 10%); "saves rolled per round"; `MarksPerScreen` (target
  ≤ 12); the observed collision rate (carried from M1-20a-2); TL 11.4
  reports. Misses go to the M2-G4 balance pass.

### M2-25 Party flee

**Goal:** The party can flee a fight.

**Implements:** MAIN 4.3 (combat ends when no hostile is aware); ITEMS
7.1 (flee clause), 9 (flee pile), 18.1 (`claimed` → `pile`), 19.2 (flee
test); ENM 15.6 "Party flees"; DH 11.4 (the body after a flee); open
questions ruling 13 (D-25), [record](../superpowers/specs/2026-12-09-open-questions-rulings-design.md)
1.12. A new step (**lead's call**): the M1 slice is win or die.

**Depends on:** M2-22.

Carried from M1-21f: a fight that the party leaves pays the shares
already banked (ENM 16). `Engine.Settle` pays them once `Combat` is
null; test it.

**Done when:**
- [ ] ITEMS 19.2's "flee sends claimed items to the pile" passes.

---

## Phase D: Balance gates (SV 7 internal sequence)

### M2-G1 Planning gate

**Done when:** every SV 7 M2 step-1 item is done (graded cuts review,
EP clock re-measure plan, `Skill.Novice/Basic/Expert` adopted or novice
scripts delivered, zero-gate partners from IR/HZ/LP, human-session
calendar, measurements re-taken and budgets frozen).

### M2-G2 Companion cap decision

**Done when:** `TimeModelError` ≤ 10% or human attribution;
`FloorTimeByPartySize` ≤ 20 min; blind party-3/4 arm read; cap set to 3,
or cap 2 adopted; every REL gate re-read at the shipped cap.

### M2-G3 Floor-1 balance freeze

**Done when:** SHIP F1 `BossDeathShare` per Rendition, the Wake,
`EventDeathShareDelta`; REL `Floor1ClassSpread` ≤ 10 in every split;
ESC Arcanist novice row; CAL `F1DeathShare` reported.

### M2-G4 Full balance pass

**Done when:** every remaining REL, HOLD, SW, SHIP and BIND row is read
in precedence order (SV 6.9) and has a recorded verdict, including
Vanguard parity ≤ 110% at the worst legal build (VG-12's parity
measure), and W 6.4's parity targets read (open questions ruling 5;
**lead's call**).

### M2-END Sign-off and playtest

**Done when:**
- [ ] Every SV 7 "M2" checklist row is ticked (streams, seeds, saves,
  launcher, ladder, validators, goldens, gates, XI re-runs, CI, reports
  at both caps).
- [ ] The M2 playtest, with at least one player who did not build the
  game, answers "does a 1–2 hour run hold together?"; notes filed in
  `docs/`.
