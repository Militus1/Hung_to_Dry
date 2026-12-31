# Hung to Dry: all settings

The settings file is `BepInEx/config/Militus.HungToDry.cfg`. It appears after the first time you run the game with the mod. In someone else's lobby, the host's gameplay settings replace yours while you're there, and your own file isn't changed. Your keys, testing, camera and display settings stay yours.

| Setting | Default | What it does |
|---|---|---|
| `SecondsHangingBeforeDeath` | 45 | How long a victim stays hung up before dying |
| `CutDownKey` | E | Hold this near a hung cocoon to cut the victim down |
| `CutDownSeconds` | 4 | How long the key must be held |
| `ImmunitySeconds` | 10 | Time after a rescue when no monster (spider, Bracken, loot bug) can target the freed player |
| `VictimHoldSeconds` | 60 | Safety net: if the spider never hangs the victim, they are released after this long |
| `CarryTimeoutSeconds` | 20 | A spider carrying a victim this long without hanging them hangs them where it is (0 = off) |
| `WallReachMeters` | 0.8 | How close the spider must get to its wall spot before it hangs a victim (the game wants 0.1) |
| `WrapOnCatch` | true | The spider wraps the victim where they were caught, then drags them to its lair (false = the game's own order) |
| `StuckSeconds` | 8 | A spider standing still this long while carrying someone wraps (if needed) and hangs them where it stands |
| `ShowDeathTimer` | true | Show the death countdown on the victim's screen and next to the cut-down prompt |
| `ShowWhatsNew` | true | Show a short list of what changed, once, on the main menu after the mod updates (a first install shows nothing). Off = never. Yours alone: the host's setting is not used. |
| `WhatsNewSeen` | `""` | Advanced. The mod version whose changes you were last shown. The mod sets this itself; clear it to see the list again. |
| `SettingsUpdate` | `0` | Advanced. Which one-time update of old default values this file has had. The mod sets this itself. |
| `ShowProblemMessages` | true | Show a short message when part of the mod is not working: on the main menu if it failed to load, or as a tip in the game if it breaks later. Off = only the log says so. Yours alone: the host's setting is not used. |
| `VenomSeconds` (`[Venom]`) | 8 | How long a bitten player stumbles about (walking slower and slower, see `VenomWalkSlowPercent`) before collapsing and being wrapped (0 = wrapped instantly, as before). Everyone should use the same value |
| `VenomHeartbeat` (`[Venom]`) | true | A heartbeat sound that speeds up as the venom takes hold (only the bitten player hears it) |
| `VenomHandoverMeters` (`[Venom]`) | 25 | If the spider dies while the venom is in a player and another spider is within this many metres, that spider takes over and wraps them (0 = off: they collapse and recover) |
| `BiteCooldownSeconds` (`[Venom]`) | 8 | After a spider bites someone it will not bite anyone else for this long (0 = off) |
| `VenomBuildUp` (`[Venom]`) | true | Bunker spiders build up venom. A full one (fangs drip) poisons and wraps as usual; after that it is spent (fangs dry) and its bite only hurts (`VenomSpentBiteDamage`) until it is full again. Not the tarantula, trapdoor or other spiders of this mod |
| `VenomRefillSeconds` (`[Venom]`) | 90 | With `VenomBuildUp`: how long a spider takes to fill up again (5 to 600) |
| `VenomStartPercent` (`[Venom]`) | 100 | With `VenomBuildUp`: how full a spider is when it appears (0 = it starts empty) |
| `VenomSpentBiteDamage` (`[Venom]`) | 30 | With `VenomBuildUp`: damage of a spent spider's bite, in place of the game's 90 or another mod's spider damage (0 to 100). Under 50 you survive the killing bite once, badly hurt |
| `HardMode` (`[Difficulty]`) | false | A harder game. Bunker spiders run out of venom (even with `VenomBuildUp` off), and a spent one's bite does 90, the game's own spider damage (more if your `VenomSpentBiteDamage` is higher). Your other settings are not changed. Also: death timer 30 s, cutting by hand 8 s, safety after a rescue 5 s, tarantula hunts from 3 PM, no distance limit for a spider coming for a poisoned player. Never easier than your own settings |
| `ImmunityEndsOnAttack` | true | A freed player who hits a monster loses their immunity straight away |
| `SuffocationDeath` | true | The cause of death shown on a victim's body is Suffocation instead of Mauling |
| `SpiderFootstepRange` | 1 | How far away spider footsteps can be heard, as a fraction of normal (1 = unchanged, 0.5 = half). Only changes what you hear |
| `EmergencyReleaseKey` | false | Pressing F9 frees you from a cocoon instantly. Off by default because it skips the spider, the hang and the rescue. Turn on if you want a way out if something ever goes wrong (a stuck cocoon is also freed automatically after VictimHoldSeconds). |
| `BrackenSteals` (`[Thieves]`) | true | A Bracken may carry a hung victim off to its lair |
| `LootBugSteals` (`[Thieves]`) | true | A loot bug may carry a hung victim off to its nest (its own chance and notice range are `LootBugStealChancePercent` and `LootBugNoticeMeters`; it uses the Bracken's delay, reach and give-up settings) |
| `BrackenNoticeMeters` | 25 | How close a Bracken must be to a hung victim to notice them (loot bugs use `LootBugNoticeMeters`) |
| `BrackenStealChancePercent` | 50 | Chance that a Bracken that notices a victim goes for them. A Bracken that passes may try again later (see `ThiefRetrySeconds` and `ThiefMaxTries`) |
| `BrackenStealDelaySeconds` | 5 | How long the victim must have been hanging before a thief may take them |
| `BrackenReachMeters` | 2 | How close the thief has to get to take the victim |
| `BrackenGiveUpSeconds` | 45 | A thief that has not reached the victim after this long gives up |
| `BrackenScaredMeters` | 6 | A Bracken or loot bug will not go for (or is put off from) a victim while another player within this many metres can see the victim or the thief |
| `BrackenStealExtraSeconds` | 30 | Extra seconds added to the victim's death timer when they are stolen |
| `LootBugYield` | true | A loot bug backs off when a Bracken is going for a cocoon nearby |
| `LootBugYieldMeters` | 15 | How close a Bracken has to be (to the cocoon or the bug) for the loot bug to back off |
| `BrackenAmbush` | true | A Bracken hides out of sight until the spider has hung the cocoon and gone invisible. Off = it walks straight to the victim |
| `BrackenAmbushMaxWaitSeconds` | 90 | Longest the Bracken hides before giving up |
| `BrackenAmbushPatienceSeconds` | 12 | If the cocoon has been hung this long and the spider is still about, the Bracken comes out anyway |
| `BrackenCarryStyle` | Shoulder | How the Bracken carries the cocoon: `Shoulder`, `Drag` (trails behind) or `Hand` (the game's own carry) |
| `BrackenDragNormalPose` | true | The Bracken walks in its normal pose while carrying instead of the game's arms-out pose |
| `BrackenArmOver` | true | The Bracken's arm is draped over the cocoon while carrying |
| `DropHeldItems` | true | Victims drop what they are holding when caught |
| `LookSensitivity` | 0.12 | Mouse speed for the cocoon camera. A gamepad stick (or whatever you bound to Look) also turns it, at a fixed speed. |
| `ChaseBoostEnabled` | true | Spider speeds up as it closes in, only with line of sight |
| `ChaseBoostMaxPercent` | 35 | Extra speed at point-blank range, in percent |
| `ChaseBoostFarMeters` / `ChaseBoostNearMeters` | 20 / 4 | No boost beyond the far distance, full boost inside the near distance |
| `ChaseBoostRampSeconds` | 2 | Seconds to build up to the full boost |
| `WebAlertEnabled` | true | Spider rushes to a web a player has stepped in |
| `WebAlertPercent` | 100 | Base extra speed during the web alert, in percent |
| `WebAlertFarBonusPercent` | 120 | Extra speed added when the spider is far from the web |
| `WebAlertFarMeters` | 20 | Distance at which the far bonus is at its maximum |
| `WebAlertSeconds` | 4 | Longest the web alert lasts (it also ends when the spider arrives) |
| `WaitingFadeEnabled` | true | A waiting spider dissolves out of sight (your screen only) |
| `WaitingDissolve` | true | Use the Barber's dissolve effect, otherwise a smooth fade |
| `WaitingOpacityPercent` | 10 | How much of the waiting spider stays visible |
| `WaitingFadeSeconds` | 2 | How long the dissolve takes |
| `WaitingRevealMeters` | 1 | A player closer than this sees the spider normally |
| `HangHeightAboveGround` | 1.6 | How high above the floor a victim hangs, in metres (0 = the game's own height). Tight spaces use the game's own height |
| `WebCountMultiplier` | 2 | How many webs a spider places (1 = the game's normal 6 to 8) |
| `WebPlaceRateMultiplier` | 2 | How often a patrolling spider places webs |
| `PatrolRadiusMultiplier` | 2 | How far from its start the spider roams while placing webs |
| `EnableDebugSpawnKey` | false | Testing only: turns on the testing keys (each has its own setting below; defaults on the number pad): Numpad1 spawns a bunker spider, Numpad2 a Bracken and Numpad3 a loot bug in front of the host, Numpad4 fakes a hit on a carrying spider, Numpad5 makes you collapse from the venom, Numpad6 kills every enemy, Numpad7 fakes a spider bite, Numpad8 / NumpadMinus mark and remove trapdoor burrow spots, Numpad9 watches the nearest snare flea in the log, Numpad0 puts Bob on your head and off again. Set this to false for normal play. |
| `DebugLogging` (`[Testing]`) | false | Writes extra, repetitive detail to the log. Leave off unless you are chasing a problem |
| `DebugSpawnKey` (`[Testing]`) | Numpad1 | The key that spawns a bunker spider (host only, needs `EnableDebugSpawnKey`). |
| `DebugSpawnBrackenKey` (`[Testing]`) | Numpad2 | The key that spawns a Bracken (host only, needs `EnableDebugSpawnKey`). |
| `DebugSpawnLootBugKey` (`[Testing]`) | Numpad3 | The key that spawns a loot bug (host only, needs `EnableDebugSpawnKey`). |
| `DebugFakeHitKey` (`[Testing]`) | Numpad4 | Pretends someone hit a spider that is carrying a wrapped player, so you can test the drop and the struggle on your own (host only, needs `EnableDebugSpawnKey`). |
| `DebugCollapseKey` (`[Testing]`) | Numpad5 | Makes you collapse from the venom straight away, while the venom is running (needs `EnableDebugSpawnKey`). For timing tests with other monsters. |
| `DebugClearEnemiesKey` (`[Testing]`) | Numpad6 | Kills every enemy on the level; enemies that cannot die are removed instead (host only, needs `EnableDebugSpawnKey`). |
| `DebugFakeBiteKey` (`[Testing]`) | Numpad7 | Pretends the nearest spider just bit you, so the venom starts (needs `EnableDebugSpawnKey`). For testing what happens when another monster already has you. |
| `DebugMarkSpotKey` (`[Testing]`) | Numpad8 | Outdoors: marks a trapdoor burrow spot where you stand (needs `EnableDebugSpawnKey`; see the burrow spots note below). |
| `DebugRemoveSpotKey` (`[Testing]`) | NumpadMinus | Removes the marked trapdoor burrow spot nearest to you, within 4 m (needs `EnableDebugSpawnKey`). |
| `DebugBobRideKey` (`[Testing]`) | Numpad0 | The key that makes the named jumping spider hop on to your head, and off again when pressed once more (needs `EnableDebugSpawnKey`, on your game and the host's). |
| `DebugKeysNeedShift` (`[Testing]`) | false | The testing keys above only work while you hold Shift, so they do not clash with other mods that use the same keys (needs `EnableDebugSpawnKey`). |
| `VerboseLogs` (`[Testing]`) | false | Testing only: also writes the noisy log lines (every sound while wrapped, the stalk status each second, web reeling, door dumps, spider diagnostics, weapon-avoidance chatter, audio source dumps). Off keeps the console quiet. |
| `LogAllSounds` (`[Testing]`) | false | Testing only (needs `DebugLogging` and `VerboseLogs` too): logs every sound that starts anywhere, all the time, not just while wrapped. Used to find the name of a sound. |
| `WebEvenIfWatched` (`[Testing]`) | false | Testing only: the spider shoots its web even while you are looking straight at it (normally it only shoots when nobody is looking), so you can see where the line comes from. |

## Added in 1.9.0

Section names in brackets are the headings inside the config file. Settings starting with "Advanced." in the file are hidden from the in-game LethalConfig menu unless `ShowAdvancedInMenu` is on, and carry BepInEx's "Advanced" tag, so the ConfigurationManager (F1) menu lists them under its "Advanced settings" switch. Settings that start with "Host setting." are decided by the host: while you are in someone else's lobby, theirs replace yours (your own file is never touched). The others are yours alone.

### Rescue (`[Rescue]`)

| Setting | Default | What it does |
|---|---|---|
| `VenomedCutMultiplier` | 3 | While you are venomed (bitten, but not yet wrapped) cutting a friend down takes this many times longer, as your muscles stop obeying you. 1 = no change. (Replaced by `VenomedRescueStagger` while that is on.) |
| `KnifeCutMultiplier` | 0.5 | Cutting a friend down with a knife in your hand takes this share of the normal time (0.5 = half as long). 1 = a knife makes no difference. Does not apply to digging someone out. |

### Venom (`[Venom]`)

| Setting | Default | What it does |
|---|---|---|
| `VenomReachMeters` | 40 | When the venom runs out and you collapse, the spider only comes for you if it can actually walk to you: there must be a walkable route, and it must be no longer than this many metres. Otherwise you wake up where you fell (no wrap) and the spider goes back to patrolling. 0 = no limit on the length. |
| `VenomSpiderSlowPercent` | 20 | After a bite, while the venom is working on its victim, the bunker spider moves this much slower (20 = a fifth slower, 50 = half speed), giving the victim a fair chance to run. It returns to normal speed when the victim collapses. 0 = no slowdown. |
| `TarantulaVenomSlowPercent` | 50 | After a bite, while the venom is working on its victim, the Tarantula Wolf Spider moves this much slower (50 = half speed), giving the victim a fair chance to run. It returns to normal speed when the victim collapses. 0 = no slowdown. |
| `VenomSwaySeconds` | 3 | In the last few seconds of the venom the bitten player is forced to sway: the view drifts left, right, up and down, building up until they collapse. (The forced sideways stagger of the body was removed.) 0 = off. |
| `VenomSwayStartsAfterSeconds` | 4 | The sway begins this many seconds after the bite and builds until the collapse. -1 = use VenomSwaySeconds instead (the last few seconds only). |
| `VenomSwayStrength` | 1 | How hard the forced sway pushes (1 = default). |
| `VenomHeartbeatVolume` | 3 | How loud the venom heartbeat is. 1 = the game's own heartbeat volume (quiet), 3 = loud (default), up to 6. It still starts softer and builds up as the venom takes hold. |
| `SpiderAvoidsWeapons` | true | While a bitten player is still stumbling, if they are holding a weapon (shovel, knife, stop sign, shotgun...), the spider backs off and stays out of sight until the venom takes them. Needs VenomSeconds above 0. |
| `SpiderAvoidMeters` | 10 | How far the spider tries to stay from an armed, bitten player. |

### Defend (fighting back) (`[Defend]`)

| Setting | Default | What it does |
|---|---|---|
| `SpiderDropsWhenHit` | true | Hit a spider that is carrying a wrapped player and it drops them to go after you. The victim must then struggle free (or be cut down). |
| `StruggleKey` | E | Mash this key to struggle free of a cocoon the spider has dropped. |
| `StrugglePresses` | 14 | How many presses it takes to break free if you never stop. |
| `StruggleDecayPerSecond` | 0.12 | Share of the struggle bar that drains each second you are not pressing (0 = never drains). |
| `StruggleDrawsSpider` | true | A victim hanging in the web can wriggle (the struggle key). A few wriggles shake the web and draw a free bunker spider back to the cocoon. The host's setting counts. |
| `StruggleDrawPresses` | 4 | Advanced. Struggle presses within 4 seconds that shake the web hard enough to draw a spider. |
| `StruggleDrawRange` | 45 | Advanced. How far away (metres) a spider can feel the web shake. The spider that hung the victim counts at any distance up to twice this. |
| `StruggleDrawCooldown` | 20 | Advanced. Seconds before the same hanging victim can draw a spider again. |
| `StruggleDrawStaySeconds` | 8 | Advanced. Seconds the spider waits under the cocoon once it gets there (more wriggling extends it). |
| `DropChaseSeconds` | 10 | Seconds the spider hunts the attacker before it goes back to pick the cocoon up again. |

### Spawning (`[Spawning]`)

| Setting | Default | What it does |
|---|---|---|
| `OutdoorSpawnRarity` | 20 | How often bunker spiders are picked as outdoor monsters, compared with the other outdoor monsters (the game's own outdoor monsters use numbers from about 5 to 30). 0 = spiders only spawn inside, as in the normal game. Only the host's setting matters. |

### Trapdoor ambush (outdoors) (`[Trapdoor]`)

| Setting | Default | What it does |
|---|---|---|
| `TrapdoorSpiders` | true | Some outdoor spiders become trapdoor spiders: each digs a burrow on open ground (a hand-picked spot where the moon has them), hides under a lid and lays silk trip-lines round it. A player who steps on a line is grabbed and dragged under. The spider never leaves its burrow. Off = no trapdoor spiders: those spiders wander like the game's own spiders. |
| `TrapdoorDepth` | 2.2 | How far under the ground (metres) the spider sinks. |
| `TrapdoorTripLineMeters` | 3 | How far the trapdoor spider's silk trip-lines reach from its lid: a player this close is grabbed. |
| `TrapdoorReleaseSeconds` | 0 | A victim the spider has dragged underground is let go after this many seconds. 0 = never: they stay buried until a teammate digs them out or the death timer runs out. |
| `DigOutSeconds` | 6 | How many seconds a teammate must hold the rescue key at the disturbed earth to dig a buried victim out. The spider stays in its burrow and does not stop you, but anyone left standing on its trip-lines afterwards can be grabbed. |
| `TrapdoorBodyNoCollide` | true | While the spider drags a victim underground, switch off every collider and collision on the stand-in body so the ground cannot stop it. The log (lines starting 'Cocoon dump') shows what was blocking it either way. |

### Tree ambush (outdoors) (`[Tree]`)

| Setting | Default | What it does |
|---|---|---|
| `TreeSpiders` | true | Some outdoor spiders (TreeWaitPercent of those that do not stalk directly) walk to a tree, climb up under its branches and drop on a player who walks beneath. The rest are trapdoor spiders, and on a moon with no trees the tree spiders are trapdoor spiders too. Off = no tree spiders. |
| `TreeWaitPercent` | 70 | Of the outdoor spiders that do not stalk directly (StalkDirectPercent), the percent that wait in trees; the rest are trapdoor spiders. Defaults 50 / 70 = about 50 % stalkers, 35 % tree spiders, 15 % trapdoor spiders. Decided once per spider, the same on every player's game. |
| `TreeHeight` | 16 | How high up the trunk (metres) the spider climbs before it waits for someone to pass beneath. |
| `TreeGap` | -0.7 | How far (metres) the spider's feet sit from the trunk's solid surface once it is up. The solid part is wider than the trunk you can see further up, so a negative number pulls it closer to the visible trunk. Lower = closer. |
| `TreeLegSpread` | 100 | How far the feet spread out sideways while the spider clings to a trunk, as a percentage of normal. 100 = normal, lower pulls the feet in towards the body (a tighter grip), higher spreads them wider. |
| `TreeHangOut` | 1.2 | How far out from the trunk (metres) a hung victim's rope hangs. Too small and the cocoon swings into the bark. |

### Stalking and the web pull (`[Stalk]`)

| Setting | Default | What it does |
|---|---|---|
| `TreeStalk` | true | A spider waiting in a tree that sees a player nearby (who is not looking at it) drops down and stalks them like the Feiopar: it freezes whenever anyone looks at it, creeps closer when nobody does, then charges. Off = no spider stalks at all: tree spiders only drop on someone directly beneath them, the outdoor spiders that would roam and stalk (StalkDirectPercent) become tree or trapdoor spiders, and indoor ones (IndoorStalkChance) behave as normal or wait on the ceiling. |
| `TreeStalkMeters` | 12 | Outdoors, a player this close (and not looking at the spider) starts the stalk: sideways from the tree for a tree spider, or straight-line for a roaming stalker (inside the facility IndoorStalkTriggerMeters is used instead). |
| `StalkFootstepPercent` | 5 | How loud (percent of normal) the spider's footsteps are while it stalks. Only on the host's game for now. |
| `IndoorStalkChance` | 50 | Percent of spiders inside the facility that roam and stalk players (freeze when watched, creep when not, then charge) instead of waiting on the ceiling. Decided once per spider, the same on every player's game. Needs TreeStalk on. |
| `IndoorStalkTriggerMeters` | 15 | Inside the facility, a player this close (and not looking at the spider) starts the stalk. |
| `TreeCloak` | true | A spider waiting in a tree or stalking dissolves (down to TreeCloakPercent) as soon as a player starts turning towards it, and becomes solid again once nobody is looking at it. |
| `TreeCloakPercent` | 10 | How visible (percent) a stalking or tree-waiting spider is while it is dissolved. 0-2 = almost invisible, 10 = the same as the normal waiting fade. |
| `WebPull` | true | When you try to get away from a stalking spider, it shoots a web line at you and reels you in (like the fox's tongue), then grabs and bites you (see StalkGrab). Snap the line, break the line of sight (get behind a wall) or hit the spider to get loose, but it then charges after you. Off = it just charges. |
| `WebOriginForward` | 0 | How far (metres) from the spider's abdomen, towards you, the web line starts. 0 = right at the abdomen (the default). Negative = further back, positive = towards the head. |
| `WebOriginUp` | 0.1 | How high (metres) above the abdomen the web line starts. Negative = lower (the underside of the abdomen, the default). |
| `WebMaxMeters` | 10 | The furthest a stalking spider shoots its web (keep it below WebBreakMeters, or the line snaps at once). |
| `WebBreakMeters` | 12 | The web line snaps if you get this far (metres) from the spider while it is pulling you. It shoots from at most WebMaxMeters, so this is how far you can stretch it. Lower = easier to escape. |
| `WebRampSeconds` | 4 | How many seconds the web takes to build from a light tug up to its full pull. A longer ramp gives you more time to fight it. |
| `WebPeakMultiplier` | 5 | How much stronger the pull is at its peak than at the start (the start is 0.8 times WebStrength's base pull). Raise it if sprinting away can still beat the web. |
| `WebStrength` | 1 | How hard the web line pulls you, as a multiple of the fox tongue's pull. 1 = the same as the fox; lower is easier to resist. |
| `TreeCloakStepLead` | 0.4 | How far ahead (seconds) the spider looks along its own path. If it is about to step into your view (round a corner, out from behind something), it dissolves before it gets there. 0 = off. |
| `TreeCloakLead` | 0.25 | How far ahead (seconds) the spider predicts where your view is heading. If you are turning towards it, it dissolves this much earlier. 0 = no prediction. |
| `TreeCloakAngle` | 90 | How close to the centre of a player's view (degrees) the spider must be for it to dissolve. The spider freezes at 67, so a bigger number (the default is 90) makes it dissolve before it freezes, so it dissolves as soon as you start turning towards it. Smaller = it only dissolves when you look almost straight at it. |
| `StalkDirectPercent` | 50 | Percent of outdoor spiders that roam and stalk players directly, with no tree. Of the rest, TreeWaitPercent wait in trees and the others are trapdoor spiders. Decided once per spider, the same on every player's game. |

### Ceiling ambush (indoors) (`[Ceiling]`)

| Setting | Default | What it does |
|---|---|---|
| `CeilingSpiders` | true | A spider inside the facility climbs up to the ceiling, fades almost out of sight (see CeilingCloakOn) and drops on a player who walks underneath. |
| `CeilingChance` | 100 | Percent chance that a spider goes to the ceiling to ambush (rolled each time it picks a new spot). The rest of the time it behaves as normal. |
| `CeilingGap` | 0.15 | The gap (metres) between the spider's highest foot and the ceiling once it is in place. 0 = touching. |
| `CeilingTriggerMeters` | 2.8 | A player this close (sideways) beneath the spider makes it drop. |
| `CeilingRelocateSeconds` | 90 | If nobody comes underneath for this long, the spider comes down and picks another spot. |
| `CeilingCloakOn` | true | On: the spider dissolves like the waiting spider (down to the Spider WaitingOpacityPercent) as it reaches the ceiling, but is never fully invisible. Off: it stays fully solid up there. |
| `CeilingRiseSpeed` | 3 | How fast (metres per second) the spider climbs up to the ceiling. |

### Webs (`[Webs]`)

| Setting | Default | What it does |
|---|---|---|
| `WebMinSpacing` | 3 | A spider will not lay a new trap web closer than this many metres to one it has already laid (measured between the middles of the strands, and between their ends). Applies to the game's own floor webs and to ceiling webs. 0 = off. |
| `CeilingWebChance` | 40 | Percent chance that, each time a patrolling spider lays a web, it ALSO hangs a strand from the ceiling down to the floor a few metres away (across where you walk). Only spiders indoors with a ceiling above them do this. 0 = off, the game's own webs only. |

### Cocoon (`[Cocoon]`)

| Setting | Default | What it does |
|---|---|---|
| `WrapExtraRolls` | 2 | How many extra full rolls the victim does while being wrapped. The game's own wrap animation only rolls them for about the first 2 of its 4 seconds, then they hang still. The extra rolls fill the rest of the wrap. 0 = the game's own behaviour. |
| `MuffleVoices` | true | While someone is wrapped in a cocoon, their voice chat sounds muffled to everyone else, the same way the centipede muffles its victim. |
| `MuffleCutoffHz` | 500 | How muffled a wrapped player's voice is: sounds above this pitch are cut off. Lower is more muffled. The snare flea uses 500. |
| `MuffleResonance` | 5 | How much the muffled voice rings at the cut-off pitch. High values can sound like an echo; 1 is flat. The snare flea uses 5. |

### Spider (`[Spider]`)

| Setting | Default | What it does |
|---|---|---|
| `SmoothJoinerSpider` | true | On a joining player's game, the spider's body is moved smoothly towards the positions the host sends, instead of jumping from one to the next (the jumps made its legs jitter). Host unaffected. |

### General (`[General]`)

| Setting | Default | What it does |
|---|---|---|
| `ShowAdvancedInMenu` | false | The in-game LethalConfig menu hides the advanced and testing settings so it stays short. Set this to true to show every setting there (restart the game to apply). Every setting is always in this file either way. |

## Added in 1.10.0

Some 1.9.0 settings were renamed or replaced in 1.10.0 (the tables above already show the new names). Your old values for them are not carried over; the old lines are removed from the config file the next time the game starts.

| Old (1.9.0) | New (1.10.0) |
|---|---|
| `TrapdoorTriggerMeters` | `TrapdoorTripLineMeters` |
| `TrapdoorHoldSeconds` | `TrapdoorReleaseSeconds` |
| `TreeChance` | `TreeWaitPercent` |
| `StalkTriggerMeters` | `TreeStalkMeters` |
| `TreeCloakOpacityPercent` | `TreeCloakPercent` |
| `WebRange` | `WebMaxMeters` |
| `StalkDirectChance` | `StalkDirectPercent` |
| `CeilingCloak` | `CeilingCloakOn` |
| `TrapdoorRelocateSeconds` | removed (the spider stays in its burrow) |

### Trapdoor ambush (outdoors) (`[Trapdoor]`)

| Setting | Default | What it does |
|---|---|---|
| `TrapdoorGripStart` | 0.3 | How tight the grip is the moment the trapdoor spider grabs you. |
| `TrapdoorGripRate` | 0.2 | How fast the trapdoor spider's grip tightens by itself (share of the bar per second). Full grip = dragged under. |
| `TrapdoorMashStep` | 0.07 | How much each press of the struggle key loosens the trapdoor spider's grip. No grip = you break free. |
| `TrapdoorNoSpawnWeather` | Rainy, Stormy, Flooded, Hurricane | Weathers in which there are no trapdoor spiders (a burrow would be under water or mud): the spiders that would have been trapdoor spiders stalk instead. Comma-separated: None, DustClouds, Rainy, Stormy, Foggy, Flooded, Eclipsed, or a modded weather's name as the terminal shows it (Hurricane is Wesley's Weathers' heavy rain). Empty = any weather. Hurricane was added in 1.16.0; an existing config keeps its old value until you add it. |
| `TrapdoorBurrowModel` | true | Build the burrow from the model file trapdoor_burrow.obj next to the mod (lid, earth rim, a vertical tunnel with a silk lining and roots, seen when you are buried). Off, or the file missing: the simple burrow made in code. |

### Stalking and the web pull (`[Stalk]`)

| Setting | Default | What it does |
|---|---|---|
| `WebEscapeMeters` | 7 | A stalked player who gets at least this far away, and 2.5 m further than the spider had got to them, is reeled back in with its web (clear line, nobody looking at the spider). |
| `StalkGrab` | true | When the web reels you in, the spider grabs you and bites at once: a tug-of-war (mash the struggle key) while the venom works. Fill its grip and it wraps you on the spot; break free and it lets go for a while (you are still venomed: get far away before it wears off). Off = it just moves in to bite. |
| `StalkGrabVenomMashPercent` | 60 | How much each struggle press counts in a stalking spider's grab while its venom is in you, compared with fighting a trapdoor spider (100 = the same). Lower = harder to break free. |
| `StalkGrabCooldownSeconds` | 10 | After you break free of a stalking spider's grab (or it is made to let go), how many seconds it leaves you alone before it can chase, stalk or web you again. |

### Cocoon (`[Cocoon]`)

| Setting | Default | What it does |
|---|---|---|
| `DeadStayHanging` | true | When the timer runs out the victim dies but the cocoon stays hanging; the body only appears (and can be picked up) once a teammate cuts the cocoon open. Off = the body drops straight away as before. |

### Haunted masks (`[Mask]`)

| Setting | Default | What it does |
|---|---|---|
| `MaskTrap` | true | A player wrapped while a haunted mask is taking them over is not saved by it: the first time a teammate cuts the cocoon open, the mask finishes the takeover. The player dies and a Masked enemy that looks like them bursts out. |

### Camera while buried (`[Camera]`)

| Setting | Default | What it does |
|---|---|---|
| `UndergroundViewMeters` | 2.5 | While a trapdoor spider has you buried, your camera only sees this many metres once it is under the ground; beyond that it is dark (otherwise you see straight through the ground to the whole map). 0 = off. |
| `UndergroundLightPercent` | 25 | While buried (see UndergroundViewMeters), a faint light in the pocket so your cocoon and the spider are dimly visible instead of black shapes. Percent of the game's own night-vision light. 0 = pitch dark. |
| `BuriedPortMeters` | 2.4 | Buried in a trapdoor burrow (model): how far from the tunnel's middle your camera looks in from, like a viewing port in the tunnel's side. |
| `BuriedPortHeight` | 0.6 | Buried in a trapdoor burrow (model): how far above your cocoon's middle the viewing port is. |

## Added in 1.11.0

### Trapdoor ambush (outdoors) (`[Trapdoor]`)

| Setting | Default | What it does |
|---|---|---|
| `TrapdoorHandPickedSpots` | true | On moons where burrow spots have been hand-picked (the trapdoor_spots.txt file next to the mod, plus any you mark yourself with the testing keys), trapdoor spiders only dig at those spots. With `TrapdoorRouteSpots` on, burrows go beside the walking routes instead, and a hand-picked spot is used only if a route passes near it (all of them again if nothing beside a route is free). A trapdoor spider that has to find itself a burrow later still uses any hand-picked spot. Moons without spots, and Off: with `TrapdoorRouteSpots` on, burrows placed at landing still go beside the walking routes; otherwise, and for a spider that digs later, it picks its own spot. |
| `TrapdoorBurrowWebs` | true | Hang a few of the game's own spider webs on the walls inside the burrow and under the lid (seen when you are buried, or when the lid is open). Only with the burrow model (TrapdoorBurrowModel). |
| `TrapdoorLidFollowsSpider` | true | The lid opens only as far as the spider is out of its burrow and rests on its back, and as the spider sinks a front leg reaches up and pulls the lid shut. Off = the lid snaps fully open or shut. |
| `TrapdoorPeek` | true | Now and then, while someone is near a burrow but not on its trip-lines, the spider lifts its lid a crack for a second or two: a warning for sharp-eyed players. Needs TrapdoorLidFollowsSpider. |
| `TrapdoorStunLetsGo` | true | Stunning a trapdoor spider that is holding someone at its lid, or a stalking spider that has grabbed someone (zap gun, stun grenade), makes it let go, the same as hitting it with a weapon does. |
| `TrapdoorHurtHoldsLid` | true | A trapdoor spider that has been hurt and is back under its lid holds the lid shut for a while: it does not strike or peek, and blows on the lid do nothing (the lid rattles). Off = a hurt spider hides like any other. |
| `TrapdoorHurtHoldSeconds` | 25 | How long (seconds) a hurt spider holds its lid shut after its last blow. Needs TrapdoorHurtHoldsLid. |
| `TrapdoorFootfalls` | true | A trapdoor spider feels footsteps on its silk: sneaking or standing still on the lines is felt closer in. |
| `TrapdoorSpiderTripLineMeters` | 4.9 | How far (metres) from the middle of the real trapdoor spider's burrow someone sets it off; its silk is drawn to match (2.5 to 8). Needs OwnTrapdoorSpider. |
| `TrapdoorRouteSpots` | true | Burrows are dug beside the ways players walk (ship to the entrances, main entrance to the fire exits), in different places from one landing to the next. Hand-picked spots are used too when a route passes near them. Off = as before: hand-picked spots on moons that have them, otherwise the mod picks its own. Host's setting. |
| `TrapdoorSpiderLids` | 3 | How many lids the real trapdoor spider digs (1 to 4). It travels between them underground, so you cannot tell which one it is under. 1 = one lid only. A moon with little room may get fewer. Needs OwnTrapdoorSpider. Host's setting. |
| `TrapdoorRoamWhenNoSpot` | true | If a moon has no free burrow spot for a trapdoor spider, a roaming bunker spider takes its place. Host's setting. |
| `BurrowMinDistanceMeters` | 25 | How far apart outdoor burrows are kept, in metres (tarantulas and trapdoor spiders together). If a moon has no spot that far from the others, the roomiest one left is used, never closer than 25 m. 25 is the lowest that counts: a lower number acts as 25 (8 to 40). A moon with too little room gets fewer burrows or lids. Only the host's setting matters. |

### Rescue (`[Rescue]`)

| Setting | Default | What it does |
|---|---|---|
| `ShovelDigMultiplier` | 0.5 | Digging a buried friend out with a shovel in your hand takes this share of the normal time (0.5 = half as long). 1 = a shovel makes no difference. |

Trapdoor burrow spots are listed in `trapdoor_spots.txt` next to the mod (one line per spot: moon, x, y, z). To change them, turn on `EnableDebugSpawnKey` and use the Testing keys (`DebugMarkSpotKey`, `DebugRemoveSpotKey`): your own spots are saved to `BepInEx/config/Militus.HungToDry.TrapdoorSpots.txt`, which wins over the shipped file for a moon you have marked.

## Added in 1.12.0

### Trapdoor ambush (outdoors) (`[Trapdoor]`)

| Setting | Default | What it does |
|---|---|---|
| `TrapdoorSpiderSize` | 70 | How big a trapdoor spider is, in percent of a normal bunker spider (70 = 30 % smaller). Only trapdoor spiders; 100 = normal size. |
| `TrapdoorTargetsMasked` | true | A Masked enemy that walks onto a waiting trapdoor spider's trip-lines is grabbed too: the spider wraps its legs round it, wins a short tug of war and drags it under, and the Masked is gone. Players can lure a Masked across a burrow. |

### Rescue (`[Rescue]`)

| Setting | Default | What it does |
|---|---|---|
| `AbandonedCocoons` | true | Something happens to a cocoon that is left hanging when the ship takes off. Off = it does not. |
| `AbandonedCocoonSpiders` | 3 | Advanced. The fewest spiders that burst out of an abandoned cocoon when it is cut open (1 to 10). Each cocoon holds a random number between this and `AbandonedCocoonSpidersMax`. |
| `AbandonedCocoonSpidersMax` | 10 | Advanced. The most spiders that burst out of an abandoned cocoon (1 to 10). Same as `AbandonedCocoonSpiders` for a fixed number. |
| `AbandonedCocoonLootChance` | 50 | Advanced. The chance (in percent) that an abandoned cocoon holds a good piece of scrap instead of spiders (0 to 100). 0 = always spiders. |
| `AbandonedCocoonScaleToCrew` | true | Advanced. Fewer spiders burst out when fewer players are alive: at most 2 + 2 per living player (so 4 for one player, 10 for four). Off = the full range every time. |
| `AbandonedCocoonSpiderScale` | 0.3 | Advanced. How big the spiders that burst out of an abandoned cocoon are, as a share of a normal spider (0.15 to 1). |
| `AbandonedCocoonSpiderBite` | 8 | Advanced. How much damage a bite from one of the small spiders that burst out of an abandoned cocoon does (0 to 100). They only bite: they cannot wrap or hang anyone. |

### Manticoil (`[Manticoil]`)

| Setting | Default | What it does |
|---|---|---|
| `FixManticoilDeath` | true | A dead manticoil's body keeps rolling and turning on the ground and never lies still (and one that dies in flight keeps playing its 'falling from the sky' animation). With this on, a flying one is switched to its landed pose and every dead manticoil is stopped where it lies about 2.5 seconds after it dies. |

## Added in 1.13.0

### Jumping spider (`[Jumping]`)

| Setting | Default | What it does |
|---|---|---|
| `JumpingSpiders` | 2 | The most jumping spiders that can turn up outside in one day (0 = none). Needs LethalLib. Only the host's setting matters. |
| `JumpingSpiderChance` | 40 | The chance (in percent), rolled each time you land, that jumping spiders can turn up on that moon at all. Only the host's setting matters. |
| `JumpingSpiderRarity` | 30 | Its spawn weight among the moon's daytime creatures on a day when it can turn up; the game picks it like any other creature. Higher = more likely and sooner. Only the host's setting matters. |
| `JumpingSpiderPrey` | true | A jumping spider hunts manticoils (and snare fleas that end up outdoors): it creeps up, pounces and eats its catch. It takes tulip snakes off players either way. Only the host's setting matters. |
| `JumpingSpiderLatch` | true | After greeting you, it sometimes hops on to your head, rides there harmlessly for a few seconds and jumps off. Only the host's setting matters. |
| `JumpingSpiderTrees` | true | On moons with trees, it sometimes leaps on to a trunk, hops between trunks and comes down again. Only the host's setting matters. |
| `JumpingSpiderHunger` | true | It only hunts manticoils when it is hungry, and a good meal keeps it content for several minutes. Off = it hunts again a minute or two after every meal. Only the host's setting matters. |
| `JumpingSpiderHungerPerMinute` | 6 | How fast it gets hungry (the meter runs 0 to 100; it hunts from 50 and a manticoil takes off 55). Only the host's setting matters. |
| `JumpingSpiderSnakeDelay` | 15 | How many seconds a tulip snake has to have been on a player before the spider will take it off. It also has to see the player from close by (about 7 m). Only the host's setting matters. |

## Added in 1.14.0

### Jumping spider (`[Jumping]`)

| Setting | Default | What it does |
|---|---|---|
| `JumpingSpiderStowaway` | true | The jumping spider can now cloak itself to get where it wants to go. Only the host's setting matters. |

## Added in 1.15.0

### Jumping spider (`[Jumping]`)

| Setting | Default | What it does |
|---|---|---|
| `JumpingSpiderWalls` | true | A jumping spider sometimes leaps on to a wall, a power pole or the underside of a walkway, clings there a while and comes down again. Only the host's setting matters. |
| `JumpingSpiderWallChance` | 0.25 | How likely one of its hops is to become a leap on to a wall or ceiling, when there is a clear one in reach (0 to 1). Only the host's setting matters. |
| `JumpingIdleVariety` | true | Bob's idle choices look at the situation: he does not try to leap on a cruiser when none is in reach, he is less likely to repeat the move he just made, and after a few plain hops in a row he is likelier to try something different. Off = the fixed odds of the settings above. Host's setting. |
| `JumpingSpiderRagdoll` | true | A jumping spider that is killed goes limp and tumbles to the ground instead of lying stiff on its back. Only the host's setting matters. |
| `PetFetchesScrap` | true | A jumping spider that has become one of the crew may learn a trick or two from watching you work. Only the host's setting matters. |
| `PetFetchLearnSeconds` | 60 | How long it has to watch before it learns (0 to 900 seconds). Only the host's setting matters. |
| `PetFetchesPerDay` | 1 | How many times a day it will do it (0 to 10). Only the host's setting matters. |
| `PetFetchMaxWeight` | 20 | The heaviest thing it will bother with, in pounds (0 to 100). Only the host's setting matters. |
| `PetFetchPraiseBonus` | 1 | Good spiders deserve a pet: how many extra times a day each pet earns (0 to 5). Only the host's setting matters. |
| `PetFetchPraiseRemembers` | true | A spider that was praised remembers it the next day. Only the host's setting matters. |
| `PetFavourite` | true | A jumping spider that has become one of the crew may come to have a favourite. |
| `PetFavouriteMopeSeconds` | 60 | How long it takes to get over a bad day (0 = it doesn't let it show). |
| `PetFavouriteComfortCounts` | true | While it is sad, comforting it (E: Comfort) counts toward who its favourite is (once per crewmate each time it is sad; the favourite only changes on a later pet). It does not end the sadness. |

### Festive (`[Festive]`)

| Setting | Default | What it does |
|---|---|---|
| `FestiveHats` | December | When the five little festive hats can turn up as scrap: `December` (by the host's clock), `Always` or `Never`. Needs DawnLib. Only the host's setting matters. |
| `FestiveHatRarity` | 8 | How often each hat turns up (the game's own scrap rarity, 1 to 100; most scrap is between 5 and 100). Only the host's setting matters. |
| `StowawayWearsHats` | true | A hat left in the ship may not stay on the floor for long. Only the host's setting matters. |
| `HatSwapCooldown` | 60 | Seconds before a hat that has been put on can be swapped for another (0 to 600). Only the host's setting matters. |

## Added in 1.15.1

### Jumping spider (`[Jumping]`)

| Setting | Default | What it does |
|---|---|---|
| `StowawayRidesOutWhenFired` | true | When the crew is fired, a jumping spider that has made itself at home on the ship goes too. |

## Added in 1.16.0

### Rescue (`[Rescue]`)

| Setting | Default | What it does |
|---|---|---|
| `AbandonedCocoonInfectedChance` | 30 | Only with Wesley's Enemy Variants installed: the chance (in percent) that a cocoon left behind hatches something nastier than usual. 0 = never. Only the host's setting matters. |
| `AbandonedCocoonInfectedBite` | 12 | How hard those bite (0 to 100). Only the host's setting matters. |

## Added in 1.17.0

### Thieves (`[Thieves]`)

| Setting | Default | What it does |
|---|---|---|
| `LootBugStealChancePercent` | 50 | Chance (0 to 100) that a loot bug that notices a hung victim goes for them. A loot bug that passes may try again later (see `ThiefRetrySeconds`). |
| `LootBugNoticeMeters` | 25 | How close (in metres) a loot bug must be to a hung victim to notice them. |
| `LootBugDropsScrap` | true | A loot bug carrying scrap may drop it to go for a hung victim instead. Turn off and loot bugs leave cocoons alone while they carry something. |
| `ThiefNeedsSight` | true | A Bracken or loot bug only notices a hung victim it can see (or one very close by, see `ThiefCloseMeters`). Turn off to notice them by distance alone, even through walls and floors. |
| `ThiefCloseMeters` | 6 | Advanced. Within this many metres (and on the same floor) a Bracken or loot bug notices a victim even without a clear view, and if it can see them from here it is more likely to go for them (see `ThiefCloseBonusPercent`). |
| `ThiefCloseBonusPercent` | 30 | Advanced. Added to the steal chance when the Bracken or loot bug can see the victim from close by (`ThiefCloseMeters`). |
| `ThiefRetrySeconds` | 20 | Advanced. A Bracken or loot bug that passed on a victim, or was put off (a player close by, no way through, took too long), tries again after this many seconds. |
| `ThiefRetryBonusPercent` | 15 | Advanced. Added to the steal chance for every time this Bracken or loot bug has already passed on the same victim. |
| `ThiefMaxTries` | 3 | After passing on the same victim this many times (or being put off this many times), a Bracken or loot bug gives up: it goes back to its nest and wanders as normal. |
| `ThiefIgnoreSeconds` | 60 | After giving up, a Bracken or loot bug ignores that victim for this many seconds. After that it may notice them again and start over. |

### Spider (`[Spider]`)

| Setting | Default | What it does |
|---|---|---|
| `HangMaxCeilingMeters` | 8 | A spider will not hang a victim in a room whose ceiling is higher than this many metres: it carries them to the nearest spot with a lower ceiling first (if there is none close by, it hangs them where it is, still low enough to cut down). Stops cocoons ending up out of reach in very tall rooms. 0 = no limit. Only the host's setting matters. |
| `BehaviouralOverride` | false | Other mods' bunker spider variants built on the game's own bunker spider (for example Boom Variants' Wangerd and Wesley's Infected Bunker Spider) catch, wrap and hang players like this mod's spiders, keeping their own looks and extras; their own acid and spikes don't hurt someone they've caught. Spiders with their own code (Boom Variants' Garnice, Velvet, Palnij, Kabos) are never changed. Only the host's setting matters. A change waits until the ship is back in orbit. |
| `OverrideSpiders` | `""` | Advanced. Pick which other mods' bunker spider variants get this mod's behaviour without turning on `BehaviouralOverride` for all of them: a comma-separated list of spider names, any case, written as the other mod names the creature (the log line starting `[SPIDERMAP]` shows each spider's name). Empty = none. A change waits until the ship is back in orbit. Only the host's setting matters. |

## Added in 1.18.0

### Jumping spider (`[Jumping]`)

| Setting | Default | What it does |
|---|---|---|
| `JumpingSpiderThreatDisplay` | true | A jumping spider rushed by a lone player rears up in a threat display and hisses. If they back off it calms down; if they keep coming it lunges at them as a warning (it stops short), and if they charge again it keeps away from them for a minute. Rushed with other crew close by, it leaps up somewhere high and watches them instead. The named spider never does it. Only the host's setting matters. |

## Added in 1.19.0

### Spider (`[Spider]`)

| Setting | Default | What it does |
|---|---|---|
| `AvoidBadNestRooms` | true | A spider will not make its nest, or hang a victim, in a room with catwalks or drops (such as the big catwalk rooms of the Facility; other interiors are checked by their layout) or in a room that is mostly taller than `HangMaxCeilingMeters`. It picks the nearest good room instead; if there is none close by it stays where it is. Only the host's setting matters. |
| `HangDoorwayMeters` | 5 | A spider will not hang a victim closer than this many metres to a doorway, so the crew has to step into the room to cut them down. If there is no such spot close by it hangs them where it is. 0 = off (0 to 15). Only the host's setting matters. |
| `CobwebSilk` | true | The spiders' silk lines (hang ropes, the web a spider shoots at you, tree-hang strands, the jumping spider's parachute lines) look like thick, gauzy cobweb, and a hang rope fans out into a few strands where it meets the ceiling. Off: the game's own thin squiggly silk thread. Only changes how they look, on your own game; new lines only. |

## Added in 1.20.0

### Jumping spider (`[Jumping]`)

| Setting | Default | What it does |
|---|---|---|
| `PreyBodies` | true | Once your crew has a jumping spider aboard or has named one, the snare fleas, tulip snakes and manticoils you kill leave a small body you can carry (worth nothing). Hold one and press E on the spider to give it. If it isn't hungry it wraps it up and saves it. With SellBodiesFixed installed, its bodies are used instead, so its settings decide what they sell for. |
| `JumpingSpiderBringsCatches` | true | Now and then Bob keeps a catch instead of eating it on the spot: he carries it home to save for later, or leaves it at his favourite's feet. Needs `PreyBodies`, and does nothing with SellBodiesFixed installed. Only the host's setting matters. |
| `PetTreatsTeach` | true | Treats make the named spider a quicker learner, for as long as it lives. Only the host's setting matters. |
| `PetHammockAfterMoons` | 3 | After this many moons with the crew the named spider has finished its home: a funnel web under the lever desk, or a hammock in a corner with Wider Ship or 2 Story Ship (0 = never, up to 30). Only the host's setting matters. In the finished den he steps out to greet you, and webs the way in shut while he sulks. |
| `PetFollowsIntoFacility` | true | Your named jumping spider goes through the main entrance or a fire exit after the crew member it is with (the last one it was within 15 m of on its side of the doors), both ways, whatever it is doing; only helping someone in danger, hauling a body up out of a pit or guarding it, the ship's horn or running home to the ship comes first. A curled-up one, or one gone in alone to get warm, stays where it is. If it has not got through within a few seconds it catches up through the door. Inside it keeps a few metres from them. If it has been near nobody, it goes in when the whole crew is in and out when nobody is left inside. While guarding a dead crewmate it stays in with the body, even after the rest of the crew has left; the ship's horn calls it out, and if the ship takes off it slips out and catches it. Riding in on a head is separate and always on. Only the host's setting matters. |
| `PetAnswersShipHorn` | true | Sounding the ship's loud horn (the pull cord you buy) calls your named jumping spider back to the ship from wherever it is, the facility included. Only helping someone in danger comes first. If it is hauling a body up out of a pit, it gives that up, climbs out and then goes. It does not answer while riding on a head, unless it climbed on there for the cold. A curled-up one ignores the horn. It waits aboard for a minute after the last blast, then goes out again. Only the host's setting matters. |
| `PetHidesFromCompany` | true | If your named jumping spider is out at the Company when the thing behind the counter rumbles or attacks, it gets behind its favourite crewmate and keeps low. Riding a head there, it ducks down. Only the host's setting matters. |
| `PetWatchesRadar` | true | Aboard the ship while somebody is out, your named jumping spider now and then goes and watches the radar monitor. If a crewmate dies while it is watching, it jumps back and stays downcast for a while. Only the host's setting matters. |
| `PetChasesLight` | true | Shine a torch or laser pointer spot on the floor or a wall near your named jumping spider, stand still and move it about: it chases the spot and pounces on it until it tires. Only the host's setting matters. |
| `PetListens` | true | Indoors, your named jumping spider stops and stares toward a monster it can hear but nobody can see yet, and gets low if it is close. Only the host's setting matters. |
| `JumpingSpiderWeatherMoods` | true | Your named jumping spider reacts to the weather: on snowy moons it shivers, huddles and climbs on to your shoulders; too cold, it heads for the ship or into the facility to get warm, and if it cannot in time it curls up until a crew member picks it up. In the rain it stops now and then to drink a droplet. Only the host's setting matters. |
| `PetMedic` | true | With the Injury Overhaul mod installed, the named jumping spider looks after hurt crew members. Needs the Injury Overhaul mod: without it this does nothing. Host's setting. |
| `PetMedicCarriesOutside` | true | The named jumping spider takes a crawling crew member through the main entrance and to the ship, and sets them down just outside it. Off: it stops at the inside of the main entrance and guards them there. Host's setting. |
| `PetMedicCallsWildJumpers` | true | Outdoors, the named jumping spider calls wild jumping spiders over to help it drag a crawling crew member; each one makes the carry faster. Host's setting. |
| `PetMedicNobodyNear` | 15 | Metres. The named jumping spider only tends a hurt crew member when no other living crew member is this near them. Host's setting. |
| `PetMedicLookSeconds` | 5 | Seconds the named jumping spider looks a hurt crew member over before it does anything. Host's setting. |
| `PetMedicLookSecondsFavourite` | 1 | The same, for its favourite crew member. Host's setting. |
| `PetMedicWeaveSeconds` | 3 | Seconds it takes to weave one gauze pad, bandage or tourniquet. Host's setting. |
| `PetMedicGauzeBleed` | 0.6 | How much of a wound's bleeding is left under a web gauze pad (0.6 = 60%). Host's setting. |
| `PetMedicBandageBleed` | 0.5 | How much of the bleeding left under the gauze still gets through the web bandage over it (0.5 with gauze 0.6 = 30% in all). Host's setting. |
| `PetMedicGauzeSeconds` | 180 | Seconds a web gauze pad holds before it gives out. Host's setting. |
| `PetMedicBandageSeconds` | 180 | Seconds a web bandage holds before it gives out. Host's setting. |
| `PetMedicTourniquetSeconds` | 120 | Seconds a web tourniquet (arms and legs only; it stops the bleeding below it) holds before it gives out. With Injury Overhaul 1.8.0 or later his tourniquet is that mod's own and its `TourniquetMinutes` applies instead. Host's setting. |
| `PetMedicCarrySpeedInside` | 1.2 | Metres a second the named jumping spider drags a crawling crew member inside the facility. Host's setting. |
| `PetMedicCarrySpeedOutside` | 2.5 | The same, outdoors on the way to the ship. Host's setting. |
| `PetMedicHelperRange` | 40 | Metres. Wild jumping spiders this near hear the call for help. Host's setting. |
| `PetMedicHelperSpeed` | 0.5 | Metres a second each wild jumping spider that has hold adds to the carry. Host's setting. |
| `PetMedicCarrySpeedMax` | 4 | Metres a second: the fastest the carry gets with helpers. Host's setting. |
| `PetMedicKeepAwaySeconds` | 0 | Seconds before the named jumping spider offers the carry again to a crew member who refused it (jump key). 0 = not until they are back on their feet. Until then it stays on guard beside them and still covers their wounds. Host's setting. |
| `PetNet` | true | The named jumping spider can learn to throw a net. Host's setting. |
| `PetNetKnowsAlready` | false | The named jumping spider can throw a net from the start. Off: it has to learn it. Host's setting. |
| `PetLearnsDigging` | true | The named jumping spider can learn to dig. Host's setting. |
| `PetDigKnowsAlready` | false | The named jumping spider can dig from the start. Off: it has to learn it. Host's setting. |
| `PetMedicKnowsAlready` | false | The named jumping spider knows how to look after hurt crew members from the start. Off: it has to learn it. Host's setting. |
| `PetMedicRestSeconds` | 60 | Seconds before the named jumping spider tends the same crew member again after it has finished with them. Host's setting. |
| `PetLearnsHabits` | true | The named jumping spider picks up its crew's habits. Only the host's setting matters. |
| `PetRidingLearnRate` | 2 | How fast the named jumping spider learns from what you do while it rides on your head (1 = no faster, 2 = twice as fast; 1 to 3). Host's setting. |
| `PetHabitFade` | 0.1 | How much of each habit it forgets every day (0 = never, 0.1 = a tenth). Only the host's setting matters. |
| `CompanionJumper` | true | A female jumping spider, a little bigger, joins your named jumping spider: it dances for a wild one on a moon and she goes home with it (after three moons without one, a wild one comes to it). She then tags along on moons and aboard the ship. She has no tricks of her own. If she is killed, it can meet another from the next moon. She feels the cold with it: on a snowy moon she shivers, stays by it when it is too cold, and curls up beside it. The host decides. |
| `JumpingSpiderMischief` | true | The named jumping spider gets up to mischief: riding on a head, a leg sometimes crosses its rider's view, it drums on their helmet and now and then it holds its front legs across their view till they shake it off; when sulking it webs scrap to the ship floor (hold interact to tear it free). Pets, treats and telling it off change how it behaves over time. Host's setting. |
| `PetSulkAfterMoons` | 3 | If the named spider wants to go out but is kept aboard (a storm, meteor shower or tornado outside) for this many landings in a row, it sulks: drooped at its spot, no greeting or dancing. It cheers up when it gets out on a later moon or you give it a treat (0 = it never sulks this way). |
| `PetGrudgeDays` | 2 | A crewmate who hits the named spider is in its bad books for this many days, counting the day of the hit (0 = off). |
| `PetLeftBehindTreats` | 5 | A named spider left behind in the facility waits on that moon and is furious with the whole crew when you land there again. This many treats win it round (0 = it isn't angry). |
| `PetDenTripsPerLanding` | 3 | How many times each landing the named spider carries a leaf, grass stem, twig or pebble home to the ship (0 to 10). On the plain ship each one is added to its den; a full den swaps out its oldest. 0 = no trips, and the den gains finds by itself after each moon. Only the host's setting matters. |
| `JumpingSpiderAmbushChance` | 0.33 | How likely it is, each day, that your named spider waits by the ship's doors to pretend to pounce on someone running in (0 to 1). Only the host's setting matters. |
| `ZapModsSpareJumpers` | true | The Ship Turret and Utility Drone mods never target jumping spiders. Off: they can be stunned like any other monster. |

### Spider (`[Spider]`)

| Setting | Default | What it does |
|---|---|---|
| `CatchSmallPrey` | true | Bunker spiders inside the facility eat small creatures that walk into their webs: a loot bug walking backwards, a snare flea that dropped and missed, or a low-flying tulip snake if a mod spawns them indoors. Only the host's setting matters. |

### Webs (`[Webs]`)

| Setting | Default | What it does |
|---|---|---|
| `NearbyWebLimit` | 10 | At most this many webs close together, counting every spider's (0 = no limit, up to 100). Stops a room filling up when another mod raises how many webs spiders lay. |
| `NearbyWebMeters` | 10 | Advanced. How far around a new web `NearbyWebLimit` counts, in metres (2 to 50). |

## Added in 1.21.0

### Tarantula (`[Trapdoor]`)

| Setting | Default | What it does |
|---|---|---|
| `TarantulaReplacesTrapdoor` | true | The trapdoor spiders are Tarantula Wolf Spiders, and outdoor bunker spiders only stalk or wait in trees. Off = the old trapdoor spider. Needs a restart. |
| `TarantulaHuntHour` | 18 | The hour (24-hour clock, 18 = 6 PM) from which tarantulas leave their burrows to hunt. 24 = they never come out. |
| `TarantulaSeeStill` | 4 | Metres at which a tarantula sees a player standing still. Its eyesight is poor, and it needs a clear line of sight. |
| `TarantulaSeeMoving` | 18 | Metres at which it sees a moving player (sprinting counts 1.3 times as far, crouching half as far). Needs a clear line of sight, works the same in the dark. |
| `TarantulaSeeLight` | 30 | Metres at which it sees a player's flashlight at night. Needs a clear line of sight. |
| `TarantulaFeelRange` | 15 | Its main sense: metres at which it feels a walking player's footsteps through the ground, through walls. Sprinting is felt twice as far, crouching a fifth as far, standing still not at all. 0 = off. |
| `TarantulaHearVoice` | 25 | Metres at which it hears a player talking on the mic, through walls. 0 = off. |
| `TarantulaKeepRange` | 50 | Metres a hunting tarantula keeps following the player it is after (and for 5 seconds after it loses track of them). |
| `TarantulaOpenBurrow` | true | An open rocky mound with no lid. Off = the old burrow with a hinged lid and silk trip-lines. Everyone should use the same value. |
| `TarantulaTerritory` | true | Calm eyeless dogs, forest keepers, baboon hawks and feiopars walk round a tarantula's burrow. Host's setting. |
| `TarantulaTerritoryRadius` | 20 | How far round its burrow, in metres, that reaches (5 to 40). Host's setting. |
| `TarantulaFeetAcross` | 6 | How big it is: metres across its feet (3 to 9). Its burrow grows with it. Needs a restart; everyone should use the same value. |
| `TarantulaFootstepPitch` | 0.55 | How deep its footsteps sound (0.3 to 1). Your own setting. |
| `TarantulaFurLayersWarm` | 2 | Fur layers on moons without snow (0 = painted skin only). Your own setting. |
| `TarantulaFurLayersCold` | 4 | Fur layers on snowy moons (0 = none). Your own setting. |
| `TarantulaFurWarmLength` | 0.6 | Fur length on moons without snow, as a share of the snowy length. Your own setting. |
| `TarantulaBoardShip` | true | With the ship doors open, the spider leaps over the back railing and comes inside after a player on their own, then carries its catch out the same way. Off = it only reaches in from the ramp. The host's setting counts. |
| `TarantulaColdHairLength` | 1.5 | How many times as long the Tarantula Wolf Spider's hair strips are on snowy moons (1 to 3; 1 = same as other moons). Each player's own setting. |
| `TarantulaColdHairExtra` | 0.25 | On snowy moons, this share of its hair strips get a second strip turned across them, for a denser coat (0 to 1; 0 = none). Each player's own setting. |
| `TarantulaDrumSeconds` | 1 | Seconds the Tarantula Wolf Spider drums its front legs at its burrow, as a warning, before it charges (0 to 3). 0 = it charges at once. The host's setting counts. |
| `TarantulaBristleSeconds` | 6 | Cornered (rearing at you or fleeing wounded, with you right up close), the Tarantula Wolf Spider kicks bristles that smear your visor for this many seconds (0 to 20). No damage. 0 = off. The host's setting counts. |
| `TarantulaBristleRange` | 3.5 | Metres: how close you have to be to a cornered Tarantula Wolf Spider for it to kick bristles at you (1.5 to 8). The host's setting counts. |

### Jumping spider (`[Jumping]`)

| Setting | Default | What it does |
|---|---|---|
| `JumpingSpiderRescue` | true | A jumping spider goes after anyone tulip snakes carry off. Host's setting. |
| `JumpingSpiderLasso` | true | When someone is drowning near your named jumping spider, it runs to the shore, throws a web lasso and pulls them out of the water. Host's setting. |
| `JumpingSpiderSafetyLine` | true | When you fall into a death pit with your named jumping spider on your head, it leaps to the ledge and hauls you up on a silk line, then rests for a while. It also grips tighter near deadly edges. Host's setting. |
| `SafetyLineMaxLb` | 60 | The most you can carry (in the game's lb) for a new spider's three-strand safety line to hold you. Over the line's limit its strands snap one by one. With practice it weaves a fourth and a fifth strand, each holding a third of this again (60 becomes 80, then 100). Host's setting. |
| `JumpingSpiderPitHoist` | true | Your named jumping spider hauls a dead crewmate's body out of a death pit in the facility on a silk line, then guards it. Host's setting. |
| `JumpingSpiderReel` | true | Your named jumping spider (Bob) can shoot a line of silk at a spot a leap cannot reach (a wall or ledge that is too high, a gap too wide, a roof edge) and pull himself along it. Host's setting. |
| `JumperTarantulaFights` | true | Wild jumping spiders square up to tarantulas, and the named one steps in when its favourite crew member is being hunted. Host's setting. |
| `JumpingSpiderStowawayChance` | 100 | How often a jumping spider moves into the ship, as a percentage of normal (0 = never, 300 = three times as likely, never above 95%). Host's setting. |
| `ClassicLook` | false | The first, simpler model. Lighter on a slow PC. Your own setting; needs a restart. |
| `JumperColours` | true | Each wild jumping spider wears its own colouring (regal black, tan, red, zebra grey, orange-spotted, green or golden), and the crew's named spider keeps his for the whole save. Off: they all look regal. Your own setting, only changes what you see; new spiders only. |

### Fetch toy (`[Fetch toy]`)

| Setting | Default | What it does |
|---|---|---|
| `FetchToy` | true | Sell a plush fly in the ship's store that the named jumping spider brings back. The toy is always loaded, so saved ships keep their toys; this only decides whether it is sold. The host's setting decides for everyone. |
| `FetchToyPrice` | 20 | What it costs (0 to 500). Everyone's terminal shows the host's price. |

### Venom, cocoon and other mods

| Setting | Default | What it does |
|---|---|---|
| `VenomCollapseSeconds` | 4 | `[Venom]` How long a bitten player lies collapsed when no spider is coming for them (0 to 30). |
| `VenomRecoverySeconds` | 4 | `[Venom]` How long the blur and poison tint take to fade afterwards (0.5 to 30). |
| `LeftoverWebbing` | true | `[Cocoon]` Patches of web stay on a freed player's suit for a minute. Your own setting. |
| `TrueTerrorInsideGuard` | true | `[General]` With True Terror Inside: its monsters leave wrapped players alone. Host's setting. |

## Added in 1.22.0

### Funnel web spider (indoors) (`[FunnelWeb]`)

| Setting | Default | What it does |
|---|---|---|
| `FunnelWebs` | (removed) | Removed in 1.23.0 (shelved), the setting no longer does anything. It was: work in progress, off by default. Funnel web spiders: an indoor spider that lines a tunnel against a facility wall with silk and waits behind a hanging silk sheet. Brush one of the trip-lines in front of it and it bursts out, grabs you (the same tug of war as the trapdoor spider) and drags you in head first, then wraps you inside. Crew tear the victim out at the sheet (a knife is faster); a blow while it is still drawing you in makes it let go. A faint creak or click within 6 m is the only warning. Off = none. |
| `FunnelWebsPerMoon` | (removed) | Removed in 1.23.0, the setting no longer does anything. It was: How many funnel web spiders are placed in the facility when a moon with an interior is landed on (placed once the level has generated; fewer if the interior has too few good wall spots; none on moons without monsters). Range 0 to 6. |

### Trapdoor spider (`[Trapdoor]`)

| Setting | Default | What it does |
|---|---|---|
| `OwnTrapdoorSpider` | true | The real trapdoor spider (on by default since 1.23.0; it was off in 1.22.1): a creature of its own that waits under a hinged lid in its burrow, strikes when anything touches the lid's edge, and drags a caught player under (they can be dug out). Each moon's burrows are shared between it and the Tarantula Wolf Spider (see TrapdoorSpiderMoons). Off = only tarantulas. Needs LethalLib and TarantulaReplacesTrapdoor. |
| `TrapdoorMinimumPerMoon` | 2 | How many trapdoor spiders are always waiting outside on every moon (not the Company, and none in the `TrapdoorNoSpawnWeather` weathers). They are placed while the ship is still landing, already dug in at their burrow spots, on top of the moon's normal monsters. 0 = off (0 to 10). Only the host's setting matters. |
| `TrapdoorSpiderMoons` | Experimentation=Trapdoor,Offense=Tarantula | Which burrow spider a moon gets: a comma-separated list of Moon=Trapdoor, Moon=Tarantula or Moon=Mixed (the moon's name or part of it, any case). A moon that is not listed is Mixed: its burrows alternate, trapdoor spider first. |

### Orb weaver (`[OrbWeaver]`)

| Setting | Default | What it does |
|---|---|---|
| `OrbWeaverEnabled` | true | Orb weavers: in the tall rooms of the facility, a spider hangs head-down at the middle of a huge web and waits for anyone who is not paying attention. Off = no orb weavers and no webs. Only the host's setting matters. |
| `OrbWeaverPerInterior` | 2 | Most orb weaver webs in one facility (one per tall room). 0-6. Only the host's setting matters. |
| `OrbWeaverMinCeiling` | 8 | Metres. A room needs a ceiling this high over the spot to hold a web. Only the host's setting matters. |
| `OrbWebHeightOverWalkway` | 6 | Metres. The middle of a web must hang at least this high above the walkways and floors players can stand on beside and under it, catwalks included; a room where it cannot gets none, unless no room in the facility can, and then rooms with 4 m or more are used. Higher = fewer rooms. 0 = no limit. |
| `OrbWebMinWidth` | 7 | Metres. A room where the web cannot be at least this wide gets none. Only the host's setting matters. |
| `OrbWebMaxWidth` | 40 | Metres (6 to 60). The web spans the room wall to wall, but never wider than this. Only the host's setting matters. |
| `OrbWebClearance` | 3 | Metres (2.6 to 6). How high above the floor the bottom edge of the web hangs (people walk under it; a standing player's eyes are about 2.35 m up, so less than 2.6 is not allowed). Only the host's setting matters. |
| `OrbWebInCatwalkRooms` | true | The Facility's only tall rooms are its catwalk and stair rooms, so webs may go there too (only on a clear flat floor, never through a catwalk or railing). Off = webs only in tall rooms without catwalks. Only the host's setting matters. |
| `OrbWebCondensationChance` | 0.4 | Chance (0 to 1) that a facility is damp. In a damp facility condensation beads on the orb weaver webs, so they glint when a torch falls on them. 0 = never, 1 = always. Only the host's setting matters. |
| `OrbWebSlow` | true | Touching an orb web slows you by 30% for 2 seconds (it never holds you). Off = touching only sets off the spider. |
| `OrbWebListens` | true | The orb weaver hunts by sound and movement: under its web, running is caught almost at once and walking or talking soon after, while crouching or standing still in silence is safe for a while. Touching the web still sets it off. Off = it drops on anyone under the web. Only the host's setting matters. |
| `OrbQuietSeconds` | 20 | With `OrbWebListens` on: seconds a crouching or motionless, silent player can stay under an orb web before the spider finds them anyway. 0 = staying quiet is always safe (0 to 120). Only the host's setting matters. |
| `OrbHideSeconds` | 10 | Seconds the spider hides curled up on the floor after being hit or stunned, before it climbs back. Only the host's setting matters. |
| `OrbRestSeconds` | 12 | Seconds the spider rests at the hub after a snatch before it will drop again. Only the host's setting matters. |
| `OrbWebVisibility` | 0.35 | How easy the orb weaver's web is to see (0.05 to 1). 1 = bright white silk with full-width strands; lower = darker, greyer, thinner silk that is easy to walk into. Each game draws its own. |
| `OrbDescentSpeed` | 1 | How fast the orb weaver climbs down its line when it drops on a player: 2 = twice as fast, 0.5 = half as fast (0.25 to 4). A slower drop gives the player more time to get away. Only the host's setting matters. |

### Tarantula, lone players and weapons (`[Trapdoor]`)

| Setting | Default | What it does |
|---|---|---|
| `TarantulaLonersOnly` | true | The Tarantula Wolf Spider only goes after a player on their own (including one alone in the ship with the doors open). It slinks away from players who are together. Off = it hunts anyone it notices. |
| `TarantulaGroupRadius` | 20 | Metres: a player with another living player (not cocooned) this close counts as in a group, and the spider leaves them alone. Range 5 to 60. |
| `TarantulaLateBoldness` | 0.8 | The later in the day, the more likely the spider is to go for a group. The chance at the very end of the day that it goes for a group anyway. |
| `TarantulaWeaponFear` | true | The spider feels threatened by a player holding a weapon (shovel, knife, shotgun, sign): it rears up, hisses, and keeps away from that player for 30 seconds. Off = weapons do not scare it. |
| `TarantulaWeaponRange` | 15 | Metres at which a player's weapon makes the spider rear up (it needs a clear line). Range 3 to 40. |
| `TarantulaHoldSeconds` | 60 | Seconds the Tarantula Wolf Spider holds a bitten player at its burrow before it eats them. The crew can drive it off and pull them out in that time. Used when there is more than one player in the game. Range 15 to 300. |
| `TarantulaHoldSoloSeconds` | 30 | The same, when you are the only player in the game, so you are not left waiting long for the end. Range 10 to 300. |

### Jumping spider (`[Jumping]`)

| Setting | Default | What it does |
|---|---|---|
| `JumpingSpiderCatMeows` | true | With the NeedyCats mod: a jumping spider (Bob included) that hears a cat meow close by stops, looks at the cat, tilts its head and then moves away from it for a few seconds. Off: it ignores the cats. Jumpers never pick a cat up to fetch it either way. |
| `JumpingSpiderCatCooldown` | 60 | With the NeedyCats mod: after a jumper has looked at a meowing cat, meows do nothing to it for this many seconds, so it does not stop for every meow. 0 = it reacts to every meow. Range 0 to 600. |

### Camera while buried (`[Camera]`)

| Setting | Default | What it does |
|---|---|---|
| `WrappedLookRange` | 60 | Buried in a trapdoor burrow, how far you can turn your view left and right (half that up and down). 0 = fixed as before, 180 = free look. |

### Spider plushie (`[Plushie]`)

| Setting | Default | What it does |
|---|---|---|
| `SpiderPlushie` | true | A big two-handed plush of Bob that turns up as rare scrap. Squeeze it for a squeak. A jumping spider that sees someone holding one stops to look up at them (your named one waves). Needs DawnLib. Everyone needs the same setting. |
| `SpiderPlushieRarity` | 3 | How often it turns up as scrap (0 to 100; most scrap is between 5 and 100). Host's setting. |

### Mimics (`[General]`)

| Setting | Default | What it does |
|---|---|---|
| `MimicHiss` | true | With the Mimics mod installed: the crew's named spider hisses at a mimic door when it gets close, a warning for the crew. The host's setting counts. |

### Play stats (`[Stats]`)

This one is always your own. It is never taken from the host.

| Setting | Default | What it does |
|---|---|---|
| `Consent` | Unset | `Unset`: the main menu asks you. `Yes`: one anonymous summary is sent after each day, with a random code that changes daily so players can be counted (what's in it is in the README). If what's collected changes, a player who said Yes is asked once more. `No`: nothing is recorded or sent, and the code's secret is deleted. |

## Added in 1.23.0

### Ogre-faced spider (indoors) (`[OgreSpider]`)

| Setting | Default | What it does |
|---|---|---|
| `OgreSpiders` | true | Ogre-faced spiders: an indoor spider that clings to the ceiling above doorways and in dark corners. Walk underneath and it drops on its line and stretches its net over your head: you are blinded and start to suffocate until you tear the webbing off (mash the struggle key; teammates can help; hitting or stunning it as it drops makes it fall back). It then climbs back up, needs about 12 seconds to re-spin the net, and moves to another hiding place every minute or so. Off = none are placed. |
| `OgreSpidersPerMoon` | 2 | How many ogre-faced spiders are placed in the facility when a moon with an interior is landed on (0 to 8; fewer if the interior has too few doorways and dark corners). |

### More settings added in 1.23.0

| Setting | Default | What it does |
|---|---|---|
| `CullHiddenSpiders` (`[General]`) | true | Performance, only on your own game: a trapdoor spider hidden under its lid is not drawn or posed, and a tarantula sitting in its mound far from you updates its legs less often. Nothing about how they behave changes. Turn off if you ever see a spider missing. |
| `JumpingSpiderDamselflies` (`[Jumping]`) | true | Needs the Explosive Damselfly mod (by AlterKI). The named jumping spider (Bob) hunts damselflies: it webs one, the web pulls it down, it sets it off and leaps clear. Other jumping spiders leap away from a damselfly that is chasing someone. Only the host's setting matters. |
| `JumpingSpiderWebShot` (`[Jumping]`) | true | The named jumping spider (Bob) spits a web at a hoarding bug or snare flea that is going for a player next to it: the enemy is held in place for a few seconds. Only the host's setting matters. |
| `OrbStuckSeconds` (`[OrbWeaver]`) | 20 | Seconds (0 to 120) a player snatched by an orb weaver stays stuck to the web in their cocoon before the struggle prompt appears. Fill the bar and the cocoon drops on a silk line to just above the floor, where the crew can cut it down. The host's setting counts for everyone. |

## Added after 1.23.0

| Setting | Default | What it does |
|---|---|---|
| `OrbRebuildEvening` (`[OrbWeaver]`) | true | Each evening the orb weaver takes down its web and spins a fresh one (different torn gaps). While it works the web cannot be touched and the spider does not drop. Off = the web stays as it was. |
| `OrbEveningHour` (`[OrbWeaver]`) | 18 | The hour on the in-game clock (24-hour, 18 = 6 PM) from which the orb weaver rebuilds its web, once it is idle at the hub (10 to 23). Landing after this hour leaves the web as it is. |
| `ButlerSweepsWebs` (`[General]`) | true | With the ProperBritishButler mod: its Butler sweeps spider webs away with his broom when he has nothing else to do and no spider is near. Host's setting; needs a restart. |
| `ButlerWebSpiderRange` (`[General]`) | 12 | How close a living spider has to be to a web, in metres, for the Butler to leave it alone (2 to 40). Host's setting. |
| `SpidersRepairWebs` (`[Webs]`) | true | Spiders slowly string webs again that were cut (by a shovel, knife or anything else). A spider only does it while calm, close to the old spot and with nobody standing near it; webs a Butler swept away are left alone. Only the host's setting matters. |
| `WebRepairDelaySeconds` (`[Webs]`) | 90 | Advanced. How long after a web was cut before its spider starts to repair it, in seconds (5 to 600). |
| `WebRepairIntervalSeconds` (`[Webs]`) | 30 | Advanced. The shortest time between two repairs by the same spider, in seconds (5 to 300). |
| `WebFeelEnabled` (`[Webs]`) | true | The bunker spider feels footsteps near its webs (a walking player close to a web without touching it, or another creature blundering into one) and comes to look at that web. It only alerts the spider: no chase starts unless it then notices the player in its usual way. After a look it ignores that web for 45 seconds. Host's setting counts. |
| `WebFeelMeters` (`[Webs]`) | 3 | How far from a web the spider feels a walking player, in metres. Sprinting doubles it, crouching cuts it to a fifth, standing still is not felt. Walls do not matter. |
| `ShowRescueProgress` (`[Camera]`) | true | While a friend holds the cut key on you, show who it is and how far along they are. Only changes your own screen. |
| `ShowCrewWrapped` (`[Camera]`) | true | While a crewmate hangs in a cocoon, show their name and how long they have left (while you are not wrapped yourself). Only changes your own screen. |
| `HangHeartbeat` (`[Camera]`) | true | In the last 15 seconds of your death timer the timer text pulses and the game's heartbeat plays, faster as time runs out. Uses `VenomHeartbeatVolume`. |
| `WrapEndFade` (`[Camera]`) | true | A short fade from black when a wrap ends because the round ended or the game refused your death, instead of a hard camera cut. |
| `HudColourBlind` (`[Camera]`) | false | Colour-blind friendly: the low-time warning is bright cyan instead of red. |
| `HudScale` (`[Camera]`) | 1 | Size of the wrapped-player text and bars (0.5 to 3; 1 = normal; it also scales with the screen height). |
| `HudTimerHeight` (`[Camera]`) | 0.08 | How far down the screen the "Time left" line sits (0 to 0.6; 0 = top, 0.5 = middle). The other lines follow it. |
| `RecenterKey` (`[Camera]`) | Space | While wrapped, press this to put the camera back behind your cocoon looking at the spider (and zoom back to normal). |
| `VenomWalkSlowPercent` | 50 | While the venom works on a bitten player they walk slower and slower, building up gradually from nothing at the bite to this much slower right before they collapse (50 = half speed; 0 to 90). Only the bitten player's own walking is changed. 0 = no slowdown. |
| `VenomCues` (`[Venom]`) | true | A bitten player's screen darkens at the edges and the sound muffles as the venom takes hold (the walk slowdown, sway and heartbeat are separate). Only changes your own screen and sound. Your own setting: the host's does not replace it. |
| `VenomTremble` (`[Venom]`) | true | A player under the venom's grip trembles and leans forward on other players' screens, so teammates can see what is wrong. Only changes how you see others. Your own setting: the host's does not replace it. |
| `VenomedRescueStagger` (`[Rescue]`) | true | A venomed player trying to cut a friend down has shaking hands: every second or so they lose some progress and stall for a moment. When on, this replaces the flat `VenomedCutMultiplier`. Off = the flat multiplier. Only a venomed rescuer is affected. |
| `RescueGlow` (`[Rescue]`) | true | For the seconds after a rescue (`ImmunitySeconds`) the freed player gives off a faint glow, and sees a countdown. Only changes what you see. Your own setting: the host's does not replace it. |
| `Antidote` (`[Antidote]`) | true | Lets the ship's store sell the antidote and lets it be used: use it (left mouse) while the venom is working on you, before you collapse, and the venom stops and you are not wrapped. Needs DawnLib. The item is always loaded, so saved ships keep working with this off; the setting only decides whether it can be bought and used. The host's setting decides for everyone. |
| `AntidotePrice` (`[Antidote]`) | 60 | What the antidote costs in the store (0 to 1000). Everyone's terminal shows the host's price. |
| `PetDragsApparatus` (`[Jumping]`) | true | The apparatus is a power core and gives off some warmth: with one lying loose in the ship and his den finished, your named jumping spider drags it over beside his den, warms up by it when he is cold, and now and then curls up against it (false = none of this). Only the host's setting matters. |
| `VenomByCrew` (`[Venom]`) | true | The bunker spider picks its bite by how many living, unwrapped crew are near it: venom (which wraps) for a player on their own, sometimes a damage bite with two, only damage bites with three or more. If it venoms one player with another close by, it goes for the other with damage bites, then comes back to wrap the first. Not the tarantula, the trapdoor spider or this mod's other spiders. Only the host's setting matters. |
| `VenomCrewMeters` (`[Venom]`) | 15 | With `VenomByCrew`: how close to the spider (in metres) a player must be to count, walls or not (2 to 100). Only the host's setting matters. |
| `VenomChanceAlone` (`[Venom]`) | 100 | With `VenomByCrew`: percent chance of a venom bite when only the victim is near (0 to 100). Only the host's setting matters. |
| `VenomChanceTwo` (`[Venom]`) | 50 | With `VenomByCrew`: percent chance of a venom bite when two crew are near (0 to 100). Only the host's setting matters. |
| `VenomChanceMore` (`[Venom]`) | 0 | With `VenomByCrew`: percent chance of a venom bite when three or more crew are near (0 to 100). Only the host's setting matters. |
| `CrewBiteDamage` (`[Venom]`) | 90 | With `VenomByCrew`: the damage of a bite given instead of venom (0 to 100; 90 is the game's own). Only the host's setting matters. |
| `CrewBiteGapSeconds` (`[Venom]`) | 2.5 | With `VenomByCrew`: after a venom bite with another player close by, the spider goes straight for that player with damage bites before it comes back for the first. This is the shortest time in seconds between two of those bites, and between damage bites while another player waits to be wrapped (1 to 10). Only the host's setting matters. |
