# Effects vocabulary

How rule exceptions are written as data (MAIN 6.4, M1-07). Every exception in the game, from a condition to a
weapon verb or a trait, is an **effect**: a set of **modifiers**, which change a number, a roll's mode or a flag,
and **triggers**, which react to a rule event. The engine folds modifiers and fires triggers the same way, whatever
the source. New content should need new data, and only rarely new code; what data cannot say is a C# **hook**
named from data by id (MAIN 6.5).

This document is the contract between content and the rules engine. It names every key the loader accepts, how
each source stacks, the order triggers fire in, and what is reserved for later steps.

Spec references: MAIN (main design), SM (stat model), CO (conditions), AB (abilities), W (weapons), AR (armour),
DH (damage and HP), CN (consumables), ITEMS (items).

## 1. Where effects live

Effect definitions are in `content/effects/effects.json`:

```json
{"effects": [
  {"id": "trait.fleet", "kind": "trait", "modifiers": [{"target": "speed", "add": 1}]}
]}
```

A definition is a template. A unit gains an **instance** of it (a holder, a source and a creation number) when
something applies it; the instances are part of the run state, the definitions are content. Nothing derived is
stored: every number is folded on demand from the base and the active instances (SM 6, 9), so the display can ask
"what would this change?" of a hypothetical state.

The loader is strict, like every content file (`content/README.md`): no unknown keys, no repeated keys, integers
only, ASCII rules strings, and every error names the file and the JSON path, such as
`effects/effects.json` at `$.effects[0].modifiers[1]`.

## 2. The definition schema

| Key | Required | Value |
|---|---|---|
| `id` | yes | A content id, `[a-z0-9_.:-]`, unique in the file. |
| `kind` | yes | The source kind (section 4): `condition`, `trait`, `gear`, `item`, `ability` or `environment`. |
| `modifiers` | no | A list of modifiers (section 3), in order. Absent means none. |
| `triggers` | no | A list of triggers (section 6), in order. Absent means none. |

## 3. Modifiers

A modifier is `{"target": ..., <one operation>}`. The target names a derived number (section 5), a roll target or
a flag target. It has **exactly one** operation key; none or two is a load error at the modifier's path.

| Operation | Example | Meaning |
|---|---|---|
| `add` | `{"target": "speed", "add": 2}` | Adds a signed integer to the number. `-2` is a penalty. |
| `halve` | `{"target": "speed", "halve": true}` | Halves the number after the flat changes, rounding down. At most one halving applies, however many there are. The value is always `true`. Only a `Speed`-rule number (section 5.1) takes it. |
| `zero` | `{"target": "speed", "zero": true}` | Sets the number to 0, overriding every other modifier. The value is always `true`. Only a `Speed`-rule number takes it. |
| `rollMode` | `{"target": "attacksAgainst", "rollMode": "advantage"}` | Gives a roll `advantage` or `disadvantage`, folded by D-15 (section 5.4). `normal` is not written: it is only ever a fold result. |
| `flag` | `{"target": "unit", "flag": "hidden"}` | Sets the named boolean flag on the holder while the effect is active. The target is always `unit`. |

A disadvantage on the holder's own attacks:

```json
{"target": "attackRoll", "rollMode": "disadvantage"}
```

The roll targets in M1-07 are `attackRoll` (attack rolls the holder makes) and `attacksAgainst` (attack rolls made
against the holder).

Targets are checked against the code registries when the rules context is built (MAIN 6.5), so a misspelt target
fails at startup with the file and field named, never in play:

- `add`, `halve` and `zero` must name a derived number (`DerivedNumbers.Core`). `halve` or `zero` on a number whose
  rule is not `Speed` is a load error at `$.effects[i].modifiers[j].halve` (or `.zero`).
- `rollMode` must name a roll target (`RollTargets.Core`).
- `when` (M1-13a plan call 3) gates a condition record's `rollMode` modifier: `adjacent`, `notAdjacent`,
  `targetIsNotSource` or `sourceInSight`, read per instance against the holder, the roll's other party and the
  instance's source. `adjacent` is Chebyshev distance 1 between the holder and the other party; `notAdjacent` is
  Chebyshev distance 2 or more. It is refused on any other operation, and on every modifier of a plain effect, at
  `$.effects[i].modifiers[j].when`.
- `flag` must have the target `unit` (`Flags.Targets`), and its flag must name a registered flag (`Flags.Core` in
  `src/Core/Effects/Registries.cs`), or it fails at `.target` or `.flag`. A flag name is registered by the step that
  reads it (section 9); a `flag` modifier naming any other name fails at load. The registered names are in
  section 3.1.

### 3.1 Flag names

| Names | Read by | Meaning |
|---|---|---|
| `resistant.<type>`, `weak.<type>`, `immune.<type>`, for each of the ten damage types `slashing`, `piercing`, `bludgeoning`, `fire`, `cold`, `lightning`, `acid`, `psychic`, `radiant`, `necrotic` (30 names; `DamageIds` in `src/Core/Damage/DamageTypes.cs`) | M1-09 `Ladder.StepFor` | The holder's ladder step for that type (SM 8.3). |
| `incapacitated` (`Flags.ConditionFlagNames`) | M1-13a: the CO 9.2 step-9 gain check (plan call 6); a record that implies one must deny the action and the bonus | Incapacitated (CO 18). Becoming Incapacitated ends the holder's Hidden, its Dodging and the grapples it holds, in seq order, reason `Ended`. |
| `noReaction` | M1-13a `Reactions.Legal`; M1-14b `Queries.Provokers` and the provoke stage, through it | No reactions, opportunity attacks included: a holder with `noReaction` provokes nothing and spends nothing. |
| `noOwnMovement` | M1-13a `Engine.CheckMove` | Own movement refused with `MovementDenied`, in and out of combat; forced movement still moves it. |
| `crawling` | M1-13b `Turns.StepCost` | Each own step costs 2 movement instead of 1, so a crawl with 1 left is refused (`NoMovementLeft`). Prone sets it; it replaces the old "halve speed" reading of Prone (CO 6.7). Out of combat nothing is spent. Crawl, Rough and drag costs never multiply, so a step never costs more than 2. |
| `autoFail.reflex`, `autoFail.fortitude`, `autoFail.will` | M1-13a ability saves, repeat saves and the preview | The save fails with no draw: `SaveAutoFailed` replaces `SaveRolled`, and the preview's save chance is 0. |

The ladder step for a type (M1-09 plan call 6): `immune` set gives Immune, which **wins over a weakness**; else
`resistant` and `weak` both set cancel to Normal; else `resistant` gives Resistant; else `weak` gives Weak; else
Normal. Flags are booleans, so two sources of the same resistance count once (SM 8.3). A part then deals: Weak raw +
half, Resistant half (both rounding down), Normal raw, Immune 0, where raw is the part's dice plus its flat amount; a
part that is not immune deals at least 1 (M1-09 plan call 7, owner ruling 1).

A trait's damage profile is a `trait`-kind effect carrying these flags (SM 9: "A trait is a named bundle of
effects"), such as a skeletal trait resistant to piercing and weak to bludgeoning:

```json
{"id": "trait.skeletal", "kind": "trait", "modifiers": [
  {"target": "unit", "flag": "resistant.piercing"}, {"target": "unit", "flag": "weak.bludgeoning"}]}
```

### 3.2 Condition and ability terms (M1-13a)

These belong to condition records (`conditions/conditions.json`, `ConditionsKind`) and ability records
(`abilities/abilities.json`, `AbilitiesKind`), not to plain effects.

| Term | Example | Meaning |
|---|---|---|
| Record flag `fearMovement` | `"flags": {"fearMovement": true}` | Frightened's movement rule (plan call 5): an own step that lowers the Chebyshev distance to the instance's source, while the holder can see it, is refused with `MovingTowardFear`. It also carries O4 (M1-14b plan call 4; D-24): while the holder can see the instance's source, its own movement provokes no opportunity attack from anyone (`Conditions.FearExempt`). The flag carries all of Frightened's source rules. A suppressed instance, or a gone or environment source, is skipped. |
| Reaction trigger `leaveZone` | `"reaction": {"trigger": "leaveZone", "bonus": 0, "policy": {"kind": "always"}}` | The opportunity attack (M1-14b plan call 1; W 8, VG:840-852): fires when a hostile leaves the holder's threatened zone (reach 1 in M1-14b) by its own `MoveCommand` step, before the step, with the mover still on its old square. The record needs an attack `resolve` and damage, `bonus` 0, no `effects`, no forced movement and no `target`. `ifItChangesOutcome` is refused at load and as a setting (`PolicyNeedsRoll`), since an opportunity attack has no roll to judge before it is made. Forced movement never provokes. No M1 content record carries it yet (owner answer Q2, 2026-12-05). |
| Modifier `when` | `{"target": "attacksAgainst", "rollMode": "advantage", "when": "adjacent"}` | A gate on a condition record's `rollMode` modifier (plan call 3): `adjacent` (Chebyshev 1 between the holder and the roll's other party), `notAdjacent` (Chebyshev 2 or more), `targetIsNotSource` (the other party is not the instance's source) or `sourceInSight` (the holder can see the source; a gone source fails it). Read per instance. With no other party (saves, skill checks) the first three do not apply. Refused on other operations, on plain effects and on any record named by an `implies` list. |
| Ability `effects` object form | `{"condition": "cond.bleeding", "value": 4, "duration": [{"turns": 2}], "worsen": 1}` | An entry is an id string or this object (plan call 8), with at least one override. `value` and `duration` replace the record's own and are checked against the band of the side they target; `worsen` (at least 1) is the CO 6.4 raise, refused on an ability that is not limited. An ability whose effects apply both Grappled and Prone must be limited (CO 18.4). |
| Untyped tick | `"tick": {"untyped": true}` | A tick with no damage type (plan call 2; Bleeding): it ignores the ladder (step Normal) and the layers; the out-of-combat 1-HP floor still applies. Never written with `damageType`. |
| `onApply.linked` | `{"kind": "onApply", "apply": "cond.grappling", "to": "source", "linked": true}` | The child ends with its parent, which must be `noRefresh` (plan call 4; Grappled and Grappling). |
| End reason `Cured` | `"reasons": ["cured"]` | A cure ended the instance (`Cures.Apply`; `Healing.Gain` applies the `heal` cure when Healed > 0, and `Healing.RaiseLevel` when a level gives HP, M1-21f). |
| End reason `Separated` | `"reasons": ["separated"]` | The holder and its source are more than 1 square apart (Grappled, CO 18). |

The tick batch (plan call 10): a unit's harmful ticks resolve as one `Harm.Deal`, one part per tick in seq order,
capped at max(a quarter of max HP, the largest single tick) with the later ticks reduced first. The batch is one
damage event, one `DamageDealt`; that is M1's "one concentration event". Ticks never pay riders.

## 4. Source kinds and stacking

The effect's `kind` sets how its modifiers stack on a number.

| Kind | Used for | Stacking on a number |
|---|---|---|
| `condition` | Prone, Frightened, Bleeding ... (CO) | **Same-number rule** (CO 6.7): only the best bonus and the worst penalty apply; a bonus and a penalty both apply. |
| `trait` | Species, class and feat traits | Stacks: every modifier sums (SM 9). |
| `gear` | Worn or wielded weapons, armour, shields | Stacks. |
| `item` | Used or carried items, such as a potion's lasting effect | Stacks. |
| `ability` | The lasting effect of an ability | Stacks. |
| `environment` | Terrain and rooms; there is no source unit | Stacks. |

The two groups then **add**: the folded condition total plus the summed total of everything else. So gear and
traits stack with conditions, as CO 6.7 says ("Gear and traits still stack as the stat model says").

Worked examples, all on `speed`:

| Active modifiers | Change |
|---|---|
| condition +2, condition +2 | +2 (best bonus only) |
| gear +2, gear +2 | +4 (sums) |
| condition +2, condition -3 | -1 (best bonus +2, worst penalty -3) |
| gear +2, condition +2, condition -1 | +3 (gear +2, plus conditions +2 - 1) |

## 5. Derived numbers

A derived number is a row in a code table (`DerivedNumbers.Core` in `src/Core/Effects/Registries.cs`): an id, a
**number rule**, a **base** per unit, for an `AbilityScore` number only a cap, and for a `Stack` number only a floor.
All arithmetic is integer, rounding down (SM 3).

The base is a pure function of the unit (`NumberBase` in `Registries.cs`), not one constant: nothing derived is
stored (SM 9), and most SM 6 numbers start from other numbers. A base reads what the unit stores and may read the
same unit's other derived numbers, already folded with their effects (max HP reads Constitution; a save reads two
abilities). A number whose base is the same for every unit, such as `attack`, uses a constant (`speed` has read worn
armour since M1-17c). A base that reads itself, directly or through other bases, throws with the path
(`a -> b -> a`); it is a defect in the table, caught by tests.

Only an `AbilityScore` number may have a cap: the ability +5 is the only cap the designs give (SM 5.1, 5.5). The
registry rejects a cap on a `Stack` or `Speed` number at startup. The cap binds the base plus the bonus, and the
penalty applies after it (SM 5.1: "The hard cap is +5 after all bonuses"; "A bonus and a penalty both apply"). With
base 5, a +2 bonus and a -2 penalty, the result is min(5 + 2, 5) - 2 = 3: the bonus at the cap is wasted, and the
penalty shows.

A number may have a **floor** (M1-09 plan call 5): it binds after the rule's whole result, cap included, so the value
is max(result, floor). Recovery has floor 1 (DH 8: "minimum 1"): base 2 with a -5 gear penalty reads 1, not -3. The
registry rejects a floor on an `AbilityScore` number (SM 12 leaves open how far an effect can push an ability) and on
a `Speed` number (speed 0 overrides everything, CO 6.7) at startup, naming the number.

### 5.1 Number rules

| Rule | Fold |
|---|---|
| `Stack` | The source-kind regime of section 4, added to the base. Most numbers (SM 9: "Other derived numbers stack normally unless a rule above says otherwise"). |
| `AbilityScore` | Overrides the kind regime for this number: **across all sources**, the base plus the highest bonus, capped, plus the worst penalty: min(base + bonus, cap) + penalty (SM 5.1). A trait +2 and a gear +1 give +2; penalties -1 and -2 give -2. With base 4, a +3 bonus and cap 5, the result is 5, not 7; add a -1 penalty and it is 4. No floor: SM 12 leaves open how far an effect can push an ability below -1. |
| `Speed` | The `Stack` fold for the flat changes, then the speed fold below. |

### 5.2 The speed fold (CO 6.7)

1. Flat changes first: the base plus the `add` modifiers, folded per section 4.
2. Then at most one halving: if any `halve` is active, halve once, rounding down (7 becomes 3). Two halvings
   still halve once.
3. Speed 0 overrides everything: if any `zero` is active, the result is 0, whatever else applies, including an
   `add` applied later.

### 5.3 The rows

`DerivedNumbers.Core` is `speed` plus `StatNumbers.Rows` (`src/Core/Stats/StatNumbers.cs`). Every read of another
number goes through `NumberBaseArgs.Number`, so effects on an ability flow into the saves, skills and passives that
read it. M1-09 adds `maxHp` and `recovery` (`HitPoints.Max` and `HitPoints.Recovery` read them), so effects on
Constitution move both. The HP numbers themselves (11, 4, 2 and the tiers) are `DeathNumbers` and `HpTier` in
`src/Core/Stats/HitPoints.cs` (M1-09 owner ruling 2).

| Id | Rule | Base | Cap | Floor | Source |
|---|---|---|---|---|---|
| `speed` | `Speed` | 6 − Weighty − Strained (M1-17c, `Armour.LoadOf`) | none | none | SM 6 |
| `strength`, `dexterity`, `constitution`, `intelligence`, `wisdom`, `presence` | `AbilityScore` | the unit's stored ability | 5 | none | SM 5.1 |
| `proficiency` | `Stack` | by level: 0-4 gives 2, 5-8 gives 3, 9-12 gives 4 | none | none | SM 6 |
| `fortitude`, `reflex`, `will` | `Stack` | the better of the two folded abilities (Str/Con, Dex/Int, Wis/Presence), plus `proficiency` if it is the unit's trained save | none | none | SM 6 |
| `abilityDifficulty` | `Stack` | 8 + `proficiency` + the folded main ability | none | none | SM 6 |
| `athletics`, `acrobatics`, `stealth`, `mechanics`, `perception`, `intimidation`, `leadership`, `medicine`, `lore` | `Stack` | the folded skill ability (SM 7.1), plus `proficiency` if trained; `stealth` less Clatter (M1-17c, `Armour.ClatterOf`) | none | none | SM 6, 7.1 |
| `passivePerception`, `passiveStealth` | `Stack` | 10 + the folded skill number, so effects on the skill count | none | none | SM 6 |
| `armourClass` | `Stack` | worn or natural armour by the wearer's band (else `unarmouredBase`) + Dexterity by mode + the active-set shield when trained (M1-17b, `Armour.PartsOf`) | none | none | SM 6 |
| `initiative` | `Stack` | folded Intelligence | none | none | SM 6 |
| `attack` | `Stack` | 0: flat bonuses to every attack the unit makes; the contest adds the attack's ability and proficiency | none | none | SM 6 |
| `medicineRestBonus` | `Stack` | folded Wisdom + `proficiency` if trained in Medicine, else 0 | none | none | DH 8 |
| `maxHp` | `Stack` | with an HP tier, 11 + level × max(1, tier + folded Constitution), so the per-level minimum reads Constitution after its effects; with `Table`, the unit's table HP (no bonus, no level, no Constitution) | none | 1 | DH 7.1 |
| `recovery` | `Stack` | 4 + 2 × level + folded Constitution, for every unit; it reads no HP tier | none | 1 | DH 8 |
| `packSlots` | `Stack` | max(`packMin`, `packBase` + Strength excluding conditions) from `items/inventory.json` (ITEMS 5.1): the Strength fold leaves out every `condition`-kind modifier (`NumberBaseArgs.NumberExcludingConditions`), so gear, level and offers count and a condition does not. Equipped capacity grants (M2) are `gear`-kind `add`s on this number | none | none | SM 6, ITEMS 5.4 |

The cap binds the stored ability plus the best bonus and the worst penalty applies after it, so a stored +5 with a
trait +2 and a condition -2 reads 3, and a save that reads it sees 3.

### 5.4 Roll mode and D-15

**D-15 (resolved 2026-11-28, client): the 5E rule.** Any number of advantage sources give advantage, any number of
disadvantage sources give disadvantage, and one of each cancels to a normal roll, whatever the counts (CO 6.7).

| Active `rollMode` modifiers on a roll | Mode |
|---|---|
| none | normal |
| 2 advantage | advantage |
| 2 advantage, 1 disadvantage | **normal** |
| 1 disadvantage | disadvantage |

Weapons 7.5 used to say "net them (one cancels one)"; it now says "fold them (conditions 6.7: any advantage and any
disadvantage cancel)", and Overlap and Vex read the folded mode. The roll mode does not depend on source kind.

**Roll targets.** `RollTargets.Core` is `attackRoll`, `attacksAgainst`, then `saveRoll` (every save), `fortitudeSave`,
`reflexSave`, `willSave`, `skillCheck` (every skill check), and one per skill: `athleticsCheck`, `acrobaticsCheck`,
`stealthCheck`, `mechanicsCheck`, `perceptionCheck`, `intimidationCheck`, `leadershipCheck`, `medicineCheck`,
`loreCheck`. A condition names the kind it affects (CO: "disadvantage on attack rolls and skill checks").
`acrobaticsCheck` also takes Stiff (M1-17c), a disadvantage source outside the effects: `Contests.PrepareSkill` and
`Resolution.SkillSetup` add it before the one D-15 fold.

**Several sources, one fold.** A roll can be borne on by several (unit, target) pairs: an attack reads the attacker's
`attackRoll` and the defender's `attacksAgainst`. `Effects.RollModeOf(rules, s, sources)` takes any advantage and any
disadvantage over all the pairs, then applies D-15 once. Folding each pair first and combining the results would be
wrong: an attacker with both advantage and disadvantage cancels to normal, and a defender's disadvantage would then
win alone, where the single fold of all three cancels to normal.

**Ties succeed.** A total that meets the target succeeds (TL "meets the DC"; W "total meets its AC"). Natural 1 and
natural 20 rules (AR 8.1) are the contest's, not the fold's.

## 6. Triggers

A trigger reacts to a rule event (MAIN 6.4):

```json
{"on": "unitMoved", "priority": 0, "scope": "holder", "do": [{"applyEffect": "cond.winded", "to": "holder"}]}
```

| Key | Required | Value |
|---|---|---|
| `on` | yes | A registered rule-event id (section 6.4). M1-07 registers `unitMoved` (a unit finished a move; the subject is that unit); M1-10 adds `combatStarted`, `turnStarted`, `turnEnded` and `unitDied`; M1-11 adds `abilityResolved`; M1-12b adds `conditionApplied` and `conditionEnded`; M1-13a registers `unitStood` and `grappleEscaped`. |
| `priority` | no | An integer, default 0. **Lower fires first.** |
| `scope` | yes | `holder`: fires only when the event's subject is the effect's holder. `any`: fires for every subject. |
| `do` | yes | A non-empty list of actions, run in order. |

### 6.1 Actions

Each action has **exactly one** of `applyEffect` or `hook`.

Apply an effect of this file, to the holder of the triggering effect or to the event's subject:

```json
{"applyEffect": "cond.winded", "to": "subject"}
```

`to` is required on this form (`holder` or `subject`), and `applyEffect` must name an effect in
`effects/effects.json` or a condition record; a missing one fails at load, at `$.effects[i].triggers[j].do[k].applyEffect`.
A core condition (`cond.steeled`, `cond.unyielding`, `cond.composed`) is refused there: the engine grants those
only. So is a hard condition on a `combatStarted` trigger (M1-12a ruling 4).

Call a C# hook, with optional string arguments:

```json
{"hook": "push", "args": ["1"]}
```

`to` belongs only to the first form and `args` only to the second; either on the wrong form is a load error.

Each action reports itself as an event. `applyEffect` gives the effect to its target with the triggering effect's
holder as the source and raises `EffectApplied(seq, effectId, holder, source)`, where `seq` is the new instance's
creation number. A condition instead enters the CO 9.2 pipeline as a trigger action (M1-12b): at step 2, with no
contest, sourced from the trigger's holder and recording its `abilityDifficulty` at the firing; it raises the
pipeline's events (`ConditionApplied`, or `ConditionResisted {reason}`). `hook` raises `HookFired(hookId, seq)`, where `seq` is the triggering instance's, and then calls
the hook; the events the hook raises follow `HookFired`.

### 6.2 Trigger order (AB 14.4)

When several triggers answer one event they fire in this order:

1. **Priority**, lower first.
2. **Source unit order**: the source unit's position in the run's unit list, which is sorted by unit id.
   Environment sources have no unit and fire **after** every unit source.
3. **Creation order**: the instance's creation number, which starts at 1 and is never reused.

Together these are a total order, so the firing order never depends on how instances happen to be stored. (If
one definition has two triggers on the same event, they fire in file order.)

The triggers that answer an event are the instances active when the event is reached in the queue; an instance
applied while that event is being answered first answers the events after it.

### 6.3 Chains and their bound

An action can raise further events (applying an effect raises one, a hook may raise others). Within one command,
events are processed first in, first out: an action's events join the end of the queue. A command, or one tick or
the completion of a short rest, may fire at most **64** triggers (`Effects.MaxTriggerFirings`); past that the
engine throws `TriggerLoopException`, a defect, so a trigger that re-fires itself is caught by tests rather than
hanging the game.

A command's result lists its events in dispatch phases, each phase followed by the trigger-produced events it
fires, in firing order. For an ordinary command the phases are its own events, then each pass of the settle loop
(a won fight's end, round 1's start, or a vacated turn's resumption; M1-11). Out of combat the last settle pass is the
experience of foes that died there and the question about a level-up (M1-21f); neither is a rule event, and nothing is
dispatched for them. For an opener (a use out of combat that affects another faction) they are combat start
(`CombatStarted` and the held messages), then the use, then the settle passes. For a short rest the phases are each
tick in turn, dispatched step by step and then settled, then the completion's events, then the settle passes; each
tick and the completion has its own counter (M1-18b). An interrupted rest ends after the tick that stopped it with
`RestInterrupted`, and has no completion. Dispatch stops once the run ends, and the settle loop does not run while a
decision is pending. Otherwise all phases share one firing counter, so the 64-firing bound applies to a command, or to
one tick or the completion of a short rest.
A consumer that needs phase boundaries reads the marker events (`CombatStarted`, `AbilityUsed`, `TurnStarted`,
`CombatEnded`), not positions. A rejected command fires nothing.

### 6.4 Rule events and their subjects

A rule event is a row in a code table (`RuleEvents.Core` in `src/Core/Effects/Registries.cs`): the id a trigger's
`on` names, the engine event that raises it, and its **subject**, the unit a `holder`-scope trigger compares with
its holder and `"to": "subject"` gives an effect to.

| Event id | Raised by | Subject |
|---|---|---|
| `combatStarted` | `CombatStarted` (a fight began; initiative is rolled and the order stored) | The first unit in the initiative order |
| `conditionApplied` | `ConditionApplied` (a condition instance was placed, or Steeled re-stamped; M1-12b) | The holder |
| `conditionEnded` | `ConditionEnded` (a condition instance ended; M1-12b) | The holder |
| `turnEnded` | `TurnEnded` (a unit's turn ended) | The unit whose turn ended |
| `turnStarted` | `TurnStarted` (a unit's turn began) | The unit whose turn began |
| `unitDied` | `UnitDied` (a unit reached 0 and was removed, its effects with it) | The unit that died |
| `unitMoved` | `UnitMoved` (a unit finished a one-square move) | The unit that moved |
| `abilityResolved` | `AbilityResolved` (an ability use finished its last step; AB 14.3's `ownActionResolved`, which `onEvent` costs read from M2-04). No opportunity attack raises it (M1-14b plan call 5): an OA is a reaction, not an own action | The unit that used the ability |
| `unitStood` | `UnitStood` (a unit stood up from prone; registered in M1-13a, raised from M1-13b) | The unit that stood |
| `grappleEscaped` | `GrappleEscaped` (a unit escaped a grapple; registered in M1-13a, raised from M1-14) | The unit that escaped |

`unitDied` is raised after its subject has been removed, together with every effect instance it held or was the
source of. So the dead unit's own triggers never answer it, and a trigger may not give it an effect: building the
rules context refuses `"to": "subject"` on a `unitDied` trigger, naming the file and field, since the subject is
gone. Only other units' triggers can answer it, with
`"to": "holder"` or a hook. `combatEnded` has no rule event: a rule event needs a subject unit and combat end has none,
so it waits for a subject-less rule event.

`conditionApplied` and `conditionEnded` (M1-12b) take the holder as subject. A condition's own `conditionApplied`
trigger fires, since the instance is there when its event is processed; its own `conditionEnded` trigger never does,
since the instance is gone. A dead holder's instances leave with it and raise no `conditionEnded`. The same events
drive event-driven ends: a `charges` term is spent, and a `trigger` term ends the instance, after the event's firings.

`EffectApplied` and `HookFired` are engine events but not rule events in M1-07: no trigger can name them. Later
steps add rows (section 9).

## 7. Hooks

What data cannot express is a C# hook (MAIN 6.5; AB 14.4), registered in a code table (`HookRegistry.Core`) under
a content id and named from data with `{"hook": "<id>", "args": [...]}`. A hook is a function from a
`HookContext` (the rules, the current state, the event, the triggering instance, the args and an `Emit` callback)
to the next state. It is pure: it may not draw except through a stream it threads into the state it returns. The
engine calls it when its trigger fires, in the trigger order of section 6.2, and any events it emits join the queue
of section 6.3. An unknown hook id fails when the rules context is built, naming the file and field. M1-07 ships no
production hooks; later steps add them, and tests register their own.

## 8. Reserved

These keys and ideas are named now so content does not invent its own, and are refused or absent until their step:

| Item | Status | Arrives |
|---|---|---|
| `diceBonus` modifier | Refused at load (`$.effects[i].modifiers[j].diceBonus`). Its fold will be "only the highest dice bonus applies to a given roll" (CO 6.7). | The first step whose content gives a dice bonus (M1-09 has dice but no rule or content that gives one) |
| ~~Durations and clocks (turn start and end, `combatOnly`, refill tags)~~ | **Arrived in M1-12a.** Condition records (`conditions/conditions.json`, `ConditionsKind`) carry `duration` and `outOfCombat` term lists and the `combatOnly`, `sourceTied` and `combatStartEnds` flags, run on the global phase counter and the wearer clock (CO 5). M1-10 had added the turn and combat clocks and the refill tags in code (`RefillTag`: `turn`, `fight`, `rest`, `camp`, `never`). | M1-12a |
| Instant death, save-or-die, set-HP-to-0 | No operation sets or zeroes current HP; such an operation is refused for party targets (DH 10.2). `content.DH21.PartyInstantDeath` fails if `ModifierOp` gains an unreviewed value or `maxHp` loses its floor of 1. | The step that adds such an operation, with its party refusal |
| ~~Condition application pipeline, relations and exclusivity~~ | **Arrived in M1-12b.** An ability's `effects` and a trigger's `applyEffect` may name a condition record, which goes through the CO 9.2 pipeline (section 9, the M1-12b row). The ability `effects` object form (value, duration override, `worsen`) arrived in M1-13a (section 3.2). | M1-12b; M1-13a (the object form) |
| Damage riders (AB 9.1) | Not in the schema. | M2 |
| Ability costs `attack`, `onHit` and `onEvent:<id>` | Parse (plan call 1 of M1-11). `attack` loads since M1-14a. `onHit` loads since M1-16b-2 (a record of effects, forced movement or, since M1-20a-1, damage, with no target; a command use is refused `OnHitOnly`), and its own-turn step-7 choice is built there as a pending decision (party users only; at most one per hit; a Cleave's hit asks its own since M1-20d; since M1-20f a hit on the unit the user holds Momentum against may take Press or Empower free, a third option of the same question; since M1-21e a hit may take Empower with Practised Hand, a fourth). Off its own turn, a party unit's standing policy (`never`, the default, `always` or, since M1-20d, `ifKills`; `SetOnHitPolicyCommand`) pays one `onHit` charge inline on an OA or Receive hit: under `always` the first payable one in id order, under `ifKills` the first payable one whose own damage could make the kill. On a Receive's hit on a foe that is no minion, Practised Hand takes Empower by itself where its use is left and the line would act (M1-21e; VG 7.12): under every policy, `never` included, and before such a charge, unless `ifKills` has found one. A class's Empower has an empty record: its weapon line acts through `EmpowerRules` (M1-20e), and it is skipped where the line would change nothing. A charge that would predictably do nothing is skipped, and so is a condition-applying one (M1-16d-2; VG 6.4 rule 5). `onEvent:<id>` is still a load error naming its step. | M1-14 (`attack`); M1-16b-2 (`onHit`: loads, and the own-turn choice), with the off-turn policy `never` and `always` in M1-16d-2, `ifKills` in M1-20d, `ask` in M1-25 (M1-16b ruling 4; M1-16d owner answer 13; M1-16e owner answer 21); M2-04 (`onEvent`) |
| Save `onSuccess: half` | Refused at load until the D-22 step; ruled (D-22, [M1-11 rulings record](superpowers/specs/2026-11-28-m1-11-rulings-design.md) 1). | M2-03 |
| Out-of-combat ability rolls by a non-opener | Refused with `NotInCombat`; flat-damage and effect-only abilities still work. Ruled (D-23, [record](superpowers/specs/2026-11-28-m1-11-rulings-design.md) 2): kept in M1; the reserved `h:roll` set (**lead's call**) from the D-23 wave (drawing `combat` would break V19t `ExplorationCombatIsolation`). | the D-23 wave |
| Reaction filters other than `none` | An ability reaction has no filter field. A reaction verb's `nonMinion` filter (`verbs.json` `policy.filter`; owner answer 10) is read from 16d for Parry (`Reactions.Filtered`, M1-16d-1: a minion's attack is never parried) and for Receive (M1-16d-2: a minion entering is never struck, the reaction is kept); the player override comes in M1-25. | M1-16d-1 (Parry); M1-16d-2 (Receive); M1-25 (the player override) |
| Reaction trigger kinds `missedBy` and `attackAgainstOther` | Not in the schema; their hook points are AB 7.2's threatened-zone row | M2 (the Shade's Counterstroke, M2-06; the Redoubt's Retort Strike, M2-04; M1-16b ruling 4) |
| The AR 10.4 AC window across allies | Not built; M1-11 reactions are the defender's own bonus wards. | M1-17 |

## 9. Which later step uses what

| Step | Vocabulary rows it uses |
|---|---|
| M1-08 Stats and contests | `add` on the new numbers (section 5.3); the `AbilityScore` rule and its cap for the six abilities; the `Stack` rule for the other SM 6 numbers, with per-unit bases that read the abilities and proficiency; `rollMode` on `attackRoll` and `attacksAgainst`, folded over several sources by D-15; the save and skill roll targets. Guile moved to M1-22 and HP numbers to M1-09. |
| M1-09 Damage and HP | `add` on `maxHp` and `recovery` (section 5.3), and on `constitution`, which both bases read after its effects; the derived-number floor (section 5), on both rows; resistances and weaknesses: the 30 ladder flags `resistant.<type>`, `weak.<type>` and `immune.<type>` (`flag` modifiers on `unit`, section 3.1), which a trait sets as a `trait`-kind effect carrying them. |
| M1-10 Turns, lifecycle and death | The rule events `combatStarted`, `turnStarted`, `turnEnded` and `unitDied` (section 6.4; no `combatEnded`, which needs a subject-less rule event); the folded `speed` for movement left in combat; the `maxHp` floor of 1, which `content.DH21.PartyInstantDeath` guards (section 8). The turn and combat clocks and the refill tags are code (`RefillTag`), not vocabulary; condition durations stay with M1-12. |
| M1-11 Abilities, reactions and areas | The rule event `abilityResolved` (section 6.4); an ability record's `effects` (ids in `effects/effects.json`), applied to each target still standing after damage, with the user as the source and an `EffectApplied` event each (not an `applyEffect` trigger action, whose source stays the triggering effect's holder, section 6.1); the engine events `AbilityUsed`, `AbilityCostPaid`, `TargetsLocked`, `AttackRolled`, `SaveRolled`, `DamageRolled`, `ReactionTaken`, `EffectApplied` and `AbilityResolved`. Abilities and reactions are their own content kind (`abilities/abilities.json`, `AbilitiesKind`), not `ability`-kind effects, and reactions are bonus wards, not hooks. |
| M1-12a Conditions core, the clock | Condition records (`conditions/conditions.json`; the kind is registered, the file is M1-13's): `duration` and `outOfCombat` term lists, `intensity`, the `combatOnly`, `sourceTied`, `turnPartGroup`, `noProne` and `combatStartEnds` flags, the `engineState` tag, `tick`, and their `modifiers` and `triggers`; the phase counter and the wearer clock; the turn-start and turn-end steps, the tick and combat-start condition steps; the core conditions `cond.steeled` and `cond.unyielding`; the events `ConditionApplied`, `ConditionEnded` and `TurnStartLost` (repeat saves reuse `SaveRolled`); a suspended ability use's held events. |
| M1-12b Conditions core, the pipeline | `condition`-kind effects and the same-number rule; `applyEffect` to `subject`; trigger order and the chain bound. Routing: an ability's `effects` and a trigger's `applyEffect` that name a condition record enter the CO 9.2 pipeline (entry points `AbilityUse` and `TriggerAction`), with `ConditionResisted {reason}`. The rule events `conditionApplied` and `conditionEnded` (section 6.4). Event-driven ends: a `charges {on}` term is spent, and a `trigger {event}` term ends the instance, on its holder's event, after that event's firings. Relations on condition records: `implies`, `onApply`, `onEnd`, `cancel`, `override`, `suppress`, `blocks` and the condition-incoming `transform` (a `transform.by.damageType` is refused at load until M2). `denies`, now enforced when an ability is paid for; the core condition `cond.composed`. |
| M1-13 M1 conditions, forced movement | `zero` on `speed` (Grappled); Prone crawls through the `crawling` flag, not a `halve` (CO 6.7, M1-13b); `rollMode` (Prone, Frightened, Hidden, Dodging) with `when` gates; the condition flags `incapacitated`, `noReaction`, `noOwnMovement` and `autoFail.*` (section 3.1) and the record flag `fearMovement`; the ability `effects` object form, the untyped tick, `onApply.linked` and the end reasons `Cured` and `Separated` (section 3.2); the rule events `unitStood` and `grappleEscaped` (section 6.4; `unitStood` raised from M1-13b, `grappleEscaped` from M1-14); hooks for push, pull and shift; `unitMoved` triggers. |
| M1-14 Universal and skill actions | `flag` from Dodge and Hide (the M1-13 Dodging and Hidden records, applied by the M1-14a actions). Opportunity attacks (M1-14b) are `leaveZone` reactions (section 3.2), resolved in the provoke stage of the mover's own `MoveCommand` step, not through `unitMoved` with `scope: any`, so forced movement never provokes; their `OpportunityAttacked` marker is an engine event, not a rule event. The `noReaction` flag (section 3.1) stops them too. `rollMode` from Help moved to M2 with Help (M1-14a owner ruling 3). |
| M1-15 Items and inventory | `item`-kind effects; numbers that must read without conditions: capacity (`packSlots`, section 5.3) reads Strength without conditions through `Effects.NumberExcludingConditions` (`NumberBaseArgs.NumberExcludingConditions` in a base), a fold that leaves out every `condition`-kind modifier. `Effects.Number` is unchanged. |
| M1-16 Weapons and attacks | `gear`-kind effects; `rollMode` (ranged in melee; M1-16b), folded by D-15 for Overlap and Vex; hooks for verbs (Push, Topple, Cleave ...; M1-16c). M1-16a ships the weapon data only (M1-16a plan call 11). |
| M1-17 Armour, AC and shields | `gear`-kind `add` on AC; the gear roll-mode cap (AR 8.1) as a hook or rule over the `rollMode` fold; `flag` (Raise). |
| M1-18 Healing, rests and supply | Drinking (M1-18a) uses no `item`-kind effect and no hook: it reads the `use` block of the item record and reports `HealApplied`, which is not a rule event. The short rest (M1-18b) is code too: `SupplyChanged`, `RestInterrupted` and `RestCompleted` are engine events, not rule events, and its refill of `rest` pools is not a trigger. An armour change after a rest (M1-18c) reports `ItemEquipped`, an engine event too, not a rule event. |
| M1-19 Class records | None. The class layer has its own closed list of effect kinds, `ClassEffectKinds` (M1-19a): what the Vanguard's features, options and stance may name, and what no class may grant (CL 6.3). They are labels on `classes/*.json` records that the content checks read, not effects, modifiers or triggers, with exceptions, the first since M1-20c: the engine reads a stance's `keyedTriggers` and the kind `movement.remainingZero` (`ClassEffectKinds.StopsMovement`) to stop a mover (`Threat.WouldStop`); the stop is a budget marker and the event `MovementStopped`, not an effect or a rule event; the ability records exist since M1-20a-1, and what they do arrives in M1-20b (Patch Up and Onslaught, built), M1-20d (Press and Hew, built), M1-20e (Empower, built) and M1-20f (Momentum, built: a field of the unit, not an effect; the engine reads the kinds `momentum.load` and `cost.free.momentum` of a class's features, and `verb.empower` and `forcedMovement.push` of its core options); Bar the Way (M1-20c, built) is a stance record, not an ability record. The list also holds what conditions do, for `conditions/conditions.equiv.json` and, with five `control.*` kinds, for the conditions defined in code (`ConditionEquivalence.Core`, M1-20a-2). Kit records (M1-19c) add none. The talent and subclass records (M1-21a) name kinds of the same list, which gains `condition.end`, `cost.free.empower`, `forcedMovement.pull`, `forcedMovement.shift`, `shove.free` and `stand.free`; since M1-21b the engine acts on two of them on a talent (Grim Resolve on Patch Up, `HealRider`: code, not an effect or a trigger; it raises `unitStood`): it reads the kind `stand.free`, and for `condition.end` the talent's `ends`; since M1-21c it also reads `forcedMovement.pull` and `forcedMovement.shift` on a talent (Pivot on Press, `PushChoice`: code too); since M1-21d it also reads `shove.free` on a talent (Drive Through, `FreeShove`: code too, which raises the engine events `TurnAllowanceSpent` and `SkillContested`; neither is a rule event); since M1-21e it also reads `cost.free.empower` on a feature of a class or a subclass (Practised Hand, `AbilityModel.PractisedHand`: code too, which raises `TurnAllowanceSpent`). The kit's rules (`Kits.Problems`) and the checks that look for the Empower lines read `cost.free.empower`, `content.VG132.HewCeiling` reads `forcedMovement.pull`, and the talent loader ties `condition.end` to `ends`. |

## 10. Approval

The other developer approves this vocabulary in the M1-07 pull request.
