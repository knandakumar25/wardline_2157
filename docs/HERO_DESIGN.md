# Hero design

Approved by the owner on 2027-01-02. **Built so far: Kaito's combat kit in the 3D missions** (combo, Draw Cut, perfect parry, Flash, Blade Wave, Ancestral Strike, both passives). Not built: Kaito's Memory Read and upgrades, guard breaking (no enemy guards yet), the other five kits and every look. All numbers are starting values that have not been playtested. The 3D models now in the game are placeholders.

## Open risks

- Touch has seven buttons (attack, dodge, three skills, ultimate, swap); it needs a trial on an iPhone.
- Build Kaito's kit first and judge it before the other five.
- Sentries and bosses will need retuning for the shorter cooldowns.
- The cultural details are suggestions; have someone who knows each culture check the final art.

## Shared kit

| Slot | Keyboard / pad | Touch | Notes |
|---|---|---|---|
| Light attack (3-hit combo) | F or left click / B | Tap attack | Exists, combo is new |
| Heavy attack | Right click / X | Hold attack | New; breaks guards |
| Jump | Space / A | Button | Built 2027-01-02, all heroes, missions and open world |
| Dodge | V / right bumper | Button | Exists |
| Ground pound | Dodge while in the air | Dodge button | Built 2027-01-02, all heroes |
| Skill 1: signature | Q / LB | Button | Exists; still the only key to its barrier |
| Skill 2 | R / RT | Button | Today's special |
| Skill 3 | C / LT | Button | New |
| Ultimate | G / right stick click | Button, lit when full | New; charges from damage dealt and taken |
| Swap | Tab / Y | Portrait | Exists |

- Cooldowns are short: 3 to 8 seconds, against today's 12-second special. Each skill has its own, per hero, and it starts when the effect ends, so walls, buffs and decoys cannot be kept up without a gap.
- Signature skills (Skill 1) drop to about 1 to 1.5 seconds (today 2 to 3; Oceanus's bolt stays at 0.3). Bulwark keeps a 2-second gap.
- Ultimates fill in about 30 seconds of steady fighting.
- Two passives each: one available at recruitment, one unlocked two missions later.
- Three upgrades each, bought with one point per cleared mission.
- Online co-op and two-player keep the same slots. The open world uses pad X for the bike, so heavy attack there needs another binding.

## Look rules

- Adult proportions, clean shapes, about 7 heads tall, no fine detail that vanishes from the overhead camera.
- Each hero must be identifiable from above by three things: colour (already set in `OperativeProfile.cs`), head or shoulder shape, and weapon.
- Dark suit base, theme colour as light strips (roughly 15% of the surface).

## The six

### Cyber Shogun: Kaito Kurogane (cyan) — duelist
**Look:** Lean, medium height. Short layered armour skirt and one large left shoulder plate, open face with a thin visor band, hair tied high. Charcoal with cyan edges. **Weapon:** the Data-Blade, a long single-edged sword with a glowing spine.
- **Heavy:** Draw Cut. Sheathe, then one wide fast cut.
- **1 Kinetic Parry:** turns shots back. A perfect parry staggers nearby enemies.
- **2 Shogun's Flash** (5 s): long rush cutting everything on the line.
- **3 Blade Wave** (3 s): a flying crescent that passes through enemies.
- **Ultimate, Ancestral Strike:** time slows, then up to eight marked targets are cut at once.
- **Passives:** *Discipline*: each perfect parry raises damage 10%, up to 50%. *Last Stand*: below 25% health, parry window doubles.
- **Unique: Memory Read.** The Data-Blade reveals erased records, hidden caches and weak points.
- **Upgrades:** Flash has two charges; Blade Wave returns; reflected shots explode.

### Surya Prime: Arjun Varma (gold) — bulwark
**Look:** Tall and broad. Layered ivory and gold plate, a circular sun disc on the back that opens when charged, short beard. **Weapon:** long spear and a forearm shield projector.
- **Heavy:** Sun Lance. A charged thrust that pierces a whole line.
- **1 Solar Shield Bash / Bulwark:** absorbs everything, burns what is close.
- **2 Aegis of the Sun** (6 s): wide solar blast, shield stays up.
- **3 Dawn Wall** (7 s): plants a barrier that blocks shots for 5 s; allies fire out through it.
- **Ultimate, High Noon:** a column of light follows Arjun for 6 s, burning enemies and restoring the squad's shields.
- **Passives:** *Stored Light*: damage absorbed adds to the next heavy. *Steadfast*: cannot be knocked down.
- **Unique: Solar Charge.** Powers dead machinery, lifts and doors.
- **Upgrades:** Dawn Wall reflects; High Noon revives a fallen ally; spear can be thrown.

### Oceanus: Kiana Vaea (sea green) — controller
**Look:** Athletic, strong shoulders. Sleeveless pressure suit, a segmented water tank along the spine feeding two forearm emitters, long braid. Original wave geometry on the suit, not real tatau. **Weapon:** short blade and water emitters.
- **Heavy:** Breaker. A water hammer that knocks back.
- **1 Tidal Torrent:** water bolt; douses fires, shorts electronics.
- **2 Maelstrom Vortex** (6 s): a whirlpool drags enemies in.
- **3 Tide Mend** (8 s): a pool that restores health to anyone standing in it.
- **Ultimate, The Tide Rises:** a wall of water sweeps the screen, clears shots and soaks every enemy.
- **Passives:** *Undertow*: soaked enemies move 25% slower. *Flow*: shield refills while moving.
- **Unique: Conduction.** Soaked enemies take double from electric and magnetic hits, so swapping to Tariq pays off.
- **Upgrades:** longer vortex; bolt chains to a second target; Tide Mend follows the squad.

### Mirage Blade: Zayd Al-Mansoor (green) — assassin
**Look:** Slim, the smallest silhouette. Deep hood and a half-mask, a split short cloak that breaks into light fragments when moving. **Weapon:** twin phase daggers.
- **Heavy:** Backstab. Large damage from behind.
- **1 Phase Blink:** passes through hazards and cuts on the way.
- **2 Holographic Decoy** (6 s): enemies shoot the copy.
- **3 Veil** (7 s): unseen for 4 s; the first strike out of it is doubled.
- **Ultimate, Thousand Ghosts:** five copies attack different targets for 5 s.
- **Passives:** *Ghost Signature*: cameras and sentries notice later. *Momentum*: a defeat refunds half of Blink.
- **Unique: Intrude.** From Veil, turns one sentry to the squad's side for 10 s.
- **Upgrades:** decoy explodes; two Blink charges; Veil hides the co-op partner.

### Apex Titan: King Tariq Nzinga (violet) — juggernaut
**Look:** The largest. Massive gauntlets, high collar, a floating ring of plates behind the shoulders that shows the magnetic field. Royal pattern woven into a short mantle, original design. **Weapon:** gauntlets and a tower shield.
- **Heavy:** Anvil. A two-hand ground strike.
- **1 Tectonic Slam:** shockwave; breaks walls.
- **2 Magnetic Tether** (6 s): hauls distant enemies in.
- **3 Polarity Shield** (6 s): catches shots in orbit, then fires them all back.
- **Ultimate, Crown of Iron:** rips armour from every enemy in range and hurls it at them; armoured enemies stay stripped.
- **Passives:** *The Wall*: allies behind Tariq take 30% less. *Unmovable*: no knockback.
- **Unique: Lift.** Moves heavy metal: clears blocked routes, throws wrecked cars.
- **Upgrades:** Slam leaves a stun field; larger Tether; stripped armour becomes squad shield.

### Aura Phoenicia: Maya Khoury (pink) — area support
**Look:** Tall and light on her feet. Long split coat with prism panels that catch colour, over-ear resonators, short asymmetric hair. **Weapon:** no blade; a resonator gauntlet and two floating prisms.
- **Heavy:** Crescendo. Hold to widen the sound wave.
- **1 Harmonic Pulse:** shatters resonant barriers and pushes enemies away.
- **2 Prism Reverberation** (6 s): three expanding waves.
- **3 Anthem** (8 s): squad moves and attacks 25% faster for 6 s.
- **Ultimate, Free City:** every tower and drone in range goes silent and enemies are stunned for 4 s.
- **Passives:** *Rhythm*: attacks timed to the beat of the music deal 25% more. *Echo*: the last skill repeats at 30% strength, once per 10 s.
- **Unique: Broadcast.** Takes over speakers and comm-towers to lure patrols or cancel reinforcements.
- **Upgrades:** wider pulse; Anthem also heals; prisms shoot independently.
