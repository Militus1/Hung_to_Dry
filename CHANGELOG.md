# Changelog

## 1.25.4

- **Bob's friend** no longer pops up the moment you name him. He has to meet her first.

<details>
<summary>🕷️ Spoilers: full details</summary>

**Fixes**

- Naming your jumping spider no longer makes a second one appear beside it.

**Changes**

- **Bob finds his friend by dancing.** When Bob dances his court dance for a wild jumping spider on a moon, she goes home with him, and the chat says he has made a friend. Your save remembers her.
- If he has met nobody after three moons, a wild one walks up to him outside, so they still meet and dance.
- If she dies, he can meet another from the next moon.
- A save where Bob already had a name keeps the friend it has.

</details>

## 1.25.3

- **Venom build-up** is now on by default. If your config still had it off, the update switches it on once; turn `VenomBuildUp` off again and it stays off.
- **Small fixes** to webs and to the spiders that live in burrows.

<details>
<summary>⚠ Spoilers: full details</summary>

**Changes and fixes**

- **Bunker spiders** now come after you when you touch one of their webs, however far away it is. They still need a way to walk to you.
- **Trapdoor spider:** its trip lines reach the lid again when you raise their range.
- **Tarantula:** you can no longer scan it while it hides in its burrow.

</details>

## 1.25.2

**Orb weaver**

- **Orb weavers** now hunt by sound and movement. Crouch and stay quiet to get past their webs, but don't stay under one too long. Touching the web still sets them off.
- **The orb weaver** no longer bites first. It lands, closes its legs round you and yanks you up, so move while its legs are still reaching.
- **The orb weaver** now stops at catwalks and rails on its way down and climbs back up, instead of passing through them.

**Fixes**

- **Shut facility doors** now stop the bunker spider grabbing you after you collapse, the ceiling spider dropping on you, and Bob's web shot.
- **Bunker spiders and tarantulas** now notice other players sprinting near them, not just the host, and no longer miss a full-speed sprint.
- **Spider burrows** no longer appear underneath buildings or other roofs.
- **A wrapped player** the game fails to kill now gets a second try, and if that fails too they can struggle free.

## 1.25.1

**Orb weaver fixes**

- **The orb weaver** can no longer grab you through walls, shut doors, floors or ceilings. It still follows you while it gets ready up at its web, but once it starts down its line it stays on that spot, so get out from under it.

## 1.25.0

- **Bunker spiders** size up your crew before they bite: on your own you get venom, with company they may just hurt you.
- **The orb weaver** has a new way of catching you, and follows you if you walk under its web. Get out of there quickly.
- **Bob**, the named jumping spider, keeps up with you inside the facility and comes back to the ship when you sound the horn. He takes naps and gets up to mischief.
- **Bob** gets cold in the snow. If you get the warning, help him warm up.
- **Bob** has a friend who tags along.
- **Trapdoor spider:** it can have several lids, and its burrow is much harder to spot.
- **Fixes and smoother movement** for the spiders and rescues.
- **Hard mode** (off by default): a harder game, switched on with `HardMode`.
- **Problem messages:** the mod now tells you when part of it is not working. Setting: `ShowProblemMessages` (on by default).

**Check before you play**

- **New defaults:** `VenomReachMeters` is 40 (was 15), `VenomSpiderSlowPercent` is 20 (was 50) and `BurrowMinDistanceMeters` is 25 (was 15). If you had the old venom values, they are moved once.

<details>
<summary>⚠ Spoilers: full details</summary>

<details>
<summary>Venom and bites</summary>

- A bunker spider now picks its bite by how many living, unwrapped crew are near it: venom for a player on their own, a coin toss with two, only damage bites with three or more. Setting: `VenomByCrew` (on by default), set by the host. The distance and the chances have their own settings.
- If it venoms one of you with a friend nearby, it goes for the friend with damage bites, then comes back to wrap the first.
- A spider comes for a collapsed, poisoned player from up to 40 m of walking (was 15), and a biting bunker spider slows by 20% (was 50%).
- The Tarantula Wolf Spider has its own slowdown after a bite, `TarantulaVenomSlowPercent` (50, the same as before).

</details>

<details>
<summary>Orb weaver</summary>

- It now closes its legs round you and yanks you straight up to its web, in place of the tug of war.
- Its drop follows someone walking under the web. Sprint, or get out from under it.
- Where no room is tall enough for a web, as in mansions, webs now hang in lower rooms, at least 4 m up.

</details>

<details>
<summary>Bob, warmth and the cold</summary>

- With his den or hammock finished, Bob drags a loose apparatus beside it and warms himself by it, sometimes curled up against it. Setting: `PetDragsApparatus` (on by default).
- In snow Bob can get too cold. The crew is warned and he heads for the ship or indoors. If he can't make it he curls up until someone picks him up (E). A hairdryer or the apparatus warms him, and a thrown toy only wins while he is just a little cold. Part of `JumpingSpiderWeatherMoods` (on by default).
- His friend shivers in the cold too and curls up beside him.
- While Bob is sulking he may web a piece of scrap to the ship floor. Hold interact to tear it free. Part of `JumpingSpiderMischief`.

</details>

<details>
<summary>Other mods and play stats</summary>

- With CeilingLurkers installed, its monsters leave wrapped (and just-freed) players alone.
- With Diversity installed, its Walker and Watcher leave wrapped players alone.
- If you chose to send anonymous play stats, a few new orb weaver counts are sent, and summaries the receiver refused before are sent once more.

</details>

<details>
<summary>Venom build-up (off by default)</summary>

- New setting `VenomBuildUp`: a bunker spider starts full, and its bite poisons and wraps you. Then its fangs are dry for a while and its bite only hurts, for 30 damage. See also `VenomSpentBiteDamage`, `VenomRefillSeconds` and `VenomStartPercent`.

</details>

<details>
<summary>Hard mode (off by default)</summary>

- New setting `HardMode`, set by the host: bunker spiders run out of venom, and while one's fangs are dry its bite does 90, the game's own spider damage. It does not change your other settings.
- In Hard mode a hung victim also dies after 30 seconds, cutting someone down by hand takes 8, a rescued player is safe for only 5, the Tarantula Wolf Spider hunts from 3 PM, and a spider comes for a poisoned player from any distance.

</details>

<details>
<summary>Tarantula Wolf Spider</summary>

- Shine a torch in its face and it flinches and covers its eyes.
- Each hit while it is carrying someone loosens its hold.
- Someone it is holding struggles harder when a crewmate is close.
- It waits under the ship's railing for its eyes to adjust to the lights before boarding.

</details>

<details>
<summary>Bob and wild jumping spiders</summary>

- Bob comes running back to the ship when you sound the horn, unless he is riding a head or curled up with cold. Setting: `PetAnswersShipHorn` (on by default).
- Bob sometimes brings a catch home, or leaves one at his favourite's feet. Setting: `JumpingSpiderBringsCatches` (on by default; off with SellBodiesFixed installed).
- Bob can be mischievous, and pets, treats and telling him off change how he behaves. Setting: `JumpingSpiderMischief` (on by default).
- Bob naps on the bunk bed, under the desk in his den, or on top of the cupboard.
- Bob's friend is a female jumping spider, a little bigger than him, on moons and aboard the ship. Setting: `CompanionJumper` (on by default).
- Trapdoor spiders can travel underground between lids (`TrapdoorSpiderLids`), can't be scanned while inside, and dig beside the ways you actually walk, in new places each landing (`TrapdoorRouteSpots`, on by default).
- When the player Bob is with goes through the main entrance or a fire exit, he goes too, both ways, whatever he was up to. Only helping someone in danger, hauling a body up out of a pit or guarding it, the ship's horn or running home to the ship comes first. He stays in with a guarded body even after the rest of the crew has left; sound the horn to call him out, and if the ship takes off he slips out and catches it. If he falls too far behind, he catches up through the door. Setting: `PetFollowsIntoFacility` (on by default).
- When you point at Bob, he steps to one side and raises a front leg out to your finger, so it no longer crosses his face, and his foot now meets your fingertip.
- Bob no longer throws his line to someone who is only wading. He waits until your head has been under water for about 3 seconds.
- Bob no longer leaves you to drown on his line when you go under right beside him.
- Bob now finds dry ground when you go under in deep water, such as March's ponds, and throws from the bank.
- If something solid stops Bob from pulling you out of the water, he walks round with his line still out and pulls from another side.
- When you carry Bob aboard with time left in the day, he goes out again soon after you do, instead of staying in until the next moon. From 6 PM he stays in.
- Bob no longer opens facility doors while he is sitting on your head.
- Bob can save you from a death pit: riding your head, he leaps to the ledge and hauls you up on a silk line, then needs a long rest. Carry too much and the line snaps. Settings: `JumpingSpiderSafetyLine` (on by default), `SafetyLineMaxLb`.
- Bob weaves stronger safety lines with practice: three strands at first, up to five. Pit saves teach him the most.
- Bob can bring a dead crewmate's body up out of a facility pit on a silk line, and then stays with it. New setting `JumpingSpiderPitHoist` (on by default).
- Bob no longer gets stuck in the facility when a storm, meteor shower or tornado starts outside. He runs for the ship once he is out.
- Bob comes down off the ship's roof in a meteor shower or tornado, and stays off it until it has passed.
- Bob no longer freezes on his way back with something for his den when there is no way to walk home. He leaps back to ground he can walk home from.
- While Bob rides on your head, he may put a leg across your view, hold his legs there or drum on your helmet. Look quickly left and right a few times and he moves them. He stops as soon as a monster comes close.
- Bob watches the ship's radar while the crew is out, and takes it hard when a crewmate dies on screen. Setting: `PetWatchesRadar` (on by default).
- Bob chases torch and laser pointer spots: stand still near him and move the spot about, and he stalks it and pounces. Setting: `PetChasesLight` (on by default).
- Indoors, Bob stops and stares toward a monster nobody has in view yet, and gets low if it is close. Setting: `PetListens` (on by default).
- On snowy moons Bob shivers, huddles and climbs onto your shoulders. In the rain he stops for a drink from a droplet. Setting: `JumpingSpiderWeatherMoods` (on by default).
- Bob's friend keeps close to him but has a mind of her own. While he potters about she wanders off for a bit, and when she follows him somewhere she leaps the gaps herself. If she is killed, another turns up on the next moon.
- Bob now goes for a tarantula's front legs when he fights it.
- While Bob sits on your head you can now pet him: press P (you can rebind it in the controls settings).
- Bob learns faster from what you do, and what happens to you, while he is riding on your head. Setting: `PetRidingLearnRate` (2 by default).
- The feelers (palps) of Bob and the other jumping spiders stay full size while they ride a head. Only the player being ridden has them hidden, so they stay out of the view.
- Jumping spiders no longer hop on to a player who is down and crawling (with Injury Overhaul), and get off if the player they are riding goes down.
- When Bob stays on a crawling player to keep a web spider away from them, he now sits on their back instead of their head, with his abdomen held level.
- Bob now sees the Tarantula Wolf Spider as a danger while he carries a hurt player: he waits for it to go or leaps around it.
- Bob no longer throws his net at coil-heads. Only players can hold them back.
- An orb weaver that Bob has warded off once goes back to hunting the rest of the crew, instead of resting for as long as he is near.
- If Bob can't get through a door he follows you to, he stays where he is and tries again, instead of losing track of whether he is inside.
- If the player Bob rides is wrapped or goes down inside the facility, he hops off beside them instead of ending up outside. He then keeps with the crew.
- Bob's silk line no longer stays on your screen when he is called away while pulling someone out of the water.
- When the ship leaves, Bob hops or walks back to his corner instead of being there in an instant.
- Bob now notices who runs into the ship while he is aboard.
- When one player is too weak to have Bob's first aid taken off, you are no longer refused for the next player as well.

</details>

<details>
<summary>Fixes</summary>

**Spider fixes**

- The mod's spiders (tarantula, trapdoor, orb weaver, ogre-faced, jumping spiders and Bob) now shake while a zap gun or stun grenade has them stunned, like the bunker spider does.
- The trapdoor spider's lids now avoid ground that drops away under them, which left a gap that gave the burrow away.
- Trapdoor and tarantula burrows, and the trapdoor spider's extra lids, are kept 25 m or more apart, so you no longer find several in one glance. A moon with little room gets fewer.
- A bunker spider carrying a player no longer gets stuck at a small step, or on the way to the wall it wants to hang them on.
- A stunned bunker spider now stays put until the stun wears off, and no longer grabs a venomed player from several metres away.
- Spiders that wait see-through keep fading properly after you leave a round and start another.
- At night, a torch in the Tarantula Wolf Spider's eyes now makes it let go of a player it is carrying aboard the ship too, and its eyes shine in torchlight.
- A dead Tarantula Wolf Spider no longer ends up on top of a rock or ledge above it.
- Hitting or stunning the ogre-faced spider while it climbs back up now stops its net from catching anyone.
- The ogre-faced spider now gives a warning before it drops: a quiet creak, and its net shivers.
- The ogre-faced spider's net comes off when another spider grabs or wraps the player in it, and a player who leaves while netted can be netted again when they come back.
- Teammates now always see the prompt to tear the ogre-faced spider's net off someone.
- Orb weaver webs are no longer missing when you land on the same moon with the same layout twice in a row.
- A bunker spider no longer stands for ever holding the body of a player who died some other way while it was chasing them.
- Orb weavers and stalking spiders no longer grab a player another spider is already wrestling with.
- A stalking spider no longer pulls at or grabs someone sitting in a Company Cruiser.
- A player killed by something else while wrapped, then revived mid-round by another mod, can move and look again.

**Smoother movement**

- Bunker and tree spiders no longer flicker between see-through and solid. One killed upside down rolls over as it falls, a broken web line goes slack and drops, and a wrapped body eases into and out of its spin.
- Tarantula Wolf Spider: it slides to a stop when it rears up from a run, strikes with its front legs as it bites, draws its victim to its mouth, jerks when hit and sags when stunned. A leap that is cut short comes down over a moment, and it sinks to the ground when it dies.
- Trapdoor spider: smoother legs and lid when it drags you under, is hit or dies, and its legs hold you properly when it catches you from far out.
- Orb weaver: its body and legs no longer snap between poses. It curls up when it is hit and grips its silk line as it climbs and drops.
- Orb weaver: stunned or knocked off its web, it now drops on its line, lands on its belly and draws its legs up round itself, instead of floating with all its feet pulled to one point.
- Orb weaver webs now have silk-wrapped bundles of different sizes hanging in and around them. Just for looks.
- Ogre-faced spider: it speeds up and slows down as it crawls, faces the way it is going, and reacts when hit or stunned. Its net fades or tears apart instead of vanishing.
- Jumping spiders: smoother turns and leaps off a wall. They flinch when hit, draw their legs in when stunned, roll over when they die, and Bob uses his front feet when he gives first aid. Prey that falls from their jaws drops to the ground.

**Bestiary**

- The spiders' bestiary entries now hint at how to deal with them instead of telling you.

**Other fixes**

- A player who is teleported away from a spider's tug of war is now free.
- The antidote now also works if the spider that bit you has died, and that spider's venom no longer ends your cocoon a few seconds after you are wrapped.
- A wrapped player whose death the game refuses now always gets their camera back and is freed.
- A player just freed from a cocoon can hold a coil-head still by looking at it, even while monsters still ignore them.
- Error lines in the log now start with a code such as `[HTD-E019]`. If you chose to send anonymous play stats, that code is sent too, and so is the place in the mod's code and the type of any error the mod caught by itself. The error text is never sent.

**Testing keys**

- With `EnableDebugSpawnKey` on, Numpad0 makes Bob, the named jumping spider, hop on to your head, and off again. Setting: `DebugBobRideKey`.

</details>

</details>

## 1.24.0

- **Bob** follows you into the facility, pulls drowning players out of the water, and learns by watching you.
- **The Tarantula Wolf Spider** can come aboard the ship.
- **The trapdoor spider** feels footsteps on its silk.
- **Wild jumping spiders** no longer wave at you or dance with you. Bob still does.
- **Venom** slows your walk. The ship's store sells an antidote (needs the DawnLib mod).
- **Rescues:** you see who is cutting you down, and how long a wrapped crewmate has left.
- **Fixes** for every spider and for the thieves, and joining someone else's lobby no longer replaces your own look and sound settings.

**Check before you play**

- **If Bob tries to move you** and you'd rather stay put, press jump.
- **Old defaults in your config file are updated once:** `OwnTrapdoorSpider` goes on, `TrapdoorNoSpawnWeather` adds Hurricane, `CarryTimeoutSeconds` goes from 30 to 20, and the testing keys move to the keypad. If you want an old value back, set it again and it stays.
- **Removed settings:** `StaysAfterChase`, `NoBlackoutOnBrackenKill`, `OrbSnatchMeters`, `OrbUnwatchedSeconds` and the thieves' fine-tuning numbers.
- **Play stats:** if you said Yes before, the main menu may ask you once more.
- **Going back to an older version** loses Bob's den in that save.

<details>
<summary>⚠ Spoilers: full details</summary>

<details>
<summary>Bob, your named jumping spider</summary>

- **Bob follows you into the facility.** Your named jumping spider no longer waits outside: when the whole crew is inside, or someone walks in close to him, he goes in after you through the main entrance or a fire exit, keeps close even when you sprint, and comes back out once nobody is left inside. He can still ride in on a head. If the ship leaves while he is in there, he is left behind. Setting: `PetFollowsIntoFacility` (on by default).
- **Bob learns.** Your named jumping spider learns by watching his crew, and picks up new habits the longer he is with you. A new pet starts from scratch. Type `bob` at the ship's terminal to see how he is getting on.
- **Bob and hurt players (needs the Injury Overhaul mod).** When a crew member is hurt, your named jumping spider goes to them and stands guard. What more he does for them is something he grows into. If he wants to move you and you'd rather stay put, press jump. Without Injury Overhaul none of this happens. Settings: `PetMedic` and the `PetMedic...` keys.
- **Bob rescues drowning players.** Your named jumping spider now pulls drowning players out of the water: within 20 m it runs to dry ground, throws a web lasso and pulls them out (their air is held full while it pulls). It covers any water that drowns and quicksand, tries three times, and skips cocooned players. Setting: `JumpingSpiderLasso` (on by default).
- **Bob frees anyone from a tarantula.** Outdoors, your named jumping spider runs in to fight a tarantula that has caught any player within 15 m, not only his favourite. His favourite still comes first.
- **Bob warns you about a feiopar.** When a feiopar is stalking you, your named jumping spider turns to face it, rears up and points at it, and hisses a warning. He only warns his favourite.
- **Bob guards your head from the web spiders.** While your named jumping spider is riding on your head, the orb weaver will not grab you and the ogre-faced spider's net will not land on you. When an orb weaver would have struck, Bob leaps off, hisses at it, and hops back onto your head. Where there is no floor close by (a catwalk), he hisses from your head instead.
- **Bob stays on your head under a web.** While your named jumping spider rides on your head and you are under an orb weaver's sheet or an ogre-faced spider's net, he stays on.
- **Bob reels himself up.** Your named jumping spider now shoots a line of silk at a spot a leap cannot reach (a wall or ledge too high, a gap too wide, a roof edge), is pulled along it in about a second and lands or perches as usual. Setting: `JumpingSpiderReel` (on by default).
- **Waiting at the door.** The stowed-away jumping spider now heads to the ship door as soon as you pull the lever, and is waiting there when you land.
- **Bob carries things home for his den.** A few times each landing, your named jumping spider carries a leaf, grass stem, twig or pebble home to the ship and adds it to his den (`PetDenTripsPerLanding`, 3 by default, 0 turns the trips off).
- **Bob's den.** It looks better while he builds it (unbroken web threads, proper leaves, no more black hole floating under the desk). He greets you from his den again: with his home under the desk finished, he steps out to the doorway, waves, and backs in. While he sulks he webs his den's doorway shut.
- **Bob sulks when he is kept aboard.** If your named jumping spider wants to go out but a storm, meteor shower or tornado keeps him in for three landings in a row (`PetSulkAfterMoons`), he sulks: drooped at his spot, no greeting or dancing. Taking him out on a later moon, or giving him a treat, cheers him up.
- **Bob's idle moods** now go through one shared picker that looks at the situation: he does not try to leap on a cruiser when none is in reach, is less likely to repeat the move he just made, and after a few plain hops in a row is likelier to try something different. Setting: `JumpingIdleVariety` (on by default; off = the old fixed odds).
- **Bob's palps rest uncrossed** beside his jaws; he still touches the tips together now and then and every second time crosses them.
- **`bob` at the ship's terminal.** Typing `bob` shows your named jumping spider's species, mood, favourite crew member, hat and what he has learnt so far, the same for everyone on the ship. Without a named spider it says so. No setting.

</details>

<details>
<summary>What Bob can learn</summary>

He learns these by watching the crew. Most also come by themselves once he has had enough moons with you.

- **First aid** (with Injury Overhaul). He picks it up in four steps: a rough web patch, then a proper wrap (taught by an ogre-faced spider), then gauze and a bandage (a lost arm or leg gets its stump wrapped first), and at last a tourniquet, once he has wrapped up a few treats and seen someone lose a limb. Then he copies one he sees tied, or works it out after a few moons. Without the sightings it all still comes, just more slowly. The web gives out after a few minutes. With Injury Overhaul 1.8.0 or later his tourniquet is that mod's own: the limb needs a bandage in time or it goes dead, and the bandage he puts over it is a real one that stays. (`PetMedicKnowsAlready`)
- **Taking his first aid off** (with Injury Overhaul). Back in the ship, a crewmate who carries a bandage roll can look at you and hold J (rebindable) to take off what he put on, then bandage you properly. Give him a pet afterwards for the effort.
- **The rescue carry** (with Injury Overhaul). He carries a player who can't walk to the ship on his head. (`PetMedicKnowsAlready`)
- **Digging out burrows.** He helps dig players out of a trapdoor spider's burrow. (`PetLearnsDigging`, `PetDigKnowsAlready`)
- **The net throw.** He throws a net at a monster that is going for the crew, which blinds and slows it for a few seconds. He only learns this from an ogre-faced spider. (`PetNet`, `PetNetKnowsAlready`)
- **Danger spots.** He remembers where the crew died to turrets, mines or burrows, and hisses when someone gets close.
- **Who needs him.** He works out who gets hurt and caught the most, and stays nearer to them.
- **Your habits.** He notices who runs in through the ship doors, who throws the toy and which entrance you use. (`PetLearnsHabits`, `PetHabitFade`)
- **Bringing scrap to the ship.** Pet him for it or give him treats, and after three of those he remembers how for good. (`PetFetchesScrap`)

</details>

<details>
<summary>Wild jumping spiders</summary>

- **Jumping spiders come in colours.** Each wild jumping spider now wears a colouring picked from a few real jumping spiders (regal black, tan, red, zebra grey, orange-spotted, green, golden), the same on every screen. Your named spider keeps the colours he had when he came aboard, for the whole save. `JumperColours` turns it off.
- Jumping spiders now court: a wild one dances at another it meets, and Bob dances for his favourite when they come back aboard.
- Wild jumping spiders no longer wave at you, copy your dance or dance to a boombox. They still stop to look up at you, rear up if you rush them, and court each other.

</details>

<details>
<summary>Tarantula Wolf Spider</summary>

- **Coming aboard.** With the ship doors open, the Tarantula Wolf Spider can now leap the back railing and come inside after a player who is on their own, then carry them out the same way (`TarantulaBoardShip`).
- **The Tarantula Wolf Spider drums before it charges.** It drums its front legs on the ground at its burrow as a warning (`TarantulaDrumSeconds`, 1 second by default, 0 turns it off). A hit that does not badly hurt it ends the drum and it charges at once.
- **Cornered Tarantula Wolf Spiders kick bristles.** A cornered one kicks bristles that smear your visor for a few seconds (`TarantulaBristleSeconds`, `TarantulaBristleRange`).
- **The tarantula slows after it bites,** like the bunker spider, while its victim staggers (same `VenomSpiderSlowPercent` setting).
- **Winter coat.** On snowy moons the Tarantula Wolf Spider grows longer, denser hair (`TarantulaColdHairLength`, `TarantulaColdHairExtra`).

</details>

<details>
<summary>Trapdoor spider and burrows</summary>

- **A hurt trapdoor spider holds its lid shut.** Once you have hurt a trapdoor spider and it has drawn back under its lid, it clamps the lid shut for 25 seconds (`TrapdoorHurtHoldSeconds`): it will not strike or peek, and shovel or weapon blows on the lid do nothing but rattle it, each blow restarting the clock (`TrapdoorHurtHoldsLid`).
- **Trapdoor spider feels footsteps on its silk:** sneaking or standing still on the lines is felt closer in (`TrapdoorFootfalls`).
- **Trapdoor spider settings.** New `TrapdoorSpiderTripLineMeters` (how far its silk trips it) and `TrapdoorRoamWhenNoSpot` (a roaming bunker spider when a moon has no free burrow spot).
- **Burrow spiders keep their distance.** Burrows are now kept apart from each other, whatever kind of spider dug them (new setting `BurrowMinDistanceMeters`, 15 m).

</details>

<details>
<summary>Orb weaver</summary>

- **Orb weaver drop speed.** New setting `OrbDescentSpeed` changes how fast it climbs down on a player (1 by default, 0.25 to 4).
- **Orb weaver webs need height.** A room where the web would hang barely above a catwalk no longer gets one. Setting: `OrbWebHeightOverWalkway` (6 m by default, 0 turns it off).
- **Damp facilities.** Some facilities are damp, and condensation beads on the orb weaver webs so they glint in torchlight. Setting: `OrbWebCondensationChance` (0.4 by default, 0 turns it off).

</details>

<details>
<summary>Ogre-faced spider</summary>

- **The ogre-faced spider's net is darker and looks like web.** The net over a caught player's screen is now a dense sheet of fine tangled silk with a looser mesh at the edges, and it dims with the light in the room, so it no longer flashes bright in the dark.

</details>

<details>
<summary>Bunker spiders and webs</summary>

- **Web vibration sensing.** Bunker spiders now feel footsteps near their webs, and creatures blundering into them: a spider on its rounds, or one sitting on the wall, stops, walks to that web to look, and then goes back to what it was doing. It only alerts the spider; it does not start a chase, and it ignores that web for 45 seconds afterwards (`WebFeelEnabled`, `WebFeelMeters`).
- **Wrapped catch.** A bunker spider that catches a loot bug, snare flea or tulip snake in its web now wraps it in a small cocoon and eats it, instead of leaving the body lying there (`CatchSmallPrey`).
- **Wriggling draws the spider back.** A player hanging alive in the web can wriggle (the struggle key): a few quick presses shake the web and call a free bunker spider back to the cocoon (`StruggleDrawsSpider`, host setting). Spiders waiting on a ceiling or in a burrow are not called.
- **Blue spider blood.** Spiders now bleed blue: the knife spray, and with Injury Overhaul their drips, spurts and floor pools. Players and other monsters still bleed red.

</details>

<details>
<summary>Venom, rescue and your screen</summary>

- **Venom slows your walk.** A bitten player now walks slower and slower while the venom works, from normal speed at the bite to slower right before they collapse (`VenomWalkSlowPercent`, default 50 = half speed, 0 = off). Only the bitten player's own walking changes.
- **Venom is felt.** A bitten player's screen darkens at the edges and the sound muffles as the venom takes hold, and teammates see them tremble and lean forward (`VenomCues`, `VenomTremble`).
- **Shaky hands.** A venomed player cutting a friend down now loses progress every second or so instead of just being slower (`VenomedRescueStagger`; off = the old flat slowdown).
- **Antidote.** The ship's store sells an antidote (`Antidote`, price `AntidotePrice` 60, needs DawnLib). Use it while the venom is working, before you collapse: the venom stops and you are not wrapped. The host's `Antidote` setting decides whether it can be bought and used.
- **Rescue glow.** A freed player glows faintly while they are protected, and sees a countdown (`RescueGlow`).
- **Cutting a dead player's cocoon open** now uses the knife's speed-up and the venom slowdown, the same as cutting a living player down.
- **Rescue and wrap HUD.** While a friend cuts you free you see who it is and how far along they are, and a crewmate hanging in a cocoon shows their name and time left on your screen. In the last 15 seconds your death timer pulses and a heartbeat plays, and a wrap that ends because the round ended fades in from black. Settings in `[Camera]`: `ShowRescueProgress`, `ShowCrewWrapped`, `HangHeartbeat`, `WrapEndFade`, `HudColourBlind`, `HudScale`, `HudTimerHeight`.
- **Wrapped camera.** Press `RecenterKey` (Space) while wrapped to put the camera back behind your cocoon. A gamepad stick, or whatever you bound to Look, now turns the view too.

</details>

<details>
<summary>Thieves (Brackens and loot bugs)</summary>

- **Fewer thieves settings.** The fine-tuning numbers for how a Bracken or loot bug holds a cocoon, and how far off a Bracken hides, are now built in at the same values. Old lines for them are removed from your config file.
- **Removed settings.** `StaysAfterChase` and `NoBlackoutOnBrackenKill` (both `[Bracken]`) are gone: a Bracken that loses its target retreats as in the normal game, and a Bracken kill shows the game's normal death screen. Old config lines are removed.

</details>

<details>
<summary>Other mods</summary>

- **Injury Overhaul support (optional).** If you have the Injury Overhaul mod, the two now work together: a wrapped player can't be picked up and carried, venom damage lands for exactly what it should, other players see a crawling player's legs drag limp, and the crawler's own view stays clear. Bleeding is 80% slower while you are in a cocoon, and blood drips from the cocoon. A player who bleeds out stays hanging until someone cuts them out. Nothing changes without the mod.
- **Injury Overhaul 1.4.0: bleeding monsters.** Your named jumping spider does not bleed. Blows a spider turns aside leave no wound, and a tarantula that bleeds badly goes home to mend. A bleeding wild jumping spider that is left alone lays a patch of webbing over the wound and stops bleeding. A tarantula that makes it back into its burrow stops bleeding there.
- **The Butler sweeps webs.** With the ProperBritishButler mod, his Butler now sweeps the game's spider webs away with his broom when he has nothing else to do, but only while no spider is within 12 m of the web. Settings: `ButlerSweepsWebs` (on by default), `ButlerWebSpiderRange`.
- **Pick which other mods' spiders change.** New setting `OverrideSpiders`: a list of other mods' bunker spider variants that get this mod's behaviour without turning on `BehaviouralOverride` for all of them.
- **For modders.** The jumping spider API (`ApiVersion` 4) has new events: `OnPounce`, `OnPreyCaught` (host only), `OnThreatDisplay`, `OnFetchDelivered` (host only), `OnMourningStarted` and `OnMourningEnded`, plus the queries `IsMourning` and `GetThreatenedPlayer`. See API.md.

</details>

<details>
<summary>Settings, menu and play stats</summary>

- **Host settings are marked.** A setting the host decides for everyone now starts with "Host setting." in the config file and in the LethalConfig menu, so you can tell it from your own personal ones. Advanced settings also carry BepInEx's "Advanced" tag, so the F1 ConfigurationManager menu files them under its "Advanced settings" switch. No value or default changes. The first start rewrites the comment lines of your config file; your values stay as they were.
- **What's new box.** After the mod updates, the main menu shows the changes of the new version once (scroll with the mouse wheel or the up and down keys). OK closes it for that version; "Don't show again" turns it off (`ShowWhatsNew`). A first install shows nothing.
- **Fetch toy and mixed settings.** The fetch toy is now always loaded when DawnLib is installed, so a host and joiner with different `FetchToy` settings no longer end up with different item lists; the setting only decides whether the store sells it, and the host's setting and price apply to everyone.
- **Play stats ask again, once.** If you said Yes before the daily random code was added, the main menu asks you once more, and nothing is sent until you answer. A No stays a No. Summaries now also note whether MoreCompany or BiggerLobby is installed.
- **Settings docs corrected.** `OrbWebMaxWidth` is 40 (was listed as 12) and `OrbWebClearance` is 3 (was 2.4); both were this way in 1.23.0. The testing keys, `DebugKeysNeedShift`, `VerboseLogs`, `LogAllSounds` and `WebEvenIfWatched` now have rows. `OwnTrapdoorSpider` is no longer described as work in progress. `PetHammockAfterMoons` now says what the setting does on the plain ship (a funnel web under the lever desk) as well as in the bigger ships.

</details>

<details>
<summary>Fixes</summary>

**Spider fixes**

- Hitting or stunning an orb weaver while it wraps or carries a player now makes it drop the cocoon, which is let down to hang where the crew can cut it down. The settings `OrbSnatchMeters` and `OrbUnwatchedSeconds`, which did nothing, are gone.
- Bunker spiders no longer pace around and fail to hang a caught player when their chosen spot can't be walked to.
- The bunker spider tries the nearest four trees before dropping a cocoon on the ground, gives up a ceiling climb that never finishes, lets go of a grab whose release never arrives, and a stunned stalking spider stops, along with its web pull. Joining players now see a roaming stalker fade out.
- Trapdoor spiders no longer strike a player in another spider's tug of war or sitting in a Cruiser, strikes from the far end of the trip-lines can hit, and a trapdoor spider killed while it wraps someone frees them.
- Trapdoor spider and tarantula burrows are no longer dug on catwalks, concrete or other built surfaces; they go on natural ground (terrain, dirt, grass, gravel, rock, snow). A trapdoor spider that finds no spot now stops trying every second and tries again every 20 seconds.
- The trapdoor spider's lid and rim now lie along the slope of the ground it is dug into, instead of sitting level.
- Ogre-faced spiders: players who join can hit and scan the spider where it moved to, a hit or stun during the warning or lunge means that attack nets nobody, killing it frees everyone caught in its net, and it no longer strikes through a wall or a shut door.
- The tarantula leaves you alone for a moment after the antidote (while a rescue protects you), keeps wandering at night, and no longer picks up a collapsed player through a floor.
- The orb weaver now moves its legs when it climbs back up its line empty-handed, instead of gliding up stiff.

**Other fixes**

- Joining someone else's lobby no longer replaces your own look and sound settings with the host's, such as spider fur, web look, footstep range and heartbeat volume. This was so in released versions too.
- A Bracken that gave up on a cocoon no longer keeps returning to its lair after that cocoon is gone. A victim who dies while being carried is set down instead of staying on the thief, and thieves no longer keep a hold on a cocoon after passing to another player's game or take a buried victim.
- A wrapped player no longer keeps the cocoon camera into the next landing when the round ended and the game refused their death, or when the body the camera followed was destroyed: the camera lets go.
- A wrapped player whose own timer had not run out can no longer be counted as dead by a rescuer's game that is a little ahead. Only the victim's own game decides that the time ran out; the other games wait for it for up to 20 seconds.
- A player who dies while held or wrapped no longer gets a stuck camera as a spectator.
- With `BehaviouralOverride` off, another mod's spider no longer has its outdoor web changed. If the game's own bunker spider cannot be found, spiders are left alone instead of guessed at. Two bunker spiders backing off from armed players each dodge on their own.
- Changing `BehaviouralOverride` while the ship is in orbit now takes effect on the next landing, instead of needing a game restart. This was so in released versions too.
- Some settings whose default changed in an earlier version stayed at the old value in existing config files. They move to the new default once: the trapdoor spider is switched back on (`OwnTrapdoorSpider`), trapdoor spiders stay away in Hurricane weather too (`TrapdoorNoSpawnWeather`), a stuck carry ends after 20 seconds instead of 30 (`CarryTimeoutSeconds`), and the testing keys are on the keypad. If you wanted an old value, set it again and it stays.
- Play stats now count the ogre-faced spider (how many appeared and who its net caught) and the burrows and webs placed while a level loads. Only players who said Yes send anything.
- Play stats from lobbies using MoreCompany are accepted again.
- Players who join late (with a mod that allows it) now see cocoons that already hang or lie on the ground. A cocoon that is being carried or still being wrapped at that moment isn't shown.
- A wrapped player who is still alive no longer gets Poltergeist's ghost mode, so the ghost camera and its Possess prompt stay off for them. Only a real death turns it on.
- With Injury Overhaul, a player brought back by CPR while wrapped in a cocoon now stays held until someone cuts them down. Before, they could walk off while the cocoon stayed hanging.

</details>

</details>

## 1.23.2
A small fix on 1.23.1.

- **Fixes.** Bob no longer wades into the game's own ponds and lakes. He treats them like flood water: he will not pick a goal or route through them, and if he ends up wet he walks out to dry ground. The ogre-faced spider no longer fills the log with "Failed to create agent because it is not close enough to the NavMesh" warnings when it spawns over a doorway.

## 1.23.1
A small fix on 1.23.0 for the tarantula.

- **Fixes.** The tarantula no longer stands posing at a player who is hitting it with a weapon. Hit it and it fights back for 30 seconds, even if the player is in a group. Only the model sank down the tunnel, so its hitbox stayed at the burrow mouth and could still be hit while it was hidden; the hitbox is now off and every part of the model is hidden while it is down. While it is healing after a retreat it now sinks down the tunnel too, out of sight and reach.

## 1.23.0

- **Ogre-faced spider (new, indoors).** It clings to the ceiling above doorways and in dark corners, drops on its line when you walk under it and stretches a net over your head. You are blinded and start to suffocate until you tear the net off by mashing the struggle key; teammates can help. A hit or a stun while it drops makes it fall back, and killing it frees you. Settings: `OgreSpiders`, `OgreSpidersPerMoon` (2 per moon by default).
- **Tornado Watch support.** Jumping spiders shelter from its tornado (under a roof or clinging under the ship's hull), trapdoor spiders ignore its push, and the tarantula goes home and sinks down its burrow while the tornado is up.
- **Death poses.** Dead spiders no longer sink into the floor or hang in the air. A bunker spider that dies up a ceiling or a tree falls to the floor with its legs folded in; the tarantula, the trapdoor spider, the orb weaver (it tumbles onto its back and curls its legs up) and the jumping spider now all lie on the floor, seen the same by every player.
- **Trapdoor spider is on by default now.** It was off in 1.22.1. New body, a round burrow with a lid that blends into the ground, it peeks and can be stunned, and it grabs a Masked that walks over its lid (`OwnTrapdoorSpider`, `TrapdoorMinimumPerMoon`).
- **Bob has a new face.** Bigger, softer eyes with round highlights, smooth violet-blue jaws and a white moustache band.
- **Funnel web spiders are gone for now.** The `FunnelWebs` and `FunnelWebsPerMoon` settings no longer do anything.
- **README.** New short sections for the trapdoor spider, the orb weaver and the ogre-faced spider.
- **Smaller download.** The spider textures were re-compressed without changing how they look.
- **Also new.** The jumping spider can hunt Explosive Damselflies and web a hoarding bug or snare flea that is going for a player (`JumpingSpiderDamselflies`, `JumpingSpiderWebShot`); `CullHiddenSpiders` saves some frame time; `OrbStuckSeconds` sets how long the orb weaver's web holds someone.
- **Tarantula.** It can now better sense crew members being too noisy near its home, and when too many are near it will retreat deeper into its burrow.
- **Orb weaver.** A snatched player is now stuck to the web in a cocoon until a struggle prompt appears; fill the bar and the cocoon drops on a silk line to just above the floor. The spider's wrap, descent and climb back were reworked (`OrbStuckSeconds`).
- **Fixes.** The camera comes back if the game or another mod (Imperium's god mode, for example) refuses the death when the timer runs out. A hung player carried to a spot with no solid ground no longer falls out of the world and dies of Gravity. Combined and progressing weathers from WeatherTweaks and Combined Weathers Toolkit are read correctly for the jumping spiders and the trapdoor spider.
- **Play stats.** The stats web address changed (the old one stopped working). Same rules as before: nothing is sent unless you said Yes.
- Play stats (only if you said Yes): each daily summary now carries a random code that changes every day, so unique players per day can be counted. It can't be linked from one day to the next, and no Steam ID, name, IP address or hardware detail is sent. The README explains it.

## 1.22.1
A small fix on 1.22.0. The funnel web spider and the own trapdoor spider are still work in progress, so they are now off by default.

- **Work in progress, off by default.** Funnel web spiders (`FunnelWebs`) and the trapdoor spider (`OwnTrapdoorSpider`) no longer spawn unless you turn them on. The tarantula holds every burrow while the trapdoor spider is off. The orb weaver stays on.
- **If you already played 1.22.0,** your config file still says `true` for these two. BepInEx keeps the value you saved, so set `FunnelWebs` and `OwnTrapdoorSpider` to `false` in `BepInEx/config/Militus.HungToDry.cfg` (or in LethalConfig) to turn them off.

## 1.22.0
A bigger update: new spiders, new ways to meet them, and a few fixes.

- **Funnel web spiders.** A spider that lines a tunnel against a facility wall with silk and waits behind a hanging sheet. Brush the sheet and it comes out. Settings: `FunnelWebs`, `FunnelWebsPerMoon`.
- **Own trapdoor spider.** A real burrow spider that waits under a hinged lid and strikes when anything touches the lid's edge. Settings: `OwnTrapdoorSpider`, `TrapdoorSpiderMoons`.
- **Orb weaver.** Hangs webs in the tall rooms and wraps a player in silk. Settings: `OrbWeaverEnabled` and related `OrbWeaver*` settings, and `OrbWebVisibility` for how easy the web is to see.
- **Tarantula Wolf Spider.** It now hunts a player on their own and slinks away from groups (`TarantulaLonersOnly`, `TarantulaGroupRadius`). A player holding a weapon makes it rear up (`TarantulaWeaponFear`, `TarantulaWeaponRange`). It may go for a group later in the day (`TarantulaLateBoldness`). The time it holds a bitten player before it eats them is set by `TarantulaHoldSeconds` and `TarantulaHoldSoloSeconds`.
- **Spider plushie.** A rare scrap, a big two-handed plush of Bob. Squeeze it for a squeak. A jumping spider that sees someone holding one stops and waves. Needs DawnLib. Settings: `SpiderPlushie`, `SpiderPlushieRarity`.
- **Bob.** He looks at cats that meow (`JumpingSpiderCatMeows`, `JumpingSpiderCatCooldown`), glances at scrap, furniture, doors and lights when idle, touches a player's hand with a palp tip now and then, and hisses at a mimic door (`MimicHiss`).
- **Camera.** While you are cocooned the view is fixed; `WrappedLookRange` sets how far the mouse may turn it.
- **Beanie's Enemy Variants.** Its Lepocanth and Oiler leave wrapped players alone.
- **Play stats (optional, off until you say yes).** See the Play stats section in the README. Setting: `Stats > Consent`.
- **Fixes.** The orb weaver stands in a place it can reach on the navmesh, so its web no longer fails on a pit point.

## 1.21.1
A hotfix: the tarantula could pick you out from right across the map.

- It no longer hunts anyone within a flat 70 m. It now sees poorly and goes mostly by vibration: your footsteps through the ground (15 m walking, 30 m sprinting, 3 m crouching, nothing when you stand still), and your voice on the mic (25 m), even through walls.
- It sees movement at 18 m and a player's flashlight at 30 m, with a clear line of sight. A player standing still in the dark is only seen from 4 m.
- Once it is after someone it keeps them to 50 m. A motionless, silent player is treated like a rock while someone else nearby is moving or making noise: it will not go for them. On their own, a still player is still seen from 4 m.
- Known gap: the tarantula doesn't yet walk round a still player, so it can end up walking right beside one.
- New settings: `TarantulaSeeStill`, `TarantulaSeeMoving`, `TarantulaSeeLight`, `TarantulaFeelRange`, `TarantulaHearVoice`, `TarantulaKeepRange`.

## 1.21.0
This one is mostly about a new neighbour. The trapdoor spider is gone and a tarantula has moved in.

**Tarantula Wolf Spider**
- A big, hairy spider of its own, with its own legs, footsteps, roar and scan entry. It sits in the mouth of an open rocky burrow and charges anyone it has watched for too long. Crouching buys you time. From 6 PM it comes out to hunt (`TarantulaHuntHour`).
- It doesn't use silk. It pounces, bites, and drags you home while the venom drops you. Hit it three times, or shine a torch in its eyes at night, and it lets go so someone can pull you out.
- Leave someone there too long and it takes their head. In the last few seconds you can fight it for them, and two people do much better than one.
- Three leaps and it's tired for a bit. Hurt it badly and it flicks you out of the way and goes home to mend.
- Calm eyeless dogs, forest keepers, baboon hawks and feiopars walk round its burrow. If one of them is chasing you, it stays home and hisses.
- Prefer the old trapdoor spider? Turn off `TarantulaReplacesTrapdoor`.

**Jumping spider**
- A new, more detailed model with better eyes. `ClassicLook` puts the old one back, which is also lighter on a slow PC.
- If tulip snakes carry someone off, it goes after them, pulls the snakes off and floats you both down on a web parachute (`JumpingSpiderRescue`).
- There's a plush fly in the ship's store. Throw it and your named one brings it back.
- A wild one that meets a tarantula squares up to it, and your named one steps in if its favourite person is being hunted (`JumperTarantulaFights`).
- It gets out of the way of the drop ship, and leaves hats in your cupboard alone.
- `JumpingSpiderStowawayChance` sets how often one moves into the ship.

**Bunker spiders**
- The venom wears off sooner: about 8 seconds from collapsing to clear eyes (`VenomCollapseSeconds`, `VenomRecoverySeconds`).
- Someone cut out of a cocoon has bits of web stuck to their suit for a minute.

**Playing with other mods**
- LunarConfig: bunker spiders spawn outside again, the jumping spider's spawn weight and Max Count can be changed there, and the toy, hats and dead prey no longer throw errors.
- Natural Selection no longer throws errors or goes after the jumping spider.
- LethalMoose, TempcyGunMod and True Terror Inside leave wrapped players alone.
- ProperBritishButler takes his knife out to cut someone down.
- Suits that replace the whole player model now show a cocoon like everyone else.

**Fixes**
- If a game update breaks one part of the mod, the rest still loads and the log says what failed.
- Settings that no longer do anything are cleared out of your config file.

**For modders**
- The API covers the tarantula too. See [API.md](https://github.com/Militus1/Hung_to_Dry/blob/main/API.md).

## 1.20.0
This one is mostly about the jumping spider. Everyone in the lobby needs 1.20.0.

**Jumping spider**
- You can bring it things now. Once your crew has a spider aboard or has named one, snare fleas, tulip snakes and manticoils you kill leave a body you can carry. Press E on the spider to hand it over (`PreyBodies`). If it's already full, it wraps it up and saves it for later.
- Giving it treats makes it better at fetching. It learns quicker, then remembers overnight, and in the end brings back up to three things a day (`PetTreatsTeach`).
- It makes itself a home. On the normal ship it spins a funnel web under the lever desk and brings in leaves and twigs. With Wider Ship or 2 Story Ship it strings a hammock in a corner (`PetHammockAfterMoons`).
- Crouch and face one and it'll probably climb on your head. Crouch and look down to get it off. Your named one will stay on inside the facility, and stares down a Bracken creeping up behind you. It comes with you through the teleporter too.
- If you die inside while it's riding you, it stays with your body. If nobody else is in there it drags you towards the main entrance, and it jumps onto whoever picks you up.
- Pulling the lever while it's still inside gets you a warning. Pull again and you leave it behind. It'll be waiting next time you land there, in a foul mood, until you've made it up with treats (`PetLeftBehindTreats`).
- Hit it and it holds that against you for a couple of days (`PetGrudgeDays`). You can hold E to say sorry, though not on the same day.
- Your named one sometimes waits by the ship doors and jumps out at whoever runs in (`JumpingSpiderAmbushChance`). Press X to act scared and it's very pleased with itself. You can rebind the key in the game's controls, and the mod now needs InputUtils for it.
- The named one jumps through locust swarms and sometimes comes out with a snack.
- Sideways hops look better, and you get one wave per hello.

**Bunker spiders**
- They eat small things that wander into their webs, like a loot bug backing up or a snare flea that missed (`CatchSmallPrey`).
- There's now a limit on how many webs can pile up in one spot (`NearbyWebLimit`). It also stops Arachnophilia's extra webs filling a room.

**Fixes**
- A spider carrying someone shouldn't get stuck at a closed door or under a shelf any more.
- The jumping spider lands cleanly instead of floating for a moment first.
- A cocoon the Bracken lets go of lies flat instead of standing on its end.
- The jumping spider stays visible while it eats.
- Works better with Arachnophilia: its fake nest bodies now only appear when nobody can see the spot, and a spider carrying a crew member only hangs them on walls close by.
- SpiderPositionFix no longer makes trapdoor, ceiling and tree spiders crawl or glitch for other players.
- The Ship Turret and Utility Drone mods leave jumping spiders alone (`ZapModsSpareJumpers`).

**For modders**
- The API now covers the jumping spider too, with events, hopping it off someone and no-landing zones. See [API.md](https://github.com/Militus1/Hung_to_Dry/blob/main/API.md).

## 1.19.0
Better hanging spots, a new look for the silk, and a public API for other mods. Everyone in the lobby needs 1.19.0.

**Spiders**
- **Away from the door:** a spider no longer hangs its victim right by a doorway, so the crew has to step into the room to cut them down (`HangDoorwayMeters`).
- **Cobweb silk:** hang ropes, shot webs, tree-hang strands and the jumping spider's parachute lines now look like thick, gauzy cobweb, and a hang rope fans out into a few strands at the ceiling (`CobwebSilk`, your own game only).

**Fixes**
- **No more catwalk nests:** spiders no longer nest or hang victims in rooms with catwalks or drops, or in rooms mostly too tall to reach, so cocoons don't end up where nobody can cut them down (`AvoidBadNestRooms`).

**For modders**
- **Public API:** other mods can check whether a player is wrapped, hung, buried or dormant, find their cocoon, cut them down and listen for cocoon events through `HungToDryAPI`. See [API.md](https://github.com/Militus1/Hung_to_Dry/blob/main/API.md).

## 1.18.0
The jumping spider stands its ground, walks on its own feet and gets about in leaps and bounds, and this update closes some holes in how games talk to each other. Everyone in the lobby needs 1.18.0.

**Jumping spider**
- **Threat display:** rush at it alone and it rears up with its front legs high and hisses. Back off and it calms down; keep coming and it lunges at you as a warning. Rush it as a group and it leaps somewhere high to watch you instead (`JumpingSpiderThreatDisplay`). The named spider never does it.
- **Hold a grudge:** ignore its warning and charge again, and it backs off and keeps away from you for a minute. Keep following it and it heads up high.
- **First meeting:** it looks up at someone it hasn't met before but saves the wave for crewmates it already knows.
- **On its own feet:** its body tilts with the ground under its legs and sits on its feet instead of hovering.
- **Leaps and bounds:** it now often strings two to four leaps together to travel somewhere, and sometimes follows a hop with another one.

**Fixes**
- **Safer lobbies:** the host now checks what other players' games send, so a modified game can't wrap, free, move or drop other players.
- **Radar:** the jumping spider shows up on the ship's map (the named spider in yellow), and a wrapped player's dot and the monitor follow their cocoon instead of staying where they were caught.

## 1.17.0
The jumping spider gets about a lot more, thieves think before they steal, and Hung to Dry gets along better with other mods. Everyone in the lobby needs 1.17.0.

**Jumping spider**
- **Meteor showers:** it runs for shelter under the ship, and leaps clear of a meteor coming down near it, even mid-meal.
- **Light on its feet:** it can leap sideways and backwards, and dodges mines, meteors and the Earth Leviathan facing the danger.
- **Minds its neighbours:** it hops out of a loot bug's way, and only worries about monsters on its own side of the doors.
- **Explorer:** it wanders up to the main entrance and fire exits, keeps track of where it has been and heads somewhere new.
- **Roof rider:** it may sit on the roof of the Company Cruiser, or on the ship's roof keeping watch.
- **Bigger ships:** with Wider Ship Mod or 2 Story Ship it finds its way around the new rooms, naps in side rooms, looks out from upstairs and sits by the windows.
- **Snacks:** it also eats snare fleas that end up outdoors (`JumpingSpiderPrey`).
- **Comfort:** each crewmate can comfort it once while it is sad, and it counts toward its favourite (`PetFavouriteComfortCounts`).

**Thieves**
- **Second thoughts:** a Bracken or loot bug that passes on a victim may come back and try again, and gives up and goes home after a few tries (`ThiefRetrySeconds`, `ThiefMaxTries` and more in `[Thieves]`).
- **Eyes, not radar:** thieves notice a victim they can see, not through walls (`ThiefNeedsSight`).
- **Loot bugs get their own settings:** chance, notice range, and whether they drop scrap for a cocoon (`LootBugStealChancePercent`, `LootBugNoticeMeters`, `LootBugDropsScrap`).
- A stolen cocoon now lands in the same spot for everyone.

**Wrapped players**
- **Within reach:** a spider in a very tall room carries its victim somewhere with a lower ceiling before hanging them (`HangMaxCeilingMeters`), and cocoons hang at a steadier height.
- **Left alone:** the Butler, Ghost Girl, Jester, Masked, kidnapper fox, Old Bird and stingrays no longer count or pick a wrapped player. Turrets, explosions, Old Bird stomps and the Earth Leviathan only hurt a wrapped player at the cocoon. A wrapped player can't drown, be run over or be hurt in a Cruiser crash, and can't open doors or use things.
- Getting wrapped closes the terminal and ends a ladder climb.

**Other mods**
- **Other mods' bunker spiders:** turn on `BehaviouralOverride` to have spiders built on the game's own one (such as Boom Variants' Wangerd or Wesley's Infected Bunker Spider) catch and wrap players like ours.
- **Boom Variants:** Velvet's webs don't hold someone who is already wrapped.
- **Fair AI:** its turrets leave wrapped players alone.
- **LethalBots is not supported.**

**Fixes**
- Buried trapdoor spiders no longer look like they're above ground to other players.
- Stunning a stalking spider makes it let go (`TrapdoorStunLetsGo`).
- A spider killed while up a tree, on the ceiling or buried no longer leaves its body hidden or see-through, and a Masked caught in a trapdoor tug of war moves again if the spider dies.
- A player who leaves while wrapped, or while venomed, is cleaned up properly, and old cocoons are forgotten when you leave a lobby.
- Your own config file keeps your values when you play in someone else's lobby.
- Stowaway, pet and festive hat fixes, including after re-hosting.
- **Under the hood:** less reflection and a lot of tidying. Nothing should play any differently.

## 1.16.0
Better manners alongside other mods, plus everything from 1.15.1 (which was only on GitHub). Everyone in the lobby needs 1.16.0.

**Jumping spider**
- **Loyal to the end:** if the crew gets fired, it won't let you go alone (`StowawayRidesOutWhenFired`).
- **Watches its step:** it keeps clear of mines that are about to go off.

**Compatibility with Wesley's mods**
- **The right spider:** with Wesley's Enemy Variants installed, our trapdoor spiders and outdoor spiders are always the real bunker spider.
- **Infected spiders stay as Wesley made them:** they don't wrap, hang or ambush anyone. The jumping spider gives them, and his other nasties, a wide berth.
- **Weather:** with Wesley's Weathers, a Hurricane counts as a storm, Forsaken feels like an eclipse, and there are no trapdoor spiders in a Hurricane (`TrapdoorNoSpawnWeather`). Someone wrapped in a cocoon no longer sets off the Minefield's mines.
- **Bonus:** with Wesley's Enemy Variants installed, a cocoon left behind may hatch something nastier than usual (`AbandonedCocoonInfectedChance`, `AbandonedCocoonInfectedBite`).

**Fixes**
- **Trapdoor spider:** its legs no longer twitch while it has someone buried.
- **Under the hood:** a tidy-up of the code. Nothing should play any differently.

## 1.15.1
A small update. Everyone in the lobby needs 1.15.1.

**Jumping spider**
- **Loyal to the end:** if the crew gets fired, it won't let you go alone (`StowawayRidesOutWhenFired`).

**Fixes**
- **Trapdoor spider:** its legs no longer twitch while it has someone buried.
- **Under the hood:** a tidy-up of the code. Nothing should play any differently.

## 1.15.0
The jumping spider has grown more at home with the crew, and it is the festive season. Everyone in the lobby needs 1.15.0. The festive hats need [DawnLib](https://thunderstore.io/c/lethal-company/p/TeamXiaolan/DawnLib/) (a mod manager installs it for you).

**Jumping spider**
- **One of the crew:** spend enough time with it and it may start to feel like part of the team (`PetFetchesScrap`, `PetFavourite`).
- **Climber:** it takes to walls, power poles and the undersides of walkways now and then (`JumpingSpiderWalls`).
- **Weather-wise:** it has its own ideas about rain, floods and storms.
- **Goes limp:** a jumping spider that is killed tumbles to the ground instead of lying stiff on its back (`JumpingSpiderRagdoll`).
- **Frequent flyer:** it has found a few new ways to get around.

**Festive**
- **Hats:** five little festive hats can turn up as scrap in December (`FestiveHats`). Leave one in the ship and see what happens.

**Fixes**
- **Right way up:** the jumping spider no longer sometimes ends up stuck on its back.

## 1.14.0
The jumping spider has picked up a few new habits. Everyone in the lobby needs 1.14.0.

**Jumping spider**
- **Homebody:** it has taken a liking to the ship (`JumpingSpiderStowaway`).
- **Light on its feet:** it has a few moves of its own, if the mood takes it.
- **Quicker:** its leaps are a lot snappier now, as a jumping spider's should be.
- **Wanders further:** it roams a little further afield between hops.
- **Knows its place:** it is not the biggest thing on the moon, and it knows it.
- **Feels it coming:** it can tell when something is stirring beneath the sand.
- **Holds on tight:** when it rides on your head it now gets a proper grip on you.

**Fixes**
- **Colours:** the jumping spider no longer sometimes looks almost black.

## 1.13.1
Jumping spiders turn up less often. Everyone in the lobby needs 1.13.1.

**Jumping spider**
- **Less of a regular:** jumping spiders are no longer placed on every moon. Each time you land there is a chance they can turn up (`JumpingSpiderChance`, 40%), and then the game spawns them during the day like any other creature (`JumpingSpiderRarity`). `JumpingSpiders` is now the most that can appear in one day.

**Fixes**
- **Quieter log:** the trapdoor spider's "Depth message" lines no longer fill the log; they only appear with `DebugLogging`.

## 1.13.0
The jumping spider is now a creature of its own, and a much friendlier one. Everyone in the lobby needs 1.13.0, and the mod now needs LethalLib.

**Jumping spider**
- **A new creature:** it replaces the jumping spider variant from 1.12.0, with its own model, legs and manners. It does not hunt the crew.
- **Curious:** it comes up to look at you and waves, then waits a while before greeting again.
- **A helpful sort:** walk up to one with a tulip snake on you and it leaps over and picks the snake off. It has to see you from close by, and it leaves a snake alone for the first 15 seconds (`JumpingSpiderSnakeDelay`).
- **Warning only:** hit it and it rears up and lunges at you, stopping short, then backs off. Three hits kill it.
- **Hunter:** when it is hungry it creeps up on manticoils, pounces and eats its catch, and a good meal keeps it content for a while (`JumpingSpiderPrey`, `JumpingSpiderHunger`).
- **Passenger:** now and then it hops on to your head, rides along harmlessly and jumps off again (`JumpingSpiderLatch`).
- **Climber:** it hops about as it roams, and on moons with trees it leaps from trunk to trunk (`JumpingSpiderTrees`).
- **Settings:** `JumpingSpiders` (how many per moon, default 2) keeps your value, as do the other settings named above that 1.12.0 already had. The rest of its jumping spider settings are gone.

**Fixes**
- **First bite:** the brief freeze at your first venomous bite after starting the game is gone.

## 1.12.0
Bunker spiders now fight over Masked enemies, and a cocoon left behind does not stay quiet. Everyone in the lobby needs 1.12.0. No settings were renamed.

**New**
- **Jumping spider:** a new jumping spider variant has been added. He's mostly just curious about the crew, until the food supply runs out.

**Rescue**
- **Left behind:** there are now consequences for abandoning your crew members to the spiders (`AbandonedCocoons`).

**Trapdoor spider**
- **Masked enemies:** a Masked that walks onto a waiting spider's trip-lines is grabbed too. The spider wraps its legs round it and wins a short tug of war, then drags it down, and the lid shuts behind them (`TrapdoorTargetsMasked`). Players can lure a Masked across a burrow.
- **Smaller spiders:** trapdoor spiders are now 30% smaller than a normal bunker spider (`TrapdoorSpiderSize`, 100 = normal size). Only trapdoor spiders are affected.
- **Stands taller:** while a trapdoor spider holds something it now stands up out of its hole instead of staying half under, and its legs fold deeper as it sinks.
- **Faces away from its lid:** the spider comes up with its back to the lid's hinge, so the lid rests on it.

**Fixes**
- **Legs no longer flip:** a trapdoor spider's legs used to flip around (up to 180 degrees in one frame) when it lunged, took hold or sank with someone. Its ball joints and knees now turn smoothly instead.
- **Version check:** when someone joins with a different version of Hung to Dry, the host and that player each get a warning on screen with both version numbers, and the log says the same. A player on a version before 1.12.0 cannot report theirs, so the host is told they are on an older one.
- **Manticoil corpses:** a dead manticoil no longer rolls around on the ground for ever. It falls, settles and lies still (`FixManticoilDeath`).
- **Shorter carry:** a spider that has carried a victim for a while without finding a place to hang them now gives up after 20 seconds instead of 30 (`CarryTimeoutSeconds`). A config file that already has its own value keeps it.

## 1.11.0
Trapdoor spiders sit in hand-picked spots, and give themselves away if you are sharp-eyed. Everyone in the lobby needs 1.11.0. No settings were renamed.

**Trapdoor spider**
- **Hand-picked burrow spots:** all 11 outdoor moons have 8 chosen spots, in the `trapdoor_spots.txt` file next to the mod (`TrapdoorHandPickedSpots`). Moons without spots, such as modded moons, still use the automatic picker.
- **The lid follows the spider:** it opens only as far as the spider is out of its burrow and rests on its back, and when the spider sinks a front leg reaches up and pulls the lid shut (`TrapdoorLidFollowsSpider`).
- **A tell:** now and then, when someone is nearby but not on the trip-lines, the spider lifts its lid a crack for a second or two (`TrapdoorPeek`).
- **Stuns count:** stunning a spider that is holding someone makes it let go, the same as hitting it does (`TrapdoorStunLetsGo`).
- **Webs in the burrow:** a few of the game's own spider webs hang on the tunnel walls and under the lid (`TrapdoorBurrowWebs`).
- **Silk-lined burrow:** the tunnel is lined with dense silk and strands, the lid's underside is solid earth instead of vanishing when it opens, and a buried victim sees their cocoon from the side instead of staring at the spider's face.
- **Fix:** hitting a spider while it was dragging someone under no longer made it wander off with the body while still hidden underground, leaving a trail of burrows. It now stays down with them.

**Rescue**
- **Shovel:** a shovel in your hand digs a buried friend out in half the time (`ShovelDigMultiplier`). Any weapon hit still makes a gripping trapdoor spider let go.

**Fixes**
- An Eyeless Dog or baboon hawk hitting a trapdoor spider now also ends its grip. The game's own error that skipped this is ignored.
- Several setting descriptions in the config file were out of date (`TrapdoorSpiders`, `TreeSpiders`, `CeilingSpiders`, `TreeCloak`, `TreeStalk`, `TreeStalkMeters`, `WebBreakMeters`, `DigOutSeconds`, `EmergencyReleaseKey` and the testing keys). They now describe what the settings really do.

## 1.10.0
The trapdoor spider is rebuilt from the ground up, and a death in the cocoon now has consequences. Everyone in the lobby needs 1.10.0. Some settings were renamed, so check SETTINGS.md if you had changed them (your old values for those are not carried over).

**Trapdoor spider**
- **Trip-lines:** the spider now waits under a lid with silk trip-lines around it. Step within reach (`TrapdoorTripLineMeters`, 3 m) and it grabs you from below.
- **Tug of war:** once it has you, mash the struggle key (E by default) to loosen its grip before it drags you under. A teammate who hits the spider makes it let go. The grip can be tuned (`TrapdoorGripStart`, `TrapdoorGripRate`, `TrapdoorMashStep`).
- **Buried for good:** a dragged-under victim is no longer let go after a while. They stay buried until a teammate digs them out or the timer runs out (`TrapdoorReleaseSeconds`, 0 = never).
- **A real burrow:** a lid that blends with the ground, an earth rim, and a silk-lined tunnel with roots below (`TrapdoorBurrowModel`). Burrows are dug on open, lit ground rather than in corners.
- **The view from below:** while buried you look in at your cocoon and the spider through a gap in the tunnel wall, in a faint light, and you can no longer see through the ground to the rest of the map (`UndergroundViewMeters`, `UndergroundLightPercent`).
- **Weather:** no trapdoor spiders in rain, storms or floods; those spiders stalk instead (`TrapdoorNoSpawnWeather`).
- **Fix:** the spider no longer climbs all the way out of its burrow after losing its grip on someone.

**Outdoor spiders**
- Outdoor spiders are now a mix: about half stalk you directly, a third wait in trees and the rest are trapdoor spiders (`StalkDirectPercent`, `TreeWaitPercent`).
- On moons without trees, a spider that would have waited in a tree digs a burrow instead.
- **Tree spider:** it starts stalking from closer (`TreeStalkMeters`, 12 m), stays faintly visible when it fades (`TreeCloakPercent`), and its victims now hang at the right height instead of high up in the branches.
- **Web pull:** a stalking spider now shoots its web when you try to get away from it, instead of at a fixed distance (`WebEscapeMeters`, `WebMaxMeters`).
- **Caught in the web:** when the web reels you in, the spider grabs you and bites at once. Mash the struggle key to break its grip, but its venom makes that harder (`StalkGrab`, `StalkGrabVenomMashPercent`). Lose and it wraps you on the spot. Break free and it leaves you alone for a few seconds (`StalkGrabCooldownSeconds`), but the venom is still in you: get well away before it wears off.
- **No giving up:** if the web line snaps, or you break it by ducking behind something, the spider stops reeling and comes after you.

**Ceiling spider**
- It fades out once it reaches the ceiling by default (`CeilingCloakOn`).
- **Fix:** it could bite someone while walking to its spot and then leave the victim lying there. It now carries them off.

**Cocoons and masks**
- **Dead stay hanging:** when the timer runs out the victim dies, but the cocoon stays up. The body only drops once a teammate cuts it open (`DeadStayHanging`).
- **Haunted masks:** a player wrapped while a mask is taking them over is not saved by the cocoon. The first time someone cuts it open, a Masked that looks like them bursts out (`MaskTrap`).

**Other fixes**
- Spiders spawned close together no longer tend to all pick the same role.
- Burrows and buried cocoons are cleared away at the end of a round.
- Quicksand and water slow you down again right after you are cut free (they used to have no effect on you for a few minutes).
- A spider on the ceiling no longer flies off into the sky when the whole crew is dead.
- Cutting open a dead teammate's cocoon no longer briefly muffles their voice again.

If you hit a bug, please [open an issue on GitHub](https://github.com/Militus1/Hung_to_Dry/issues/new/choose) with your log (`BepInEx/LogOutput.log`) and say whether you were the host or a client.

## 1.9.0
This is a big update. Spiders are no longer just something you meet indoors, and rescuing a friend now takes thought. Everything below is on by default and can be turned off or tuned in the config (see SETTINGS.md). Everyone in the lobby needs 1.9.0.

**New ways to be caught**
- **Outdoor spiders:** bunker spiders can now turn up outside the facility (`OutdoorSpawnRarity`). They either ambush from under the ground (trapdoor) or from a tree, or simply stalk you.
- **Trapdoor ambush:** an outdoor spider sinks under the ground and waits. Walk near it and it bursts out. A victim dragged underground can be dug out by a teammate holding the rescue key (`DigOutSeconds`).
- **Tree ambush:** an outdoor spider climbs a tree and waits under the branches, then drops on a player who walks beneath it.
- **Ceiling ambush:** inside the facility a spider may climb to the ceiling, fade out of sight and drop on a player walking underneath (`CeilingSpiders`).
- **Stalking:** some spiders follow you. They freeze when you look at them, creep closer when you do not, then charge. A stalking spider may also shoot a web line and reel you in like the fox's tongue (`WebPull`).
- **Fading spiders:** a waiting or stalking spider dissolves out of sight as you turn towards it.
- **Ceiling strands:** a spider may hang a web strand from the ceiling to the floor across a corridor (`CeilingWebChance`). Webs are also kept apart from each other (`WebMinSpacing`).

**Venom and rescue**
- **Venom slows the rescuer:** if you are venomed yourself, cutting a friend down takes longer (`VenomedCutMultiplier`, 3x by default), so a bitten player cannot just free everyone before they collapse.
- **Knife speeds up the rescue:** holding a knife while cutting a friend down takes half the time (`KnifeCutMultiplier`). The prompt shows "(knife)" or "(venom slows you)".
- **Fighting back:** hit a spider that is carrying a wrapped player and it drops them to come after you. The victim then mashes a key (E by default) to struggle free (`SpiderDropsWhenHit`, `StruggleKey`).
- **Armed players:** a spider that has bitten a player holding a weapon backs off and stays out of sight until the venom has run its course (`SpiderAvoidsWeapons`).
- **Venom changes:** the spider only fetches a collapsed victim if it can actually walk to them (`VenomReachMeters`), moves slower while the venom works (`VenomSpiderSlowPercent`), and the sway before the collapse is adjustable (`VenomSway...`, `VenomHeartbeatVolume`).
- **Wrapped players sound muffled** to everyone else (`MuffleVoices`, `MuffleCutoffHz`, `MuffleResonance`).
- **Wrapping looks better:** the victim gets extra rolls while the silk goes on (`WrapExtraRolls`).

**Multiplayer fixes**
- **Cocoons** now hang in the same place on every player's game, and two cocoons no longer clip into each other.
- **The spider's legs** move smoothly on joining players' games instead of jumping (`SmoothJoinerSpider`).
- **A web's stuck-sound** no longer keeps looping after the player has left the web.
- **Fix:** a player who was dropped outdoors by the spider could die unexpectedly.
- **Fix:** the red venom screen could stay on after the venom had ended.
- **Web pull:** the web line now snaps when you break line of sight, for example by going round a corner or through a door.

This is a big update with a lot of new behaviour, so some rough edges are likely. If you hit a bug, please [open an issue on GitHub](https://github.com/Militus1/Hung_to_Dry/issues/new/choose) with your log (`BepInEx/LogOutput.log`) and say whether you were the host or a client.

## 1.8.2
- **Venom (new, on by default):** a bite no longer wraps you instantly. For `VenomSeconds` (8 s by default) you stumble about slowed and dizzy, with your screen warping and a heartbeat that speeds up (`VenomHeartbeat`). Then you collapse where you stand and the spider walks over, wraps you and hangs you as before. Set `VenomSeconds` to 0 for the old instant wrap. Everyone in the lobby should use the same value. This is new and has had limited multiplayer testing, so reports are welcome.
- **If the spider dies while the venom is in you,** you still collapse, lie there a moment and recover. If another spider is within `VenomHandoverMeters` (25 m by default, 0 = off), it takes over and wraps you instead.
- **Leaving the facility** while venomed means the spider cannot follow: you collapse and recover instead of being dropped outside.
- **Bite cooldown (`BiteCooldownSeconds`, 8 s by default):** a spider that has just bitten someone will not bite anyone else for a few seconds, so a group is not caught in one pass.
- **Freed players** lose their immunity the moment they attack a monster (`ImmunityEndsOnAttack`), so a rescue cannot be used as a free window to fight.
- **Cause of death** on a victim who dies in a cocoon is now Suffocation (`SuffocationDeath`), which is what the scanner shows on the body.
- **Fix:** being freed while using the door no longer leaves you stranded on the other side of it.
- **Fix:** a player who gets stuck slowed after leaving a web is now freed from the slowdown automatically.
- **Emergency release (F9) is now off by default** (`EmergencyReleaseKey`); turn it on in the config if you want it. A stuck cocoon is still freed automatically after `VictimHoldSeconds`.
- **New setting `SpiderFootstepRange`** (default 1 = unchanged): how far away the spider's footsteps can be heard. The experimental `SpiderFootstepVolume` from 1.8.1 is removed because it did not work reliably.
- Smaller things: the log is tidier, and two minor performance improvements.
- New settings are added to your config automatically; existing values are kept. Delete your old config file if you want the new defaults.

## 1.8.1
- **Fix:** a player who dies in a cocoon now leaves an ordinary body that teammates can pick up and carry back, instead of an unpickable one.
- **Fix:** the Bracken no longer runs back and forth with a cocoon. It carries it to its lair and puts it down there; nobody steals it again afterwards. Rescue time is no longer wasted.
- **Fix:** snare fleas and thumpers now ignore a wrapped player, including one being carried by a Bracken or loot bug.
- New experimental setting `SpiderFootstepVolume` (default 1 = unchanged). It may not take effect on every spider.
- Extra diagnostics appear in the log only when `DebugLogging` is on.

## 1.8.0
- **Pecking order:** only one thief goes for a cocoon at a time, and the Bracken outranks the loot bug. A loot bug that sees a Bracken heading for the cocoon backs off and lets it through (`LootBugYield`, `LootBugYieldMeters`).
- **Bracken ambush:** a Bracken that notices a victim being hung now hides out of sight and waits. It only comes out once the spider has hung the cocoon and gone invisible (`BrackenAmbush`, `BrackenAmbushMinMeters`, `BrackenAmbushMaxMeters`, `BrackenAmbushMaxWaitSeconds`). If the spider is still about after `BrackenAmbushPatienceSeconds` (12 s), it comes out anyway, so it never hides until the victim dies.
- A Bracken can take a cocoon a loot bug has dropped at its nest. A loot bug will never take a cocoon a thief has already carried.
- **New carry style:** the Bracken now carries the cocoon over its shoulder, with its arm draped over it (`BrackenCarryStyle`: Shoulder, Drag or Hand; position, angle and arm settings in `[Thieves]`). Set `BrackenArmOver` to false to keep the arm in its normal pose.
- **Fix:** if something blocks the death (for example Imperium's god mode), the player is now freed from the cocoon with the camera restored, instead of being left able to move but unable to see.
- The log is much quieter. Repetitive detail is hidden unless `DebugLogging` (`[Testing]`) is on.
- Testing keys for developers (all off unless `EnableDebugSpawnKey` is true): F6 spider, F8 Bracken, F10 loot bug, F11 remove every enemy, F4 Bracken bone list, F7 label list.
- New settings are added to your config automatically. Existing values are kept. Delete your old config file if you want the new carry defaults.

## 1.7.0
- **Thieves:** a Bracken or a loot bug that notices a hung victim can now cut the cocoon down and carry it off. The Bracken takes it to its lair, the loot bug holds it up over its head and carries it to its nest. Each waits a few seconds first so the spider can finish hanging the victim.
- A stolen victim gets 30 extra seconds before dying (`BrackenStealExtraSeconds`), so the team has time to find them.
- Wrapped players can no longer be targeted or killed by any monster, so a Bracken no longer strangles the invisible body left where they were caught.
- The hidden body of a wrapped player now follows the cocoon, landing on the nearest AI node, which is always safe ground. A rescued player appears at the cocoon.
- Spider webs no longer catch or slow a wrapped player's hidden body, and a player caught in a web just before being wrapped is freed from it.
- After a rescue (or F9), no monster can target the freed player for `ImmunitySeconds` (10 s by default), not just the spider.
- A countdown ("Time left") now shows on the wrapped player's screen, and next to the cut-down prompt for rescuers (`ShowDeathTimer`).
- A Bracken that loses its chase target now stays around and stalks again instead of walking away (`StaysAfterChase`).
- No black fade-out screen when a Bracken kills you (`NoBlackoutOnBrackenKill`).
- New settings: `[Thieves]` (`BrackenSteals`, `LootBugSteals`, notice range, chance, delay, reach, give-up time, scared distance, extra life, loot bug carry height and rear-up angle), `[Bracken]` `StaysAfterChase` and `NoBlackoutOnBrackenKill`, `[General]` `ShowDeathTimer`. Delete your old config file to pick up the new defaults.

## 1.6.7
- The spider now wraps a victim in silk right where they are caught, then drags them off, instead of dragging first.
- The stall safety net wraps a victim before hanging them, and triggers after 8 seconds instead of 12.
- New setting `WrapOnCatch`. Delete your old config file to pick up the new defaults.

## 1.6.6
- Chase boost: the spider speeds up as it closes in, only while it has line of sight. Acceleration and turning scale with the boost so it no longer loses speed at corners.
- Web alert: stepping in a web sends the spider sprinting to it, faster the further away it is.
- Waiting camouflage: a motionless spider dissolves using the Barber's dissolve effect (your screen only).
- Victims hang at a set height above the floor (tight spaces use the game's own height), so teammates can always reach them.
- Spiders place more webs, more often, over a wider patrol area.
- Safety nets for spiders that cannot find a hanging spot: carry timeout and a wall-reach tolerance.
- Debug spawn key default moved to F6 (still off unless enabled).
- Bug reports: see the README for how to send your log.

## 1.0.0
- First release: paralyse, wrap, drag and hang; cut-down rescue; multiplayer sync; spider camera; F9 emergency release.
