# Guide

**This page contains spoilers**: bosses, chests and where good weapons may be.

- [Setup](#setup)
- [Enemies](#enemies), [Allies](#allies), [Weapons](#weapons), [Items](#items)
- [Loot](#loot)
- [Battles](#battles)

On an unchanged game the trainer opens with its suggested settings; otherwise it shows what is in the game now. Values are
always computed from the originals, so they never stack.

**Game** on the Setup tab is the copy of the game that is changed. Tick **I play with OpenGorky** if you play with that; the settings then go
into both.

Everything in the window grows with it, so maximize it for bigger text and pictures. The trainer is dark when Windows uses dark apps; after changing that in Windows, start it again.

## Setup

**Preset** sets the values below it, but not which weapons and throwables the loot includes. **New run** then uses them.
Change any value and it says **Custom** and locks, so your values are not lost by accident; **Unlock** frees it.

| | Health, damage | Stun / freeze | Strength | Reinforcements | Boss, soldier fights | More healing | Distraction / lost / extra / armor |
|---|---|---|---|---|---|---|---|
| Very easy | -30% | 2 / 2 turns | 10 | 0 | no | yes | 40 / 30 / 0 / 25 |
| Easy | -15% | 2 / 2 turns | 20 | 0 | no | yes | 45 / 15 / 0 / 25 |
| Normal | original | 2 / 2 turns | 30 | 0 | no | no | 50 / 0 / 0 / 25 |
| Hard | +15% | 1 / 2 turns | 30 | 15 | no | no | 58 / 50 / 1 / 25 |
| Very hard (suggested) | +30% | 1 / 2 turns | 30 | 30 | yes | no | 66 / 33 / 1 / 25 |
| Brutal | +40% | 1 / 1 turn | 40 | 40 | yes | no | 70 / 30 / 1 / 25 |
| Nightmare | +50% | 1 / 1 turn | 50 | 50 | yes | no | 75 / 25 / 1 / 30 |

Higher values are for your own variants. All presets make the gas antidotes work; in the original they do nothing. **Normal**
without a new run is the original game with working gas antidotes.

- **Enemy health** and **damage**: -90 to +500 percent, rounded to the nearest 1, 5 or 10.
- **Stunned / frozen enemies lose 1 turn, not 2**: tranquilizer, shocker, stun bomb, Medusa's breath; liquid nitrogen
  thrower. Your own characters are stunned and frozen as long as before.
- **Monsters**, **Loot**, **Immunities and armor**: **Randomise** changes only that part, **Original** undoes it. The **Loot** and
  **Battles** tabs have the same buttons.
- **New run** randomises all three and shows its seed. The same seed with the same options and trainer version gives the same
  run. Allies, weapons and sliders stay as they are.

The other tabs show the details and let you change single values.

## Enemies

- Health, movement, attacks, armor and immunities of each kind. A monster with several attacks has a line for each. Yellow cells differ from the original or the slider; empty a number to
  follow the slider again.
- **Movement** is how many squares a monster can walk per turn; a diagonal step counts as 1.5. A dash means it never moves.
- The icons under **Attack**: blade = melee, crosshair = ranged, blast = area of effect (three squares or more), x2 = hits twice or acts
  twice per turn. The others are those of the immunities: stun, gas, freeze, fuel, electric and energy. Hold the mouse over them for more.
- The Guard and the Messiah have a weapon for each arm in the game's files. Both hit equally hard, so they are shown and changed as one.
- The Child and the Lilith share their attack, so changing one changes both.
- Medusa, the Child and Lamare share their immunities with the ally of the same kind.
- Changes apply to battles that start afterwards. A save made mid-battle keeps the old values.
- The invisible enemy in the parking area is only part of a cutscene and keeps its own attack damage.

### Random immunities and armor

With the suggested settings:

- About two in three monsters are immune to distraction. Human soldiers always are, unless the setting is 0.
- Every other original immunity has a 33% chance to go, and each monster gets one new one on average.
- No type except distraction and fuel is stopped by more than about a third of the monsters. None is made immune to more than
  three types, or to distraction, stun and freezing together. Bullets, blades and explosives always work.
- The toughest monsters keep their protection from distraction, stun and freezing, and never get lighter armor.
- A quarter of the monsters move one armor class up or down.
- Medusa, the Child and Lamare are left alone.
- The game stores immunities in its saves, so a save made with changed ones keeps them after **Restore original**.

## Allies

- Statistics and starting inventory of each friendly character. Choose one by the portrait.
- **Bag** is what they start with. **-** and **+** change how many, and a click on the number lets you type it. Click something
  under **Add** to put it in the bag; a right click takes one out.
- A gun brings some ammunition along, and takes it away again when you remove it.
- **Copy to the other two** gives Sullivan, Ovitz and Trantigne the same bag.
- Any start works, even with only knives, if you choose the bags first and randomise the loot afterwards: the chests make up for
  what is missing. The first fights are harder then.
- Hold the mouse over an item for the game's own description, in the language of your copy, and its numbers: for a weapon the
  damage and how much of it gets through light, medium and heavy armor, as in the game's inventory. Vests show what they protect
  from. The Weapons, Items and Loot tabs show the descriptions as well.
- **Weapon skills...** sets how good the character is with each weapon at the start, from 1 to 10. Level 1 does about 55% of the
  weapon's damage and every level adds 5%. Skills keep growing with use. Most start at 1; Slavsky, MacFadden and Hutchens are
  better with a few. The time bomb and the 200-damage weapons always do their full damage.
- The pictures on all tabs come from your copy of the game. Without its `sprite.dat` there are only names, and without `lang.dat` no descriptions.
- Sullivan, Ovitz and Trantigne are set up when you start a new game. Others are set up when they first appear, so apply before
  reaching them.
- **Monitors (museum)** are what you protect in the monitor battle. Only their health matters.

## Weapons

- Damage of every weapon you can get in the game (the attracting device does none), and how many percent of it each class of armor holds off. The game's inventory
  shows the rest: 20 here is 80% there.
- **Ammunition**: what the weapon is loaded with. Others are **rechargeable** (green battery), for a **single use** like grenades, or need nothing, like the axe.
- **Type** is the kind of damage, named like the immunity that stops it. Bullets, blasts and physical damage work on everyone.
- **Effects** are icons: melee or ranged, area of effect, stuns, poisons, freezes, soaks in fuel. Hold the mouse over them for the words.
- **Can miss**: whether a shot depends on the accuracy of who fires it. Anything else always hits.
- **Ignites**: a flame means it sets enemies on fire, a match that it only lights those soaked in fuel. Bullets and grenades do that as well.
- **Recharge** (red battery) for the flame and liquid nitrogen thrower, energy blaster, ion rifle and shocker: 1 = fires every turn, 3 = every
  third turn.
- Click a cell and its whole row lights up a little. That works for the enemies and the items too.
- Names are those of the English version of the game, in the other tabs too. The Uzi is called "chaingun" in the game's files.
- A weapon already stored in a save may keep its old damage. Recharge changes reach saves too.

## Items

- **Armor**: how much damage it takes off every hit, and which kinds of attack it stops completely.
- **Healing**: how much health each item gives back. The two antidotes only cure, so they have a check box instead.
- **Key items**: what the game says about them. Nothing to change there.
- Items already stored in a save may keep their old values.

## Loot

The tab lists all 42 chests and three guns that lie elsewhere, in story order, with their contents and a value from 1 to 10.
Order and value are estimates. 10 is kept for chests with a 200-damage weapon (missile, lightning strike, energy beam).

Random loot changes weapons, ammunition and, if you want, throwables and armor. Better chests tend to get better things. Items
the story needs never move. Apply before starting a new game: places already visited in a save keep their loot. If a chest
would hold the same item twice, it becomes one stack.

### Weapons

- No duplicates beyond those of the original game: two each of tranquilizer, Uzi, shocker, nitrogen and flame thrower, one each of
  napalm launcher, rocket launcher, blaster, shotgun and ion rifle. Melee weapons and 200-damage weapons only trade places.
- The axe and the bat always turn up by the end of the museum. If one has to make room for ammunition or armor, it
  comes on top of the contents of another chest. The boards in the factory take the axe as well as a crowbar.
- Sullivan, Ovitz and Trantigne should have three pistols and three rifles between them. The chests hold one for each of them who
  starts without, in the first half of the game.
- For each of the three who starts with another weapon, such as an Uzi, the chests hold one less of it. The rocket launcher
  stays because of the hotel door.
- The rocket launcher usually comes before the city, and the hotel door accepts it. Its original chest gets a flame thrower,
  napalm launcher or blaster, which opens the door as well. As in the original, the door needs the special rocket from the
  chest at the top of the ladder in the city.
- The blaster or the ion rifle always turns up between the museum basement and the observatory, or in one of ten runs already
  before. The other one comes by the end of the city. Neither is ever in the laboratory, where only a few fights are left.
- The nitrogen thrower is mostly a late find, as in the original: in about four of ten runs it is already in the port. The
  shocker is there in about eight of ten and the flame thrower in more than that; otherwise the flame thrower mostly lies in
  the sewers or the museum basement. The safe and the blocked tunnel in the port may hold a plainer weapon and make up for it
  with armor or good grenades.
- The nitrogen thrower counts as a 7 and the shocker as a 6 when the chests are filled. If frozen or stunned enemies lose only 1
  turn, they count as a 5 and a 4. The boxes matter at the moment you randomise; changing them later is fine.
- Weapons a run relies on are never in a chest marked easy to miss.

### Ammunition

- A weapon that uses ammunition always has some in the same chest. A chest with one that recharges has none.
- Ammunition only appears for weapons from an earlier part of the game or the same chest. Bullets may also come shortly before
  their gun, if both are in the same part (see **When** on the Loot tab).
- Bullets add up to about 97% of the original firepower in every chapter, with about two thirds of the original rifle rounds
  or more, before anything makes it tougher. They grow with random battles and with **Enemy health** above 30%: with the
  suggested settings it is about 105%. **New run** takes care of the order; otherwise randomise the monsters before the loot.
  Beyond a point, reinforcements count for about half, as some battles end before the last ones come.
- Shotgun ammunition adds up to about 110% of the original game and grows in the same way. There is less if the shotgun turns
  up late, and more if more of the main three start with one.
- Napalm, rockets and darts are scarce: a stack with the weapon, then one per later chapter. The earlier the weapon turns up,
  the more there is.
- Ammunition follows what Sullivan, Ovitz and Trantigne start with, so set that on the Allies tab before randomising. Bullets
  missing from their bags are made up for in the port.

### Options

- **Include grenades and knives**: grenades are the most common, vodka and gasoline a bit rarer, and gas grenades, stun
  bombs, molotovs and time bombs rare. Throwing knives come on top of a chest's contents, about 42 in the whole game, up to
  the museum. A stack may get smaller if its new kind usually comes in smaller numbers.
- **Include armor**: the same three vests, two bullet proof vests and three kevlar vests in other places. The port has two to
  four pieces, and about one run in four has a kevlar vest there. At least three come before the city.
- **Include fixed places**: three guns that do not lie in a chest take part. Each keeps its original find in one of five runs.
  - **Across the plank in the port** Ovitz finds another gun, more often a strong one, and the shotgun goes to a chest. If none
    of the main three starts with a gun, it is one that uses bullets, because the oxygen tank in the port has to be shot.
  - **Behind the boards in the factory** lies a weapon that recharges, one with 200 damage or the rocket launcher. The
    200-damage weapons have no model of their own, so they look like a grenade there.
  - **In the car trunk in the garage** is mostly a 200-damage weapon, sometimes a flame thrower (or nitrogen thrower, if frozen
    enemies lose 2 turns), and rarely the rocket launcher, ion rifle or blaster. The attracting device goes to a chest.
- **Boost healing items** (off by default): 25 to 40% more healing in each chapter. The rest of a seed's loot stays the same.
- **Scarce ammo** (off by default, whatever the preset): about a quarter fewer bullets, but still about 80% of the original game's.
  Napalm and rockets are cut as much; darts are not, as they are rare already. Vodka and gasoline get up to three more bottles
  each. The rest of a seed's loot stays the same. What the characters start with, the find across the plank in the port and the
  rocket for the hotel door are not cut.

## Battles

The tab lists all 44 battles, roughly in story order, with their monsters. Lines spoken in a battle may still mention the original
monster. Changes apply to battles that start afterwards.

The red card battle in the museum has a time limit, so it never gets reinforcements and only lighter monsters, without any that
cost the heroes turns.

- **Strength**: 0 swaps monsters for weaker ones, 50 for similar ones, 100 for much stronger ones. Over the whole game, 30 comes
  out as strong as the original.
- **Reinforcements**: how many battles get a new group, and how strong it is.

  | | Battles with a new group | Groups |
  |---|---|---|
  | 0 | none | |
  | 15 | 1 in 4 | as at 30 |
  | 30 | 5 in 10 | mostly two monsters, a bit weaker |
  | 50 | 8 in 10 | mostly three or four, stronger |
  | 100 | all with room for one | bigger still, often a second group at least two turns later |

- **Also in boss and soldier fights**: these get a new group as often as other battles. The battle ends when all are dead, not
  just the boss. Soldier fights get two to four more soldiers.

### Monsters

- Ordinary monsters are swapped for others of similar strength, with their own attacks. Those that attack from afar (Garcia, Fang,
  Jetelmer, Lucy, Sister of Mercy, Squeaker) are only swapped for each other. Garcias mostly stay.
- These never change: bosses and their helpers, soldiers, the parking area battle, and monsters a cutscene shows right before the
  battle.
- The **Invisible** is never replaced. From the museum on it may rarely take another's place, one per battle.

### Reinforcements

- They come as a group: two or three at once, three one after the other, or four light ones at once. A battle has at most three of a kind,
  unless the original has more (soldiers and the battles below aside). In the port a single Garcia may come instead.
- They are timed by how long the battle is likely to take, judging by the monsters' health and number: about half in turn 2 or 3, in short
  battles already in turn 1 (always on the hotel roof), and the other half in turns 4 to 7. Against bosses it can be any turn
  from 2 to 11. A few come even later, so
  you can never be quite sure: 1 in 100 up to turn 12, and against bosses 12 in 100 up to turn 20. The later the turn, the rarer. "Turn 3" means the end of turn 3. They do not come if the battle ends first.
- They walk in from outside the picture, through doors, out of hatches and the like, picked at random from a list for each battle.
  Two kinds have ways of their own: Pain Gods fly, so they mostly come over walls, fences and water where there are any, and
  Invisibles were there all along, so they can appear anywhere, even in the middle, and only take one to three steps.
- The **hotel roof** is closed on all sides, so only Pain Gods and Invisibles join there.
- They get stronger as the game goes on. Headnails and Jet Elmers (two hits per attack), Needles (their hits stun),
  Invisibles (they poison) and Reverend Insects (they freeze) count as stronger than their damage says. The last ones are only sent to the Incubi, and never are harmless
  monsters that only soak up bullets.
- Harvesters are more common than in the original game. From the museum on, one or two may come as a rare, hard group.
- About every fifth new group from the museum on is two or three Invisibles. Before that, a single one sometimes joins
  late, in turns 6 to 9.
- The battle with the Invisibles at the **generator in the laboratory** always gets more of them with **Reinforcements** above 0,
  every turn from turn 1 or 2 on, up to turn 5: 14 in all at 30 instead of 5, about 17 at 50 and 23 at 100. Random loot has bullets for them.
- The battle with nine Pain Gods at the **observatory helicopter** keeps most of them, and at most four big monsters get in. With
  **Reinforcements** above 0, more Pain Gods always come from both sides: two at 15, three at 30, four or five at 50. **Strength**
  above 50 brings in more and more stronger monsters instead.
- The **Incubi in the laboratory** fire charges that go off later, so only monsters that stun or freeze fight beside them. With
  reinforcements in boss fights, two to five more of those always come, from turn 2 on.
- The original reinforcements come between one turn earlier and two turns later than usual, or sooner if the battle is likely to be over by then.
