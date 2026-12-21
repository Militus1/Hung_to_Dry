# Changelog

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
