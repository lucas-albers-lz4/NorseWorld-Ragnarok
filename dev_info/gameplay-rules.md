# Gameplay rules for the C# remake

This page records deliberate choices that affect how people play. **Approved** rules describe intended behavior. **Published** rules have been verified on this fork’s `master` branch. See the [gameplay test matrix](gameplay-test-matrix.md) for evidence and the [test policy](test-oracle-policy.txt) for how to interpret differences from Java and DOS.

## Approved

### Faleryn and Dreg meat [#169](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/169)

Eating Faleryn meat always changes the hero into a Faleryn. The transformation
follows the [potion rules](#transformation-potions-102) for experience, learned
skills, companions, quest progress, equipment and the backpack. A Wand of
Restoration can return the hero to their original form. Staying in Faleryn
form for more than one turn is safe in itself.
A Faleryn can use a charged Wand of Restoration on its own tile or keep
a charged wand it was wielding. The rest of the pack drops intact. Eat
the meal on dry land, after disembarking.

Either acid resistance or poison resistance protects against all harmful
effects of Dreg meat. An unprotected hero takes 2–15 damage, becomes
temporarily confused and loses one Strength point. There is no delayed poison.

### Changing professions [#101](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/101)

Master your starting profession before switching. You can then return to any mastered profession or resume one unfinished apprenticeship without losing progress. Finish that apprenticeship before starting another, even if you switch back to a mastered profession. Earned abilities remain usable in every profession. The requirements for training and mastery are still undecided.

## Published

### Aiming a black gem [#155](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/155)

Choose Use and aim in one of eight directions. Cancel for free. Firing
takes one turn and keeps the gem. The ray restores only the HP the
target actually loses, up to your effective maximum. Second Life
prevents the drain if it prevents the loss. A worn soul ring diverts
an eligible kill, even when a protected soul stays in the ring.
Surviving targets and ineligible victims can still heal you. Aiming
never increases maximum HP.

### Thrown black gems [#122](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/122)

When your thrown black gem kills a creature, you gain one permanent
maximum HP and one current HP up to the effective maximum. This happens
even if the gem breaks. A miss, a surviving target or Second Life gives
no reward. The throw uses normal damage, XP and breakage rules.

A worn soul ring takes an eligible soul instead. The normal rules for
protecting Thokk still apply. If the victim is ineligible for capture,
you get both HP benefits even while wearing the ring. Rings carried
loose, bagged or dropped have no effect. This rule covers throws only.

### Venom [#154](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/154)

Poison resistance prevents a dose from taking hold. Otherwise Venom
kills in 1–200 turns, counting the drinking turn. A one-turn roll can
kill immediately. Blessing and cursing leave this range unchanged.
Shortening a harmful condition usually helps, but shortening the time
to find an antidote would make blessed Venom more dangerous.

Another dose can bring the deadline closer. It can never extend it.
A single blessed Curing potion clears the poison, even on the last
available action. Other existing cures still work. Sleep and Insanity
use up time. Saving and reloading preserves the deadline. Venom causes
direct death and bypasses Second Life.

### Orb of imprisoning [#145](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/145)

At morality −10 or lower, successfully banishing another creature from
outside Vanaheim pulls you in too. You get a warning before committing.
Cancel for free. Accepting costs one turn and consumes only the orb that
backfires. Resistant targets cannot trigger backfire. Target yourself to
enter voluntarily and keep the orb.

After the last hostile prisoner falls, you return to your departure tile
or the nearest safe alternative. If the whole field is blocked, the game
tries the village and waits if necessary. Friendly survivors can stay.
Neither entry nor release resets morality. Recall remains an independent
escape even while hostiles live. Leaving clears the pending return.

### Ring of Draining [#125](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/125)

Each ring lowers maximum HP by one on the first turn of wear, then
again every five turns. “You feel your life force ebb” announces the
first loss. Multiple rings have separate timers. Together they cannot
lower the maximum below half its normal value, rounded up.

Current HP falls only when it exceeds the reduced maximum. Healing
and Regeneration work up to that limit. Draining alone cannot kill
the wearer or consume Second Life. Removing a ring clears its penalty
without healing. Wearing it again starts a new timer. Reloading keeps
each timer and any gains to the underlying maximum.

For example, a hero at 30/30 who wears one ring for 21 turns without
other HP changes reaches 25/25. Removing it leaves the hero at 25/30.
A wounded hero at 10/30 would reach 10/25, then 10/30 on removal.

### Enchanted armor [#124](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/124)

Light, medium and heavy torso armor add their enchantment bonus to
defense while worn, just like shields and bracers. A +7 suit adds
seven points beyond its ordinary defense. Removing or dropping it
removes that protection. Equipping it again or loading a saved game
counts the bonus exactly once.

### Oldman and DemonBane [#141](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/141)

Drive out or defeat every hostile in Oldman’s forest. He offers
DemonBane when no living enemy of his remains on that map. An enemy
that returns before the handoff blocks the reward until the forest
is clear again. Moving a creature elsewhere on the same map leaves
it in the forest. Sending it away with the Imprisoning Orb counts
as clearing it without earning kill XP. The sword is awarded once.

### Ring of Locus Mastery [#140](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/140)

The worn ring lets an awake hero choose where to land during relocation.
Choosing costs no extra turn. The current tile keeps the hero in place.
An occupied or impassable destination triggers the normal random fallback.

During Sleep and in Asgard (Valhalla and Vigrid), Nidavellir, the Ocean,
River Gioll, Bifrost, Niflheim, the Armory, Jotenheim and Mimer’s Realm,
the jump still happens but the destination is random. The choice returns
when the hero is awake in an unrestricted area.

### Lost artifacts [#139](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/139)

Each new world draws four different lost artifacts at random from the
Amulet of Ethereality, Amulet of Might, Blazing Cape, Crystal Gloves,
Knowledge Helm, Norse Boots and War Vest. The Crypt, Wasteland,
Slaeter’s Sea and Muspelheim each hold one of the four. Reloading keeps
the same selection. An eruption can change the route to the Wasteland
artifact, but the artifact must remain recoverable.

### Death rays and ray defenses [#136](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/136)

A Death ray kills a susceptible living target regardless of armor, hit
points or physical Invulnerability. Resolve each encounter in this order.

1. **Reflection.** Retrace the tiles already crossed, spending only the
   remaining range. Resolve intervening creatures again, including the
   caster if reached. A second reflection dissipates the beam. A mirror
   shield reflects magical rays. The 11 MP Reflect spell stays physical.
2. **Absorption.** Stop the beam and heal 10% of maximum HP, rounded down
   with a minimum of one point. Stop at maximum HP and never reduce HP
   already above maximum. A beam can heal only once.
3. **Resistance and immunity.** General ray resistance or Death ray
   resistance protects only the bearer. Undead forms are immune. Preserve
   the existing immunity to instant death for the Aesir, evil gods and
   daemons. The beam continues past these targets unless reflected or
   absorbed. This keeps both sides of Ragnarök safe from instant defeat.
4. **Lethal hit.** Spend Second Life only if the hit would kill its bearer.
   Otherwise the susceptible target dies. The ray continues in either case.

One wand shot costs one turn and one charge, including its return trip.
Barriers stop the beam without a bounce. Apply the same reflection,
absorption and resistance rules to other offensive rays as they are
updated, keeping their individual effects.

**Quest encounters.** Death can kill Aspenth and leave Gjall for the
player to recover. Gymir resists Death and keeps Mimming. Hela absorbs
the beam even though she is already immune to instant death.

A direct kill with the player's Death wand earns the same kill credit
as a melee kill. In particular, a player wearing the ring of soul trapping
can capture Thokk's soul this way and trade it to Hela for Balder's release
([#137](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/137)).
When a returning ray kills on impact, the reflector earns the kill
and its XP once, including when the shooter dies. A previous hit does
not entitle another attacker to the reward. A surviving target, including
one saved by Second Life, gives no kill credit. This rule leaves delayed
effects and direct elemental XP unchanged.

**Soul trapping.** A worn ring captures each eligible human or ordinary
creature that dies on the wearer’s current map, including deaths caused
by companions, enemies and hazards. Deaths on other maps, the wearer’s
own death and Hela’s special quest event do not fill the ring. The ring
changes the soul it holds independently of who earns experience.

Thokk is the exception to immediate replacement. Once captured, her
soul survives the rest of the action, forced turns and reloads until
the hero can choose an action. **Remove the ring as that next action**
to keep her soul safe. Waiting or acting with the ring still on lets
the next eligible death replace her. Reversing two targets in the same
beam can no longer cost the player Balder’s release.

The Strategy Guide describes the three defenses on printed page 3 and
the wand on page 35. The [DOS manual](ragnarok_dos_manual.txt) describes
ray resistance and the Reflect spell. The [encounter tests](../project/NWR.Tests/Quests/DeathRayQuestTests.cs)
check the C# behavior on the validation branch.

### Amulet of Quickening [#94](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/94)

Each amulet grants its full speed bonus for 300 turns of wear. Taking it off pauses the count. Putting it back on resumes it, even after saving and loading. Its glow begins to fade after 225 turns, and a faint eye appears after 285. At 300 turns the amulet becomes an Eye of Sertrud and stays around the wearer’s neck. Only its own speed bonus ends. The Eye works in the sacred pits of Grynr.

### Vertical digging [#117](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/117)

Use a pick axe or Wand of Tunneling and choose Up or Down to open a passage between connected levels. Digging is possible between the mapped part of Midgard and the caves, and between adjoining cave levels, including the Temple and Crypt. The Bazaar and isolated realms remain sealed. Digging preserves existing entrances.

A wand opens the passage in one turn for one charge. A pick starts at 10–20 turns. Strength of at least 20 saves one turn and Strength of at least 30 saves two, with a minimum of ten turns. Only Strength on the first swing counts. Other creatures and the world keep acting while you dig. Press Escape to pause. Nearby danger, injury, movement, loss of the pick or loss of control also pauses work. Return to the same tile and dig in the same direction to resume, even after a reload. If the ground or the landing changes, you may need to start again.

Opening a hole leaves you in place. Anyone can descend. The game warns before you go down without a way to climb back. To climb, fly, levitate or carry Lazlul’s rope outside a bag. The rope is reusable. If no safe landing is available, you stay where you are.

### Shopping on credit [#116](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/116) and [#157](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/157)

While you owe a shop money and remain inside, the doors stay closed. A returning trader can enter, but the doors close again before your next move. You can still escape by other means. The trader’s steps leave any breach alone. You still owe the money and the trader can pursue you until you pay.

### Ragnarök in Valhalla [#115](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/115)

Once Ragnarök begins, the battle on Vigrid continues while you are in Valhalla. Time Stop affects your current field. It pauses the battle only while you are on Vigrid.

### Invulnerability and Hill Giant Crush [#106](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/106)

Crush is a physical attack. While Invulnerability is active, Crush deals no damage and leaves Second Life available. The protection timer runs normally. Fever and unrelated hazards keep their existing effects.

### Transformation potions [#102](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/102)

Drinking a potion gives the hero a random form from a selection of powerful creatures. The hero gains the form’s physical attributes, powers and defenses while keeping earned experience, learned skills, companions and quest progress. Another potion rolls a different eligible form if one is available. A Wand of Restoration returns the hero to their original form, even after several changes and a reload.

Preparation matters because the new body may be unable to carry everything.

- Items set down beforehand stay where the hero left them.
- Compatible gear stays equipped. Incompatible gear falls to the ground and stops granting its bonuses. Curses persist.
- A form that can carry the backpack keeps it. Otherwise the pack drops with its contents intact.
- An Ice Dragon can use a **wielded Wand of Restoration** and drink another Transformation potion on its tile. The hero needs a charged Wand of Restoration in the left hand to become an Ice Dragon. The potion excludes this form while sailing or underwater. Restoring the hero costs one charge.

Changing shape never destroys gear or severs fingers. Dropped items remain part of the world. The hero must return and pick them up, even after restoration.

### The last Grynr pit [#110](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/110)

Trap Generation can replace any sacred pit. Replacing two pits still lets the hero summon Mjollnir with three Eyes of Sertrud. If a trap covers the last open pit, the game gives one hint.

> A faint glow shines beneath the newly formed trap.

Clearing that trap reveals the pit again, even after a reload. Recovery requires no extra rare item. The hero must still place an Eye in the final pit to summon the hammer. This keeps the shortcut available without permanently blocking the quest.

### Automatic movement over open space [#96](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/96)

When the game chooses a grounded hero’s steps, it takes a safe route around lethal space or stops if none exists. This applies during Insanity, which retains its other dangers. A deliberate manual step into space can still be fatal. Flying heroes can cross safely.

### Starting wand charges [#97](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/97)

New Sages and Conjurers keep the charges rolled for their random starting wands. An explicitly empty wand still starts empty. Existing saves keep their original charges.

### Armor training [#60](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/60)

The defender’s armor skill reduces melee and projectile damage by one tenth of the skill, rounded to the nearest whole point. Damage cannot fall below zero. For example, 50 points of Heavy Armor reduce a 20-point hit to 15 before other effects apply.
