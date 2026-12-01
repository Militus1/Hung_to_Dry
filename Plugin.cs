using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    [BepInPlugin("Militus.HungToDry", "Hung to Dry", "1.12.0")]
    [BepInDependency("ainavt.lc.lethalconfig", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static ConfigFile Cfg;

        // Repetitive diagnostic detail: only written when DebugLogging is on.
        internal static void Verbose(string message)
        {
            if (Log != null && VerboseLogs != null && VerboseLogs.Value) Log.LogInfo(message);
        }

        internal static void Dbg(string message)
        {
            if (Log != null && DebugLogging != null && DebugLogging.Value) Log.LogInfo(message);
        }

        // All of these can be edited in BepInEx\config\Militus.HungToDry.cfg
        internal static ConfigEntry<float> HoldSeconds;      // safety net: release if the spider never hangs the body
        internal static ConfigEntry<float> HangSeconds;      // time between being hung up and dying
        internal static ConfigEntry<bool> ImmunityEndsOnAttack;  // hitting a monster while immune ends the immunity
        internal static ConfigEntry<float> ImmunitySeconds;  // only used if a victim is released
        internal static ConfigEntry<UnityEngine.InputSystem.Key> CutDownKey;   // hold this near a hung cocoon to rescue
        internal static ConfigEntry<bool> BrackenStaysAfterChase;
        internal static ConfigEntry<float> LootBugCarryHeight;
        internal static ConfigEntry<float> LootBugRearUpDegrees;
        internal static ConfigEntry<bool> LootBugSteals;
        internal static ConfigEntry<bool> BrackenSteals;                       // a Bracken may carry off a hung victim
        internal static ConfigEntry<float> BrackenNoticeMeters;
        internal static ConfigEntry<float> BrackenStealChancePercent;
        internal static ConfigEntry<float> BrackenStealDelaySeconds;
        internal static ConfigEntry<float> BrackenReachMeters;
        internal static ConfigEntry<float> BrackenGiveUpSeconds;
        internal static ConfigEntry<float> BrackenStealExtraSeconds;
        internal static ConfigEntry<bool> NoBlackoutOnBrackenKill;
        internal static ConfigEntry<bool> ShowDeathTimer;
        internal static ConfigEntry<float> BrackenScaredMeters;
        internal static ConfigEntry<string> BrackenCarryStyle;
        internal static ConfigEntry<float> BrackenCarryHeight;
        internal static ConfigEntry<float> BrackenCarryBack;
        internal static ConfigEntry<float> BrackenCarrySide;
        internal static ConfigEntry<float> BrackenCarryPitch;
        internal static ConfigEntry<float> BrackenCarryYaw;
        internal static ConfigEntry<float> BrackenCarryRoll;
        internal static ConfigEntry<float> BrackenDragDistance;
        internal static ConfigEntry<float> BrackenDragHeight;
        internal static ConfigEntry<bool> BrackenDragNormalPose;
        internal static ConfigEntry<bool> BrackenArmOver;
        internal static ConfigEntry<float> BrackenArmUp;
        internal static ConfigEntry<float> BrackenArmIn;
        internal static ConfigEntry<float> BrackenArmForward;
        internal static ConfigEntry<bool> BrackenAmbush;
        internal static ConfigEntry<float> BrackenAmbushMinMeters;
        internal static ConfigEntry<float> BrackenAmbushMaxMeters;
        internal static ConfigEntry<float> BrackenAmbushMaxWaitSeconds;
        internal static ConfigEntry<float> BrackenAmbushPatienceSeconds;
        internal static ConfigEntry<bool> LootBugYield;
        internal static ConfigEntry<float> LootBugYieldMeters;
        internal static ConfigEntry<bool> EmergencyReleaseKey;                // F9 frees yourself instantly (off by default: it skips the whole mechanic)
        internal static ConfigEntry<bool> SuffocationDeath;                    // cause of death shown on scanner/other mods: Suffocation instead of Mauling
        internal static ConfigEntry<bool> WrapOnCatch;                         // wrap the victim where they are caught, then drag
        internal static ConfigEntry<float> StuckSeconds;                        // spider standing still this long while carrying = stuck
        internal static ConfigEntry<float> CarryTimeoutSeconds;                // spider carrying this long without hanging = hang where it is
        internal static ConfigEntry<float> WallReachMeters;                    // how close to its wall spot the spider must get before it hangs a victim
        internal static ConfigEntry<bool> SpiderDropsWhenHit;                  // hit a spider that is carrying a victim and it drops them to fight
        internal static ConfigEntry<UnityEngine.InputSystem.Key> StruggleKey;  // mash this to wriggle free of a dropped cocoon
        internal static ConfigEntry<int> StrugglePresses;                      // presses needed to break free (with no rest)
        internal static ConfigEntry<float> StruggleDecayPerSecond;             // share of the bar lost per second when not pressing
        internal static ConfigEntry<float> DropChaseSeconds;
        internal static ConfigEntry<bool> TrapdoorEnabled;       // outdoor spiders hide under the ground and ambush
        internal static ConfigEntry<float> TrapdoorDepth;
        internal static ConfigEntry<float> TrapdoorReleaseSeconds;
        internal static ConfigEntry<float> DigOutSeconds;
        internal static ConfigEntry<bool> CeilingEnabled;
        internal static ConfigEntry<bool> TreeEnabled;
        internal static ConfigEntry<float> TreeChance;
        internal static ConfigEntry<float> TreeHeight;
        internal static ConfigEntry<float> TreeGap;
        internal static ConfigEntry<float> TreeHangOut;
        internal static ConfigEntry<bool> TreeStalk;
        internal static ConfigEntry<float> StalkTriggerMeters;
        internal static ConfigEntry<float> StalkFootstepPercent;
        internal static ConfigEntry<bool> TreeCloak;
        internal static ConfigEntry<bool> MuffleVoices;
        internal static ConfigEntry<bool> SmoothJoinerSpider;
        internal static ConfigEntry<float> MuffleCutoff;
        internal static ConfigEntry<float> MuffleResonance;
        internal static ConfigEntry<bool> ShowAdvancedInMenu;
        internal static ConfigEntry<float> CeilingWebChance;
        internal static ConfigEntry<float> WebMinSpacing;
        internal static ConfigEntry<float> WrapExtraRolls;
        internal static ConfigEntry<bool> VerboseLogs;
        internal static ConfigEntry<bool> LogAllSounds;
        internal static ConfigEntry<float> TreeCloakAngle;
        internal static ConfigEntry<float> TreeCloakOpacityPercent;
        internal static ConfigEntry<float> TreeCloakLead;
        internal static ConfigEntry<float> TreeCloakStepLead;
        internal static ConfigEntry<bool> WebPull;
        internal static ConfigEntry<bool> WebEvenIfWatched;
        internal static ConfigEntry<float> WebOriginForward;
        internal static ConfigEntry<float> WebOriginUp;
        internal static ConfigEntry<float> WebRange;
        internal static ConfigEntry<float> WebEscapeMeters;
        internal static ConfigEntry<bool> StalkGrab;
        internal static ConfigEntry<float> StalkGrabVenomMashPercent;
        internal static ConfigEntry<float> StalkGrabCooldownSeconds;
        internal static ConfigEntry<float> WebStrength;
        internal static ConfigEntry<float> WebRampSeconds;
        internal static ConfigEntry<float> WebBreakMeters;
        internal static ConfigEntry<float> WebPeakMultiplier;
        internal static ConfigEntry<float> StalkDirectChance;
        internal static ConfigEntry<float> IndoorStalkChance;
        internal static ConfigEntry<float> IndoorStalkTriggerMeters;
        internal static ConfigEntry<float> OutdoorSpawnRarity;
        internal static ConfigEntry<float> TreeLegSpread;
        internal static ConfigEntry<float> CeilingChance;
        internal static ConfigEntry<float> CeilingGap;
        internal static ConfigEntry<float> CeilingTriggerMeters;
        internal static ConfigEntry<float> CeilingRelocateSeconds;
        internal static ConfigEntry<float> CeilingRiseSpeed;
        internal static ConfigEntry<bool> CeilingCloak;
        internal static ConfigEntry<bool> TrapdoorBodyNoCollide;
        internal static ConfigEntry<bool> TrapdoorBurrowModel;
        internal static ConfigEntry<bool> TrapdoorBurrowWebs;
        internal static ConfigEntry<bool> TrapdoorHandPickedSpots;
        internal static ConfigEntry<int> TrapdoorMinimumPerMoon;
        internal static ConfigEntry<bool> TrapdoorLidFollows;
        internal static ConfigEntry<bool> TrapdoorPeek;
        internal static ConfigEntry<bool> TrapdoorStunLetsGo;
        internal static ConfigEntry<float> ShovelDigMultiplier;
        internal static ConfigEntry<UnityEngine.InputSystem.Key> DebugMarkSpotKey; // testing only
        internal static ConfigEntry<UnityEngine.InputSystem.Key> DebugRemoveSpotKey; // testing only
        internal static ConfigEntry<string> TrapdoorNoSpawnWeather;
        internal static ConfigEntry<float> TrapdoorReachMeters, TrapdoorGripRate, TrapdoorMashStep, TrapdoorGripStart;
        internal static ConfigEntry<float> VenomSwaySeconds;
        internal static ConfigEntry<float> VenomReachMeters;
        internal static ConfigEntry<float> VenomSpiderSlowPercent;
        internal static ConfigEntry<float> VenomSwayStrength;
        internal static ConfigEntry<float> VenomSwayStartsAfter;                   // how long the spider hunts the attacker before it goes back for the cocoon
        internal static ConfigEntry<bool> MaskTrap;
        internal static ConfigEntry<bool> DeadStayHanging;
        internal static ConfigEntry<bool> AbandonedCocoons;
        internal static ConfigEntry<bool> TrapdoorTargetsMasked;
        internal static ConfigEntry<int> TrapdoorSpiderSize;
        internal static ConfigEntry<int> AbandonedCocoonSpiders;
        internal static ConfigEntry<int> AbandonedCocoonSpidersMax;
        internal static ConfigEntry<int> AbandonedCocoonLootChance;
        internal static ConfigEntry<bool> AbandonedCocoonScaleToCrew;
        internal static ConfigEntry<float> AbandonedCocoonSpiderScale;
        internal static ConfigEntry<int> AbandonedCocoonSpiderBite;
        internal static ConfigEntry<int> JumpingSpiders;
        internal static ConfigEntry<int> JumpingSpidersOnTreeMoons;
        internal static ConfigEntry<int> JumpingSpiderBite;
        internal static ConfigEntry<int> JumpingSpiderHuntChance;
        internal static ConfigEntry<bool> JumpingSpiderTrees;
        internal static ConfigEntry<bool> JumpingSpiderPrey;
        internal static ConfigEntry<bool> JumpingSpiderHunger;
        internal static ConfigEntry<float> JumpingSpiderHungerPerMinute;
        internal static ConfigEntry<float> JumpingSpiderEatSeconds;
        internal static ConfigEntry<bool> FixManticoilDeath;
        internal static ConfigEntry<float> JumpingSpiderScale;
        internal static ConfigEntry<float> VenomedCutMultiplier;
        internal static ConfigEntry<float> KnifeCutMultiplier;
        internal static ConfigEntry<float> CutDownSeconds;                      // how long the key must be held
        internal static ConfigEntry<bool> DropHeldItems;     // victim drops what they are holding when caught
        internal static ConfigEntry<bool> ChaseBoostEnabled;           // spider speeds up as it closes in (needs line of sight)
        internal static ConfigEntry<float> ChaseBoostMaxPercent;       // extra speed at point-blank range, in percent
        internal static ConfigEntry<float> ChaseBoostFarMeters;        // beyond this distance there is no boost
        internal static ConfigEntry<float> ChaseBoostNearMeters;       // at or inside this distance the boost is at its maximum
        internal static ConfigEntry<float> ChaseBoostRampSeconds;      // seconds to build up from no boost to the maximum
        internal static ConfigEntry<bool> WebAlertEnabled;             // spider sprints to a web a player has disturbed
        internal static ConfigEntry<float> WebAlertPercent;            // extra speed in percent
        internal static ConfigEntry<float> WebAlertFarBonusPercent;    // extra percent added when the spider is far from the web
        internal static ConfigEntry<float> WebAlertFarMeters;          // distance at which the far bonus is at its maximum
        internal static ConfigEntry<float> WebAlertSeconds;            // how long the sprint lasts at most
        internal static ConfigEntry<float> WebCountMultiplier;         // how many webs the spider places (1 = the game's normal 6-8)
        internal static ConfigEntry<float> WebPlaceRateMultiplier;     // how often it places them (1 = normal)
        internal static ConfigEntry<float> PatrolRadiusMultiplier;     // how far from its home it roams while placing webs (1 = normal)
        internal static ConfigEntry<float> HangHeightAboveGround;      // how high above the floor a victim hangs (0 = the game's own height)
        internal static ConfigEntry<bool> WaitingDissolve;             // use the Barber's dissolve effect instead of a plain fade
        internal static ConfigEntry<bool> WaitingFadeEnabled;          // spider fades out while it is waiting, motionless
        internal static ConfigEntry<float> WaitingOpacityPercent;      // how visible it is while waiting (100 = not at all faded)
        internal static ConfigEntry<float> WaitingFadeSeconds;         // how long the fade takes
        internal static ConfigEntry<float> WaitingRevealMeters;        // a player closer than this sees the spider normally
        internal static ConfigEntry<float> UndergroundViewMeters;
        internal static ConfigEntry<float> UndergroundLightPercent;
        internal static ConfigEntry<float> BuriedPortMeters, BuriedPortHeight;            // faint light in the buried pocket              // buried victim's camera: how far they see under the ground
        internal static ConfigEntry<float> LookSensitivity;                   // how fast the mouse turns the cocoon camera
        internal static ConfigEntry<bool> EnableDebugSpawn;                    // testing only: key that spawns a spider
        internal static ConfigEntry<UnityEngine.InputSystem.Key> DebugSpawnKey; // testing only
        internal static ConfigEntry<UnityEngine.InputSystem.Key> DebugCollapseKey; // testing only
        internal static ConfigEntry<UnityEngine.InputSystem.Key> DebugSpawnBrackenKey; // testing only
        internal static ConfigEntry<UnityEngine.InputSystem.Key> DebugSpawnLootBugKey; // testing only
        internal static ConfigEntry<UnityEngine.InputSystem.Key> DebugClearEnemiesKey; // testing only
        internal static ConfigEntry<UnityEngine.InputSystem.Key> DebugFakeHitKey;      // testing only: pretend someone hit the carrying spider
        internal static ConfigEntry<UnityEngine.InputSystem.Key> DebugFakeBiteKey; // testing only
        internal static ConfigEntry<bool> DebugKeysNeedShift; // testing only
        internal static ConfigEntry<bool> DebugLogging;
        internal static ConfigEntry<float> VenomSeconds;
        internal static ConfigEntry<bool> VenomHeartbeat;
        internal static ConfigEntry<float> VenomHeartbeatVolume;
        internal static ConfigEntry<bool> VenomAvoidsWeapons;   //
        internal static ConfigEntry<float> VenomAvoidMeters;      //
        internal static ConfigEntry<float> VenomHandoverMeters;
        internal static ConfigEntry<float> BiteCooldownSeconds;
        internal static ConfigEntry<float> SpiderFootstepRange;

        private void Awake()
        {
            Log = Logger;
            Cfg = Config;
            // Stops Unity destroying this object when the game changes scene.
            gameObject.hideFlags = HideFlags.HideAndDontSave;

            HoldSeconds = Config.Bind(
                "General", "VictimHoldSeconds", 60f,
                "Safety net: if the spider has NOT hung the victim up after this many seconds, they are released.");
            HangSeconds = Config.Bind(
                "General", "SecondsHangingBeforeDeath", 45f,
                "How many seconds a victim stays hung up before they die.");
            ImmunitySeconds = Config.Bind(
                "General", "ImmunitySeconds", 10f,
                "Seconds after a release during which no monster (spider, Bracken, loot bug) can target the freed player.");
            ImmunityEndsOnAttack = Config.Bind(
                "General", "ImmunityEndsOnAttack", true,
                "If a freed player hits a monster while they are still immune, the immunity ends straight away (so a rescue cannot be used as a free window to attack).");
            DropHeldItems = Config.Bind(
                "General", "DropHeldItems", true,
                "Victims drop the items they are holding when they are caught.");
            CutDownKey = Config.Bind(
                "Rescue", "CutDownKey", UnityEngine.InputSystem.Key.E,
                "Hold this key near a hung cocoon to cut the victim down.");
            SpiderDropsWhenHit = Config.Bind(
                "Defend", "SpiderDropsWhenHit", true,
                "Advanced. Hit a spider that is carrying a wrapped player and it drops them to go after you. The victim must then struggle free (or be cut down).");
            StruggleKey = Config.Bind(
                "Defend", "StruggleKey", UnityEngine.InputSystem.Key.E,
                "Advanced. Mash this key to struggle free of a cocoon the spider has dropped.");
            StrugglePresses = Config.Bind(
                "Defend", "StrugglePresses", 14,
                new ConfigDescription("Advanced. How many presses it takes to break free if you never stop.", new AcceptableValueRange<int>(3, 60)));
            StruggleDecayPerSecond = Config.Bind(
                "Defend", "StruggleDecayPerSecond", 0.12f,
                new ConfigDescription("Advanced. Share of the struggle bar that drains each second you are not pressing (0 = never drains).", new AcceptableValueRange<float>(0f, 1f)));
            DropChaseSeconds = Config.Bind(
                "Defend", "DropChaseSeconds", 10f,
                new ConfigDescription("Advanced. Seconds the spider hunts the attacker before it goes back to pick the cocoon up again.", new AcceptableValueRange<float>(3f, 60f)));
            TrapdoorEnabled = Config.Bind(
                "Trapdoor", "TrapdoorSpiders", true,
                "Advanced. Some outdoor spiders become trapdoor spiders: each digs a burrow on open ground (a hand-picked spot where the moon has them), hides under a lid and lays silk trip-lines round it. A player who steps on a line is grabbed and dragged under. The spider never leaves its burrow. Off = no trapdoor spiders: those spiders wander like the game's own spiders.");
            TrapdoorDepth = Config.Bind(
                "Trapdoor", "TrapdoorDepth", 2.2f,
                new ConfigDescription("Advanced. How far under the ground (metres) the spider sinks.", new AcceptableValueRange<float>(0.5f, 6f)));
            // TrapdoorTriggerMeters and TrapdoorRelocateSeconds (1.9.0) are gone: the spider grabs at
            // TrapdoorReachMeters and never moves house. TrapdoorHoldSeconds (20, a testing aid) became
            // TrapdoorReleaseSeconds with 0 = never, under a new name so old config files do not keep the 20.
            TrapdoorReleaseSeconds = Config.Bind(
                "Trapdoor", "TrapdoorReleaseSeconds", 0f,
                new ConfigDescription("Advanced. A victim the spider has dragged underground is let go after this many seconds. 0 = never: they stay buried until a teammate digs them out or the death timer runs out.", new AcceptableValueRange<float>(0f, 300f)));
            // default outdoor mix decided (was StalkDirectChance 70 / TreeChance 100 = no trapdoor spiders at all);
            // trip-lines 3 m (was TrapdoorReachMeters 2.5). New key names because every existing cfg has the old values saved.
            TreeEnabled = Config.Bind(
                "Tree", "TreeSpiders", true,
                "Advanced. Some outdoor spiders (TreeWaitPercent of those that do not stalk directly) walk to a tree, climb up under its branches and drop on a player who walks beneath. The rest are trapdoor spiders, and on a moon with no trees the tree spiders are trapdoor spiders too. Off = no tree spiders.");
            TreeChance = Config.Bind(
                "Tree", "TreeWaitPercent", 70f,
                new ConfigDescription("Advanced. Of the outdoor spiders that do not stalk directly (StalkDirectPercent), the percent that wait in trees; the rest are trapdoor spiders. Defaults 50 / 70 = about 50 % stalkers, 35 % tree spiders, 15 % trapdoor spiders. Decided once per spider, the same on every player's game.", new AcceptableValueRange<float>(0f, 100f)));
            TreeHeight = Config.Bind(
                "Tree", "TreeHeight", 16f,
                new ConfigDescription("Advanced. How high up the trunk (metres) the spider climbs before it waits for someone to pass beneath.", new AcceptableValueRange<float>(2f, 30f)));
            TreeGap = Config.Bind(
                "Tree", "TreeGap", -0.7f,
                new ConfigDescription("Advanced. How far (metres) the spider's feet sit from the trunk's solid surface once it is up. The solid part is wider than the trunk you can see further up, so a negative number pulls it closer to the visible trunk. Lower = closer.", new AcceptableValueRange<float>(-3f, 1f)));
            TreeLegSpread = Config.Bind(
                "Tree", "TreeLegSpread", 100f,
                new ConfigDescription("Advanced. How far the feet spread out sideways while the spider clings to a trunk, as a percentage of normal. 100 = normal, lower pulls the feet in towards the body (a tighter grip), higher spreads them wider.", new AcceptableValueRange<float>(30f, 160f)));
            TreeHangOut = Config.Bind(
                "Tree", "TreeHangOut", 1.2f,
                new ConfigDescription("Advanced. How far out from the trunk (metres) a hung victim's rope hangs. Too small and the cocoon swings into the bark.", new AcceptableValueRange<float>(0.3f, 4f)));
            TreeStalk = Config.Bind(
                "Stalk", "TreeStalk", true,
                "Advanced. A spider waiting in a tree that sees a player nearby (who is not looking at it) drops down and stalks them like the Feiopar: it freezes whenever anyone looks at it, creeps closer when nobody does, then charges. Off = no spider stalks at all: tree spiders only drop on someone directly beneath them, the outdoor spiders that would roam and stalk (StalkDirectPercent) become tree or trapdoor spiders, and indoor ones (IndoorStalkChance) behave as normal or wait on the ceiling.");
            // 12 m (was 25: the tree ambush hardly ever happened). New key names for this, TreeCloakPercent and
            // WebRangeMeters, because every existing cfg has the old values saved; the old lines stay as harmless orphans.
            StalkTriggerMeters = Config.Bind(
                "Stalk", "TreeStalkMeters", 12f,
                new ConfigDescription("Advanced. Outdoors, a player this close (and not looking at the spider) starts the stalk: sideways from the tree for a tree spider, or straight-line for a roaming stalker (inside the facility IndoorStalkTriggerMeters is used instead).", new AcceptableValueRange<float>(4f, 60f)));
            StalkFootstepPercent = Config.Bind(
                "Stalk", "StalkFootstepPercent", 5f,
                new ConfigDescription("Advanced. How loud (percent of normal) the spider's footsteps are while it stalks. Only on the host's game for now.", new AcceptableValueRange<float>(0f, 100f)));
            IndoorStalkChance = Config.Bind(
                "Stalk", "IndoorStalkChance", 50f,
                new ConfigDescription("Advanced. Percent of spiders inside the facility that roam and stalk players (freeze when watched, creep when not, then charge) instead of waiting on the ceiling. Decided once per spider, the same on every player's game. Needs TreeStalk on.", new AcceptableValueRange<float>(0f, 100f)));
            IndoorStalkTriggerMeters = Config.Bind(
                "Stalk", "IndoorStalkTriggerMeters", 15f,
                new ConfigDescription("Advanced. Inside the facility, a player this close (and not looking at the spider) starts the stalk.", new AcceptableValueRange<float>(4f, 40f)));
            VerboseLogs = Config.Bind(
                "Testing", "VerboseLogs", false,
                "Testing only: also write the noisy log lines (every sound while wrapped, the stalk status each second, web reeling, door dumps, spider diag/touch lines, weapon-avoidance and hiding-spot chatter, audio source dumps). Off keeps the console quiet.");
            LogAllSounds = Config.Bind(
                "Testing", "LogAllSounds", false,
                "Testing only (needs DebugLogging and VerboseLogs too): log every sound that starts anywhere, all the time, not just while wrapped. Used to find the name of a sound.");
            WrapExtraRolls = Config.Bind(
                "Cocoon", "WrapExtraRolls", 2f,
                new ConfigDescription("Advanced. How many extra full rolls the victim does while being wrapped. The game's own wrap animation only rolls them for about the first 2 of its 4 seconds, then they hang still. The extra rolls fill the rest of the wrap. 0 = the game's own behaviour.", new AcceptableValueRange<float>(0f, 8f)));
            WebMinSpacing = Config.Bind(
                "Webs", "WebMinSpacing", 3f,
                new ConfigDescription("Advanced. A spider will not lay a new trap web closer than this many metres to one it has already laid (measured between the middles of the strands, and between their ends). Applies to the game's own floor webs and to ceiling webs. 0 = off.", new AcceptableValueRange<float>(0f, 15f)));
            CeilingWebChance = Config.Bind(
                "Webs", "CeilingWebChance", 40f,
                new ConfigDescription("Advanced. Percent chance that, each time a patrolling spider lays a web, it ALSO hangs a strand from the ceiling down to the floor a few metres away (across where you walk). Only spiders indoors with a ceiling above them do this. 0 = off, the game's own webs only.", new AcceptableValueRange<float>(0f, 100f)));
            ShowAdvancedInMenu = Config.Bind(
                "General", "ShowAdvancedInMenu", false,
                "The in-game LethalConfig menu hides the advanced and testing settings so it stays short. Set this to true to show every setting there (restart the game to apply). Every setting is always in this file either way.");
            MuffleVoices = Config.Bind(
                "Cocoon", "MuffleVoices", true,
                "While someone is wrapped in a cocoon, their voice chat sounds muffled to everyone else, the same way the centipede muffles its victim.");
            SmoothJoinerSpider = Config.Bind(
                "Spider", "SmoothJoinerSpider", true,
                "Advanced. On a joining player's game, the spider's body is moved smoothly towards the positions the host sends, instead of jumping from one to the next (the jumps made its legs jitter). Host unaffected.");
            MuffleCutoff = Config.Bind(
                "Cocoon", "MuffleCutoffHz", 500f,
                new ConfigDescription("How muffled a wrapped player's voice is: sounds above this pitch are cut off. Lower is more muffled. The snare flea uses 500.", new AcceptableValueRange<float>(200f, 5000f)));
            MuffleResonance = Config.Bind(
                "Cocoon", "MuffleResonance", 5f,
                new ConfigDescription("How much the muffled voice rings at the cut-off pitch. High values can sound like an echo; 1 is flat. The snare flea uses 5.", new AcceptableValueRange<float>(1f, 10f)));
            TreeCloak = Config.Bind(
                "Stalk", "TreeCloak", true,
                "Advanced. A spider waiting in a tree or stalking dissolves (down to TreeCloakPercent) as soon as a player starts turning towards it, and becomes solid again once nobody is looking at it.");
            TreeCloakOpacityPercent = Config.Bind(
                "Stalk", "TreeCloakPercent", 10f,
                new ConfigDescription("Advanced. How visible (percent) a stalking or tree-waiting spider is while it is dissolved. 0-2 = almost invisible, 10 = the same as the normal waiting fade.", new AcceptableValueRange<float>(0f, 50f)));
            WebPull = Config.Bind(
                "Stalk", "WebPull", true,
                "Advanced. When you try to get away from a stalking spider, it shoots a web line at you and reels you in (like the fox's tongue), then grabs and bites you (see StalkGrab). Snap the line, break the line of sight (get behind a wall) or hit the spider to get loose, but it then charges after you. Off = it just charges.");
            WebEvenIfWatched = Config.Bind(
                "Testing", "WebEvenIfWatched", false,
                "Testing only: the spider shoots its web even while you are looking straight at it (normally it only shoots when nobody is looking), so you can see where the line comes from.");
            WebOriginForward = Config.Bind(
                "Stalk", "WebOriginForward", 0f,
                new ConfigDescription("Advanced. How far (metres) from the spider's abdomen, towards you, the web line starts. 0 = right at the abdomen (the default). Negative = further back, positive = towards the head.", new AcceptableValueRange<float>(-3f, 3f)));
            WebOriginUp = Config.Bind(
                "Stalk", "WebOriginUp", 0.1f,
                new ConfigDescription("Advanced. How high (metres) above the abdomen the web line starts. Negative = lower (the underside of the abdomen, the default).", new AcceptableValueRange<float>(-1.5f, 2f)));
            // the web pull is now the spider's answer to a target GETTING AWAY, not an opening shot.
            // New key names (WebRangeMeters 5 and WebAfterSeconds were dev-only and are saved in test configs).
            WebRange = Config.Bind(
                "Stalk", "WebMaxMeters", 10f,
                new ConfigDescription("Advanced. The furthest a stalking spider shoots its web (keep it below WebBreakMeters, or the line snaps at once).", new AcceptableValueRange<float>(4f, 30f)));
            WebEscapeMeters = Config.Bind(
                "Stalk", "WebEscapeMeters", 7f,
                new ConfigDescription("Advanced. A stalked player who gets at least this far away, and 2.5 m further than the spider had got to them, is reeled back in with its web (clear line, nobody looking at the spider).", new AcceptableValueRange<float>(3.5f, 25f)));
            StalkGrab = Config.Bind(
                "Stalk", "StalkGrab", true,
                "When the web reels you in, the spider grabs you and bites at once: a tug-of-war (mash the struggle key) while the venom works. Fill its grip and it wraps you on the spot; break free and it lets go for a while (you are still venomed: get far away before it wears off). Off = it just moves in to bite.");
            StalkGrabVenomMashPercent = Config.Bind(
                "Stalk", "StalkGrabVenomMashPercent", 60f,
                new ConfigDescription("Advanced. How much each struggle press counts in a stalking spider's grab while its venom is in you, compared with fighting a trapdoor spider (100 = the same). Lower = harder to break free.", new AcceptableValueRange<float>(10f, 100f)));
            StalkGrabCooldownSeconds = Config.Bind(
                "Stalk", "StalkGrabCooldownSeconds", 10f,
                new ConfigDescription("Advanced. After you break free of a stalking spider's grab (or it is made to let go), how many seconds it leaves you alone before it can chase, stalk or web you again.", new AcceptableValueRange<float>(0f, 60f)));
            WebBreakMeters = Config.Bind(
                "Stalk", "WebBreakMeters", 12f,
                new ConfigDescription("Advanced. The web line snaps if you get this far (metres) from the spider while it is pulling you. It shoots from at most WebMaxMeters, so this is how far you can stretch it. Lower = easier to escape.", new AcceptableValueRange<float>(6f, 40f)));
            WebRampSeconds = Config.Bind(
                "Stalk", "WebRampSeconds", 4f,
                new ConfigDescription("Advanced. How many seconds the web takes to build from a light tug up to its full pull. A longer ramp gives you more time to fight it.", new AcceptableValueRange<float>(0.5f, 10f)));
            WebPeakMultiplier = Config.Bind(
                "Stalk", "WebPeakMultiplier", 5f,
                new ConfigDescription("Advanced. How much stronger the pull is at its peak than at the start (the start is 0.8 times WebStrength's base pull). Raise it if sprinting away can still beat the web.", new AcceptableValueRange<float>(1f, 8f)));
            WebStrength = Config.Bind(
                "Stalk", "WebStrength", 1f,
                new ConfigDescription("Advanced. How hard the web line pulls you, as a multiple of the fox tongue's pull. 1 = the same as the fox; lower is easier to resist.", new AcceptableValueRange<float>(0.2f, 2.5f)));
            TreeCloakStepLead = Config.Bind(
                "Stalk", "TreeCloakStepLead", 0.4f,
                new ConfigDescription("Advanced. How far ahead (seconds) the spider looks along its own path. If it is about to step into your view (round a corner, out from behind something), it dissolves before it gets there. 0 = off.", new AcceptableValueRange<float>(0f, 1.5f)));
            TreeCloakLead = Config.Bind(
                "Stalk", "TreeCloakLead", 0.25f,
                new ConfigDescription("Advanced. How far ahead (seconds) the spider predicts where your view is heading. If you are turning towards it, it dissolves this much earlier. 0 = no prediction.", new AcceptableValueRange<float>(0f, 0.6f)));
            TreeCloakAngle = Config.Bind(
                "Stalk", "TreeCloakAngle", 90f,
                new ConfigDescription("Advanced. How close to the centre of a player's view (degrees) the spider must be for it to dissolve. The spider freezes at 67, so a bigger number (the default is 90) makes it dissolve before it freezes, so it dissolves as soon as you start turning towards it. Smaller = it only dissolves when you look almost straight at it.", new AcceptableValueRange<float>(5f, 120f)));
            StalkDirectChance = Config.Bind(
                "Stalk", "StalkDirectPercent", 50f,
                new ConfigDescription("Advanced. Percent of outdoor spiders that roam and stalk players directly, with no tree. Of the rest, TreeWaitPercent wait in trees and the others are trapdoor spiders. Decided once per spider, the same on every player's game.", new AcceptableValueRange<float>(0f, 100f)));
            OutdoorSpawnRarity = Config.Bind(
                "Spawning", "OutdoorSpawnRarity", 20f,
                new ConfigDescription("Advanced. How often bunker spiders are picked as outdoor monsters, compared with the other outdoor monsters (the game's own outdoor monsters use numbers from about 5 to 30). 0 = spiders only spawn inside, as in the normal game. Only the host's setting matters.", new AcceptableValueRange<float>(0f, 200f)));
            CeilingEnabled = Config.Bind(
                "Ceiling", "CeilingSpiders", true,
                "Advanced. A spider inside the facility climbs up to the ceiling, fades almost out of sight (see CeilingCloakOn) and drops on a player who walks underneath.");
            CeilingChance = Config.Bind(
                "Ceiling", "CeilingChance", 100f,
                new ConfigDescription("Advanced. Percent chance that a spider goes to the ceiling to ambush (rolled each time it picks a new spot). The rest of the time it behaves as normal.", new AcceptableValueRange<float>(0f, 100f)));
            CeilingGap = Config.Bind(
                "Ceiling", "CeilingGap", 0.15f,
                new ConfigDescription("Advanced. The gap (metres) between the spider's highest foot and the ceiling once it is in place. 0 = touching.", new AcceptableValueRange<float>(-0.5f, 3f)));
            CeilingTriggerMeters = Config.Bind(
                "Ceiling", "CeilingTriggerMeters", 2.8f,
                new ConfigDescription("Advanced. A player this close (sideways) beneath the spider makes it drop.", new AcceptableValueRange<float>(1f, 10f)));
            CeilingRelocateSeconds = Config.Bind(
                "Ceiling", "CeilingRelocateSeconds", 90f,
                new ConfigDescription("Advanced. If nobody comes underneath for this long, the spider comes down and picks another spot.", new AcceptableValueRange<float>(15f, 600f)));
            // on by default. New key name on purpose: every existing cfg has CeilingCloak = false saved,
            // so the old key would have kept it off for everyone who already has the mod. The old line stays as an orphan.
            CeilingCloak = Config.Bind(
                "Ceiling", "CeilingCloakOn", true,
                "Advanced. On: the spider dissolves like the waiting spider (down to the Spider WaitingOpacityPercent) as it reaches the ceiling, but is never fully invisible. Off: it stays fully solid up there.");
            CeilingRiseSpeed = Config.Bind(
                "Ceiling", "CeilingRiseSpeed", 3f,
                new ConfigDescription("Advanced. How fast (metres per second) the spider climbs up to the ceiling.", new AcceptableValueRange<float>(0.5f, 12f)));
            DigOutSeconds = Config.Bind(
                "Trapdoor", "DigOutSeconds", 6f,
                new ConfigDescription("Advanced. How many seconds a teammate must hold the rescue key at the disturbed earth to dig a buried victim out. The spider stays in its burrow and does not stop you, but anyone left standing on its trip-lines afterwards can be grabbed.", new AcceptableValueRange<float>(1f, 30f)));
            TrapdoorReachMeters = Config.Bind(
                "Trapdoor", "TrapdoorTripLineMeters", 3f,
                new ConfigDescription("Advanced. How far the trapdoor spider's silk trip-lines reach from its lid: a player this close is grabbed.", new AcceptableValueRange<float>(1f, 6f)));
            TrapdoorGripRate = Config.Bind(
                "Trapdoor", "TrapdoorGripRate", 0.2f,
                new ConfigDescription("Advanced. How fast the trapdoor spider's grip tightens by itself (share of the bar per second). Full grip = dragged under.", new AcceptableValueRange<float>(0.02f, 1f)));
            TrapdoorMashStep = Config.Bind(
                "Trapdoor", "TrapdoorMashStep", 0.07f,
                new ConfigDescription("Advanced. How much each press of the struggle key loosens the trapdoor spider's grip. No grip = you break free.", new AcceptableValueRange<float>(0.01f, 0.5f)));
            TrapdoorGripStart = Config.Bind(
                "Trapdoor", "TrapdoorGripStart", 0.3f,
                new ConfigDescription("Advanced. How tight the grip is the moment the trapdoor spider grabs you.", new AcceptableValueRange<float>(0.05f, 0.9f)));
            TrapdoorNoSpawnWeather = Config.Bind(
                "Trapdoor", "TrapdoorNoSpawnWeather", "Rainy, Stormy, Flooded",
                "Advanced. Weathers in which there are no trapdoor spiders (a burrow would be under water or mud): the spiders that would have been trapdoor spiders stalk instead. Comma-separated: None, DustClouds, Rainy, Stormy, Foggy, Flooded, Eclipsed. Empty = any weather.");
            TrapdoorBurrowModel = Config.Bind(
                "Trapdoor", "TrapdoorBurrowModel", true,
                "Advanced. Build the burrow from the model file trapdoor_burrow.obj next to the mod (lid, earth rim, a vertical tunnel with a silk lining and roots, seen when you are buried). Off, or the file missing: the simple burrow made in code.");
            TrapdoorBurrowWebs = Config.Bind(
                "Trapdoor", "TrapdoorBurrowWebs", true,
                "Advanced. Hang a few of the game's own spider webs on the walls inside the burrow and under the lid (seen when you are buried, or when the lid is open). Only with the burrow model (TrapdoorBurrowModel).");
            TrapdoorHandPickedSpots = Config.Bind(
                "Trapdoor", "TrapdoorHandPickedSpots", true,
                "Advanced. On moons where burrow spots have been hand-picked (the trapdoor_spots.txt file next to the mod, plus any you mark yourself with the testing keys), trapdoor spiders only dig at those spots; when they are all taken, an extra spider roams like a normal spider. Moons without spots, and Off: the spider picks its own spot as before.");
            TrapdoorMinimumPerMoon = Config.Bind(
                "Trapdoor", "TrapdoorMinimumPerMoon", 2,
                new ConfigDescription("How many trapdoor spiders are always waiting outside on every moon (not the Company, and none in the TrapdoorNoSpawnWeather weathers). They are placed while the ship is still landing, already dug in at their burrow spots, on top of the moon's normal monsters. 0 = off. Only the host's setting matters.", new AcceptableValueRange<int>(0, 10)));
            TrapdoorLidFollows = Config.Bind(
                "Trapdoor", "TrapdoorLidFollowsSpider", true,
                "Advanced. The lid opens only as far as the spider is out of its burrow and rests on its back, and as the spider sinks a front leg reaches up and pulls the lid shut. Off = the lid snaps fully open or shut.");
            TrapdoorPeek = Config.Bind(
                "Trapdoor", "TrapdoorPeek", true,
                "Advanced. Now and then, while someone is near a burrow but not on its trip-lines, the spider lifts its lid a crack for a second or two: a warning for sharp-eyed players. Needs TrapdoorLidFollowsSpider.");
            TrapdoorStunLetsGo = Config.Bind(
                "Trapdoor", "TrapdoorStunLetsGo", true,
                "Advanced. Stunning a trapdoor spider that is holding someone at its lid (zap gun, stun grenade) makes it let go, the same as hitting it with a weapon does.");
            ShovelDigMultiplier = Config.Bind(
                "Rescue", "ShovelDigMultiplier", 0.5f,
                new ConfigDescription("Digging a buried friend out with a shovel in your hand takes this share of the normal time (0.5 = half as long). 1 = a shovel makes no difference.",
                    new AcceptableValueRange<float>(0.1f, 1f)));
            TrapdoorBodyNoCollide = Config.Bind(
                "Trapdoor", "TrapdoorBodyNoCollide", true,
                "Advanced. While the spider drags a victim underground, switch off every collider and collision on the stand-in body so the ground cannot stop it. The log (lines starting 'Cocoon dump') shows what was blocking it either way.");
            CutDownSeconds = Config.Bind(
                "Rescue", "CutDownSeconds", 4f,
                "How many seconds the key must be held to cut a victim down.");
            DeadStayHanging = Config.Bind(
                "Cocoon", "DeadStayHanging", true,
                "When the timer runs out the victim dies but the cocoon stays hanging; the body only appears (and can be picked up) once a teammate cuts the cocoon open. Off = the body drops straight away as before.");
            TrapdoorSpiderSize = Config.Bind(
                "Trapdoor", "TrapdoorSpiderSize", 70,
                new ConfigDescription("Advanced. How big a trapdoor spider is, in percent of a normal bunker spider (70 = 30 % smaller). Only trapdoor spiders; 100 = normal size.", new AcceptableValueRange<int>(40, 150)));
            TrapdoorTargetsMasked = Config.Bind(
                "Trapdoor", "TrapdoorTargetsMasked", true,
                "Advanced. A Masked enemy that walks onto a waiting trapdoor spider's trip-lines is grabbed too: the spider wraps its legs round it, wins a short tug of war and drags it under, and the Masked is gone. Players can lure a Masked across a burrow.");
            AbandonedCocoons = Config.Bind(
                "Rescue", "AbandonedCocoons", true,
                "Advanced. A cocoon still hanging when the ship takes off is not forgotten: it is waiting for you on that moon the next time you land there with the same save, and cutting it open lets spiders out. Off = nothing is remembered.");
            AbandonedCocoonSpiders = Config.Bind(
                "Rescue", "AbandonedCocoonSpiders", 3,
                "Advanced. The fewest spiders that burst out of an abandoned cocoon when it is cut open (1 to 10). Each cocoon holds a random number between this and AbandonedCocoonSpidersMax.");
            AbandonedCocoonSpidersMax = Config.Bind(
                "Rescue", "AbandonedCocoonSpidersMax", 10,
                "Advanced. The most spiders that burst out of an abandoned cocoon (1 to 10). Same as AbandonedCocoonSpiders for a fixed number.");
            AbandonedCocoonLootChance = Config.Bind(
                "Rescue", "AbandonedCocoonLootChance", 50,
                new ConfigDescription("Advanced. The chance (in percent) that an abandoned cocoon holds a good piece of scrap instead of spiders. 0 = always spiders.", new AcceptableValueRange<int>(0, 100)));
            AbandonedCocoonScaleToCrew = Config.Bind(
                "Rescue", "AbandonedCocoonScaleToCrew", true,
                "Advanced. Fewer spiders burst out when fewer players are alive: at most 2 + 2 per living player (so 4 for one player, 10 for four). Off = the full range every time.");
            AbandonedCocoonSpiderScale = Config.Bind(
                "Rescue", "AbandonedCocoonSpiderScale", 0.3f,
                "Advanced. How big the spiders that burst out of an abandoned cocoon are, as a share of a normal spider (0.15 to 1).");
            AbandonedCocoonSpiderBite = Config.Bind(
                "Rescue", "AbandonedCocoonSpiderBite", 8,
                new ConfigDescription("Advanced. How much damage a bite from one of the small spiders that burst out of an abandoned cocoon does. They only bite: they cannot wrap or hang anyone.", new AcceptableValueRange<int>(0, 100)));
            JumpingSpiders = Config.Bind(
                "Jumping", "JumpingSpiders", 2,
                new ConfigDescription("How many jumping spiders wait hidden outside on every moon (0 = none; the default is 2). A jumping spider is a small spider that stays behind cover, freezes while anyone is looking at it, creeps closer when nobody is, then leaps at a player and bites. Only the host's setting matters.", new AcceptableValueRange<int>(0, 5)));
            JumpingSpidersOnTreeMoons = Config.Bind(
                "Jumping", "JumpingSpidersOnTreeMoons", 0,
                new ConfigDescription("On a moon with trees, at least this many jumping spiders are always placed (up to JumpingSpiders if that is higher), each starting up its own tree and at least 30 m from the others. 0 = no minimum. Only the host's setting matters.", new AcceptableValueRange<int>(0, 5)));
            JumpingSpiderBite = Config.Bind(
                "Jumping", "JumpingSpiderBite", 25,
                new ConfigDescription("How much damage a jumping spider's bite does when its leap lands. It does not wrap or hang anyone.", new AcceptableValueRange<int>(0, 100)));
            JumpingSpiderHuntChance = Config.Bind(
                "Jumping", "JumpingSpiderHuntChance", 60,
                new ConfigDescription("A jumping spider that has noticed a player turns to stare at them for a few seconds without attacking. Then it decides: this is the chance (in percent) that it starts hunting. Otherwise it loses interest and goes back to waiting.", new AcceptableValueRange<int>(0, 100)));
            JumpingSpiderTrees = Config.Bind(
                "Jumping", "JumpingSpiderTrees", true,
                "On moons with trees, a jumping spider waits up a tree, hops from tree to tree towards a player it is hunting (while nobody is looking at it), leaps down at them from about 10 m, and climbs a tree again afterwards. Off = it always stays on the ground.");
            JumpingSpiderPrey = Config.Bind(
                "Jumping", "JumpingSpiderPrey", true,
                "A jumping spider hunts manticoils (the small flying creatures) and tulip snakes: it stalks the nearest one, leaps and kills it. It leaps at a tulip snake even when the snake is clinging to a player, to knock it off (the player is not bitten). Other than for a snake on a player, it only does this while no player is close to it.");
            JumpingSpiderScale = Config.Bind(
                "Jumping", "JumpingSpiderScale", 0.5f,
                "Advanced. How big a jumping spider is, as a share of a normal spider (0.2 to 1).");
            JumpingSpiderHunger = Config.Bind(
                "Jumping", "JumpingSpiderHunger", true,
                "Each jumping spider has a hunger meter. A well-fed one ignores players completely (it does not even stare at them); it only goes after manticoils and tulip snakes once it is a little hungry, and only goes after players when it is properly hungry. Killing prey feeds it: it stands over its kill for a few seconds, eating. Off = the old behaviour (it hunts whatever it sees, less often when other prey is around).");
            JumpingSpiderHungerPerMinute = Config.Bind(
                "Jumping", "JumpingSpiderHungerPerMinute", 6f,
                new ConfigDescription("How fast a jumping spider gets hungry, in points per minute (the meter runs 0 to 100; it hunts prey from 25 and players from 60). A prey kill takes off 45.", new AcceptableValueRange<float>(0f, 30f)));
            JumpingSpiderEatSeconds = Config.Bind(
                "Jumping", "JumpingSpiderEatSeconds", 8f,
                new ConfigDescription("How many seconds a jumping spider stands over its kill, eating.", new AcceptableValueRange<float>(2f, 30f)));
            FixManticoilDeath = Config.Bind(
                "Manticoil", "FixManticoilDeath", true,
                "A dead manticoil's body keeps rolling and turning on the ground and never lies still (and one that dies in flight keeps playing its 'falling from the sky' animation). With this on, a flying one is switched to its landed pose and every dead manticoil is stopped where it lies about 2.5 seconds after it dies.");
            MaskTrap = Config.Bind(
                "Mask", "MaskTrap", true,
                "Advanced. A player wrapped while a haunted mask is taking them over is not saved by it: the first time a teammate cuts the cocoon open, the mask finishes the takeover. The player dies and a Masked enemy that looks like them bursts out.");
            VenomedCutMultiplier = Config.Bind(
                "Rescue", "VenomedCutMultiplier", 3f,
                new ConfigDescription("While you are venomed (bitten, but not yet wrapped) cutting a friend down takes this many times longer, as your muscles stop obeying you. 1 = no change.",
                    new AcceptableValueRange<float>(1f, 10f)));
            KnifeCutMultiplier = Config.Bind(
                "Rescue", "KnifeCutMultiplier", 0.5f,
                new ConfigDescription("Cutting a friend down with a knife in your hand takes this share of the normal time (0.5 = half as long). 1 = a knife makes no difference. Does not apply to digging someone out.",
                    new AcceptableValueRange<float>(0.1f, 1f)));
            CarryTimeoutSeconds = Config.Bind(
                "General", "CarryTimeoutSeconds", 20f,
                "If a spider has been carrying a victim this many seconds without hanging them (for example it cannot find a way to its lair), it hangs them where it is. 0 turns this off.");
            WallReachMeters = Config.Bind(
                "General", "WallReachMeters", 0.8f,
                "How close (in metres) the spider has to get to its hanging spot on the wall before it hangs a victim. The game wants 0.1, which a spider that bumps into a wall or grate may never reach. 0 uses the game's own value.");
            VenomReachMeters = Config.Bind(
                "Venom", "VenomReachMeters", 15f,
                new ConfigDescription("Advanced. When the venom runs out and you collapse, the spider only comes for you if it can actually walk to you: there must be a walkable route, and it must be no longer than this many metres. Otherwise you wake up where you fell (no wrap) and the spider goes back to patrolling. 0 = no limit on the length.", new AcceptableValueRange<float>(0f, 300f)));
            VenomSpiderSlowPercent = Config.Bind(
                "Venom", "VenomSpiderSlowPercent", 50f,
                new ConfigDescription("Advanced. After a bite, while the venom is working on its victim, the spider moves this much slower (50 = half speed), giving the victim a fair chance to run. It returns to normal speed when the victim collapses. 0 = no slowdown.", new AcceptableValueRange<float>(0f, 90f)));
            VenomSwaySeconds = Config.Bind(
                "Venom", "VenomSwaySeconds", 3f,
                new ConfigDescription("Advanced. In the last few seconds of the venom the bitten player is forced to sway: the view drifts left, right, up and down, building up until they collapse. (The forced sideways stagger of the body was removed.) 0 = off.",
                    new AcceptableValueRange<float>(0f, 10f)));
            VenomSwayStartsAfter = Config.Bind(
                "Venom", "VenomSwayStartsAfterSeconds", 4f,
                new ConfigDescription("Advanced. The sway begins this many seconds after the bite and builds until the collapse. -1 = use VenomSwaySeconds instead (the last few seconds only).",
                    new AcceptableValueRange<float>(-1f, 30f)));
            VenomSwayStrength = Config.Bind(
                "Venom", "VenomSwayStrength", 1f,
                new ConfigDescription("Advanced. How hard the forced sway pushes (1 = default).", new AcceptableValueRange<float>(0f, 3f)));
            VenomSeconds = Config.Bind(
                "Venom", "VenomSeconds", 8f,
                new ConfigDescription("How long the bitten player stumbles about under the spider's venom (slowed, dizzy, screen warping) before they collapse and get wrapped. 0 = off: wrapped the instant they are bitten, as in 1.8.1 and earlier. Everyone in the game should use the same value.",
                    new AcceptableValueRange<float>(0f, 30f)));
            VenomHeartbeat = Config.Bind(
                "Venom", "VenomHeartbeat", true,
                "Plays the game's heartbeat sound, getting faster as the venom takes hold. Only the bitten player hears it. Does nothing if the game has no heartbeat sound.");
            VenomHeartbeatVolume = Config.Bind(
                "Venom", "VenomHeartbeatVolume", 3f,
                new ConfigDescription("How loud the venom heartbeat is. 1 = the game's own heartbeat volume (quiet), 3 = loud (default), up to 6. It still starts softer and builds up as the venom takes hold.", new AcceptableValueRange<float>(0f, 6f)));
            VenomAvoidsWeapons = Config.Bind(
                "Venom", "SpiderAvoidsWeapons", true,
                "Advanced. While a bitten player is still stumbling, if they are holding a weapon (shovel, knife, stop sign, shotgun...), the spider backs off and stays out of sight until the venom takes them. Needs VenomSeconds above 0.");
            VenomAvoidMeters = Config.Bind(
                "Venom", "SpiderAvoidMeters", 10f,
                new ConfigDescription("Advanced. How far the spider tries to stay from an armed, bitten player.",
                    new AcceptableValueRange<float>(3f, 30f)));
            VenomHandoverMeters = Config.Bind(
                "Venom", "VenomHandoverMeters", 25f,
                new ConfigDescription("If the spider that bit a player dies while the venom is in them, and ANOTHER living spider is within this many metres, that spider walks over and carries on (wraps and hangs them). 0 = off: the player just collapses, lies there briefly and recovers.",
                    new AcceptableValueRange<float>(0f, 60f)));
            BiteCooldownSeconds = Config.Bind(
                "Venom", "BiteCooldownSeconds", 8f,
                new ConfigDescription("After a spider bites someone, that same spider will not bite anyone else for this many seconds, so a group walking past it is not all caught in one pass (it deals with the first victim first). 0 = off.",
                    new AcceptableValueRange<float>(0f, 60f)));
            EmergencyReleaseKey = Config.Bind(
                "General", "EmergencyReleaseKey", false,
                "Pressing F9 frees you from a cocoon instantly. Off by default because it skips the spider, the hang and the rescue. Turn on if you want a way out if something ever goes wrong (a stuck cocoon is also freed automatically after VictimHoldSeconds).");
            SuffocationDeath = Config.Bind(
                "General", "SuffocationDeath", true,
                "The victim's cause of death is Suffocation (hung and wrapped in silk) instead of Mauling. This is what the scanner shows on the body, and what other mods that read the cause of death will see. Turn off for the old Mauling cause (which also makes the corpse bloody).");
            WrapOnCatch = Config.Bind(
                "General", "WrapOnCatch", true,
                "The spider wraps the victim in silk straight away, where they were caught, and only then drags them to its lair. Turn off for the game's own order (drag first, wrap at the lair).");
            BrackenStaysAfterChase = Config.Bind(
                "Bracken", "StaysAfterChase", true,
                "When a Bracken loses its chase target (its anger runs out) it normally retreats and hides for a while. With this on it goes straight back to stalking instead, so it keeps hanging around its prey.");
            BrackenSteals = Config.Bind(
                "Thieves", "BrackenSteals", true,
                "A Bracken that notices a hung victim may cut them down and carry them off to its own lair. The victim stays wrapped and their death timer keeps running, so teammates can still cut them free wherever the Bracken drops them.");
            BrackenNoticeMeters = Config.Bind(
                "Thieves", "BrackenNoticeMeters", 25f,
                "How close (in metres) a Bracken must be to a hung victim to notice them.");
            BrackenStealChancePercent = Config.Bind(
                "Thieves", "BrackenStealChancePercent", 50f,
                "Chance (0 to 100) that a Bracken that notices a victim goes for them. It rolls once per victim.");
            BrackenStealDelaySeconds = Config.Bind(
                "Thieves", "BrackenStealDelaySeconds", 5f,
                "How long (in seconds) a victim must have been hanging before a Bracken may take them. The Bracken waits next to the cocoon meanwhile, so the spider can finish hanging them first.");
            ShowDeathTimer = Config.Bind(
                "General", "ShowDeathTimer", true,
                "Show a countdown to death: on the cocooned player's screen, and next to the 'cut them down' prompt for rescuers.");
            LootBugSteals = Config.Bind(
                "Thieves", "LootBugSteals", true,
                "Loot bugs may also carry a hung victim off to their nest (they use the same notice, chance, delay and reach settings as the Bracken).");
            LootBugCarryHeight = Config.Bind(
                "Thieves", "LootBugCarryHeight", 2.2f,
                "How high (in metres) above itself a loot bug holds a stolen cocoon, so it is not dragged along the floor.");
            LootBugRearUpDegrees = Config.Bind(
                "Thieves", "LootBugRearUpDegrees", 55f,
                "How far (in degrees) a loot bug rears up on its back legs while holding a stolen cocoon overhead. 0 = stay on all fours. Use a negative number if it tips the wrong way.");
            BrackenStealExtraSeconds = Config.Bind(
                "Thieves", "BrackenStealExtraSeconds", 30f,
                "Extra seconds added to the victim's death timer when a Bracken steals them, so the team has time to find and rescue them.");
            NoBlackoutOnBrackenKill = Config.Bind(
                "Bracken", "NoBlackoutOnBrackenKill", true,
                "If true, the screen does not fade to black when a Bracken kills you (you still die and spectate normally).");
            BrackenReachMeters = Config.Bind(
                "Thieves", "BrackenReachMeters", 2f,
                "How close (in metres, sideways) the Bracken has to get to the victim to take them.");
            BrackenGiveUpSeconds = Config.Bind(
                "Thieves", "BrackenGiveUpSeconds", 45f,
                "A Bracken that has not reached the victim after this many seconds gives up.");
            BrackenScaredMeters = Config.Bind(
                "Thieves", "BrackenScaredMeters", 6f,
                "A Bracken will not go for (or will give up on) a victim while another player is within this many metres of them.");
            BrackenCarryStyle = Config.Bind(
                "Thieves", "BrackenCarryStyle", "Shoulder",
                "How a Bracken carries a stolen cocoon: Shoulder (over its shoulder), Drag (trailing behind it) or Hand (the game's normal carry, held out in front).");
            BrackenCarryHeight = Config.Bind(
                "Thieves", "BrackenCarryHeight", 2.7f,
                "Shoulder style: how high (in metres) above the Bracken's feet the cocoon is held.");
            BrackenCarryBack = Config.Bind(
                "Thieves", "BrackenCarryBack", -0.1f,
                "Shoulder style: how far (in metres) behind the Bracken's middle the cocoon is held. Negative = in front.");
            BrackenCarrySide = Config.Bind(
                "Thieves", "BrackenCarrySide", 0.75f,
                "Shoulder style: how far (in metres) to the Bracken's right the cocoon is held. Negative = left.");
            BrackenCarryPitch = Config.Bind(
                "Thieves", "BrackenCarryPitch", 90f,
                "Shoulder style: tips the cocoon forward or back, in degrees. 90 lays it flat across the shoulder if it hangs upright at 0.");
            BrackenCarryYaw = Config.Bind(
                "Thieves", "BrackenCarryYaw", 0f,
                "Shoulder style: turns the cocoon left or right, in degrees, when seen from above.");
            BrackenCarryRoll = Config.Bind(
                "Thieves", "BrackenCarryRoll", 0f,
                "Shoulder style: rolls the cocoon over onto its side, in degrees.");
            BrackenDragDistance = Config.Bind(
                "Thieves", "BrackenDragDistance", 1.2f,
                "How far (in metres) behind the Bracken the dragged cocoon trails.");
            BrackenDragHeight = Config.Bind(
                "Thieves", "BrackenDragHeight", 0.9f,
                "How high (in metres) above the floor the dragged cocoon is held. Lower drags it along the ground.");
            BrackenDragNormalPose = Config.Bind(
                "Thieves", "BrackenDragNormalPose", true,
                "While carrying a cocoon on its shoulder or dragging it, the Bracken walks in its normal pose instead of the game's arms-out carrying pose. Turn off to keep the carrying pose.");
            BrackenArmOver = Config.Bind(
                "Thieves", "BrackenArmOver", true,
                "While carrying a cocoon on its shoulder, the Bracken's arm on that side is draped up and over the cocoon.");
            BrackenArmUp = Config.Bind(
                "Thieves", "BrackenArmUp", -0.2f,
                "How far (in metres) above the cocoon's carry point the hand rests.");
            BrackenArmIn = Config.Bind(
                "Thieves", "BrackenArmIn", 0.25f,
                "How far (in metres) the hand reaches across towards the Bracken's body from the carry point. Larger puts the hand further over the cocoon.");
            BrackenArmForward = Config.Bind(
                "Thieves", "BrackenArmForward", 0f,
                "How far (in metres) in front of the carry point the hand rests. Negative moves it behind.");
            BrackenAmbush = Config.Bind(
                "Thieves", "BrackenAmbush", true,
                "A Bracken that has noticed a victim being hung hides out of sight, and only comes out to take the cocoon once the spider has hung it and gone invisible. Turn off and it walks straight up to the victim.");
            BrackenAmbushMinMeters = Config.Bind(
                "Thieves", "BrackenAmbushMinMeters", 8f,
                "The closest (in metres) to the hung cocoon that a Bracken's hiding spot can be.");
            BrackenAmbushMaxMeters = Config.Bind(
                "Thieves", "BrackenAmbushMaxMeters", 16f,
                "The furthest (in metres) from the hung cocoon that a Bracken's hiding spot can be.");
            BrackenAmbushPatienceSeconds = Config.Bind(
                "Thieves", "BrackenAmbushPatienceSeconds", 12f,
                "A hiding Bracken normally waits until the spider has gone invisible. If the cocoon has been hung this many seconds and the spider still has not gone, it comes out anyway (as long as no player is close). Stops it hiding until the victim dies.");
            BrackenAmbushMaxWaitSeconds = Config.Bind(
                "Thieves", "BrackenAmbushMaxWaitSeconds", 90f,
                "A hiding Bracken gives up and wanders off if it has not been able to take the cocoon after this many seconds.");
            LootBugYield = Config.Bind(
                "Thieves", "LootBugYield", true,
                "Loot bugs back away from a Bracken that is going for a cocoon (and from the cocoon it is going for), so they do not crowd and block its path.");
            LootBugYieldMeters = Config.Bind(
                "Thieves", "LootBugYieldMeters", 15f,
                "How close (in metres) a loot bug has to be to such a Bracken, or to the cocoon it wants, before it backs away.");
            StuckSeconds = Config.Bind(
                "General", "StuckSeconds", 8f,
                "If a spider stands still this many seconds while carrying a victim, it hangs them where it stands.");

            ChaseBoostEnabled = Config.Bind(
                "Spider", "ChaseBoostEnabled", true,
                "The bunker spider speeds up as it closes in on the player it is chasing, but ONLY while it has a clear line of sight to them. Break line of sight and it slows back down.");
            ChaseBoostMaxPercent = Config.Bind(
                "Spider", "ChaseBoostMaxPercent", 35f,
                "How much faster the spider gets at point-blank range, in percent (35 = 35% faster).");
            ChaseBoostFarMeters = Config.Bind(
                "Spider", "ChaseBoostFarMeters", 20f,
                "Distance in metres beyond which the spider gets no speed boost.");
            ChaseBoostNearMeters = Config.Bind(
                "Spider", "ChaseBoostNearMeters", 4f,
                "Distance in metres at or inside which the spider has its full speed boost.");
            ChaseBoostRampSeconds = Config.Bind(
                "Spider", "ChaseBoostRampSeconds", 2f,
                "Seconds it takes the boost to build up from nothing to the maximum. It fades away about twice as fast.");
            WebAlertEnabled = Config.Bind(
                "Spider", "WebAlertEnabled", true,
                "When a player steps in a web, the spider instantly gets a burst of speed to rush to the disturbed web.");
            WebAlertPercent = Config.Bind(
                "Spider", "WebAlertPercent", 100f,
                "How much faster the spider moves during the web alert, in percent (100 = twice as fast).");
            WebAlertFarBonusPercent = Config.Bind(
                "Spider", "WebAlertFarBonusPercent", 120f,
                "Extra speed (in percent, on top of WebAlertPercent) when the spider is at WebAlertFarMeters or further from the disturbed web. It scales down smoothly as the spider gets closer.");
            WebAlertFarMeters = Config.Bind(
                "Spider", "WebAlertFarMeters", 20f,
                "Distance in metres from the disturbed web at which the spider gets the full far bonus.");
            WebAlertSeconds = Config.Bind(
                "Spider", "WebAlertSeconds", 4f,
                "Maximum seconds the burst lasts. It also ends once the spider reaches the web.");
            WebCountMultiplier = Config.Bind(
                "Spider", "WebCountMultiplier", 2f,
                "Multiplies how many webs each spider places. 1 = the game's normal 6 to 8, 2 = 12 to 16. Host's setting is the one that counts.");
            WebPlaceRateMultiplier = Config.Bind(
                "Spider", "WebPlaceRateMultiplier", 2f,
                "How much faster the spider places webs while patrolling. 1 = normal, 2 = twice as often. Host's setting is the one that counts.");
            PatrolRadiusMultiplier = Config.Bind(
                "Spider", "PatrolRadiusMultiplier", 2f,
                "How much further from its starting area the spider roams while patrolling and placing webs. 1 = normal (about 17 m), 2 = about 34 m. Host's setting is the one that counts.");
            HangHeightAboveGround = Config.Bind(
                "Spider", "HangHeightAboveGround", 1.6f,
                "How high above the floor, in metres, a victim's body hangs (measured to their middle). Because it is measured from the floor, a victim is never out of reach of a rescuer standing there, and never hangs higher than just under the ceiling. Set 0 to use the game's own hanging height. Everyone should use the same value.");
            WaitingDissolve = Config.Bind(
                "Spider", "WaitingDissolve", true,
                "Use the Barber's dissolve effect (the spider breaks up into flickering speckles) instead of a smooth fade. If the Barber's material cannot be found the smooth fade is used.");
            WaitingFadeEnabled = Config.Bind(
                "Spider", "WaitingFadeEnabled", true,
                "While the bunker spider is waiting motionless (not chasing, not carrying anyone) it fades to partly see-through, so it is harder to spot. This is a visual effect on YOUR screen only.");
            WaitingOpacityPercent = Config.Bind(
                "Spider", "WaitingOpacityPercent", 10f,
                "How visible the waiting spider is, in percent. 100 = fully visible (no fade), 0 = invisible.");
            WaitingFadeSeconds = Config.Bind(
                "Spider", "WaitingFadeSeconds", 2f,
                "Seconds the spider takes to fade out once it has been still for a moment. It becomes visible again about four times faster.");
            WaitingRevealMeters = Config.Bind(
                "Spider", "WaitingRevealMeters", 1f,
                "A player closer to the waiting spider than this many metres sees it normally. Set 0 to never reveal it.");
            UndergroundViewMeters = Config.Bind(
                "Camera", "UndergroundViewMeters", 2.5f,
                new ConfigDescription("While a trapdoor spider has you buried, your camera only sees this many metres once it is under the ground; beyond that it is dark (otherwise you see straight through the ground to the whole map). 0 = off.", new AcceptableValueRange<float>(0f, 20f)));
            UndergroundLightPercent = Config.Bind(
                "Camera", "UndergroundLightPercent", 25f,
                new ConfigDescription("While buried (see UndergroundViewMeters), a faint light in the pocket so your cocoon and the spider are dimly visible instead of black shapes. Percent of the game's own night-vision light. 0 = pitch dark.", new AcceptableValueRange<float>(0f, 200f)));
            BuriedPortMeters = Config.Bind(
                "Camera", "BuriedPortMeters", 2.4f,
                new ConfigDescription("Buried in a trapdoor burrow (model): how far from the tunnel's middle your camera looks in from, like a viewing port in the tunnel's side.", new AcceptableValueRange<float>(1f, 5f)));
            BuriedPortHeight = Config.Bind(
                "Camera", "BuriedPortHeight", 0.6f,
                new ConfigDescription("Buried in a trapdoor burrow (model): how far above your cocoon's middle the viewing port is.", new AcceptableValueRange<float>(-1.5f, 2f)));
            LookSensitivity = Config.Bind(
                "Camera", "LookSensitivity", 0.12f,
                "How fast the mouse turns the camera while you are wrapped up. Mouse wheel zooms in and out.");
            EnableDebugSpawn = Config.Bind(
                "Testing", "EnableDebugSpawnKey", false,
                "Testing only: turns on the testing keys (each has its own setting below; defaults on the number pad): Numpad1 spawns a bunker spider, Numpad2 a Bracken and Numpad3 a loot bug in front of the host, Numpad4 fakes a hit on a carrying spider, Numpad5 makes you collapse from the venom, Numpad6 kills every enemy, Numpad7 fakes a spider bite, Numpad8 / NumpadMinus mark and remove trapdoor burrow spots, Numpad9 watches the nearest snare flea in the log. Set this to false for normal play.");
            DebugSpawnKey = Config.Bind(
                "Testing", "DebugSpawnKey", UnityEngine.InputSystem.Key.Numpad1,
                "The key that spawns a bunker spider (host only, needs EnableDebugSpawnKey).");
            DebugSpawnBrackenKey = Config.Bind(
                "Testing", "DebugSpawnBrackenKey", UnityEngine.InputSystem.Key.Numpad2,
                "The key that spawns a Bracken (host only, needs EnableDebugSpawnKey).");
            DebugSpawnLootBugKey = Config.Bind(
                "Testing", "DebugSpawnLootBugKey", UnityEngine.InputSystem.Key.Numpad3,
                "The key that spawns a loot bug (host only, needs EnableDebugSpawnKey).");
            DebugFakeHitKey = Config.Bind(
                "Testing", "DebugFakeHitKey", UnityEngine.InputSystem.Key.Numpad4,
                "The key that pretends someone hit a spider that is carrying a wrapped player, so you can test the drop and the struggle on your own (host only, needs EnableDebugSpawnKey). The spider does not chase anyone.");
            DebugCollapseKey = Config.Bind(
                "Testing", "DebugCollapseKey", UnityEngine.InputSystem.Key.Numpad5,
                "The key that makes you collapse from the venom straight away, while the venom is running (needs EnableDebugSpawnKey). For timing tests with other monsters.");
            DebugClearEnemiesKey = Config.Bind(
                "Testing", "DebugClearEnemiesKey", UnityEngine.InputSystem.Key.Numpad6,
                "The key that kills every enemy on the level (host only, needs EnableDebugSpawnKey). Enemies that cannot die are removed instead.");
            SpiderFootstepRange = Config.Bind(
                "General", "SpiderFootstepRange", 1f,
                new ConfigDescription("How far away the bunker spider's footsteps can be heard, as a fraction of the game's normal distance. 1 = unchanged, 0.5 = half the distance. Only changes what you hear on your own game.",
                    new AcceptableValueRange<float>(0.1f, 1f)));
            DebugLogging = Config.Bind(
                "Testing", "DebugLogging", false,
                "Writes extra, repetitive detail to the log (carry progress, notice-range checks, back-off messages). Leave off unless you are chasing a problem.");
            DebugKeysNeedShift = Config.Bind(
                "Testing", "DebugKeysNeedShift", false,
                "When true, the debug keys (spawn, collapse, fake bite and so on) only work while you hold Shift, so they do not clash with other mods that use the same keys (needs EnableDebugSpawnKey).");
            DebugFakeBiteKey = Config.Bind(
                "Testing", "DebugFakeBiteKey", UnityEngine.InputSystem.Key.Numpad7,
                "The key that pretends the nearest spider just bit you, so the venom starts (needs EnableDebugSpawnKey). For testing what happens when another monster already has you.");
            DebugMarkSpotKey = Config.Bind(
                "Testing", "DebugMarkSpotKey", UnityEngine.InputSystem.Key.Numpad8,
                "Outdoors on a moon: marks a trapdoor burrow spot where you stand (needs EnableDebugSpawnKey). Spots are saved per moon in Militus.HungToDry.TrapdoorSpots.txt in the config folder and shown as green discs while the testing keys are on.");
            DebugRemoveSpotKey = Config.Bind(
                "Testing", "DebugRemoveSpotKey", UnityEngine.InputSystem.Key.NumpadMinus,
                "Removes the marked trapdoor burrow spot nearest to you (within 4 m; needs EnableDebugSpawnKey).");

            CocoonRunner.Ensure(); // exists from startup so the network messages are ready before the first catch
            Harmony harmony = new Harmony("Militus.HungToDry");
            harmony.PatchAll();
            AdvancedHider.Apply(Config);
            try
            {
                // Webs ignore wrapped-up players: patch the web trigger's enter/stay/exit by name.
                Type webTrigger = AccessTools.TypeByName("SandSpiderWebTrap");
                if (webTrigger != null)
                {
                    foreach (string m in new[] { "OnTriggerStay" }) // the only place a web catches a player
                    {
                        System.Reflection.MethodBase mb = AccessTools.Method(webTrigger, m, new[] { typeof(Collider) });
                        if (mb != null) harmony.Patch(mb, prefix: new HarmonyMethod(typeof(WebIgnorePatch), "Prefix"));
                    }
                }
                else Log.LogWarning("Could not find the spider web class; webs may still catch a wrapped player's hidden body.");
            }
            catch (Exception e)
            {
                Log.LogWarning("Web ignore patch failed: " + e.Message);
            }
            try
            {
                System.Reflection.MethodBase targetable = AccessTools.Method(typeof(EnemyAI), "PlayerIsTargetable");
                if (targetable != null)
                {
                    harmony.Patch(targetable, postfix: new HarmonyMethod(typeof(SpiderTargetPatch), "Postfix"));
                }
                else
                {
                    Log.LogWarning("Could not find EnemyAI.PlayerIsTargetable; spiders may re-target frozen players.");
                }
            }
            catch (Exception e)
            {
                Log.LogWarning("Could not patch PlayerIsTargetable: " + e.Message);
            }
            try
            {
                // A wrapped-up player (and the stand-in body the spider carries) must not set off landmines.
                Type mine = AccessTools.TypeByName("Landmine");
                if (mine != null)
                {
                    foreach (string m in new[] { "OnTriggerEnter", "OnTriggerExit" })
                    {
                        System.Reflection.MethodBase mb = AccessTools.Method(mine, m, new[] { typeof(Collider) });
                        if (mb != null) harmony.Patch(mb, prefix: new HarmonyMethod(typeof(LandmineIgnorePatch), "Prefix"));
                    }
                    System.Reflection.MethodBase upd = AccessTools.Method(mine, "Update");
                    if (upd != null) harmony.Patch(upd, prefix: new HarmonyMethod(typeof(LandmineIgnorePatch), "UpdatePrefix"));
                }
                else Log.LogWarning("Could not find the landmine class; a wrapped player may still set mines off.");
            }
            catch (Exception e)
            {
                Log.LogWarning("Landmine patch failed: " + e.Message);
            }
            try
            {
                // Turrets and spike traps look for the real body, which is hidden (but still there) while wrapped.
                Type turret = AccessTools.TypeByName("Turret");
                if (turret != null)
                {
                    System.Reflection.MethodBase mb = AccessTools.Method(turret, "CheckForPlayersInLineOfSight", new[] { typeof(float), typeof(bool) });
                    if (mb != null) harmony.Patch(mb, postfix: new HarmonyMethod(typeof(HazardIgnorePatch), "TurretPostfix"));
                    else Log.LogWarning("Could not find the turret's player check; a wrapped player may still be shot.");
                    // A turret already locked onto someone keeps aiming at their hidden real body (and firing at it) for as long as it
                    // can see it. Treat a wrapped target like a dead one: no line of sight, so it gives up after its 2 s timer.
                    System.Reflection.MethodBase tl = AccessTools.Method(turret, "TurnTowardsTargetIfHasLOS");
                    if (tl != null) harmony.Patch(tl, prefix: new HarmonyMethod(typeof(HazardIgnorePatch), "TurretLosPrefix"));
                    else Log.LogWarning("Could not find the turret's aim code; a turret may keep aiming at a wrapped player.");
                }
                Type spike = AccessTools.TypeByName("SpikeRoofTrap");
                if (spike != null)
                {
                    System.Reflection.MethodBase mb = AccessTools.Method(spike, "OnTriggerStay", new[] { typeof(Collider) });
                    if (mb != null) harmony.Patch(mb, prefix: new HarmonyMethod(typeof(HazardIgnorePatch), "SpikePrefix"));
                    else Log.LogWarning("Could not find the spike trap's crush check; a wrapped player may still be crushed.");
                }
            }
            catch (Exception e)
            {
                Log.LogWarning("Turret / spike trap patch failed: " + e.Message);
            }
            try
            {
                // Spider footsteps that the game plays as one-shot sounds: turn those down as well.
                System.Reflection.MethodBase oneShot = AccessTools.Method(typeof(AudioSource), "PlayOneShot", new Type[] { typeof(AudioClip), typeof(float) });
                // The patch only writes debug log lines now, yet it would run for every sound in the game: only add it when debugging.
                if (oneShot != null && DebugLogging.Value) harmony.Patch(oneShot, prefix: new HarmonyMethod(typeof(SpiderStepSoundPatch), "Prefix"));
            }
            catch (Exception e)
            {
                Log.LogWarning("Could not patch the spider step sounds: " + e.Message);
            }
            try
            {
                // Snare fleas, thumpers and anything else that picks a player by sight or distance must skip a
                // wrapped-up player's hidden body, exactly as the spider already does.
                foreach (string name in new string[] { "GetClosestPlayer", "CheckLineOfSightForPlayer", "CheckLineOfSightForClosestPlayer" })
                {
                    foreach (System.Reflection.MethodInfo mi in typeof(EnemyAI).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance))
                    {
                        if (mi.Name != name || mi.ReturnType != typeof(PlayerControllerB)) continue;
                        harmony.Patch(mi, postfix: new HarmonyMethod(typeof(EnemyPickPlayerPatch), "Postfix"));
                        Dbg("Patched EnemyAI." + name + " so monsters skip wrapped players.");
                    }
                }
                HashSet<System.Reflection.MethodBase> patchedTargets = new HashSet<System.Reflection.MethodBase>();
                foreach (Type t in new Type[] { typeof(CentipedeAI), typeof(CrawlerAI) })
                {
                    foreach (string mn in new string[] { "Update", "DoAIInterval" })
                    {
                        System.Reflection.MethodInfo m = AccessTools.Method(t, mn);
                        if (m == null || !patchedTargets.Add(m)) continue;
                        harmony.Patch(m, postfix: new HarmonyMethod(typeof(EnemyDropTargetPatch), "Postfix"));
                        if (t == typeof(CentipedeAI) && mn == "Update") harmony.Patch(m, prefix: new HarmonyMethod(typeof(EnemyDropTargetPatch), "Prefix"));
                    }
                }
            }
            catch (Exception e)
            {
                Log.LogWarning("Could not patch monster targeting: " + e.Message);
            }
            Log.LogInfo("Hung to Dry 1.12.0 loaded (spider camera, death timer, cut-down rescue, anti-stall).");
        }
    }

    // A tiny object that runs our timers and per-frame jobs. It protects itself from
    // scene changes and recreates itself if it was ever destroyed.
    internal class CocoonRunner : MonoBehaviour
    {
        private static CocoonRunner instance;

        public static void Ensure()
        {
            if (instance != null) return;
            GameObject go = new GameObject("SpiderCocoonRunner");
            go.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(go);
            instance = go.AddComponent<CocoonRunner>();
        }

        public static void Run(IEnumerator routine)
        {
            Ensure();
            instance.StartCoroutine(routine);
        }

        private static GUIStyle timerStyle;
        private static GUIStyle shadowStyle;

        private void OnGUI()
        {
            try
            {
                if (Event.current.type != EventType.Repaint) return;
                if (Plugin.DebugLogging.Value && Cocoon.VenomTimerLeft >= 0f)
                {
                    if (timerStyle == null)
                    {
                        timerStyle = new GUIStyle(GUI.skin.label);
                        timerStyle.alignment = TextAnchor.MiddleCenter;
                        timerStyle.fontStyle = FontStyle.Bold;
                        timerStyle.fontSize = 34;
                        shadowStyle = new GUIStyle(timerStyle);
                        shadowStyle.normal.textColor = Color.black;
                    }
                    timerStyle.normal.textColor = new Color(0.6f, 1f, 0.5f);
                    Rect vr = new Rect(0f, Screen.height * 0.2f, Screen.width, 60f);
                    string vt = "Venom: " + Cocoon.VenomTimerLeft.ToString("0.0") + "s";
                    GUI.Label(new Rect(vr.x + 2f, vr.y + 2f, vr.width, vr.height), vt, shadowStyle);
                    GUI.Label(vr, vt, timerStyle);
                }
                if (Cocoon.StruggleActive)
                {
                    if (timerStyle == null)
                    {
                        timerStyle = new GUIStyle(GUI.skin.label);
                        timerStyle.alignment = TextAnchor.MiddleCenter;
                        timerStyle.fontStyle = FontStyle.Bold;
                        timerStyle.fontSize = 34;
                        shadowStyle = new GUIStyle(timerStyle);
                        shadowStyle.normal.textColor = Color.black;
                    }
                    timerStyle.normal.textColor = new Color(1f, 0.9f, 0.5f);
                    Rect sr = new Rect(0f, Screen.height * 0.12f, Screen.width, 60f);
                    string st = "STRUGGLE! Mash [" + Plugin.StruggleKey.Value + "]";
                    GUI.Label(new Rect(sr.x + 2f, sr.y + 2f, sr.width, sr.height), st, shadowStyle);
                    GUI.Label(sr, st, timerStyle);
                    float bw = Screen.width * 0.3f, bx = (Screen.width - bw) * 0.5f, by = Screen.height * 0.12f + 62f;
                    GUI.color = new Color(0f, 0f, 0f, 0.6f);
                    GUI.DrawTexture(new Rect(bx - 3f, by - 3f, bw + 6f, 22f), Texture2D.whiteTexture);
                    GUI.color = new Color(1f, 0.85f, 0.3f, 0.95f);
                    GUI.DrawTexture(new Rect(bx, by, bw * Cocoon.StruggleBar, 16f), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                }
                if (!Plugin.ShowDeathTimer.Value) return;
                foreach (KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
                {
                    CocoonState s = kv.Value;
                    if (!s.Hung || !Cocoon.IsLocal(s.Player)) continue;
                    float left = Cocoon.SecondsLeft(s);
                    if (timerStyle == null)
                    {
                        timerStyle = new GUIStyle(GUI.skin.label);
                        timerStyle.alignment = TextAnchor.MiddleCenter;
                        timerStyle.fontStyle = FontStyle.Bold;
                        timerStyle.fontSize = 34;
                        shadowStyle = new GUIStyle(timerStyle);
                        shadowStyle.normal.textColor = Color.black;
                    }
                    timerStyle.normal.textColor = left <= 15f ? new Color(1f, 0.25f, 0.2f) : new Color(1f, 0.85f, 0.6f);
                    Rect r = new Rect(0f, Screen.height * 0.08f, Screen.width, 60f);
                    string text = "Time left: " + Cocoon.FormatTime(left);
                    GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), text, shadowStyle);
                    GUI.Label(r, text, timerStyle);
                    break;
                }
            }
            catch (Exception) { }
        }

        private float nextGhostSync;

        private void SyncGhosts()
        {
            if (Time.time < nextGhostSync) return;
            nextGhostSync = Time.time + 0.5f;
            foreach (KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
            {
                CocoonState s = kv.Value;
                if (!s.Hung || s.Player == null || s.Player.isPlayerDead || !Cocoon.IsLocal(s.Player) || s.Player.deadBody == null) continue;
                Transform part = s.Player.deadBody.bodyParts != null && s.Player.deadBody.bodyParts.Length > 6 ? s.Player.deadBody.bodyParts[6].transform : null;
                if (part == null) continue;
                Vector3 a = s.Player.transform.position, b2 = part.position;
                a.y = 0f; b2.y = 0f;
                // Move the real body once per hang. (Moving it every time it is more than 3 m away made it land again and
                // again, with a thud each time, whenever the nearest safe spot was further than that from the cocoon.)
                if (s.Ghosted && Vector3.Distance(b2, s.GhostFor) < 6f) continue;
                if (Vector3.Distance(a, b2) > 3f)
                {
                    s.Ghosted = true; s.GhostFor = b2;
                    Plugin.Dbg("Moving the hidden body of player " + kv.Key + " to the cocoon (it was " + Vector3.Distance(a, b2).ToString("0.0") + " m away).");
                    Cocoon.MoveVictimUnderBody(s.Player, s.Spider);
                }
            }
        }

        // One failing tick must not stop the ones after it (an exception inside Update skips the rest of that frame, every frame).
        // The first failure of each tick is logged, then at most one line every 30 s with how many it has missed.
        private static readonly Dictionary<string, float> tickErrAt = new Dictionary<string, float>();
        private static readonly Dictionary<string, int> tickErrCount = new Dictionary<string, int>();

        private static void TickErr(string name, Exception e)
        {
            try
            {
                int n; tickErrCount.TryGetValue(name, out n); n++; tickErrCount[name] = n;
                float last; if (tickErrAt.TryGetValue(name, out last) && Time.realtimeSinceStartup - last < 30f) return;
                tickErrAt[name] = Time.realtimeSinceStartup;
                Plugin.Log.LogError("Per-frame tick '" + name + "' failed" + (n > 1 ? " (" + n + " times so far)" : "") + ": " + e);
            }
            catch (Exception) { }
        }

        private void Update()
        {
            try { SyncGhosts(); } catch (Exception e) { TickErr("SyncGhosts", e); }
            // Emergency release: press F9 to free yourself if anything ever goes wrong.
            try
            {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (Plugin.EmergencyReleaseKey.Value && keyboard != null && keyboard.f9Key.wasPressedThisFrame)
            {
                Cocoon.EmergencyRelease();
            }
            if (Plugin.EnableDebugSpawn.Value && keyboard != null)
            {
                bool dbgMod = !Plugin.DebugKeysNeedShift.Value || keyboard.shiftKey.isPressed;
                UnityEngine.InputSystem.Controls.KeyControl spawnKey = keyboard[Plugin.DebugSpawnKey.Value];
                if (spawnKey != null && spawnKey.wasPressedThisFrame && dbgMod) DebugSpawn.SpawnSpiderInFrontOfHost();
                UnityEngine.InputSystem.Controls.KeyControl brackenKey = keyboard[Plugin.DebugSpawnBrackenKey.Value];
                if (brackenKey != null && brackenKey.wasPressedThisFrame && dbgMod) DebugSpawn.SpawnInFrontOfHost(typeof(FlowermanAI), "Bracken");
                UnityEngine.InputSystem.Controls.KeyControl bugKey = keyboard[Plugin.DebugSpawnLootBugKey.Value];
                if (bugKey != null && bugKey.wasPressedThisFrame && dbgMod) DebugSpawn.SpawnInFrontOfHost(typeof(HoarderBugAI), "loot bug");
                UnityEngine.InputSystem.Controls.KeyControl collapseKey = keyboard[Plugin.DebugCollapseKey.Value];
                if (collapseKey != null && collapseKey.wasPressedThisFrame && dbgMod) Cocoon.DebugForceCollapse();
                UnityEngine.InputSystem.Controls.KeyControl clearKey = keyboard[Plugin.DebugClearEnemiesKey.Value];
                if (clearKey != null && clearKey.wasPressedThisFrame && dbgMod) DebugSpawn.ClearAllEnemies();
                UnityEngine.InputSystem.Controls.KeyControl fakeHitKey = keyboard[Plugin.DebugFakeHitKey.Value];
                if (fakeHitKey != null && fakeHitKey.wasPressedThisFrame && dbgMod) Cocoon.DebugFakeHit();
                if (keyboard[UnityEngine.InputSystem.Key.Numpad9].wasPressedThisFrame && dbgMod) CocoonRunner.Run(FleaWatch.Run());
                UnityEngine.InputSystem.Controls.KeyControl biteKey = keyboard[Plugin.DebugFakeBiteKey.Value];
                if (biteKey != null && biteKey.wasPressedThisFrame && dbgMod) Cocoon.DebugFakeBite();
                UnityEngine.InputSystem.Controls.KeyControl markKey = keyboard[Plugin.DebugMarkSpotKey.Value];
                if (markKey != null && markKey.wasPressedThisFrame && dbgMod) BurrowSpots.MarkHere();
                UnityEngine.InputSystem.Controls.KeyControl unmarkKey = keyboard[Plugin.DebugRemoveSpotKey.Value];
                if (unmarkKey != null && unmarkKey.wasPressedThisFrame && dbgMod) BurrowSpots.RemoveNearest();
            }
            }
            catch (Exception e) { TickErr("Hotkeys", e); }
            try { BurrowSpots.Tick(); } catch (Exception e) { TickErr("BurrowSpots.Tick", e); }
            try { Cocoon.RemoveDeadVictims(); } catch (Exception e) { TickErr("Cocoon.RemoveDeadVictims", e); }
            try { Cocoon.TickVenomCleanup(); } catch (Exception e) { TickErr("Cocoon.TickVenomCleanup", e); }
            try { Cocoon.TickCorpseDump(); } catch (Exception e) { TickErr("Cocoon.TickCorpseDump", e); }
            try { Cocoon.TickStandIns(); } catch (Exception e) { TickErr("Cocoon.TickStandIns", e); }
            try { TrapdoorBurrow.TickAll(); } catch (Exception e) { TickErr("TrapdoorBurrow.TickAll", e); }
            try { CocoonNet.EnsureRegistered(); } catch (Exception e) { TickErr("CocoonNet.EnsureRegistered", e); }
            try { ConfigSync.Tick(); } catch (Exception e) { TickErr("ConfigSync.Tick", e); }
            try { SoundDebug.Tick(); } catch (Exception e) { TickErr("SoundDebug.Tick", e); }
            try { VoiceMuffle.Tick(); } catch (Exception e) { TickErr("VoiceMuffle.Tick", e); }
            try { OutdoorSync.Tick(); } catch (Exception e) { TickErr("OutdoorSync.Tick", e); }
            try { DepthSync.Tick(); } catch (Exception e) { TickErr("DepthSync.Tick", e); }
            try { Cocoon.WatchSpiders(); } catch (Exception e) { TickErr("Cocoon.WatchSpiders", e); }
            try { Cocoon.TickStruggle(); } catch (Exception e) { TickErr("Cocoon.TickStruggle", e); }
            try { TrapdoorGrip.TickLocal(); } catch (Exception e) { TickErr("TrapdoorGrip.TickLocal", e); }
        }

        private void LateUpdate()
        {
            try { Cocoon.UpdateCameras(); } catch (Exception e) { TickErr("Cocoon.UpdateCameras", e); }
            try { Cocoon.UpdateRescue(); } catch (Exception e) { TickErr("Cocoon.UpdateRescue", e); }
            try { BrackenThief.ArmPose(); } catch (Exception e) { TickErr("BrackenThief.ArmPose", e); }
        }
    }

    // Testing helper: spawns a bunker spider a few metres in front of the host, the same way the
    // game spawns its own enemies. Only works for the host, and only inside a level.

    // Testing only (F5): watches the nearest snare flea for 40 s and logs every particle, line or trail effect on it
    // the moment it starts, stops or changes, so we can see what fires when it shoots up to the ceiling.
    internal static class FleaWatch
    {
        internal static System.Collections.IEnumerator Run()
        {
            Camera cam = Camera.main;
            Vector3 me = cam != null ? cam.transform.position : Vector3.zero;
            CentipedeAI best = null; float bd = 1e9f;
            foreach (CentipedeAI c in UnityEngine.Object.FindObjectsOfType<CentipedeAI>())
            {
                if (c == null || c.isEnemyDead) continue;
                float d = Vector3.Distance(c.transform.position, me);
                if (d < bd) { bd = d; best = c; }
            }
            if (best == null) { Plugin.Log.LogInfo("Flea watch (F5): no snare flea in the level."); yield break; }
            Plugin.Log.LogInfo("=== Flea watch (F5) started on a flea " + bd.ToString("F1") + " m away; 40 s ===");
            List<Component> fxList = new List<Component>();
            foreach (Component c in best.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                if (c is ParticleSystem || c is LineRenderer || c is TrailRenderer || c is Animator || c is AudioSource
                    || c.GetType().Name.IndexOf("VisualEffect", StringComparison.OrdinalIgnoreCase) >= 0) fxList.Add(c);
            }
            Component[] fx = fxList.ToArray();
            foreach (Component c in fx)
                Plugin.Log.LogInfo("Flea part: " + c.GetType().Name + " at " + Path(c.transform, best.transform));
            Dictionary<Component, string> last = new Dictionary<Component, string>();
            float end = Time.time + 40f;
            while (Time.time < end && best != null)
            {
                foreach (Component c in fx)
                {
                    if (c == null) continue;
                    string st = "";
                    ParticleSystem ps = c as ParticleSystem;
                    if (ps != null) st = (ps.isPlaying ? "playing" : "stopped") + " particles>0=" + (ps.particleCount > 0) + " objActive=" + ps.gameObject.activeInHierarchy;
                    LineRenderer lr = c as LineRenderer;
                    if (lr != null) st = "enabled=" + lr.enabled + " objActive=" + lr.gameObject.activeInHierarchy;
                    TrailRenderer tr = c as TrailRenderer;
                    if (tr != null) st = "emitting=" + tr.emitting + " objActive=" + tr.gameObject.activeInHierarchy;
                    AudioSource au = c as AudioSource;
                    if (au != null) st = (au.isPlaying ? "playing " + (au.clip != null ? au.clip.name : "?") : "silent");
                    Animator an = c as Animator;
                    if (an != null) { var info = an.GetCurrentAnimatorClipInfo(0); st = info.Length > 0 ? info[0].clip.name : "none"; }
                    if (st.Length == 0) st = "present";
                    string old;
                    if (!last.TryGetValue(c, out old) || old != st)
                    {
                        last[c] = st;
                        Plugin.Log.LogInfo("Flea fx t=" + (Time.time - (end - 40f)).ToString("F2") + " state=" + best.currentBehaviourStateIndex + " " + c.GetType().Name + " " + Path(c.transform, best.transform) + " -> " + st);
                    }
                }
                yield return null;
            }
            Plugin.Log.LogInfo("=== Flea watch (F5) finished ===");
        }

        private static string Path(Transform t, Transform root)
        {
            string s = t.name;
            while (t.parent != null && t != root) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }
    }

    internal static class DebugSpawn
    {
        private static string PathOf(Transform t)
        {
            string s = t.name;
            int guard = 0;
            while (t.parent != null && guard++ < 8)
            {
                t = t.parent;
                s = t.name + "/" + s;
            }
            return s;
        }

        // Testing helper (F4): writes every Bracken's transform tree to the log (names, local positions
        // and rotations), flagging the ones that look like arm bones, so a carry arm pose can be built.
        internal static void DumpBrackenBones()
        {
            try
            {
                int n = 0;
                foreach (FlowermanAI b in UnityEngine.Object.FindObjectsOfType<FlowermanAI>())
                {
                    if (b == null) continue;
                    n++;
                    Plugin.Log.LogInfo("=== Bracken bones (F4) === carrying=" + (b.carryingPlayerBody) + " scale=" + b.transform.lossyScale.y);
                    Animator an = b.creatureAnimator;
                    if (an != null) Plugin.Log.LogInfo("Animator '" + an.name + "' layers=" + an.layerCount + " applyRootMotion=" + an.applyRootMotion);
                    foreach (Transform t in b.GetComponentsInChildren<Transform>(true))
                    {
                        if (t == null) continue;
                        string path = PathOf(t);
                        string low = t.name.ToLowerInvariant();
                        bool arm = low.Contains("arm") || low.Contains("hand") || low.Contains("shoulder") || low.Contains("clav")
                            || low.Contains("finger") || low.Contains("elbow") || low.Contains("wrist");
                        Plugin.Log.LogInfo("Bone " + (arm ? "[ARM] " : "") + path
                            + " localPos=" + t.localPosition.ToString("F2")
                            + " localRot=" + t.localEulerAngles.ToString("F0"));
                    }
                    foreach (SkinnedMeshRenderer r in b.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (r == null) continue;
                        Plugin.Log.LogInfo("SkinnedMesh '" + r.name + "' rootBone=" + (r.rootBone != null ? r.rootBone.name : "none")
                            + " bones=" + (r.bones != null ? r.bones.Length : 0));
                    }
                }
                if (n == 0) Plugin.Log.LogInfo("Bracken bones (F4): no Bracken in the level. Spawn one with F8 first.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Bracken bone dump failed: " + e.Message);
            }
        }

        // Testing helper (F7): writes to the log everything that could be drawing a floating label
        // near you, so we can see exactly what the "name badge" on a wrapped player really is.
        internal static void DumpLabelsNearby()
        {
            try
            {
                PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (me == null) return;
                Vector3 here = me.transform.position;
                Plugin.Log.LogInfo("=== Label dump (F7) ===");
                foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                {
                    if (p == null || p == me || !p.isPlayerControlled) continue;
                    Plugin.Log.LogInfo("Player " + p.playerClientId + " (" + p.playerUsername + ") cocooned=" + Cocoon.IsCocooned(p)
                        + " canvasActive=" + (p.usernameCanvas != null && p.usernameCanvas.gameObject.activeSelf)
                        + " alpha=" + (p.usernameAlpha != null ? p.usernameAlpha.alpha : -1f)
                        + " dist=" + Vector3.Distance(here, p.transform.position));
                }
                foreach (Canvas c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                {
                    if (c == null || !c.gameObject.activeInHierarchy || c.renderMode != RenderMode.WorldSpace) continue;
                    float d = Vector3.Distance(here, c.transform.position);
                    if (d > 20f) continue;
                    Plugin.Log.LogInfo("WorldCanvas " + PathOf(c.transform) + " dist=" + d);
                }
                foreach (ScanNodeProperties n in UnityEngine.Object.FindObjectsOfType<ScanNodeProperties>())
                {
                    if (n == null || !n.gameObject.activeInHierarchy) continue;
                    float d = Vector3.Distance(here, n.transform.position);
                    if (d > 20f) continue;
                    Plugin.Log.LogInfo("ScanNode '" + n.headerText + "' / '" + n.subText + "' " + PathOf(n.transform) + " dist=" + d);
                }
                // What the spider's body is made of (tells us whether it can be faded out or only recoloured).
                foreach (SandSpiderAI sp in UnityEngine.Object.FindObjectsOfType<SandSpiderAI>())
                {
                    Renderer[] bodies = new Renderer[] { sp.spiderNormalMesh, sp.spiderSafeModeMesh };
                    foreach (Renderer r in bodies)
                    {
                        if (r == null) continue;
                        foreach (Material m in r.sharedMaterials)
                        {
                            if (m == null) continue;
                            Plugin.Log.LogInfo("Spider material '" + m.name + "' on " + r.name
                                + ": shader=" + (m.shader != null ? m.shader.name : "?")
                                + " queue=" + m.renderQueue
                                + " keywords=[" + string.Join(",", m.shaderKeywords) + "]"
                                + " baseColor=" + m.HasProperty("_BaseColor")
                                + " surfaceType=" + (m.HasProperty("_SurfaceType") ? m.GetFloat("_SurfaceType").ToString() : "none")
                                + " alphaCutoff=" + m.HasProperty("_AlphaCutoffEnable"));
                        }
                    }
                }
                Plugin.Log.LogInfo("=== End label dump ===");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Label dump failed: " + e);
            }
        }

        // Testing helper: KILLS every enemy that can die (so their death behaviour plays out as in a real fight);
        // enemies the game does not let die are removed from the level instead. Hung-up victims are left alone.
        internal static void ClearAllEnemies()
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer)
                {
                    Plugin.Log.LogWarning("Clear key: only the host can kill enemies.");
                    return;
                }
                RoundManager rm = RoundManager.Instance;
                int killed = 0, removed = 0;
                foreach (EnemyAI ai in UnityEngine.Object.FindObjectsOfType<EnemyAI>())
                {
                    if (ai == null || ai.isEnemyDead) continue;
                    bool canDie = ai.enemyType != null && (ai.enemyType.canDie || ai.enemyType.destroyOnDeath);
                    if (canDie)
                    {
                        if (ai.IsOwner) ai.KillEnemyOnOwnerClient();
                        else ai.KillEnemyServerRpc(false);
                        killed++;
                        continue;
                    }
                    if (rm != null && rm.SpawnedEnemies != null) rm.SpawnedEnemies.Remove(ai);
                    Unity.Netcode.NetworkObject no = ai.NetworkObject;
                    if (no != null && no.IsSpawned) no.Despawn(true);
                    else UnityEngine.Object.Destroy(ai.gameObject);
                    removed++;
                }
                Plugin.Log.LogInfo("Clear key: killed " + killed + " enemies, removed " + removed + " that cannot die.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Clear key failed: " + e);
            }
        }

        internal static void SpawnSpiderInFrontOfHost()
        {
            SpawnInFrontOfHost(typeof(SandSpiderAI), "bunker spider");
        }

        // Spawns the enemy whose AI component is aiType a few metres in front of the host.
        internal static void SpawnInFrontOfHost(Type aiType, string label)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer)
                {
                    Plugin.Log.LogWarning("Spawn key: only the host can spawn a " + label + ".");
                    return;
                }
                PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (me == null)
                {
                    Plugin.Log.LogWarning("Spawn key: no local player yet.");
                    return;
                }

                EnemyType enemyType = null;
                foreach (EnemyType t in Resources.FindObjectsOfTypeAll<EnemyType>())
                {
                    if (t != null && t.enemyPrefab != null && t.enemyPrefab.GetComponentInChildren(aiType) != null)
                    {
                        enemyType = t;
                        break;
                    }
                }
                if (enemyType == null)
                {
                    Plugin.Log.LogWarning("Spawn key: could not find the " + label + " type.");
                    return;
                }

                Vector3 pos = me.transform.position + me.transform.forward * 7f;
                UnityEngine.AI.NavMeshHit hit;
                if (UnityEngine.AI.NavMesh.SamplePosition(pos, out hit, 8f, UnityEngine.AI.NavMesh.AllAreas)) pos = hit.position;

                GameObject go = UnityEngine.Object.Instantiate(enemyType.enemyPrefab, pos, Quaternion.identity);
                Unity.Netcode.NetworkObject netObj = go.GetComponentInChildren<Unity.Netcode.NetworkObject>();
                if (netObj == null)
                {
                    UnityEngine.Object.Destroy(go);
                    Plugin.Log.LogWarning("Spawn key: the " + label + " prefab has no network object.");
                    return;
                }
                netObj.Spawn(true);
                EnemyAI ai = go.GetComponentInChildren<EnemyAI>();
                if (ai != null && RoundManager.Instance != null && RoundManager.Instance.SpawnedEnemies != null)
                {
                    RoundManager.Instance.SpawnedEnemies.Add(ai);
                }
                Plugin.Log.LogInfo("Spawn key: " + label + " spawned at " + pos + ".");
                // Indoor monsters ignore players who are outside, so for a test outdoors make this one an outdoor monster.
                // Go by where the player really is (the nodes nearest to them), since the inside/outside flag can be stale.
                if (ai != null && RoundManager.Instance != null)
                {
                    float dIn = Cocoon.NearestNodeDistance(RoundManager.Instance.insideAINodes, me.transform.position);
                    float dOut = Cocoon.NearestNodeDistance(RoundManager.Instance.outsideAINodes, me.transform.position);
                    if (dOut < dIn)
                    {
                        if (me.isInsideFactory)
                        {
                            Plugin.Log.LogInfo("Spawn key: you are standing outside but the game still had you flagged as inside; correcting the flag for this test.");
                            me.isInsideFactory = false;
                        }
                        CocoonRunner.Run(MakeOutdoors(ai));
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Spawn key failed: " + e);
            }
        }

        internal static IEnumerator MakeOutdoors(EnemyAI ai)
        {
            yield return new WaitForSeconds(0.7f); // after the game's own start-up has picked the indoor nodes
            if (ai == null) yield break;
            try
            {
                RoundManager.Instance.GetOutsideAINodes();
                ai.isOutside = true;
                ai.allAINodes = RoundManager.Instance.outsideAINodesUnordered;
                SandSpiderAI sp = ai as SandSpiderAI;
                if (sp != null)
                {
                    // Its home point and patrol search were picked from the underground nodes at start-up: redo them up here.
                    if (sp.patrolHomeBase != null && sp.patrolHomeBase.inProgress) sp.StopSearch(sp.patrolHomeBase);
                    if (sp.currentSearch != null && sp.currentSearch.inProgress) sp.StopSearch(sp.currentSearch);
                    sp.homeNode = sp.ChooseClosestNodeToPosition(sp.transform.position, false, 2);
                }
                Plugin.Log.LogInfo("Spawn key: that monster now treats the outdoors as its home, so it can attack you out here.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Spawn key: could not make it an outdoor monster: " + e.Message); }
        }
    }

    // Remembers what we changed about a victim, so we can put it back exactly.
    internal class CocoonState
    {
        public PlayerControllerB Player;
        public SandSpiderAI Spider;
        public List<Renderer> Renderers = new List<Renderer>();
        public List<bool> WereEnabled = new List<bool>();

        // Colliders of a hidden remote player, switched off so nobody bumps into the invisible body.
        public List<Collider> Colliders = new List<Collider>();
        public List<bool> ColliderWasEnabled = new List<bool>();

        public bool Hung;
        public float StandInDeadline;
        public DeadBodyInfo StandIn; // the hanging stand-in body

        // Used to notice a spider that has stopped moving while carrying this victim.
        public float BeganAt;
        public bool DiagLogged;
        public float LostSince = -1f;
        public Vector3 LastSpiderPos;
        public float StillSince = -1f;
        public float HungAt;         // when the victim finished being hung up
        public float ExtraSeconds;   // extra life granted by a Bracken steal
        public FlowermanAI Thief;   // the Bracken carrying this victim off (null = nobody)
        public HoarderBugAI BugThief; // the loot bug carrying this victim off (null = nobody)
        public bool WasStolen;       // a Bracken or loot bug has carried this victim off at least once
        public bool BrackenDropped;  // a Bracken carried this victim to its lair and put them down: it will not pick them up again
        public EnemyAI Claim;        // the thief that has first call on this victim (null = nobody)
        public int ClaimRank;        // pecking order: Bracken 2 outranks loot bug 1
        public Transform BrackenDragPoint; // where a Bracken drags the cocoon (an empty point behind it)
        public float BugCarryStart;
        public Transform BugCarryPoint; // where a loot bug holds the cocoon (above its back)
        public bool NoRegrab;        // an outdoor spider that dropped the cocoon: it does not come back for it
        public bool WasSpooled;      // the body was already wrapped when it was dropped, so a regrab skips the wrap
        public bool NetWrapped;      // the stall net already made the spider wrap this victim
        public bool Dropped;         // the spider has dropped this victim at least once (it was hit while carrying them)
        public float LastDropAt = -100f;
        public float DropAppliedAt = -100f;
        public bool RegrabActive;    // a go-back-for-the-cocoon routine is already running for this victim
        public bool NoLiveSpider;    // wrapped with no living spider to carry them (venom took hold after the spider died): they just recover
        public float StruggleProgress; // 0..1, only used on the victim's own game
        public bool MaskTrap;        // wrapped with a haunted mask on: the first cut-down springs a Masked enemy
        public bool MaskSprung;      // that Masked enemy has been spawned
        public float DeadSeenAt = -1f; // when this game first noticed the (hanging) victim was dead
        public bool Dormant;         // the timer ran out: the victim is dead but the cocoon stays, the Masked waiting inside
        public int MaskTypeId;       // which mask (comedy / tragedy) it was
        public bool Buried;          // a trapdoor spider dragged this victim underground at DigSpot
        public bool Ghosted;         // the real body has been moved to the cocoon once already
        public Vector3 GhostFor;     // where the cocoon was when that happened
        public Vector3 DigSpot;      // where they went under (teammates dig them out here)
        public GameObject Marker;    // the patch of disturbed earth on that spot

        // Camera (only used on the victim's own game)
        public bool CameraActive;
        public bool CamInitialized;
        public Vector3 CamDir = Vector3.forward;
        public float OrbitYaw;       // how far the victim has turned the camera around their body
        public float OrbitPitch;     // ...and up or down
        public float ZoomMul = 1f;   // mouse wheel zoom
        public Vector3 SavedLocalPos;
        public Quaternion SavedLocalRot;
    }

    internal static class Cocoon
    {
        private const float CamDistance = 3.5f; // how far the camera sits from the body
        private const float CamHeight = 1.2f;   // and how high above it

        private static readonly Dictionary<int, CocoonState> Active = new Dictionary<int, CocoonState>();
        private static readonly Dictionary<int, float> ImmuneUntil = new Dictionary<int, float>();
        internal static Dictionary<int, CocoonState> ActiveStates { get { return Active; } }

        // the cocoon still exists, living (Active) or dead but kept until opened (Dormants, DeadStayHanging).
        internal static bool StillThere(CocoonState st)
        {
            if (st == null) return false;
            foreach (CocoonState a in Active.Values) if (a == st) return true;
            foreach (CocoonState d in Dormants.Values) if (d == st) return true;
            return false;
        }

        // The spider keeps these private, so we reach them through reflection.
        private static readonly MethodInfo GrabBodyMethod = AccessTools.Method(typeof(SandSpiderAI), "GrabBody");
        private static readonly MethodInfo CancelSpoolingMethod = AccessTools.Method(typeof(SandSpiderAI), "CancelSpoolingBody");
        private static readonly FieldInfo SpooledField = AccessTools.Field(typeof(SandSpiderAI), "spooledPlayerBody");
        private static readonly FieldInfo HeldBodyField = AccessTools.Field(typeof(SandSpiderAI), "currentlyHeldBody");
        private static readonly FieldInfo SpoolingField = AccessTools.Field(typeof(SandSpiderAI), "spoolingPlayerBody");
        private static readonly MethodInfo HangBodyMethod = AccessTools.Method(typeof(SandSpiderAI), "HangBodyFromCeiling");
        private static readonly FieldInfo StunField = AccessTools.Field(typeof(EnemyAI), "stunNormalizedTimer");
        private static readonly FieldInfo CoroutineField = AccessTools.Field(typeof(SandSpiderAI), "turnBodyIntoWebCoroutine");

        public static bool IsCocooned(PlayerControllerB player)
        {
            return player != null && Active.ContainsKey((int)player.playerClientId);
        }

        // ---- Venom: a bitten player stumbles about for a while before the wrap ----
        private static readonly HashSet<int> Venomed = new HashSet<int>();

        public static bool IsVenomed(PlayerControllerB p)
        {
            return p != null && Venomed.Contains((int)p.playerClientId);
        }

        private static readonly Dictionary<int, SandSpiderAI> VenomSpider = new Dictionary<int, SandSpiderAI>();

        // Testing only: the debug key makes the local player's running venom end at once.
        private static readonly HashSet<int> ForceCollapseIds = new HashSet<int>();
        // Network-safe (like the fake bite): every game ends the venom at the same moment, so the spider on the owner's
        // game does not wrap the victim 7-8 s later somewhere else (it did when only the local game collapsed).
        internal const string CollapseName = "HungToDry.DbgCollapse";
        internal static void DebugForceCollapse()
        {
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (me == null) return;
            int id = (int)me.playerClientId;
            if (!Venomed.Contains(id)) { Plugin.Log.LogInfo("Debug key: you are not under venom right now, nothing to collapse."); return; }
            ForceCollapseIds.Add(id);
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || nm.CustomMessagingManager == null || !nm.IsListening) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(8, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(id);
                    if (nm.IsServer) nm.CustomMessagingManager.SendNamedMessageToAll(CollapseName, w);
                    else nm.CustomMessagingManager.SendNamedMessage(CollapseName, Unity.Netcode.NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Debug collapse: could not send the message (" + e.Message + "); this game only."); }
        }

        internal static void OnDebugCollapse(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                int id; reader.ReadValueSafe(out id);
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm != null && nm.IsServer && sender != Unity.Netcode.NetworkManager.ServerClientId)
                {
                    using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(8, Unity.Collections.Allocator.Temp))
                    { w.WriteValueSafe(id); nm.CustomMessagingManager.SendNamedMessageToAll(CollapseName, w); }
                    return; // the host gets its own broadcast too, and handles it then
                }
                if (Venomed.Contains(id)) ForceCollapseIds.Add(id);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Debug collapse message failed: " + e.Message); }
        }

        // Testing only: starts the venom on the local player as if the nearest spider had bitten them.
        internal static void DebugFakeBite()
        {
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (me == null) return;
            SandSpiderAI best = null; float bd = 1e9f;
            foreach (SandSpiderAI sp in UnityEngine.Object.FindObjectsOfType<SandSpiderAI>())
            {
                if (sp == null || sp.isEnemyDead) continue;
                float d = Vector3.Distance(sp.transform.position, me.transform.position);
                if (d < bd) { bd = d; best = sp; }
            }
            if (best == null) { Plugin.Log.LogInfo("Debug key: no spider in the level to fake a bite with (press the spawn key first)."); return; }
            Plugin.Log.LogInfo("Debug key: faking a bite on player " + me.playerClientId + " from the spider " + bd.ToString("0") + " m away.");
            // Same message a real bite sends, so every player's game (the host's too) learns about it.
            try { best.HitPlayerServerRpc((int)me.playerClientId); }
            catch (Exception e) { Plugin.Log.LogWarning("Debug bite: could not send the bite message (" + e.Message + "); venom on this game only."); BeginVenom(me, best); }
        }

        // True while this spider has a bitten player whose venom is still working (not yet collapsed).
        public static bool SpiderVenomActive(SandSpiderAI spider)
        {
            if (spider == null) return false;
            foreach (KeyValuePair<int, SandSpiderAI> kv in VenomSpider)
                if (kv.Value == spider && Venomed.Contains(kv.Key) && !Active.ContainsKey(kv.Key)) return true;
            return false;
        }

        // True while this spider still has a victim: bitten and stumbling, wrapped, hanging or buried.
        // True on the game of the local player when this spider has them buried (wrapped and dragged under).
        public static bool LocalBuriedBy(SandSpiderAI spider)
        {
            if (spider == null) return false;
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (me == null) return false;
            CocoonState st;
            return Active.TryGetValue((int)me.playerClientId, out st) && st != null && st.Buried && st.Spider == spider;
        }

        // The living player this spider's venom is working in right now (null if none).
        public static PlayerControllerB VenomVictimOf(SandSpiderAI spider)
        {
            if (spider == null) return null;
            PlayerControllerB[] ps = StartOfRound.Instance != null ? StartOfRound.Instance.allPlayerScripts : null;
            if (ps == null) return null;
            foreach (KeyValuePair<int, SandSpiderAI> kv in VenomSpider)
                if (kv.Value == spider && Venomed.Contains(kv.Key) && kv.Key >= 0 && kv.Key < ps.Length && ps[kv.Key] != null && !ps[kv.Key].isPlayerDead)
                    return ps[kv.Key];
            return null;
        }

        public static bool SpiderHasVictim(SandSpiderAI spider)
        {
            if (spider == null) return false;
            foreach (KeyValuePair<int, SandSpiderAI> kv in VenomSpider)
                if (kv.Value == spider && (Venomed.Contains(kv.Key) || Active.ContainsKey(kv.Key))) return true;
            return false;
        }

        // the armed, still-stumbling player this spider just bit (null if none).
        public static PlayerControllerB ArmedVictimOf(SandSpiderAI spider, out string why)
        {
            why = "no bitten player recorded for this spider";
            foreach (KeyValuePair<int, SandSpiderAI> kv in VenomSpider)
            {
                if (kv.Value != spider || !Venomed.Contains(kv.Key) || Active.ContainsKey(kv.Key)) continue;
                PlayerControllerB[] players = StartOfRound.Instance.allPlayerScripts;
                if (kv.Key < 0 || kv.Key >= players.Length) continue;
                PlayerControllerB v = players[kv.Key];
                if (v == null || v.isPlayerDead) continue;
                if (v.isHoldingObject && v.currentlyHeldObjectServer != null && v.currentlyHeldObjectServer.itemProperties.isDefensiveWeapon) { why = "armed"; return v; }
                why = "bitten player " + kv.Key + " is not holding a defensive weapon (holding=" + (v.isHoldingObject && v.currentlyHeldObjectServer != null ? v.currentlyHeldObjectServer.itemProperties.itemName : "nothing") + ")";
            }
            return null;
        }

        // Runs on every player's game when the spider bites. With venom off, wraps straight away.
        public static void BeginVenom(PlayerControllerB victim, SandSpiderAI spider)
        {
            if (victim == null || victim.isPlayerDead) return;
            float secs = Plugin.VenomSeconds.Value;
            int id = (int)victim.playerClientId;
            if (secs < 0.5f) { Begin(victim, spider); return; }
            if (Active.ContainsKey(id) || Venomed.Contains(id)) return;
            // A trapdoor spider deals with one victim at a time: a second bite while it is busy is ignored.
            if (Trapdoor.Applies(spider) && SpiderHasVictim(spider))
            {
                Plugin.Log.LogInfo("Trapdoor spider is busy with another victim: the bite on player " + id + " is ignored.");
                return;
            }
            Venomed.Add(id);
            VenomSpider[id] = spider;
            if (IsLocal(victim)) VenomEpoch++; // a new bite on ME cancels my fade-out (a bite on someone else must not: it left my red screen on)
            Plugin.Log.LogInfo("Player " + id + " bitten: venom for " + secs.ToString("0") + "s.");
            CocoonRunner.Run(VenomRoutine(victim, spider, secs));
        }

        // ---- heartbeat that speeds up while the venom takes hold (uses a clip the game already has) ----
        private static AudioClip heartClip, heartClip2;
        private static int heartPhase;
        private static bool heartSearched;
        private static AudioSource heartSource;
        private static float nextHeartAt;
        private static bool heartLogged;

        private static void VenomHeartbeat(PlayerControllerB victim, float k)
        {
            try
            {
                if (!Plugin.VenomHeartbeat.Value) return;
                if (!heartSearched)
                {
                    heartSearched = true;
                    foreach (AudioClip c in Resources.FindObjectsOfTypeAll<AudioClip>())
                    {
                        if (c == null) continue;
                        string n = c.name.ToLowerInvariant();
                        if (n.Contains("heart") || n.Contains("pulse"))
                        {
                            Plugin.Verbose("Venom heartbeat: found clip '" + c.name + "' (" + c.length.ToString("0.00") + "s).");
                            if (n == "heartbeat") heartClip = c;
                            else if (n == "heartbeat2") heartClip2 = c;
                            else if (heartClip == null && n.Contains("heartbeat") && !n.Contains("drop") && !n.EndsWith("2")) heartClip = c;
                        }
                    }
                    if (heartClip == null) Plugin.Log.LogWarning("Venom heartbeat: no clip with 'heart' in its name was found in the game.");
                }
                if (heartClip == null || Time.time < nextHeartAt) return;
                if (heartSource == null)
                {
                    GameObject go = new GameObject("HungToDryHeartbeat");
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    heartSource = go.AddComponent<AudioSource>();
                    heartSource.spatialBlend = 0f; // plain 2D sound: only the bitten player hears it
                    heartSource.playOnAwake = false;
                }
                if (heartClip.loadState == AudioDataLoadState.Unloaded) heartClip.LoadAudioData();
                if (heartClip2 != null && heartClip2.loadState == AudioDataLoadState.Unloaded) heartClip2.LoadAudioData();
                // The player's own status-effect speaker goes through the game's normal audio setup; ours is the fallback.
                AudioSource src = (victim != null && victim.statusEffectAudio != null) ? victim.statusEffectAudio : heartSource;
                float vol = Mathf.Lerp(0.25f, 1f, Mathf.Pow(Mathf.Clamp01(k), 1.2f)) * Plugin.VenomHeartbeatVolume.Value; // soft at first, full by the end
                // "lub-dub" like the Mansion's heart item: HeartBeat, then HeartBeat2 a moment later, then a pause.
                bool dub = heartClip2 != null && heartPhase == 1;
                src.PlayOneShot(dub ? heartClip2 : heartClip, vol);
                if (!heartLogged)
                {
                    heartLogged = true;
                    Plugin.Dbg("Venom heartbeat: playing '" + heartClip.name + "' through '" + src.gameObject.name + "' (volume " + src.volume.ToString("0.00") + ", mute=" + src.mute + ", loadState=" + heartClip.loadState + ").");
                }
                if (heartClip2 != null)
                {
                    nextHeartAt = Time.time + (dub ? Mathf.Lerp(0.7f, 0.25f, k) : Mathf.Lerp(0.5f, 0.3f, k));
                    heartPhase = dub ? 0 : 1;
                }
                else nextHeartAt = Time.time + Mathf.Max(heartClip.length, Mathf.Lerp(1.2f, 0.5f, k));
            }
            catch (Exception) { }
        }

        private static bool swayLogged;
        private static readonly FieldInfo CameraUpField = AccessTools.Field(typeof(PlayerControllerB), "cameraUp");

        // The last few seconds of the venom: the player cannot hold still. The view drifts left and right and up and down,
        // building up until they drop. The body is no longer pushed sideways.
        private static void ApplyVenomSway(PlayerControllerB victim, float secondsLeft, float elapsed, float total)
        {
            try
            {
                float startAfter = Plugin.VenomSwayStartsAfter.Value;
                float span = startAfter >= 0f ? Mathf.Max(0.5f, total - startAfter) : Plugin.VenomSwaySeconds.Value;
                if (span <= 0.05f || secondsLeft > span || victim == null || victim.isPlayerDead) return;
                if (!swayLogged) { swayLogged = true; Plugin.Log.LogInfo("Venom sway begins (" + secondsLeft.ToString("0.0") + " s of venom left, strength " + Plugin.VenomSwayStrength.Value.ToString("0.0") + ")."); }
                float build = Mathf.Clamp01(1f - secondsLeft / span);          // 0 at the start of the sway, 1 at the collapse
                build = build * build * (3f - 2f * build);                      // eases in
                float power = build * Plugin.VenomSwayStrength.Value;
                float t = Time.time;
                float dt = Time.deltaTime;
                float yawRate = (Mathf.Sin(t * 1.7f) + 0.6f * Mathf.Sin(t * 3.1f + 1f)) * 60f * power;      // degrees per second
                float pitchRate = (Mathf.Sin(t * 2.3f + 2f) + 0.5f * Mathf.Sin(t * 4.1f)) * 30f * power;
                victim.transform.Rotate(0f, yawRate * dt, 0f, Space.World);
                if (CameraUpField != null)
                {
                    float up = (float)CameraUpField.GetValue(victim);
                    CameraUpField.SetValue(victim, Mathf.Clamp(up + pitchRate * dt, -60f, 60f));
                }
            }
            catch (Exception) { }
        }

        private static void ApplyVenomLook(PlayerControllerB victim, float k)
        {
            VenomHeartbeat(victim, k);
            VenomLookOn = true;
            victim.overridePoisonValue = true;
            victim.poison = Mathf.Lerp(victim.poison, Mathf.Lerp(0.2f, 0.8f, k), Time.deltaTime * 2f);
            if (HUDManager.Instance != null) HUDManager.Instance.cadaverFilter = Mathf.Lerp(0f, 0.6f, k);
        }

        private static int VenomEpoch;
        public static float VenomTimerLeft = -1f; // testing aid: seconds of venom left for the local player (shown only with DebugLogging)

        // The spider died while its venom was in the player: the venom has already taken hold, so they still
        // drop at full strength. They collapse the same way a wrapped victim does (a ragdoll of them falls to
        // the ground where they stand, seen by everyone), lie there a few seconds, then get up and slowly recover.
        // Runs on every player's game.
        private static IEnumerator VenomCollapse(PlayerControllerB victim, SandSpiderAI spider)
        {
            int id = (int)victim.playerClientId;
            bool local = IsLocal(victim);
            Plugin.Log.LogInfo("Player " + id + ": " + (spider == null || spider.isEnemyDead ? "the spider died" : "the spider is not coming for them") + " but the venom has taken hold; collapsing, then recovering.");
            SandSpiderAI heir = FindHeir(victim, spider);
            if (heir != null)
            {
                // Another spider is close enough: it takes over where the dead one left off.
                Plugin.Log.LogInfo("Player " + id + ": another spider is close by and takes over.");
                Begin(victim, heir); // the heir's owner walks it over, grabs and wraps as usual
                if (local && victim != null)
                {
                    VenomEpoch++;
                    victim.overridePoisonValue = false;
                    victim.poison = 0f;
                    if (HUDManager.Instance != null) HUDManager.Instance.cadaverFilter = 0f;
                }
                yield break;
            }
            // A dead spider grabs nothing; a living one that cannot reach them must not either, so it gets no part in it.
            Begin(victim, (spider != null && spider.isEnemyDead) ? spider : null); // nothing grabs the body, no death timer
            CocoonState mine;
            Active.TryGetValue(id, out mine);
            int epoch = local ? ++VenomEpoch : VenomEpoch;
            float t = 0f;
            while (t < 8f && victim != null && !victim.isPlayerDead)
            {
                if (local) ApplyVenomLook(victim, 1f);
                t += Time.deltaTime;
                yield return null;
            }
            CocoonState now;
            if (mine != null && Active.TryGetValue(id, out now) && now == mine && !mine.Hung) End(id);
            if (local && victim != null && !victim.isPlayerDead && epoch == VenomEpoch)
                yield return VenomFade(victim, epoch, 10f);
        }

        // Spiders never leave the facility (or enter it): one is only any use if it is on the same side as the player.
        private static bool SpiderCanReach(SandSpiderAI spider, PlayerControllerB victim)
        {
            return spider != null && victim != null && SpiderOutdoors(spider) == PositionOutdoors(victim.transform.position);
        }

        // Can the spider really walk to this spot? A complete route on the navigation mesh, no longer than VenomReachMeters.
        internal static bool SpiderCanWalkTo(SandSpiderAI spider, Vector3 goal)
        {
            try
            {
                UnityEngine.AI.NavMeshHit a, b;
                if (!UnityEngine.AI.NavMesh.SamplePosition(spider.transform.position, out a, 3f, UnityEngine.AI.NavMesh.AllAreas)) return true; // cannot tell: do not interfere
                if (!UnityEngine.AI.NavMesh.SamplePosition(goal, out b, 4f, UnityEngine.AI.NavMesh.AllAreas)) return false;
                UnityEngine.AI.NavMeshPath path = new UnityEngine.AI.NavMeshPath();
                if (!UnityEngine.AI.NavMesh.CalculatePath(a.position, b.position, UnityEngine.AI.NavMesh.AllAreas, path)) return false;
                if (path.status != UnityEngine.AI.NavMeshPathStatus.PathComplete) return false;
                float max = Plugin.VenomReachMeters.Value;
                float len = 0f; Vector3[] c = path.corners;
                for (int i = 1; i < c.Length; i++) len += Vector3.Distance(c[i - 1], c[i]);
                Plugin.Dbg("Spider reach check: straight distance " + Vector3.Distance(spider.transform.position, goal).ToString("0.0") + " m, walking route " + len.ToString("0.0") + " m (limit " + max.ToString("0") + " m).");
                if (max > 0.5f && len > max) return false;
                return true;
            }
            catch (Exception) { return true; }
        }

        // The spider cannot get to the victim: they are let go where they lie and the spider goes back to patrolling.
        private static void GiveUp(SandSpiderAI spider, PlayerControllerB victim, string why)
        {
            try
            {
                Plugin.Log.LogInfo("Spider gives up on player " + (victim != null ? victim.playerClientId.ToString() : "?") + " (" + why + "): it goes back to patrolling.");
                if (SpiderAvoidWeaponPatch.AvoidSpider == spider) SpiderAvoidWeaponPatch.AvoidUntil = 0f;
                ResetSpiderToPatrol(spider);
                if (victim != null) CocoonNet.RequestRelease((int)victim.playerClientId);
            }
            catch (Exception) { }
        }

        internal static void ResetSpiderToPatrol(SandSpiderAI spider)
        {
            if (spider == null || spider.isEnemyDead || !spider.IsOwner) return;
            spider.targetPlayer = null;
            if (WatchFromDistanceField != null) WatchFromDistanceField.SetValue(spider, false);
            spider.SwitchToBehaviourState(0);
            Ceiling.CS cs = Ceiling.Get(spider, false);
            if (cs != null) { cs.M = Ceiling.Mode.Walk; cs.HasNode = false; cs.Frozen = false; cs.Since = Time.time; }
        }

        private static CauseOfDeath DeathCause()
        {
            return Plugin.SuffocationDeath.Value ? CauseOfDeath.Suffocation : CauseOfDeath.Mauling;
        }

        // Nearest living, idle spider within VenomHandoverMeters of the victim (other than the dead biter).
        // Every game picks by the same rule (nearest), so they all agree.
        private static SandSpiderAI FindHeir(PlayerControllerB victim, SandSpiderAI dead)
        {
            float range = Plugin.VenomHandoverMeters.Value;
            if (range <= 0.5f || victim == null) return null;
            SandSpiderAI best = null;
            float bestD = range;
            try
            {
                foreach (SandSpiderAI sp in UnityEngine.Object.FindObjectsOfType<SandSpiderAI>())
                {
                    if (sp == null || sp == dead || sp.isEnemyDead || !SpiderCanReach(sp, victim)) continue;
                    if (HeldBodyField != null && HeldBodyField.GetValue(sp) != null) continue; // already busy with someone
                    float d = Vector3.Distance(sp.transform.position, victim.transform.position);
                    if (d < bestD) { bestD = d; best = sp; }
                }
            }
            catch (Exception e) { Plugin.Log.LogError("Looking for another spider failed: " + e); }
            return best;
        }

        // The venom fades out over a few seconds instead of snapping off (e.g. when the spider is killed).
        private static int FadesRunning;
        private static bool VenomLookOn; // our own venom look is the one on (the game's Cadaver Bloom also uses overridePoisonValue: never touch that)
        private static float cleanupSince = -1f;

        // Safety net: if the venom look (our red screen / poison override) is still on for the local player with no venom,
        // no cocoon and no fade running for 2 s, switch it off.
        public static void TickVenomCleanup()
        {
            try
            {
                GameNetworkManager gnm = GameNetworkManager.Instance;
                PlayerControllerB me = gnm != null ? gnm.localPlayerController : null;
                if (me != null && !me.overridePoisonValue) VenomLookOn = false;
                if (me == null || !VenomLookOn || !me.overridePoisonValue || FadesRunning > 0 || Venomed.Contains((int)me.playerClientId) || Active.ContainsKey((int)me.playerClientId)) { cleanupSince = -1f; return; }
                if (cleanupSince < 0f) { cleanupSince = Time.time; return; }
                if (Time.time - cleanupSince < 2f) return;
                cleanupSince = -1f;
                VenomLookOn = false;
                me.overridePoisonValue = false;
                me.poison = 0f;
                if (HUDManager.Instance != null) HUDManager.Instance.cadaverFilter = 0f;
                Plugin.Log.LogInfo("The venom's red screen was still on with no venom or cocoon: switched it off.");
            }
            catch (Exception) { }
        }

        private static IEnumerator VenomFade(PlayerControllerB victim, int epoch, float duration)
        {
            FadesRunning++;
            try { yield return VenomFadeInner(victim, epoch, duration); }
            finally { FadesRunning--; }
        }

        private static IEnumerator VenomFadeInner(PlayerControllerB victim, int epoch, float duration)
        {
            float startPoison = victim != null ? victim.poison : 0f;
            float startFilter = HUDManager.Instance != null ? HUDManager.Instance.cadaverFilter : 0f;
            float t = 0f;
            while (t < duration && victim != null && !victim.isPlayerDead && epoch == VenomEpoch)
            {
                float k = t / duration;
                VenomLookOn = true;
                victim.overridePoisonValue = true;
                victim.poison = Mathf.Lerp(startPoison, 0f, k);
                if (HUDManager.Instance != null) HUDManager.Instance.cadaverFilter = Mathf.Lerp(startFilter, 0f, k);
                t += Time.deltaTime;
                yield return null;
            }
            // Only clean up if nothing newer (a fresh bite) has taken over.
            if (epoch == VenomEpoch && victim != null)
            {
                victim.overridePoisonValue = false;
                victim.poison = 0f;
                if (HUDManager.Instance != null) HUDManager.Instance.cadaverFilter = 0f;
            }
        }

        private static IEnumerator VenomRoutine(PlayerControllerB victim, SandSpiderAI spider, float secs)
        {
            int id = (int)victim.playerClientId;
            bool local = IsLocal(victim);
            bool finished = false;
            bool spiderDied = false;
            bool caught = false;
            bool wrappedEarly = false;
            string caughtBy = null;
            try
            {
                if (local)
                {
                    try { HUDManager.Instance.DisplayStatusEffect("VENOM DETECTED!\nMOTOR FUNCTION FAILING"); } catch (Exception) { }
                }
                swayLogged = false;
                float t = 0f;
                while (t < secs)
                {
                    if (victim == null || victim.isPlayerDead) yield break;
                    if (Active.ContainsKey(id)) { wrappedEarly = true; yield break; } // already wrapped (a stalker won its grab): nothing left for the venom to do
                    if (ForceCollapseIds.Remove(id)) { Plugin.Log.LogInfo("Debug key: collapsing player " + id + " from the venom now."); break; }
                    if (spider == null || spider.isEnemyDead) spiderDied = true; // the venom is already in them: it still runs its course
                    if (local) { ApplyVenomLook(victim, Mathf.Clamp01(t / secs)); VenomTimerLeft = secs - t; ApplyVenomSway(victim, secs - t, t, secs); }
                    t += Time.deltaTime;
                    yield return null;
                }
                // The player collapses where they stand; the spider walks over to them afterwards.
                if (spider == null || spider.isEnemyDead) spiderDied = true;
                else if (!SpiderCanReach(spider, victim))
                {
                    // The victim ran out of (or into) the facility during the venom: the spider cannot follow.
                    spiderDied = true;
                    Plugin.Log.LogInfo("Player " + id + ": the spider cannot reach them (inside/outside the facility).");
                    ResetSpiderToPatrol(spider);
                }
                else if (victim != null && CaughtByOtherMonster(victim, out caughtBy))
                {
                    // Another monster got them first: it takes priority, no collapse and no wrap.
                    Plugin.Log.LogInfo("Player " + id + " is already caught by a " + caughtBy + ": it takes priority over the venom and the wrap; the spider goes back to patrolling.");
                    ResetSpiderToPatrol(spider);
                    caught = true;
                }
                else if (!SpiderCanWalkTo(spider, victim.transform.position))
                {
                    // Too far, or no walkable route (across a gap, behind a barrier): they simply collapse and recover where they are.
                    spiderDied = true;
                    Plugin.Log.LogInfo("Player " + id + ": the spider cannot walk to them (no route, or further than VenomReachMeters); it goes back to patrolling.");
                    ResetSpiderToPatrol(spider);
                }
                finished = victim != null && !victim.isPlayerDead && !spiderDied && !caught;
            }
            finally
            {
                Venomed.Remove(id);
                if (local) VenomTimerLeft = -1f;
                if (spiderDied && victim != null && !victim.isPlayerDead) CocoonRunner.Run(VenomCollapse(victim, spider)); // killed the spider: drops anyway
                if (wrappedEarly) Plugin.Log.LogInfo("Player " + id + " was wrapped while the venom was still working: the venom stops.");
                else if (!finished) Plugin.Log.LogInfo("Player " + id + ": the venom wore off (spider dead or player gone).");
                if (local && victim != null)
                {
                    if (wrappedEarly)
                    {
                        victim.overridePoisonValue = false;
                        victim.poison = 0f;
                        if (HUDManager.Instance != null) HUDManager.Instance.cadaverFilter = 0f;
                    }
                    else if (spiderDied && !victim.isPlayerDead) { /* the collapse routine keeps the effect going */ }
                    else if (!finished && !victim.isPlayerDead) CocoonRunner.Run(VenomFade(victim, ++VenomEpoch, 6f)); // wears off slowly
                    else
                    {
                        victim.overridePoisonValue = false;
                        victim.poison = 0f;
                        if (HUDManager.Instance != null) HUDManager.Instance.cadaverFilter = 0f;
                    }
                }
            }
            if (finished) Begin(victim, spider);
        }

        // Is another monster (Masked, Bracken, Bush Wolf, Puma...) already killing this player? Such a monster takes priority over the
        // venom and the wrap: being caught like that means death, as in the unmodified game.
        private static readonly Dictionary<Type, FieldInfo> SpecialAnimField = new Dictionary<Type, FieldInfo>();
        internal static bool CaughtByOtherMonster(PlayerControllerB v, out string by)
        {
            by = null;
            try
            {
                if (v == null) return false;
                if (v.inAnimationWithEnemy != null && !(v.inAnimationWithEnemy is SandSpiderAI)) { by = v.inAnimationWithEnemy.GetType().Name; return true; }
                foreach (EnemyAI e in UnityEngine.Object.FindObjectsOfType<EnemyAI>())
                {
                    if (e == null || e is SandSpiderAI || e.isEnemyDead) continue;
                    SandWormAI worm = e as SandWormAI;
                    if (worm != null)
                    {
                        // The Earth Leviathan has no grab animation: anything touching it while it is out is eaten at once.
                        if ((worm.emerged || worm.inEmergingState) && v.playerCollider != null)
                        {
                            // Rising out of the ground counts too: its colliders are not in place yet, so a worm that is
                            // coming up within a few metres of the victim already has them.
                            Vector3 flat = worm.transform.position - v.transform.position; flat.y = 0f;
                            if (worm.inEmergingState && flat.magnitude < 8f) { by = "SandWormAI"; return true; }
                            foreach (Collider wc in worm.GetComponentsInChildren<Collider>())
                                if (wc != null && wc.enabled && wc.bounds.Intersects(v.playerCollider.bounds)) { by = "SandWormAI"; return true; }
                        }
                        continue;
                    }
                    Type t = e.GetType();
                    FieldInfo f;
                    if (!SpecialAnimField.TryGetValue(t, out f)) { f = AccessTools.Field(t, "inSpecialAnimationWithPlayer"); SpecialAnimField[t] = f; }
                    if (f != null && f.GetValue(e) as PlayerControllerB == v) { by = t.Name; return true; }
                }
            }
            catch (Exception) { }
            return false;
        }

        // True for a few seconds after a release, so the victim has time to get away.
        public static bool IsImmune(PlayerControllerB player)
        {
            float until;
            return player != null
                && ImmuneUntil.TryGetValue((int)player.playerClientId, out until)
                && Time.time < until;
        }

        // A freed player who attacks a monster loses their immunity at once.
        public static void EndImmunityOnAttack(PlayerControllerB attacker)
        {
            try
            {
                if (attacker == null || !Plugin.ImmunityEndsOnAttack.Value || !IsImmune(attacker)) return;
                ImmuneUntil[(int)attacker.playerClientId] = Time.time;
                Plugin.Log.LogInfo("Player " + attacker.playerClientId + " attacked a monster while immune: immunity ended.");
            }
            catch (Exception) { }
        }

        internal static bool IsLocal(PlayerControllerB p)
        {
            return p != null && p == GameNetworkManager.Instance.localPlayerController;
        }

        // ------------------------------------------------------------------
        // Catching the victim
        // ------------------------------------------------------------------

        // Does exactly what the spider's own code does when it reaches a dead body:
        // grab it, tell everyone, switch to "carry it home". Only the spider's owner
        // runs its AI, so only the owner may do this.
        private static void MakeSpiderGrab(SandSpiderAI spider, PlayerControllerB victim, bool alreadyWrapped = false)
        {
            if (spider == null || spider.isEnemyDead || !spider.IsOwner) return;
            DeadBodyInfo body = victim.deadBody;
            if (body == null) return;

            // The game's own "stop wrapping" code stops the wrapping routine but forgets to clear its
            // reference to it, and the spider then never wraps (or hangs) a body again. Clear it,
            // unless the spider is genuinely in the middle of wrapping.
            if (!(bool)SpoolingField.GetValue(spider)) CoroutineField.SetValue(spider, null);

            SpooledField.SetValue(spider, false);
            GrabBodyMethod.Invoke(spider, new object[] { body });
            spider.GrabBodyServerRpc((int)victim.playerClientId);
            spider.targetPlayer = null; // the frozen player is not a chase target any more
            spider.SwitchToBehaviourState(1);
            Plugin.Dbg("Grab: spider=" + spider.transform.position.ToString("F1") + " player=" + victim.transform.position.ToString("F1") + " body=" + (body.bodyParts != null && body.bodyParts.Length > 5 ? body.bodyParts[5].transform.position.ToString("F1") : "?"));
            Plugin.Log.LogInfo("Spider grabbed player " + victim.playerClientId + "'s stand-in body.");
            if (alreadyWrapped)
            {
                // Picking up a cocoon that is already wrapped: no wrap animation, straight on to hanging it.
                SpooledField.SetValue(spider, true);
                Plugin.Log.LogInfo("Spider picks the wrapped cocoon back up (no second wrap).");
            }
            else if (Plugin.WrapOnCatch.Value) StartWrap(spider, "at the catch");
        }

        private static readonly FieldInfo WatchFromDistanceField = AccessTools.Field(typeof(SandSpiderAI), "watchFromDistance");
        private static readonly FieldInfo ChaseTimerField = AccessTools.Field(typeof(SandSpiderAI), "chaseTimer");

        // The victim has collapsed where they stand and the spider is some way off: let it walk over to the
        // body and grab it there, instead of the body jumping to the spider. Only the spider's owner steers it.
        private static IEnumerator SpiderApproach(CocoonState state)
        {
            SandSpiderAI spider = state.Spider;
            PlayerControllerB victim = state.Player;
            float t = 0f;
            int cannotWalk = 0;
            Vector3 lastGoal = victim.transform.position;
            Plugin.Log.LogInfo("Spider walks over to the collapsed player.");
            while (t < 20f)
            {
                if (spider == null || spider.isEnemyDead || victim == null || victim.isPlayerDead || !Active.ContainsKey((int)victim.playerClientId)) yield break;
                // After a drop the cocoon lies where it was dropped, not where the player first collapsed.
                Vector3 goal = victim.transform.position;
                bool toBody = false;
                try
                {
                    if (state.Dropped && victim.deadBody != null && victim.deadBody.bodyParts != null && victim.deadBody.bodyParts.Length > 6)
                    { goal = victim.deadBody.bodyParts[6].transform.position; toBody = true; }
                }
                catch (Exception) { }
                lastGoal = goal;
                if (Vector3.Distance(spider.transform.position, goal) < 3.2f) break;
                if (!toBody)
                {
                    cannotWalk = SpiderCanWalkTo(spider, goal) ? 0 : cannotWalk + 1;
                    if (cannotWalk >= 3) { GiveUp(spider, victim, "no walkable route to them"); yield break; }
                }
                // Keep it chasing this player (the game would otherwise give up or go back to its lair).
                if (spider.currentBehaviourStateIndex != 2) spider.SwitchToBehaviourState(2);
                spider.targetPlayer = victim;
                if (WatchFromDistanceField != null) WatchFromDistanceField.SetValue(spider, false);
                if (ChaseTimerField != null) ChaseTimerField.SetValue(spider, 12.5f);
                if (toBody)
                {
                    // walk to the cocoon itself (the per-frame patch keeps the game from steering it back to the player)
                    spider.SetDestinationToPosition(goal, true);
                    SpiderAvoidWeaponPatch.AvoidSpider = spider;
                    SpiderAvoidWeaponPatch.AvoidDest = goal;
                    SpiderAvoidWeaponPatch.AvoidSpeed = 5f;
                    SpiderAvoidWeaponPatch.AvoidUntil = Time.time + 0.6f;
                }
                t += 0.2f;
                yield return new WaitForSeconds(0.2f);
            }
            if (SpiderAvoidWeaponPatch.AvoidSpider == spider) SpiderAvoidWeaponPatch.AvoidUntil = 0f;
            if (spider != null && !spider.isEnemyDead && Vector3.Distance(spider.transform.position, lastGoal) > 6f)
            {
                GiveUp(spider, victim, "it could not get to them in time");
                yield break;
            }
            MakeSpiderGrab(spider, victim, state.Dropped && state.WasSpooled);
        }

        // Runs on EVERY player's game when a spider hit lands.
        public static void Begin(PlayerControllerB victim, SandSpiderAI spider)
        {
            if (victim == null || victim.isPlayerDead) return;
            int id = (int)victim.playerClientId;
            if (Active.ContainsKey(id)) return; // already cocooned (also guards the host running this twice)
            string otherMonster;
            if (CaughtByOtherMonster(victim, out otherMonster))
            {
                Plugin.Log.LogInfo("Player " + id + " is already caught by a " + otherMonster + ": no wrap.");
                ResetSpiderToPatrol(spider);
                return;
            }

            CocoonState state = new CocoonState { Player = victim, Spider = spider, BeganAt = Time.time, NoLiveSpider = (spider == null || spider.isEnemyDead) };
            Active[id] = state;
            int maskType;
            if (Plugin.MaskTrap.Value && MaskCancel.Detect(victim, out maskType)) { state.MaskTrap = true; state.MaskTypeId = maskType; Plugin.Log.LogInfo("Player " + id + " was wrapped with a mask on: cutting them down will spring a Masked enemy."); }
            MaskCancel.Run(victim);

            // Diagnostic for the "caught again straight after a rescue" question.
            float lastImmuneUntil;
            if (ImmuneUntil.TryGetValue(id, out lastImmuneUntil))
            {
                Plugin.Dbg("Player " + id + " caught again; their immunity ended "
                    + (Time.time - lastImmuneUntil).ToString("F1") + "s ago (negative = they were still immune).");
            }
            bool isLocal = IsLocal(victim);
            if (isLocal) WebIgnorePatch.LeaveAllWebs(victim); // webs often catch you just before the wrap

            try
            {
                // 1. Safety-net timer FIRST, so nothing can leave a player stuck.
                CocoonRunner.Run(FailsafeRelease(id, state, Plugin.HoldSeconds.Value));

                // 2. Hide the real player model (and first-person arms), remembering what was visible.
                // This covers the body AND loose pieces such as the chest ID badge ("intern"), which is a
                // plain mesh. Anything belonging to an item the player holds is left alone.
                foreach (Renderer r in victim.gameObject.GetComponentsInChildren<Renderer>(true))
                {
                    if (r == null) continue;
                    if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                    if (r.GetComponentInParent<GrabbableObject>() != null) continue;
                    state.Renderers.Add(r);
                    state.WereEnabled.Add(r.enabled);
                    r.enabled = false;
                }

                // 2b. On every other player's game, make the invisible body non-solid so it can't be bumped into.
                //     (The victim's own game keeps its collider: switching it off would break their movement code.)
                if (!isLocal)
                {
                    AddCollider(state, victim.thisController);
                    AddCollider(state, victim.playerCollider);
                    // ...and any other collider on the player's body (the game gives the model several).
                    foreach (Collider c in victim.gameObject.GetComponentsInChildren<Collider>(true))
                    {
                        if (c == null || c.GetComponentInParent<GrabbableObject>() != null) continue;
                        AddCollider(state, c);
                    }
                    DisableColliders(state);
                    Plugin.Dbg("Player " + id + ": switched off " + state.Colliders.Count + " collider(s) so nobody bumps into the hidden body.");
                }

                // 3. Paralyse. Only the victim's own game controls their input.
                if (isLocal)
                {
                    victim.disableMoveInput = true;
                    victim.disableLookInput = true;

                    if (Plugin.DropHeldItems.Value)
                    {
                        victim.DropAllHeldItemsAndSync(
                            victim.transform.position,
                            victim.localItemHolder.position,
                            victim.localItemHolder.eulerAngles,
                            victim.playerEye.position,
                            victim.playerEye.eulerAngles);
                    }
                }

                // 4. Create the stand-in ragdoll the spider will carry.
                //    This is the same call the game makes when a player dies, minus the dying.
                victim.SpawnDeadBody(id, Vector3.zero, (int)DeathCause(), victim, 0);
                state.StandIn = victim.deadBody;
                if (Plugin.DebugLogging.Value)
                {
                    Vector3 sp = state.StandIn != null && state.StandIn.bodyParts != null && state.StandIn.bodyParts.Length > 5 ? state.StandIn.bodyParts[5].transform.position : Vector3.zero;
                    Plugin.Dbg("Player " + id + " collapse positions (local=" + isLocal + "): player=" + victim.transform.position.ToString("F1") + " playerBody=" + victim.thisPlayerBody.position.ToString("F1") + " standIn=" + sp.ToString("F1")
                        + " spider=" + (spider != null ? spider.transform.position.ToString("F1") : "none") + " spiderOwner=" + (spider != null && spider.IsOwner));
                }

                // 5. Hand the body to the spider (only does anything on the spider owner's game).
                if (Plugin.VenomSeconds.Value > 0.5f && spider != null && spider.IsOwner && !spider.isEnemyDead
                    && Vector3.Distance(spider.transform.position, victim.transform.position) > 3.5f)
                    CocoonRunner.Run(SpiderApproach(state));
                else
                    MakeSpiderGrab(spider, victim);

                // 6. The victim watches from a camera that follows their body.
                if (isLocal) StartCamera(state);

                Plugin.Log.LogInfo("Player " + id + " cocooned (this is my own player: " + isLocal + ").");
                if (isLocal) { LogDoors("when wrapped"); CocoonRunner.Run(LogDoorsLater(3f)); }
            }
            catch (Exception e)
            {
                // If anything went wrong, undo it all straight away.
                Plugin.Log.LogError("Cocoon.Begin failed, undoing: " + e);
                End(id);
            }
        }

        // ------------------------------------------------------------------
        // Hanging, death and release
        // ------------------------------------------------------------------

        // Called (on every player's game) when the spider hangs a body from the ceiling.
        // If a player's game is late getting the body (so the spider "holds" nothing there yet),
        // the spider itself is used to find the victim, so the death countdown still starts.
        public static void OnBodyHung(DeadBodyInfo body, SandSpiderAI spider = null)
        {
            if (body == null && spider == null) return;
            foreach (KeyValuePair<int, CocoonState> kv in Active)
            {
                CocoonState s = kv.Value;
                if (s.Hung || s.Player == null) continue;
                bool match = body != null ? s.Player.deadBody == body : s.Spider == spider;
                if (!match) continue;
                // Judging by the spider alone (this game never got the body): a victim the spider already dropped or buried is
                // not the one being hung, or their death timer would start by mistake.
                if (body == null && (LyingOnGround(s) || s.Buried)) continue;

                s.Hung = true;
                s.HungAt = Time.time;
                CocoonRunner.Run(DeathAfter(kv.Key, s, Plugin.HangSeconds.Value));
                Plugin.Log.LogInfo("Player " + kv.Key + " hung up. Death in " + Plugin.HangSeconds.Value + "s.");
                if (Plugin.DebugLogging.Value) CocoonRunner.Run(HangCheck(kv.Key, s, body));
                try { HangSync.Announce(s); } catch (Exception) { }
                break;
            }
        }

        // Diagnostic (DebugLogging): where the hanging body is a few seconds after the hang, on THIS game. Compare the
        // host's and a joiner's logs to see whether the cocoon hangs in a different place for them.
        private static IEnumerator HangCheck(int id, CocoonState s, DeadBodyInfo body)
        {
            yield return new WaitForSeconds(3f);
            try
            {
                DeadBodyInfo b = body != null ? body : (s.StandIn != null ? s.StandIn : (s.Player != null ? s.Player.deadBody : null));
                SandSpiderAI sp = s.Spider;
                if (b == null) { Plugin.Log.LogInfo("Hang check: player " + id + " has no hanging body on this game."); yield break; }
                Vector3 hip = b.bodyParts != null && b.bodyParts.Length > 5 ? b.bodyParts[5].transform.position : b.transform.position;
                Vector3 hp = b.attachedTo != null ? b.attachedTo.position : Vector3.zero;
                string wall = "none";
                RaycastHit hit; float best = 99f;
                Vector3[] dirs = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
                foreach (Vector3 d in dirs)
                    if (Physics.Raycast(hip, d, out hit, 3f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore) && hit.distance < best) best = hit.distance;
                if (best < 99f) wall = best.ToString("0.00") + " m";
                Plugin.Log.LogInfo("Hang check: player " + id + " hip=" + hip.ToString("F2") + " hangPoint=" + (b.attachedTo != null ? hp.ToString("F2") : "none")
                    + " spider=" + (sp != null ? sp.transform.position.ToString("F2") : "none") + " spiderOwner=" + (sp != null && sp.IsOwner)
                    + " nearestWallToBody=" + wall);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Hang check failed: " + e.Message); }
        }

        private static readonly MethodInfo WrapMethod = AccessTools.Method(typeof(SandSpiderAI), "turnBodyIntoWeb");

        // Starts the spider's own wrapping routine now (it normally only does this once it is home)
        // and tells the other games to do the same. The game freezes the spider while it wraps.
        private static void StartWrap(SandSpiderAI spider, string why)
        {
            try
            {
                if ((bool)SpooledField.GetValue(spider) || (bool)SpoolingField.GetValue(spider)) return;
                if (CoroutineField.GetValue(spider) != null) return;
                if (HeldBodyField.GetValue(spider) == null) return;
                CoroutineField.SetValue(spider, spider.StartCoroutine((IEnumerator)WrapMethod.Invoke(spider, null)));
                spider.SpiderTurnBodyIntoWebServerRpc();
                Plugin.Log.LogInfo("Spider wraps the victim " + why + ".");
                if (Plugin.DebugLogging.Value && Plugin.VerboseLogs.Value) CocoonRunner.Run(RollProbe(spider));
                WrapSpin.Begin(spider);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Starting the wrap failed: " + e);
            }
        }

        // DIAGNOSTIC: follows the held body during the wrap so we can see when the rolling stops (mouth turning vs. body turning).
        private static IEnumerator RollProbe(SandSpiderAI spider)
        {
            float t0 = Time.time; float next = 0f;
            Quaternion lastMouth = Quaternion.identity, lastLimb = Quaternion.identity; bool have = false;
            while (spider != null && Time.time - t0 < 5f)
            {
                if (Time.time - t0 >= next)
                {
                    next += 0.25f;
                    try
                    {
                        DeadBodyInfo b = HeldBodyField.GetValue(spider) as DeadBodyInfo;
                        Transform mt = spider.mouthTarget;
                        Transform limb = b != null && b.attachedLimb != null ? b.attachedLimb.transform : null;
                        string mouth = "-", body = "-"; float dm = 0f, dl = 0f;
                        if (mt != null) { mouth = mt.eulerAngles.ToString("0"); if (have) dm = Quaternion.Angle(lastMouth, mt.rotation); lastMouth = mt.rotation; }
                        if (limb != null) { body = limb.eulerAngles.ToString("0"); if (have) dl = Quaternion.Angle(lastLimb, limb.rotation); lastLimb = limb.rotation; }
                        have = mt != null && limb != null;
                        Plugin.Log.LogInfo("Roll probe t=" + (Time.time - t0).ToString("0.00") + " mouth " + mouth + " (turned " + dm.ToString("0") + " deg) | body limb " + body + " (turned " + dl.ToString("0") + " deg) | match=" + (b != null ? b.matchPositionExactly.ToString() : "-") + " spooling=" + SpoolingField.GetValue(spider) + " spooled=" + SpooledField.GetValue(spider));
                    }
                    catch (Exception) { }
                }
                yield return null;
            }
        }

        private static bool SpiderHoldsBody(SandSpiderAI spider)
        {
            return spider != null && HeldBodyField.GetValue(spider) != null;
        }

        // Waits (up to 10 s) until this game has given the spider its body. Returns via 'ready'.
        private static IEnumerator WaitForHeldBody(SandSpiderAI spider, Action<bool> ready)
        {
            float waited = 0f;
            while (spider != null && !SpiderHoldsBody(spider) && waited < 10f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            ready(spider != null && !spider.isEnemyDead && SpiderHoldsBody(spider));
        }

        internal static IEnumerator WrapWhenReady(SandSpiderAI spider)
        {
            bool ok = false;
            yield return CocoonRunnerWait(spider, r => ok = r);
            if (!ok || CoroutineField.GetValue(spider) != null) yield break;
            try
            {
                CoroutineField.SetValue(spider, spider.StartCoroutine((IEnumerator)WrapMethod.Invoke(spider, null)));
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Late wrap failed: " + e);
            }
        }

        internal static IEnumerator HangWhenReady(SandSpiderAI spider)
        {
            bool ok = false;
            yield return CocoonRunnerWait(spider, r => ok = r);
            if (!ok)
            {
                // Never got the body: at least start the death countdown for whoever this spider caught.
                OnBodyHung(null, spider);
                yield break;
            }
            // Let a late wrap start, then let it finish before hanging, as on the spider's own game.
            yield return new WaitForSeconds(0.3f);
            float waited = 0f;
            while (spider != null && CoroutineField.GetValue(spider) != null && waited < 8f)
            {
                waited += Time.deltaTime;
                yield return null;
            }
            if (spider == null || spider.isEnemyDead || !SpiderHoldsBody(spider)) yield break;
            try
            {
                HangBodyMethod.Invoke(spider, null);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Late hang failed: " + e);
            }
        }

        private static IEnumerator CocoonRunnerWait(SandSpiderAI spider, Action<bool> ready)
        {
            return WaitForHeldBody(spider, ready);
        }

        private static IEnumerator FailsafeRelease(int id, CocoonState owner, float seconds)
        {
            yield return new WaitForSeconds(seconds);
            CocoonState s;
            // A victim who was dropped recently is busy struggling: give them time instead of cutting it short.
            while (Active.TryGetValue(id, out s) && s == owner && !s.Hung && s.Dropped && Time.time - s.LastDropAt < 40f)
                yield return new WaitForSeconds(5f);
            if (Active.TryGetValue(id, out s) && s == owner && !s.Hung)
            {
                Plugin.Log.LogWarning("Player " + id + " was never hung up: safety release.");
                End(id);
            }
        }

        private static IEnumerator DeathAfter(int id, CocoonState owner, float seconds)
        {
            float start = Time.time;
            while (Time.time < start + seconds + owner.ExtraSeconds)
            {
                yield return new WaitForSeconds(0.25f);
                CocoonState alive;
                if (!Active.TryGetValue(id, out alive) || alive != owner) yield break;
            }
            // A timer from an earlier catch must never kill someone who was freed and caught again.
            CocoonState current;
            if (!Active.TryGetValue(id, out current) || current != owner) yield break;
            try
            {
                if (current.Hung && (Plugin.DeadStayHanging.Value || (current.MaskTrap && !current.MaskSprung && Plugin.MaskTrap.Value))) { DormantDeath(id); yield break; }
                Kill(id);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Kill failed: " + e);
            }
        }

        // Only the victim's own game kills them. Everyone else's game learns about it
        // from the game's normal death message, and RemoveDeadVictims() tidies up.
        public static void Kill(int id, int maskTypeId = 0)
        {
            CocoonState state;
            if (!Active.TryGetValue(id, out state)) return;
            PlayerControllerB p = state.Player;
            if (!IsLocal(p)) return;

            Active.Remove(id);
            StopCamera(state, false); // KillPlayer switches to the death camera itself
            p.disableMoveInput = false;
            p.disableLookInput = false;

            Plugin.Log.LogInfo("Player " + id + " dies in the cocoon.");

            // Die the normal way WITH a body: the game then makes an ordinary pick-up-able corpse. First the
            // hanging stand-in is removed and the player's body is moved to where it hung, so the real corpse
            // appears there.
            bool normalBody = false;
            try
            {
                DeadBodyInfo standIn = state.StandIn != null ? state.StandIn : p.deadBody;
                Plugin.Dbg("Kill check: stand-in " + (state.StandIn != null ? "present" : "MISSING") + ", player's deadBody " + (p.deadBody != null ? "present" : "null")
                    + ", AllowPlayerDeath=" + p.AllowPlayerDeath() + ", IsOwner=" + p.IsOwner + ", bodyParts=" + (standIn != null && standIn.bodyParts != null ? standIn.bodyParts.Length.ToString() : "none") + ".");
                // Only when the death will really happen: if another mod or the game blocks it, the player is
                // freed below and the stand-in must still be there for that.
                if (p.AllowPlayerDeath() && standIn != null && standIn.bodyParts != null && standIn.bodyParts.Length > 5)
                {
                    Vector3 hip = standIn.bodyParts[5].transform.position;
                    p.thisPlayerBody.position = hip - Vector3.up * 1.32f;
                    p.transform.position = p.thisPlayerBody.position;
                    DiscardStandIn(state, standIn);
                    if (p.deadBody == standIn) p.deadBody = null;
                    normalBody = true;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not swap the stand-in for a normal body: " + e.Message); }
            p.KillPlayer(Vector3.zero, normalBody, DeathCause(), maskTypeId);
            if (p.isPlayerDead && !normalBody) EnsureCorpseGrabbable(state); // does nothing unless this game is the host

            // If something blocked the death (Imperium's god mode, the game's "allow death" switch, another mod),
            // the player is still alive but our camera is already off: they would walk around seeing nothing.
            // Give them their own camera back and free them from the cocoon instead.
            if (!p.isPlayerDead)
            {
                Plugin.Log.LogWarning("Player " + id + " did not die: the game or another mod (for example Imperium's god mode) blocked it. Freeing them from the cocoon instead.");
                try
                {
                    StartOfRound sr = StartOfRound.Instance;
                    Plugin.Log.LogInfo("Why the death was refused: allowLocalPlayerDeath=" + sr.allowLocalPlayerDeath + ", testRoom=" + (sr.testRoom != null ? "yes" : "no")
                        + ", timeSinceRoundStarted=" + sr.timeSinceRoundStarted.ToString("0.0") + ", shipDoorsEnabled=" + sr.shipDoorsEnabled
                        + ", AllowPlayerDeath()=" + p.AllowPlayerDeath() + ", isPlayerDead=" + p.isPlayerDead + ", IsOwner=" + p.IsOwner + ", cause=" + DeathCause() + ", spawnBody=" + normalBody + ".");
                    HarmonyLib.Patches pi = HarmonyLib.Harmony.GetPatchInfo(AccessTools.Method(typeof(PlayerControllerB), "KillPlayer"));
                    if (pi != null)
                    {
                        foreach (HarmonyLib.Patch x in pi.Prefixes) Plugin.Log.LogInfo("KillPlayer prefix from: " + x.owner + " (" + x.PatchMethod.DeclaringType + "." + x.PatchMethod.Name + ")");
                        foreach (HarmonyLib.Patch x in pi.Postfixes) Plugin.Log.LogInfo("KillPlayer postfix from: " + x.owner + " (" + x.PatchMethod.DeclaringType + "." + x.PatchMethod.Name + ")");
                        foreach (HarmonyLib.Patch x in pi.Transpilers) Plugin.Log.LogInfo("KillPlayer transpiler from: " + x.owner + " (" + x.PatchMethod.DeclaringType + "." + x.PatchMethod.Name + ")");
                    }
                    else Plugin.Log.LogInfo("KillPlayer: no Harmony patches at all (a MonoMod hook, if any, would not show here).");
                }
                catch (Exception e) { Plugin.Log.LogWarning("Death diagnostic failed: " + e.Message); }
                StartOfRound sor = StartOfRound.Instance;
                if (sor != null && p.gameplayCamera != null)
                {
                    sor.SwitchCamera(p.gameplayCamera);
                    p.ChangeAudioListenerToObject(p.gameplayCamera.gameObject);
                }
                Active[id] = state;
                End(id, true);
                CocoonNet.RequestRelease(id);
            }
        }

        // A mask-trapped victim was cut down: the mask finishes what it started. Only the victim's own game does the killing.
        // Dead-but-still-hanging cocoons. Kept apart from Active so none of the code that assumes a living victim ever sees them.
        internal static readonly Dictionary<int, CocoonState> Dormants = new Dictionary<int, CocoonState>();

        // Moves a hanging victim from the live list to the dormant list (the cocoon stays, the victim is dead or about to be).
        internal static bool DormantMove(int id)
        {
            CocoonState s;
            if (!Active.TryGetValue(id, out s)) return false;
            s.Dormant = true;
            Active.Remove(id);
            Dormants[id] = s;
            return true;
        }

        // The 45 seconds ran out (and DeadStayHanging is on, or a mask is on them): the victim dies, but the cocoon stays hanging
        // until somebody cuts it open. Every game's own timer ends up here, but only the victim's game kills them, and it tells
        // the other games first (their hang timers run a few seconds off, so they may see the death before their own timer fires).
        internal static void DormantDeath(int id)
        {
            CocoonState s;
            if (!Active.TryGetValue(id, out s)) return;
            bool mask = s.MaskTrap && !s.MaskSprung;
            DormantMove(id);
            PlayerControllerB p = s.Player;
            Plugin.Log.LogInfo("Player " + id + "'s time ran out: they die and the cocoon stays hanging until it is cut open" + (mask ? " (the Masked waits inside)." : "."));
            if (!IsLocal(p)) return;
            CocoonNet.RequestDormant(id);
            StopCamera(s, false);
            p.disableMoveInput = false;
            p.disableLookInput = false;
            p.KillPlayer(Vector3.zero, false, DeathCause(), s.MaskTypeId);
        }

        // Somebody cut open a dormant cocoon that held a Masked: the cocoon and the body go, the Masked takes their place (set up by MaskTrap).
        internal static void OpenDormant(int id)
        {
            CocoonState s;
            if (!Dormants.TryGetValue(id, out s)) return;
            s.MaskSprung = true;
            Dormants.Remove(id);
            try { if (s.Player != null && s.Player.deadBody != null) s.Player.deadBody.DeactivateBody(false); } catch (Exception) { }
            try { if (s.StandIn != null) DiscardStandIn(s, s.StandIn); } catch (Exception) { }
        }

        // Somebody cut open a dormant cocoon with nothing special inside: it goes back to the normal "dead victim" tidy-up, which frees the corpse.
        private static bool OpenDormantPlain(int id)
        {
            CocoonState s;
            if (!Dormants.TryGetValue(id, out s)) return false;
            Dormants.Remove(id);
            s.Dormant = false;
            Active[id] = s;
            Plugin.Log.LogInfo("Player " + id + "'s cocoon was cut open: the body is freed.");
            return true;
        }

        internal static void MaskDeath(int id)
        {
            if (Dormants.ContainsKey(id)) { OpenDormant(id); return; }
            CocoonState s;
            if (!Active.TryGetValue(id, out s)) return;
            s.MaskSprung = true;
            if (IsLocal(s.Player)) Kill(id, s.MaskTypeId);
        }

        public static void EndAll()
        {
            Dormants.Clear();
            foreach (int id in new List<int>(Active.Keys))
            {
                End(id);
            }
        }

        // F9: free MYSELF immediately (even if the network is broken), then tell everyone else's game
        // to do the same. It must not touch other players locally, or the games drift apart.
        public static void EmergencyRelease()
        {
            GameNetworkManager gnm = GameNetworkManager.Instance;
            PlayerControllerB me = gnm != null ? gnm.localPlayerController : null;
            if (me == null) return;
            int id = (int)me.playerClientId;
            if (!Active.ContainsKey(id)) return;

            Plugin.Log.LogInfo("Emergency release (F9) for player " + id + ".");
            End(id);
            CocoonNet.RequestRelease(id);
        }

        // DIAGNOSTIC: doors reported vanishing around a wrap. Counts the facility's doors and says how many are hidden.
        private static IEnumerator LogDoorsLater(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            LogDoors(seconds.ToString("0") + "s after the wrap");
        }

        internal static void LogDoors(string when)
        {
            try
            {
                Type doorType = AccessTools.TypeByName("DoorLock");
                if (doorType == null) { Plugin.Log.LogInfo("Doors " + when + ": no DoorLock type."); return; }
                UnityEngine.Object[] doors = UnityEngine.Object.FindObjectsOfType(doorType, true);
                GameNetworkManager gnm = GameNetworkManager.Instance;
                Vector3 me = gnm != null && gnm.localPlayerController != null ? gnm.localPlayerController.transform.position : Vector3.zero;
                int inactive = 0, noVisible = 0, noCollider = 0;
                string hidden = "";
                foreach (UnityEngine.Object o in doors)
                {
                    Component c = o as Component;
                    if (c == null) continue;
                    bool active = c.gameObject.activeInHierarchy;
                    bool anyRenderer = false, anyCollider = false;
                    foreach (Renderer r in c.GetComponentsInChildren<Renderer>(true)) if (r.enabled && r.gameObject.activeInHierarchy) { anyRenderer = true; break; }
                    foreach (Collider col in c.GetComponentsInChildren<Collider>(true)) if (col.enabled && col.gameObject.activeInHierarchy) { anyCollider = true; break; }
                    if (!active) inactive++;
                    if (!anyRenderer) noVisible++;
                    if (!anyCollider) noCollider++;
                    if ((!active || !anyRenderer) && hidden.Length < 300)
                        hidden += " [" + c.gameObject.name + " active=" + active + " renderers=" + anyRenderer + " " + Vector3.Distance(me, c.transform.position).ToString("0") + "m]";
                }
                if (Plugin.VerboseLogs.Value) Plugin.Log.LogInfo("Doors " + when + ": total=" + doors.Length + " inactive=" + inactive + " noVisibleRenderer=" + noVisible + " noEnabledCollider=" + noCollider + hidden);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Door diagnostic failed: " + e.Message);
            }
        }

        private static void AddCollider(CocoonState state, Collider c)
        {
            if (c == null || state.Colliders.Contains(c)) return;
            state.Colliders.Add(c);
            state.ColliderWasEnabled.Add(c.enabled);
        }

        private static void DisableColliders(CocoonState state)
        {
            for (int i = 0; i < state.Colliders.Count; i++)
            {
                if (state.Colliders[i] != null && state.Colliders[i].enabled) state.Colliders[i].enabled = false;
            }
        }

        private static void RestoreColliders(CocoonState state)
        {
            for (int i = 0; i < state.Colliders.Count; i++)
            {
                if (state.Colliders[i] != null) state.Colliders[i].enabled = state.ColliderWasEnabled[i];
            }
        }

        // Puts a victim back to normal (safety net / F9).
        public static void End(int id, bool teleportToBody = false)
        {
            CocoonState state;
            if (!Active.TryGetValue(id, out state)) return;
            Active.Remove(id);

            PlayerControllerB p = state.Player;
            if (p != null && !p.isPlayerDead) RestoreColliders(state); // a dead player's body stays non-solid
            if (p == null || p.isPlayerDead)
            {
                // The game already handled their model and body.
                StopCamera(state, false);
                return;
            }

            ImmuneUntil[id] = Time.time + Plugin.ImmunitySeconds.Value;
            StopCamera(state, true);

            for (int i = 0; i < state.Renderers.Count; i++)
            {
                if (state.Renderers[i] != null) state.Renderers[i].enabled = state.WereEnabled[i];
            }

            if (IsLocal(p))
            {
                p.disableMoveInput = false;
                p.disableLookInput = false;
            }

            if (p.deadBody != null)
            {
                // If the spider is still holding / wrapping this body, make it let go first,
                // otherwise its wrapping routine would hit a destroyed object.
                SandSpiderAI spider = state.Spider;
                if (spider != null && !spider.isEnemyDead && HeldBodyField.GetValue(spider) == (object)p.deadBody)
                {
                    CancelSpoolingMethod.Invoke(spider, null);
                    CoroutineField.SetValue(spider, null); // same game quirk as above
                }
                if (teleportToBody && (state.Hung || state.Dropped) && IsLocal(p))
                {
                    MoveVictimUnderBody(p, state.Spider, state.Buried ? (Vector3?)state.DigSpot : null);
                }
                BrackenThief.ReleaseCarry(state, p.deadBody);
                Transform hangPoint = p.deadBody.attachedTo;
                UnityEngine.Object.Destroy(p.deadBody.gameObject);
                p.deadBody = null;
                if (state.Hung && hangPoint != null) DestroyRope(hangPoint);
            }
            Plugin.Log.LogInfo("Player " + id + " released (this is my own player: " + IsLocal(p) + ").");
            if (IsLocal(p)) LogDoors("when released");
            if (IsLocal(p)) CocoonRunner.Run(HinderWatchdog(p));
        }

        // After a release the player may be left permanently slowed (a web that still thinks it holds them, or a
        // slow-down nothing is holding). For a few minutes, quietly put that right. Normal webs are left alone.
        private static IEnumerator HinderWatchdog(PlayerControllerB p)
        {
            float end = Time.time + 180f;
            float slowSince = -1f;
            while (Time.time < end)
            {
                yield return new WaitForSeconds(0.5f);
                if (p == null || p.isPlayerDead) yield break;
                if (Active.ContainsKey((int)p.playerClientId)) yield break; // wrapped again: the next release restarts this
                if (p.isMovementHindered <= 0 && Mathf.Abs(p.hinderedMultiplier - 1f) < 0.01f) { slowSince = -1f; continue; }
                // Quicksand, water and Cadaver Bloom slow the player on purpose: leave those alone.
                if (WebIgnorePatch.SlowedByGame(p)) { slowSince = -1f; continue; }
                // Short slow-downs (a zap gun shock, say) end by themselves: only step in once it has lasted a while.
                if (slowSince < 0f) slowSince = Time.time;
                if (Time.time - slowSince < 5f) continue;
                WebIgnorePatch.FixStuckHindrance(p);
                slowSince = -1f;
            }
        }

        // Safety net: if a spider stands still while carrying a victim for too long (whatever the
        // cause), hang the body where it stands. That also starts the death countdown as normal.
        // Only the spider's owner does this, exactly like the game's own hanging code.
        public static void WatchSpiders()
        {
            if (Active.Count == 0) return;
            foreach (CocoonState s in new List<CocoonState>(Active.Values))
            {
                SandSpiderAI spider = s.Spider;

                // One-off diagnostic: wrapped up for a while but still not hung. Shows what the spider is doing.
                if (!s.DiagLogged && !s.Hung && spider != null && s.Player != null && Time.time - s.BeganAt > 25f)
                {
                    s.DiagLogged = true;
                    try
                    {
                        Plugin.Log.LogWarning("Spider diagnostic: player " + s.Player.playerClientId
                            + " wrapped 25s but not hung. state=" + spider.currentBehaviourStateIndex
                            + " owner=" + spider.IsOwner
                            + " spooling=" + SpoolingField.GetValue(spider)
                            + " spooled=" + SpooledField.GetValue(spider)
                            + " wrapRoutineSet=" + (CoroutineField.GetValue(spider) != null)
                            + " holdingTheirBody=" + (HeldBodyField.GetValue(spider) == (object)s.Player.deadBody)
                            + " stunTimer=" + (StunField != null ? StunField.GetValue(spider) : null));
                    }
                    catch (Exception e)
                    {
                        Plugin.Log.LogWarning("Spider diagnostic failed: " + e.Message);
                    }
                }

                // The spider died while it had (or was fetching) a victim: they are left lying there and must struggle free.
                // Only the host decides, once.
                if (!s.Hung && !s.Dropped && !s.NoLiveSpider && spider != null && spider.isEnemyDead && s.Player != null && s.Player.deadBody != null
                    && s.Player.deadBody.attachedTo == null && Time.time - s.BeganAt > 2f
                    && Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsServer)
                {
                    Plugin.Log.LogInfo("The spider died: player " + s.Player.playerClientId + " must struggle free.");
                    CocoonNet.RequestDrop((int)s.Player.playerClientId, 255);
                    continue;
                }
                if (s.Hung || spider == null || spider.isEnemyDead || !spider.IsOwner || s.Player == null) continue;

                if (LyingOnGround(s)) { s.LostSince = -1f; s.StillSince = -1f; continue; } // dropped on purpose: no safety net

                DeadBodyInfo body = s.Player.deadBody;
                if (body == null || HeldBodyField.GetValue(spider) != (object)body)
                {
                    s.StillSince = -1f;
                    // The spider let go of the body before hanging it (the game does this when the
                    // spider starts chasing someone). Nothing would ever hang it, so free the victim.
                    if (body != null && Time.time - s.BeganAt > 6f)
                    {
                        if (s.LostSince < 0f) s.LostSince = Time.time;
                        else if (Time.time - s.LostSince > 4f)
                        {
                            // Already dropped on purpose a moment ago: leave it to the struggle / go-back logic.
                            if (s.Dropped && Time.time - s.LastDropAt < 15f) { s.LostSince = Time.time; continue; }
                            Plugin.Log.LogInfo("Drop check: dropped=" + s.Dropped + " attachedTo=" + (body.attachedTo != null ? body.attachedTo.name : "none")
                                + " claim=" + (s.Claim != null) + " hung=" + s.Hung);
                            // Not freed for nothing: they lie where the spider let go and have to struggle free (or be cut down).
                            Plugin.Log.LogWarning("Spider dropped player " + s.Player.playerClientId + " without hanging them: they must struggle free.");
                            s.LostSince = -1f;
                            CocoonNet.RequestDrop((int)s.Player.playerClientId, 255);
                        }
                    }
                    continue;
                }
                s.LostSince = -1f;

                // Wrapping the body (and being stunned) are legitimate reasons to stand still.
                bool busy = (bool)SpoolingField.GetValue(spider);
                if (StunField != null && (float)StunField.GetValue(spider) > 0f) busy = true;

                Vector3 pos = spider.meshContainer != null ? spider.meshContainer.position : spider.transform.position;
                bool carriedLong = !busy && Plugin.CarryTimeoutSeconds.Value > 0f && Time.time - s.BeganAt >= Plugin.CarryTimeoutSeconds.Value;
                if (!carriedLong && (s.StillSince < 0f || busy || Vector3.Distance(pos, s.LastSpiderPos) > 0.5f))
                {
                    s.LastSpiderPos = pos;
                    s.StillSince = Time.time;
                    continue;
                }
                bool stuckStill = Time.time - s.StillSince >= Plugin.StuckSeconds.Value;
                bool carriedTooLong = Plugin.CarryTimeoutSeconds.Value > 0f && Time.time - s.BeganAt >= Plugin.CarryTimeoutSeconds.Value;
                if (!stuckStill && !carriedTooLong) continue;

                // Stalled before it ever wrapped the victim: wrap first, then hang (the wrap counts as busy).
                if (!s.NetWrapped && !(bool)SpooledField.GetValue(spider))
                {
                    s.NetWrapped = true;
                    s.StillSince = Time.time;
                    StartWrap(spider, "because it stalled");
                    continue;
                }

                Plugin.Log.LogWarning((stuckStill ? "Spider stuck" : "Spider carrying too long") + " with player " + s.Player.playerClientId + ": hanging them where it stands.");
                s.StillSince = -1f;
                try
                {
                    HangBodyMethod.Invoke(spider, null);
                    spider.SpiderHangBodyServerRpc();
                    spider.targetPlayer = null;
                    if (spider.currentBehaviourStateIndex == 2) spider.SwitchToBehaviourState(0);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError("Unsticking the spider failed: " + e);
                }
            }
        }

        // ------------------------------------------------------------------
        // hit a spider that is carrying a victim and it drops them to fight back.
        // The victim lies helpless on the ground and must mash a key to struggle free (or a teammate cuts them down).
        // ------------------------------------------------------------------

        // The victim's body is lying where the spider dropped it (not carried, not hung up).
        internal static bool LyingOnGround(CocoonState s)
        {
            return s != null && s.Dropped && !s.Hung && s.Player != null && s.Player.deadBody != null
                && s.Player.deadBody.attachedTo == null && s.Claim == null;
        }

        // Runs on every game when a spider is hit; only the spider's owner acts.
        internal static void SpiderWasHit(SandSpiderAI spider, PlayerControllerB attacker)
        {
            try
            {
                if (!Plugin.SpiderDropsWhenHit.Value || spider == null || attacker == null) return;
                if (spider.isEnemyDead || !spider.IsOwner) return;
                foreach (KeyValuePair<int, CocoonState> kv in Active)
                {
                    CocoonState s = kv.Value;
                    if (s.Spider != spider || s.Hung || s.Player == null || s.Player.deadBody == null) continue;
                    if (HeldBodyField.GetValue(spider) != (object)s.Player.deadBody) continue;
                    if (Time.time - s.LastDropAt < 1.5f) return;
                    s.LastDropAt = Time.time;
                    Plugin.Log.LogInfo("Spider hit by player " + attacker.playerClientId + " while carrying player " + kv.Key + ": dropping them to fight back.");
                    CocoonNet.RequestDrop(kv.Key, (int)attacker.playerClientId);
                    return;
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("SpiderWasHit failed: " + e);
            }
        }

        // Testing only: acts as if somebody hit a spider that is carrying a victim (no attacker, so nobody is chased).
        internal static void DebugFakeHit()
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsServer) { Plugin.Log.LogWarning("Fake hit key: only the host can use it."); return; }
            foreach (KeyValuePair<int, CocoonState> kv in Active)
            {
                CocoonState s = kv.Value;
                SandSpiderAI spider = s.Spider;
                if (spider == null || spider.isEnemyDead || s.Hung || s.Player == null || s.Player.deadBody == null) continue;
                if (HeldBodyField.GetValue(spider) != (object)s.Player.deadBody) continue;
                Plugin.Log.LogInfo("Fake hit key: dropping player " + kv.Key + " as if the spider had been hit.");
                s.LastDropAt = Time.time;
                CocoonNet.RequestDrop(kv.Key, 255);
                return;
            }
            Plugin.Log.LogInfo("Fake hit key: no spider is carrying anyone right now.");
        }

        // Runs on EVERY player's game (the host applies its own broadcast directly).
        // An outdoor spider reaches the point where it would hang its catch: drop the cocoon here instead.
        internal static void OutdoorDrop(DeadBodyInfo held, SandSpiderAI spider)
        {
            try
            {
                if (held == null || spider == null || !spider.IsOwner) return;
                foreach (KeyValuePair<int, CocoonState> kv in Active)
                {
                    CocoonState s = kv.Value;
                    if (s == null || s.Player == null || s.Player.deadBody != held) continue;
                    if (s.Dropped && Time.time - s.LastDropAt < 5f) return;
                    s.NoRegrab = true;
                    Plugin.Log.LogInfo("Outdoor spider: no ceiling to hang player " + kv.Key + " from, so it drops the cocoon here. They must struggle free.");
                    CocoonNet.RequestDrop(kv.Key, 255);
                    spider.targetPlayer = null;
                    spider.SwitchToBehaviourState(0);
                    return;
                }
            }
            catch (Exception e) { Plugin.Log.LogError("OutdoorDrop failed: " + e); }
        }

        public static void ApplyDrop(int victimId, int attackerId)
        {
            CocoonState s;
            if (!Active.TryGetValue(victimId, out s) || s.Hung) return;
            if (Time.time - s.DropAppliedAt < 1f) return; // the same drop arriving twice (host + broadcast)
            s.DropAppliedAt = Time.time;
            s.Dropped = true;
            s.LastDropAt = Time.time;
            s.StruggleProgress = 0f;
            SandSpiderAI spider = s.Spider;
            try
            {
                if (spider != null && !spider.isEnemyDead && s.Player != null && s.Player.deadBody != null
                    && HeldBodyField.GetValue(spider) == (object)s.Player.deadBody)
                {
                    s.WasSpooled = (bool)SpooledField.GetValue(spider);
                    CancelSpoolingMethod.Invoke(spider, null);
                    CoroutineField.SetValue(spider, null); // same game quirk as elsewhere
                }
                Plugin.Log.LogInfo("Player " + victimId + " was dropped by the spider (this is my own player: " + IsLocal(s.Player) + ").");

                if (spider != null && !spider.isEnemyDead && spider.IsOwner)
                {
                    PlayerControllerB[] players = StartOfRound.Instance.allPlayerScripts;
                    PlayerControllerB attacker = attackerId >= 0 && attackerId < players.Length ? players[attackerId] : null;
                    if (attacker != null && !attacker.isPlayerDead)
                    {
                        spider.targetPlayer = attacker;
                        if (WatchFromDistanceField != null) WatchFromDistanceField.SetValue(spider, false);
                        if (ChaseTimerField != null) ChaseTimerField.SetValue(spider, 12.5f);
                        spider.SwitchToBehaviourState(2);
                    }
                    if (!s.RegrabActive && !s.NoRegrab) { s.RegrabActive = true; CocoonRunner.Run(RegrabAfterChase(s, spider)); }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("ApplyDrop failed: " + e);
            }
        }

        // After hunting the attacker for a while the spider goes back for the cocoon (if the victim is still in it).
        private static IEnumerator RegrabAfterChase(CocoonState s, SandSpiderAI spider)
        {
            try
            {
                IEnumerator inner = RegrabInner(s, spider);
                while (inner.MoveNext()) yield return inner.Current;
            }
            finally { s.RegrabActive = false; }
        }

        private static IEnumerator RegrabInner(CocoonState s, SandSpiderAI spider)
        {
            yield return new WaitForSeconds(Plugin.DropChaseSeconds.Value);
            while (true)
            {
                if (spider == null || spider.isEnemyDead || !spider.IsOwner || s.Player == null || s.Player.isPlayerDead) yield break;
                CocoonState cur;
                if (!Active.TryGetValue((int)s.Player.playerClientId, out cur) || cur != s) yield break;
                if (!LyingOnGround(s)) yield break; // picked up by something else, hung, or freed
                // Busy carrying somebody else (it bit the attacker, say): leave this one on the ground for now.
                object heldNow = HeldBodyField.GetValue(spider);
                if (heldNow != null && heldNow != (object)s.Player.deadBody) { yield return new WaitForSeconds(1f); continue; }
                // Do not go back for the cocoon while someone is still hitting it: wait for a quiet moment.
                if (Time.time - s.LastDropAt >= Plugin.DropChaseSeconds.Value) break;
                yield return new WaitForSeconds(1f);
            }
            Plugin.Log.LogInfo("Spider goes back for player " + s.Player.playerClientId + "'s cocoon.");
            s.BeganAt = Time.time; // the stall timers start afresh
            s.StillSince = -1f;
            s.LostSince = -1f;
            s.NetWrapped = false;
            CocoonRunner.Run(SpiderApproach(s));
        }

        // The victim's own game: mash the key to wriggle free of a cocoon lying on the ground.
        internal static bool StruggleActive; // for the on-screen bar
        internal static float StruggleBar;

        public static void TickStruggle()
        {
            StruggleActive = false;
            GameNetworkManager gnm = GameNetworkManager.Instance;
            PlayerControllerB me = gnm != null ? gnm.localPlayerController : null;
            if (me == null) return;
            CocoonState s;
            if (!Active.TryGetValue((int)me.playerClientId, out s) || !LyingOnGround(s)) { if (s != null) s.StruggleProgress = 0f; return; }
            if (me.isTypingChat || me.inTerminalMenu || (me.quickMenuManager != null && me.quickMenuManager.isMenuOpen)) return;

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            float step = 1f / Mathf.Max(3, Plugin.StrugglePresses.Value);
            s.StruggleProgress = Mathf.Max(0f, s.StruggleProgress - Plugin.StruggleDecayPerSecond.Value * Time.deltaTime);
            if (keyboard != null && keyboard[Plugin.StruggleKey.Value].wasPressedThisFrame) s.StruggleProgress += step;
            StruggleActive = true;
            StruggleBar = Mathf.Clamp01(s.StruggleProgress);

            if (s.StruggleProgress >= 1f)
            {
                s.StruggleProgress = 0f;
                StruggleActive = false;
                Plugin.Log.LogInfo("Player " + me.playerClientId + " struggled free of the cocoon.");
                CocoonNet.RequestRelease((int)me.playerClientId);
            }
        }

        // Runs on EVERY player's game when someone finishes cutting a victim down.
        public static void ApplyRelease(int id)
        {
            if (OpenDormantPlain(id)) return;
            CocoonState s;
            if (!Active.TryGetValue(id, out s)) return;
            // A dead victim is not "cut down" alive: the dead-victim tidy-up (RemoveDeadVictims) frees the corpse and makes it
            // pick-up-able. (The host gets each release twice, its own call plus its own broadcast; after a dormant cocoon was
            // opened the second one used to land here and skip the pick-up object.)
            if (s.Player != null && s.Player.isPlayerDead) return;
            Plugin.Log.LogInfo("Player " + id + " was cut down.");
            End(id, true);
        }

        private sealed class SideState { public float Until; public bool Outside; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, SideState> SideCache
            = new System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, SideState>();

        // Is this spot outdoors? Judged by which set of AI nodes (the monsters' own waypoints) is nearer, because the
        // game's inside/outside flags are only set on some players' games (a spawn-key spider, say) or are stale.
        internal static bool PositionOutdoors(Vector3 pos)
        {
            RoundManager rm = RoundManager.Instance;
            if (rm == null) return false;
            if (rm.outsideAINodes == null || rm.outsideAINodes.Length == 0)
            {
                try { rm.GetOutsideAINodes(); } catch (Exception) { }
            }
            float dIn = NearestNodeDistance(rm.insideAINodes, pos);
            float dOut = NearestNodeDistance(rm.outsideAINodes, pos);
            return dOut < dIn;
        }

        // Same answer on every player's game: true if the game says the spider is outside, or it stands nearer the outdoor nodes.
        internal static bool SpiderOutdoors(SandSpiderAI s)
        {
            if (s == null) return false;
            if (s.isOutside) return true;
            SideState c = SideCache.GetOrCreateValue(s);
            if (Time.time < c.Until) return c.Outside;
            c.Until = Time.time + 0.5f;
            c.Outside = PositionOutdoors(s.transform.position);
            return c.Outside;
        }

        internal static float NearestNodeDistance(GameObject[] nodes, Vector3 pos)
        {
            float best = float.MaxValue;
            if (nodes == null) return best;
            foreach (GameObject n in nodes)
            {
                if (n == null) continue;
                float d = Vector3.Distance(n.transform.position, pos);
                if (d < best) best = d;
            }
            return best;
        }

        // The freed player's real body is wherever they were hit, so bring them to the cocoon.
        internal static void MoveVictimUnderBody(PlayerControllerB p, SandSpiderAI spider = null, Vector3? spot = null)
        {
            try
            {
                Vector3 pos = spot.HasValue ? spot.Value : p.deadBody.bodyParts[6].transform.position;
                // The cocoon hangs on the spider's side of the door. If the player went through an entrance
                // while wrapped (the door was already in use as they collapsed), they must come back to that side.
                bool inside = (spider != null) ? !SpiderOutdoors(spider) : p.isInsideFactory;
                // The flags can be wrong (a spawned or stale one): trust where the cocoon really is. Whichever set of
                // AI nodes has a node nearer to the cocoon is the side it hangs on.
                if (RoundManager.Instance != null)
                {
                    float dIn = NearestNodeDistance(RoundManager.Instance.insideAINodes, pos);
                    float dOut = NearestNodeDistance(RoundManager.Instance.outsideAINodes, pos);
                    bool byPlace = dIn < dOut;
                    if (byPlace != inside)
                    {
                        Plugin.Log.LogInfo("Cocoon is " + (byPlace ? "inside" : "outside") + " by position (" + dIn.ToString("F0") + " m from inside nodes, " + dOut.ToString("F0") + " m from outside ones), whatever the flags said.");
                        inside = byPlace;
                    }
                }
                if (p.isInsideFactory != inside)
                {
                    Plugin.Log.LogInfo("Freed player was on the other side of the door from their cocoon; bringing them back " + (inside ? "inside" : "outside") + ".");
                    p.isInsideFactory = inside;
                    if (IsLocal(p) && TimeOfDay.Instance != null)
                    {
                        TimeOfDay.Instance.insideLighting = inside;
                        TimeOfDay.Instance.SetInsideLightingDimness(doNotLerp: true, inside);
                    }
                }
                // Land on the nearest AI node (the points the monsters themselves walk between): they are
                // always on safe, walkable ground, unlike the floor under a carried cocoon (a pit, say).
                if (spot.HasValue) { p.TeleportPlayer(spot.Value + Vector3.up * 0.3f); return; } // dug out: they come up right at the hole
                GameObject[] nodes = RoundManager.Instance != null
                    ? (inside ? RoundManager.Instance.insideAINodes : RoundManager.Instance.outsideAINodes)
                    : null;
                GameObject bestNode = null;
                float bestDist = float.MaxValue;
                if (nodes != null)
                {
                    foreach (GameObject n in nodes)
                    {
                        if (n == null) continue;
                        float d = Vector3.Distance(n.transform.position, pos);
                        if (d < bestDist) { bestDist = d; bestNode = n; }
                    }
                }
                if (bestNode == null)
                {
                    Plugin.Log.LogWarning("No AI node found near the cocoon; the hidden player stays where they are.");
                    return;
                }
                p.TeleportPlayer(bestNode.transform.position + Vector3.up * 0.3f);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Could not move the freed player to the cocoon: " + e);
            }
        }

        // Removes the web line the body was hanging from.
        // Removes the hanging stand-in body the clean way: the spider lets go first, a thief puts it down,
        // and the rope it hung from goes with it (the same steps End() takes).
        internal static void DiscardStandIn(CocoonState state, DeadBodyInfo body)
        {
            if (body == null) return;
            try
            {
                SandSpiderAI spider = state != null ? state.Spider : null;
                if (spider != null && !spider.isEnemyDead && HeldBodyField.GetValue(spider) == (object)body)
                {
                    CancelSpoolingMethod.Invoke(spider, null);
                    CoroutineField.SetValue(spider, null);
                }
                if (state != null) BrackenThief.ReleaseCarry(state, body);
                Transform hangPoint = body.attachedTo;
                UnityEngine.Object.Destroy(body.gameObject);
                if (state != null && state.Hung && hangPoint != null) DestroyRope(hangPoint);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not remove the stand-in body cleanly: " + e.Message); }
        }

        internal static void DestroyRope(Transform hangPoint)
        {
            try
            {
                SetLineRendererPoints rope = hangPoint.GetComponentInParent<SetLineRendererPoints>();
                if (rope != null) UnityEngine.Object.Destroy(rope.gameObject);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Could not remove the rope: " + e.Message);
            }
        }

        // ------------------------------------------------------------------
        // Rescue: stand near a hung cocoon and hold the key to cut the victim down.
        // ------------------------------------------------------------------

        private const float RescueRange = 5f;
        private const float DigRange = 3f;
        private static int cutTarget = -1;
        private static float cutProgress;
        private static float lastRequestTime = -10f;
        private static bool promptShown;

        public static void UpdateRescue()
        {
            Trapdoor.TidyMarkers();
            Trapdoor.KeepUpright();
            GameNetworkManager gnm = GameNetworkManager.Instance;
            PlayerControllerB me = gnm != null ? gnm.localPlayerController : null;
            if (me == null) return;

            int target = -1;
            bool canAct = me.isPlayerControlled && !me.isPlayerDead && !IsCocooned(me)
                && !me.isTypingChat && !me.inTerminalMenu && !me.inSpecialMenu
                && (me.quickMenuManager == null || !me.quickMenuManager.isMenuOpen)
                && Time.time - lastRequestTime > 2f;

            if (canAct && Active.Count > 0)
            {
                float best = RescueRange;
                Vector3 eye = me.gameplayCamera.transform.position;
                foreach (KeyValuePair<int, CocoonState> kv in Active)
                {
                    CocoonState s = kv.Value;
                    if (!(s.Hung || LyingOnGround(s)) || s.Player == null || s.Player == me) continue;
                    float d;
                    if (s.Buried)
                    {
                        // Dragged underground: teammates dig at the disturbed earth, wherever the body is now.
                        d = Vector3.Distance(me.transform.position, s.DigSpot);
                        if (d > DigRange) continue;
                    }
                    else
                    {
                        DeadBodyInfo body = s.Player.deadBody;
                        if (body == null || body.bodyParts == null || body.bodyParts.Length <= 6) continue;
                        d = Vector3.Distance(eye, body.bodyParts[6].transform.position);
                    }
                    if (d < best)
                    {
                        best = d;
                        target = kv.Key;
                    }
                }
            }

            if (target < 0 && canAct && Dormants.Count > 0)
            {
                float bestD = RescueRange;
                Vector3 eyeD = me.gameplayCamera.transform.position;
                foreach (KeyValuePair<int, CocoonState> kv in Dormants)
                {
                    DeadBodyInfo body = kv.Value.StandIn;
                    if (body == null || body.bodyParts == null || body.bodyParts.Length <= 6) continue;
                    float d = Vector3.Distance(eyeD, body.bodyParts[6].transform.position);
                    if (d < bestD) { bestD = d; target = kv.Key; }
                }
            }

            if (target < 0 && AbandonedCocoons.Tick(me, canAct)) { cutTarget = -1; cutProgress = 0f; return; }

            if (target < 0)
            {
                cutTarget = -1;
                cutProgress = 0f;
                if (promptShown)
                {
                    promptShown = false;
                    me.cursorTip.text = "";
                }
                return;
            }

            if (target != cutTarget)
            {
                cutTarget = target;
                cutProgress = 0f;
            }

            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            bool held = keyboard != null && keyboard[Plugin.CutDownKey.Value].isPressed;
            cutProgress = held ? cutProgress + Time.deltaTime : 0f;

            CocoonState tState;
            bool dig = Active.TryGetValue(target, out tState) && tState.Buried;
            float need = Mathf.Max(0.5f, dig ? Plugin.DigOutSeconds.Value : Plugin.CutDownSeconds.Value);
            bool slowed = IsVenomed(me) && Plugin.VenomedCutMultiplier.Value > 1.01f;
            if (slowed) need *= Plugin.VenomedCutMultiplier.Value;
            bool knife = !dig && Plugin.KnifeCutMultiplier.Value < 0.99f && me.isHoldingObject && me.currentlyHeldObjectServer is KnifeItem;
            if (knife) need = Mathf.Max(0.5f, need * Plugin.KnifeCutMultiplier.Value);
            bool shovel = dig && Plugin.ShovelDigMultiplier.Value < 0.99f && IsShovel(me);
            if (shovel) need = Mathf.Max(0.5f, need * Plugin.ShovelDigMultiplier.Value);
            int percent = Mathf.Min(100, Mathf.RoundToInt(cutProgress / need * 100f));
            me.cursorTip.text = held
                ? (dig ? "Digging them out... " : "Cutting them down... ") + percent + "%" + (slowed ? " (venom slows you)" : "") + (knife ? " (knife)" : "") + (shovel ? " (shovel)" : "") + TimeSuffix(target)
                : "[Hold " + Plugin.CutDownKey.Value + "] " + (dig ? "Dig them out" : "Cut them down") + TimeSuffix(target);
            promptShown = true;

            if (cutProgress >= need)
            {
                cutProgress = 0f;
                cutTarget = -1;
                lastRequestTime = Time.time;
                Plugin.Log.LogInfo("Cutting down player " + target);
                CocoonNet.RequestRelease(target, true);
            }
        }

        // A real shovel (the stop and yield signs are shovels to the game too, but they are no use for digging).
        private static bool IsShovel(PlayerControllerB me)
        {
            try
            {
                if (me == null || !me.isHoldingObject || !(me.currentlyHeldObjectServer is Shovel)) return false;
                Item it = me.currentlyHeldObjectServer.itemProperties;
                return it != null && it.itemName != null && it.itemName.IndexOf("shovel", StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch (Exception) { return false; }
        }

        public static float SecondsLeft(CocoonState s)
        {
            return Mathf.Max(0f, s.HungAt + Plugin.HangSeconds.Value + s.ExtraSeconds - Time.time);
        }

        public static string FormatTime(float sec)
        {
            int n = Mathf.CeilToInt(sec);
            return (n / 60) + ":" + (n % 60).ToString("00");
        }

        private static string TimeSuffix(int id)
        {
            CocoonState s;
            if (!Plugin.ShowDeathTimer.Value || !Active.TryGetValue(id, out s) || !s.Hung) return "";
            return " (" + FormatTime(SecondsLeft(s)) + " left)";
        }

        // Forget victims who really died (killed by us, or by anything else).
        public static void RemoveDeadVictims()
        {
            if (Active.Count == 0) return;
            foreach (int id in new List<int>(Active.Keys))
            {
                CocoonState s = Active[id];
                if (s.Dormant) continue; // dead on purpose: the cocoon stays until it is opened
                if (s.Hung && s.Player != null && s.Player.isPlayerDead && (Plugin.DeadStayHanging.Value || (s.MaskTrap && !s.MaskSprung && Plugin.MaskTrap.Value)))
                {
                    if (s.DeadSeenAt < 0f) s.DeadSeenAt = Time.time;
                    if (Time.time - s.DeadSeenAt < 2f) continue; // the victim's game may still be telling us "my cocoon stays hanging"
                }
                if (s.Player == null || s.Player.isPlayerDead)
                {
                    StopCamera(s, false);
                    // If a thief was still carrying them, let go: otherwise the corpse stays glued to the thief
                    // and nobody can pick it up.
                    try
                    {
                        if (s.Thief != null || s.BugThief != null || s.BrackenDragPoint != null || s.BugCarryPoint != null)
                        {
                            Plugin.Log.LogInfo("Player " + id + " died while carried: setting the body down.");
                            BrackenThief.ReleaseCarry(s, s.StandIn != null ? s.StandIn : (s.Player != null ? s.Player.deadBody : null));
                        }
                    }
                    catch (Exception e) { Plugin.Log.LogWarning("Could not set the body down: " + e.Message); }
                    bool replaced = false;
                    try
                    {
                        // The game made a normal body: the hanging stand-in is no longer needed.
                        if (s.StandIn != null && s.Player != null && s.Player.deadBody != s.StandIn && s.Player.deadBody != null)
                        {
                            DiscardStandIn(s, s.StandIn);
                            replaced = true;
                        }
                    }
                    catch (Exception e) { Plugin.Log.LogWarning("Could not remove the stand-in body: " + e.Message); }
                    if (!replaced && s.StandIn != null && s.Player != null)
                    {
                        PendingStandIns.Add(s);
                        s.StandInDeadline = Time.time + 4f;
                    }
                    if (!replaced && s.StandIn != null) { if (Plugin.DebugLogging.Value) corpseDumpAt = Time.time + 6f; Active.Remove(id); continue; }
                    try
                    {
                        DeadBodyInfo db = (!replaced && s.Player != null) ? s.Player.deadBody : null;
                        if (db != null)
                        {
                            db.canBeGrabbedBackByPlayers = true;
                            if (db.attachedTo != null && db.grabBodyObject == null) { db.attachedTo = null; db.attachedLimb = null; db.matchPositionExactly = false; }
                            db.gameObject.SetActive(true);
                            SurfaceIfBuried(s, db);
                        }
                    }
                    catch (Exception e) { Plugin.Log.LogWarning("Could not free the corpse: " + e.Message); }
                    if (!replaced) EnsureCorpseGrabbable(s);
                    if (Plugin.DebugLogging.Value) corpseDumpAt = Time.time + 3f;
                    Active.Remove(id);
                }
            }
        }

        // The game only makes a body pick-up-able (its "ragdoll grabbable object") when a player dies WITH a
        // new body. A cocooned victim dies with the hanging stand-in body instead, so without this their
        // corpse could never be picked up. Only the host creates it, like the game does.
        static float corpseDumpAt = -1f;

        // The game's "bodyID" is either a plain int or a network variable holding one; handle both.
        static bool ReadBodyId(FieldInfo f, object inst, out int id)
        {
            id = -1;
            object v = f.GetValue(inst);
            if (v is int) { id = (int)v; return true; }
            if (v == null) return false;
            PropertyInfo vp = v.GetType().GetProperty("Value");
            if (vp == null) return false;
            object val = vp.GetValue(v, null);
            if (!(val is int)) return false;
            id = (int)val;
            return true;
        }

        static bool WriteBodyId(FieldInfo f, object inst, int id)
        {
            if (f.FieldType == typeof(int)) { f.SetValue(inst, id); return true; }
            object v = f.GetValue(inst);
            PropertyInfo vp = v != null ? v.GetType().GetProperty("Value") : null;
            if (vp == null) return false;
            vp.SetValue(v, id, null);
            return true;
        }

        // With DebugLogging on, 3 s after a wrapped player dies, write down what the game thinks of every
        // dead body and every pick-up object (so a body that cannot be picked up can be diagnosed).
        static readonly List<CocoonState> PendingStandIns = new List<CocoonState>();

        // The game's normal body can arrive a moment after the death is noticed. Once it is there the hanging
        // stand-in goes; if it never comes, fall back to making the stand-in itself pick-up-able.
        public static void TickStandIns()
        {
            for (int i = PendingStandIns.Count - 1; i >= 0; i--)
            {
                CocoonState s = PendingStandIns[i];
                try
                {
                    if (s.StandIn == null) { PendingStandIns.RemoveAt(i); continue; }
                    DeadBodyInfo cur = s.Player != null ? s.Player.deadBody : null;
                    if (cur != null && cur != s.StandIn)
                    {
                        DiscardStandIn(s, s.StandIn);
                        PendingStandIns.RemoveAt(i);
                    }
                    else if (Time.time > s.StandInDeadline)
                    {
                        PendingStandIns.RemoveAt(i);
                        // The game made no body for this death (an Earth Leviathan eating, a Forest Giant, a fall into the
                        // void...), and the cause is not our own: nothing should be left behind either.
                        if (cur == s.StandIn && s.Player != null && s.Player.isPlayerDead
                            && s.Player.causeOfDeath != CauseOfDeath.Suffocation && s.Player.causeOfDeath != CauseOfDeath.Mauling)
                        {
                            Plugin.Log.LogInfo("Player " + s.Player.playerClientId + " was consumed (" + s.Player.causeOfDeath + "): the hanging body is removed, no corpse is left.");
                            DiscardStandIn(s, s.StandIn);
                            if (s.Player.deadBody == s.StandIn) s.Player.deadBody = null;
                            continue;
                        }
                        if (cur != null)
                        {
                            cur.canBeGrabbedBackByPlayers = true;
                            if (cur.attachedTo != null && cur.grabBodyObject == null) { cur.attachedTo = null; cur.attachedLimb = null; cur.matchPositionExactly = false; }
                            SurfaceIfBuried(s, cur);
                        }
                        EnsureCorpseGrabbable(s);
                    }
                }
                catch (Exception e) { PendingStandIns.RemoveAt(i); Plugin.Log.LogWarning("Stand-in clean-up failed: " + e.Message); }
            }
        }

        public static void TickCorpseDump()
        {
            if (corpseDumpAt < 0f || Time.time < corpseDumpAt) return;
            corpseDumpAt = -1f;
            try
            {
                Plugin.Log.LogInfo("=== Corpse dump ===");
                foreach (RagdollGrabbableObject r in UnityEngine.Object.FindObjectsOfType<RagdollGrabbableObject>())
                    Plugin.Log.LogInfo("Grab object '" + r.name + "' pos=" + r.transform.position + " " + DescribeFields(r));
                foreach (DeadBodyInfo d in UnityEngine.Object.FindObjectsOfType<DeadBodyInfo>())
                    Plugin.Log.LogInfo("Dead body '" + d.name + "' pos=" + d.transform.position + " attachedTo=" + (d.attachedTo != null ? d.attachedTo.name : "-") + " " + DescribeFields(d));
            }
            catch (Exception e) { Plugin.Log.LogWarning("Corpse dump failed: " + e.Message); }
        }

        static string DescribeFields(object o)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            foreach (FieldInfo f in o.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                try
                {
                    object v = f.GetValue(o);
                    if (v == null) { sb.Append(f.Name).Append("=null "); continue; }
                    Type ft = f.FieldType;
                    if (ft == typeof(bool) || ft == typeof(int) || ft == typeof(float) || ft == typeof(string) || ft.IsEnum) sb.Append(f.Name).Append('=').Append(v).Append(' ');
                    else if (ft.Name.StartsWith("NetworkVariable"))
                    {
                        PropertyInfo vp = ft.GetProperty("Value");
                        sb.Append(f.Name).Append('=').Append(vp != null ? vp.GetValue(v, null) : "?").Append(' ');
                    }
                    else if (typeof(UnityEngine.Object).IsAssignableFrom(ft)) sb.Append(f.Name).Append("=set ");
                }
                catch (Exception) { }
            }
            return sb.ToString();
        }

        // a trapdoor victim who died BURIED (DeadStayHanging kept them in the burrow until dug out) has its body's
        // collisions switched off (so it could be dragged through the ground). Freed like that it fell out of the world
        // (seen at y -5900). Lift it to the surface at the burial spot and give it its collisions back. Every game.
        private static readonly HashSet<DeadBodyInfo> Surfaced = new HashSet<DeadBodyInfo>();
        internal static void SurfaceIfBuried(CocoonState s, DeadBodyInfo b)
        {
            if (s == null || b == null || !s.Buried || b.bodyParts == null) return;
            Surfaced.RemoveWhere(x => x == null);
            if (!Surfaced.Add(b)) return; // once per body
            CocoonRunner.Run(SurfaceBody(s, b));
        }

        // move the ragdoll FROZEN (kinematic) and only then let it go at zero speed; shifting a live ragdoll made its
        // joints snap and fling it (seen at y +218 / +4150).
        private static IEnumerator SurfaceBody(CocoonState s, DeadBodyInfo b)
        {
            List<Rigidbody> parts = new List<Rigidbody>();
            try
            {
                foreach (Rigidbody rb in b.bodyParts) if (rb != null) parts.Add(rb);
                Rigidbody root = b.GetComponent<Rigidbody>(); if (root != null && !parts.Contains(root)) parts.Add(root);
                foreach (Rigidbody rb in parts) { rb.isKinematic = true; rb.detectCollisions = false; }
                Transform pivot = b.bodyParts.Length > 6 && b.bodyParts[6] != null ? b.bodyParts[6].transform : b.transform;
                Vector3 off = (s.DigSpot + Vector3.up * 0.6f) - pivot.position;
                float low = float.MaxValue;
                foreach (Rigidbody rb in b.bodyParts) if (rb != null) low = Mathf.Min(low, rb.transform.position.y + off.y);
                if (low < s.DigSpot.y + 0.3f) off.y += (s.DigSpot.y + 0.3f) - low;
                Dictionary<Rigidbody, Vector3> to = new Dictionary<Rigidbody, Vector3>();
                foreach (Rigidbody rb in parts) to[rb] = rb.transform.position + off;
                foreach (Rigidbody rb in parts) { rb.transform.position = to[rb]; rb.position = to[rb]; }
                Physics.SyncTransforms();
                Plugin.Log.LogInfo("Player " + s.Player.playerClientId + "'s body was buried: brought up to the surface at " + s.DigSpot.ToString("F1") + ".");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not bring the buried body up: " + e.Message); yield break; }
            yield return new WaitForSeconds(0.3f);
            try
            {
                foreach (Rigidbody rb in parts)
                {
                    if (rb == null) continue;
                    if (b != null && rb == b.attachedLimb && b.attachedTo != null) continue; // still held by something: leave it
                    if (b != null && b.grabBodyObject != null && b.grabBodyObject.isHeld) break; // a player already picked it up
                    rb.isKinematic = false;
                    rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                    rb.maxDepenetrationVelocity = 1f;
                    rb.detectCollisions = true;
                    Collider c = rb.GetComponent<Collider>(); if (c != null) c.enabled = true;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not settle the buried body: " + e.Message); }
        }

        private static void EnsureCorpseGrabbable(CocoonState s)
        {
            string stage = "start";
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return;
                PlayerControllerB p = s.Player;
                StartOfRound sor = StartOfRound.Instance;
                if (p == null || !p.isPlayerDead || sor == null) return;
                if (sor.ragdollGrabbableObjectPrefab == null) { Plugin.Log.LogWarning("Corpse pick-up: the game has no ragdoll grabbable prefab."); return; }
                int id = (int)p.playerClientId;

                stage = "find bodyID";
                FieldInfo bodyIdField = typeof(RagdollGrabbableObject).GetField("bodyID", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (bodyIdField == null) { Plugin.Log.LogWarning("Corpse pick-up: RagdollGrabbableObject.bodyID not found."); return; }

                stage = "look for an existing one";
                foreach (RagdollGrabbableObject r in UnityEngine.Object.FindObjectsOfType<RagdollGrabbableObject>())
                {
                    if (r == null) continue;
                    int existing;
                    if (ReadBodyId(bodyIdField, r, out existing) && existing == id) { Plugin.Dbg("Corpse pick-up: player " + id + " already has a grabbable body."); return; }
                }

                stage = "create";
                // Eaten by an Earth Leviathan: the game leaves no body at all, so none is made here either.
                if (p.deadBody == null) { Plugin.Dbg("Corpse pick-up: player " + id + " left no body (eaten), so none is made."); return; }
                Vector3 pos = p.deadBody != null ? p.deadBody.transform.position : p.transform.position;
                Transform parent = sor.propsContainer != null ? sor.propsContainer : null;
                GameObject go = parent != null
                    ? UnityEngine.Object.Instantiate(sor.ragdollGrabbableObjectPrefab, pos, Quaternion.identity, parent)
                    : UnityEngine.Object.Instantiate(sor.ragdollGrabbableObjectPrefab, pos, Quaternion.identity);

                stage = "find components";
                Unity.Netcode.NetworkObject netObj = go.GetComponentInChildren<Unity.Netcode.NetworkObject>(true);
                RagdollGrabbableObject rg = go.GetComponentInChildren<RagdollGrabbableObject>(true);
                if (netObj == null || rg == null)
                {
                    Plugin.Log.LogWarning("Corpse pick-up: the new object has netObj=" + (netObj != null) + " ragdoll=" + (rg != null));
                    UnityEngine.Object.Destroy(go);
                    return;
                }

                stage = "spawn";
                netObj.Spawn(false);

                stage = "set bodyID";
                if (!WriteBodyId(bodyIdField, rg, id))
                {
                    Plugin.Log.LogWarning("Corpse pick-up: could not set bodyID (field type " + bodyIdField.FieldType.Name + ").");
                    return;
                }
                Plugin.Log.LogInfo("Player " + id + " died in a cocoon: made their body pick-up-able.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Could not make the corpse pick-up-able (at step '" + stage + "'): " + e);
            }
        }

        // ------------------------------------------------------------------
        // The victim's camera: the game's spectator camera, placed in front of the
        // body and looking back at it, so you watch yourself being dragged away.
        // ------------------------------------------------------------------

        private static void StartCamera(CocoonState s)
        {
            StartOfRound sor = StartOfRound.Instance;
            if (sor == null || sor.spectateCamera == null) return;

            Camera cam = sor.spectateCamera;
            s.SavedLocalPos = cam.transform.localPosition;
            s.SavedLocalRot = cam.transform.localRotation;
            sor.SwitchCamera(cam);
            s.Player.ChangeAudioListenerToObject(cam.gameObject);
            s.CameraActive = true;
        }

        private static void StopCamera(CocoonState s, bool backToPlayer)
        {
            if (!s.CameraActive) return;
            s.CameraActive = false;
            HideDarkShell();

            StartOfRound sor = StartOfRound.Instance;
            if (sor == null) return;

            // Put the spectator camera back exactly how we found it.
            if (sor.spectateCamera != null)
            {
                sor.spectateCamera.transform.localPosition = s.SavedLocalPos;
                sor.spectateCamera.transform.localRotation = s.SavedLocalRot;
            }
            if (backToPlayer && s.Player != null && s.Player.gameplayCamera != null)
            {
                sor.SwitchCamera(s.Player.gameplayCamera);
                s.Player.ChangeAudioListenerToObject(s.Player.gameplayCamera.gameObject);
            }
        }

        public static void UpdateCameras()
        {
            if (Active.Count == 0) return;
            foreach (CocoonState s in Active.Values)
            {
                HideNameTag(s);
                if (!IsLocal(s.Player)) DisableColliders(s); // in case the game switched one back on
                for (int ri = 0; ri < s.Renderers.Count; ri++)
                {
                    if (s.Renderers[ri] != null && s.Renderers[ri].enabled) s.Renderers[ri].enabled = false; // and likewise the model
                }
                if (s.CameraActive && IsLocal(s.Player)) HideVisor(s.Player);
                if (!s.CameraActive) continue;
                try
                {
                    UpdateCamera(s);
                }
                catch (Exception e)
                {
                    Plugin.Log.LogError("Camera update failed, switching back: " + e);
                    StopCamera(s, true);
                }
            }
        }

        // The game moves the local player's helmet visor to their head every frame. While our camera
        // is elsewhere that leaves it floating in mid-air, so park it out of sight, exactly as the
        // game does when a player dies. (The game puts it back by itself once we stop doing this.)
        private static void HideVisor(PlayerControllerB p)
        {
            StartOfRound sor = StartOfRound.Instance;
            if (p == null || p.localVisor == null || sor == null || sor.notSpawnedPosition == null) return;
            p.localVisor.position = sor.notSpawnedPosition.position;
        }

        // The hidden player's body is still standing where they were caught, so the game would
        // keep showing their floating name tag when you look at it. Switch it off every frame.
        private static void HideNameTag(CocoonState s)
        {
            PlayerControllerB p = s.Player;
            if (p == null || IsLocal(p)) return;
            if (p.usernameAlpha != null) p.usernameAlpha.alpha = 0f;
            if (p.usernameCanvas != null && p.usernameCanvas.gameObject.activeSelf)
            {
                p.usernameCanvas.gameObject.SetActive(false);
            }
        }

        private static void UpdateCamera(CocoonState s)
        {
            StartOfRound sor = StartOfRound.Instance;
            PlayerControllerB p = s.Player;
            if (sor == null || p == null || sor.spectateCamera == null) return;
            if (p.deadBody == null || p.deadBody.bodyParts == null || p.deadBody.bodyParts.Length <= 6) return;

            Transform cam = sor.spectateCamera.transform;
            Vector3 anchor = p.deadBody.bodyParts[6].transform.position; // the spider carries the body by this part

            // While the spider is carrying the body, sit on the side of the body AWAY from the
            // spider, so we look back at the spider's face. Once hung up, keep the last angle.
            SandSpiderAI spider = s.Spider;
            if (!s.Hung && spider != null && !spider.isEnemyDead && spider.meshContainer != null)
            {
                Vector3 away = anchor - spider.meshContainer.position;
                away.y = 0f;
                if (away.sqrMagnitude > 0.25f) s.CamDir = away.normalized;
            }

            // The victim can look around their own body with the mouse (and zoom with the wheel).
            // Ignored while a menu has the cursor.
            UnityEngine.InputSystem.Mouse mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 d = mouse.delta.ReadValue();
                float sens = Plugin.LookSensitivity.Value;
                s.OrbitYaw += d.x * sens;
                s.OrbitPitch = Mathf.Clamp(s.OrbitPitch - d.y * sens, -50f, 70f);
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) s.ZoomMul = Mathf.Clamp(s.ZoomMul - Mathf.Sign(scroll) * 0.15f, 0.5f, 2.5f);
            }

            // Turn the "behind the body" direction by the victim's own yaw, and raise or lower it by their pitch.
            Vector3 horiz = Quaternion.AngleAxis(s.OrbitYaw, Vector3.up) * s.CamDir;
            float baseDist = Mathf.Sqrt(CamDistance * CamDistance + CamHeight * CamHeight) * s.ZoomMul;
            float elev = Mathf.Clamp(Mathf.Atan2(CamHeight, CamDistance) * Mathf.Rad2Deg + s.OrbitPitch, -40f, 80f) * Mathf.Deg2Rad;
            Vector3 offset = horiz * (baseDist * Mathf.Cos(elev)) + Vector3.up * (baseDist * Mathf.Sin(elev));
            // buried under the ground, the camera stays inside the small dark pocket round the body.
            bool pocket = InPocket(s, anchor);
            if (pocket)
            {
                float maxD = Mathf.Max(0.8f, Plugin.UndergroundViewMeters.Value - 0.5f);
                if (TrapdoorBurrow.ModelInUse) maxD = Mathf.Max(maxD, Plugin.BuriedPortMeters.Value + Mathf.Abs(Plugin.BuriedPortHeight.Value) + 0.1f);
                if (offset.magnitude > maxD) offset = offset.normalized * maxD;
                if (TrapdoorBurrow.ModelInUse)
                {
                    // inside the model's vertical tunnel (~0.8-1 m radius) there is room up, not sideways: stay within
                    // 0.6 m of the middle and at least 1.3 m above the body, looking down at it (td33 put the camera against the cocoon).
                    // a "viewing port". The tunnel's walls only face inward, so from outside the near wall is
                    // invisible: a camera locked 1.6 m out from the tunnel's middle, a little above the upright cocoon's middle,
                    // looks straight into the tunnel (cocoon, spider, far wall) instead of being squashed in beside the cocoon.
                    // The mouse does not move it while buried. (td34/td38 kept it inside the tunnel: cramped.)
                    // look in from in front of the spider's face (its mouth holds the cocoon); from behind, its
                    // abdomen hid the cocoon.
                    Vector3 port = new Vector3(s.CamDir.x, 0f, s.CamDir.z);
                    if (s.Spider != null && !s.Spider.isEnemyDead && s.Spider.meshContainer != null)
                    {
                        // from the side (90 degrees round from its face): the spider is seen side-on holding the cocoon instead of
                        // staring straight into the camera (user, 26 Nov); from behind its abdomen hid the cocoon.
                        Vector3 f = s.Spider.meshContainer.forward; f.y = 0f;
                        if (f.sqrMagnitude > 0.01f) port = Quaternion.Euler(0f, 90f, 0f) * f;
                    }
                    if (port.sqrMagnitude < 0.01f) port = Vector3.forward;
                    offset = port.normalized * Plugin.BuriedPortMeters.Value + Vector3.up * Plugin.BuriedPortHeight.Value; // past the spider's body (at 1.6 m the camera was inside it: black)
                }
            }
            Vector3 desired = anchor + offset;
            if (pocket)
            {
                // and never up through the ground (the burrow is only ~2 m deep; tilting up used to show the surface).
                RaycastHit sg;
                if (Physics.Raycast(new Vector3(desired.x, Mathf.Max(desired.y, anchor.y) + 20f, desired.z), Vector3.down, out sg, 60f,
                        sor.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore) && desired.y > sg.point.y - 0.3f)
                    desired.y = Mathf.Max(anchor.y + 0.2f, sg.point.y - 0.3f);
            }

            // Don't let the camera end up inside a wall.
            RaycastHit hit;
            if (Physics.Raycast(anchor, offset.normalized, out hit, offset.magnitude,
                    sor.collidersAndRoomMask, QueryTriggerInteraction.Ignore))
            {
                desired = hit.point - offset.normalized * 0.25f;
            }

            float t = 1f - Mathf.Exp(-12f * Time.deltaTime); // smooth follow (quick enough to feel like mouse look)
            bool outsidePocket = pocket && (cam.position - anchor).magnitude > PocketRadius() - 0.2f;
            cam.position = s.CamInitialized && !outsidePocket ? Vector3.Lerp(cam.position, desired, t) : desired;

            Vector3 lookDir = anchor - cam.position;
            if (lookDir.sqrMagnitude > 0.0001f)
            {
                Quaternion target = Quaternion.LookRotation(lookDir);
                cam.rotation = s.CamInitialized ? Quaternion.Slerp(cam.rotation, target, t) : target;
            }
            s.CamInitialized = true;
            UnderGroundView(anchor, pocket);
            PocketLight(Vector3.Lerp(anchor, cam.position, TrapdoorBurrow.ModelInUse ? 0.85f : 0.6f), pocket); // by the port, not inside the spider
        }

        // ---- buried victim: under the ground you only see a couple of metres ----
        // The ground is one-sided: seen from below it is invisible, so a camera under it sees the whole map and sky.
        // While the camera is below the surface, a black sphere (faces inward) sits round it at UndergroundViewMeters:
        // the body, the spider and the earth close by show, everything further away is dark. Your own game only.
        private static GameObject darkShell;
        private static Material darkMat;
        private static bool darkLogged, darkFailed;

        // The dark pocket's radius: the view distance, or (td40) far enough to hold the viewing port camera.
        private static float PocketRadius()
        {
            float r = Plugin.UndergroundViewMeters.Value;
            if (TrapdoorBurrow.ModelInUse) r = Mathf.Max(r, Plugin.BuriedPortMeters.Value + Mathf.Abs(Plugin.BuriedPortHeight.Value) + 0.6f);
            return r;
        }

        // The body is buried below the ground surface (cast down from high up at the body's spot).
        private static bool InPocket(CocoonState s, Vector3 anchor)
        {
            float r = Plugin.UndergroundViewMeters.Value;
            if (r <= 0.05f || !s.Buried) return false;
            RaycastHit g;
            if (Physics.Raycast(new Vector3(anchor.x, Mathf.Max(anchor.y, s.DigSpot.y) + 20f, anchor.z), Vector3.down, out g, 60f,
                    StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
                return anchor.y < g.point.y - 0.1f;
            return anchor.y < s.DigSpot.y - 0.1f;
        }

        // the dark sphere sits round the BODY (td21 put it round the camera, which orbits 3.7 m out, so the
        // body itself was outside it and everything was black).
        private static void UnderGroundView(Vector3 anchor, bool pocket)
        {
            float r = Plugin.UndergroundViewMeters.Value;
            if (!pocket) { if (darkShell != null && darkShell.activeSelf) darkShell.SetActive(false); return; }
            if (darkShell == null && (darkFailed || !MakeDarkShell())) return;
            if (!darkShell.activeSelf) darkShell.SetActive(true);
            darkShell.transform.position = anchor;
            darkShell.transform.localScale = Vector3.one * (PocketRadius() * 2f);
            if (!darkLogged) { darkLogged = true; Plugin.Log.LogInfo("Buried camera: under the ground, view limited to " + r.ToString("0.0") + " m."); }
        }

        private static void HideDarkShell() { if (darkShell != null) darkShell.SetActive(false); PocketLight(Vector3.zero, false); }

        // a faint light in the pocket. A copy of the local player's own night-vision light (an HDRP light that is
        // already set up; the game only switches the original on inside the facility), dimmed to UndergroundLightPercent.
        private static Light pocketLight;
        private static Component pocketHd;
        private static float pocketBase = -1f, pocketLastPct = -1f;
        private static bool lightFailed;

        private static void PocketLight(Vector3 at, bool on)
        {
            try
            {
                float pct = Plugin.UndergroundLightPercent.Value;
                if (!on || pct <= 0.01f) { if (pocketLight != null && pocketLight.enabled) pocketLight.enabled = false; return; }
                if (pocketLight == null && (lightFailed || !MakePocketLight())) return;
                pocketLight.transform.position = at;
                if (Mathf.Abs(pct - pocketLastPct) > 0.01f) { SetLightLevel(pct); pocketLastPct = pct; }
                if (!pocketLight.enabled) pocketLight.enabled = true;
            }
            catch (Exception e) { lightFailed = true; Plugin.Log.LogWarning("Buried camera light failed: " + e.Message); }
        }

        private static bool MakePocketLight()
        {
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            Light src = me != null ? me.nightVision : null;
            if (src == null) { lightFailed = true; Plugin.Log.LogInfo("Buried camera: no night-vision light to copy; the pocket stays dark."); return false; }
            GameObject g = UnityEngine.Object.Instantiate(src.gameObject);
            g.name = "HungToDry_PocketLight";
            g.transform.SetParent(null, true);
            foreach (Transform child in g.transform) UnityEngine.Object.Destroy(child.gameObject); // the light only
            pocketLight = g.GetComponent<Light>();
            if (pocketLight == null) { UnityEngine.Object.Destroy(g); lightFailed = true; return false; }
            pocketLight.shadows = LightShadows.None;
            pocketLight.color = new Color(1f, 0.86f, 0.7f); // warm, like light leaking in through the earth
            foreach (Component c in g.GetComponents<Component>()) if (c != null && c.GetType().Name == "HDAdditionalLightData") { pocketHd = c; break; }
            pocketBase = ReadIntensity();
            pocketLastPct = -1f; // a re-made light must be dimmed again
            float r = Mathf.Max(Plugin.UndergroundViewMeters.Value, Plugin.BuriedPortMeters.Value + 1.5f) + 1f; // reaches the far tunnel wall from the port
            pocketLight.range = r;
            if (pocketHd != null)
            {
                CallHd("SetRange", r);
                try
                {
                    var lp = pocketHd.GetType().GetProperty("lightlayersMask");
                    if (lp != null && lp.CanWrite) lp.SetValue(pocketHd, Enum.ToObject(lp.PropertyType, 255)); // light everything
                    var sp = pocketHd.GetType().GetProperty("affectsVolumetric");
                    if (sp != null && sp.CanWrite) sp.SetValue(pocketHd, false); // no glowing fog
                }
                catch (Exception) { }
            }
            pocketLight.enabled = false;
            Plugin.Log.LogInfo("Buried camera: pocket light copied from night vision (base intensity " + pocketBase.ToString("0.##") + (pocketHd != null ? ", HDRP light data found" : ", no HDRP light data") + ").");
            return true;
        }

        private static float ReadIntensity()
        {
            try
            {
                if (pocketHd != null)
                {
                    var ip = pocketHd.GetType().GetProperty("intensity");
                    if (ip != null) return Convert.ToSingle(ip.GetValue(pocketHd));
                }
            }
            catch (Exception) { }
            return pocketLight != null ? pocketLight.intensity : 1f;
        }

        private static void SetLightLevel(float pct)
        {
            float v = Mathf.Max(0f, pocketBase) * pct / 100f;
            if (pocketHd != null)
            {
                try
                {
                    var ip = pocketHd.GetType().GetProperty("intensity");
                    if (ip != null && ip.CanWrite) { ip.SetValue(pocketHd, v); return; }
                }
                catch (Exception) { }
                if (CallHd("SetIntensity", v)) return;
            }
            pocketLight.intensity = v;
        }

        private static bool CallHd(string name, float v)
        {
            try
            {
                var m = pocketHd != null ? pocketHd.GetType().GetMethod(name, new[] { typeof(float) }) : null;
                if (m == null) return false;
                m.Invoke(pocketHd, new object[] { v });
                return true;
            }
            catch (Exception) { return false; }
        }

        private static bool MakeDarkShell()
        {
            try
            {
                GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                g.name = "HungToDry_UndergroundDark";
                Collider c = g.GetComponent<Collider>(); if (c != null) UnityEngine.Object.Destroy(c);
                MeshFilter mf = g.GetComponent<MeshFilter>();
                Mesh m = UnityEngine.Object.Instantiate(mf.sharedMesh);
                int[] t = m.triangles;
                for (int i = 0; i < t.Length; i += 3) { int x = t[i]; t[i] = t[i + 1]; t[i + 1] = x; } // faces point inward
                m.triangles = t;
                Vector3[] n = m.normals; for (int i = 0; i < n.Length; i++) n[i] = -n[i]; m.normals = n;
                m.bounds = new Bounds(Vector3.zero, Vector3.one * 2f);
                mf.sharedMesh = m;
                MeshRenderer r = g.GetComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (darkMat == null)
                {
                    Shader sh = Shader.Find("HDRP/Unlit");
                    if (sh != null)
                    {
                        darkMat = new Material(sh);
                        if (darkMat.HasProperty("_UnlitColor")) darkMat.SetColor("_UnlitColor", Color.black);
                        darkMat.color = Color.black;
                    }
                    else
                    {
                        // No unlit shader in the build: a plain black lit material (no light reaches it from inside).
                        Material any = null;
                        foreach (Material mm in Resources.FindObjectsOfTypeAll<Material>())
                            if (mm != null && mm.shader != null && mm.shader.name == "HDRP/Lit") { any = mm; break; }
                        if (any != null)
                        {
                            darkMat = new Material(any);
                            try { darkMat.SetTexture("_BaseColorMap", null); darkMat.SetTexture("_NormalMap", null); darkMat.SetTexture("_MaskMap", null); darkMat.SetTexture("_EmissiveColorMap", null); darkMat.SetColor("_BaseColor", Color.black); darkMat.SetColor("_EmissiveColor", Color.black); darkMat.SetFloat("_Smoothness", 0f); darkMat.SetFloat("_Metallic", 0f); } catch (Exception) { }
                        }
                    }
                    Plugin.Log.LogInfo("Buried camera: darkness material " + (darkMat != null ? "'" + darkMat.shader.name + "'" : "not found (feature off)"));
                }
                if (darkMat == null) { UnityEngine.Object.Destroy(g); darkFailed = true; return false; }
                r.sharedMaterial = darkMat;
                g.SetActive(false);
                darkShell = g;
                return true;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Buried camera darkness failed: " + e.Message); return false; }
        }
    }

    // Config sync: while you are in someone else's lobby, the host's gameplay settings replace yours (in memory only;
    // your own config file is never touched and your values come back when you leave). Personal settings
    // (keys, testing, camera, display) stay yours.
    internal static class ConfigSync
    {
        internal const string RequestName = "SpiderCocoon.ConfigRequest";
        internal const string DataName = "SpiderCocoon.ConfigData";

        private static readonly Dictionary<ConfigEntryBase, string> Originals = new Dictionary<ConfigEntryBase, string>();
        private static bool requested;

        private static bool IsLocalOnly(ConfigEntryBase e)
        {
            string sec = e.Definition.Section, key = e.Definition.Key;
            if (sec == "Testing" || sec == "Camera") return true;
            if (e.SettingType == typeof(UnityEngine.InputSystem.Key)) return true;
            if (sec == "General" && (key == "EmergencyReleaseKey" || key == "ShowDeathTimer")) return true;
            if (sec == "Venom" && key == "VenomHeartbeat") return true;
            if (sec == "Spider" && key.StartsWith("Waiting")) return true;
            return false;
        }

        // A short fingerprint of the list of synced settings: it differs between builds that have different settings.
        private static string Signature()
        {
            List<string> names = new List<string>();
            foreach (ConfigEntryBase e in Plugin.Cfg.GetConfigEntries())
                if (!IsLocalOnly(e)) names.Add(e.Definition.Section + "/" + e.Definition.Key);
            names.Sort(StringComparer.Ordinal);
            int h = 17;
            foreach (string n in names) foreach (char c in n) h = unchecked(h * 31 + c);
            return names.Count + ":" + h.ToString("x");
        }

        private static string BuildPayload()
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("SIG\t").Append(Signature()).Append('\n');
            foreach (ConfigEntryBase e in Plugin.Cfg.GetConfigEntries())
            {
                if (IsLocalOnly(e)) continue;
                sb.Append(e.Definition.Section).Append('\t').Append(e.Definition.Key).Append('\t').Append(e.GetSerializedValue()).Append('\n');
            }
            return sb.ToString();
        }

        private static void SendTo(ulong clientId)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null) return;
            string payload = BuildPayload();
            int size = Unity.Netcode.FastBufferWriter.GetWriteSize(payload) + 16;
            using (Unity.Netcode.FastBufferWriter writer = new Unity.Netcode.FastBufferWriter(size, Unity.Collections.Allocator.Temp))
            {
                writer.WriteValueSafe(payload);
                nm.CustomMessagingManager.SendNamedMessage(DataName, clientId, writer, Unity.Netcode.NetworkDelivery.ReliableFragmentedSequenced);
            }
            Plugin.Log.LogInfo("Config sync: sent the host's settings to client " + clientId + " (" + payload.Length + " characters).");
        }

        // The host answers a joiner's request with its settings.
        internal static void OnRequest(ulong senderClientId, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return;
                SendTo(senderClientId);
                VersionCheck.Expect(senderClientId);
                AbandonedCocoons.SendAllTo(senderClientId);
                TrapdoorMinimum.SendAllTo(senderClientId); // a player who joins mid-round (late-join mods) learns them too
            }
            catch (Exception e) { Plugin.Log.LogError("Config sync request failed: " + e); }
        }

        // A joiner receives the host's settings and uses them while in this lobby.
        internal static void OnData(ulong senderClientId, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || nm.IsServer) return; // the host never takes anyone else's settings
                string payload;
                reader.ReadValueSafe(out payload);
                Apply(payload);
            }
            catch (Exception e) { Plugin.Log.LogError("Config sync data failed: " + e); }
        }

        private static void Apply(string payload)
        {
            Dictionary<string, ConfigEntryBase> map = new Dictionary<string, ConfigEntryBase>();
            foreach (ConfigEntryBase e in Plugin.Cfg.GetConfigEntries()) map[e.Definition.Section + "/" + e.Definition.Key] = e;

            bool saveWas = Plugin.Cfg.SaveOnConfigSet;
            Plugin.Cfg.SaveOnConfigSet = false; // keep the host's values out of this player's config file
            int changed = 0, unknown = 0;
            string hostSig = null;
            try
            {
                foreach (string line in payload.Split('\n'))
                {
                    if (line.Length == 0) continue;
                    string[] p = line.Split(new char[] { '\t' }, 3);
                    if (p.Length < 2) continue;
                    if (p[0] == "SIG") { hostSig = p[1]; continue; }
                    if (p.Length < 3) continue;
                    ConfigEntryBase e;
                    if (!map.TryGetValue(p[0] + "/" + p[1], out e) || IsLocalOnly(e)) { unknown++; continue; }
                    string cur = e.GetSerializedValue();
                    if (cur == p[2]) continue;
                    if (!Originals.ContainsKey(e)) Originals[e] = cur;
                    e.SetSerializedValue(p[2]);
                    changed++;
                }
            }
            finally { Plugin.Cfg.SaveOnConfigSet = saveWas; }

            Plugin.Log.LogInfo(payload.StartsWith("PART") ? "Config sync: the host changed a setting (" + changed + " updated here)." : "Config sync: using the host's settings (" + changed + " differ from yours" + (unknown > 0 ? ", " + unknown + " unknown to this build and skipped" : "") + ").");
            string mine = Signature();
            if (hostSig != null && hostSig != mine)
            {
                Plugin.Log.LogWarning("Config sync: the host's Hung to Dry build differs from yours (settings list " + hostSig + " versus " + mine + "). Things may not work properly.");
                try
                {
                    if (HUDManager.Instance != null)
                        HUDManager.Instance.DisplayTip("Hung to Dry", "Your mod build is different from the host's. Get the host's version to avoid odd behaviour.", true);
                }
                catch (Exception) { }
            }
        }

        // Puts this player's own values back (on leaving the lobby).
        internal static void Restore()
        {
            if (Originals.Count == 0) return;
            bool saveWas = Plugin.Cfg.SaveOnConfigSet;
            Plugin.Cfg.SaveOnConfigSet = false;
            try
            {
                foreach (KeyValuePair<ConfigEntryBase, string> kv in Originals) kv.Key.SetSerializedValue(kv.Value);
            }
            finally { Plugin.Cfg.SaveOnConfigSet = saveWas; }
            VersionCheck.Forget();
            Plugin.Log.LogInfo("Config sync: left the lobby, your own settings are back (" + Originals.Count + " restored).");
            Originals.Clear();
        }

        private static bool hooked;

        // The host: when a setting changes mid-game (an in-game config editor, say), tell every joiner at once.
        private static void HookChanges()
        {
            if (hooked || Plugin.Cfg == null) return;
            hooked = true;
            Plugin.Cfg.SettingChanged += OnSettingChanged;
        }

        private static void OnSettingChanged(object sender, SettingChangedEventArgs args)
        {
            try
            {
                ConfigEntryBase e = args != null ? args.ChangedSetting : null;
                if (e == null || IsLocalOnly(e)) return;
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (e == null || nm == null || !nm.IsListening || !nm.IsServer || nm.CustomMessagingManager == null) return;
                if (nm.ConnectedClientsIds.Count < 2) return; // nobody else is in the lobby
                string payload = "PART\n" + e.Definition.Section + "\t" + e.Definition.Key + "\t" + e.GetSerializedValue() + "\n";
                int size = Unity.Netcode.FastBufferWriter.GetWriteSize(payload) + 16;
                using (Unity.Netcode.FastBufferWriter writer = new Unity.Netcode.FastBufferWriter(size, Unity.Collections.Allocator.Temp))
                {
                    writer.WriteValueSafe(payload);
                    nm.CustomMessagingManager.SendNamedMessageToAll(DataName, writer, Unity.Netcode.NetworkDelivery.ReliableFragmentedSequenced);
                }
                Plugin.Log.LogInfo("Config sync: pushed the change to " + e.Definition.Key + " to the other players.");
            }
            catch (Exception ex) { Plugin.Log.LogWarning("Config sync: could not push a changed setting: " + ex.Message); }
        }

        // Called every frame.
        internal static void Tick()
        {
            HookChanges();
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            bool client = nm != null && nm.IsListening && nm.IsConnectedClient && !nm.IsServer;
            if (!client)
            {
                requested = false;
                Restore();
                return;
            }
            if (requested || !CocoonNet.Ready || nm.CustomMessagingManager == null) return;
            requested = true;
            try
            {
                using (Unity.Netcode.FastBufferWriter writer = new Unity.Netcode.FastBufferWriter(1, Unity.Collections.Allocator.Temp))
                {
                    writer.WriteByteSafe((byte)1);
                    nm.CustomMessagingManager.SendNamedMessage(RequestName, Unity.Netcode.NetworkManager.ServerClientId, writer);
                }
                VersionCheck.SendToHost();
                Plugin.Log.LogInfo("Config sync: asked the host for its settings.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Config sync request could not be sent: " + e.Message); requested = false; }
        }
    }

    // Tiny custom messages so a rescue reaches every player's game.
    // A client asks the host; the host tells everyone (including itself) to release the victim.
    internal static class CocoonNet
    {
        private const string RequestName = "SpiderCocoon.RequestRelease";
        private const string ReleaseName = "SpiderCocoon.Release";
        private const string StealRequestName = "SpiderCocoon.RequestSteal";
        private const string StealName = "SpiderCocoon.Steal";
        private const string DropRequestName = "SpiderCocoon.RequestDrop";
        private const string DropName = "SpiderCocoon.Drop";
        internal static bool Ready { get { return registeredWith != null; } }

        private static Unity.Netcode.CustomMessagingManager registeredWith;
        private static bool reportedFailure;

        // Called every frame; registers our handlers as soon as the game's networking is up
        // (and again if the game restarts its networking, e.g. a new lobby).
        public static void EnsureRegistered()
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsListening)
            {
                registeredWith = null;
                return;
            }
            Unity.Netcode.CustomMessagingManager mm = nm.CustomMessagingManager;
            if (mm == null || ReferenceEquals(mm, registeredWith)) return;

            try
            {
                mm.RegisterNamedMessageHandler(RequestName, OnRequest);
                mm.RegisterNamedMessageHandler(AbandonedCocoons.SpawnName, AbandonedCocoons.OnSpawn);
                mm.RegisterNamedMessageHandler(AbandonedCocoons.RequestName, AbandonedCocoons.OnRequest);
                mm.RegisterNamedMessageHandler(AbandonedCocoons.OpenName, AbandonedCocoons.OnOpen);
                mm.RegisterNamedMessageHandler(AbandonedCocoons.WarnName, AbandonedCocoons.OnWarn);
                mm.RegisterNamedMessageHandler(AbandonedCocoons.SmallName, AbandonedCocoons.OnSmall);
                mm.RegisterNamedMessageHandler(MaskCorpse.Name, MaskCorpse.OnMessage);
                mm.RegisterNamedMessageHandler(Jumper.Name, Jumper.OnMessage);
                mm.RegisterNamedMessageHandler(Jumper.BiteName, Jumper.OnBite);
                mm.RegisterNamedMessageHandler(Jumper.ModeName, Jumper.OnMode);
                mm.RegisterNamedMessageHandler(Jumper.ClingName, Jumper.OnCling);
                mm.RegisterNamedMessageHandler(VersionCheck.Name, VersionCheck.OnMessage);
                mm.RegisterNamedMessageHandler(ReleaseName, OnRelease);
                mm.RegisterNamedMessageHandler(StealRequestName, OnStealRequest);
                mm.RegisterNamedMessageHandler(StealName, OnSteal);
                mm.RegisterNamedMessageHandler(DropRequestName, OnDropRequest);
                mm.RegisterNamedMessageHandler(DropName, OnDrop);
                mm.RegisterNamedMessageHandler(ConfigSync.RequestName, ConfigSync.OnRequest);
                mm.RegisterNamedMessageHandler(ConfigSync.DataName, ConfigSync.OnData);
                mm.RegisterNamedMessageHandler(OutdoorSync.Name, OutdoorSync.OnMessage);
                mm.RegisterNamedMessageHandler(DepthSync.Name, DepthSync.OnMessage);
                mm.RegisterNamedMessageHandler(SpiderWeb.Name, SpiderWeb.OnMessage);
                mm.RegisterNamedMessageHandler(HangSync.Name, HangSync.OnMessage);
                mm.RegisterNamedMessageHandler(TrapdoorGrip.Name, TrapdoorGrip.OnMessage);
                mm.RegisterNamedMessageHandler(TrapdoorBurrow.PlaceName, TrapdoorBurrow.OnPlace);
                mm.RegisterNamedMessageHandler(MaskTrap.SpringName, MaskTrap.OnSpring);
                mm.RegisterNamedMessageHandler(DormantReqName, OnDormantRequest);
                mm.RegisterNamedMessageHandler(DormantName, OnDormant);
                mm.RegisterNamedMessageHandler(MaskTrap.MimicName, MaskTrap.OnMimic);
                mm.RegisterNamedMessageHandler(TrapdoorMinimum.Name, TrapdoorMinimum.OnMessage);
                mm.RegisterNamedMessageHandler(Cocoon.CollapseName, Cocoon.OnDebugCollapse);
                registeredWith = mm;
                Plugin.Log.LogInfo("Hung to Dry network messages registered.");
            }
            catch (Exception e)
            {
                if (!reportedFailure)
                {
                    reportedFailure = true;
                    Plugin.Log.LogError("Could not register network messages: " + e);
                }
            }
        }

        private const string DormantReqName = "HungToDry.DormantReq";
        private const string DormantName = "HungToDry.Dormant";

        // The victim's own game says "my cocoon stays hanging": the host passes it on to everyone else.
        public static void RequestDormant(int victimId)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null) return;
            if (nm.IsServer) { BroadcastDormant(victimId); return; }
            using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(2, Unity.Collections.Allocator.Temp))
            {
                w.WriteByteSafe((byte)victimId);
                nm.CustomMessagingManager.SendNamedMessage(DormantReqName, Unity.Netcode.NetworkManager.ServerClientId, w);
            }
        }

        private static void BroadcastDormant(int victimId)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(2, Unity.Collections.Allocator.Temp))
            {
                w.WriteByteSafe((byte)victimId);
                nm.CustomMessagingManager.SendNamedMessageToAll(DormantName, w);
            }
            Cocoon.DormantMove(victimId); // the host does not receive its own broadcast
        }

        private static void OnDormantRequest(ulong senderClientId, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return;
                byte id; reader.ReadByteSafe(out id);
                BroadcastDormant(id);
            }
            catch (Exception e) { Plugin.Log.LogError("Dormant request failed: " + e); }
        }

        private static void OnDormant(ulong senderClientId, Unity.Netcode.FastBufferReader reader)
        {
            try { byte id; reader.ReadByteSafe(out id); Cocoon.DormantMove(id); }
            catch (Exception e) { Plugin.Log.LogError("Dormant message failed: " + e); }
        }

        public static void RequestRelease(int victimId, bool byCut = false)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null) return;

            if (nm.IsServer)
            {
                Broadcast(victimId, byCut);
                return;
            }
            using (Unity.Netcode.FastBufferWriter writer = new Unity.Netcode.FastBufferWriter(2, Unity.Collections.Allocator.Temp))
            {
                writer.WriteByteSafe((byte)victimId);
                writer.WriteByteSafe((byte)(byCut ? 1 : 0));
                nm.CustomMessagingManager.SendNamedMessage(RequestName, Unity.Netcode.NetworkManager.ServerClientId, writer);
            }
        }

        // the spider's owner asks the host; the host tells every game (itself included) to apply the drop.
        public static void RequestDrop(int victimId, int attackerId)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null) return;
            if (nm.IsServer) { BroadcastDrop(victimId, attackerId); return; }
            using (Unity.Netcode.FastBufferWriter writer = new Unity.Netcode.FastBufferWriter(2, Unity.Collections.Allocator.Temp))
            {
                writer.WriteByteSafe((byte)victimId);
                writer.WriteByteSafe((byte)attackerId);
                nm.CustomMessagingManager.SendNamedMessage(DropRequestName, Unity.Netcode.NetworkManager.ServerClientId, writer);
            }
        }

        private static void BroadcastDrop(int victimId, int attackerId)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            using (Unity.Netcode.FastBufferWriter writer = new Unity.Netcode.FastBufferWriter(2, Unity.Collections.Allocator.Temp))
            {
                writer.WriteByteSafe((byte)victimId);
                writer.WriteByteSafe((byte)attackerId);
                nm.CustomMessagingManager.SendNamedMessageToAll(DropName, writer);
            }
            Cocoon.ApplyDrop(victimId, attackerId); // the host does not receive its own broadcast
        }

        private static void OnDropRequest(ulong senderClientId, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return;
                byte v, a;
                reader.ReadByteSafe(out v);
                reader.ReadByteSafe(out a);
                BroadcastDrop(v, a);
            }
            catch (Exception e) { Plugin.Log.LogError("Drop request failed: " + e); }
        }

        private static void OnDrop(ulong senderClientId, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                byte v, a;
                reader.ReadByteSafe(out v);
                reader.ReadByteSafe(out a);
                Cocoon.ApplyDrop(v, a);
            }
            catch (Exception e) { Plugin.Log.LogError("Drop message failed: " + e); }
        }

        // A Bracken's owner asks the host; the host tells everyone (including itself) that this Bracken takes this victim.
        public static void RequestSteal(int victimId, ulong brackenNetworkId)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null) return;
            if (nm.IsServer)
            {
                BroadcastSteal(victimId, brackenNetworkId);
                return;
            }
            using (Unity.Netcode.FastBufferWriter writer = new Unity.Netcode.FastBufferWriter(16, Unity.Collections.Allocator.Temp))
            {
                writer.WriteByteSafe((byte)victimId);
                writer.WriteValueSafe(brackenNetworkId);
                nm.CustomMessagingManager.SendNamedMessage(StealRequestName, Unity.Netcode.NetworkManager.ServerClientId, writer);
            }
        }

        private static void BroadcastSteal(int victimId, ulong brackenNetworkId)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            using (Unity.Netcode.FastBufferWriter writer = new Unity.Netcode.FastBufferWriter(16, Unity.Collections.Allocator.Temp))
            {
                writer.WriteByteSafe((byte)victimId);
                writer.WriteValueSafe(brackenNetworkId);
                nm.CustomMessagingManager.SendNamedMessageToAll(StealName, writer);
            }
            BrackenThief.ApplySteal(victimId, brackenNetworkId); // the host does not receive its own broadcast
        }

        private static void OnStealRequest(ulong senderClientId, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return;
                byte id;
                ulong netId;
                reader.ReadByteSafe(out id);
                reader.ReadValueSafe(out netId);
                BroadcastSteal(id, netId);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Steal request failed: " + e);
            }
        }

        private static void OnSteal(ulong senderClientId, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                byte id;
                ulong netId;
                reader.ReadByteSafe(out id);
                reader.ReadValueSafe(out netId);
                BrackenThief.ApplySteal(id, netId);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Steal message failed: " + e);
            }
        }

        private static void Broadcast(int victimId, bool byCut = false)
        {
            if (byCut && MaskTrap.TrySpring(victimId)) return; // a Masked burst out instead: the victim stays wrapped
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            using (Unity.Netcode.FastBufferWriter writer = new Unity.Netcode.FastBufferWriter(1, Unity.Collections.Allocator.Temp))
            {
                writer.WriteByteSafe((byte)victimId);
                nm.CustomMessagingManager.SendNamedMessageToAll(ReleaseName, writer);
            }
            Cocoon.ApplyRelease(victimId); // the host does not receive its own broadcast
        }

        private static void OnRequest(ulong senderClientId, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return;
                byte id;
                reader.ReadByteSafe(out id);
                byte cut = 0;
                if (reader.Position < reader.Length) reader.ReadByteSafe(out cut);
                Broadcast(id, cut != 0);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Rescue request failed: " + e);
            }
        }

        private static void OnRelease(ulong senderClientId, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                byte id;
                reader.ReadByteSafe(out id);
                Cocoon.ApplyRelease(id);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Rescue release failed: " + e);
            }
        }
    }

    // A Bracken that notices a hung victim may walk over, cut them down and carry them off to its lair.
    // Only the Bracken's owner decides; the host then tells every game, which all do the same swap.
    internal static class BrackenThief
    {
        private sealed class Lure
        {
            public int VictimId = -1;
            public float Until;
            public float NextCheck;
            public HashSet<CocoonState> Rolled = new HashSet<CocoonState>(); // per catch, not per player slot
            public bool LoggedRunning;
            public float NextDistanceLog;
            public int LastSkipReason = -1;
            public int AmbushId = -1;
            public Vector3 HidePos;
            public bool Waiting;
            public float AmbushUntil;
            public Vector3 SpiderPos;
            public float SpiderStill;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FlowermanAI, Lure> Lures
            = new System.Runtime.CompilerServices.ConditionalWeakTable<FlowermanAI, Lure>();

        // A victim that is hung up, still on their rope, and not already taken.
        internal static bool Available(CocoonState s, out DeadBodyInfo body)
        {
            body = null;
            if (s == null || !s.Hung || s.Thief != null || s.BugThief != null || s.Player == null || s.Player.isPlayerDead) return false;
            body = s.Player.deadBody;
            return body != null && body.attachedTo != null && body.bodyParts != null && body.bodyParts.Length > 6;
        }

        // A victim a thief already carried off and put down (for example at a loot bug's nest). Only a Bracken may take it from there.
        internal static bool AvailableDropped(CocoonState s, out DeadBodyInfo body)
        {
            body = null;
            if (s == null || !s.Hung || !s.WasStolen || s.BrackenDropped || s.Thief != null || s.BugThief != null || s.Player == null || s.Player.isPlayerDead) return false;
            body = s.Player.deadBody;
            return body != null && body.bodyParts != null && body.bodyParts.Length > 6;
        }

        // What a Bracken is allowed to take: a hung victim, or one a thief has put down.
        internal static bool StealableByBracken(CocoonState s, out DeadBodyInfo body)
        {
            return Available(s, out body) || AvailableDropped(s, out body);
        }

        // Any wrapped-up victim (still being dragged, or hung) that nobody has carried off yet. A Bracken keeps
        // its eye on these, so it does not wander away the moment its prey becomes untargetable.
        internal static bool Interesting(CocoonState s, out DeadBodyInfo body)
        {
            body = null;
            if (s == null || s.Thief != null || s.BugThief != null || s.Player == null || s.Player.isPlayerDead) return false;
            body = s.Player.deadBody;
            return body != null && body.bodyParts != null && body.bodyParts.Length > 6;
        }

        internal static bool PlayerNear(Vector3 pos, PlayerControllerB except)
        {
            StartOfRound sor = StartOfRound.Instance;
            if (sor == null) return false;
            float r = Plugin.BrackenScaredMeters.Value;
            foreach (PlayerControllerB p in sor.allPlayerScripts)
            {
                if (p == null || p == except || !p.isPlayerControlled || p.isPlayerDead || Cocoon.IsCocooned(p)) continue;
                if (Vector3.Distance(p.transform.position, pos) < r) return true;
            }
            return false;
        }

        internal static Vector3 FloorUnder(DeadBodyInfo body)
        {
            Vector3 pos = body.bodyParts[6].transform.position;
            RaycastHit hit;
            if (Physics.Raycast(pos, Vector3.down, out hit, 25f, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore))
                return hit.point;
            return pos;
        }

        // Brackens that are currently going for a cocoon (hiding for it, or walking to it), and which victim.
        internal static readonly Dictionary<FlowermanAI, int> Pursuers = new Dictionary<FlowermanAI, int>();

        // Is a Bracken going for a cocoon within range of this spot (either the Bracken itself, or the cocoon it wants)?
        internal static bool PursuerNear(Vector3 pos, float range, out Vector3 threat)
        {
            threat = Vector3.zero;
            bool found = false;
            float best = range;
            List<FlowermanAI> gone = null;
            foreach (KeyValuePair<FlowermanAI, int> kv in Pursuers)
            {
                FlowermanAI f = kv.Key;
                if (f == null || f.isEnemyDead)
                {
                    if (gone == null) gone = new List<FlowermanAI>();
                    gone.Add(f);
                    continue;
                }
                float d = Vector3.Distance(f.transform.position, pos);
                if (d < best) { best = d; threat = f.transform.position; found = true; }
                CocoonState cs;
                DeadBodyInfo cb;
                if (Cocoon.ActiveStates.TryGetValue(kv.Value, out cs) && Interesting(cs, out cb))
                {
                    Vector3 cp = cb.bodyParts[6].transform.position;
                    float dc = Vector3.Distance(cp, pos);
                    if (dc < best) { best = dc; threat = cp; found = true; }
                }
            }
            if (gone != null)
            {
                foreach (FlowermanAI f in gone) Pursuers.Remove(f);
            }
            return found;
        }

        // Called every frame on every Bracken; only the owner does anything.
        internal static void Tick(FlowermanAI b)
        {
            TickInner(b);
            try
            {
                Lure l;
                if (b != null && b.IsOwner && !b.isEnemyDead && Lures.TryGetValue(b, out l) && (l.AmbushId >= 0 || l.VictimId >= 0))
                    Pursuers[b] = l.AmbushId >= 0 ? l.AmbushId : l.VictimId;
                else if (b != null)
                    Pursuers.Remove(b);
            }
            catch (Exception) { }
        }

        private static void TickInner(FlowermanAI b)
        {
            if (b == null) return;
            if (!b.IsOwner)
            {
                // Ownership moved to another player's game: stop holding this Bracken still.
                Lure lo;
                if (Lures.TryGetValue(b, out lo) && lo.AmbushId >= 0) EndAmbush(b, lo, null, false);
                return;
            }
            if (!Plugin.BrackenSteals.Value) return;
            Dictionary<int, CocoonState> active = Cocoon.ActiveStates;
            if (active.Count == 0)
            {
                Lure none;
                if (Lures.TryGetValue(b, out none))
                {
                    if (none.AmbushId >= 0) EndAmbush(b, none, null, false);
                    none.VictimId = -1;
                }
                return;
            }

            Lure l = Lures.GetOrCreateValue(b);
            if (!l.LoggedRunning)
            {
                l.LoggedRunning = true;
                Plugin.Dbg("Bracken steal logic is watching this Bracken (state " + b.currentBehaviourStateIndex + ").");
            }
            bool chasingSomeone = b.currentBehaviourStateIndex == 2 && b.targetPlayer != null && b.PlayerIsTargetable(b.targetPlayer);
            if (b.isEnemyDead || b.inKillAnimation || b.carryingPlayerBody || chasingSomeone)
            {
                if (l.LastSkipReason != b.currentBehaviourStateIndex && Time.time >= l.NextDistanceLog)
                {
                    l.LastSkipReason = b.currentBehaviourStateIndex;
                    l.NextDistanceLog = Time.time + 5f;
                    Plugin.Dbg("Bracken is busy (state " + b.currentBehaviourStateIndex + ", carrying=" + b.carryingPlayerBody + ", killing=" + b.inKillAnimation + "), not looking for a cocoon.");
                }
                Abandon(b, l, active);
                return;
            }
            l.LastSkipReason = -1;

            // Hiding out of sight until the spider has hung the cocoon and gone invisible.
            if (l.AmbushId >= 0)
            {
                CocoonState sa;
                DeadBodyInfo ba;
                if (!active.TryGetValue(l.AmbushId, out sa) || !Interesting(sa, out ba) || Time.time > l.AmbushUntil || sa.Claim != b)
                {
                    Plugin.Log.LogInfo("Bracken gives up its ambush.");
                    Abandon(b, l, active);
                    return;
                }
                DeadBodyInfo hungA;
                if (StealableByBracken(sa, out hungA) && Time.time - sa.HungAt >= Plugin.BrackenStealDelaySeconds.Value
                    && !PlayerNear(ba.bodyParts[6].transform.position, null))
                {
                    bool gone = SpiderIsGone(sa, l);
                    bool impatient = Time.time - sa.HungAt >= Plugin.BrackenAmbushPatienceSeconds.Value;
                    if (gone || impatient)
                    {
                        int ambushId = l.AmbushId;
                        EndAmbush(b, l, sa, false);
                        l.VictimId = ambushId;
                        l.Until = Time.time + Mathf.Max(5f, Plugin.BrackenGiveUpSeconds.Value);
                        Plugin.Log.LogInfo(gone
                            ? "Bracken leaves its hiding place: the cocoon is hung and the spider is out of sight."
                            : "Bracken leaves its hiding place: it has waited " + (Time.time - sa.HungAt).ToString("F0") + " s since the cocoon was hung and the spider is still about.");
                    }
                }
                return;
            }

            if (l.VictimId >= 0)
            {
                CocoonState s;
                DeadBodyInfo body;
                if (!active.TryGetValue(l.VictimId, out s) || !Interesting(s, out body) || Time.time > l.Until
                    || PlayerNear(body.bodyParts[6].transform.position, null))
                {
                    Plugin.Log.LogInfo("Bracken gives up on the victim.");
                    DropClaim(s, b);
                    l.VictimId = -1;
                    return;
                }
                Vector3 bp = body.bodyParts[6].transform.position;
                Vector3 d = b.transform.position - bp;
                d.y = 0f;
                DeadBodyInfo hungBody;
                if (StealableByBracken(s, out hungBody) && Time.time - s.HungAt >= Plugin.BrackenStealDelaySeconds.Value && d.magnitude <= Plugin.BrackenReachMeters.Value && Mathf.Abs(b.transform.position.y - FloorUnder(body).y) < 2.5f)
                {
                    int id = l.VictimId;
                    l.VictimId = -1;
                    Plugin.Log.LogInfo("Bracken takes player " + id + "'s cocoon.");
                    CocoonNet.RequestSteal(id, b.NetworkObjectId);
                }
                return;
            }

            if (Time.time < l.NextCheck) return;
            l.NextCheck = Time.time + 0.5f;

            int bestId = -1;
            float best = Plugin.BrackenNoticeMeters.Value;
            float nearestAny = float.MaxValue;
            bool anyAvailable = false;
            foreach (KeyValuePair<int, CocoonState> kv in active)
            {
                DeadBodyInfo body;
                if (!Interesting(kv.Value, out body) || l.Rolled.Contains(kv.Value) || !Claimable(kv.Value, b, 2)) continue;
                anyAvailable = true;
                float dist = Vector3.Distance(b.transform.position, body.bodyParts[6].transform.position);
                if (dist < nearestAny) nearestAny = dist;
                if (dist < best) { best = dist; bestId = kv.Key; }
            }
            if (bestId < 0)
            {
                if (anyAvailable && Time.time >= l.NextDistanceLog)
                {
                    l.NextDistanceLog = Time.time + 20f;
                    Plugin.Dbg("Bracken: a hung victim is " + nearestAny.ToString("F1") + " m away, outside its notice range of " + Plugin.BrackenNoticeMeters.Value.ToString("F0") + " m.");
                }
                return;
            }

            l.Rolled.Add(active[bestId]);
            float roll = UnityEngine.Random.Range(0f, 100f);
            if (roll >= Plugin.BrackenStealChancePercent.Value)
            {
                Plugin.Dbg("Bracken noticed a wrapped victim (" + best.ToString("F1") + " m) but passed: rolled " + roll.ToString("F0") + ", needed under " + Plugin.BrackenStealChancePercent.Value.ToString("F0") + ".");
                return;
            }
            CocoonState target = active[bestId];
            DeadBodyInfo chosen;
            if (!Interesting(target, out chosen)) return;
            if (!Claimable(target, b, 2)) return;

            // Hide first, strike later.
            if (Plugin.BrackenAmbush.Value && TryStartAmbush(b, l, chosen))
            {
                SetClaim(target, b, 2);
                l.AmbushId = bestId;
                l.AmbushUntil = Time.time + Mathf.Max(10f, Plugin.BrackenAmbushMaxWaitSeconds.Value);
                l.SpiderPos = target.Spider != null ? target.Spider.transform.position : Vector3.zero;
                l.SpiderStill = Time.time;
                return;
            }

            if (PlayerNear(chosen.bodyParts[6].transform.position, null))
            {
                Plugin.Dbg("Bracken noticed a hung victim but another player is within " + Plugin.BrackenScaredMeters.Value.ToString("F0") + " m of them.");
                return;
            }
            SetClaim(target, b, 2);
            l.VictimId = bestId;
            l.Until = Time.time + Mathf.Max(5f, Plugin.BrackenGiveUpSeconds.Value);
            Plugin.Log.LogInfo("Bracken has noticed a wrapped victim (" + best.ToString("F1") + " m away) and is following them.");
        }

        // Runs after the Bracken's own AI step: point it at the victim.
        static float nextCarryLog;
        static readonly Dictionary<FlowermanAI, Vector3> CarryGoals = new Dictionary<FlowermanAI, Vector3>();
        // While a Bracken carries a stolen cocoon, make sure it really walks away with it.
        static float nextAnimLog;
        // While carrying, the Bracken must look like it is walking. If its animator has been switched off or
        // slowed to a standstill (by the game or another mod), switch it back on. With DebugLogging on, also
        // write what the animator is doing every 2 s so a sliding Bracken can be diagnosed.
        static void KeepWalkAnimation(FlowermanAI b)
        {
            try
            {
                Animator an = b.creatureAnimator;
                if (an == null) return;
                if (!an.enabled) { an.enabled = true; Plugin.Dbg("Bracken animator was off while carrying: switched it back on."); }
                if (an.speed < 0.5f) { Plugin.Dbg("Bracken animator speed was " + an.speed.ToString("0.00") + " while carrying: set to 1."); an.speed = 1f; }
                if (Time.time < nextAnimLog) return;
                nextAnimLog = Time.time + 2f;
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                foreach (AnimatorControllerParameter ap in an.parameters)
                {
                    sb.Append(ap.name).Append('=');
                    if (ap.type == AnimatorControllerParameterType.Bool) sb.Append(an.GetBool(ap.name));
                    else if (ap.type == AnimatorControllerParameterType.Float) sb.Append(an.GetFloat(ap.name).ToString("0.00"));
                    else if (ap.type == AnimatorControllerParameterType.Int) sb.Append(an.GetInteger(ap.name));
                    else sb.Append("trigger");
                    sb.Append(' ');
                }
                AnimatorStateInfo st = an.GetCurrentAnimatorStateInfo(0);
                float vel = b.agent != null ? b.agent.velocity.magnitude : -1f;
                Plugin.Dbg("Bracken animator: " + sb.ToString() + "| layer0 state=" + st.shortNameHash + " t=" + st.normalizedTime.ToString("0.00") +
                    " speed=" + an.speed.ToString("0.00") + " layer1 weight=" + (an.layerCount > 1 ? an.GetLayerWeight(1).ToString("0.00") : "-") +
                    " agent velocity=" + vel.ToString("0.0"));
            }
            catch (Exception) { }
        }

        static void DriveCarry(FlowermanAI b)
        {
            bool mine = false;
            foreach (KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
            {
                if (kv.Value.Thief != b) continue;
                if (b.carryingPlayerBody) mine = true;
                else
                {
                    // the game made the Bracken drop it (it reached its lair, or it was stunned): stop forcing
                    // its movement, and do not let it pick the same cocoon straight up again
                    Plugin.Log.LogInfo("Bracken has put the cocoon down.");
                    kv.Value.BrackenDropped = true;
                    ClearDragPoint(kv.Value, kv.Value.Player != null ? kv.Value.Player.deadBody : null);
                    kv.Value.Thief = null;
                }
            }
            if (!mine) { CarryGoals.Remove(b); return; }

            // Pick the place to carry the cocoon to ONCE: the Bracken's own lair (its favourite spot), or a far
            // corner if it is already standing at its lair. Re-picking on arrival sent it running back and forth.
            Vector3 goal;
            if (!CarryGoals.TryGetValue(b, out goal))
            {
                goal = b.favoriteSpot != null ? b.favoriteSpot.position : b.transform.position;
                if (b.favoriteSpot == null || Vector3.Distance(goal, b.transform.position) < 3f)
                {
                    Transform far = b.ChooseFarthestNodeFromPosition(b.transform.position);
                    if (far != null) { b.favoriteSpot = far; goal = far.position; }
                }
                CarryGoals[b] = goal;
            }

            Vector3 flat = b.transform.position - goal;
            flat.y = 0f;
            if (flat.magnitude < 3f)
            {
                // Arrived: put the cocoon down here and let the Bracken go back to normal.
                Plugin.Log.LogInfo("Bracken puts the cocoon down at its lair.");
                CarryGoals.Remove(b);
                foreach (KeyValuePair<int, CocoonState> kv in new List<KeyValuePair<int, CocoonState>>(Cocoon.ActiveStates))
                {
                    if (kv.Value.Thief != b) continue;
                    kv.Value.BrackenDropped = true;
                    ReleaseCarry(kv.Value, kv.Value.Player != null ? kv.Value.Player.deadBody : null);
                }
                return;
            }
            KeepWalkAnimation(b);
            b.movingTowardsTargetPlayer = false;
            b.moveTowardsDestination = true;
            if (b.agent != null && b.agent.enabled && b.agent.isOnNavMesh)
            {
                b.agent.isStopped = false;
                if (b.agent.speed < 4f) b.agent.speed = 4f;
                b.agent.SetDestination(goal);
                b.destination = goal;
            }
            if (Time.time >= nextCarryLog)
            {
                nextCarryLog = Time.time + 2f;
                Plugin.Dbg("Bracken carry: speed=" + (b.agent != null ? b.agent.speed.ToString("0.0") : "?") +
                    " onMesh=" + (b.agent != null && b.agent.isOnNavMesh) + " enabled=" + (b.agent != null && b.agent.enabled) +
                    " pathPending=" + (b.agent != null && b.agent.pathPending) + " dist=" + Vector3.Distance(goal, b.transform.position).ToString("0.0") +
                    " state=" + b.currentBehaviourStateIndex + " stunned=" + b.stunNormalizedTimer + " inKill=" + b.inKillAnimation);
            }
        }

        internal static void Steer(FlowermanAI b)
        {
            if (b == null || !b.IsOwner) return;
            DriveCarry(b);
            Lure l;
            if (!Lures.TryGetValue(b, out l)) return;

            // Ambush: walk to the hiding place, then stand still and wait.
            if (l.AmbushId >= 0)
            {
                Vector3 toHide = b.transform.position - l.HidePos;
                toHide.y = 0f;
                b.movingTowardsTargetPlayer = false;
                if (!l.Waiting && toHide.magnitude > 1.5f)
                {
                    b.moveTowardsDestination = true;
                    if (b.agent != null && b.agent.enabled && b.agent.isOnNavMesh)
                    {
                        b.agent.isStopped = false;
                        b.SetDestinationToPosition(l.HidePos, true);
                        b.agent.SetDestination(l.HidePos);
                    }
                }
                else
                {
                    if (!l.Waiting)
                    {
                        l.Waiting = true;
                        Plugin.Log.LogInfo("Bracken is in its hiding place, waiting.");
                    }
                    b.moveTowardsDestination = false;
                    if (b.agent != null && b.agent.enabled && b.agent.isOnNavMesh) b.agent.isStopped = true;
                }
                return;
            }

            if (l.VictimId < 0) return;
            CocoonState s;
            DeadBodyInfo body;
            if (!Cocoon.ActiveStates.TryGetValue(l.VictimId, out s) || !Interesting(s, out body)) return;
            Vector3 target = FloorUnder(body);
            b.movingTowardsTargetPlayer = false;
            if (!b.SetDestinationToPosition(target, true))
            {
                Plugin.Log.LogWarning("Bracken cannot reach the hung victim.");
                DropClaim(s, b);
                l.VictimId = -1;
                return;
            }
            if (b.agent != null && b.agent.enabled && b.agent.isOnNavMesh) b.agent.SetDestination(target);
        }

        // Runs on EVERY game: the Bracken takes the victim's body.
        internal static void ApplySteal(int victimId, ulong brackenNetworkId)
        {
            try
            {
                CocoonState s;
                if (!Cocoon.ActiveStates.TryGetValue(victimId, out s)) return;
                DeadBodyInfo body;
                bool hung = Available(s, out body);
                if (!hung && !AvailableDropped(s, out body)) return;

                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                Unity.Netcode.NetworkObject no;
                if (nm == null || nm.SpawnManager == null || !nm.SpawnManager.SpawnedObjects.TryGetValue(brackenNetworkId, out no)) return;
                FlowermanAI b = no.GetComponent<FlowermanAI>();
                if (b == null)
                {
                    if (!hung) return; // loot bugs only take a cocoon that is hung up, never one lying on the floor
                    LootBugThief.Apply(victimId, s, body, no.GetComponent<HoarderBugAI>());
                    return;
                }
                if (b.isEnemyDead || b.carryingPlayerBody || b.rightHandGrip == null) return;

                Transform hangPoint = body.attachedTo;
                // The spider's hold left another body part frozen in place (kinematic). Free it and let the
                // game set the body up again for the new holder, or the body stays where it hung.
                for (int bp = 0; bp < body.bodyParts.Length; bp++)
                {
                    if (body.bodyParts[bp] == null) continue;
                    body.bodyParts[bp].isKinematic = false;
                    body.bodyParts[bp].freezeRotation = false;
                }
                HarmonyLib.AccessTools.Field(typeof(DeadBodyInfo), "wasMatchingPosition")?.SetValue(body, false);
                Transform grip = b.rightHandGrip;
                bool dragging = false;
                string style = Plugin.BrackenCarryStyle.Value ?? "Shoulder";
                if (!string.Equals(style.Trim(), "Hand", StringComparison.OrdinalIgnoreCase))
                {
                    // Hold the cocoon on an empty point riding on the Bracken, instead of in its hand.
                    GameObject dp = new GameObject("CocoonCarryPoint");
                    dp.transform.SetParent(b.transform, false);
                    float sc = Mathf.Max(0.01f, Mathf.Abs(b.transform.lossyScale.y));
                    if (string.Equals(style.Trim(), "Drag", StringComparison.OrdinalIgnoreCase))
                    {
                        dp.transform.localPosition = new Vector3(0f, Plugin.BrackenDragHeight.Value / sc, -Plugin.BrackenDragDistance.Value / sc);
                    }
                    else
                    {
                        dp.transform.localPosition = new Vector3(Plugin.BrackenCarrySide.Value / sc, Plugin.BrackenCarryHeight.Value / sc, -Plugin.BrackenCarryBack.Value / sc);
                        dp.transform.localRotation = Quaternion.Euler(Plugin.BrackenCarryPitch.Value, Plugin.BrackenCarryYaw.Value, Plugin.BrackenCarryRoll.Value);
                    }
                    s.BrackenDragPoint = dp.transform;
                    grip = dp.transform;
                    dragging = true;
                    Plugin.Dbg("Bracken carries the cocoon in '" + style.Trim() + "' style.");
                }
                body.attachedTo = grip;
                body.attachedLimb = body.bodyParts[0];
                body.matchPositionExactly = true;
                b.bodyBeingCarried = body;
                b.carryingPlayerBody = true;
                if (!dragging && b.creatureAnimator != null) b.creatureAnimator.SetBool("carryingBody", true);
                s.Thief = b;
                s.WasStolen = true;
                s.ExtraSeconds += Plugin.BrackenStealExtraSeconds.Value;
                if (hangPoint != null) Cocoon.DestroyRope(hangPoint);

                if (b.IsOwner)
                {
                    if (b.favoriteSpot == null) b.favoriteSpot = b.ChooseClosestNodeToPosition(b.transform.position, true);
                    b.SwitchToBehaviourState(1);
                }
                Plugin.Log.LogInfo("A Bracken carries player " + victimId + "'s cocoon away.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Bracken steal failed: " + e);
            }
        }

        // ---- Pecking order: one thief at a time has first call on a cocoon. A Bracken (rank 2) outranks a loot bug (rank 1). ----
        internal static bool Claimable(CocoonState s, EnemyAI who, int rank)
        {
            if (s == null) return false;
            if (s.Claim == null || s.Claim == who || s.Claim.isEnemyDead) return true;
            return rank > s.ClaimRank;
        }

        internal static void SetClaim(CocoonState s, EnemyAI who, int rank)
        {
            if (s == null) return;
            s.Claim = who;
            s.ClaimRank = rank;
        }

        internal static void DropClaim(CocoonState s, EnemyAI who)
        {
            if (s == null) return;
            if (s.Claim == who) { s.Claim = null; s.ClaimRank = 0; }
        }

        // Leaves the Bracken free to move again after an ambush.
        private static void EndAmbush(FlowermanAI b, Lure l, CocoonState s, bool dropClaim)
        {
            if (dropClaim) DropClaim(s, b);
            l.AmbushId = -1;
            l.Waiting = false;
            try
            {
                if (b != null)
                {
                    b.moveTowardsDestination = true;
                    if (b.agent != null && b.agent.enabled && b.agent.isOnNavMesh) b.agent.isStopped = false;
                }
            }
            catch (Exception) { }
        }

        // Stop everything this Bracken was set on (ambush and/or following a victim) and let go of its claims.
        private static void Abandon(FlowermanAI b, Lure l, Dictionary<int, CocoonState> active)
        {
            CocoonState sx;
            if (l.AmbushId >= 0)
            {
                active.TryGetValue(l.AmbushId, out sx);
                EndAmbush(b, l, sx, true);
            }
            if (l.VictimId >= 0)
            {
                if (active.TryGetValue(l.VictimId, out sx)) DropClaim(sx, b);
                l.VictimId = -1;
            }
        }

        // The spider has finished hanging its prey and is out of sight (faded out), or, if it does not fade, has stood still a while.
        private static bool SpiderIsGone(CocoonState s, Lure l)
        {
            if (s.WasStolen) return true; // the spider is long gone from this cocoon
            SandSpiderAI sp = s.Spider;
            if (sp == null || sp.isEnemyDead) return true;
            int hidden = SpiderFadePatch.HiddenState(sp);
            if (hidden == 1) return true;
            if (hidden == 0) return false;
            Vector3 pos = sp.transform.position;
            if ((pos - l.SpiderPos).sqrMagnitude > 0.04f)
            {
                l.SpiderPos = pos;
                l.SpiderStill = Time.time;
            }
            return Time.time - l.SpiderStill >= 3f;
        }

        // 0 = nobody can see this spot, 1 = it could see the cocoon from here, 2 = a living player could see it.
        private static int HiddenReason(Vector3 pos, Vector3 bodyPos)
        {
            StartOfRound sor = StartOfRound.Instance;
            if (sor == null) return 1;
            int mask = sor.collidersAndRoomMask;
            Vector3 head = pos + Vector3.up * 1.7f;
            if (!Physics.Linecast(head, bodyPos, mask, QueryTriggerInteraction.Ignore)) return 1;
            foreach (PlayerControllerB pl in sor.allPlayerScripts)
            {
                if (pl == null || !pl.isPlayerControlled || pl.isPlayerDead || Cocoon.IsCocooned(pl) || pl.gameplayCamera == null) continue;
                if (!Physics.Linecast(pl.gameplayCamera.transform.position, head, mask, QueryTriggerInteraction.Ignore)) return 2;
            }
            return 0;
        }

        // Pick somewhere out of sight, 8 to 16 m (by default) from the cocoon, that the Bracken can walk to.
        // If there is nowhere, look again over a wider ring before giving up.
        private static bool TryStartAmbush(FlowermanAI b, Lure l, DeadBodyInfo body)
        {
            try
            {
                if (b.allAINodes == null || b.allAINodes.Length == 0) return false;
                Vector3 bodyPos = body.bodyParts[6].transform.position;
                float min0 = Mathf.Max(3f, Plugin.BrackenAmbushMinMeters.Value);
                float max0 = Mathf.Max(min0 + 2f, Plugin.BrackenAmbushMaxMeters.Value);
                Vector3 here = b.transform.position;

                float dHere = Vector3.Distance(here, bodyPos);
                if (dHere >= min0 && dHere <= max0 && HiddenReason(here, bodyPos) == 0)
                {
                    l.HidePos = here;
                    l.Waiting = false;
                    Plugin.Dbg("Bracken is already out of sight " + dHere.ToString("F1") + " m from the victim and waits there.");
                    return true;
                }

                for (int pass = 0; pass < 2; pass++)
                {
                    float min = pass == 0 ? min0 : Mathf.Max(3f, min0 * 0.6f);
                    float max = pass == 0 ? max0 : max0 * 1.6f;
                    int inRange = 0, seesCocoon = 0, seenByPlayer = 0;
                    List<KeyValuePair<float, Vector3>> found = new List<KeyValuePair<float, Vector3>>();
                    foreach (GameObject node in b.allAINodes)
                    {
                        if (node == null) continue;
                        Vector3 p = node.transform.position;
                        float d = Vector3.Distance(p, bodyPos);
                        if (d < min || d > max) continue;
                        inRange++;
                        int why = HiddenReason(p, bodyPos);
                        if (why == 1) { seesCocoon++; continue; }
                        if (why == 2) { seenByPlayer++; continue; }
                        found.Add(new KeyValuePair<float, Vector3>((p - here).sqrMagnitude, p));
                    }
                    found.Sort((x, y) => x.Key.CompareTo(y.Key));
                    for (int i = 0; i < found.Count && i < 6; i++)
                    {
                        if (b.SetDestinationToPosition(found[i].Value, true))
                        {
                            l.HidePos = found[i].Value;
                            l.Waiting = false;
                            Plugin.Dbg("Bracken will hide out of sight (" + found.Count + " hiding spots between " + min.ToString("F0") + " and " + max.ToString("F0") + " m) and wait for the spider to finish.");
                            return true;
                        }
                    }
                    Plugin.Dbg("Bracken hiding search " + min.ToString("F0") + "-" + max.ToString("F0") + " m: " + inRange + " nodes in range, "
                        + seesCocoon + " can see the cocoon, " + seenByPlayer + " can be seen by a player, " + found.Count + " usable but none reachable.");
                }
                Plugin.Log.LogInfo("Bracken found no hiding spot near the victim, going straight for it.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Bracken ambush setup failed: " + e.Message);
            }
            return false;
        }

        // Takes the cocoon off the empty point it was dragged on (and removes that point).
        private static void ClearDragPoint(CocoonState s, DeadBodyInfo body)
        {
            if (s == null) return;
            Transform point = s.BrackenDragPoint;
            s.BrackenDragPoint = null;
            if (point == null) return;
            try
            {
                if (body != null && body.attachedTo == point)
                {
                    body.matchPositionExactly = false;
                    body.attachedTo = null;
                }
                else if (body == null)
                {
                    // The victim's body is no longer known (they died): find whatever is still glued to the point.
                    foreach (DeadBodyInfo d in UnityEngine.Object.FindObjectsOfType<DeadBodyInfo>())
                    {
                        if (d != null && d.attachedTo == point)
                        {
                            d.matchPositionExactly = false;
                            d.attachedTo = null;
                        }
                    }
                }
            }
            catch (Exception) { }
            UnityEngine.Object.Destroy(point.gameObject);
        }

        private sealed class ArmBones
        {
            internal Transform Upper, Lower, Hand;
            internal bool Right;
            internal bool Looked;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FlowermanAI, ArmBones> ArmTable
            = new System.Runtime.CompilerServices.ConditionalWeakTable<FlowermanAI, ArmBones>();

        private static Transform FindChild(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && t.name == name) return t;
            }
            return null;
        }

        // Runs after the game's animation each frame: swings the arm on the carrying side up and over
        // the cocoon with a simple two-bone solve (visual only, nothing is networked).
        internal static void ArmPose()
        {
            if (!Plugin.BrackenArmOver.Value) return;
            foreach (KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
            {
                CocoonState st = kv.Value;
                FlowermanAI b = st != null ? st.Thief : null;
                if (b == null || st.BrackenDragPoint == null || !b.carryingPlayerBody) continue;
                if (Plugin.BrackenCarryStyle.Value == null
                    || !string.Equals(Plugin.BrackenCarryStyle.Value.Trim(), "Shoulder", StringComparison.OrdinalIgnoreCase)) continue;
                ArmBones ab = ArmTable.GetOrCreateValue(b);
                if (!ab.Looked)
                {
                    ab.Looked = true;
                    ab.Right = Plugin.BrackenCarrySide.Value >= 0f;
                    string sfx = ab.Right ? ".R" : ".L";
                    ab.Upper = FindChild(b.transform, "Arm1" + sfx);
                    ab.Lower = FindChild(b.transform, "Arm2" + sfx);
                    ab.Hand = FindChild(b.transform, "Hand1" + sfx);
                    if (ab.Upper == null || ab.Lower == null || ab.Hand == null)
                        Plugin.Log.LogWarning("Bracken arm bones not found; the arm pose is skipped.");
                }
                if (ab.Upper == null || ab.Lower == null || ab.Hand == null) continue;

                Transform root = st.BrackenDragPoint.parent != null ? st.BrackenDragPoint.parent : b.transform;
                float sc = Mathf.Max(0.01f, Mathf.Abs(b.transform.lossyScale.y));
                float sign = ab.Right ? 1f : -1f;
                Vector3 local = st.BrackenDragPoint.localPosition
                    + new Vector3(-sign * Plugin.BrackenArmIn.Value / sc, Plugin.BrackenArmUp.Value / sc, Plugin.BrackenArmForward.Value / sc);
                Vector3 target = root.TransformPoint(local);

                Vector3 S = ab.Upper.position;
                float l1 = Vector3.Distance(S, ab.Lower.position);
                float l2 = Vector3.Distance(ab.Lower.position, ab.Hand.position);
                Vector3 toT = target - S;
                float d = toT.magnitude;
                if (d < 0.01f || l1 < 0.001f || l2 < 0.001f) continue;
                d = Mathf.Min(d, (l1 + l2) * 0.995f);
                Vector3 dir = toT.normalized;
                Vector3 pole = b.transform.right * sign + b.transform.up * 0.6f;
                pole -= dir * Vector3.Dot(pole, dir);
                if (pole.sqrMagnitude < 0.0001f) pole = b.transform.up;
                pole.Normalize();
                float a = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
                float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - a * a));
                Vector3 elbow = S + dir * a + pole * h;

                Vector3 cur = (ab.Lower.position - S).normalized;
                ab.Upper.rotation = Quaternion.FromToRotation(cur, (elbow - S).normalized) * ab.Upper.rotation;
                Vector3 cur2 = (ab.Hand.position - ab.Lower.position).normalized;
                Vector3 want2 = (S + dir * d - ab.Lower.position).normalized;
                ab.Lower.rotation = Quaternion.FromToRotation(cur2, want2) * ab.Lower.rotation;
            }
        }

        // Walk upright while dragging a cocoon, instead of the game's arms-out carrying pose.
        internal static void PoseFix(FlowermanAI b)
        {
            if (b == null || !b.carryingPlayerBody || !Plugin.BrackenDragNormalPose.Value) return;
            if (b.animationContainer == null || b.creatureAnimator == null) return;
            bool dragging = false;
            foreach (KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
            {
                if (kv.Value.Thief == b && kv.Value.BrackenDragPoint != null) { dragging = true; break; }
            }
            if (!dragging) return;
            Vector3 e = b.animationContainer.localEulerAngles;
            e.z = 0f;
            b.animationContainer.localEulerAngles = e;
            b.creatureAnimator.SetLayerWeight(1, 0f);
        }

        // The victim was freed (or the body is being removed): make sure no Bracken still holds it.
        internal static void ReleaseCarry(CocoonState s, DeadBodyInfo body)
        {
            if (s != null && s.BugThief != null)
            {
                LootBugThief.Release(s, body);
                return;
            }
            FlowermanAI b = s != null ? s.Thief : null;
            ClearDragPoint(s, body);
            if (s != null) s.Thief = null;
            if (b == null) return;
            try
            {
                if (b.bodyBeingCarried == body || (body == null && b.bodyBeingCarried != null && b.bodyBeingCarried.attachedTo == null))
                {
                    b.carryingPlayerBody = false;
                    b.bodyBeingCarried = null;
                    if (b.creatureAnimator != null) b.creatureAnimator.SetBool("carryingBody", false);
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Could not make the Bracken let go: " + e.Message);
            }
        }
    }

    [HarmonyPatch(typeof(FlowermanAI), nameof(FlowermanAI.Update))]
    internal static class BrackenStealUpdatePatch
    {
        private static void Postfix(FlowermanAI __instance)
        {
            try { BrackenThief.Tick(__instance); }
            catch (Exception e) { Plugin.Log.LogWarning("Bracken steal check failed: " + e.Message); }
            try { BrackenThief.PoseFix(__instance); }
            catch (Exception) { }
        }
    }

    // When a Bracken's anger runs out the game sends it into "evade" (retreat). Send it straight back to
    // stalking (state 0) instead, so it sticks around. Only the owner decides, like the game's own switch.
    [HarmonyPatch(typeof(FlowermanAI), nameof(FlowermanAI.Update))]
    internal static class BrackenStayPatch
    {
        private sealed class Track { public int Last = -1; }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<FlowermanAI, Track> Tracks
            = new System.Runtime.CompilerServices.ConditionalWeakTable<FlowermanAI, Track>();

        private static void Postfix(FlowermanAI __instance)
        {
            try
            {
                FlowermanAI b = __instance;
                if (b == null) return;
                Track t = Tracks.GetOrCreateValue(b);
                int now = b.currentBehaviourStateIndex;
                if (Plugin.BrackenStaysAfterChase.Value && b.IsOwner && !b.isEnemyDead
                    && t.Last == 2 && now == 1 && !b.carryingPlayerBody && !b.inKillAnimation)
                {
                    b.SwitchToBehaviourState(0);
                    b.evadeStealthTimer = 0f;
                    now = b.currentBehaviourStateIndex;
                    Plugin.Log.LogInfo("Bracken lost its target but stays around, stalking again.");
                }
                t.Last = now;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Bracken stay check failed: " + e.Message);
            }
        }
    }

    [HarmonyPatch(typeof(FlowermanAI), nameof(FlowermanAI.DoAIInterval))]
    internal static class BrackenStealAiPatch
    {
        private static void Postfix(FlowermanAI __instance)
        {
            try { BrackenThief.Steer(__instance); }
            catch (Exception e) { Plugin.Log.LogWarning("Bracken steering failed: " + e.Message); }
        }
    }

    // ---- Loot bugs: the same idea as the Bracken, but they carry the cocoon to their nest. ----
    internal static class LootBugThief
    {
        private sealed class Lure
        {
            public int VictimId = -1;
            public float Until;
            public float NextCheck;
            public HashSet<CocoonState> Rolled = new HashSet<CocoonState>();
            public bool Logged;
            public bool Yielding;
            public float NextYield;
            public Vector3 YieldGoal;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<HoarderBugAI, Lure> Lures
            = new System.Runtime.CompilerServices.ConditionalWeakTable<HoarderBugAI, Lure>();

        private static float nextLog;

        private static bool Carrying(HoarderBugAI h, out CocoonState state)
        {
            state = null;
            foreach (KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
                if (kv.Value.BugThief == h) { state = kv.Value; return true; }
            return false;
        }

        internal static void Tick(HoarderBugAI h)
        {
            if (!Plugin.LootBugSteals.Value || h == null || !h.IsOwner) return;
            Dictionary<int, CocoonState> active = Cocoon.ActiveStates;
            if (active.Count == 0) { Lure none; if (Lures.TryGetValue(h, out none)) none.VictimId = -1; return; }

            Lure l = Lures.GetOrCreateValue(h);
            if (!l.Logged)
            {
                l.Logged = true;
                Plugin.Dbg("Loot bug steal logic is watching this loot bug (state " + h.currentBehaviourStateIndex + ").");
            }
            CocoonState carried;
            if (h.isEnemyDead || h.currentBehaviourStateIndex == 2 || h.heldItem != null || Carrying(h, out carried))
            {
                CocoonState dropped;
                if (l.VictimId >= 0 && active.TryGetValue(l.VictimId, out dropped)) BrackenThief.DropClaim(dropped, h);
                l.VictimId = -1;
                return;
            }

            if (l.VictimId >= 0)
            {
                CocoonState s;
                DeadBodyInfo body;
                if (!active.TryGetValue(l.VictimId, out s) || !BrackenThief.Interesting(s, out body) || s.WasStolen || Time.time > l.Until
                    || BrackenThief.PlayerNear(body.bodyParts[6].transform.position, null) || s.Claim != h)
                {
                    Plugin.Log.LogInfo("Loot bug gives up on the victim.");
                    BrackenThief.DropClaim(s, h);
                    l.VictimId = -1;
                    return;
                }
                Vector3 d = h.transform.position - body.bodyParts[6].transform.position;
                d.y = 0f;
                DeadBodyInfo hung;
                if (BrackenThief.Available(s, out hung) && Time.time - s.HungAt >= Plugin.BrackenStealDelaySeconds.Value
                    && d.magnitude <= Plugin.BrackenReachMeters.Value
                    && Mathf.Abs(h.transform.position.y - BrackenThief.FloorUnder(body).y) < 2.5f)
                {
                    int id = l.VictimId;
                    l.VictimId = -1;
                    Plugin.Log.LogInfo("Loot bug takes player " + id + "'s cocoon.");
                    CocoonNet.RequestSteal(id, h.NetworkObjectId);
                }
                return;
            }

            if (Time.time < l.NextCheck) return;
            l.NextCheck = Time.time + 0.5f;

            int bestId = -1;
            float best = Plugin.BrackenNoticeMeters.Value;
            foreach (KeyValuePair<int, CocoonState> kv in active)
            {
                DeadBodyInfo body;
                if (!BrackenThief.Interesting(kv.Value, out body) || kv.Value.WasStolen || l.Rolled.Contains(kv.Value) || !BrackenThief.Claimable(kv.Value, h, 1)) continue;
                float dist = Vector3.Distance(h.transform.position, body.bodyParts[6].transform.position);
                if (dist < best) { best = dist; bestId = kv.Key; }
            }
            if (bestId < 0) return;

            l.Rolled.Add(active[bestId]);
            float roll = UnityEngine.Random.Range(0f, 100f);
            if (roll >= Plugin.BrackenStealChancePercent.Value)
            {
                Plugin.Dbg("Loot bug noticed a wrapped victim (" + best.ToString("F1") + " m) but passed: rolled " + roll.ToString("F0") + ".");
                return;
            }
            DeadBodyInfo chosen;
            if (!BrackenThief.Interesting(active[bestId], out chosen)) return;
            if (BrackenThief.PlayerNear(chosen.bodyParts[6].transform.position, null)) return;
            if (!BrackenThief.Claimable(active[bestId], h, 1)) return;
            BrackenThief.SetClaim(active[bestId], h, 1);
            l.VictimId = bestId;
            l.Until = Time.time + Mathf.Max(5f, Plugin.BrackenGiveUpSeconds.Value);
            Plugin.Log.LogInfo("Loot bug has noticed a wrapped victim (" + best.ToString("F1") + " m away) and is following them.");
        }

        // After the bug's own AI step: head for the victim, or carry the victim to the nest.
        internal static void Steer(HoarderBugAI h)
        {
            if (h == null || !h.IsOwner || h.isEnemyDead) return;

            CocoonState carried;
            if (Carrying(h, out carried))
            {
                DeadBodyInfo body = carried.Player != null ? carried.Player.deadBody : null;
                if (h.currentBehaviourStateIndex == 2 || body == null || body.attachedTo != carried.BugCarryPoint)
                {
                    Plugin.Log.LogInfo("Loot bug lets go of the cocoon.");
                    Release(carried, body);
                    return;
                }
                if (h.nestPosition == Vector3.zero)
                {
                    Transform far = h.ChooseFarthestNodeFromPosition(h.transform.position);
                    if (far != null) h.nestPosition = far.position;
                }
                Vector3 flat = h.transform.position - h.nestPosition;
                flat.y = 0f;
                if (flat.magnitude < 2f || Time.time - carried.BugCarryStart > 45f)
                {
                    Plugin.Log.LogInfo("Loot bug drops the cocoon at its nest.");
                    Release(carried, body);
                    return;
                }
                h.movingTowardsTargetPlayer = false;
                if (h.agent != null && h.agent.enabled && h.agent.isOnNavMesh)
                {
                    h.agent.isStopped = false;
                    if (h.agent.speed < 5f) h.agent.speed = 5f;
                    h.agent.SetDestination(h.nestPosition);
                    h.destination = h.nestPosition;
                }
                if (Time.time >= nextLog)
                {
                    nextLog = Time.time + 2f;
                    Plugin.Dbg("Loot bug carry: dist to nest " + flat.magnitude.ToString("0.0") + " speed=" + h.agent.speed.ToString("0.0") + " state=" + h.currentBehaviourStateIndex);
                }
                return;
            }

            // Back off while a Bracken is going for a cocoon nearby, so the swarm does not block its path.
            if (Plugin.LootBugYield.Value && h.currentBehaviourStateIndex != 2 && h.heldItem == null)
            {
                Lure ly = Lures.GetOrCreateValue(h);
                Vector3 threat;
                if (BrackenThief.PursuerNear(h.transform.position, Plugin.LootBugYieldMeters.Value, out threat))
                {
                    if (!ly.Yielding || Time.time >= ly.NextYield)
                    {
                        ly.NextYield = Time.time + 1.5f;
                        Vector3 away = h.transform.position - threat;
                        away.y = 0f;
                        if (away.sqrMagnitude < 0.01f) away = new Vector3(UnityEngine.Random.Range(-1f, 1f), 0f, UnityEngine.Random.Range(-1f, 1f));
                        away = away.normalized * (Plugin.LootBugYieldMeters.Value + 5f);
                        Vector3 goal = h.transform.position + away;
                        UnityEngine.AI.NavMeshHit yhit;
                        if (UnityEngine.AI.NavMesh.SamplePosition(goal, out yhit, 8f, UnityEngine.AI.NavMesh.AllAreas)) goal = yhit.position;
                        ly.YieldGoal = goal;
                        if (!ly.Yielding)
                        {
                            ly.Yielding = true;
                            Plugin.Dbg("Loot bug backs off: a Bracken is going for a cocoon nearby.");
                        }
                    }
                    CocoonState claimed;
                    if (ly.VictimId >= 0 && Cocoon.ActiveStates.TryGetValue(ly.VictimId, out claimed)) BrackenThief.DropClaim(claimed, h);
                    ly.VictimId = -1;
                    h.movingTowardsTargetPlayer = false;
                    if (h.agent != null && h.agent.enabled && h.agent.isOnNavMesh)
                    {
                        h.agent.isStopped = false;
                        h.agent.SetDestination(ly.YieldGoal);
                        h.destination = ly.YieldGoal;
                    }
                    return;
                }
                ly.Yielding = false;
            }

            Lure l;
            if (!Lures.TryGetValue(h, out l) || l.VictimId < 0) return;
            CocoonState s;
            DeadBodyInfo vb;
            if (!Cocoon.ActiveStates.TryGetValue(l.VictimId, out s) || !BrackenThief.Interesting(s, out vb)) return;
            Vector3 target = BrackenThief.FloorUnder(vb);
            // The spider may still be dragging the body (nothing walkable there yet): keep trying until it
            // is hung, and let the give-up timer decide, not a single failed path check.
            if (!h.SetDestinationToPosition(target, true)) return;
            if (h.agent != null && h.agent.enabled && h.agent.isOnNavMesh) h.agent.SetDestination(target);
        }

        // Runs on every game.
        internal static void Apply(int victimId, CocoonState s, DeadBodyInfo body, HoarderBugAI h)
        {
            if (h == null || h.isEnemyDead || h.grabTarget == null || h.heldItem != null || !Plugin.LootBugSteals.Value) return;
            Transform hangPoint = body.attachedTo;
            for (int bp = 0; bp < body.bodyParts.Length; bp++)
            {
                if (body.bodyParts[bp] == null) continue;
                body.bodyParts[bp].isKinematic = false;
                body.bodyParts[bp].freezeRotation = false;
            }
            body.wasMatchingPosition = false;
            // Hold the cocoon up above the bug (an empty point riding on its back), not down at its mouth.
            GameObject point = new GameObject("CocoonCarryPoint");
            point.transform.SetParent(h.transform, false);
            // The bug's model may be scaled down: convert the height from real metres into its local units.
            float yScale = Mathf.Max(0.01f, Mathf.Abs(h.transform.lossyScale.y));
            point.transform.localPosition = new Vector3(0f, Plugin.LootBugCarryHeight.Value / yScale, 0f);
            Plugin.Dbg("Loot bug carry point: scale " + yScale.ToString("0.00") + ", " + Plugin.LootBugCarryHeight.Value.ToString("0.0") + " m above the bug.");
            s.BugCarryPoint = point.transform;
            body.attachedTo = point.transform;
            body.attachedLimb = body.bodyParts[0];
            body.matchPositionExactly = true;
            s.BugThief = h;
            s.WasStolen = true;
            s.BugCarryStart = Time.time;
            s.ExtraSeconds += Plugin.BrackenStealExtraSeconds.Value;
            if (hangPoint != null) Cocoon.DestroyRope(hangPoint);
            if (h.IsOwner)
            {
                if (h.nestPosition == Vector3.zero)
                {
                    Transform far = h.ChooseFarthestNodeFromPosition(h.transform.position);
                    if (far != null) h.nestPosition = far.position;
                }
                h.SwitchToBehaviourState(1);
            }
            Plugin.Log.LogInfo("A loot bug carries player " + victimId + "'s cocoon away.");
        }

        internal static void Release(CocoonState s, DeadBodyInfo body)
        {
            HoarderBugAI h = s != null ? s.BugThief : null;
            Transform point = s != null ? s.BugCarryPoint : null;
            if (s != null) { s.BugThief = null; s.BugCarryPoint = null; }
            if (h == null || body == null)
            {
                if (point != null)
                {
                    try
                    {
                        // The victim's body is no longer known (they died): free whatever is still glued to the point.
                        foreach (DeadBodyInfo d in UnityEngine.Object.FindObjectsOfType<DeadBodyInfo>())
                        {
                            if (d != null && d.attachedTo == point) { d.matchPositionExactly = false; d.attachedTo = null; }
                        }
                    }
                    catch (Exception) { }
                    UnityEngine.Object.Destroy(point.gameObject);
                }
                return;
            }
            try
            {
                if (body.attachedTo == point)
                {
                    body.matchPositionExactly = false;
                    body.attachedTo = null;
                }
                if (point != null) UnityEngine.Object.Destroy(point.gameObject);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Could not make the loot bug let go: " + e.Message);
            }
        }
    }

    [HarmonyPatch(typeof(HoarderBugAI), nameof(HoarderBugAI.Update))]
    internal static class LootBugUpdatePatch
    {
        private static void Postfix(HoarderBugAI __instance)
        {
            try { LootBugThief.Tick(__instance); }
            catch (Exception e) { Plugin.Log.LogWarning("Loot bug steal check failed: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(HoarderBugAI), nameof(HoarderBugAI.DoAIInterval))]
    internal static class LootBugAiPatch
    {
        private static void Postfix(HoarderBugAI __instance)
        {
            try { LootBugThief.Steer(__instance); }
            catch (Exception e) { Plugin.Log.LogWarning("Loot bug steering failed: " + e.Message); }
        }
    }

    // The bug only raises its arms for a real item; do it for a carried cocoon too, and rear it up on
    // its back legs so it looks like it is holding the cocoon over its head.
    [HarmonyPatch(typeof(HoarderBugAI), "LateUpdate")]
    internal static class LootBugArmsPatch
    {
        private static readonly HashSet<HoarderBugAI> Tilted = new HashSet<HoarderBugAI>();

        private static void Postfix(HoarderBugAI __instance)
        {
            try
            {
                HoarderBugAI h = __instance;
                if (h == null || h.creatureAnimator == null || h.animationContainer == null) return;
                bool carrying = false;
                foreach (KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
                    if (kv.Value.BugThief == h) { carrying = true; break; }

                if (carrying)
                {
                    h.creatureAnimator.SetLayerWeight(1, 1f);
                    Tilted.Add(h);
                    Quaternion want = Quaternion.Euler(-Plugin.LootBugRearUpDegrees.Value, 0f, 0f);
                    h.animationContainer.localRotation = Quaternion.Slerp(h.animationContainer.localRotation, want, 6f * Time.deltaTime);
                }
                else if (Tilted.Contains(h))
                {
                    h.animationContainer.localRotation = Quaternion.Slerp(h.animationContainer.localRotation, Quaternion.identity, 6f * Time.deltaTime);
                    if (Quaternion.Angle(h.animationContainer.localRotation, Quaternion.identity) < 1f)
                    {
                        h.animationContainer.localRotation = Quaternion.identity;
                        Tilted.Remove(h);
                    }
                }
            }
            catch (Exception) { }
        }
    }

    // The game shows a player's floating name badge whenever you look at their body. A wrapped-up
    // player's real (invisible) body is still standing where they were caught, so stop the badge
    // being shown at the source instead of trying to hide it afterwards.
    // No fade-to-black when a Bracken's neck snap kills the local player.
    [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.KillPlayer))]
    internal static class NoBlackoutPatch
    {
        static void Postfix(PlayerControllerB __instance, CauseOfDeath causeOfDeath)
        {
            try
            {
                if (!Plugin.NoBlackoutOnBrackenKill.Value || causeOfDeath != CauseOfDeath.Strangulation) return;
                if (GameNetworkManager.Instance == null || __instance != GameNetworkManager.Instance.localPlayerController) return;
                if (HUDManager.Instance != null && HUDManager.Instance.gameOverAnimator != null)
                    HUDManager.Instance.gameOverAnimator.ResetTrigger("gameOver");
            }
            catch (Exception e) { Plugin.Log.LogWarning("No-blackout patch: " + e.Message); }
        }
    }

    // A wrapped player's real body is still standing where they were caught. A Nutcracker's shotgun blast hits whoever is in its cone
    // (the game checks the position only), and its kick kills whoever it reaches. Neither may touch a wrapped player.
    [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.DamagePlayer))]
    internal static class WrappedNoShotPatch
    {
        private static bool Prefix(PlayerControllerB __instance, CauseOfDeath causeOfDeath)
        {
            try
            {
                if (causeOfDeath == CauseOfDeath.Gunshots && Cocoon.IsCocooned(__instance))
                {
                    Plugin.Verbose("A shotgun blast hit a wrapped player's hidden body: ignored.");
                    return false;
                }
            }
            catch (Exception) { }
            return true;
        }
    }

    [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.KillPlayer))]
    internal static class WrappedNoKickPatch
    {
        private static bool Prefix(PlayerControllerB __instance, CauseOfDeath causeOfDeath)
        {
            try
            {
                if (causeOfDeath == CauseOfDeath.Kicking && Cocoon.IsCocooned(__instance))
                {
                    Plugin.Verbose("A Nutcracker kick hit a wrapped player's hidden body: ignored.");
                    return false;
                }
            }
            catch (Exception) { }
            return true;
        }
    }

    // A wrapped player's hidden body must not sink (and die) if it happens to stand in quicksand.
    [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.CheckConditionsForSinkingInQuicksand))]
    internal static class WrappedNoQuicksandPatch
    {
        private static void Postfix(PlayerControllerB __instance, ref bool __result)
        {
            try
            {
                if (__result && Cocoon.IsCocooned(__instance))
                {
                    __result = false;
                    Plugin.Verbose("Quicksand ignored for a wrapped player's hidden body.");
                }
            }
            catch (Exception) { }
        }
    }

    [HarmonyPatch(typeof(PlayerControllerB), nameof(PlayerControllerB.ShowNameBillboard))]
    internal static class NameBadgePatch
    {
        private static bool Prefix(PlayerControllerB __instance)
        {
            return !Cocoon.IsCocooned(__instance);
        }
    }

    internal static class WebIgnorePatch
    {
        // Make a player let go of every spider web they are stuck in (they were caught in one just before
        // being wrapped). Webs only ever hold the local player, so this runs on the victim's own game.
        internal static void LeaveAllWebs(PlayerControllerB victim)
        {
            try
            {
                System.Reflection.MethodInfo leave = AccessTools.Method(typeof(SandSpiderWebTrap), "PlayerLeaveWeb");
                System.Reflection.FieldInfo hindering = AccessTools.Field(typeof(SandSpiderWebTrap), "hinderingLocalPlayer");
                foreach (SandSpiderWebTrap web in UnityEngine.Object.FindObjectsOfType<SandSpiderWebTrap>())
                {
                    if (web == null) continue;
                    if (leave != null && hindering != null && (bool)hindering.GetValue(web)) leave.Invoke(web, new object[] { victim });
                    else if (web.currentTrappedPlayer == victim) web.currentTrappedPlayer = null;
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Could not free the victim from webs: " + e.Message);
            }
        }

        // True while the game itself is slowing the local player on purpose: standing in quicksand or water
        // (QuicksandTrigger.sinkingLocalPlayer) or held by Cadaver Bloom (CadaverGrowthAI.hinderingLocalPlayer).
        static System.Reflection.FieldInfo cadaverHinderF;
        static Type cadaverT;
        static bool cadaverLooked;
        internal static bool SlowedByGame(PlayerControllerB p)
        {
            try
            {
                if (p == null || p != GameNetworkManager.Instance.localPlayerController) return false;
                if (p.isSinking) return true;
                foreach (QuicksandTrigger q in UnityEngine.Object.FindObjectsOfType<QuicksandTrigger>())
                    if (q != null && q.sinkingLocalPlayer) return true;
                if (!cadaverLooked)
                {
                    cadaverLooked = true;
                    cadaverT = AccessTools.TypeByName("CadaverGrowthAI");
                    if (cadaverT != null) cadaverHinderF = AccessTools.Field(cadaverT, "hinderingLocalPlayer");
                }
                if (cadaverT != null && cadaverHinderF != null)
                    foreach (UnityEngine.Object c in UnityEngine.Object.FindObjectsOfType(cadaverT))
                        if (c != null && (bool)cadaverHinderF.GetValue(c)) return true;
            }
            catch (Exception) { }
            return false;
        }

        // Lets go of any web that thinks it is holding the player although they are no longer in it, and then,
        // if nothing at all is holding them, puts their walking speed back to normal.
        internal static void FixStuckHindrance(PlayerControllerB p)
        {
            try
            {
                System.Reflection.MethodInfo leave = AccessTools.Method(typeof(SandSpiderWebTrap), "PlayerLeaveWeb");
                System.Reflection.FieldInfo hindering = AccessTools.Field(typeof(SandSpiderWebTrap), "hinderingLocalPlayer");
                if (leave == null || hindering == null) return;
                bool stillHeld = false;
                foreach (SandSpiderWebTrap web in UnityEngine.Object.FindObjectsOfType<SandSpiderWebTrap>())
                {
                    if (web == null || !(bool)hindering.GetValue(web)) continue;
                    Collider area = web.GetComponent<Collider>();
                    bool inside = area != null && p.thisController != null && area.bounds.Intersects(p.thisController.bounds);
                    if (inside) { stillHeld = true; continue; }
                    leave.Invoke(web, new object[] { p });
                    Plugin.Log.LogInfo("Freed the player from a web that was still slowing them after they had left it.");
                }
                if (!stillHeld && !SlowedByGame(p) && (p.isMovementHindered != 0 || Mathf.Abs(p.hinderedMultiplier - 1f) > 0.01f))
                {
                    Plugin.Log.LogInfo("Walking speed was stuck slow (hindered=" + p.isMovementHindered + ", x" + p.hinderedMultiplier.ToString("0.00") + "); put back to normal.");
                    p.isMovementHindered = 0;
                    p.hinderedMultiplier = 1f;
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Could not check for a stuck slow-down: " + e.Message);
            }
        }

        // Returns false (skip the game's code) when the thing touching the web is a wrapped-up player's
        // hidden body, so it cannot trip, slow down or alert the spider.
        private static bool Prefix(Collider other)
        {
            try
            {
                if (other == null) return true;
                PlayerControllerB p = other.GetComponentInParent<PlayerControllerB>();
                if (p != null && Cocoon.IsCocooned(p)) return false;
            }
            catch (Exception) { }
            return true;
        }
    }

    // The spider is also told about a tripped web over the network; ignore that for wrapped players too.
    [HarmonyPatch(typeof(SandSpiderAI), "PlayerTripWebClientRpc")]
    internal static class WebTripRpcPatch
    {
        private static bool Prefix(int playerNum)
        {
            try
            {
                StartOfRound sor = StartOfRound.Instance;
                if (sor != null && playerNum >= 0 && playerNum < sor.allPlayerScripts.Length && Cocoon.IsCocooned(sor.allPlayerScripts[playerNum])) return false;
            }
            catch (Exception) { }
            return true;
        }
    }

    // Spiders must not treat a wrapped-up player as a normal target. Otherwise, once the body is
    // hung, the spider can decide to chase the frozen player's real (invisible) body and stand
    // next to it, unable to hit it. (Patched by hand in Awake; the arguments are read by position
    // so the patch does not depend on the game's parameter names.)
    internal static class SpiderTargetPatch
    {
        internal static void Postfix(EnemyAI __instance, object[] __args, ref bool __result)
        {
            try
            {
                if (__result && __args != null && __args.Length > 0)
                {
                    PlayerControllerB player = __args[0] as PlayerControllerB;
                    // A wrapped-up player's real (invisible) body is still standing where they were caught.
                    // No monster may target it or collide with it (a Bracken would otherwise strangle it).
                    if (Cocoon.IsCocooned(player)) __result = false;
                    // Freed players are invisible to every monster's AI during their immunity (spider, Bracken,
                    // loot bug...). Otherwise a monster waiting next to the cocoon gets them the moment they drop.
                    else if (Cocoon.IsImmune(player)) __result = false;
                }
            }
            catch (Exception)
            {
                // Never let this filter break the game's own targeting.
            }
        }
    }

    // DIAGNOSTIC: says why a touch from the spider did (not) turn into a bite, at most once a second per spider.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.OnCollideWithPlayer))]
    internal static class SpiderTouchDiag
    {
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, object[]> Last
            = new System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, object[]>();

        [HarmonyPriority(Priority.First)]
        private static void Prefix(SandSpiderAI __instance, Collider other, float ___timeSinceHittingPlayer, bool ___onWall, bool ___spoolingPlayerBody, DeadBodyInfo ___currentlyHeldBody)
        {
            try
            {
                if (!Plugin.DebugLogging.Value || !Plugin.VerboseLogs.Value || __instance == null) return;
                object[] box = Last.GetValue(__instance, k => new object[] { 0f });
                if (Time.time < (float)box[0]) return;
                box[0] = Time.time + 1f;
                PlayerControllerB p = __instance.MeetsStandardPlayerCollisionConditions(other, ___spoolingPlayerBody);
                List<string> why = new List<string>();
                if (__instance.isEnemyDead) why.Add("spider dead");
                if (___onWall) why.Add("spider is on a wall");
                if (___currentlyHeldBody != null) why.Add("spider is holding a body");
                if (SpiderBiteMemory.OnCooldown(__instance)) why.Add("bite cooldown");
                if (Trapdoor.Applies(__instance) && Cocoon.SpiderHasVictim(__instance)) why.Add("trapdoor spider already has a victim");
                if (Trapdoor.NoBite(__instance)) why.Add("trapdoor spider in its burrow, or the spider is gripping someone (the grip decides, no bite)");
                if (p == null) why.Add("game's own collision check says this is not a valid player (stunned/just hit/special animation/untargetable)");
                else
                {
                    if (Cocoon.IsCocooned(p)) why.Add("player is cocooned");
                    if (Cocoon.IsVenomed(p)) why.Add("player is venomed");
                    if (Cocoon.IsImmune(p)) why.Add("player is immune");
                }
                if (___timeSinceHittingPlayer <= 1f) why.Add("hit " + ___timeSinceHittingPlayer.ToString("0.0") + " s ago (needs > 1)");
                Plugin.Verbose("Spider touch [" + __instance.GetInstanceID() + "]: " + (why.Count == 0 ? "bite should go through." : "NO bite because: " + string.Join("; ", why.ToArray())));
            }
            catch (Exception) { }
        }
    }

    // STAGE 1: replaces the spider's attack so it no longer damages anyone.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.OnCollideWithPlayer))]
    internal static class SpiderAttackPatch
    {
        private static bool Prefix(
            SandSpiderAI __instance,
            Collider other,
            ref float ___timeSinceHittingPlayer,
            bool ___onWall,
            bool ___spoolingPlayerBody,
            DeadBodyInfo ___currentlyHeldBody)
        {
            if (__instance.isEnemyDead || ___onWall) return false;
            if (Jumper.Is(__instance)) return false; // a jumping spider hurts only with its leap
            if (Spiderling.Is(__instance)) { Spiderling.Bite(__instance, other, ref ___timeSinceHittingPlayer, ___spoolingPlayerBody); return false; }

            // A trapdoor spider never bites from its burrow or while it holds someone: it catches by the grip only.
            if (Trapdoor.NoBite(__instance)) return false;

            // Busy carrying or wrapping someone: a second catch would leave the first victim orphaned.
            if (___currentlyHeldBody != null) return false;

            // Just bit someone: this spider leaves everybody else alone for a while.
            if (SpiderBiteMemory.OnCooldown(__instance)) return false;

            // A trapdoor spider deals with one victim at a time: it is busy until they are freed or released.
            if (Trapdoor.Applies(__instance) && Cocoon.SpiderHasVictim(__instance)) return false;

            PlayerControllerB player = __instance.MeetsStandardPlayerCollisionConditions(other, ___spoolingPlayerBody);

            // Ignore players who are already wrapped up (or just released).
            if (player != null && !Cocoon.IsCocooned(player) && !Cocoon.IsVenomed(player) && !Cocoon.IsImmune(player) && ___timeSinceHittingPlayer > 1f)
            {
                ___timeSinceHittingPlayer = 0f;
                Plugin.Log.LogInfo("Spider hit intercepted: no damage, cocooning player.");

                // Keeps the attack animation + sound, and tells every player's game about the hit.
                __instance.HitPlayerServerRpc((int)GameNetworkManager.Instance.localPlayerController.playerClientId);
            }
            return false;
        }
    }

    // Remembers when each spider last bit someone (every player's game records it from the same network message).
    internal static class SpiderBiteMemory
    {
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, System.Runtime.CompilerServices.StrongBox<float>> Last
            = new System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, System.Runtime.CompilerServices.StrongBox<float>>();

        internal static void Record(SandSpiderAI spider)
        {
            if (spider == null) return;
            System.Runtime.CompilerServices.StrongBox<float> box;
            if (Last.TryGetValue(spider, out box)) box.Value = Time.time;
            else Last.Add(spider, new System.Runtime.CompilerServices.StrongBox<float>(Time.time));
        }

        internal static bool OnCooldown(SandSpiderAI spider)
        {
            float cd = Plugin.BiteCooldownSeconds.Value;
            if (cd <= 0f || spider == null) return false;
            System.Runtime.CompilerServices.StrongBox<float> box;
            return Last.TryGetValue(spider, out box) && Time.time - box.Value < cd;
        }
    }

    // STAGE 2: the game already tells every player's game "the spider hit player X"
    // through this method. We piggyback on it, so no custom networking is needed.
    // Hitting a monster ends a freed player's immunity. Two entry points cover every game: the hitter's own
    // game (local hit) and everybody else's (the network message).
    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.HitEnemyOnLocalClient))]
    internal static class ImmunityLocalHitPatch
    {
        private static void Postfix(PlayerControllerB playerWhoHit)
        {
            Cocoon.EndImmunityOnAttack(playerWhoHit);
        }
    }

    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.HitEnemyClientRpc))]
    internal static class ImmunityRemoteHitPatch
    {
        private static void Postfix(int playerWhoHit)
        {
            try
            {
                PlayerControllerB[] players = StartOfRound.Instance.allPlayerScripts;
                if (playerWhoHit >= 0 && playerWhoHit < players.Length) Cocoon.EndImmunityOnAttack(players[playerWhoHit]);
            }
            catch (Exception) { }
        }
    }

    // while it is bitten an armed player, the spider's own thinking is replaced by "keep away and hide".
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.DoAIInterval))]
    internal static class SpiderAvoidWeaponPatch
    {
        private static readonly System.Reflection.FieldInfo HeldBody = AccessTools.Field(typeof(SandSpiderAI), "currentlyHeldBody");
        private static float nextPlan;
        private static float nextDbg;
        private static Vector3 lastDest;
        private static bool logged;
        private static Vector3 hidePos;
        private static bool hasHide;
        private static Vector3 fallbackDest;
        private static float episodeStart, stuckSince;
        internal static readonly System.Reflection.MethodInfo CalcMeshPath = AccessTools.Method(typeof(SandSpiderAI), "CalculateSpiderPathToPosition");
        private static bool hasBad;
        private static Vector3 badSpot;

        // What the per-frame patch below must keep the spider doing between two of the game's AI intervals.
        // (The game's own Update runs every frame and keeps writing "walk to the player" and the normal speed.)
        internal static SandSpiderAI AvoidSpider;
        internal static float AvoidUntil;
        internal static Vector3 AvoidDest;
        internal static float AvoidSpeed;

        // True if nothing in the level lets this player's eyes see a spider standing at pos.
        private static bool LineBlocked(Vector3 from, Vector3 to, PlayerControllerB pl, int mask)
        {
            Vector3 dir = to - from; float dist = dir.magnitude;
            if (dist < 0.05f) return false;
            RaycastHit[] hits = Physics.RaycastAll(from, dir / dist, dist, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform t = hits[i].collider.transform;
                if (pl != null && t.IsChildOf(pl.transform)) continue;   // the player's own body does not hide anything
                if (t.GetComponentInParent<EnemyAI>() != null) continue; // nor does any monster
                return true;
            }
            return false;
        }

        // True only if the player's eyes cannot see the spider's feet, middle OR top at pos.
        private static bool HiddenFrom(PlayerControllerB pl, Vector3 pos)
        {
            StartOfRound sor = StartOfRound.Instance;
            if (sor == null || pl == null || pl.gameplayCamera == null) return false;
            Vector3 eye = pl.gameplayCamera.transform.position;
            return LineBlocked(eye, pos + Vector3.up * 0.4f, pl, sor.collidersAndRoomMask)
                && LineBlocked(eye, pos + Vector3.up * 1.0f, pl, sor.collidersAndRoomMask)
                && LineBlocked(eye, pos + Vector3.up * 1.8f, pl, sor.collidersAndRoomMask);
        }

        // Like the Bracken's ambush: of the AI nodes between minD and maxD from the player, keep the ones the player
        // cannot see, and take the nearest to the spider that it can actually walk to.
        private static bool PickHidingSpot(SandSpiderAI spider, PlayerControllerB v, Vector3 here, float minD, float maxD, out Vector3 spot)
        {
            spot = here;
            if (spider.allAINodes == null || spider.allAINodes.Length == 0) return false;
            Vector3 pp = v.transform.position;
            for (int pass = 0; pass < 2; pass++)
            {
                float lo = pass == 0 ? minD : minD * 0.6f, hi = pass == 0 ? maxD : maxD * 1.6f;
                int inRange = 0;
                List<KeyValuePair<float, Vector3>> found = new List<KeyValuePair<float, Vector3>>();
                foreach (GameObject node in spider.allAINodes)
                {
                    if (node == null) continue;
                    Vector3 p = node.transform.position;
                    float dp = Vector3.Distance(p, pp);
                    if (dp < lo || dp > hi) continue;
                    inRange++;
                    if (hasBad && Vector3.Distance(p, badSpot) < 3f) continue;
                    if (!HiddenFrom(v, p)) continue;
                    found.Add(new KeyValuePair<float, Vector3>((p - here).sqrMagnitude, p));
                }
                found.Sort((x, y) => x.Key.CompareTo(y.Key));
                for (int i = 0; i < found.Count && i < 6; i++)
                {
                    if (spider.SetDestinationToPosition(found[i].Value, true))
                    {
                        spot = found[i].Value;
                        Plugin.Verbose("Spider hiding spot: " + Vector3.Distance(spot, pp).ToString("0.0") + " m from the player, " + Vector3.Distance(spot, here).ToString("0.0") + " m away (" + found.Count + " hidden of " + inRange + " nodes between " + lo.ToString("0") + " and " + hi.ToString("0") + " m).");
                        return true;
                    }
                }
                Plugin.Dbg("Spider found no reachable hiding spot (" + found.Count + " hidden of " + inRange + " nodes between " + lo.ToString("0") + " and " + hi.ToString("0") + " m).");
            }
            return false;
        }

        private static bool Prefix(SandSpiderAI __instance)
        {
            try
            {
                if (!Plugin.VenomAvoidsWeapons.Value || __instance.isEnemyDead || !__instance.IsOwner) return true;
                string why;
                PlayerControllerB v = Cocoon.ArmedVictimOf(__instance, out why);
                if (v == null)
                {
                    if (Plugin.DebugLogging.Value && Plugin.VerboseLogs.Value && why != "no bitten player recorded for this spider" && Time.time >= nextDbg) { nextDbg = Time.time + 1f; Plugin.Dbg("Spider not avoiding: " + why); }
                    logged = false; hasHide = false;
                    return true;
                }
                // Really busy carrying a body: leave it to the game. (State 1 alone is not enough: it also means "heading home".)
                if (__instance.currentBehaviourStateIndex == 1 && HeldBody != null && HeldBody.GetValue(__instance) != null)
                {
                    if (Plugin.DebugLogging.Value && Plugin.VerboseLogs.Value && Time.time >= nextDbg) { nextDbg = Time.time + 1f; Plugin.Dbg("Spider not avoiding: it is carrying a body."); }
                    return true;
                }

                if (!logged)
                {
                    logged = true; Plugin.Verbose("The spider backs off from an armed, bitten player.");
                    // A fresh bite: forget everything from the last one (a stale destination meant the spider was never told to move).
                    lastDest = new Vector3(9999f, 9999f, 9999f); hasHide = false; hasBad = false; nextPlan = 0f;
                    episodeStart = Time.time; stuckSince = 0f;
                }
                __instance.movingTowardsTargetPlayer = false;
                float d = Vector3.Distance(__instance.transform.position, v.transform.position);
                float minD = Mathf.Max(8f, Plugin.VenomAvoidMeters.Value);   // never hide closer than this
                float maxD = Mathf.Max(minD + 6f, Plugin.VenomAvoidMeters.Value * 3f);
                Vector3 here = __instance.transform.position;
                bool seen = !HiddenFrom(v, here);

                // Not getting anywhere (blocked, or no path)? Give up on that hiding spot and pick another.
                if (hasHide && Time.time - episodeStart > 1.2f && __instance.agent.velocity.magnitude < 0.3f && Vector3.Distance(here, hidePos) > 1.5f)
                {
                    if (stuckSince <= 0f) stuckSince = Time.time;
                    else if (Time.time - stuckSince > 1.5f)
                    {
                        Plugin.Dbg("Spider is stuck on the way to its hiding spot: choosing another.");
                        badSpot = hidePos; hasBad = true; hasHide = false; nextPlan = 0f; stuckSince = 0f; lastDest = new Vector3(9999f, 9999f, 9999f);
                    }
                }
                else stuckSince = 0f;

                if (!seen && d >= minD)
                {
                    // Out of sight and far enough: wait for the venom to take them.
                    hasHide = false;
                    __instance.agent.speed = 0f;
                    __instance.spiderSpeed = 0f;
                    __instance.SetDestinationToPosition(here);
                    AvoidDest = here; AvoidSpeed = 0f;
                }
                else
                {
                    bool arrived = hasHide && Vector3.Distance(here, hidePos) < 1.5f;
                    bool spotStillGood = hasHide && HiddenFrom(v, hidePos) && Vector3.Distance(hidePos, v.transform.position) >= minD;
                    if ((!hasHide || !spotStillGood || arrived) && Time.time >= nextPlan)
                    {
                        nextPlan = Time.time + 1f;
                        hasHide = PickHidingSpot(__instance, v, here, minD, maxD, out hidePos);
                        if (!hasHide)
                        {
                            // Nowhere to hide: at least run, away from them.
                            Transform n = __instance.ChooseFarthestNodeFromPosition(v.transform.position, false, 0, false, 50, 35);
                            if (n != null) { __instance.SetDestinationToPosition(n.position); fallbackDest = n.position; }
                            else fallbackDest = here;
                        }
                    }
                    AvoidDest = hasHide ? hidePos : fallbackDest;
                    AvoidSpeed = 5.5f;
                    __instance.destination = AvoidDest;
                    __instance.agent.speed = 5.5f;
                    __instance.spiderSpeed = 5.5f;
                }
                AvoidSpider = __instance;
                AvoidUntil = Time.time + 0.6f;

                // We skipped the game's whole interval, and its first job is the part that actually sends the
                // spider to its destination (and tells the other players where it is). Do those two things ourselves.
                if (!__instance.inSpecialAnimation && __instance.agent.enabled && __instance.agent.isOnNavMesh
                    && (__instance.destination != lastDest || (!__instance.agent.hasPath && !__instance.agent.pathPending)) && __instance.agent.SetDestination(__instance.destination))
                    lastDest = __instance.destination;
                __instance.SyncPositionToClients();
                // The spider's VISIBLE body is steered by this call, which the game makes inside the interval we skipped.
                // Without it the invisible nav agent runs off while the model stands still.
                if (__instance.navigateMeshTowardsPosition && CalcMeshPath != null) CalcMeshPath.Invoke(__instance, null);
                if (Plugin.DebugLogging.Value && Time.time >= nextDbg)
                {
                    nextDbg = Time.time + 1f;
                    Plugin.Verbose("Spider avoids weapon: dist=" + d.ToString("0.0") + " seen=" + seen + " dest=" + __instance.destination.ToString("F1")
                        + " spiderAt=" + __instance.transform.position.ToString("F1") + " speed=" + __instance.agent.speed.ToString("0.0")
                        + " hasPath=" + __instance.agent.hasPath + " vel=" + __instance.agent.velocity.magnitude.ToString("0.0")
                        + " pending=" + __instance.agent.pathPending + " status=" + __instance.agent.pathStatus + " mesh=" + __instance.meshContainer.position.ToString("F1") + " meshTarget=" + __instance.meshContainerTarget.ToString("F1") + " stopped=" + __instance.agent.isStopped + " state=" + __instance.currentBehaviourStateIndex);
                }
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("SpiderAvoidWeaponPatch failed: " + e);
                return true;
            }
        }
    }

    // the game's per-frame Update keeps resetting the spider's target (to the player it is chasing)
    // and its speed, between the AI intervals we control. Put our decision back right after it, every frame.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Update))]
    internal static class SpiderAvoidWeaponFramePatch
    {
        private static void Postfix(SandSpiderAI __instance)
        {
            try
            {
                if (SpiderAvoidWeaponPatch.AvoidSpider != __instance || Time.time > SpiderAvoidWeaponPatch.AvoidUntil) return;
                if (__instance.isEnemyDead || !__instance.IsOwner) return;
                __instance.movingTowardsTargetPlayer = false;
                if (SpiderAvoidWeaponPatch.AvoidSpeed > 0f && __instance.agent.enabled && __instance.agent.isOnNavMesh) __instance.agent.isStopped = false;
                __instance.destination = SpiderAvoidWeaponPatch.AvoidDest;
                __instance.agent.speed = SpiderAvoidWeaponPatch.AvoidSpeed;
                __instance.spiderSpeed = SpiderAvoidWeaponPatch.AvoidSpeed;
            }
            catch (Exception) { }
        }
    }

    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.HitPlayerClientRpc))]
    internal static class SpiderHitSyncPatch
    {
        private static void Postfix(SandSpiderAI __instance, int playerId)
        {
            try
            {
                PlayerControllerB[] players = StartOfRound.Instance.allPlayerScripts;
                if (playerId < 0 || playerId >= players.Length) return;
                if (Spiderling.Is(__instance)) return; // a little spider: the bite hurts, nothing more
                SpiderBiteMemory.Record(__instance);
                Cocoon.BeginVenom(players[playerId], __instance);
            }
            catch (Exception e)
            {
                // Never let our code break the game's own network message.
                Plugin.Log.LogError("SpiderHitSyncPatch failed: " + e);
            }
        }
    }

    // a hit on a spider that is carrying a wrapped player makes it drop them and fight back.
    // A Finalizer, not a Postfix: an Eyeless Dog or baboon hawk hit has no player, and the game's own
    // TriggerChaseWithPlayer(null) (the last thing HitEnemy does) then throws, which skipped a Postfix, so a dog hit
    // never ended a trapdoor grip. That one harmless game error is swallowed; anything else is passed on.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.HitEnemy))]
    internal static class SpiderHitDropPatch
    {
        private static Exception Finalizer(SandSpiderAI __instance, PlayerControllerB playerWhoHit, Exception __exception)
        {
            try
            {
                Cocoon.SpiderWasHit(__instance, playerWhoHit);
                Trapdoor.OnHit(__instance);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Spider hit handling failed: " + e.Message); }
            if (__exception is NullReferenceException && playerWhoHit == null)
            {
                Plugin.Dbg("Spider hit by something that is not a player (the game's own chase code cannot follow it; ignored).");
                return null;
            }
            return __exception;
        }
    }

    // A stun (zap gun, stun grenade) on a trapdoor spider that is holding someone counts as a hit: it lets go.
    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.SetEnemyStunned))]
    internal static class TrapdoorStunPatch
    {
        private static void Postfix(EnemyAI __instance, bool setToStunned)
        {
            try
            {
                SandSpiderAI s = __instance as SandSpiderAI;
                if (s == null || !setToStunned || !Plugin.TrapdoorStunLetsGo.Value) return;
                Trapdoor.OnHit(s, true);
            }
            catch (Exception) { }
        }
    }


    // ------------------------------------------------------------------
    // the trapdoor spider. An outdoor spider picks a random AI node, walks to it, sinks under the
    // ground (only its model moves; the invisible nav agent stays put) and waits. When a player comes close it bursts
    // out and chases them. After a chase or a catch it picks a new node and does it again.
    // ------------------------------------------------------------------
    internal static class Trapdoor
    {
        internal enum Mode { Walk, Burrowing, Waiting, Emerging, Surfaced, Pulling, Returning, Gripping }

        internal class TD
        {
            public bool Roamer; // the moon's hand-picked burrow spots are all taken: roams like a normal spider, retries now and then
            public Mode M = Mode.Walk;
            public Vector3 Node;
            public bool HasNode;
            public float Depth;
            public float Since;
            public PlayerControllerB Target;
            public MaskedPlayerEnemy Masked; // a Masked it is holding instead of a player
            public float MaskedY;           // the ground height it was grabbed at
            public Vector3 MaskedDir; public float MaskedD0; // tug of war: which way the Masked is from the hole, and how far
            public int MaskPhase;           // 0 grabbing / sinking with the corpse, 1 rising back (corpse gone), 2 sinking again (the leg shuts the lid)
            public bool CorpseHold;         // holding a stand-in player corpse in place of a Masked it took
            public List<Renderer> Hidden = new List<Renderer>();
            public float NextPick;
            public int VictimId = -1;
            public float NextDump;
            public SandSpiderAI Spider;
            // Its home burrow: where it first buried itself. Catches are dragged back here and it returns here after a chase.
            public Vector3 Home; public bool HasHome;
            public Vector3 RetPos; public float RetStill;
            public float CoolUntil; // no new grab before this (just let go of someone)
            public float HitAt = -1f; // last time it was hit (owner's game)
            public bool LowHold;      // won the tug-of-war: stays half in its hole while it wraps the catch
            public bool WantHide;     // what this game would hide (sent to the others even if shown here)
            public float NextPeek, PeekUntil; // the peek tell: when it may next lift its lid a crack, and until when it is up
        }

        private static readonly Dictionary<int, TD> All = new Dictionary<int, TD>();

        internal static bool Spawned(ulong id)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            return nm != null && nm.SpawnManager != null && nm.SpawnManager.SpawnedObjects.ContainsKey(id);
        }

        internal static void PruneGone()
        {
            // the spider's owner can hold both its own record and a 'remote' copy of the same spider, a joiner only the
            // remote one: count spiders, not records, so every game logs the same numbers.
            int before = Mathf.Max(All.Count, Remote.Count);
            List<int> dead = new List<int>();
            foreach (KeyValuePair<int, TD> kv in All) if (kv.Value == null || kv.Value.Spider == null) dead.Add(kv.Key);
            foreach (int k in dead) All.Remove(k);
            List<ulong> gone = new List<ulong>();
            foreach (ulong k in Remote.Keys) if (!Spawned(k)) gone.Add(k);
            foreach (ulong k in gone) Remote.Remove(k);
            ApartSince.Clear();
            int n = Mathf.Max(dead.Count, gone.Count);
            if (n > 0) Plugin.Dbg("Round over: forgot " + n + " of " + before + " trapdoor spider(s) that are gone.");
        }
        private static readonly System.Reflection.MethodInfo CalcMeshPath = AccessTools.Method(typeof(SandSpiderAI), "CalculateSpiderPathToPosition");
        private static readonly System.Reflection.FieldInfo HeldBody = AccessTools.Field(typeof(SandSpiderAI), "currentlyHeldBody");
        private static readonly System.Reflection.FieldInfo ChaseTimerF = AccessTools.Field(typeof(SandSpiderAI), "chaseTimer");
        private static readonly System.Reflection.FieldInfo TargetRotF = AccessTools.Field(typeof(SandSpiderAI), "meshContainerTargetRotation");
        private static readonly System.Reflection.FieldInfo LookingWallF = AccessTools.Field(typeof(SandSpiderAI), "lookingForWallPosition");
        private static readonly System.Reflection.FieldInfo ReachedWallF = AccessTools.Field(typeof(SandSpiderAI), "reachedWallPosition");
        private static readonly System.Reflection.FieldInfo SpooledF = AccessTools.Field(typeof(SandSpiderAI), "spooledPlayerBody");
        private static readonly System.Reflection.FieldInfo WatchF = AccessTools.Field(typeof(SandSpiderAI), "watchFromDistance");

        // No ordinary bite from a trapdoor spider that is in its burrow (any depth) or holding someone: on every game.
        internal static bool NoBite(SandSpiderAI s)
        {
            try { return s != null && (TrapdoorGrip.Gripping(s) || (Applies(s) && DepthOf(s) > 0.05f)); }
            catch (Exception) { return false; }
        }

        // Owner's game: remember the hit, so a grip ends even when the game's own chase rules say "no chase".
        internal static void OnHit(SandSpiderAI s, bool stun = false)
        {
            try
            {
                if (s == null || !s.IsOwner || s.isEnemyDead || !Applies(s)) return;
                TD td = Get(s, false);
                if (td == null || (stun && td.M != Mode.Gripping)) return; // a stun only matters to a spider that holds someone
                td.HitAt = Time.time;
                if (stun) Plugin.Log.LogInfo("Trapdoor spider: stunned while holding player " + td.VictimId + ".");
            }
            catch (Exception) { }
        }

        internal static bool Applies(SandSpiderAI s)
        {
            return Plugin.TrapdoorEnabled.Value && s != null && !s.isEnemyDead && !Spiderling.Is(s) && Cocoon.SpiderOutdoors(s) && !TreePerch.Chosen(s) && !TreePerch.Roams(s);
        }

        internal static TD Get(SandSpiderAI s, bool create)
        {
            TD td;
            int id = s.GetInstanceID();
            if (!All.TryGetValue(id, out td) && create) { td = new TD { Since = Time.time, Spider = s }; All[id] = td; }
            return td;
        }

        // True while the spider is hiding or about to: the game must not let it spot players or lay webs.
        internal static bool Ambushing(SandSpiderAI s)
        {
            if (!Applies(s)) return false;
            TD td = Get(s, false);
            return td != null && !(td.Roamer && !td.HasNode) && td.M != Mode.Surfaced && s.currentBehaviourStateIndex == 0;
        }

        internal static void SetHidden(SandSpiderAI s, TD td, bool hide)
        {
            td.WantHide = hide;
            // the player it holds underground sees it in their dark pocket (everyone above still has it hidden).
            if (hide && Cocoon.LocalBuriedBy(s)) hide = false;
            try
            {
                if (hide)
                {
                    if (td.Hidden.Count > 0) return;
                    foreach (Renderer r in s.GetComponentsInChildren<Renderer>(false))
                        if (r != null && r.enabled) { td.Hidden.Add(r); r.enabled = false; }
                }
                else
                {
                    foreach (Renderer r in td.Hidden) if (r != null) r.enabled = true;
                    td.Hidden.Clear();
                }
            }
            catch (Exception) { }
        }

        private static bool PickNode(SandSpiderAI s, TD td)
        {
            List<Vector3> spots = Plugin.TrapdoorHandPickedSpots.Value ? BurrowSpots.ForCurrentMoon() : null;
            if (spots != null && spots.Count > 0)
            {
                Vector3 spot;
                if (BurrowSpots.PickFree(s, spots, out spot))
                {
                    td.Node = spot; td.HasNode = true; td.M = Mode.Walk; td.Since = Time.time; td.Roamer = false;
                    Plugin.Log.LogInfo("Trapdoor spider: heading to a hand-picked burrow spot " + Vector3.Distance(s.transform.position, spot).ToString("0") + " m away (" + spots.Count + " on this moon).");
                    return true;
                }
                if (!td.Roamer) Plugin.Log.LogInfo("Trapdoor spider: all " + spots.Count + " hand-picked burrow spots on this moon are taken or out of reach; it roams like a normal spider for now.");
                td.Roamer = true; td.NextPick = Time.time + 20f;
                return false;
            }
            if (s.allAINodes == null || s.allAINodes.Length == 0) return false;
            Vector3 here = s.transform.position;
            for (int tries = 0; tries < 12; tries++)
            {
                GameObject n = s.allAINodes[UnityEngine.Random.Range(0, s.allAINodes.Length)];
                if (n == null) continue;
                float d = Vector3.Distance(n.transform.position, here);
                if (d < 12f || d > 60f) continue;
                Vector3 site = BurrowSite.Best(n.transform.position, s);
                if (s.SetDestinationToPosition(site, true) || (site != n.transform.position && s.SetDestinationToPosition(site = n.transform.position, true)))
                {
                    td.Node = site; td.HasNode = true; td.M = Mode.Walk; td.Since = Time.time;
                    Plugin.Log.LogInfo("Trapdoor spider: heading to a spot " + d.ToString("0") + " m away to bury itself (" + BurrowSite.Last + ").");
                    return true;
                }
            }
            return false;
        }

        // Switches the ragdoll's collisions off so nothing (the ground, say) can stop it being pulled under.
        internal static void NoCollide(DeadBodyInfo b)
        {
            if (b == null || b.bodyParts == null || !Plugin.TrapdoorBodyNoCollide.Value) return;
            try
            {
                foreach (Rigidbody rb in b.bodyParts)
                {
                    if (rb == null) continue;
                    rb.detectCollisions = false;
                    Collider c = rb.GetComponent<Collider>();
                    if (c != null) c.enabled = false;
                }
                Rigidbody root = b.GetComponent<Rigidbody>();
                if (root != null) root.detectCollisions = false;
            }
            catch (Exception) { }
        }

        // After the wrap the game turns the spider to face a wall (to hang its catch there). Keep it standing upright instead.
        // The spider comes up with its back to the lid: turn it to face away from the lid's hinge (upright, level).
        internal static void FaceAwayFromLid(SandSpiderAI s)
        {
            try
            {
                Vector3 away;
                if (s == null || TrapdoorGrip.Gripping(s) || !TrapdoorBurrow.AwayFromHinge(s, out away)) return;
                Quaternion want = Quaternion.LookRotation(away, Vector3.up);
                if (TargetRotF != null) TargetRotF.SetValue(s, want);
                if (s.meshContainer != null) s.meshContainer.rotation = Quaternion.Slerp(s.meshContainer.rotation, want, Mathf.Clamp01(12f * Time.deltaTime));
            }
            catch (Exception) { }
        }

        private static void StandUpright(SandSpiderAI s)
        {
            try
            {
                if (LookingWallF != null) LookingWallF.SetValue(s, false);
                if (ReachedWallF != null) ReachedWallF.SetValue(s, false);
                if (TargetRotF != null && s.meshContainer != null)
                    TargetRotF.SetValue(s, Quaternion.Euler(0f, s.meshContainer.eulerAngles.y, 0f));
            }
            catch (Exception) { }
        }

        // Writes what the stand-in body and the ground look like to the log, to find out what is blocking it.
        internal static void DumpBody(SandSpiderAI s, TD td, string why)
        {
            try
            {
                DeadBodyInfo b = HeldBody != null ? HeldBody.GetValue(s) as DeadBodyInfo : null;
                if (b == null || b.bodyParts == null) { Plugin.Dbg("Cocoon dump (" + why + "): the spider holds no body."); return; }
                int colOn = 0, kin = 0, detect = 0, n = 0;
                float minY = float.MaxValue, maxY = float.MinValue;
                var blockers = new List<string>();
                StartOfRound sor = StartOfRound.Instance;
                int mask = sor != null ? sor.collidersAndRoomMaskAndDefault : ~0;
                foreach (Rigidbody rb in b.bodyParts)
                {
                    if (rb == null) continue;
                    n++;
                    Collider c = rb.GetComponent<Collider>();
                    if (c != null && c.enabled) colOn++;
                    if (rb.isKinematic) kin++;
                    if (rb.detectCollisions) detect++;
                    float y = rb.position.y;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                    if (blockers.Count < 6)
                    {
                        foreach (Collider hit in Physics.OverlapSphere(rb.position, 0.35f, mask, QueryTriggerInteraction.Ignore))
                        {
                            if (hit == null || hit.transform.IsChildOf(b.transform)) continue;
                            string nm = hit.name + "[layer " + LayerMask.LayerToName(hit.gameObject.layer) + "]";
                            if (!blockers.Contains(nm)) blockers.Add(nm);
                            if (blockers.Count >= 6) break;
                        }
                    }
                }
                float ground = float.NaN;
                if (s.mouthTarget != null && Physics.Raycast(s.mouthTarget.position + Vector3.up * 3f, Vector3.down, out RaycastHit gh, 30f, mask, QueryTriggerInteraction.Ignore)) ground = gh.point.y;
                Plugin.Dbg("Cocoon dump (" + why + "): depth=" + td.Depth.ToString("0.00")
                    + " mouthY=" + (s.mouthTarget != null ? s.mouthTarget.position.y.ToString("0.00") : "?")
                    + " meshY=" + s.meshContainer.position.y.ToString("0.00") + " groundY=" + ground.ToString("0.00")
                    + " limbY=" + (b.attachedLimb != null ? b.attachedLimb.position.y.ToString("0.00") : "none")
                    + " limbKinematic=" + (b.attachedLimb != null && b.attachedLimb.isKinematic)
                    + " attachedToMouth=" + (b.attachedTo == s.mouthTarget)
                    + " parts=" + n + " collidersOn=" + colOn + " kinematic=" + kin + " detectCollisions=" + detect
                    + " partsY=" + minY.ToString("0.00") + ".." + maxY.ToString("0.00")
                    + " touching=[" + string.Join(", ", blockers.ToArray()) + "]");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Cocoon dump failed: " + e.Message); }
        }

        private static readonly List<CocoonState> Marked = new List<CocoonState>();
        private static Material dirtMaterial;
        private static bool dirtSearched;

        internal static CocoonState StateOf(DeadBodyInfo body)
        {
            if (body == null) return null;
            foreach (KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
                if (kv.Value != null && kv.Value.Player != null && kv.Value.Player.deadBody == body) return kv.Value;
            return null;
        }

        // Looks through the materials the game has loaded for something earthy (dirt, mud, gravel...). Logs what it picked.
        internal static Material DirtMaterial() { return FindDirtMaterial(); }

        private static Material FindDirtMaterial()
        {
            if (dirtSearched) return dirtMaterial;
            dirtSearched = true;
            try
            {
                string[] prefer = { "dirt", "mud", "gravel", "soil", "sand", "ground" };
                string[] skip = { "steel", "cruiser", "particle", "snow", "wet", "road", "metal" };
                int bestRank = 99;
                List<string> seen = new List<string>();
                foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
                {
                    if (m == null || string.IsNullOrEmpty(m.name)) continue;
                    string n = m.name.ToLowerInvariant();
                    bool bad = false;
                    for (int i = 0; i < skip.Length; i++) if (n.Contains(skip[i])) { bad = true; break; }
                    if (bad) continue;
                    for (int i = 0; i < prefer.Length; i++)
                    {
                        if (!n.Contains(prefer[i])) continue;
                        if (seen.Count < 12) seen.Add(m.name);
                        if (i < bestRank) { bestRank = i; dirtMaterial = m; }
                        break;
                    }
                }
                Plugin.Log.LogInfo("Trapdoor marker: earthy materials found: [" + string.Join(", ", seen.ToArray()) + "]; using " + (dirtMaterial != null ? dirtMaterial.name : "none (will copy the ground or use a plain colour)"));
            }
            catch (Exception e) { Plugin.Log.LogWarning("Dirt material search failed: " + e.Message); }
            return dirtMaterial;
        }

        private static void AddLump(Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Collider c = g.GetComponent<Collider>(); if (c != null) UnityEngine.Object.Destroy(c);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = scale;
            Renderer r = g.GetComponent<Renderer>();
            if (r != null)
            {
                if (mat != null) r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static ParticleSystem dirtPuff;
        private static bool puffSearched;

        // A burst of dust from the game's own dirt particle effect (on every game that marks the spot).
        internal static void Puff(Vector3 pos)
        {
            try
            {
                if (!puffSearched)
                {
                    puffSearched = true;
                    foreach (ParticleSystem ps in Resources.FindObjectsOfTypeAll<ParticleSystem>())
                    {
                        if (ps != null && ps.name != null && ps.name.ToLowerInvariant().Contains("dirtparticle")) { dirtPuff = ps; break; }
                    }
                    Plugin.Log.LogInfo("Trapdoor puff: " + (dirtPuff != null ? "using the game's '" + dirtPuff.name + "'" : "no dirt particle effect is loaded, so no dust puff"));
                }
                if (dirtPuff == null) return;
                ParticleSystem inst = UnityEngine.Object.Instantiate(dirtPuff, pos + Vector3.up * 0.1f, Quaternion.identity);
                inst.gameObject.SetActive(true);
                inst.Play(true);
                UnityEngine.Object.Destroy(inst.gameObject, 4f);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Dust puff failed: " + e.Message); }
        }

        // Remembers where a victim went under and puts a patch of churned earth there, so teammates can find them.
        internal static void MarkBuried(DeadBodyInfo body, SandSpiderAI s)
        {
            try
            {
                CocoonState st = StateOf(body);
                if (st == null || st.Buried || s == null) return;
                Vector3 spot = s.transform.position;
                Material mat = null;
                RaycastHit hit;
                if (Physics.Raycast(spot + Vector3.up * 2f, Vector3.down, out hit, 8f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
                {
                    spot = hit.point;
                    mat = FindDirtMaterial();
                    if (mat == null && hit.collider != null)
                    {
                        Renderer gr = hit.collider.GetComponent<Renderer>();
                        if (gr != null) mat = gr.sharedMaterial; // the ground's own material
                    }
                }
                st.Buried = true; st.DigSpot = spot;
                GameObject m = new GameObject("HungToDry_DisturbedEarth");
                m.transform.position = spot;
                Material useMat = mat;
                if (useMat == null)
                {
                    Renderer src = s.GetComponentInChildren<Renderer>();
                    if (src != null)
                    {
                        Material plain = new Material(src.sharedMaterial);
                        try { plain.SetTexture("_BaseColorMap", null); plain.SetColor("_BaseColor", new Color(0.24f, 0.16f, 0.09f)); plain.color = new Color(0.24f, 0.16f, 0.09f); } catch (Exception) { }
                        useMat = plain;
                    }
                }
                // The same lumps on every game: the shape is worked out from the spot itself.
                System.Random rnd = new System.Random(unchecked(Mathf.RoundToInt(spot.x * 10f) * 73856093 ^ Mathf.RoundToInt(spot.z * 10f) * 19349663));
                for (int i = 0; i < 0; i++) // the burrow's lid marks the spot now (TrapdoorBurrow); no earth lumps
                {
                    float ang = (float)(rnd.NextDouble() * Math.PI * 2.0);
                    float rad = 0.35f + (float)rnd.NextDouble() * 0.45f;
                    float size = 0.35f + (float)rnd.NextDouble() * 0.35f;
                    float flat = 0.5f + (float)rnd.NextDouble() * 0.5f;
                    AddLump(m.transform, new Vector3(Mathf.Cos(ang) * rad, 0.02f, Mathf.Sin(ang) * rad), new Vector3(size, size * flat, size), useMat);
                }
                st.Marker = m;
                Puff(spot);
                if (!Marked.Contains(st)) Marked.Add(st);
                Plugin.Log.LogInfo("Trapdoor spider: marked the burial spot at " + spot + ".");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not mark the burial spot: " + e.Message); }
        }

        // a buried cocoon lay across the narrow tunnel and stuck through its walls. Once the spider has pulled it
        // all the way down, the cocoon gets its own attach point on the tunnel's middle line, 1.5 m under the surface, turned
        // so the cocoon hangs straight down the tunnel. Every game does this from the same burial spot.
        private static readonly Dictionary<CocoonState, Transform> Upright = new Dictionary<CocoonState, Transform>();
        internal static void KeepUpright()
        {
            if (Marked.Count == 0 && Upright.Count == 0) return;
            try
            {
                foreach (CocoonState st in Marked)
                {
                    if (st == null || !st.Buried || st.Player == null) continue;
                    bool alive = false;
                    alive = Cocoon.StillThere(st); // a dormant (dead, kept) buried cocoon still counts
                    if (!alive) continue;
                    DeadBodyInfo b = st.Player.deadBody;
                    if (b == null || b.bodyParts == null || b.attachedLimb == null) continue;
                    if (st.Spider != null && !st.Spider.isEnemyDead && DepthOf(st.Spider) < Plugin.TrapdoorDepth.Value - 0.15f) continue; // still being pulled down
                    Transform a;
                    if (!Upright.TryGetValue(st, out a) || a == null)
                    {
                        Vector3 lp = b.attachedLimb.position, far = lp; float fd = 0f;
                        foreach (Rigidbody rb in b.bodyParts) { if (rb == null) continue; float d = (rb.position - lp).sqrMagnitude; if (d > fd) { fd = d; far = rb.position; } }
                        Vector3 dir = (far - lp).sqrMagnitude > 0.01f ? (far - lp).normalized : Vector3.down;
                        GameObject go = new GameObject("HungToDry_BuriedUpright");
                        // the attach limb is the MIDDLE of the cocoon (~1 m to either end): 1.5 m down keeps it all inside the
                        // 2.6 m tunnel (at 0.6 m its top stuck out of the ground beside the lid).
                        go.transform.position = new Vector3(st.DigSpot.x, st.DigSpot.y - 1.5f, st.DigSpot.z);
                        go.transform.rotation = Quaternion.FromToRotation(dir, Vector3.down) * b.attachedLimb.rotation;
                        a = go.transform; Upright[st] = a;
                        Plugin.Log.LogInfo("Trapdoor spider: buried cocoon of player " + st.Player.playerClientId + " turned upright in the tunnel (it was " + Vector3.Angle(dir, Vector3.down).ToString("0") + " deg off vertical, " + Mathf.Sqrt(fd).ToString("0.0") + " m long).");
                    }
                    if (b.attachedTo != a) b.attachedTo = a;
                    // the victim died down here (dormant, DeadStayHanging): the spider must stop "holding"
                    // the body, or its AI step hands control back to the game's own AI (wander, try to hang the body).
                    if (st.Spider != null && HeldBody != null && Cocoon.Dormants.ContainsValue(st) && ReferenceEquals(HeldBody.GetValue(st.Spider), b))
                    {
                        HeldBody.SetValue(st.Spider, null);
                        Plugin.Log.LogInfo("Trapdoor spider: its buried victim died; it lets go of the body and waits again.");
                    }
                }
                // Tidy: the victim was dug out, freed or died.
                List<CocoonState> gone = null;
                foreach (KeyValuePair<CocoonState, Transform> kv in Upright)
                    if (!Marked.Contains(kv.Key)) (gone ?? (gone = new List<CocoonState>())).Add(kv.Key);
                if (gone != null) foreach (CocoonState st in gone)
                {
                    Transform t = Upright[st]; Upright.Remove(st);
                    // this is the moment a dead buried body comes loose (collisions off): bring it up NOW, before it falls.
                    if (st.Player != null && st.Player.isPlayerDead)
                    {
                        if (st.Player.deadBody != null) Cocoon.SurfaceIfBuried(st, st.Player.deadBody);
                        if (st.StandIn != null && st.StandIn != st.Player.deadBody) Cocoon.SurfaceIfBuried(st, st.StandIn);
                    }
                    if (t != null) UnityEngine.Object.Destroy(t.gameObject);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Buried upright failed: " + e.Message); }
        }

        // Removes the patch of earth once its victim is no longer buried (dug out, released or dead).
        internal static void TidyMarkers()
        {
            for (int i = Marked.Count - 1; i >= 0; i--)
            {
                CocoonState st = Marked[i];
                bool alive = Cocoon.StillThere(st); // dormant (dead, kept) cocoons too
                if (alive)
                {
                    if (st.Marker != null)
                    {
                        float tt = Time.time;
                        st.Marker.transform.position = st.DigSpot + new Vector3(Mathf.Sin(tt * 31f) * 0.02f, 0f, Mathf.Cos(tt * 27f) * 0.02f);
                        float sc = 1f + 0.04f * Mathf.Sin(tt * 7f);
                        st.Marker.transform.localScale = new Vector3(sc, 1f, sc);
                    }
                    continue;
                }
                if (st.Marker != null) { Puff(st.DigSpot); UnityEngine.Object.Destroy(st.Marker); }
                st.Marker = null;
                Marked.RemoveAt(i);
            }
        }

        // The spider has its catch wrapped: instead of hanging it from a ceiling it drags it down into the ground.
        // Owner: the tug-of-war is over (the message reached us). Lost: the normal grab and wrap follow (Cocoon.Begin, run by
        // the message on every game), then the catch is pulled under here. Otherwise: back down the hole, short pause.
        internal static void GripEnded(SandSpiderAI s, int victim, byte phase)
        {
            TD td = Get(s, false);
            if (td == null) return;
            if (phase == TrapdoorGrip.Lost) { td.M = Mode.Surfaced; td.Since = Time.time; td.VictimId = victim; td.LowHold = true; return; }
            if (td.M == Mode.Gripping) { td.M = Mode.Burrowing; td.Since = Time.time; }
            td.Target = null; td.CoolUntil = Time.time + 4f;
        }

        // The catch is wrapped: carry it back to the home burrow and drag it in there. Too far (over 40 m), no home, or
        // already there: drag it under where it stands.
        private static void StartReturn(SandSpiderAI s, TD td, DeadBodyInfo held)
        {
            float d = td.HasHome ? new Vector2(s.transform.position.x - td.Home.x, s.transform.position.z - td.Home.z).magnitude : -1f;
            if (!td.HasHome || d < 1.5f || d > 40f)
            {
                if (td.HasHome && d > 40f) Plugin.Log.LogInfo("Trapdoor spider: its burrow is " + d.ToString("0") + " m away, too far; dragging the catch under here.");
                BeginPull(s, held);
                return;
            }
            td.M = Mode.Returning; td.Since = Time.time; td.RetPos = s.transform.position; td.RetStill = Time.time;
            Plugin.Log.LogInfo("Trapdoor spider: carrying its catch back to its burrow (" + d.ToString("0") + " m).");
        }

        // AI step while carrying the catch home (the game's own carrying logic is skipped meanwhile).
        private static bool ReturnHome(SandSpiderAI s, TD td)
        {
            DeadBodyInfo held = HeldBody != null ? HeldBody.GetValue(s) as DeadBodyInfo : null;
            if (held == null) { td.M = Mode.Surfaced; return true; } // dropped it (hit, say): back to normal
            Vector3 here = s.transform.position;
            if (Vector3.Distance(here, td.RetPos) > 0.5f) { td.RetPos = here; td.RetStill = Time.time; }
            float d = new Vector2(here.x - td.Home.x, here.z - td.Home.z).magnitude;
            bool stuck = Time.time - td.RetStill > 3f, slow = Time.time - td.Since > 25f;
            if (d < 1.2f || stuck || slow)
            {
                if (stuck || slow) Plugin.Log.LogInfo("Trapdoor spider: could not get the catch home (" + (stuck ? "stuck" : "took too long") + ", " + d.ToString("0.0") + " m short); dragging it under here.");
                td.M = Mode.Surfaced;
                BeginPull(s, held);
                return false;
            }
            s.destination = td.Home;
            s.agent.speed = 5f; s.spiderSpeed = 5f;
            s.movingTowardsTargetPlayer = false;
            if (!s.inSpecialAnimation && s.agent.enabled && s.agent.isOnNavMesh) s.agent.SetDestination(td.Home);
            s.SyncPositionToClients();
            if (s.navigateMeshTowardsPosition && CalcMeshPath != null) CalcMeshPath.Invoke(s, null);
            return false;
        }

        internal static void BeginPull(SandSpiderAI s, DeadBodyInfo held)
        {
            if (s == null || held == null || !s.IsOwner) return;
            TD td = Get(s, true);
            if (td.M == Mode.Pulling) return;
            CocoonState victim = null;
            foreach (KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
                if (kv.Value != null && kv.Value.Player != null && kv.Value.Player.deadBody == held) { victim = kv.Value; td.VictimId = kv.Key; break; }
            if (victim == null) return;
            td.M = Mode.Pulling; td.Since = Time.time; td.HasNode = false; td.NextDump = 0f; td.LowHold = false;
            DumpBody(s, td, "before the pull");
            StandUpright(s);
            NoCollide(held);
            Cocoon.OnBodyHung(held, s);          // starts the death timer and lets the rescue code see a "hung" cocoon
            MarkBuried(held, s);                 // remembers the spot and puts a patch of disturbed earth on it
            try { s.SpiderHangBodyServerRpc(); } catch (Exception) { } // tells the other games (they run OnBodyHung too)
            s.targetPlayer = null;
            s.SwitchToBehaviourState(0);
            Plugin.Log.LogInfo("Trapdoor spider: dragging player " + td.VictimId + " underground.");
        }

        // Kept so the callers stay simple: the depth now travels in its own message (DepthSync).
        internal static void ForceMeshSync(SandSpiderAI s) { }

        // Outdoors the spider's model finds its own route, apart from its (invisible) AI body. On rough ground (a ledge,
        // a drop, rocks) that route can fail and the model is left behind: no spider on screen, and it cannot bite because
        // its touch box is with the model. If the model is more than 5 m sideways from the body for 1.5 s, put it back.
        // Height is ignored, so a spider up a tree or buried under its body is left alone. Owner only; others follow it.
        private static readonly Dictionary<int, float> ApartSince = new Dictionary<int, float>();
        internal static void Leash(SandSpiderAI s, bool now = false)
        {
            try
            {
                if (s == null || !s.IsOwner || s.meshContainer == null || s.inSpecialAnimation || !Cocoon.SpiderOutdoors(s)) return;
                Vector3 a = s.meshContainerPosition, b = s.transform.position;
                float flat = new Vector2(a.x - b.x, a.z - b.z).magnitude;
                int id = s.GetInstanceID();
                float limit = now ? 0.5f : 5f;
                if (flat <= limit) { ApartSince.Remove(id); return; }
                float since;
                if (!now)
                {
                    if (!ApartSince.TryGetValue(id, out since)) { ApartSince[id] = Time.time; return; }
                    if (Time.time - since < 1.5f) return;
                }
                ApartSince.Remove(id);
                Vector3 to = new Vector3(b.x, now ? b.y : a.y + (b.y - a.y), b.z);
                s.meshContainerPosition = to; s.meshContainerTarget = to; s.meshContainer.position = to;
                Plugin.Log.LogInfo("Spider model was " + flat.ToString("0.0") + " m from the spider itself" + (now ? " as it buried itself" : " (stranded)") + ": put it back.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Spider leash failed: " + e.Message); }
        }

        internal static List<TD> AllStates() { return new List<TD>(All.Values); }

        // How far under the ground this trapdoor spider is right now, on any game (0 if not a sunk trapdoor spider).
        internal static float DepthOf(SandSpiderAI s)
        {
            if (s == null) return 0f;
            if (s.IsOwner) { TD td = Get(s, false); return td != null ? td.Depth : 0f; }
            RemoteInfo r;
            if (s.NetworkObject != null && Remote.TryGetValue(s.NetworkObjectId, out r) && !r.Ceil) return Mathf.Max(0f, r.Current);
            return 0f;
        }

        internal class RemoteInfo
        {
            public float Target; public bool Hidden; public float Stamp; public float Current; public float NextLog;
            public float RollTarget, RollCur, OpTarget = 1f, OpCur = 1f; public bool Ceil;
            public TD Td = new TD();
        }
        internal static readonly Dictionary<ulong, RemoteInfo> Remote = new Dictionary<ulong, RemoteInfo>();

        // Other players' games: sink and hide the spider as the owner says.
        private static void FrameRemote(SandSpiderAI s)
        {
            Unity.Netcode.NetworkObject no = s.NetworkObject;
            if (no == null) return;
            RemoteInfo r;
            if (!Remote.TryGetValue(no.NetworkObjectId, out r)) return;
            float dt = Time.deltaTime;
            if (Time.time - r.Stamp > 2f) { r.Target = 0f; r.Hidden = false; r.RollTarget = 0f; r.OpTarget = 1f; }
            r.RollCur = Mathf.MoveTowards(r.RollCur, r.RollTarget, 900f * dt);
            r.OpCur = Mathf.MoveTowards(r.OpCur, r.OpTarget, 6f * dt);
            if (r.Target < -0.001f || r.Current < -0.001f) r.Ceil = true;
            if ((Mathf.Abs(r.Target) > 0.001f || Mathf.Abs(r.Current) > 0.001f) && Time.time >= r.NextLog)
            {
                r.NextLog = Time.time + 1f;
                Plugin.Log.LogInfo("Depth (remote): target " + r.Target.ToString("F2") + ", now " + r.Current.ToString("F2") + ", hidden " + r.Hidden
                    + ", model y " + (s.meshContainer != null ? s.meshContainer.position.y.ToString("F2") : "?") + ", spider y " + s.transform.position.y.ToString("F2")
                    + ", state " + s.currentBehaviourStateIndex + ", model active " + (s.meshContainer != null && s.meshContainer.gameObject.activeInHierarchy));
            }
            r.Current = Mathf.MoveTowards(r.Current, r.Target, 12f * dt);
            if (!r.Ceil) TrapdoorBurrow.Tick(s, r.Current, true);
            if (Mathf.Abs(r.Current) > 0.001f && s.meshContainer != null)
            {
                Vector3 p = s.meshContainer.position;
                s.meshContainer.position = new Vector3(p.x, p.y - r.Current, p.z);
                if (r.Ceil) { Ceiling.ApplyRoll(s, r.RollCur); Ceiling.LegsFollow(s); }
            }
            SetHidden(s, r.Td, r.Hidden && Mathf.Abs(r.Current) > 0.01f);
            if (Mathf.Abs(r.Current) <= 0.001f && Mathf.Abs(r.Target) <= 0.001f && !r.Hidden && r.OpCur > 0.99f && r.RollCur < 0.5f)
            { SetHidden(s, r.Td, false); Remote.Remove(no.NetworkObjectId); }
        }

        // The game's AI interval (about five times a second) for a spider that is not busy with anything else.
        internal static bool Interval(SandSpiderAI s)
        {
            if (Applies(s) && s.IsOwner)
            {
                TD tr = Get(s, false);
                if (tr != null && tr.M == Mode.Returning) return ReturnHome(s, tr);
            }
            if (!Applies(s) || !s.IsOwner || s.currentBehaviourStateIndex != 0) return true;
            TD td0 = Get(s, false);
            bool pulling = td0 != null && td0.M == Mode.Pulling;
            if (!pulling && HeldBody != null && HeldBody.GetValue(s) != null) return true;
            TD td = Get(s, true);
            if (td.M == Mode.Surfaced)
            {
                // Back from a chase or a catch: go home to its burrow (or pick a new spot if it has none).
                td.M = Mode.Walk; td.HasNode = td.HasHome; td.Since = Time.time; td.LowHold = false;
                if (td.HasHome) { td.Node = td.Home; Plugin.Log.LogInfo("Trapdoor spider: going back to its burrow."); }
            }
            if (td.M == Mode.Walk)
            {
                if (!td.HasNode && Time.time >= td.NextPick)
                {
                    td.NextPick = Time.time + 1f;
                    PickNode(s, td);
                }
                if (td.Roamer && !td.HasNode) return true; // no free hand-picked spot: the game's own spider AI runs (it tries again every 20 s)
                if (td.HasNode)
                {
                    s.destination = td.Node;
                    s.agent.speed = 4.25f; s.spiderSpeed = 4.25f;
                    if (Vector3.Distance(s.transform.position, td.Node) < 0.9f || Time.time - td.Since > 45f)
                    {
                        td.M = Mode.Burrowing; td.Since = Time.time;
                        if (!td.HasHome) { td.Home = s.transform.position; td.HasHome = true; }
                        Plugin.Log.LogInfo("Trapdoor spider: burying itself.");
                    }
                }
            }
            if (td.M == Mode.Burrowing || td.M == Mode.Waiting || td.M == Mode.Emerging || td.M == Mode.Pulling || td.M == Mode.Gripping)
            {
                s.destination = s.transform.position;
                s.agent.speed = 0f; s.spiderSpeed = 0f;
            }
            s.movingTowardsTargetPlayer = false;
            if (!s.inSpecialAnimation && s.agent.enabled && s.agent.isOnNavMesh) s.agent.SetDestination(s.destination);
            s.SyncPositionToClients();
            ForceMeshSync(s);
            if (s.navigateMeshTowardsPosition && CalcMeshPath != null) CalcMeshPath.Invoke(s, null);
            return false;
        }

        // How fast it sinks: slower while the lid is closing over it (lid follows the spider), so the front leg can be
        // seen pulling the lid shut; the normal 1.4 m/s otherwise.
        private static float SinkSpeed(float depth)
        {
            if (!Plugin.TrapdoorLidFollows.Value) return 1.4f;
            float start, full; TrapdoorBurrow.LidDepths(Plugin.TrapdoorDepth.Value, out start, out full);
            return depth > full * 0.8f && depth < start ? 0.55f : 1.4f;
        }

        // The peek tell (owner's game; the depth message carries it to everyone): while someone is near the burrow but not
        // on its trip-lines, now and then the spider rises a little so the lid lifts a crack for a second or two.
        private static void Peek(SandSpiderAI s, TD td, float dt)
        {
            float max = Plugin.TrapdoorDepth.Value;
            if (!Plugin.TrapdoorPeek.Value || !Plugin.TrapdoorLidFollows.Value)
            {
                td.PeekUntil = 0f;
                if (td.Depth < max) td.Depth = Mathf.Min(max, td.Depth + 1.4f * dt);
                return;
            }
            float now = Time.time;
            if (now < td.PeekUntil)
            {
                float start, full; TrapdoorBurrow.LidDepths(max, out start, out full);
                float want = Mathf.Min(max, start - 0.17f * (start - full)); // about 20 degrees open
                td.Depth = Mathf.MoveTowards(td.Depth, want, 1.2f * dt);
                return;
            }
            if (td.Depth < max) td.Depth = Mathf.Min(max, td.Depth + 0.9f * dt);
            float reach = Plugin.TrapdoorReachMeters.Value, near = reach + 8f;
            bool someone = false;
            PlayerControllerB[] ps = StartOfRound.Instance.allPlayerScripts;
            for (int i = 0; i < ps.Length; i++)
            {
                PlayerControllerB p = ps[i];
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || Cocoon.IsCocooned(p)) continue;
                Vector3 dv = p.transform.position - s.transform.position;
                if (Mathf.Abs(dv.y) > 4f) continue;
                dv.y = 0f;
                float d = dv.magnitude;
                if (d > reach + 0.3f && d < near) { someone = true; break; }
            }
            if (!someone) { if (td.NextPeek < now + 2f) td.NextPeek = now + UnityEngine.Random.Range(2f, 6f); return; }
            if (now < td.NextPeek || td.Depth < max - 0.02f) return;
            td.PeekUntil = now + UnityEngine.Random.Range(1f, 2f);
            td.NextPeek = td.PeekUntil + UnityEngine.Random.Range(7f, 16f);
            Plugin.Dbg("Trapdoor spider: peeks out from under its lid.");
        }

        // ---- Masked enemies on the trip-lines (TrapdoorTargetsMasked)
        private static float maskedScanAt;
        private static readonly List<MaskedPlayerEnemy> maskedCache = new List<MaskedPlayerEnemy>();

        private static MaskedPlayerEnemy NearMasked(SandSpiderAI s, ref float best)
        {
            if (Time.time > maskedScanAt)
            {
                maskedScanAt = Time.time + 0.5f;
                maskedCache.Clear();
                List<EnemyAI> all = RoundManager.Instance != null ? RoundManager.Instance.SpawnedEnemies : null;
                if (all != null) foreach (EnemyAI e in all) { MaskedPlayerEnemy m = e as MaskedPlayerEnemy; if (m != null) maskedCache.Add(m); }
            }
            MaskedPlayerEnemy hit = null;
            foreach (MaskedPlayerEnemy m in maskedCache)
            {
                if (m == null || m.isEnemyDead) continue;
                Vector3 dv = m.transform.position - s.transform.position;
                if (Mathf.Abs(dv.y) > 3f) continue;
                dv.y = 0f;
                float d = dv.magnitude;
                if (d < best) { best = d; hit = m; }
            }
            return hit;
        }

        // A scripted tug of war the spider always wins: it lunges and grabs the Masked, which runs the other way while it is hauled
        // in step by step; at the end the Masked is swapped for a corpse (see MaskCorpse) and the spider sinks with it.
        internal const float TugSeconds = 2.4f;
        // How far down the spider is while it is out of its hole holding something: nearly all of it up (was 0.35 m under).
        internal const float GrabDepth = 0.06f;

        private static void StartMaskedGrab(SandSpiderAI s, TD td, MaskedPlayerEnemy m)
        {
            Vector3 d = m.transform.position - s.transform.position; d.y = 0f;
            td.MaskedD0 = Mathf.Max(0.8f, d.magnitude);
            td.MaskedDir = d.sqrMagnitude > 0.01f ? d.normalized : s.transform.forward;
            td.Masked = m; td.Target = null; td.VictimId = -1; td.MaskedY = m.transform.position.y; td.CorpseHold = false;
            td.MaskPhase = 0; td.M = Mode.Gripping; td.Since = Time.time; SetHidden(s, td, false);
            if (m.NetworkObject != null) MaskCorpse.GrabStart(s, m.NetworkObjectId, td.MaskedDir, td.MaskedY, td.MaskedD0);
            Plugin.Log.LogInfo("Trapdoor spider: lunges out of its burrow and grabs a Masked enemy (tug of war).");
        }

        private static void MaskedTug(SandSpiderAI s, TD td, float dt)
        {
            MaskedPlayerEnemy m = td.Masked;
            if (s.currentBehaviourStateIndex != 0) { s.SwitchToBehaviourState(0); s.targetPlayer = null; }
            float el = Time.time - td.Since;
            if (m == null || m.isEnemyDead)
            {
                td.Masked = null; td.M = Mode.Burrowing; td.Since = Time.time; td.CoolUntil = Time.time + 4f;
                return;
            }
            // the spider rises, then heaves back and forth against the pull
            float depth = Mathf.Max(0f, GrabDepth + (el < 0.4f ? (1f - el / 0.4f) * 1.5f : 0.05f * Mathf.Sin(el * 9f)));
            td.Depth = Mathf.MoveTowards(td.Depth, depth, 6f * dt);
            // (the Masked itself is moved on every game by MaskCorpse.TugMove)
            if (el < TugSeconds) return;
            // the spider wins: a corpse takes the Masked's place in its grip
            Vector3 at = m.transform.position; float yaw = m.transform.eulerAngles.y;
            try
            {
                Unity.Netcode.NetworkObject no = m.NetworkObject;
                if (no != null && Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsServer && RoundManager.Instance != null) RoundManager.Instance.DespawnEnemyOnServer(no);
                else if (m.IsOwner) m.KillEnemyOnOwnerClient(true);
                else m.KillEnemyServerRpc(true);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Trapdoor spider: could not remove the Masked: " + e.Message); }
            td.Masked = null; td.CorpseHold = true; td.Since = Time.time;
            MaskCorpse.Start(s, at, yaw);
            Plugin.Log.LogInfo("Trapdoor spider: wins the tug of war; the Masked is replaced by a corpse.");
        }

        // It pulls the corpse in until it has it fully in its grip, holds it a beat, and only then sinks at the normal pulling
        // speed (1.4 m/s, as with a cocoon'd player). When the lid is shut the corpse is gone.
        private static void MaskedGrip(SandSpiderAI s, TD td, float dt)
        {
            if (td.Masked != null) { MaskedTug(s, td, dt); return; }
            if (s.currentBehaviourStateIndex != 0) { s.SwitchToBehaviourState(0); s.targetPlayer = null; }
            float max = Plugin.TrapdoorDepth.Value;
            float el = Time.time - td.Since;
            float lockedAt = MaskCorpse.LockedAt(s.NetworkObjectId);
            if (lockedAt < 0f && el > 3f) lockedAt = MaskCorpse.ForceLock(s.NetworkObjectId); // never wait forever
            bool held = lockedAt >= 0f && Time.time - lockedAt >= 0.5f;
            if (td.MaskPhase == 0)
            {
                if (!held) td.Depth = Mathf.MoveTowards(td.Depth, GrabDepth, 5f * dt);
                else td.Depth = Mathf.Min(max, td.Depth + 1.4f * dt); // the lid stays open while the corpse goes down
                if (td.Depth >= max - 0.01f)
                {
                    MaskCorpse.Stop(s); // the corpse is gone, underground
                    MaskCorpse.ReleaseLid(s); // the spider stays at the bottom and a leg reaches up to shut the lid from there
                    td.MaskPhase = 2; td.Since = Time.time;
                }
                return;
            }
            if (Time.time - td.Since < 1.4f) return; // the lid is closing
            td.MaskPhase = 0;
            MaskCorpse.LidDone(s);
            td.CorpseHold = false; td.M = Mode.Waiting; td.Since = Time.time; td.CoolUntil = Time.time + 6f;
            SetHidden(s, td, true);
            Plugin.Log.LogInfo("Trapdoor spider: pulled the Masked under and shut the lid.");
        }

        // Every frame, after the game has placed the model: sink it, raise it, watch for victims.
        internal static void Frame(SandSpiderAI s)
        {
            if (s == null || s.isEnemyDead) return;
            if (!s.IsOwner) { FrameRemote(s); return; }
            if (Applies(s)) Leash(s); // trapdoor spiders only; tree, roaming and ceiling spiders are left as in 1.9.0
            TD td = Get(s, false);
            if (td == null) return;
            if (!Applies(s)) return;

            float dt = Time.deltaTime;
            // Wrapped and being carried: pull the catch under instead of walking off to hang it.
            if (td.M == Mode.Surfaced && s.currentBehaviourStateIndex == 1 && HeldBody != null && SpooledF != null)
            {
                object held = HeldBody.GetValue(s);
                if (held != null && (bool)SpooledF.GetValue(s)) StartReturn(s, td, (DeadBodyInfo)held);
            }
            // Something else took over (it was hit in its hole, say): it never comes out to chase; it stays down.
            if ((td.M == Mode.Burrowing || td.M == Mode.Waiting) && s.currentBehaviourStateIndex != 0)
            {
                Plugin.Log.LogInfo("Trapdoor spider: disturbed in its burrow (state " + s.currentBehaviourStateIndex + "); it stays down.");
                s.SwitchToBehaviourState(0); s.targetPlayer = null;
                td.CoolUntil = Mathf.Max(td.CoolUntil, Time.time + 2f);
            }
            switch (td.M)
            {
                case Mode.Burrowing:
                    if (td.Depth <= 0.001f) Leash(s, true); // start sinking exactly where the spider is
                    td.Depth = Mathf.Min(Plugin.TrapdoorDepth.Value, td.Depth + SinkSpeed(td.Depth) * dt);
                    if (td.Depth >= Plugin.TrapdoorDepth.Value - 0.01f)
                    {
                        td.M = Mode.Waiting; td.Since = Time.time;
                        SetHidden(s, td, true);
                        Plugin.Log.LogInfo("Trapdoor spider: buried, waiting.");
                    }
                    break;
                case Mode.Waiting:
                {
                    Peek(s, td, dt);
                    // Someone on the trip-lines: lunge half out and grab them. It never leaves its burrow to hunt.
                    if (Time.time < td.CoolUntil) break;
                    PlayerControllerB hit = null; float best = Plugin.TrapdoorReachMeters.Value;
                    PlayerControllerB[] players = StartOfRound.Instance.allPlayerScripts;
                    for (int i = 0; i < players.Length; i++)
                    {
                        PlayerControllerB p = players[i];
                        if (p == null || !s.PlayerIsTargetable(p) || Cocoon.IsCocooned(p) || Cocoon.IsVenomed(p)) continue;
                        Vector3 dv = p.transform.position - s.transform.position;
                        if (Mathf.Abs(dv.y) > 3f) continue;
                        dv.y = 0f;
                        float d = dv.magnitude;
                        if (d < best) { best = d; hit = p; }
                    }
                    if (Plugin.TrapdoorTargetsMasked.Value)
                    {
                        MaskedPlayerEnemy mh = NearMasked(s, ref best);
                        if (mh != null) { StartMaskedGrab(s, td, mh); break; }
                    }
                    if (hit != null)
                    {
                        td.Target = hit; td.VictimId = (int)hit.playerClientId; td.M = Mode.Gripping; td.Since = Time.time; SetHidden(s, td, false);
                        Plugin.Log.LogInfo("Trapdoor spider: lunges out of its burrow and grabs player " + hit.playerClientId + " (" + best.ToString("0.0") + " m).");
                        TrapdoorGrip.Send(s.NetworkObjectId, td.VictimId, Plugin.TrapdoorGripStart.Value, TrapdoorGrip.Start);
                    }
                    break;
                }
                case Mode.Gripping:
                {
                    FaceAwayFromLid(s);
                    if (td.Masked != null || td.CorpseHold) { MaskedGrip(s, td, dt); break; }
                    // Half out of the hole, holding them; the victim's game runs the tug-of-war and tells us how it ends.
                    td.Depth = Mathf.MoveTowards(td.Depth, GrabDepth, 7f * dt);
                    PlayerControllerB v = td.Target;
                    bool wasHit = s.currentBehaviourStateIndex != 0 || td.HitAt >= td.Since;
                    bool gone = v == null || v.isPlayerDead || !v.isPlayerControlled
                        || new Vector2(v.transform.position.x - s.transform.position.x, v.transform.position.z - s.transform.position.z).magnitude > Plugin.TrapdoorReachMeters.Value + 4f;
                    if (wasHit || gone || Time.time - td.Since > 30f)
                    {
                        if (wasHit) { s.SwitchToBehaviourState(0); s.targetPlayer = null; }
                        Plugin.Log.LogInfo("Trapdoor spider: lets go of player " + td.VictimId + " and drops back in (" + (wasHit ? "it was hit" : gone ? "they are gone" : "held too long") + ").");
                        TrapdoorGrip.Send(s.NetworkObjectId, td.VictimId, 0f, TrapdoorGrip.Abort);
                        td.M = Mode.Burrowing; td.Since = Time.time; td.Target = null; td.CoolUntil = Time.time + 4f;
                    }
                    break;
                }
                case Mode.Pulling:
                {
                    bool victimGone = td.VictimId < 0 || !Cocoon.ActiveStates.ContainsKey(td.VictimId) || HeldBody.GetValue(s) == null;
                    if (!victimGone && s.currentBehaviourStateIndex != 0)
                    {
                        // Hit (or stirred) while it holds its buried catch: it does not come out, it stays down with them. Before
                        // 1.11.0 this counted as 'the victim is gone', and the game's own AI then walked off with the body while
                        // the spider was still hidden underground (leaving a trail of burrows behind it).
                        s.SwitchToBehaviourState(0); s.targetPlayer = null;
                        Plugin.Log.LogInfo("Trapdoor spider: disturbed while holding player " + td.VictimId + " underground; it stays down with them.");
                    }
                    if (victimGone)
                    {
                        // Dug out (or freed): it stays in its burrow and waits again; anyone still on the lines after a moment is fair game.
                        if (s.currentBehaviourStateIndex != 0) { s.SwitchToBehaviourState(0); s.targetPlayer = null; }
                        td.Target = null; td.M = Mode.Burrowing; td.Since = Time.time; td.CoolUntil = Time.time + 4f;
                        Plugin.Log.LogInfo("Trapdoor spider: the victim is gone (freed or dug out); it stays in its burrow.");
                        break;
                    }
                    StandUpright(s);
                    FaceAwayFromLid(s);
                    // Sink only once it is standing upright again (or after a moment, whatever the pose).
                    bool upright = s.meshContainer == null || Vector3.Dot(s.meshContainer.up, Vector3.up) > 0.93f || Time.time - td.Since > 2f;
                    if (upright) td.Depth = Mathf.Min(Plugin.TrapdoorDepth.Value, td.Depth + 1.4f * dt);
                    if (td.Depth >= Plugin.TrapdoorDepth.Value - 0.01f) SetHidden(s, td, true);
                    if (Time.time >= td.NextDump)
                    {
                        td.NextDump = Time.time + 0.5f;
                        NoCollide(HeldBody.GetValue(s) as DeadBodyInfo); // the game may switch them back on
                        DumpBody(s, td, "pulling");
                    }
                    float letGo = Plugin.TrapdoorReleaseSeconds.Value;
                    if (letGo > 0f && Time.time - td.Since > letGo)
                    {
                        Plugin.Log.LogInfo("Trapdoor spider: lets player " + td.VictimId + " go.");
                        int id = td.VictimId;
                        td.Target = null; td.M = Mode.Burrowing; td.Since = Time.time; td.CoolUntil = Time.time + 4f;
                        CocoonNet.RequestRelease(id);
                    }
                    break;
                }
                case Mode.Emerging:
                    td.Depth = Mathf.Max(0f, td.Depth - 5f * dt);
                    if (td.Depth <= 0.01f)
                    {
                        td.Depth = 0f;
                        ForceMeshSync(s);
                        if (td.Target != null && !td.Target.isPlayerDead)
                        {
                            s.targetPlayer = td.Target;
                            if (WatchF != null) WatchF.SetValue(s, false);
                            if (ChaseTimerF != null) ChaseTimerF.SetValue(s, 12.5f);
                            s.SwitchToBehaviourState(2);
                            td.M = Mode.Surfaced;
                        }
                        else { td.M = Mode.Walk; td.HasNode = false; }
                        td.Since = Time.time; td.Target = null;
                    }
                    break;
                default:
                    // Won the tug-of-war: it wraps the catch half in its hole instead of climbing right out.
                    if (td.LowHold && (td.M == Mode.Surfaced || td.M == Mode.Returning)) td.Depth = Mathf.MoveTowards(td.Depth, GrabDepth, 5f * dt);
                    else if (td.Depth > 0f) td.Depth = Mathf.Max(0f, td.Depth - 5f * dt);
                    break;
            }
            TrapdoorBurrow.Tick(s, td.Depth, false, td.M == Mode.Burrowing);
            if (td.Depth > 0f && s.meshContainer != null)
            {
                Vector3 p = s.meshContainer.position;
                s.meshContainer.position = new Vector3(p.x, p.y - td.Depth, p.z);
            }
        }
    }

    // What a trapdoor spider's hiding place looks like: a round earth lid on a hinge, flush with the ground, ringed with
    // a little silk, over a dark hole. Every game builds and animates it from the burrow depth it already knows (the
    // owner's own, or the depth messages), so no extra network traffic. Closed while the spider waits, flips open when
    // it goes in or bursts out, closes again afterwards and fades away once the spider has moved on.
    // Where a trapdoor spider digs in: near the AI node it picked, on open, sunlit ground rather than inside a bush clump
    // or in the shade of a rock (user, 24 Nov: fairer to spot the lid, and the lid is not hidden under leaves).
    // Owner's game only (the spot reaches the others through the burrow message).
    internal static class BurrowSite
    {
        internal static string Last = "";
        private static int gridSeed = int.MinValue;
        private static readonly Dictionary<long, int> Leaves = new Dictionary<long, int>();
        private static readonly List<Bounds> Clumps = new List<Bounds>(); // foliage we cannot read: judged by its box
        private static long Cell(float x, float z) { return ((long)Mathf.FloorToInt(x) << 32) ^ (uint)Mathf.FloorToInt(z); }

        // Counts the leaf vertices of every readable foliage mesh per 1 m square, once per moon visit.
        private static void BuildGrid()
        {
            int seed = StartOfRound.Instance != null ? StartOfRound.Instance.randomMapSeed ^ StartOfRound.Instance.currentLevelID * 7919 : 0;
            if (seed == gridSeed) return;
            gridSeed = seed; Leaves.Clear(); Clumps.Clear();
            int meshes = 0, skipped = 0, verts = 0;
            try
            {
                int foliage = LayerMask.NameToLayer("Foliage");
                foreach (MeshRenderer r in UnityEngine.Object.FindObjectsOfType<MeshRenderer>())
                {
                    if (r == null || r.gameObject.layer != foliage || !r.enabled) continue;
                    MeshFilter mf = r.GetComponent<MeshFilter>();
                    Mesh m = mf != null ? mf.sharedMesh : null;
                    if (m == null || !m.isReadable || m.vertexCount > 200000)
                    {
                        skipped++;
                        Bounds b = r.bounds;
                        if (b.size.x < 40f && b.size.z < 40f) Clumps.Add(b);
                        continue;
                    }
                    Matrix4x4 w = r.transform.localToWorldMatrix;
                    Vector3[] vs = m.vertices;
                    for (int i = 0; i < vs.Length; i++)
                    {
                        Vector3 p = w.MultiplyPoint3x4(vs[i]);
                        long c = Cell(p.x, p.z); int n; Leaves.TryGetValue(c, out n); Leaves[c] = n + 1;
                    }
                    meshes++; verts += vs.Length;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Burrow site: foliage scan failed: " + e.Message); }
            Plugin.Log.LogInfo("Burrow site: " + meshes + " foliage meshes scanned (" + verts + " leaf points), " + skipped + " could not be read (" + Clumps.Count + " judged by their size instead).");
        }

        // How many unreadable foliage clumps this point is well inside (their box shrunk by a fifth on each side).
        private static int InClumps(Vector3 p)
        {
            int n = 0;
            foreach (Bounds b in Clumps)
            {
                Vector3 e = b.extents * 0.8f;
                if (Mathf.Abs(p.x - b.center.x) < e.x && Mathf.Abs(p.z - b.center.z) < e.z && p.y < b.max.y && p.y > b.min.y - 1f) n++;
            }
            return n;
        }

        private static int LeavesNear(Vector3 p, float r)
        {
            int sum = 0, k = Mathf.CeilToInt(r);
            for (int dx = -k; dx <= k; dx++)
                for (int dz = -k; dz <= k; dz++)
                {
                    if ((dx * dx + dz * dz) > (r + 0.7f) * (r + 0.7f)) continue;
                    int n; if (Leaves.TryGetValue(Cell(p.x + dx, p.z + dz), out n)) sum += n;
                }
            return sum;
        }

        // Scores the node and 24 points round it (3, 5 and 7 m out); lowest score wins. Falls back to the node itself.
        // Burrows (made or planned) of the other trapdoor spiders: a new one keeps 8 m away from them.
        internal static bool Crowded(Vector3 p, SandSpiderAI self)
        {
            foreach (Trapdoor.TD td in Trapdoor.AllStates())
            {
                if (td == null || td.Spider == null || td.Spider == self || td.Spider.isEnemyDead) continue;
                if (td.HasHome && new Vector2(td.Home.x - p.x, td.Home.z - p.z).sqrMagnitude < 64f) return true;
                if (td.HasNode && new Vector2(td.Node.x - p.x, td.Node.z - p.z).sqrMagnitude < 64f) return true;
            }
            return false;
        }

        internal static Vector3 Best(Vector3 node, SandSpiderAI self)
        {
            Last = "the node itself";
            try
            {
                BuildGrid();
                StartOfRound sor = StartOfRound.Instance;
                int mask = sor.collidersAndRoomMaskAndDefault;
                Light sun = TimeOfDay.Instance != null ? TimeOfDay.Instance.sunDirect : null;
                Vector3 best = node; float bestScore = float.MaxValue; string bestWhy = "";
                float nodeScore = float.MaxValue;
                for (int ring = 0; ring <= 3; ring++)
                {
                    float rr = ring == 0 ? 0f : 1f + ring * 2f;
                    int count = ring == 0 ? 1 : 8;
                    for (int k = 0; k < count; k++)
                    {
                        float a = k * Mathf.PI / 4f + ring * 0.4f;
                        Vector3 c = node + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rr;
                        UnityEngine.AI.NavMeshHit nh;
                        if (!UnityEngine.AI.NavMesh.SamplePosition(c, out nh, 1.2f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                        Vector3 p = nh.position;
                        RaycastHit g;
                        if (!Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out g, 4f, mask, QueryTriggerInteraction.Ignore)) continue;
                        if (g.normal.y < 0.82f) continue; // too steep for a lid
                        int leaves = LeavesNear(g.point, TrapdoorBurrow.Radius + 0.8f);
                        int clumps = InClumps(g.point);
                        bool blocked = false; // a rock, tree or wall right next to it (the ground under it does not count)
                        foreach (Collider oc in Physics.OverlapSphere(g.point + Vector3.up * 0.9f, TrapdoorBurrow.Radius + 0.2f, mask, QueryTriggerInteraction.Ignore))
                            if (oc != null && oc != g.collider) { blocked = true; break; }
                        bool shade = sun != null && sun.enabled && Physics.Raycast(g.point + Vector3.up * 0.3f, -sun.transform.forward, 80f, mask, QueryTriggerInteraction.Ignore);
                        bool crowded = Crowded(g.point, self);
                        float score = leaves + clumps * 80f + (blocked ? 400f : 0f) + (shade ? 150f : 0f) + (crowded ? 1000f : 0f) + rr * 6f;
                        if (ring == 0) nodeScore = score;
                        if (score < bestScore)
                        {
                            bestScore = score; best = g.point;
                            bestWhy = (ring == 0 ? "the node itself" : rr.ToString("0") + " m from the node") + ": leaves " + leaves + (clumps > 0 ? ", in " + clumps + " bush clump(s)" : "") + (blocked ? ", cramped" : "") + (crowded ? ", next to another burrow" : "") + (shade ? ", shaded" : ", in the sun");
                        }
                    }
                }
                Last = bestWhy + (nodeScore < float.MaxValue && nodeScore != bestScore ? " (node scored " + nodeScore.ToString("0") + ")" : "");
                return best;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Burrow site choice failed: " + e.Message); return node; }
        }
    }

    // Guaranteed trapdoor spiders: when the host's game finishes generating a moon (the ship is still coming down), it places
    // TrapdoorMinimumPerMoon bunker spiders outdoors, each right on a burrow spot (hand-picked if the moon has them), so they
    // dig in before anyone is out. Their role is forced (not rolled from the network id) and the host tells every game
    // which spiders those are, so all games treat them as trapdoor spiders.
    internal static class TrapdoorMinimum
    {
        internal const string Name = "HungToDry.TdForce";
        internal static readonly HashSet<ulong> Forced = new HashSet<ulong>();

        internal static bool IsForced(SandSpiderAI s)
        {
            if (s == null || Forced.Count == 0) return false;
            Unity.Netcode.NetworkObject no = s.NetworkObject;
            return no != null && Forced.Contains(no.NetworkObjectId);
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try { ulong id; reader.ReadValueSafe(out id); Forced.Add(id); Plugin.Dbg("Guaranteed trapdoor spider: told that spider " + id + " is one."); }
            catch (Exception e) { Plugin.Log.LogWarning("Guaranteed trapdoor spider message failed: " + e.Message); }
        }

        private static void Send(ulong id)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(id);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Guaranteed trapdoor spider: could not send: " + e.Message); }
        }

        internal static void SendAllTo(ulong client)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null || Forced.Count == 0 || client == Unity.Netcode.NetworkManager.ServerClientId) return;
                foreach (ulong id in Forced)
                    using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                    {
                        w.WriteValueSafe(id);
                        nm.CustomMessagingManager.SendNamedMessage(Name, client, w);
                    }
                Plugin.Log.LogInfo("Guaranteed trapdoor spiders: told player (client " + client + ") which " + Forced.Count + " spider(s) are guaranteed ones.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Guaranteed trapdoor spider: could not send to a joiner: " + e.Message); }
        }

        private static int lastLevelKey = int.MinValue;
        internal static void RoundOver() { Forced.Clear(); lastLevelKey = int.MinValue; }

        // Host only, from the level-generation patch.
        internal static void PlaceAll()
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                StartOfRound sor = StartOfRound.Instance;
                if (nm == null || !nm.IsServer || sor == null || sor.currentLevel == null) return;
                int want = Plugin.TrapdoorMinimumPerMoon.Value;
                if (want <= 0 || !Plugin.TrapdoorEnabled.Value) return;
                // the level-generation message reaches the host twice (it sends it and gets it): place (and log) once per level
                int key = sor.randomMapSeed * 31 + sor.currentLevelID;
                if (key == lastLevelKey) return;
                lastLevelKey = key;
                if (!sor.currentLevel.spawnEnemiesAndScrap) { Plugin.Log.LogInfo("Guaranteed trapdoor spiders: none on " + sor.currentLevel.PlanetName + " (no monsters there)."); return; }
                if (TreePerch.WeatherStopsTrapdoors()) { Plugin.Log.LogInfo("Guaranteed trapdoor spiders: none today (weather)."); return; }
                EnemyType spiderType = null;
                foreach (EnemyType t in Resources.FindObjectsOfTypeAll<EnemyType>())
                    if (t != null && t.enemyPrefab != null && t.enemyPrefab.GetComponentInChildren<SandSpiderAI>() != null) { spiderType = t; break; }
                if (spiderType == null) { Plugin.Log.LogWarning("Guaranteed trapdoor spiders: no bunker spider type found."); return; }
                int have = 0;
                foreach (SandSpiderAI sp in UnityEngine.Object.FindObjectsOfType<SandSpiderAI>())
                    if (sp != null && !sp.isEnemyDead && Trapdoor.Applies(sp)) have++;
                List<Vector3> spots = Plugin.TrapdoorHandPickedSpots.Value ? BurrowSpots.ForCurrentMoon() : null;
                int placed = 0;
                for (int i = have; i < want; i++)
                {
                    Vector3 spot;
                    if (!PickSpot(spots, out spot)) { Plugin.Log.LogInfo("Guaranteed trapdoor spiders: no free burrow spot left after " + placed + "."); break; }
                    GameObject go = UnityEngine.Object.Instantiate(spiderType.enemyPrefab, spot, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                    Unity.Netcode.NetworkObject no = go.GetComponentInChildren<Unity.Netcode.NetworkObject>();
                    if (no == null) { UnityEngine.Object.Destroy(go); break; }
                    no.Spawn(true);
                    Forced.Add(no.NetworkObjectId);
                    Send(no.NetworkObjectId);
                    SandSpiderAI s = go.GetComponentInChildren<SandSpiderAI>();
                    if (s != null)
                    {
                        if (RoundManager.Instance != null && RoundManager.Instance.SpawnedEnemies != null) RoundManager.Instance.SpawnedEnemies.Add(s);
                        Trapdoor.TD td = Trapdoor.Get(s, true);
                        td.Node = spot; td.HasNode = true; td.M = Trapdoor.Mode.Walk; td.Since = Time.time; // already on its spot: it digs in at once
                        CocoonRunner.Run(DebugSpawn.MakeOutdoors(s));
                    }
                    placed++;
                    Plugin.Log.LogInfo("Guaranteed trapdoor spider " + (have + placed) + " of " + want + " placed at " + spot.ToString("F1") + (spots != null ? " (a hand-picked spot)." : " (an automatic spot)."));
                }
            }
            catch (Exception e) { Plugin.Log.LogError("Guaranteed trapdoor spiders failed: " + e); }
        }

        // A free spot: hand-picked list in random order, or a good spot near a random outdoor AI node 40 m+ from the ship.
        internal static bool PickSpot(List<Vector3> spots, out Vector3 spot)
        {
            spot = Vector3.zero;
            List<Vector3> cands = new List<Vector3>();
            if (spots != null && spots.Count > 0) cands.AddRange(spots);
            else
            {
                Vector3 ship = StartOfRound.Instance.elevatorTransform != null ? StartOfRound.Instance.elevatorTransform.position : Vector3.zero;
                GameObject[] nodes = GameObject.FindGameObjectsWithTag("OutsideAINode");
                for (int k = 0; k < 20 && nodes.Length > 0; k++)
                {
                    GameObject n = nodes[UnityEngine.Random.Range(0, nodes.Length)];
                    if (n == null || Vector3.Distance(n.transform.position, ship) < 40f) continue;
                    cands.Add(BurrowSite.Best(n.transform.position, null));
                }
            }
            for (int i = cands.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); Vector3 t = cands[i]; cands[i] = cands[j]; cands[j] = t; }
            foreach (Vector3 c in cands)
            {
                if (BurrowSite.Crowded(c, null)) continue;
                UnityEngine.AI.NavMeshHit nh;
                if (!UnityEngine.AI.NavMesh.SamplePosition(c, out nh, 2f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                spot = nh.position;
                return true;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(RoundManager), nameof(RoundManager.FinishGeneratingNewLevelClientRpc))]
    internal static class TrapdoorMinimumPatch
    {
        private static void Postfix()
        {
            try { CocoonRunner.Ensure(); } catch (Exception) { }   // insurance: the per-frame runner exists again if anything ever destroyed it
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return;
                TrapdoorMinimum.PlaceAll();
                AbandonedCocoons.PlaceAll();
                Jumper.PlaceAll();
            }
            catch (Exception e) { Plugin.Log.LogError("Guaranteed trapdoor spiders (level loaded) failed: " + e); }
        }
    }

    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.KillEnemy))]
    internal static class JumperDeathPatch
    {
        private static void Postfix(SandSpiderAI __instance) { Jumper.OnDeath(__instance); }
    }

    // A manticoil killed in flight stays in its flying animator state: the 'fall from the sky' clip loops on the ground and the body
    // tumbles for ever. Switching the flying flags off on every game makes it settle into the same still pose a grounded kill has.
    [HarmonyPatch(typeof(DoublewingAI), nameof(DoublewingAI.KillEnemy))]
    internal static class ManticoilDeathPatch
    {
        private static void Postfix(DoublewingAI __instance)
        {
            try
            {
                if (!Plugin.FixManticoilDeath.Value || __instance == null) return;
                if (__instance.bodyAnimator != null)
                {
                    __instance.bodyAnimator.SetBool("flying", false);
                    __instance.bodyAnimator.SetFloat("elevation", 0.02f);
                }
                if (__instance.creatureAnimator != null)
                {
                    __instance.creatureAnimator.SetBool("gliding", false);
                    __instance.creatureAnimator.SetBool("flapping", false);
                }
                if (__instance.flappingAudio != null) __instance.flappingAudio.Stop();
                __instance.StartCoroutine(Settle(__instance));
            }
            catch (Exception) { }
        }

        // The corpse's rigidbody keeps rolling and turning for ever (its velocity never dies down). Let it fall and land for a moment,
        // then stop it where it lies.
        private static System.Collections.IEnumerator Settle(DoublewingAI d)
        {
            yield return new WaitForSeconds(2.5f);
            try
            {
                if (d == null || d.birdRigidbody == null) yield break;
                Rigidbody rb = d.birdRigidbody;
                rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }
            catch (Exception) { }
        }
    }

    // Insurance for the mod's per-frame runner (a hidden object that survives scene changes): make sure it exists whenever the game starts a round manager.
    [HarmonyPatch(typeof(StartOfRound), "Start")]
    internal static class RunnerEnsureStartPatch
    {
        private static void Postfix() { try { CocoonRunner.Ensure(); } catch (Exception) { } }
    }

    // Hand-picked trapdoor burrow spots, per moon (by scene name). Shipped ones in trapdoor_spots.txt next to the mod; the
    // player's own (marked with the testing keys) in the config folder, which win for any moon they cover. One line per spot:
    // SceneName;x;y;z   (lines starting with # are comments). Only the host's file matters: it decides where its spiders dig,
    // and the burrow's position is sent to everyone as before.
    internal static class BurrowSpots
    {
        internal const string ShippedName = "trapdoor_spots.txt";
        internal const string UserName = "Militus.HungToDry.TrapdoorSpots.txt";
        private static Dictionary<string, List<Vector3>> shipped, user;
        private static readonly List<GameObject> markers = new List<GameObject>();
        private static string markersFor = null;
        private static Material markMat;

        private static string ShippedPath() { return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location), ShippedName); }
        private static string UserPath() { return System.IO.Path.Combine(BepInEx.Paths.ConfigPath, UserName); }

        private static Dictionary<string, List<Vector3>> Read(string path)
        {
            Dictionary<string, List<Vector3>> d = new Dictionary<string, List<Vector3>>();
            try
            {
                if (!System.IO.File.Exists(path)) return d;
                foreach (string raw in System.IO.File.ReadAllLines(path))
                {
                    string l = raw.Trim();
                    if (l.Length == 0 || l.StartsWith("#")) continue;
                    string[] f = l.Split(';');
                    float x, y, z;
                    if (f.Length < 4
                        || !float.TryParse(f[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x)
                        || !float.TryParse(f[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out y)
                        || !float.TryParse(f[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out z)) continue;
                    List<Vector3> list;
                    if (!d.TryGetValue(f[0], out list)) { list = new List<Vector3>(); d[f[0]] = list; }
                    list.Add(new Vector3(x, y, z));
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Burrow spots: could not read " + path + ": " + e.Message); }
            return d;
        }

        private static void Load()
        {
            if (shipped != null) return;
            shipped = Read(ShippedPath());
            user = Read(UserPath());
            int a = 0, b = 0; foreach (var l in shipped.Values) a += l.Count; foreach (var l in user.Values) b += l.Count;
            Plugin.Log.LogInfo("Burrow spots: " + a + " hand-picked spot(s) on " + shipped.Count + " moon(s) shipped with the mod, " + b + " of your own on " + user.Count + " moon(s).");
        }

        private static void Save()
        {
            try
            {
                List<string> lines = new List<string> { "# Hung to Dry: hand-picked trapdoor burrow spots (SceneName;x;y;z). Mark/remove them in game with the testing keys." };
                foreach (KeyValuePair<string, List<Vector3>> kv in user)
                    foreach (Vector3 v in kv.Value)
                        lines.Add(kv.Key + ";" + v.x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ";" + v.y.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ";" + v.z.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
                System.IO.File.WriteAllLines(UserPath(), lines.ToArray());
            }
            catch (Exception e) { Plugin.Log.LogWarning("Burrow spots: could not save: " + e.Message); }
        }

        internal static string MoonKey()
        {
            StartOfRound sor = StartOfRound.Instance;
            return sor != null && sor.currentLevel != null ? sor.currentLevel.sceneName : null;
        }

        internal static List<Vector3> ForCurrentMoon()
        {
            Load();
            string k = MoonKey();
            if (k == null) return null;
            List<Vector3> l;
            if (user.TryGetValue(k, out l) && l.Count > 0) return l;
            if (shipped.TryGetValue(k, out l) && l.Count > 0) return l;
            return null;
        }

        // A free spot (8 m from other trapdoor spiders' burrows and planned spots) the spider can walk to; random order.
        internal static bool PickFree(SandSpiderAI s, List<Vector3> spots, out Vector3 spot)
        {
            spot = Vector3.zero;
            List<Vector3> order = new List<Vector3>(spots);
            for (int i = order.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); Vector3 t = order[i]; order[i] = order[j]; order[j] = t; }
            foreach (Vector3 c in order)
            {
                if (BurrowSite.Crowded(c, s)) continue;
                UnityEngine.AI.NavMeshHit nh;
                if (!UnityEngine.AI.NavMesh.SamplePosition(c, out nh, 2f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (!s.SetDestinationToPosition(nh.position, true)) continue;
                spot = nh.position;
                return true;
            }
            return false;
        }

        internal static void MarkHere()
        {
            Load();
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            string k = MoonKey();
            if (me == null || k == null || StartOfRound.Instance.inShipPhase || me.isPlayerDead) { Tip("Land on a moon first."); return; }
            if (me.isInsideFactory || me.isInHangarShipRoom) { Tip("Burrow spots go outdoors, not inside the facility or the ship."); return; }
            UnityEngine.AI.NavMeshHit nh;
            if (!UnityEngine.AI.NavMesh.SamplePosition(me.transform.position, out nh, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) { Tip("Not walkable ground here (no nav mesh): a spider could not get here."); return; }
            List<Vector3> l;
            if (!user.TryGetValue(k, out l))
            {
                l = new List<Vector3>();
                List<Vector3> sh;
                if (shipped.TryGetValue(k, out sh)) l.AddRange(sh); // start from the shipped spots, so marking adds to them
                user[k] = l;
            }
            foreach (Vector3 v in l)
                if (new Vector2(v.x - nh.position.x, v.z - nh.position.z).sqrMagnitude < 4f) { Tip("There is already a spot within 2 m."); return; }
            l.Add(nh.position);
            Save();
            markersFor = null;
            Plugin.Log.LogInfo("Burrow spots: marked a spot on " + k + " at " + nh.position.ToString("F2") + " (" + l.Count + " on this moon).");
            Tip("Burrow spot " + l.Count + " marked on this moon.");
        }

        internal static void RemoveNearest()
        {
            Load();
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            string k = MoonKey();
            if (me == null || k == null) return;
            List<Vector3> l;
            if (!user.TryGetValue(k, out l))
            {
                List<Vector3> sh;
                if (!shipped.TryGetValue(k, out sh) || sh.Count == 0) { Tip("No spots on this moon."); return; }
                l = new List<Vector3>(sh); user[k] = l;
            }
            int best = -1; float bd = 16f;
            for (int i = 0; i < l.Count; i++)
            {
                float d = (l[i] - me.transform.position).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            if (best < 0) { Tip("No spot within 4 m."); return; }
            Vector3 gone = l[best];
            l.RemoveAt(best);
            Save();
            markersFor = null;
            Plugin.Log.LogInfo("Burrow spots: removed the spot at " + gone.ToString("F2") + " on " + k + " (" + l.Count + " left on this moon).");
            Tip("Burrow spot removed (" + l.Count + " left on this moon).");
        }

        private static void Tip(string body)
        {
            try { if (HUDManager.Instance != null) HUDManager.Instance.DisplayTip("Burrow spots", body); } catch (Exception) { }
        }

        // Green discs (burrow size) with a pole at every spot of this moon, only while the testing keys are on.
        internal static void Tick()
        {
            try
            {
                bool show = Plugin.EnableDebugSpawn.Value && StartOfRound.Instance != null && !StartOfRound.Instance.inShipPhase && StartOfRound.Instance.shipHasLanded;
                string want = show ? MoonKey() : null;
                if (want == markersFor && (want == null || markers.Count == 0 || markers[0] != null)) return;
                Clear();
                markersFor = want;
                if (want == null) return;
                List<Vector3> l = ForCurrentMoon();
                if (l == null) return;
                if (markMat == null)
                {
                    Shader sh = Shader.Find("HDRP/Unlit");
                    if (sh == null) return;
                    markMat = new Material(sh);
                    Color c = new Color(0.2f, 1f, 0.3f, 1f);
                    if (markMat.HasProperty("_UnlitColor")) markMat.SetColor("_UnlitColor", c);
                    markMat.color = c;
                }
                for (int i = 0; i < l.Count; i++)
                {
                    GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    UnityEngine.Object.Destroy(disc.GetComponent<Collider>());
                    disc.name = "HungToDry_BurrowSpot_" + (i + 1);
                    disc.transform.position = l[i] + Vector3.up * 0.03f;
                    disc.transform.localScale = new Vector3(TrapdoorBurrow.Radius * 2f, 0.02f, TrapdoorBurrow.Radius * 2f);
                    disc.GetComponent<Renderer>().sharedMaterial = markMat;
                    GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    UnityEngine.Object.Destroy(pole.GetComponent<Collider>());
                    pole.transform.SetParent(disc.transform, false);
                    pole.transform.localScale = new Vector3(0.04f / (TrapdoorBurrow.Radius * 2f), 1.5f / 0.02f, 0.04f / (TrapdoorBurrow.Radius * 2f));
                    pole.transform.localPosition = new Vector3(0f, 1.5f / 0.02f, 0f);
                    pole.GetComponent<Renderer>().sharedMaterial = markMat;
                    markers.Add(disc);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Burrow spots: markers failed: " + e.Message); markersFor = "error"; }
        }

        private static void Clear()
        {
            foreach (GameObject g in markers) if (g != null) UnityEngine.Object.Destroy(g);
            markers.Clear();
        }
    }

    // the burrow model (made in Blender, models\burrow\build_burrow.py), read from trapdoor_burrow.obj next to the mod's
    // DLL. A small OBJ reader: positions, normals, one part per "o", one submesh per "usemtl". Mirrored on X (OBJ is
    // right-handed, Unity left-handed), so the triangle order is reversed too. Read once; no file = the code burrow.
    internal static class BurrowModel
    {
        internal sealed class P { public List<Vector3> V = new List<Vector3>(); public List<Vector3> N = new List<Vector3>(); public List<List<int>> Subs = new List<List<int>>(); public List<string> Mats = new List<string>(); }
        private static Dictionary<string, P> parts;
        private static bool tried;
        internal const string FileName = "trapdoor_burrow.obj";

        internal static bool Ready() { Load(); return parts != null && parts.ContainsKey("Burrow_Lid") && parts.ContainsKey("Burrow_Rim"); }
        internal static bool Has(string name) { Load(); return parts != null && parts.ContainsKey(name); }
        internal static IEnumerable<string> Names(string prefix) { Load(); if (parts != null) foreach (string k in parts.Keys) if (k.StartsWith(prefix)) yield return k; }

        private static void Load()
        {
            if (tried) return;
            tried = true;
            string path = "?";
            try
            {
                path = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(typeof(Plugin).Assembly.Location), FileName);
                if (!System.IO.File.Exists(path)) { Plugin.Log.LogInfo("Trapdoor burrow model: no " + FileName + " next to the mod; using the burrow made in code."); return; }
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                var pos = new List<Vector3>(); var nrm = new List<Vector3>();
                var res = new Dictionary<string, P>();
                P cur = null; Dictionary<long, int> map = null; List<int> sub = null;
                foreach (string raw in System.IO.File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.Length < 2 || line[0] == '#') continue;
                    string[] w = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    switch (w[0])
                    {
                        case "v": pos.Add(new Vector3(-float.Parse(w[1], ci), float.Parse(w[2], ci), float.Parse(w[3], ci))); break;
                        case "vn": nrm.Add(new Vector3(-float.Parse(w[1], ci), float.Parse(w[2], ci), float.Parse(w[3], ci))); break;
                        case "o": cur = new P(); res[w[1]] = cur; map = new Dictionary<long, int>(); sub = null; break;
                        case "usemtl": if (cur != null) { sub = new List<int>(); cur.Subs.Add(sub); cur.Mats.Add(w.Length > 1 ? w[1] : ""); } break;
                        case "f":
                        {
                            if (cur == null) break;
                            if (sub == null) { sub = new List<int>(); cur.Subs.Add(sub); cur.Mats.Add(""); }
                            int[] ids = new int[w.Length - 1];
                            for (int k = 1; k < w.Length; k++)
                            {
                                string[] t = w[k].Split('/');
                                int vi = int.Parse(t[0], ci) - 1;
                                int ni = t.Length > 2 && t[2].Length > 0 ? int.Parse(t[2], ci) - 1 : -1;
                                long key = vi * 1000003L + ni;
                                int id;
                                if (!map.TryGetValue(key, out id))
                                {
                                    id = cur.V.Count; map[key] = id;
                                    cur.V.Add(pos[vi]); cur.N.Add(ni >= 0 ? nrm[ni] : Vector3.up);
                                }
                                ids[k - 1] = id;
                            }
                            for (int k = 1; k + 1 < ids.Length; k++) { sub.Add(ids[0]); sub.Add(ids[k + 1]); sub.Add(ids[k]); } // mirrored: reverse
                            break;
                        }
                    }
                }
                parts = res;
                int verts = 0; foreach (P q in res.Values) verts += q.V.Count;
                Plugin.Log.LogInfo("Trapdoor burrow model: loaded " + FileName + " (" + res.Count + " parts: " + string.Join(", ", new List<string>(res.Keys).ToArray()) + "; " + verts + " vertices).");
            }
            catch (Exception e) { parts = null; Plugin.Log.LogWarning("Trapdoor burrow model: could not read " + path + " (" + e.Message + "); using the burrow made in code."); }
        }

        // A fresh mesh of one part. warp moves each vertex (e.g. to fit a slope), uv gives its texture coordinate.
        internal static Mesh Build(string name, Func<Vector3, Vector3> warp, Func<Vector3, Vector2> uv)
        {
            P q = parts[name];
            Vector3[] v = new Vector3[q.V.Count]; Vector2[] t = new Vector2[q.V.Count];
            for (int i = 0; i < v.Length; i++) { v[i] = warp != null ? warp(q.V[i]) : q.V[i]; t[i] = uv != null ? uv(q.V[i]) : Vector2.zero; }
            Mesh m = new Mesh { name = "HungToDry_" + name };
            m.vertices = v; m.normals = q.N.ToArray(); m.uv = t;
            m.subMeshCount = q.Subs.Count;
            for (int i = 0; i < q.Subs.Count; i++) m.SetTriangles(q.Subs[i], i);
            m.RecalculateBounds();
            return m;
        }

        internal static string MatOf(string name, int sub) { P q = parts[name]; return sub < q.Mats.Count ? q.Mats[sub] : ""; }
        internal static int SubCount(string name) { return parts[name].Subs.Count; }

        // The lid's hinge: middle of its edge on the -Z side.
        internal static Vector3 Hinge()
        {
            P q = parts["Burrow_Lid"];
            float minZ = float.MaxValue; foreach (Vector3 p in q.V) if (p.z < minZ) minZ = p.z;
            return new Vector3(0f, 0.02f, minZ);
        }
    }

    internal static class TrapdoorBurrow
    {
        internal class B
        {
            public GameObject Root; public Transform Lid; public Vector3 Pos;
            public float Angle, Depth, LastTick, SurfacedAt = -1f, BornAt; public bool Burst;
            // lid follows the spider (1.11.0): the lid's middle in hinge space (its free edge is about twice as far out), the
            // depth last frame, until when the spider counts as sinking, and the leg that pulls the lid shut (-1 = none yet).
            public Vector3 LidMid; public float PrevDepth, SinkUntil; public bool Pull; public int PullLeg = -1;
            public ulong Spider; // the spider this burrow belongs to (network id)
        }

        // Lid follows the spider: at these depths the lid starts to lift (the spider's back reaches it) and is fully open.
        internal static void LidDepths(float max, out float start, out float full)
        {
            start = Mathf.Max(0.2f, Mathf.Min(max - 0.05f, 1.1f));
            full = Mathf.Min(0.45f, start * 0.5f);
        }

        // Which way is 'away from the lid's hinge' (flat, unit), for the spider's burrow: the spider comes up facing that way, so
        // its back is toward the lid and the lid rests on it.
        internal static bool AwayFromHinge(SandSpiderAI s, out Vector3 away)
        {
            away = Vector3.forward;
            B b;
            if (s == null || !BySpider.TryGetValue(s.GetInstanceID(), out b) || b == null || b.Root == null || b.Lid == null) return false;
            Vector3 d = b.Pos - b.Lid.position; d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return false;
            away = d.normalized;
            return true;
        }

        // Every game: where the leg that pulls the lid shut should reach right now (the lid's free edge), if it is pulling.
        internal static bool PullPoint(SandSpiderAI s, out Vector3 edge, out B burrow)
        {
            edge = Vector3.zero; burrow = null;
            if (s == null || !Plugin.TrapdoorLidFollows.Value) return false;
            B b;
            if (!BySpider.TryGetValue(s.GetInstanceID(), out b) || b == null || b.Root == null || b.Lid == null || !b.Pull) return false;
            Vector3 m = b.LidMid;
            edge = b.Lid.TransformPoint(new Vector3(m.x * 1.8f, m.y, m.z * 1.8f));
            burrow = b;
            return true;
        }
        private static readonly Dictionary<int, B> BySpider = new Dictionary<int, B>();
        // Round over: remove every burrow. They live in the game's permanent scene (not the moon's), so without this one
        // could still be standing when the ship lands on the next moon (combined10, review: seen still there in orbit).
        internal static void PruneGone()
        {
            int n = 0;
            foreach (B b in All) if (b != null && b.Root != null) { UnityEngine.Object.Destroy(b.Root); n++; }
            All.Clear(); BySpider.Clear(); FirstSeen.Clear();
            if (n > 0) Plugin.Dbg("Round over: removed " + n + " trapdoor burrow(s).");
        }
        private static readonly Dictionary<int, float> FirstSeen = new Dictionary<int, float>();

        // ---- the owner's burrow spot, sent to every game so they all build it in the same place ----
        internal const string PlaceName = "HungToDry.TdBurrow";
        private static void SendPlace(ulong spider, Vector3 at)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || nm.CustomMessagingManager == null || !nm.IsListening) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(spider); w.WriteValueSafe(at);
                    if (nm.IsServer) nm.CustomMessagingManager.SendNamedMessageToAll(PlaceName, w);
                    else nm.CustomMessagingManager.SendNamedMessage(PlaceName, Unity.Netcode.NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Trapdoor burrow message failed: " + e.Message); }
        }

        internal static void OnPlace(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong spider; Vector3 at;
                reader.ReadValueSafe(out spider); reader.ReadValueSafe(out at);
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm != null && nm.IsServer && sender != Unity.Netcode.NetworkManager.ServerClientId) { SendPlace(spider, at); return; }
                Unity.Netcode.NetworkObject no;
                if (nm == null || nm.SpawnManager == null || !nm.SpawnManager.SpawnedObjects.TryGetValue(spider, out no) || no == null) return;
                SandSpiderAI s = no.GetComponentInChildren<SandSpiderAI>();
                if (s == null || s.IsOwner) return;
                // Put this game's copy of the spider exactly where the owner has it (the game skips the last small move).
                s.serverPosition = at; s.meshContainerServerPosition = at;
                int id = s.GetInstanceID();
                B b;
                if (BySpider.TryGetValue(id, out b) && b != null && b.Root != null)
                {
                    if (new Vector2(b.Pos.x - at.x, b.Pos.z - at.z).magnitude < 0.25f) return;
                    UnityEngine.Object.Destroy(b.Root); All.Remove(b);
                    Plugin.Log.LogInfo("Trapdoor burrow: moved this game's burrow to where the spider's owner has it.");
                }
                B nb = Create(s, at);
                if (nb != null) { BySpider[id] = nb; nb.Depth = Trapdoor.DepthOf(s); nb.LastTick = Time.time; }
            }
            catch (Exception e) { Plugin.Log.LogError("Trapdoor burrow message read failed: " + e); }
        }
        private static readonly List<B> All = new List<B>();
        private static Material blackMat, silkMat, brownMat, lineMat;

        // A thin flat silk strand on the ground, from radius r0 out to r1 along angle a (sloping slightly down at the end).
        private static Mesh Strand(float a, float r0, float r1, float width)
        {
            Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), side = new Vector3(-d.z, 0f, d.x) * (width * 0.5f);
            Vector3 p0 = d * r0 + Vector3.up * 0.035f, p1 = d * r1 + Vector3.up * -0.02f;
            Mesh m = new Mesh();
            // Tapers to a third of its width at the far end: plain near the lid, faint out at the reach.
            m.vertices = new[] { p0 - side, p0 + side, p1 - side * 0.35f, p1 + side * 0.35f };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.RecalculateNormals(); FixUp(m); m.RecalculateBounds();
            return m;
        }
        private static bool silkSearched;
        internal const float Radius = 1.05f, OpenAngle = 115f; // was 0.75 (user: bigger burrow)

        // Called every frame for a trapdoor spider, on every game, with how deep it is right now.
        internal static void Tick(SandSpiderAI s, float depth, bool remote = false, bool mayMove = true)
        {
            try
            {
                if (s == null) return;
                int id = s.GetInstanceID();
                B b; BySpider.TryGetValue(id, out b);
                if (b != null && b.Root == null) { BySpider.Remove(id); b = null; }
                if (remote && depth > 0.01f && !FirstSeen.ContainsKey(id)) FirstSeen[id] = Time.time;
                if (remote && depth <= 0.01f) FirstSeen.Remove(id);
                float seen;
                bool mayGuess = !remote || (FirstSeen.TryGetValue(id, out seen) && Time.time - seen > 2f); // the owner's message normally comes first
                if (depth > (remote ? 0.5f : 0.01f) && (b != null || mayGuess))
                {
                    Vector3 here = s.transform.position;
                    // A burrow is only ever moved by the owner while the spider digs in; a sunk spider that is somehow
                    // walking (or a joiner's guess) never leaves a trail of burrows behind it.
                    if (b == null || (!remote && mayMove && new Vector2(b.Pos.x - here.x, b.Pos.z - here.z).magnitude > 2f))
                    {
                        b = Create(s, here);
                        if (b == null) return;
                        BySpider[id] = b;
                    }
                }
                if (b == null) return;
                b.Depth = Mathf.Max(0f, depth); b.LastTick = Time.time;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Trapdoor burrow tick failed: " + e.Message); }
        }

        // Every frame from the plugin: open and close the lids, tidy up old burrows.
        internal static void TickAll()
        {
            if (All.Count == 0) return;
            float dt = Time.deltaTime, max = Plugin.TrapdoorDepth.Value;
            for (int i = All.Count - 1; i >= 0; i--)
            {
                B b = All[i];
                try
                {
                    if (b.Root == null) { All.RemoveAt(i); continue; }
                    float depth = Time.time - b.LastTick > 0.5f ? 0f : b.Depth;
                    bool lidHeld = b.Spider != 0UL && MaskCorpse.LidHeld(b.Spider); // a snatched Masked is being drawn down: the lid stays open
                    bool waiting = depth >= max - 0.05f;
                    bool moving = depth > 0.01f && !waiting;
                    float target, speed;
                    if (Plugin.TrapdoorLidFollows.Value)
                    {
                        // The lid rests on the spider's back: shut until its back reaches the lid, then open as far as it is out.
                        float start, full; LidDepths(max, out start, out full);
                        if (depth > b.PrevDepth + 0.0005f && depth > 0.01f) b.SinkUntil = Time.time + 0.3f;
                        b.PrevDepth = depth;
                        bool sinking = Time.time < b.SinkUntil;
                        if (waiting) { b.SurfacedAt = -1f; b.Burst = true; }
                        if (depth > 0.01f)
                        {
                            b.SurfacedAt = -1f;
                            float lidDepth = lidHeld ? Mathf.Min(depth, full) : Mathf.Max(0f, depth - (b.Spider != 0UL ? MaskCorpse.LidOffset(b.Spider, max, start) : 0f));
                            float f = Mathf.Clamp01((start - lidDepth) / Mathf.Max(0.05f, start - full));
                            target = OpenAngle * Mathf.SmoothStep(0f, 1f, f);
                        }
                        else
                        {
                            // right out of its hole (chasing): the lid stays open a moment, then falls shut
                            if (b.SurfacedAt < 0f) b.SurfacedAt = Time.time;
                            target = Time.time - b.SurfacedAt < 3f ? OpenAngle : 0f;
                        }
                        // sinking with the lid partly open: a front leg reaches up to the lid's edge and pulls it down
                        // late lid (a snatched Masked): the spider is already at the bottom, a leg reaches up and shuts the lid, sinking or not
                        bool lateLid = b.Spider != 0UL && MaskCorpse.LidOffset(b.Spider, max, start) > 0f;
                        bool pull = (sinking || lateLid) && depth > 0.01f && b.Angle > 1f && b.Angle < 80f && (!lateLid || depth >= max - 0.45f);
                        if (!pull && b.Pull) b.PullLeg = -1;
                        b.Pull = pull;
                        speed = target > b.Angle ? (b.Burst && target > 40f ? 700f : 300f) : (pull ? 220f : 300f);
                        if (target > b.Angle && b.Angle < 5f && b.Burst && target > 40f) { Trapdoor.Puff(b.Pos); b.Burst = false; } // a peek is not a burst
                    }
                    else
                    {
                        b.Pull = false;
                        if (waiting) { target = 0f; b.SurfacedAt = -1f; b.Burst = true; }
                        else if (moving) { target = OpenAngle; b.SurfacedAt = -1f; }
                        else
                        {
                            if (b.SurfacedAt < 0f) b.SurfacedAt = Time.time;
                            target = Time.time - b.SurfacedAt < 3f ? OpenAngle : 0f;
                        }
                        if (target > b.Angle && b.Angle < 5f && b.Burst) { Trapdoor.Puff(b.Pos); b.Burst = false; }
                        speed = target > b.Angle ? 700f : 160f;
                    }
                    b.Angle = Mathf.MoveTowards(b.Angle, target, speed * dt);
                    if (b.Lid != null) b.Lid.localRotation = Quaternion.Euler(-b.Angle, 0f, 0f);
                    bool owned = false;
                    foreach (B o in BySpider.Values) if (o == b) { owned = true; break; }
                    if (b.SurfacedAt > 0f && b.Angle < 0.5f && Time.time - b.SurfacedAt > (owned ? 60f : 30f) && Time.time - b.BornAt > 10f)
                    {
                        UnityEngine.Object.Destroy(b.Root); All.RemoveAt(i);
                        Plugin.Dbg("Trapdoor burrow at " + b.Pos.ToString("F1") + " filled in (the spider moved on).");
                    }
                }
                catch (Exception e) { All.RemoveAt(i); Plugin.Log.LogWarning("Trapdoor burrow update failed: " + e.Message); }
            }
        }

        private static B Create(SandSpiderAI s, Vector3 at)
        {
            RaycastHit hit;
            if (!Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out hit, 10f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
            { Plugin.Log.LogWarning("Trapdoor burrow: no ground found under the spider at " + at.ToString("F1") + "."); return null; }
            int seed = unchecked(Mathf.RoundToInt(hit.point.x * 10f) * 73856093 ^ Mathf.RoundToInt(hit.point.z * 10f) * 19349663);
            System.Random rnd = new System.Random(seed);
            // Lift: the highest bump round the rim, measured from the ground's own slope (the burrow is tilted to it), so
            // a burrow on a hillside is not raised by the slope itself (td14; before it took the highest point).
            Vector3 nrm = hit.normal.y > 0.5f ? hit.normal : Vector3.up;
            float lift = 0f;
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                Vector3 e = hit.point + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Radius * 1.1f);
                RaycastHit eh;
                if (Physics.Raycast(e + Vector3.up * 2f, Vector3.down, out eh, 4f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore))
                    lift = Mathf.Max(lift, Vector3.Dot(eh.point - hit.point, nrm));
            }
            lift = Mathf.Min(lift, 0.25f);
            Material ground = Earth(GroundMaterial(hit, s));
            Renderer groundR = hit.collider != null ? (hit.collider.GetComponent<Renderer>() ?? hit.collider.GetComponentInParent<Renderer>()) : null;
            PartLayers = groundR != null ? groundR.renderingLayerMask : 0u;
            Material black = Plain(s, ref blackMat, new Color(0.015f, 0.012f, 0.01f));
            Material silk = Silk(s);

            GameObject root = new GameObject("HungToDry_TrapdoorBurrow");
            Vector3 n = hit.normal.y > 0.5f ? hit.normal : Vector3.up;
            root.transform.position = hit.point + n * (lift + 0.03f);
            root.transform.rotation = Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, (float)rnd.NextDouble() * 360f, 0f);
            // the ground's own texture laid flat by world position. Copying the ground mesh's texture coordinates
            // (GroundUv) gave an almost plain lid: on Experimentation they are stretched (u barely moves over 34 m).
            UvF = Planar(ground, root.transform);
            float ph1 = (float)rnd.NextDouble() * 6.28f, ph2 = (float)rnd.NextDouble() * 6.28f;
            Func<float, float> rad = a => Radius * (1f + 0.05f * Mathf.Sin(3f * a + ph1) + 0.03f * Mathf.Sin(7f * a + ph2));

            bool model = Plugin.TrapdoorBurrowModel.Value && BurrowModel.Ready();
            Part(root.transform, "Hole", Annulus(rad, 0f, 0.97f, 0.012f, 0.012f), black, false);
            if (model)
            {
                // the model's earth rim; its outer edge is lowered by the ground's bumps (lift) so it meets the ground.
                float lf = lift;
                Part(root.transform, "Rim", BurrowModel.Build("Burrow_Rim",
                    p => { float rr = new Vector2(p.x, p.z).magnitude / Radius; return new Vector3(p.x, p.y - lf * Mathf.Clamp01((rr - 0.97f) / 0.43f), p.z); },
                    p => UV(p.x, p.z)), ground, true);
            }
            else Part(root.transform, "Lip", Annulus(rad, 0.97f, 1.4f, 0.03f, -0.08f - lift), ground, true);
            Part(root.transform, "Silk", Annulus(rad, 0.975f, 1.025f, 0.036f, 0.034f), silk, false); // a thin silk seam (was a wide pale ring)
            // Silk trip-lines fanning out to the reach: the trigger, and a warning for sharp-eyed players.
            Material line = Plain(s, ref lineMat, new Color(0.6f, 0.58f, 0.53f));
            float reach = Plugin.TrapdoorReachMeters.Value;
            for (int k = 0; k < 7; k++)
            {
                float a = (k + (float)rnd.NextDouble() * 0.8f) * Mathf.PI * 2f / 7f;
                float len = reach * (0.75f + (float)rnd.NextDouble() * 0.25f); // longer lines (were 0.6-1.0 of the reach)
                Part(root.transform, "TripLine", Strand(a, rad(a) * 1.0f, Mathf.Max(len, rad(a) + 0.6f), 0.012f), line, false);
            }

            GameObject hinge = new GameObject("LidHinge");
            hinge.transform.SetParent(root.transform, false);
            if (model)
            {
                Vector3 hp = BurrowModel.Hinge();
                hinge.transform.localPosition = hp;
                GameObject lidM = Part(hinge.transform, "Lid", BurrowModel.Build("Burrow_Lid", null, p => UV(p.x, p.z)), ground, true);
                lidM.transform.localPosition = -hp;
                Renderer lmr = lidM.GetComponent<Renderer>();
                if (lmr != null)
                {
                    // Earth on both sides: the web material is mostly see-through, so with it on the underside the open lid
                    // (you see its underside then) looked as if it had vanished. A thin web layer sits just under it instead.
                    Material[] ms = new Material[BurrowModel.SubCount("Burrow_Lid")];
                    for (int i = 0; i < ms.Length; i++) ms[i] = ground;
                    lmr.sharedMaterials = ms;
                    Part(lidM.transform, "LidSilk", Annulus(rad, 0f, 0.95f, -0.006f, -0.006f, true), silk, false);
                    // a few of the game's webs under the lid (seen when it stands open)
                    if (Plugin.TrapdoorBurrowWebs.Value)
                    {
                        Mesh wm = WebMesh(s);
                        if (wm != null && silk != null)
                        {
                            Web(lidM.transform, wm, silk, new Vector3(0f, -0.03f, 0f), Vector3.down, 0.95f, rnd.Next(360));
                            Web(lidM.transform, wm, silk, new Vector3(0.55f, -0.03f, 0.25f), Vector3.down, 0.6f, rnd.Next(360));
                            Web(lidM.transform, wm, silk, new Vector3(-0.5f, -0.03f, -0.3f), Vector3.down, 0.55f, rnd.Next(360));
                        }
                    }
                }
                // Underground: the tunnel, its silk lining and roots (seen by a buried victim; the ground hides them from above).
                Material deep = Deep(ground);
                Func<Vector3, Vector2> wallUv = p => new Vector2(Mathf.Atan2(p.z, p.x) * Radius / 3.5f, p.y / 3.5f);
                if (BurrowModel.Has("Burrow_Tunnel")) Part(root.transform, "Tunnel", BurrowModel.Build("Burrow_Tunnel", null, wallUv), deep, false);
                if (BurrowModel.Has("Burrow_Silk"))
                {
                    // funnel-web look (user, 27 Nov): a solid, milky silk lining over the whole burrow, with the game's real web
                    // strands just in front of it (the web material alone is mostly see-through, so the dirt showed through).
                    Mesh silkMesh = BurrowModel.Build("Burrow_Silk", null, wallUv);
                    Part(root.transform, "TunnelSilk", silkMesh, DenseSilk(ground), false);
                    // two layers of strands well in front of it (user: at 0.97 it read as a plain white bowl; the gaps let the
                    // strands show against the lining behind them)
                    GameObject strands = Part(root.transform, "TunnelSilkWeb", silkMesh, TunnelSilk(silk), false);
                    strands.transform.localScale = new Vector3(0.88f, 1f, 0.88f);
                    GameObject strands2 = Part(root.transform, "TunnelSilkWeb2", silkMesh, TunnelSilk(silk), false);
                    strands2.transform.localScale = new Vector3(0.79f, 0.97f, 0.79f);
                    strands2.transform.localRotation = Quaternion.Euler(0f, 37f, 0f); // offset, so the two strand patterns do not line up
                }
                foreach (string rn in new List<string>(BurrowModel.Names("Burrow_Root")))
                    Part(root.transform, rn, BurrowModel.Build(rn, null, wallUv), deep, false);
                if (Plugin.TrapdoorBurrowWebs.Value) TunnelWebs(root.transform, s, silk, rnd);
            }
            else
            {
                hinge.transform.localPosition = new Vector3(0f, 0.02f, -Radius);
                GameObject lid = Part(hinge.transform, "Lid", Lid(rad, 0.045f, 0.02f), ground, true);
                lid.transform.localPosition = new Vector3(0f, 0f, Radius);
                Renderer lr = lid.GetComponent<Renderer>();
                if (lr != null) lr.sharedMaterials = new[] { ground, ground };
                // Silk lining under the lid: real web strands just below its earth underside.
                Part(lid.transform, "LidSilk", Annulus(rad, 0f, 0.95f, -0.006f, -0.006f, true), silk, false);
            }
            UvF = null; PartLayers = 0u;

            Vector3 lidMid = model ? -BurrowModel.Hinge() : new Vector3(0f, 0f, Radius);
            B b = new B { Root = root, Lid = hinge.transform, Pos = hit.point, BornAt = Time.time, LastTick = Time.time, Burst = false, LidMid = new Vector3(lidMid.x, 0.02f, lidMid.z), Spider = s != null ? s.NetworkObjectId : 0UL };
            All.Add(b);
            if (s.IsOwner && s.NetworkObject != null) SendPlace(s.NetworkObjectId, at);
            Plugin.Log.LogInfo("Trapdoor burrow made at " + hit.point.ToString("F1") + (model ? " from the model" : " in code") + " (lid: " + (ground != null ? ground.name : "none") + ", silk: " + (silk != null ? silk.name : "none") + ", ground: " + (hit.collider != null ? hit.collider.name : "?") + ", texture laid flat: " + lastUvOk + ").");
            return b;
        }

        // The game's own spider-web mesh (the trap web a bunker spider lays), used as scenery only: no collider, no trigger.
        private static Mesh webMesh; private static bool webMeshSearched;
        private static Mesh WebMesh(SandSpiderAI s)
        {
            if (!webMeshSearched)
            {
                webMeshSearched = true;
                try
                {
                    GameObject web = s != null ? s.webTrapPrefab : null;
                    MeshFilter mf = web != null ? web.GetComponentInChildren<MeshFilter>(true) : null;
                    if (mf != null && mf.sharedMesh != null) webMesh = mf.sharedMesh;
                    if (webMesh == null && web != null)
                    {
                        SkinnedMeshRenderer sk = web.GetComponentInChildren<SkinnedMeshRenderer>(true);
                        if (sk != null && sk.sharedMesh != null) webMesh = sk.sharedMesh;
                    }
                    if (webMesh == null && web != null)
                    {
                        string what = "";
                        foreach (Component c in web.GetComponentsInChildren<Component>(true)) if (c != null) what += c.gameObject.name + ":" + c.GetType().Name + " ";
                        Plugin.Log.LogInfo("Trapdoor burrow: the web prefab holds " + what);
                    }
                }
                catch (Exception) { }
                Plugin.Log.LogInfo("Trapdoor burrow: web mesh " + (webMesh != null ? "'" + webMesh.name + "' size " + webMesh.bounds.size.ToString("F2") : "not found, no webs inside the burrow"));
            }
            return webMesh;
        }

        // One decorative web: flat on a plane whose normal is `normal`, about `diameter` metres across, turned by `roll`
        // degrees. Drawn from both sides (the web material may cull one).
        private static void Web(Transform parent, Mesh m, Material mat, Vector3 pos, Vector3 normal, float diameter, float roll)
        {
            Vector3 sz = m.bounds.size;
            int ax = sz.x <= sz.y && sz.x <= sz.z ? 0 : (sz.y <= sz.z ? 1 : 2);
            Vector3 na = ax == 0 ? Vector3.right : (ax == 1 ? Vector3.up : Vector3.forward);
            float big = Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z));
            if (big < 0.001f) return;
            float k = diameter / big;
            for (int side = 0; side < 2; side++)
            {
                GameObject g = Part(parent, "BurrowWeb", m, mat, false);
                Vector3 nrm = side == 0 ? normal : -normal;
                Quaternion q = Quaternion.AngleAxis(roll, normal) * Quaternion.FromToRotation(na, nrm);
                g.transform.localRotation = q;
                g.transform.localScale = Vector3.one * k;
                g.transform.localPosition = pos - q * (m.bounds.center * k) + normal * (side == 0 ? 0f : 0.004f);
            }
        }

        // Webs hung on the tunnel walls (hugging them, a little inside the silk lining), for the buried victim to see.
        private static void TunnelWebs(Transform root, SandSpiderAI s, Material silk, System.Random rnd)
        {
            Mesh wm = WebMesh(s);
            if (wm == null || silk == null) return;
            float[] depth = { 0.35f, 0.8f, 1.2f, 1.6f, 2.0f, 2.45f, 1.0f, 1.8f };
            float a0 = (float)rnd.NextDouble() * 360f;
            for (int i = 0; i < depth.Length; i++)
            {
                float d = depth[i];
                float k;
                if (d < 0.45f) k = 0.97f; else if (d < 1.25f) { float u = (d - 0.45f) / 0.8f; u = u * u * (3f - 2f * u); k = 0.97f + 0.73f * u; } else k = 1.7f - 0.1f * Mathf.Max(0f, d - 2.2f);
                float r = Radius * k * 0.64f;                     // inside the strand layers (0.79 of the lining)
                float ang = (a0 + i * 137.5f) * Mathf.Deg2Rad;    // spread round the wall, not in a line
                Vector3 pos = new Vector3(Mathf.Cos(ang) * r, -d, Mathf.Sin(ang) * r);
                Vector3 inward = new Vector3(-Mathf.Cos(ang), 0f, -Mathf.Sin(ang));
                Web(root, wm, silk, pos, inward, d < 0.45f ? 0.7f : 1.0f + 0.25f * (float)rnd.NextDouble(), rnd.Next(360));
            }
        }

        private static GameObject Part(Transform parent, string name, Mesh mesh, Material mat, bool shadows)
        {
            GameObject g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = g.AddComponent<MeshRenderer>();
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (PartLayers != 0u) r.renderingLayerMask = PartLayers;
            return g;
        }

        private static uint PartLayers;
        // Texture coordinates for a point (x, z) of the burrow: lined up with the ground's own texture when it could be
        // read at the spot (so the pattern runs on across the lid), otherwise a plain planar mapping.
        private static Func<float, float, Vector2> UvF;
        private static Vector2 UV(float x, float z) { return UvF != null ? UvF(x, z) : new Vector2(x, z) * 0.6f; }

        // One repeat of the ground texture every TileMetres, whatever tiling the material has (it is divided out).
        private const float TileMetres = 3.5f;
        private static Func<float, float, Vector2> Planar(Material m, Transform root)
        {
            Vector2 til = Vector2.one;
            try
            {
                if (m != null && m.HasProperty("_BaseColorMap")) til = m.GetTextureScale("_BaseColorMap");
                else if (m != null && m.HasProperty("_MainTex")) til = m.GetTextureScale("_MainTex");
            }
            catch (Exception) { }
            if (Mathf.Abs(til.x) < 1e-4f) til.x = 1f;
            if (Mathf.Abs(til.y) < 1e-4f) til.y = 1f;
            lastUvOk = true;
            return (x, z) => { Vector3 w = root.TransformPoint(new Vector3(x, 0f, z)); return new Vector2(w.x / (TileMetres * til.x), w.z / (TileMetres * til.y)); };
        }

        // A flat ring (or a full disc when inner is 0) from inner*r(a) to outer*r(a); heights at the inner and outer edge.
        private static Mesh Annulus(Func<float, float> rad, float inner, float outer, float yIn, float yOut, bool facingDown = false)
        {
            const int seg = 40;
            List<Vector3> v = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg, r = rad(a), c = Mathf.Cos(a), sn = Mathf.Sin(a);
                Vector3 pi = new Vector3(c * r * inner, yIn, sn * r * inner), po = new Vector3(c * r * outer, yOut, sn * r * outer);
                v.Add(pi); v.Add(po); uv.Add(UV(pi.x, pi.z)); uv.Add(UV(po.x, po.z));
                if (i < seg) { int k = i * 2; t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); }
            }
            Mesh m = new Mesh(); m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); FixUp(m);
            if (facingDown) { int[] tt = m.triangles; for (int i = 0; i < tt.Length; i += 3) { int x = tt[i]; tt[i] = tt[i + 1]; tt[i + 1] = x; } m.triangles = tt; m.RecalculateNormals(); }
            m.RecalculateBounds(); return m;
        }

        // Lid: domed top + edge (submesh 0, earth) and underside (submesh 1, silk).
        private static Mesh Lid(Func<float, float> rad, float thick, float dome)
        {
            const int seg = 40;
            List<Vector3> v = new List<Vector3>(); List<Vector2> uv = new List<Vector2>(); List<int> top = new List<int>(), bot = new List<int>();
            v.Add(new Vector3(0f, thick + dome, 0f)); uv.Add(UV(0f, 0f)); // was (0,0) whatever the rim had: stretched the texture into rings / a plain smear
            for (int i = 0; i <= seg; i++) { float a = i * Mathf.PI * 2f / seg, r = rad(a); Vector3 p = new Vector3(Mathf.Cos(a) * r, thick, Mathf.Sin(a) * r); v.Add(p); uv.Add(UV(p.x, p.z)); }
            for (int i = 0; i < seg; i++) top.AddRange(new[] { 0, 2 + i, 1 + i });
            int side = v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg, r = rad(a), c = Mathf.Cos(a), sn = Mathf.Sin(a);
                v.Add(new Vector3(c * r, thick, sn * r)); v.Add(new Vector3(c * r * 0.97f, 0f, sn * r * 0.97f));
                uv.Add(new Vector2(i / (float)seg, 1f)); uv.Add(new Vector2(i / (float)seg, 0f));
            }
            for (int i = 0; i < seg; i++) { int k = side + i * 2; top.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); }
            int bc = v.Count; v.Add(Vector3.zero); uv.Add(UV(0f, 0f));
            for (int i = 0; i <= seg; i++) { float a = i * Mathf.PI * 2f / seg, r = rad(a) * 0.97f; Vector3 p = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); v.Add(p); uv.Add(UV(p.x, p.z)); }
            for (int i = 0; i < seg; i++) bot.AddRange(new[] { bc, bc + 1 + i, bc + 2 + i });
            Mesh m = new Mesh(); m.subMeshCount = 2; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(top, 0); m.SetTriangles(bot, 1);
            m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }

        // Ring winding can face down; flip the triangles if so, so it is seen from above.
        private static void FixUp(Mesh m)
        {
            Vector3[] n = m.normals; if (n.Length == 0 || n[0].y >= 0f) return;
            int[] t = m.triangles; for (int i = 0; i < t.Length; i += 3) { int x = t[i]; t[i] = t[i + 1]; t[i + 1] = x; }
            m.triangles = t; m.RecalculateNormals();
        }

        // read live; it used to stay true for the rest of the session once any model burrow was made.
        internal static bool ModelInUse { get { return Plugin.TrapdoorBurrowModel.Value && BurrowModel.Ready(); } }
        private static readonly Dictionary<Material, Material> DeepCache = new Dictionary<Material, Material>();
        // The tunnel walls: the ground's material, much darker (deep earth), its texture repeating every 3.5 m of wall.
        private static Material Deep(Material g)
        {
            if (g == null) return null;
            Material m;
            if (DeepCache.TryGetValue(g, out m) && m != null) return m;
            m = new Material(g);
            try
            {
                if (m.HasProperty("_BaseColor")) { Color c = m.GetColor("_BaseColor"); m.SetColor("_BaseColor", new Color(c.r * 0.5f, c.g * 0.45f, c.b * 0.42f, c.a)); }
                if (m.HasProperty("_BaseColorMap")) m.SetTextureScale("_BaseColorMap", Vector2.one);
                if (m.HasProperty("_NormalMap")) m.SetTextureScale("_NormalMap", Vector2.one);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            }
            catch (Exception) { }
            OneSided(m); // the ground's material is double-sided; the walls must vanish from outside (viewing port)
            DeepCache[g] = m;
            return m;
        }

        // HDRP/Lit: draw only the front faces (so a wall that faces into the tunnel is invisible from outside it).
        internal static void OneSided(Material m)
        {
            try
            {
                if (m == null) return;
                if (m.HasProperty("_DoubleSidedEnable")) m.SetFloat("_DoubleSidedEnable", 0f);
                if (m.HasProperty("_CullMode")) m.SetFloat("_CullMode", 2f);          // Back
                if (m.HasProperty("_CullModeForward")) m.SetFloat("_CullModeForward", 2f);
                m.DisableKeyword("_DOUBLESIDED_ON");
                m.doubleSidedGI = false;
            }
            catch (Exception) { }
        }

        private static Material tunnelSilk;
        // The silk lining's own one-sided copy of the web material (the web itself stays as it is everywhere else).
        // A solid, pale copy of the ground's material (its colour texture removed, its bumps kept): thick silk.
        private static Material denseSilk;
        private static Material DenseSilk(Material g)
        {
            if (g == null) return null;
            if (denseSilk != null) return denseSilk;
            denseSilk = new Material(g); denseSilk.name = "Burrow dense silk";
            try
            {
                if (denseSilk.HasProperty("_BaseColorMap")) denseSilk.SetTexture("_BaseColorMap", null);
                if (denseSilk.HasProperty("_MainTex")) denseSilk.SetTexture("_MainTex", null);
                Color c = new Color(0.6f, 0.58f, 0.54f, 1f); // a dimmer lining (was 0.78), so the white strands stand out in front
                if (denseSilk.HasProperty("_BaseColor")) denseSilk.SetColor("_BaseColor", c);
                denseSilk.color = c;
                if (denseSilk.HasProperty("_NormalMap")) denseSilk.SetTextureScale("_NormalMap", new Vector2(0.5f, 0.5f));
                if (denseSilk.HasProperty("_Smoothness")) denseSilk.SetFloat("_Smoothness", 0.35f);
            }
            catch (Exception) { }
            OneSided(denseSilk);
            return denseSilk;
        }

        private static Material TunnelSilk(Material silk)
        {
            if (silk == null) return null;
            if (tunnelSilk == null) { tunnelSilk = new Material(silk); tunnelSilk.name = silk.name + " (tunnel)"; OneSided(tunnelSilk); }
            return tunnelSilk;
        }

        private static readonly Dictionary<Material, Material> EarthCache = new Dictionary<Material, Material>();
        // A darker copy of the ground's material: freshly turned earth.
        private static Material Earth(Material g)
        {
            if (g == null) return null;
            Material m;
            if (EarthCache.TryGetValue(g, out m) && m != null) return m;
            m = new Material(g);
            try
            {
                // 0.9 (was 0.78): only a shade darker than the ground round it, so the lid does not stand out as a disc.
                if (m.HasProperty("_BaseColor")) { Color c = m.GetColor("_BaseColor"); m.SetColor("_BaseColor", new Color(c.r * 0.9f, c.g * 0.9f, c.b * 0.9f, c.a)); }
                if (m.HasProperty("_Color")) { Color c = m.GetColor("_Color"); m.SetColor("_Color", new Color(c.r * 0.9f, c.g * 0.9f, c.b * 0.9f, c.a)); }
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            }
            catch (Exception) { }
            EarthCache[g] = m;
            return m;
        }

        private static Material GroundMaterial(RaycastHit hit, SandSpiderAI s)
        {
            try
            {
                Terrain terr = hit.collider != null ? hit.collider.GetComponent<Terrain>() : null;
                if (terr != null && terr.materialTemplate != null) return terr.materialTemplate;
                Renderer gr = hit.collider != null ? (hit.collider.GetComponent<Renderer>() ?? hit.collider.GetComponentInParent<Renderer>()) : null;
                if (gr != null && gr.sharedMaterial != null) return gr.sharedMaterial;
            }
            catch (Exception) { }
            return Trapdoor.DirtMaterial() ?? Plain(s, ref brownMat, new Color(0.24f, 0.16f, 0.09f));
        }

        private static bool lastUvOk;
        // Reads the ground's texture coordinate at the spot and 1 m to either side, and returns a mapping from burrow
        // points to ground texture coordinates (null if the ground's mesh cannot tell us).
        private static Func<float, float, Vector2> GroundUv(RaycastHit hit, Transform root)
        {
            lastUvOk = false;
            try
            {
                if (!(hit.collider is MeshCollider)) return null;
                Vector2 c0 = hit.textureCoord;
                RaycastHit hx, hz;
                int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
                if (!Physics.Raycast(hit.point + Vector3.right + Vector3.up * 2f, Vector3.down, out hx, 4f, mask, QueryTriggerInteraction.Ignore) || hx.collider != hit.collider) return null;
                if (!Physics.Raycast(hit.point + Vector3.forward + Vector3.up * 2f, Vector3.down, out hz, 4f, mask, QueryTriggerInteraction.Ignore) || hz.collider != hit.collider) return null;
                Vector2 dx = hx.textureCoord - c0, dz = hz.textureCoord - c0;
                if (c0 == Vector2.zero && dx == Vector2.zero) return null;
                Vector3 origin = hit.point;
                lastUvOk = true;
                return (x, z) => { Vector3 w = root.TransformPoint(new Vector3(x, 0f, z)) - origin; return c0 + dx * w.x + dz * w.z; };
            }
            catch (Exception) { return null; }
        }

        private static Material Silk(SandSpiderAI s)
        {
            if (!silkSearched)
            {
                silkSearched = true;
                try
                {
                    // The game's own spider web (the trap webs bunker spiders lay).
                    GameObject web = s != null ? s.webTrapPrefab : null;
                    Renderer wr = web != null ? web.GetComponentInChildren<Renderer>(true) : null;
                    if (wr != null && wr.sharedMaterial != null) silkMat = wr.sharedMaterial;
                }
                catch (Exception) { }
                Plugin.Log.LogInfo("Trapdoor burrow: silk material " + (silkMat != null ? "'" + silkMat.name + "'" : "not found, using a pale colour"));
                if (silkMat == null) { Material tmp = null; silkMat = Plain(s, ref tmp, new Color(0.62f, 0.6f, 0.54f)); }
            }
            return silkMat;
        }

        // A plain coloured copy of the spider's own (HDRP Lit) material.
        private static Material Plain(SandSpiderAI s, ref Material cache, Color c)
        {
            if (cache != null) return cache;
            Renderer src = s != null ? s.GetComponentInChildren<Renderer>() : null;
            if (src == null || src.sharedMaterial == null) return null;
            Material m = new Material(src.sharedMaterial);
            try { m.SetTexture("_BaseColorMap", null); m.SetTexture("_NormalMap", null); m.SetTexture("_MaskMap", null); m.SetColor("_BaseColor", c); m.color = c; m.SetFloat("_Smoothness", 0f); m.SetFloat("_Metallic", 0f); } catch (Exception) { }
            cache = m; return m;
        }
    }

    // The trapdoor spider's grab: it lunges half out of its burrow and holds a player who stepped on its trip-lines.
    // Tug-of-war: the grip creeps up by itself, every press of the struggle key pushes it back. The more it grips, the
    // more of its legs close round the victim, who is pulled towards the hole. Full grip: dragged under (wrapped, buried).
    // No grip: it lets go and drops back in. The VICTIM's game runs the key and owns the grip value; every game shows the
    // legs from it. One named message carries it all (relayed by the host when a joiner sends it).
    internal static class TrapdoorGrip
    {
        internal const string Name = "HungToDry.TdGrip";
        // Start: only the spider's owner sends it (the lunge). Hold: the victim's grip updates. Lost/Escaped: the victim's
        // game says how it ended; Abort: the owner let go. A message for a grip that is not running is ignored (td12:
        // a late Hold used to restart a grip the spider had just let go of, and the victim was dragged under anyway).
        internal const byte Hold = 0, Lost = 1, Escaped = 2, Abort = 3, Start = 4, StartStalk = 5;

        internal class G { public int Victim = -1; public float Grip; public bool Active; public float Last; public float NextSend; public bool Mine; public bool FrozeMove; public int[] Order; public bool Done; public bool Stalk; }
        private static readonly System.Reflection.FieldInfo TurnTarget = AccessTools.Field(typeof(SandSpiderAI), "meshContainerTargetRotation");
        private static readonly System.Reflection.FieldInfo SpoolingF = AccessTools.Field(typeof(SandSpiderAI), "spoolingPlayerBody");
        private static readonly Dictionary<ulong, G> Grips = new Dictionary<ulong, G>();

        // The spider's 12 leg targets are named FrontLeft/Right, Tall, Second, Side, Middle and Back pairs. While it holds a victim:
        //   - the legs of the head section (Front, Tall, Second) do the grabbing, on their own side of the victim, high to low;
        //   - the rear legs (Side, Middle) are planted on the ground outside the burrow, bracing;
        //   - the two big back legs stay inside the burrow, clawing down to pull the spider under.
        // Every leg stays on its own side of the spider (left legs left, right legs right), so none cross when it sinks.
        private static readonly Dictionary<int, int[]> LegRoles = new Dictionary<int, int[]>();
        private static int[] RolesFor(SandSpiderAI s)
        {
            int id = s.GetInstanceID();
            int[] r;
            if (LegRoles.TryGetValue(id, out r) && r.Length == s.legTargets.Length) return r;
            r = new int[s.legTargets.Length];
            for (int i = 0; i < r.Length; i++)
            {
                string nm = s.legTargets[i] != null ? s.legTargets[i].name : "";
                int grp = nm.StartsWith("Front") ? 0 : nm.StartsWith("Tall") ? 1 : nm.StartsWith("Second") ? 2 : nm.StartsWith("Side") ? 3 : nm.StartsWith("Middle") ? 4 : nm.StartsWith("Back") ? 5 : -1;
                r[i] = grp < 0 ? -1 : grp * 2 + (nm.Contains("Left") ? 0 : 1); // even = left, odd = right
            }
            LegRoles[id] = r;
            return r;
        }

        // Each leg has a two-bone IK constraint with a 'hint' (pole) object that decides which way the knee bends. When a hold point lines up
        // with the pole the solver flips the whole leg (the shoulder turns up to 180 degrees in one frame). While the spider holds something
        // the poles are kept outward on each leg's own side and slightly up, well away from where the legs reach, and put back afterwards.
        private class HS { public Transform[] Hint; public Vector3[] Def; public bool Mod; }
        private static readonly Dictionary<int, HS> Hints = new Dictionary<int, HS>();
        private static HS HintsFor(SandSpiderAI s)
        {
            int id = s.GetInstanceID();
            HS h;
            if (Hints.TryGetValue(id, out h) && h.Hint != null && h.Hint.Length == s.legTargets.Length) return h;
            h = new HS { Hint = new Transform[s.legTargets.Length], Def = new Vector3[s.legTargets.Length] };
            Transform[] all = s.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < s.legTargets.Length; i++)
            {
                if (s.legTargets[i] == null) continue;
                string want = s.legTargets[i].name.Replace("_target", "_hint");
                foreach (Transform t in all) if (t.name == want) { h.Hint[i] = t; h.Def[i] = t.localPosition; break; }
            }
            Hints[id] = h;
            return h;
        }

        private static void RestoreHints(SandSpiderAI s)
        {
            HS h;
            if (!Hints.TryGetValue(s.GetInstanceID(), out h) || !h.Mod) return;
            for (int i = 0; i < h.Hint.Length; i++) if (h.Hint[i] != null) h.Hint[i].localPosition = h.Def[i];
            h.Mod = false;
        }

        // The Front and Side legs hang off ball-joint shoulders. When the spider's pose changes (it lunges, it takes hold, it sinks) the
        // animation system swaps poses and a shoulder can turn up to 180 degrees in one frame, so the whole leg flips. While the spider holds
        // something (or is sinking with it) each shoulder is allowed to turn only so far per frame, so a flip becomes a quick swing.
        private class SJ { public Transform[] Bone; public Quaternion[] Prev; public bool Held; }
        private static readonly Dictionary<int, SJ> Shoulders = new Dictionary<int, SJ>();
        private static readonly string[] ShoulderNames = {
            "FrontLeftShoulder", "FrontRightShoulder", "SideLeftShoulder", "SideRightShoulder",
            "FrontLeftLeg", "FrontRightLeg", "SecondLeftLeg", "SecondRightLeg", "TallLeftLeg", "TallRightLeg",
            "SideLeftLeg", "SideRightLeg", "MiddleLeftLeg", "MiddleRightLeg", "BackLeftLeg", "BackRightLeg" }; // the ball joints and the knees
        private const float ShoulderDegPerSec = 600f;

        private static void LimitShoulders(SandSpiderAI s, bool holding)
        {
            int id = s.GetInstanceID();
            SJ j;
            if (!Shoulders.TryGetValue(id, out j))
            {
                j = new SJ { Bone = new Transform[ShoulderNames.Length], Prev = new Quaternion[ShoulderNames.Length] };
                foreach (Transform t in s.GetComponentsInChildren<Transform>(true))
                {
                    if (t.GetComponent("TwoBoneIKConstraint") != null) continue; // the IK constraint objects carry the same names as the leg bones
                    bool underArmature = false;
                    for (Transform u = t.parent; u != null; u = u.parent) if (u.name == "Armature") { underArmature = true; break; }
                    if (!underArmature) continue;
                    for (int i = 0; i < ShoulderNames.Length; i++) if (t.name == ShoulderNames[i] && j.Bone[i] == null) j.Bone[i] = t;
                }
                for (int i = 0; i < j.Bone.Length; i++) if (j.Bone[i] != null) j.Prev[i] = j.Bone[i].localRotation;
                Shoulders[id] = j;
            }
            float step = ShoulderDegPerSec * Time.deltaTime;
            for (int i = 0; i < j.Bone.Length; i++)
            {
                Transform b = j.Bone[i];
                if (b == null) continue;
                Quaternion now = b.localRotation;
                if (holding && j.Held) { now = Quaternion.RotateTowards(j.Prev[i], now, step); b.localRotation = now; }
                j.Prev[i] = now;
            }
            j.Held = holding;
        }

        private static Vector3 OnGround(Vector3 pt, float fallbackY)
        {
            RaycastHit hit;
            if (StartOfRound.Instance != null && Physics.Raycast(pt + Vector3.up * 2f, Vector3.down, out hit, 6f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) pt.y = hit.point.y;
            else pt.y = fallbackY;
            return pt;
        }

        // smoothed leg target positions per spider (world), restarted whenever a hold begins afresh
        private class LS { public Vector3[] Cur; public float Last; }
        private static readonly Dictionary<int, LS> Smooth = new Dictionary<int, LS>();
        private const float LegSpeed = 7f; // metres per second a leg target may travel while it is being placed

        private static void ApplyLegRoles(SandSpiderAI s, Vector3 foot, float grip)
        {
            Transform[] legs = s.legTargets;
            int[] roles = RolesFor(s);
            HS hs = HintsFor(s);
            LS ls;
            int sid = s.GetInstanceID();
            if (!Smooth.TryGetValue(sid, out ls) || ls.Cur == null || ls.Cur.Length != s.legTargets.Length) { ls = new LS { Cur = new Vector3[s.legTargets.Length], Last = -10f }; Smooth[sid] = ls; }
            bool fresh = Time.time - ls.Last > 0.3f;
            ls.Last = Time.time;
            float stepMax = LegSpeed * Time.deltaTime;
            Vector3 c = s.transform.position;
            float k = Mathf.Clamp(s.transform.localScale.x, 0.3f, 2f); // a smaller spider has shorter legs: the planted feet and the back legs scale with it
            Vector3 fwd = s.meshContainer != null ? s.meshContainer.forward : s.transform.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude < 0.01f ? Vector3.forward : fwd.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 toSp = c - foot; toSp.y = 0f;
            toSp = toSp.sqrMagnitude < 0.01f ? -fwd : toSp.normalized;
            for (int i = 0; i < legs.Length && i < roles.Length; i++)
            {
                if (roles[i] < 0 || legs[i] == null) continue;
                int grp = roles[i] / 2;
                float sign = (roles[i] % 2 == 0) ? -1f : 1f;
                Vector3 pt; float delay;
                switch (grp)
                {
                    case 0: pt = foot + Vector3.up * 1.45f + toSp * 0.3f + right * sign * 0.25f; delay = 0f; break;     // front pair: high on the chest
                    case 1: pt = foot + Vector3.up * 1.3f + toSp * 0.3f + right * sign * 0.5f; delay = 0.05f; break;   // tall pair
                    case 2: pt = foot + Vector3.up * 1.05f + toSp * 0.3f + right * sign * 0.65f; delay = 0.1f; break;  // second pair: lower down
                    case 3: pt = OnGround(c + right * sign * 1.55f * k - fwd * 0.2f * k, c.y); delay = 0.25f; break;           // side legs: planted wide
                    case 4: pt = OnGround(c + right * sign * 1.25f * k - fwd * 1.0f * k, c.y); delay = 0.3f; break;            // middle legs: planted behind
                    default: pt = c + right * sign * 0.35f * k - fwd * 0.55f * k + Vector3.down * 0.8f * k; delay = 0.5f; break;   // big back legs: inside the burrow
                }
                float w = Mathf.Clamp01(grip * 1.6f - delay);
                // the pole first (a frame ahead of the leg): outward on this leg's own side, a little up and forward for the head legs
                Transform hint = hs.Hint[i];
                if (hint != null)
                {
                    Vector3 pole = c + Vector3.up * 0.6f * k + right * sign * 1.6f * k + (grp <= 2 ? fwd * 0.6f * k : Vector3.zero);
                    Vector3 defWorld = hint.parent != null ? hint.parent.TransformPoint(hs.Def[i]) : hs.Def[i];
                    hint.position = Vector3.Lerp(defWorld, pole, Mathf.Clamp01(grip * 4f));
                    hs.Mod = true;
                }
                if (w > 0f)
                {
                    Vector3 want = Vector3.Lerp(legs[i].position, pt, w);
                    if (fresh) ls.Cur[i] = legs[i].position;               // start from where the leg is
                    ls.Cur[i] = Vector3.MoveTowards(ls.Cur[i], want, stepMax);
                    legs[i].position = ls.Cur[i];
                }
                else ls.Cur[i] = legs[i].position;
            }
        }

        // A Masked (or, after the swap, the corpse in the spider's mouth) the spider is wrapping its legs round.
        private class MH { public ulong Masked; public bool Corpse; public float Since; public int[] Order; public Transform Victim; }
        private static readonly Dictionary<ulong, MH> MaskHolds = new Dictionary<ulong, MH>();
        internal static void MaskHoldStart(ulong spider, ulong masked) { MaskHolds[spider] = new MH { Masked = masked, Since = Time.time }; }
        internal static void MaskHoldCorpse(ulong spider) { MH m; if (MaskHolds.TryGetValue(spider, out m)) m.Corpse = true; }
        internal static void MaskHoldEnd(ulong spider) { MaskHolds.Remove(spider); }

        // The same hold points as a player grip: front legs high on the chest, the rest lower, alternating sides, sweeping in as it takes hold.
        private static void ApplyMaskHold(SandSpiderAI s)
        {
            MH mh;
            if (!MaskHolds.TryGetValue(s.NetworkObjectId, out mh)) return;
            Vector3 foot;
            if (mh.Corpse)
            {
                if (s.mouthTarget == null) return;
                foot = s.mouthTarget.position + Vector3.down * 1.0f;
            }
            else
            {
                if (mh.Victim == null)
                {
                    Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                    Unity.Netcode.NetworkObject no;
                    if (nm == null || nm.SpawnManager == null || !nm.SpawnManager.SpawnedObjects.TryGetValue(mh.Masked, out no) || no == null) return;
                    mh.Victim = no.transform;
                }
                foot = mh.Victim.position;
            }
            float grip = Mathf.Clamp01((Time.time - mh.Since) / 0.7f);
            ApplyLegRoles(s, foot, grip);
        }
        internal static void PruneGone()
        {
            List<ulong> gone = new List<ulong>();
            foreach (KeyValuePair<ulong, G> kv in Grips) if (!kv.Value.Active || !Trapdoor.Spawned(kv.Key)) gone.Add(kv.Key);
            foreach (ulong k in gone) Grips.Remove(k);
        }

        internal static bool Gripping(SandSpiderAI s)
        {
            G g; return s != null && s.NetworkObject != null && Grips.TryGetValue(s.NetworkObjectId, out g) && g.Active;
        }

        // ---- sending ----
        internal static void Send(ulong spider, int victim, float grip, byte phase)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || nm.CustomMessagingManager == null) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(spider); w.WriteValueSafe(victim); w.WriteValueSafe(grip); w.WriteValueSafe(phase);
                    if (nm.IsServer) nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                    else nm.CustomMessagingManager.SendNamedMessage(Name, Unity.Netcode.NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Trapdoor grip message failed: " + e.Message); }
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong spider; int victim; float grip; byte phase;
                reader.ReadValueSafe(out spider); reader.ReadValueSafe(out victim); reader.ReadValueSafe(out grip); reader.ReadValueSafe(out phase);
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                // A joiner's message: the host passes it on to everyone (itself included, so it is applied once, below).
                if (nm != null && nm.IsServer && sender != Unity.Netcode.NetworkManager.ServerClientId) { Send(spider, victim, grip, phase); return; }
                Apply(spider, victim, grip, phase);
            }
            catch (Exception e) { Plugin.Log.LogError("Trapdoor grip message read failed: " + e); }
        }

        private static SandSpiderAI SpiderById(ulong id)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            Unity.Netcode.NetworkObject no;
            if (nm == null || nm.SpawnManager == null || !nm.SpawnManager.SpawnedObjects.TryGetValue(id, out no) || no == null) return null;
            return no.GetComponentInChildren<SandSpiderAI>();
        }

        private static void Apply(ulong spider, int victim, float grip, byte phase)
        {
            G g;
            if (!Grips.TryGetValue(spider, out g)) { g = new G(); Grips[spider] = g; }
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            bool iAmVictim = me != null && (int)me.playerClientId == victim;
            if (phase == Start || phase == StartStalk)
            {
                if (g.Active && g.Mine && me != null) Release(me, g);
                g.Victim = victim; g.Last = Time.time; g.Active = true; g.Done = false;
                g.Grip = grip; g.Mine = iAmVictim; g.Order = null; g.Stalk = phase == StartStalk;
                Plugin.Log.LogInfo((g.Stalk ? "Stalker grab" : "Trapdoor grip") + ": the spider has hold of player " + victim + (iAmVictim ? " (you: mash " + Plugin.StruggleKey.Value + ")." : "."));
                return;
            }
            if (!g.Active || g.Victim != victim)
            {
                Plugin.Dbg("Spider grip: ignored a late " + (phase == Hold ? "hold" : phase == Lost ? "dragged-under" : phase == Escaped ? "broke-free" : "let-go") + " message for player " + victim + " (that grip is already over).");
                return;
            }
            if (phase == Hold)
            {
                g.Last = Time.time;
                if (!g.Mine) g.Grip = grip; // the victim's own game decides the grip
                return;
            }
            // The grab is over: everyone stops showing it.
            bool was = g.Active;
            g.Active = false; g.Order = null; g.Done = false;
            if (g.Mine && me != null) Release(me, g);
            g.Mine = false;
            SandSpiderAI s = SpiderById(spider);
            if (was) Plugin.Log.LogInfo((g.Stalk ? "Stalker grab" : "Trapdoor grip") + " on player " + victim + " ended: " + (phase == Lost ? (g.Stalk ? "the spider wraps them" : "dragged under") : phase == Escaped ? "they broke free" : "the spider let go"));
            if (s != null && s.IsOwner) { Trapdoor.GripEnded(s, victim, phase); Ceiling.GripEnded(s, victim, phase); }
            if (phase == Lost && s != null)
            {
                PlayerControllerB[] ps = StartOfRound.Instance.allPlayerScripts;
                if (victim >= 0 && victim < ps.Length && ps[victim] != null && !ps[victim].isPlayerDead) Cocoon.Begin(ps[victim], s);
            }
        }

        private static void Release(PlayerControllerB me, G g)
        {
            if (g.FrozeMove) { me.disableMoveInput = false; g.FrozeMove = false; }
        }

        // ---- the victim's own game: every frame (after the normal struggle code) ----
        internal static void TickLocal()
        {
            if (Grips.Count == 0) return;
            PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (me == null) return;
            foreach (KeyValuePair<ulong, G> kv in Grips)
            {
                G g = kv.Value;
                if (!g.Active || !g.Mine || g.Done) continue;
                SandSpiderAI s = SpiderById(kv.Key);
                if (s == null || s.isEnemyDead || me.isPlayerDead || Time.time - g.Last > 20f)
                {
                    g.Done = true; Release(me, g);
                    Send(kv.Key, g.Victim, 0f, Abort);
                    continue;
                }
                // The venom ran out during a stalker's grab and they collapsed: they are wrapped, so the grab is over (lost).
                if (Cocoon.IsCocooned(me))
                {
                    g.Done = true; Release(me, g);
                    Send(kv.Key, g.Victim, 1f, Lost);
                    continue;
                }
                float dt = Time.deltaTime;
                g.Grip += Plugin.TrapdoorGripRate.Value * dt;
                var kb = UnityEngine.InputSystem.Keyboard.current;
                bool busy = me.isTypingChat || me.inTerminalMenu || (me.quickMenuManager != null && me.quickMenuManager.isMenuOpen);
                // A stalker bites as it grabs: with its venom in you each press counts for less.
                float step = Plugin.TrapdoorMashStep.Value;
                if (g.Stalk && Cocoon.IsVenomed(me)) step *= Mathf.Clamp(Plugin.StalkGrabVenomMashPercent.Value, 10f, 100f) / 100f;
                if (!busy && kb != null && kb[Plugin.StruggleKey.Value].wasPressedThisFrame) g.Grip -= step;
                g.Grip = Mathf.Clamp01(g.Grip);
                // Held fast and pulled towards the hole (harder the tighter the grip).
                if (!me.disableMoveInput) { me.disableMoveInput = true; g.FrozeMove = true; }
                Vector3 to = s.transform.position - me.transform.position; to.y = 0f;
                if (to.magnitude > 0.8f && me.thisController != null)
                    me.thisController.Move(to.normalized * (0.25f + g.Grip * 1.1f) * dt);
                Cocoon.StruggleActive = true;
                Cocoon.StruggleBar = 1f - g.Grip;
                byte phase = g.Grip >= 1f ? Lost : g.Grip <= 0f ? Escaped : Hold;
                if (phase != Hold || Time.time >= g.NextSend)
                {
                    g.NextSend = Time.time + 0.1f;
                    Send(kv.Key, g.Victim, g.Grip, phase);
                }
                if (phase != Hold) { g.Done = true; Release(me, g); } // stays Active until the message comes back, so every game ends it the same way
            }
        }

        // ---- every game: legs round the victim (after the game has placed them for this frame) ----
        private static readonly List<int> order = new List<int>();
        internal static void Legs(SandSpiderAI s)
        {
            try
            {
                if (s == null || s.NetworkObject == null || s.legTargets == null || s.legTargets.Length == 0) return;
                G g0;
                bool holdingNow = (Grips.TryGetValue(s.NetworkObjectId, out g0) && g0.Active) || MaskHolds.ContainsKey(s.NetworkObjectId) || Trapdoor.DepthOf(s) > 0.05f;
                LimitShoulders(s, holdingNow);
                G g;
                if (!Grips.TryGetValue(s.NetworkObjectId, out g) || !g.Active)
                {
                    if (!MaskHolds.ContainsKey(s.NetworkObjectId)) RestoreHints(s);
                    ApplyMaskHold(s);
                    float depth = Trapdoor.DepthOf(s);
                    // while it wraps its catch (half in the hole after winning the
                    // grip) the game's own wrapping leg motion must show; folding the legs into the hole hid it.
                    if (SpoolingF != null && SpoolingF.GetValue(s) is bool sp && sp) return;
                    if (depth > 0.05f)
                    {
                        Vector3 c = s.transform.position + Vector3.down * 0.3f;
                        float wf = Mathf.Clamp01(depth / 0.8f);
                        // Folding pulls every leg target in towards the middle. Pulled all the way, a front leg's target passes under its own shoulder
                        // and the two-bone solver flips the leg (the ball joint turns up to 180 degrees in a frame). So each leg keeps to its own side,
                        // at least half a metre out from the middle, however far it folds.
                        int[] foldRoles = RolesFor(s);
                        Vector3 foldFwd = s.meshContainer != null ? s.meshContainer.forward : s.transform.forward;
                        foldFwd.y = 0f;
                        foldFwd = foldFwd.sqrMagnitude < 0.01f ? Vector3.forward : foldFwd.normalized;
                        Vector3 foldRight = Vector3.Cross(Vector3.up, foldFwd);
                        float foldK = Mathf.Clamp(s.transform.localScale.x, 0.3f, 2f);
                        for (int li = 0; li < s.legTargets.Length; li++)
                        {
                            Transform leg = s.legTargets[li];
                            if (leg == null) continue;
                            Vector3 off = leg.position - c; off.y = 0f;
                            float lat = Vector3.Dot(off, foldRight);
                            float side = (li < foldRoles.Length && foldRoles[li] >= 0) ? ((foldRoles[li] % 2 == 0) ? -1f : 1f) : (lat < 0f ? -1f : 1f);
                            Vector3 along = off - foldRight * lat;
                            float newLat = side * Mathf.Max(Mathf.Abs(lat) * 0.25f, 0.5f * foldK);
                            Vector3 folded = c + along * 0.25f + foldRight * newLat + Vector3.down * depth * (0.6f + 0.4f * Mathf.Clamp01((depth - 1f) / 1f));
                            leg.position = Vector3.Lerp(leg.position, folded, wf);
                        }
                        // sinking: one front leg reaches up to the lid's edge and pulls it shut (the lid follows the spider down)
                        Vector3 edge; TrapdoorBurrow.B bur;
                        if (TrapdoorBurrow.PullPoint(s, out edge, out bur))
                        {
                            Transform[] lt = s.legTargets;
                            if (bur.PullLeg < 0 || bur.PullLeg >= lt.Length || lt[bur.PullLeg] == null)
                            {
                                // the leg furthest forward on the body, leaning to the lid's free edge
                                Vector3 fw = s.meshContainer != null ? s.meshContainer.forward : s.transform.forward;
                                Vector3 toEdge = edge - s.transform.position; toEdge.y = 0f;
                                float bestScore = float.MinValue;
                                for (int i = 0; i < lt.Length; i++)
                                {
                                    if (lt[i] == null || s.legDefaultPositions == null || i >= s.legDefaultPositions.Length || s.legDefaultPositions[i] == null) continue;
                                    Vector3 o = s.legDefaultPositions[i].position - s.transform.position; o.y = 0f;
                                    float score = Vector3.Dot(o, fw) + 0.5f * Vector3.Dot(o, toEdge.normalized);
                                    if (score > bestScore) { bestScore = score; bur.PullLeg = i; }
                                }
                            }
                            if (bur.PullLeg >= 0 && bur.PullLeg < lt.Length && lt[bur.PullLeg] != null)
                                lt[bur.PullLeg].position = edge;
                        }
                    }
                    return;
                }
                PlayerControllerB[] ps = StartOfRound.Instance.allPlayerScripts;
                if (g.Victim < 0 || g.Victim >= ps.Length || ps[g.Victim] == null) return;
                Transform v = ps[g.Victim].transform;
                if (s.meshContainer != null)
                {
                    Vector3 look = v.position - s.transform.position; look.y = 0f;
                    if (look.sqrMagnitude > 0.01f)
                    {
                        Quaternion q = Quaternion.LookRotation(look);
                        if (s.IsOwner) { if (TurnTarget != null) TurnTarget.SetValue(s, q); }
                        else s.meshContainerServerRotation = q.eulerAngles;
                    }
                }
                ApplyLegRoles(s, v.position, g.Grip);
            }
            catch (Exception) { }
        }
    }

    [HarmonyPatch(typeof(SandSpiderAI), "LateUpdate")]
    internal static class JumperPosePatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(SandSpiderAI __instance) { try { Jumper.Pose(__instance); } catch (Exception) { } }
    }

    [HarmonyPatch(typeof(SandSpiderAI), "LateUpdate")]
    internal static class TrapdoorGripLegsPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(SandSpiderAI __instance) { TrapdoorGrip.Legs(__instance); }
    }

    // No ordinary bite while a trapdoor spider is holding someone at its lid (the tug-of-war decides).
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.OnCollideWithPlayer))]
    internal static class TrapdoorGripNoBitePatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(SandSpiderAI __instance) { return !TrapdoorGrip.Gripping(__instance); }
    }

    // Outdoor spiders: the trees. Which spiders wait in trees is decided the same way on every player's game (by the
    // spider's network id), so the host and the joiners never disagree about whether it should be buried or up a tree.
    internal static class TreePerch
    {
        private static GameObject[] trees;
        private static float builtAt = -999f;

        // Outdoor spiders that roam and stalk directly (no tree, no burying). Decided once per spider, the same on every game.
        // a proper scramble of the network id (splitmix64). The old multiply-and-shift moved by ~1 per id, so spiders
        // spawned close together (one round) nearly always got the same role (ids 123-130: all stalkers).
        private static ulong Mix(ulong x)
        {
            unchecked
            {
                x += 0x9E3779B97F4A7C15UL;
                x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
                x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
                return x ^ (x >> 31);
            }
        }

        internal static bool Roams(SandSpiderAI s)
        {
            if (s == null || Spiderling.Is(s)) return false;
            if (TrapdoorMinimum.IsForced(s)) return false; // placed as a guaranteed trapdoor spider
            if (!Plugin.TreeStalk.Value) return false;
            Unity.Netcode.NetworkObject no = s.NetworkObject;
            ulong id = no != null ? no.NetworkObjectId : (ulong)(uint)s.GetInstanceID();
            bool outd = Cocoon.SpiderOutdoors(s);
            float pct = outd ? Plugin.StalkDirectChance.Value : Plugin.IndoorStalkChance.Value;
            if (Mix(id ^ 0x51A1CUL) % 100UL < (ulong)Mathf.RoundToInt(pct)) return true;
            // in rain, storms and floods (TrapdoorNoSpawnWeather) the would-be trapdoor spiders stalk instead.
            return outd && Plugin.TrapdoorEnabled.Value && WeatherStopsTrapdoors() && !TreeRoll(s, id);
        }

        private static string weatherLogged = "";
        private static int weatherFrame = -1; private static bool weatherStop;
        internal static bool WeatherStopsTrapdoors()
        {
            if (Time.frameCount == weatherFrame) return weatherStop; // once per frame, not per spider per call
            weatherFrame = Time.frameCount; weatherStop = WeatherStopsNow();
            return weatherStop;
        }
        private static bool WeatherStopsNow()
        {
            try
            {
                string list = Plugin.TrapdoorNoSpawnWeather.Value;
                if (string.IsNullOrEmpty(list)) return false;
                LevelWeatherType w = TimeOfDay.Instance != null ? TimeOfDay.Instance.currentLevelWeather
                    : (StartOfRound.Instance != null && StartOfRound.Instance.currentLevel != null ? StartOfRound.Instance.currentLevel.currentWeather : LevelWeatherType.None);
                string name = w.ToString();
                bool stop = false;
                foreach (string part in list.Split(','))
                    if (string.Equals(part.Trim(), name, StringComparison.OrdinalIgnoreCase)) { stop = true; break; }
                string key = name + stop + (StartOfRound.Instance != null ? StartOfRound.Instance.randomMapSeed : 0);
                if (stop && key != weatherLogged) { weatherLogged = key; Plugin.Log.LogInfo("Trapdoor spiders: none today (weather " + name + "); they stalk instead."); }
                return stop;
            }
            catch (Exception) { return false; }
        }

        // The tree part of Chosen (without the roaming check), so Roams can use it without going round in a circle.
        private static bool TreeRoll(SandSpiderAI s, ulong id)
        {
            if (!Plugin.TreeEnabled.Value || Trees().Length == 0) return false;
            return Mix(id ^ 0x7EE5UL) % 100UL < (ulong)Mathf.RoundToInt(Plugin.TreeChance.Value);
        }

        internal static bool Chosen(SandSpiderAI s)
        {
            if (s == null || Spiderling.Is(s) || !Plugin.TreeEnabled.Value || TrapdoorMinimum.IsForced(s) || Roams(s)) return false;
            Unity.Netcode.NetworkObject no = s.NetworkObject;
            ulong id = no != null ? no.NetworkObjectId : (ulong)(uint)s.GetInstanceID();
            // a moon with no trees (Experimentation): a "tree" spider would only wander like a vanilla spider, so it
            // becomes a trapdoor spider instead. Same answer on every game (same moon, same trees).
            if (Trees().Length == 0) return false;
            return Mix(id ^ 0x7EE5UL) % 100UL < (ulong)Mathf.RoundToInt(Plugin.TreeChance.Value);
        }

        private static int treesKey = int.MinValue;
        internal static GameObject[] Trees()
        {
            try
            {
                // kept per moon visit (an empty list used to be rescanned and logged every call: 187 lines in 20 s).
                int key = StartOfRound.Instance != null ? StartOfRound.Instance.currentLevelID * 7919 ^ StartOfRound.Instance.randomMapSeed : 0;
                bool stale = trees == null || key != treesKey || (trees.Length > 0 && trees[0] == null)
                    || (trees.Length == 0 && Time.time - builtAt > 30f);
                if (stale)
                {
                    trees = GameObject.FindGameObjectsWithTag("Tree");
                    builtAt = Time.time; treesKey = key;
                    Plugin.Dbg("Tree perch: found " + trees.Length + " trees on this level.");
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Tree perch: could not list the trees: " + e.Message); trees = new GameObject[0]; }
            return trees;
        }

        // Two thin web lines from the top of the rope to the trunk (the tree only has a solid trunk, no branch to tie to).
        // They copy the rope's own look and are children of the rope, so they go when the rope does.
        private static void AddStrands(SetLineRendererPoints rope, Vector3 anchor, Vector3 trunkPoint)
        {
            try
            {
                LineRenderer lr = rope.GetComponent<LineRenderer>();
                if (lr == null) lr = rope.GetComponentInChildren<LineRenderer>();
                if (lr == null) { Plugin.Dbg("Tree spider: the rope has no line renderer to copy; no strands drawn."); return; }
                float[] rise = { 0.8f, -0.3f };
                for (int i = 0; i < rise.Length; i++)
                {
                    GameObject go = new GameObject("TreeWebStrand");
                    go.transform.SetParent(rope.transform, true);
                    LineRenderer s = go.AddComponent<LineRenderer>();
                    s.useWorldSpace = true;
                    s.positionCount = 2;
                    s.SetPosition(0, anchor);
                    s.SetPosition(1, new Vector3(trunkPoint.x, anchor.y + rise[i], trunkPoint.z));
                    s.sharedMaterial = lr.sharedMaterial;
                    s.startWidth = lr.startWidth; s.endWidth = lr.endWidth;
                    s.textureMode = lr.textureMode;
                    s.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Tree spider: could not draw the web strands: " + e.Message); }
        }

        // the rope's physics lets the cocoon settle well above where it was placed (seen: 3.9 m and 8 m up instead of
        // 1.6 m, out of reach for a rescue). Once it has settled, lower the rope's top by the difference (up to 3 times).
        private static IEnumerator SettleTreeHang(SetLineRendererPoints line, float groundY, float h)
        {
            float want = groundY + h;
            for (int pass = 0; pass < 3; pass++)
            {
                yield return new WaitForSeconds(pass == 0 ? 1.2f : 0.8f);
                if (line == null || line.target == null) yield break;
                float off = line.target.position.y - want;
                if (Mathf.Abs(off) < 0.2f) break;
                Vector3 top = line.transform.position;
                float newTop = Mathf.Max(top.y - off, want + 2f); // the rope's top always stays well above the victim
                line.transform.position = new Vector3(top.x, newTop, top.z);
                Plugin.Dbg("Tree hang: cocoon settled " + off.ToString("0.0") + " m off its height; rope top moved to " + (newTop - groundY).ToString("0.0") + " m up.");
            }
            yield return new WaitForSeconds(0.8f);
            if (line != null && line.target != null)
                Plugin.Log.LogInfo("Tree hang: cocoon now " + (line.target.position.y - groundY).ToString("0.0") + " m above the ground (wanted " + h.ToString("0.0") + ").");
        }

        // Hangs the spider's catch from the nearest tree (within 30 m): the rope's top is up in the tree beside the trunk and the
        // victim hangs below it, at the same height above the ground as a victim hung indoors (HangHeightAboveGround).
        // Returns false (and does nothing) when there is no tree to use; the caller then drops the cocoon on the ground.
        internal static bool TryHang(SandSpiderAI s, ref DeadBodyInfo held, ref bool decided)
        {
            try
            {
                if (s == null || held == null || held.bodyParts == null || held.bodyParts.Length <= 6 || s.hangBodyPhysicsPrefab == null) return false;
                Vector3 bodyPos = held.bodyParts[6].transform.position;
                GameObject best = null; float bd = 30f;
                foreach (GameObject tr in Trees())
                {
                    if (tr == null) continue;
                    Vector3 d = tr.transform.position - bodyPos; d.y = 0f;
                    if (d.magnitude < bd) { bd = d.magnitude; best = tr; }
                }
                if (best == null) return false;
                Vector3 from = new Vector3(bodyPos.x, bodyPos.y + 1f, bodyPos.z);
                Vector3 dir = new Vector3(best.transform.position.x, from.y, best.transform.position.z) - from;
                if (dir.sqrMagnitude < 0.01f) return false;
                dir.Normalize();
                RaycastHit hit;
                if (!Physics.Raycast(new Ray(from, dir), out hit, bd + 8f, 33554432, QueryTriggerInteraction.Ignore)) return false;
                Vector3 xz = hit.point - dir * Plugin.TreeHangOut.Value;
                // the ground under the hang point. The spider carries the body up the trunk, so a ray from above the body
                // started among the branches and hit one: the victim was hung ~9 m up, out of everyone's reach. Measure from
                // the spider's AI instead (it always stands on the ground), with the walkable-ground map as a fallback.
                RaycastHit floor;
                float aiY = s.transform.position.y;
                bool gotFloor = Physics.Raycast(new Vector3(xz.x, aiY + 2f, xz.z), Vector3.down, out floor, 8f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
                if (!gotFloor)
                {
                    UnityEngine.AI.NavMeshHit nh;
                    if (!UnityEngine.AI.NavMesh.SamplePosition(new Vector3(xz.x, aiY, xz.z), out nh, 4f, UnityEngine.AI.NavMesh.AllAreas)) return false;
                    floor = new RaycastHit { point = nh.position };
                }
                float h = Mathf.Max(Plugin.HangHeightAboveGround.Value, 0.5f);
                Vector3 anchor = new Vector3(xz.x, floor.point.y + Mathf.Max(Plugin.TreeHeight.Value, h + 2.5f), xz.z);
                Vector3 target = new Vector3(xz.x, floor.point.y + h, xz.z);

                Cocoon.OnBodyHung(held, s);
                SetLineRendererPoints line = UnityEngine.Object.Instantiate(s.hangBodyPhysicsPrefab, anchor, Quaternion.identity,
                    RoundManager.Instance.mapPropsContainer.transform).GetComponent<SetLineRendererPoints>();
                // the game's rope has a fixed length (made for ceilings): with its top 16 m up the victim stopped ~8.6 m
                // below it, out of reach. Read the rope's own length as it comes out of the prefab and keep the top within it.
                float ropeLen = (line.anchor != null && line.target != null) ? Vector3.Distance(line.anchor.position, line.target.position) : 0f;
                if (ropeLen < 2f) ropeLen = 8f;
                float topUp = Mathf.Min(anchor.y - floor.point.y, h + ropeLen - 0.4f);
                if (topUp < anchor.y - floor.point.y - 0.01f)
                {
                    anchor = new Vector3(anchor.x, floor.point.y + topUp, anchor.z);
                    line.transform.position = anchor;
                }
                line.target.position = target;
                held.attachedTo = line.target;
                decided = false;
                // the solid trunk is wider than the trunk you can see up there, so the strands go further in (as far as TreeGap)
                AddStrands(line, anchor, hit.point + dir * (0.3f + Mathf.Max(0f, -Plugin.TreeGap.Value)));
                held.bodyAudio.volume = 0.8f;
                held.bodyAudio.PlayOneShot(s.hangPlayerSFX);
                held = null;
                CocoonRunner.Run(SettleTreeHang(line, floor.point.y, h)); // td28
                Plugin.Log.LogInfo("Tree spider: hangs its catch from '" + best.name + "' (" + bd.ToString("0") + " m away), rope top "
                    + (anchor.y - floor.point.y).ToString("0.0") + " m up (rope " + ropeLen.ToString("0.0") + " m), victim " + h.ToString("0.0") + " m above the ground at y " + floor.point.y.ToString("0.0") + ".");
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Tree hang failed: " + e);
                return false;
            }
        }
    }

    // A spider inside the facility climbs to the ceiling, turns invisible and drops on whoever walks beneath it.
    // The model is raised the same way the trapdoor spider's is lowered; after the drop the game's own chase,
    // bite, wrap and hang take over (and this mod's venom, cocoon and rescue with them).
    internal static class Ceiling
    {
        internal enum Mode { Walk, Rising, Waiting, Dropping, Done, Stalk, Web, Grab }

        internal class CS
        {
            public Mode M = Mode.Walk;
            public Vector3 Node; public bool HasNode;
            public float Height, Goal, Since, NextPick, FallSpeed;
            public bool Skip;
            public float NextLog;
            public float Roll;
            public float Goal0;
            public float DropFrom, DropRoll;
            public bool Tree;                 // outdoors: clinging to a trunk instead of a ceiling
            public Vector3 TreePos, WallP, WallN; public bool HasWall;
            public float Stand = 1f;          // how far the body's pivot sits out from the trunk surface
            public float Turn;                // 0 = head up the trunk, 1 = turned right round to face down
            public float CeilY = -99999f;
            public float ArriveAt = -1f;      // when the (invisible) AI reached the climb spot, to let the body catch up
            public float Opacity = 1f;
            public bool FadeActive;
            public PlayerControllerB Target;
            public bool Stalk;                // the drop in progress ends in a stalk, not a chase
            public PlayerControllerB StalkTarget;
            public float StalkMin = 999f, StalkMinFor = -1f; // closest the spider got to its stalk target, this stalk
            public PlayerControllerB GrabTarget; public float GrabCoolUntil = -1f; public int GrabCoolFor = -1; // stalker grab (after the web)
            public float Meter, CloseSince = -1f; public bool Frozen, StalkLogged, Roam, Cloaked; public float CloakOp = 1f; public float WebT, WebBlocked; public Dictionary<int, Vector2> PrevAng = new Dictionary<int, Vector2>();
            public List<Renderer> Hidden = new List<Renderer>();
            public SandSpiderAI Spider;
        }

        private static readonly Dictionary<int, CS> All = new Dictionary<int, CS>();
        private static readonly System.Reflection.MethodInfo LookAtF = AccessTools.Method(typeof(SandSpiderAI), "SetSpiderLookAtPosition");
        private static readonly System.Reflection.MethodInfo CalcMeshPath = AccessTools.Method(typeof(SandSpiderAI), "CalculateSpiderPathToPosition");
        private static readonly System.Reflection.FieldInfo HeldBody = AccessTools.Field(typeof(SandSpiderAI), "currentlyHeldBody");
        private static readonly System.Reflection.FieldInfo ChaseTimerF = AccessTools.Field(typeof(SandSpiderAI), "chaseTimer");
        private static readonly System.Reflection.FieldInfo WatchF = AccessTools.Field(typeof(SandSpiderAI), "watchFromDistance");

        // ---- DIAGNOSTICS for the "spider sits on the player and cannot attack" bug ----
        private sealed class DiagState { public Mode LastMode; public int LastState = -99; public float Next; public bool Inited; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, DiagState> DiagStates
            = new System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, DiagState>();

        private static float YawOf(Transform tr) { return tr == null ? 0f : tr.eulerAngles.y; }

        // A targetable player within this many metres sideways, on the spider's floor (inside: within 6 m up/down).
        private static bool SomeoneNear(SandSpiderAI s, float metres)
        {
            Vector3 sp = s.transform.position;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !s.PlayerIsTargetable(p)) continue;
                Vector3 pp = p.transform.position;
                if (Mathf.Abs(pp.y - sp.y) > 6f) continue;
                if (new Vector2(pp.x - sp.x, pp.z - sp.z).sqrMagnitude < metres * metres) return true;
            }
            return false;
        }

        internal static void Diag(SandSpiderAI s)
        {
            if (s == null || s.isEnemyDead || !Plugin.DebugLogging.Value || !Plugin.VerboseLogs.Value) return;
            CS cs = Get(s, false);
            if (cs == null) return;
            DiagState d = DiagStates.GetOrCreateValue(s);
            int bs = s.currentBehaviourStateIndex;
            string id = s.GetInstanceID().ToString();
            bool changed = !d.Inited || d.LastMode != cs.M || d.LastState != bs;
            // nearest targetable player
            PlayerControllerB near = null; float nd = 9999f;
            PlayerControllerB[] ps = StartOfRound.Instance.allPlayerScripts;
            for (int i = 0; i < ps.Length; i++)
            {
                PlayerControllerB p = ps[i];
                if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                float dd = Vector3.Distance(new Vector3(p.transform.position.x, s.transform.position.y, p.transform.position.z), s.transform.position);
                if (dd < nd) { nd = dd; near = p; }
            }
            bool close = near != null && nd < 2.6f;
            if (!changed && !(close && Time.time >= d.Next)) return;
            if (close) d.Next = Time.time + 0.5f;
            Transform m = s.meshContainer;
            float gy = YawOf(s.transform), my = YawOf(m);
            float yawDiff = Mathf.Abs(Mathf.DeltaAngle(gy, my));
            float meshToGhost = m != null ? Vector3.Distance(m.position, s.transform.position) : -1f;
            UnityEngine.AI.NavMeshAgent ag = s.agent;
            object chase = ChaseTimerF != null ? ChaseTimerF.GetValue(s) : null;
            object watch = WatchF != null ? WatchF.GetValue(s) : null;
            string tgt = s.targetPlayer != null ? s.targetPlayer.playerClientId.ToString() : "none";
            string why = changed ? ("CHANGE " + (d.Inited ? d.LastMode + "/" + d.LastState + " -> " : "first -> ")) : "NEAR";
            Plugin.Verbose("Spider diag [" + id + "] " + why + cs.M + "/state " + bs
                + " | nearest player " + (near != null ? near.playerClientId.ToString() : "-") + " at " + nd.ToString("0.0") + " m"
                + (near != null ? " (targetable " + s.PlayerIsTargetable(near) + ", cocooned " + Cocoon.IsCocooned(near) + ", venomed " + Cocoon.IsVenomed(near) + ", immune " + Cocoon.IsImmune(near) + ")" : "")
                + " | target " + tgt + " chaseTimer " + (chase != null ? ((float)chase).ToString("0.0") : "-") + " watchFromDistance " + watch
                + " | ghostYaw " + gy.ToString("0") + " meshYaw " + my.ToString("0") + " diff " + yawDiff.ToString("0")
                + " | mesh-to-ghost " + meshToGhost.ToString("0.0") + " m, meshTarget-to-ghost " + (m != null ? Vector3.Distance(s.meshContainerTarget, s.transform.position).ToString("0.0") : "-")
                + " | agent " + (ag != null ? "en=" + ag.enabled + " onMesh=" + (ag.enabled && ag.isOnNavMesh) + " stopped=" + (ag.enabled && ag.isStopped) + " speed=" + ag.speed.ToString("0.0") + " vel=" + ag.velocity.magnitude.ToString("0.0") + " path=" + (ag.enabled ? ag.pathStatus.ToString() : "-") : "none")
                + " | spiderSpeed " + s.spiderSpeed.ToString("0.0") + " special " + s.inSpecialAnimation + " stun " + s.stunNormalizedTimer.ToString("0.0")
                + " | tree " + cs.Tree + " roam " + cs.Roam + " frozen " + cs.Frozen + " web " + SpiderWeb.IsActive(s));
            d.LastMode = cs.M; d.LastState = bs; d.Inited = true;
        }

        internal static List<CS> AllStates() { return new List<CS>(All.Values); }

        internal static CS Get(SandSpiderAI s, bool create)
        {
            CS cs;
            if (s == null) return null;
            int id = s.GetInstanceID();
            if (!All.TryGetValue(id, out cs) && create) { cs = new CS { Since = Time.time, Spider = s }; All[id] = cs; Roll(cs); }
            return cs;
        }

        internal static bool Applies(SandSpiderAI s)
        {
            return Plugin.CeilingEnabled.Value && s != null && !s.isEnemyDead && !Spiderling.Is(s) && (!Cocoon.SpiderOutdoors(s) || TreePerch.Chosen(s) || TreePerch.Roams(s));
        }

        private static void Roll(CS cs)
        {
            cs.Skip = UnityEngine.Random.Range(0f, 100f) >= Plugin.CeilingChance.Value;
            cs.Since = Time.time;
        }

        // True while the spider is on its way to, or up in, the ceiling: it must not notice players or lay webs.
        internal static bool Ambushing(SandSpiderAI s)
        {
            if (!Applies(s)) return false;
            CS cs = Get(s, false);
            if (Cocoon.SpiderOutdoors(s) && TreePerch.Roams(s)) return s.currentBehaviourStateIndex == 0; // a roaming stalker never spots or webs on its own
            if (cs == null || cs.Skip || s.currentBehaviourStateIndex != 0) return false;
            return cs.M == Mode.Rising || cs.M == Mode.Waiting || cs.M == Mode.Stalk || cs.M == Mode.Web || (cs.M == Mode.Walk && cs.HasNode);
        }

        // A roaming stalker (any location) never spots players by itself; the stalk is what starts the attack.
        internal static bool Stalker(SandSpiderAI s)
        {
            return Applies(s) && s.currentBehaviourStateIndex == 0 && TreePerch.Roams(s);
        }

        private static void SetHidden(SandSpiderAI s, CS cs, bool hide)
        {
            try
            {
                if (hide)
                {
                    if (cs.Hidden.Count > 0) return;
                    foreach (Renderer r in s.GetComponentsInChildren<Renderer>(false))
                        if (r != null && r.enabled) { cs.Hidden.Add(r); r.enabled = false; }
                }
                else
                {
                    foreach (Renderer r in cs.Hidden) if (r != null) r.enabled = true;
                    cs.Hidden.Clear();
                }
            }
            catch (Exception) { }
        }

        private static float lastCeilY = -99999f;

        // The ceiling above a spot, as a height to raise the spider by; negative if there is no usable ceiling.
        private static float GoalAbove(Vector3 pos)
        {
            RaycastHit hit;
            if (Physics.Raycast(new Ray(pos + Vector3.up * 0.5f, Vector3.up), out hit, 30f, 256))
            {
                lastCeilY = hit.point.y;
                return hit.distance - 2f; // a first estimate; the climb is then fitted to the real feet
            }
            lastCeilY = -99999f;
            return -1f;
        }

        internal static bool Interval(SandSpiderAI s)
        {
            if (Applies(s) && s.IsOwner && s.currentBehaviourStateIndex == 2 && s.targetPlayer != null)
            {
                // just let go of this player after a grab: leave them alone for the cooldown (no chase straight back in).
                CS cc = Get(s, false);
                if (cc != null && Time.time < cc.GrabCoolUntil && (int)s.targetPlayer.playerClientId == cc.GrabCoolFor)
                {
                    s.targetPlayer = null;
                    s.SwitchToBehaviourState(0);
                }
            }
            if (!Applies(s) || !s.IsOwner || s.currentBehaviourStateIndex != 0) return true;
            if (HeldBody != null && HeldBody.GetValue(s) != null) return true;
            CS cs = Get(s, true);
            // it bit someone while walking about (not from the ceiling): go after them instead of carrying on to
            // its next ceiling spot. Before, it walked 25 m away and was too far to fetch the victim when they collapsed.
            if (cs.M == Mode.Walk && !cs.Roam)
            {
                PlayerControllerB bitten = Cocoon.VenomVictimOf(s);
                if (bitten != null)
                {
                    s.targetPlayer = bitten;
                    if (WatchF != null) WatchF.SetValue(s, false);
                    if (ChaseTimerF != null) ChaseTimerF.SetValue(s, 12.5f);
                    s.SwitchToBehaviourState(2);
                    cs.M = Mode.Done; cs.HasNode = false; cs.Since = Time.time;
                    Plugin.Log.LogInfo("Ceiling spider: bit player " + bitten.playerClientId + " on the way to its spot; it follows them instead.");
                    return true;
                }
            }
            if (cs.M == Mode.Done)
            {
                cs.M = Mode.Walk; cs.HasNode = false; Roll(cs);
            }
            cs.Roam = TreePerch.Roams(s);
            if (cs.Roam && cs.M == Mode.Walk)
            {
                // Roaming stalker: wanders as normal; a player nearby who is not looking at it starts the stalk.
                if (Plugin.TreeStalk.Value && Time.time - cs.Since > 20f)
                {
                    bool outd = Cocoon.SpiderOutdoors(s);
                    PlayerControllerB cand = null; float cd = outd ? Plugin.StalkTriggerMeters.Value : Plugin.IndoorStalkTriggerMeters.Value;
                    Vector3 sp0 = s.transform.position;
                    PlayerControllerB[] ps = StartOfRound.Instance.allPlayerScripts;
                    for (int i = 0; i < ps.Length; i++)
                    {
                        PlayerControllerB p = ps[i];
                        if (p == null || !s.PlayerIsTargetable(p)) continue;
                        Vector3 pp = p.transform.position;
                        float d = Vector2.Distance(new Vector2(pp.x, pp.z), new Vector2(sp0.x, sp0.z));
                        if (d >= cd) continue;
                        if (!outd && Mathf.Abs(pp.y - sp0.y) > 3f) continue; // inside: another floor does not count
                        float ang;
                        if (SeenBy(p, sp0 + Vector3.up * 0.7f, out ang)) continue;
                        cd = d; cand = p;
                    }
                    if (cand != null)
                    {
                        cs.StalkTarget = cand; cs.StalkLogged = false; cs.Meter = 0f; cs.Frozen = false; cs.CloseSince = -1f;
                        cs.M = Mode.Stalk; cs.Since = Time.time;
                        Plugin.Log.LogInfo("Roaming spider: starts stalking player " + cand.playerClientId + " (" + cd.ToString("0.0") + " m away).");
                    }
                }
                if (cs.M == Mode.Walk) return true;
            }
            if (cs.M == Mode.Web || cs.M == Mode.Grab)
            {
                s.destination = s.transform.position;
                s.movingTowardsTargetPlayer = false;
                if (!s.inSpecialAnimation && s.agent.enabled && s.agent.isOnNavMesh) s.agent.SetDestination(s.destination);
                s.SyncPositionToClients();
                return false;
            }
            if (cs.M == Mode.Stalk)
            {
                if (cs.StalkTarget == null || cs.StalkTarget.isPlayerDead) { Plugin.Log.LogInfo("Stalk: target gone (interval)."); cs.M = Mode.Walk; cs.HasNode = false; return true; }
                s.destination = cs.Frozen ? s.transform.position : cs.StalkTarget.transform.position;
                s.movingTowardsTargetPlayer = false;
                if (!s.inSpecialAnimation && s.agent.enabled && s.agent.isOnNavMesh) s.agent.SetDestination(s.destination);
                s.SyncPositionToClients();
                return false;
            }
            if (cs.Skip)
            {
                if (Time.time - cs.Since > 60f) Roll(cs);
                return true;
            }
            if (cs.M == Mode.Walk)
            {
                if (!cs.HasNode && Time.time >= cs.NextPick)
                {
                    cs.NextPick = Time.time + 1f;
                    PickNode(s, cs);
                }
                if (cs.HasNode)
                {
                    s.destination = cs.Node;
                    s.agent.speed = 4.25f; s.spiderSpeed = 4.25f;
                    bool agentThere = Vector3.Distance(s.transform.position, cs.Node) < 1.6f;
                    bool timedOut = Time.time - cs.Since > 45f;
                    float modelGap = 0f;
                    if (s.meshContainer != null)
                    {
                        Vector3 mp = s.meshContainer.position, tp = s.transform.position;
                        modelGap = Vector2.Distance(new Vector2(mp.x, mp.z), new Vector2(tp.x, tp.z));
                    }
                    // the visible body walks behind the AI (often 5 m, up to 20+ m). Before, it was teleported onto
                    // the AI the moment the AI arrived; anyone watching saw it jump. Now the AI waits at the spot for up
                    // to 8 s while the body walks the rest of the way, and only a body that is truly stuck gets moved.
                    bool bodyLate = false;
                    if (agentThere && !timedOut && modelGap > 0.6f)
                    {
                        if (cs.ArriveAt < 0f) cs.ArriveAt = Time.time;
                        bodyLate = Time.time - cs.ArriveAt < 8f;
                    }
                    if ((agentThere || timedOut) && !bodyLate)
                    {
                        // The visible model trails behind the real spider and can get stuck (on a door, say).
                        // Bring it onto the real spider before the climb starts.
                        float waited = cs.ArriveAt >= 0f ? Time.time - cs.ArriveAt : 0f;
                        cs.ArriveAt = -1f;
                        if (modelGap > 0.6f && s.meshContainer != null)
                        {
                            Vector3 tp = s.transform.position;
                            s.meshContainerPosition = tp;
                            s.meshContainer.position = tp;
                            s.meshContainerTarget = tp;
                            Plugin.Log.LogInfo("Ceiling spider: its body was " + modelGap.ToString("0.0") + " m behind" + (waited > 0f ? " after waiting " + waited.ToString("0.0") + " s for it" : "") + "; moved it onto the spider before the climb.");
                        }
                        else if (waited > 0f) Plugin.Log.LogInfo("Ceiling spider: its body caught up by itself (" + waited.ToString("0.0") + " s).");
                        float goal = cs.Tree ? TreeGoal(s, cs) : GoalAbove(s.transform.position);
                        if (goal >= 0.5f)
                        {
                            cs.Goal = goal; cs.Goal0 = goal; cs.CeilY = lastCeilY; cs.M = Mode.Rising; cs.Since = Time.time;
                            Plugin.Log.LogInfo("Ceiling spider: climbing up " + goal.ToString("0.0") + " m to the ceiling.");
                        }
                        else { cs.HasNode = false; cs.Since = Time.time; }
                    }
                }
            }
            if (cs.M == Mode.Rising || cs.M == Mode.Waiting || cs.M == Mode.Dropping)
            {
                s.destination = s.transform.position;
                s.agent.speed = 0f; s.spiderSpeed = 0f;
            }
            s.movingTowardsTargetPlayer = false;
            if (!s.inSpecialAnimation && s.agent.enabled && s.agent.isOnNavMesh) s.agent.SetDestination(s.destination);
            s.SyncPositionToClients();
            bool up = cs.M == Mode.Rising || cs.M == Mode.Waiting || cs.M == Mode.Dropping;
            if (up) s.meshContainerTarget = s.meshContainerPosition; // the path would start from the raised model and drag it upward
            else if (s.navigateMeshTowardsPosition && CalcMeshPath != null && !((cs.Tree || cs.Roam) && (cs.M == Mode.Walk || cs.M == Mode.Stalk || cs.M == Mode.Web))) CalcMeshPath.Invoke(s, null);
            return false;
        }

        // Outdoors: the "ceiling" is the underside of a tree's branches. Pick a tree, then walk to its foot.
        private static bool PickTree(SandSpiderAI s, CS cs)
        {
            GameObject[] ts = TreePerch.Trees();
            if (ts.Length == 0 || RoundManager.Instance == null) return false;
            Vector3 here = s.transform.position;
            for (int tries = 0; tries < 12; tries++)
            {
                GameObject tr = ts[UnityEngine.Random.Range(0, ts.Length)];
                if (tr == null) continue;
                float d = Vector3.Distance(tr.transform.position, here);
                if (d < 6f || d > 50f) continue;
                Vector3 np = RoundManager.Instance.GetNavMeshPosition(tr.transform.position, default(UnityEngine.AI.NavMeshHit), 5f, s.agent.areaMask);
                if (np == Vector3.zero) continue;
                if (s.SetDestinationToPosition(np, true))
                {
                    cs.Node = np; cs.HasNode = true; cs.M = Mode.Walk; cs.Since = Time.time; cs.TreePos = tr.transform.position;
                    Plugin.Log.LogInfo("Tree spider: heading to a tree " + d.ToString("0") + " m away ('" + tr.name + "').");
                    return true;
                }
            }
            return false;
        }

        // Outdoors: a ray from the spider, level with a given height, straight at the tree it chose (tree layer only).
        private static bool FindTrunk(SandSpiderAI s, CS cs, float h, out RaycastHit hit)
        {
            Vector3 dir = cs.TreePos - s.transform.position; dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = s.transform.forward;
            dir.Normalize();
            return Physics.Raycast(new Ray(s.transform.position + Vector3.up * h, dir), out hit, 9f, 33554432, QueryTriggerInteraction.Ignore);
        }

        // Outdoors: the trunk is what it clings to. Returns how far to climb, or -1 when there is no trunk here.
        private static float TreeGoal(SandSpiderAI s, CS cs)
        {
            RaycastHit hit;
            if (!FindTrunk(s, cs, 1.5f, out hit))
            {
                Plugin.Dbg("Tree spider: no trunk to cling to at that spot; picking another tree.");
                return -1f;
            }
            Vector3 n = hit.normal; n.y = 0f;
            if (n.sqrMagnitude < 0.01f) { n = s.transform.position - hit.point; n.y = 0f; }
            cs.WallP = hit.point; cs.WallN = n.normalized; cs.HasWall = true; cs.Stand = 1f; cs.Turn = 0f;
            Plugin.Dbg("Tree spider: trunk '" + hit.collider.name + "' (layer " + hit.collider.gameObject.layer + ", tag " + hit.collider.tag
                + ") " + hit.distance.ToString("0.0") + " m away; climbing " + Plugin.TreeHeight.Value.ToString("0.0") + " m up it.");
            lastCeilY = -99999f;
            return Plugin.TreeHeight.Value;
        }

        // Puts each foot where it grips the trunk. First the feet are spread in or out (TreeLegSpread), then each one is
        // sent along the trunk's curve: a ray from outside, aimed at the tree's middle, finds the surface to plant it on,
        // so the outer feet wrap round the sides instead of sticking out past them. f = how far it has gone onto the trunk.
        private static void LegsOnTrunk(SandSpiderAI s, CS cs, float f)
        {
            try
            {
                if (s.legTargets == null || s.legDefaultPositions == null || s.meshContainer == null) return;
                Transform mc = s.meshContainer;
                Vector3 up = mc.up;
                Vector3 pivot = mc.position + up;
                float spread = Mathf.Lerp(1f, Plugin.TreeLegSpread.Value / 100f, f);
                Vector3 n = cs.HasWall ? cs.WallN : up;
                for (int i = 0; i < s.legTargets.Length && i < s.legDefaultPositions.Length; i++)
                {
                    Transform lt = s.legTargets[i]; Transform df = s.legDefaultPositions[i];
                    if (lt == null || df == null) continue;
                    Vector3 d = df.position - pivot;
                    Vector3 dn = up * Vector3.Dot(d, up);
                    Vector3 foot = pivot + dn + (d - dn) * spread;
                    Vector3 res = foot;
                    if (f > 0.01f && cs.HasWall)
                    {
                        Vector3 o = foot + n * 2f;
                        Vector3 dir = new Vector3(cs.TreePos.x, o.y, cs.TreePos.z) - o; dir.y = 0f;
                        if (dir.sqrMagnitude > 0.01f)
                        {
                            dir.Normalize();
                            RaycastHit hit;
                            if (Physics.Raycast(new Ray(o, dir), out hit, 5f, 33554432, QueryTriggerInteraction.Ignore))
                                res = hit.point - dir * Plugin.TreeGap.Value;
                        }
                    }
                    lt.position = Vector3.Lerp(foot, res, f);
                }
            }
            catch (Exception) { }
        }

        // Keeps the trunk's surface point up to date at the height the body is at (trunks lean and taper).
        private static void UpdateWall(SandSpiderAI s, CS cs)
        {
            RaycastHit hit;
            if (!FindTrunk(s, cs, cs.Height + 1f, out hit)) return;
            cs.WallP = hit.point;
            Vector3 n = hit.normal; n.y = 0f;
            if (n.sqrMagnitude > 0.01f) cs.WallN = n.normalized;
            cs.HasWall = true;
        }

        // Head up, back away from the trunk, feet on it. f = 0 is standing normally, 1 = fully on the trunk.
        // The body turns about a point 1 m above where it stands, and that point slides out to the trunk as it climbs.
        private static void ApplyTrunk(SandSpiderAI s, CS cs, float f, Vector3 basePos)
        {
            Transform mc = s.meshContainer;
            if (mc == null) return;
            f = Mathf.Clamp01(f);
            RollHolder h = Rolls.GetOrCreateValue(s);
            h.Pre = mc.rotation; h.Has = true;
            Vector3 n = cs.HasWall ? cs.WallN : (s.transform.position - cs.TreePos);
            n.y = 0f;
            n = n.sqrMagnitude > 0.01f ? n.normalized : Vector3.forward;
            Quaternion level = Quaternion.Euler(0f, mc.eulerAngles.y, 0f);
            if (cs.M == Mode.Rising)
                cs.Turn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((cs.Height - cs.Goal0 * 0.8f) / Mathf.Max(0.01f, cs.Goal0 * 0.2f)));
            else if (cs.M == Mode.Waiting) cs.Turn = 1f;
            float g = cs.M == Mode.Dropping ? cs.Turn * f : cs.Turn;
            // Turning about the trunk's own normal keeps the feet on the trunk: the head swings round the side to point down.
            Vector3 fwd = Quaternion.AngleAxis(180f * g, n) * Vector3.up;
            Quaternion target = Quaternion.LookRotation(fwd, n);
            Quaternion r = Quaternion.Slerp(level, target, f);
            Vector3 pivotLevel = basePos + Vector3.up * (1f + cs.Height);
            Vector3 pivotWall = (cs.HasWall ? cs.WallP : pivotLevel) + n * cs.Stand;
            pivotWall.y = pivotLevel.y;
            Vector3 pivot = Vector3.Lerp(pivotLevel, pivotWall, f);
            mc.rotation = r;
            mc.position = pivot - r * Vector3.up;
        }

        // How far the feet stand off the trunk surface (average, in metres). NaN if there is nothing to measure.
        private static float FootDot(SandSpiderAI s, CS cs)
        {
            float sum = 0f; int n = 0;
            try
            {
                if (s.legDefaultPositions != null && cs.HasWall)
                    foreach (Transform lt in s.legDefaultPositions)
                        if (lt != null) { sum += Vector3.Dot(lt.position - cs.WallP, cs.WallN); n++; }
            }
            catch (Exception) { }
            return n > 0 ? sum / n : float.NaN;
        }

        // Once nearly up, nudge the body in or out until the feet just touch the trunk.
        private static void FitTrunk(SandSpiderAI s, CS cs)
        {
            if ((cs.M != Mode.Rising && cs.M != Mode.Waiting) || cs.Height < cs.Goal0 * 0.75f) return;
            float d = FootDot(s, cs);
            if (float.IsNaN(d)) return;
            cs.Stand = Mathf.Clamp(cs.Stand - (d - Plugin.TreeGap.Value) * 0.5f, -2f, 4f);
        }

        private static bool PickNode(SandSpiderAI s, CS cs)
        {
            cs.Tree = Cocoon.SpiderOutdoors(s);
            if (cs.Tree) return PickTree(s, cs);
            if (s.allAINodes == null || s.allAINodes.Length == 0) return false;
            Vector3 here = s.transform.position;
            for (int tries = 0; tries < 12; tries++)
            {
                GameObject n = s.allAINodes[UnityEngine.Random.Range(0, s.allAINodes.Length)];
                if (n == null) continue;
                float d = Vector3.Distance(n.transform.position, here);
                if (d < 6f || d > 50f) continue;
                if (GoalAbove(n.transform.position) < 0.5f) continue;
                if (s.SetDestinationToPosition(n.transform.position, true))
                {
                    cs.Node = n.transform.position; cs.HasNode = true; cs.M = Mode.Walk; cs.Since = Time.time;
                    cs.ArriveAt = -1f;
                    Plugin.Log.LogInfo("Ceiling spider: heading to a spot " + d.ToString("0") + " m away to climb the ceiling.");
                    return true;
                }
            }
            if (Time.time - lastNoSpot > 10f)
            {
                lastNoSpot = Time.time;
                Plugin.Dbg("Ceiling spider: found no spot with a ceiling within reach (outdoors: " + s.isOutside + ", nodes: " + s.allAINodes.Length + ", at " + here + "); it stays put.");
            }
            return false;
        }

        private static float lastNoSpot = -100f;

        internal static void Frame(SandSpiderAI s)
        {
            if (s == null || s.isEnemyDead || !s.IsOwner) return;
            CS cs = Get(s, false);
            if (cs == null || !Applies(s)) return;
            float dt = Time.deltaTime;

            // The model must stay where it is while it is up there (otherwise it keeps walking after its goal).
            if (cs.M == Mode.Rising || cs.M == Mode.Waiting || cs.M == Mode.Dropping) s.meshContainerTarget = s.meshContainerPosition;

            // Something else took over (it was hit, say): come down at once.
            if ((cs.M == Mode.Rising || cs.M == Mode.Waiting) && s.currentBehaviourStateIndex != 0)
            {
                cs.M = Mode.Dropping; cs.FallSpeed = 0f; cs.Target = null; SetHidden(s, cs, false);
            }
            if ((cs.M == Mode.Stalk || cs.M == Mode.Web) && s.currentBehaviourStateIndex != 0)
            {
                Plugin.Log.LogInfo("Stalk: ended because the spider's behaviour state is now " + s.currentBehaviourStateIndex + ".");
                if (cs.M == Mode.Web) SpiderWeb.Stop(s);
                cs.M = Mode.Done;
            }
            if (cs.M == Mode.Grab && cs.GrabTarget != null && Cocoon.IsCocooned(cs.GrabTarget))
            {
                // the venom ran out during the grab and they were wrapped: the spider has them (the grab's own end message follows)
                cs.M = Mode.Done; cs.GrabTarget = null; cs.Since = Time.time;
            }
            if (cs.M == Mode.Grab && s.currentBehaviourStateIndex != 0)
            {
                int gid = cs.GrabTarget != null ? (int)cs.GrabTarget.playerClientId : -1;
                Plugin.Log.LogInfo("Stalker grab: the spider lets go of player " + gid + " (it was hit).");
                if (gid >= 0) TrapdoorGrip.Send(s.NetworkObjectId, gid, 0f, TrapdoorGrip.Abort);
                cs.GrabTarget = null; cs.M = Mode.Done;
                float cool = Mathf.Max(0f, Plugin.StalkGrabCooldownSeconds.Value);
                cs.GrabCoolUntil = Time.time + cool; cs.GrabCoolFor = gid;
            }
            switch (cs.M)
            {
                case Mode.Rising:
                    cs.Height = Mathf.MoveTowards(cs.Height, cs.Goal, Plugin.CeilingRiseSpeed.Value * dt);
                    if (Mathf.Abs(cs.Height - cs.Goal) < 0.03f && cs.Height >= cs.Goal0 * 0.75f)
                    {
                        cs.M = Mode.Waiting; cs.Since = Time.time;
                        Plugin.Log.LogInfo("Ceiling spider: in place, waiting (highest foot at " + TopY(s).ToString("0.00") + ", ceiling at " + cs.CeilY.ToString("0.00") + ").");
                    }
                    break;
                case Mode.Waiting:
                {
                    PlayerControllerB hit = null; float best = Plugin.CeilingTriggerMeters.Value;
                    PlayerControllerB[] players = StartOfRound.Instance.allPlayerScripts;
                    Vector3 sp = s.transform.position;
                    for (int i = 0; i < players.Length; i++)
                    {
                        PlayerControllerB p = players[i];
                        if (p == null || !s.PlayerIsTargetable(p)) continue;
                        Vector3 pp = p.transform.position;
                        float dy = pp.y - sp.y;
                        if (dy < -1.5f || dy > cs.Height) continue;
                        float d = Vector2.Distance(new Vector2(pp.x, pp.z), new Vector2(sp.x, sp.z));
                        if (d >= best) continue;
                        Vector3 eye = p.gameplayCamera != null ? p.gameplayCamera.transform.position : pp + Vector3.up * 1.6f;
                        if (Physics.Linecast(eye, sp + Vector3.up * (cs.Height + 1f), 256, QueryTriggerInteraction.Ignore)) continue;
                        best = d; hit = p;
                    }
                    if (hit == null && cs.Tree && Plugin.TreeStalk.Value)
                    {
                        PlayerControllerB cand = null; float cd = Plugin.StalkTriggerMeters.Value;
                        Vector3 top = sp + Vector3.up * cs.Height;
                        for (int i = 0; i < players.Length; i++)
                        {
                            PlayerControllerB p = players[i];
                            if (p == null || !s.PlayerIsTargetable(p)) continue;
                            Vector3 pp = p.transform.position;
                            float d = Vector2.Distance(new Vector2(pp.x, pp.z), new Vector2(sp.x, sp.z));
                            if (d >= cd) continue;
                            float ang;
                            if (SeenBy(p, top, out ang)) continue;
                            cd = d; cand = p;
                        }
                        if (cand != null)
                        {
                            cs.Stalk = true; cs.Target = cand; cs.M = Mode.Dropping; cs.FallSpeed = 0f; cs.Since = Time.time;
                            SetHidden(s, cs, false);
                            Plugin.Log.LogInfo("Tree spider: comes down to stalk player " + cand.playerClientId + " (" + cd.ToString("0.0") + " m from the tree).");
                            break;
                        }
                    }
                    if (hit != null)
                    {
                        cs.Target = hit; cs.M = Mode.Dropping; cs.FallSpeed = 0f; cs.Since = Time.time;
                        SetHidden(s, cs, false);
                        Plugin.Log.LogInfo("Ceiling spider: drops on player " + hit.playerClientId + " (" + best.ToString("0.0") + " m beneath it).");
                    }
                    else if (Time.time - cs.Since > Plugin.CeilingRelocateSeconds.Value && !cs.Tree && SomeoneNear(s, 10f))
                    {
                        cs.Since = Time.time - Plugin.CeilingRelocateSeconds.Value + 15f; // someone is about: keep waiting a while longer
                    }
                    else if (Time.time - cs.Since > Plugin.CeilingRelocateSeconds.Value)
                    {
                        cs.Target = null; cs.M = Mode.Dropping; cs.FallSpeed = 0f; cs.Since = Time.time;
                        SetHidden(s, cs, false);
                        Plugin.Log.LogInfo("Ceiling spider: nobody came; coming down to find another spot.");
                    }
                    break;
                }
                case Mode.Dropping:
                    if (cs.DropFrom <= 0f) { cs.DropFrom = Mathf.Max(cs.Height, 0.01f); cs.DropRoll = cs.Roll; }
                    // moving house (no target): it climbs down at its climbing speed instead of falling like a stone.
                    if (cs.Target == null && !cs.Stalk) cs.FallSpeed = Plugin.CeilingRiseSpeed.Value;
                    else cs.FallSpeed += 22f * dt;
                    cs.Height = Mathf.Max(0f, cs.Height - cs.FallSpeed * dt);
                    if (cs.Height <= 0.01f)
                    {
                        cs.Height = 0f; cs.DropFrom = 0f;
                        SetHidden(s, cs, false);
                        bool stalkIt = cs.Stalk; cs.Stalk = false;
                        if (stalkIt && cs.Target != null && !cs.Target.isPlayerDead)
                        {
                            cs.StalkTarget = cs.Target; cs.StalkLogged = false; cs.Meter = 0f; cs.Frozen = false; cs.CloseSince = -1f; cs.M = Mode.Stalk;
                            Plugin.Log.LogInfo("Tree spider: down from the tree, stalking player " + cs.Target.playerClientId + ".");
                        }
                        else if (cs.Target != null && !cs.Target.isPlayerDead)
                        {
                            s.targetPlayer = cs.Target;
                            if (WatchF != null) WatchF.SetValue(s, false);
                            if (ChaseTimerF != null) ChaseTimerF.SetValue(s, 12.5f);
                            s.SwitchToBehaviourState(2);
                            cs.M = Mode.Done;
                        }
                        else { cs.M = Mode.Walk; cs.HasNode = false; }
                        cs.Since = Time.time; cs.Target = null;
                    }
                    break;
                case Mode.Stalk:
                    StalkFrame(s, cs, dt);
                    break;
                case Mode.Web:
                    WebFrame(s, cs, dt);
                    break;
                case Mode.Grab:
                    GrabFrame(s, cs);
                    break;
                default:
                    if (cs.Height > 0f) cs.Height = Mathf.Max(0f, cs.Height - 5f * dt);
                    break;
            }
            // Roll over as it climbs (done by 3/4 of the way up), fade out between 30% and 85% of the climb.
            float frac = cs.Goal0 > 0.01f ? Mathf.Clamp01(cs.Height / (cs.Goal0 * (cs.Tree ? 0.2f : 0.75f))) : 0f;
            cs.Roll = 180f * Mathf.SmoothStep(0f, 1f, frac);
            if (cs.M == Mode.Dropping && cs.DropFrom > 0.01f)
            {
                float pr = Mathf.Clamp01((1f - cs.Height / cs.DropFrom) / 0.25f);
                cs.Roll = cs.DropRoll * (1f - Mathf.SmoothStep(0f, 1f, pr));
            }
            float fadeFrac = cs.Goal0 > 0.01f ? Mathf.Clamp01((cs.Height / cs.Goal0 - 0.3f) / 0.55f) : 0f;
            float endOpacity = Mathf.Clamp01(Plugin.WaitingOpacityPercent.Value / 100f);
            cs.Opacity = Plugin.CeilingCloak.Value ? 1f - fadeFrac * (1f - endOpacity) : 1f;
            if (cs.Height > 0.001f) cs.FadeActive = true;
            {
                bool cloak = Plugin.TreeCloak.Value && (cs.Tree || cs.Roam) && (cs.M == Mode.Waiting || cs.M == Mode.Stalk);
                if (cloak)
                {
                    Vector3 spot = cs.M == Mode.Stalk || s.meshContainer == null ? s.transform.position + Vector3.up * 0.7f : s.meshContainer.position;
                    bool facing = false;
                    Vector3 vel = (s.agent != null && s.agent.enabled) ? s.agent.velocity : Vector3.zero;
                    vel.y = 0f;
                    Vector3 ahead = spot + vel * Plugin.TreeCloakStepLead.Value;
                    PlayerControllerB[] cps = StartOfRound.Instance.allPlayerScripts;
                    for (int i = 0; i < cps.Length; i++)
                    {
                        PlayerControllerB cp = cps[i];
                        if (cp == null || !s.PlayerIsTargetable(cp) || cp.gameplayCamera == null) continue;
                        if (CloakWithin(cs, cp, spot, ahead)) facing = true;
                    }
                    float end = Mathf.Clamp01(Plugin.TreeCloakOpacityPercent.Value / 100f);
                    float want = facing ? end : 1f;
                    cs.CloakOp = Mathf.MoveTowards(cs.CloakOp, want, (facing ? 15f : 1.5f) * dt);
                    cs.Opacity = cs.CloakOp;
                    cs.FadeActive = true; cs.Cloaked = true;
                }
                else if (cs.Cloaked)
                {
                    cs.CloakOp = Mathf.MoveTowards(cs.CloakOp, 1f, 6f * dt);
                    cs.Opacity = cs.CloakOp;
                    cs.FadeActive = true;
                    if (cs.CloakOp >= 0.99f) { cs.CloakOp = 1f; cs.Opacity = 1f; cs.Cloaked = false; }
                }
            }
            if (cs.Height > 0f && s.meshContainer != null)
            {
                Vector3 p = s.meshContainer.position;
                if (cs.Tree)
                {
                    if (cs.M != Mode.Dropping) UpdateWall(s, cs);
                    ApplyTrunk(s, cs, cs.Roll / 180f, p);
                }
                else
                {
                    s.meshContainer.position = new Vector3(p.x, p.y + cs.Height, p.z);
                    ApplyRoll(s, cs.Roll);
                }
                if (cs.Tree) { LegsOnTrunk(s, cs, cs.Roll / 180f); FitTrunk(s, cs); }
                else LegsFollow(s);
                if (cs.M == Mode.Rising && cs.CeilY > -1000f && cs.Goal0 > 0.01f && cs.Height >= cs.Goal0 * 0.75f)
                {
                    float top = TopY(s);
                    if (top > -1000f)
                    {
                        float err = (cs.CeilY - Plugin.CeilingGap.Value) - top;
                        cs.Goal = Mathf.Clamp(cs.Height + err, 0.5f, cs.Goal0 + 3f);
                    }
                }
            }
            if (cs.Height > 0.001f && Plugin.DebugLogging.Value && Time.time >= cs.NextLog)
            {
                cs.NextLog = Time.time + 1f;
                LegDebug(s, cs);
            }
        }

        private sealed class RollHolder { public Quaternion Pre; public bool Has; }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, RollHolder> Rolls
            = new System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, RollHolder>();

        // Rolls the model over about its middle. The game's own turning code starts from the model's current
        // rotation every frame, so the roll is taken off again (UndoRoll) before the game runs.
        internal static void ApplyRoll(SandSpiderAI s, float angle)
        {
            Transform mc = s.meshContainer;
            if (mc == null || angle < 0.5f) return;
            RollHolder h = Rolls.GetOrCreateValue(s);
            h.Pre = mc.rotation; h.Has = true;
            mc.rotation = Quaternion.Euler(0f, mc.eulerAngles.y, 0f); // start from level, so 180 is exactly upside down
            mc.RotateAround(mc.position + mc.up * 1f, mc.forward, angle);
        }

        internal static void UndoRoll(SandSpiderAI s)
        {
            RollHolder h;
            if (s == null || !Rolls.TryGetValue(s, out h) || !h.Has) return;
            h.Has = false;
            if (s.meshContainer != null) s.meshContainer.rotation = h.Pre;
        }

        // Is the spot inside (or about to be inside) this player's view cone for the dissolve? Looks ahead by TreeCloakLead
        // seconds using how fast the angle to the spider has been shrinking, and needs a clear line to the spot.
        private static bool CloakWithin(CS cs, PlayerControllerB p, Vector3 spot, Vector3 ahead)
        {
            Transform cam = p.gameplayCamera.transform;
            Vector3 to = spot - cam.position;
            float ang = to.sqrMagnitude < 0.04f ? 0f : Vector3.Angle(cam.forward, to);
            int key = (int)p.playerClientId;
            float rate = 0f; Vector2 prev;
            float now = Time.time;
            if (cs.PrevAng.TryGetValue(key, out prev) && now > prev.y && now - prev.y < 0.2f)
                rate = Mathf.Clamp((prev.x - ang) / (now - prev.y), 0f, 720f);
            cs.PrevAng[key] = new Vector2(ang, now);
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault | 33554432;
            float lead = Plugin.TreeCloakLead.Value, max = Plugin.TreeCloakAngle.Value;
            // where the spider is now
            if (Mathf.Min(ang, ang - rate * lead) <= max && !Physics.Linecast(cam.position, spot, mask, QueryTriggerInteraction.Ignore)) return true;
            // where it is about to be (round a corner, out from behind something)
            Vector3 d2 = ahead - spot;
            if (d2.sqrMagnitude > 0.04f)
            {
                Vector3 to2 = ahead - cam.position;
                float ang2 = to2.sqrMagnitude < 0.04f ? 0f : Vector3.Angle(cam.forward, to2);
                if (Mathf.Min(ang2, ang2 - rate * lead) <= max && !Physics.Linecast(cam.position, ahead, mask, QueryTriggerInteraction.Ignore)) return true;
            }
            return false;
        }

        // Can this player see the spot (inside about 67 degrees of where they look, with nothing solid in between)?
        internal static bool SeenBy(PlayerControllerB p, Vector3 spot, out float angle)
        {
            angle = 180f;
            if (p == null || p.gameplayCamera == null) return false;
            Transform cam = p.gameplayCamera.transform;
            Vector3 to = spot - cam.position;
            if (to.sqrMagnitude < 0.04f) { angle = 0f; return true; }
            angle = Vector3.Angle(cam.forward, to);
            if (angle > 67f) return false;
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault | 33554432;
            return !Physics.Linecast(cam.position, spot, mask, QueryTriggerInteraction.Ignore);
        }

        private static bool WebClear(SandSpiderAI s, PlayerControllerB tg)
        {
            if (tg == null || tg.gameplayCamera == null) return false;
            RaycastHit bh;
            return !WebBlocker(s, SpiderWeb.Mouth(s, tg.transform.position), tg.gameplayCamera.transform.position - Vector3.up * 0.3f, out bh);
        }

        // Like a linecast, but ignores the spider's own body (the line starts inside it) and anything within 0.6 m of the mouth.
        private static bool WebBlocker(SandSpiderAI s, Vector3 from, Vector3 to, out RaycastHit hit)
        {
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault | 33554432;
            Vector3 d = to - from; float len = d.magnitude;
            hit = default(RaycastHit);
            if (len < 0.01f) return false;
            // Every layer, so doors count too (a closed door is not always on a "wall" layer); living things and items never block.
            RaycastHit[] hs = Physics.RaycastAll(from, d / len, len, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue; bool any = false;
            for (int i = 0; i < hs.Length; i++)
            {
                Collider c = hs[i].collider;
                if (c == null || hs[i].distance < 0.6f) continue;
                if (c.GetComponentInParent<SandSpiderAI>() != null || c.GetComponentInParent<PlayerControllerB>() != null
                    || c.GetComponentInParent<EnemyAI>() != null || c.GetComponentInParent<GrabbableObject>() != null
                    || c.GetComponentInParent<DeadBodyInfo>() != null) continue;
                bool solid = ((1 << c.gameObject.layer) & mask) != 0;
                if (!solid && DoorType != null && c.GetComponentInParent(DoorType) != null) solid = true;
                if (!solid) continue;
                if (hs[i].distance < best) { best = hs[i].distance; hit = hs[i]; any = true; }
            }
            return any;
        }

        private static readonly Type DoorType = AccessTools.TypeByName("DoorLock");

        // Before shooting: the line from the spider's mouth AND a straight line from its body to the player's body must both be free of
        // walls and doors.
        private static bool WebShotClear(SandSpiderAI s, PlayerControllerB tg)
        {
            if (!WebClear(s, tg)) return false;
            RaycastHit bh;
            if (WebBlocker(s, s.transform.position + Vector3.up * 0.8f, tg.transform.position + Vector3.up * 0.9f, out bh)) return false;
            if (WebBlocker(s, s.transform.position + Vector3.up * 0.8f, tg.gameplayCamera.transform.position, out bh)) return false;
            return true;
        }

        private static void BeginWeb(SandSpiderAI s, CS cs, PlayerControllerB tg)
        {
            cs.M = Mode.Web; cs.WebT = 0f; cs.WebBlocked = 0f; cs.Frozen = false; cs.Since = Time.time;
            s.destination = s.transform.position;
            SpiderWeb.Start(s, tg);
            Plugin.Log.LogInfo("Spider web: shoots a web line at player " + tg.playerClientId + " from " + Vector3.Distance(s.transform.position, tg.transform.position).ToString("0.0") + " m.");
        }

        // The web has reeled them in: the spider takes hold of them and bites. The victim's game runs the tug-of-war (TrapdoorGrip,
        // with the venom making each struggle press count for less) and tells every game how it ends: Lost = wrapped on the spot,
        // Escaped = it lets go and leaves them alone for StalkGrabCooldownSeconds.
        private static void StartGrab(SandSpiderAI s, CS cs, PlayerControllerB tg)
        {
            SpiderWeb.Stop(s);
            cs.M = Mode.Grab; cs.Since = Time.time; cs.GrabTarget = tg;
            s.destination = s.transform.position;
            int id = (int)tg.playerClientId;
            Plugin.Log.LogInfo("Spider web: reeled player " + id + " in; the spider grabs them and bites.");
            TrapdoorGrip.Send(s.NetworkObjectId, id, Plugin.TrapdoorGripStart.Value, TrapdoorGrip.StartStalk);
            if (!Cocoon.IsVenomed(tg))
            {
                try { s.HitPlayerServerRpc(id); } // the same message as a real bite: attack animation, sound and venom on every game
                catch (Exception e) { Plugin.Log.LogWarning("Stalker grab: could not send the bite (" + e.Message + ")."); }
            }
        }

        // Owner, every frame while it holds them: let go if they are gone, out of reach or it has held on too long.
        private static void GrabFrame(SandSpiderAI s, CS cs)
        {
            PlayerControllerB v = cs.GrabTarget;
            bool gone = v == null || v.isPlayerDead || !v.isPlayerControlled
                || new Vector2(v.transform.position.x - s.transform.position.x, v.transform.position.z - s.transform.position.z).magnitude > 4f;
            if (v != null && !gone && Cocoon.IsCocooned(v)) return; // wrapped: the grab ends by its own message
            if (gone || Time.time - cs.Since > 30f)
            {
                int id = v != null ? (int)v.playerClientId : -1;
                Plugin.Log.LogInfo("Stalker grab: the spider lets go of player " + id + " (" + (gone ? "they are gone" : "held too long") + ").");
                if (id >= 0) TrapdoorGrip.Send(s.NetworkObjectId, id, 0f, TrapdoorGrip.Abort);
                LetGo(s, cs, id);
            }
        }

        private static void LetGo(SandSpiderAI s, CS cs, int victim)
        {
            cs.GrabTarget = null; cs.HasNode = false;
            cs.M = Mode.Walk;
            float cool = Mathf.Max(0f, Plugin.StalkGrabCooldownSeconds.Value);
            cs.GrabCoolUntil = Time.time + cool; cs.GrabCoolFor = victim;
            cs.Since = Time.time - 20f + cool; // a roaming stalker starts a new stalk 20 s after cs.Since
            if (s.IsOwner && s.currentBehaviourStateIndex != 0) { s.targetPlayer = null; s.SwitchToBehaviourState(0); }
        }

        // Every game, from the grip's end message (only the owner acts).
        internal static void GripEnded(SandSpiderAI s, int victim, byte phase)
        {
            CS cs = Get(s, false);
            if (cs == null || cs.M != Mode.Grab) return;
            if (phase == TrapdoorGrip.Lost) { cs.M = Mode.Done; cs.GrabTarget = null; cs.Since = Time.time; return; } // wrapped: it carries and hangs them as usual
            if (phase == TrapdoorGrip.Escaped) Plugin.Log.LogInfo("Stalker grab: player " + victim + " broke free; the spider leaves them alone for " + Plugin.StalkGrabCooldownSeconds.Value.ToString("0") + " s.");
            LetGo(s, cs, victim);
        }

        // The line broke but the spider does not give up: it hunts the player down (the game's own chase, which ends in a bite).
        private static void ChaseAfterWeb(SandSpiderAI s, CS cs, PlayerControllerB tg)
        {
            cs.HasNode = false; cs.Since = Time.time;
            if (tg == null || tg.isPlayerDead || !s.PlayerIsTargetable(tg)) { cs.M = Mode.Walk; return; }
            s.targetPlayer = tg;
            if (WatchF != null) WatchF.SetValue(s, false);
            if (ChaseTimerF != null) ChaseTimerF.SetValue(s, 12.5f);
            s.SwitchToBehaviourState(2);
            cs.M = Mode.Done;
        }

        // The spider stands and reels. Ends in the normal chase (bite) when you arrive, or lets go if you break the line of sight.
        private static void WebFrame(SandSpiderAI s, CS cs, float dt)
        {
            PlayerControllerB tg = cs.StalkTarget;
            if (tg == null || tg.isPlayerDead || !s.PlayerIsTargetable(tg))
            {
                SpiderWeb.Stop(s);
                cs.M = Mode.Walk; cs.HasNode = false; cs.Since = Time.time - 10f;
                return;
            }
            cs.WebT += dt;
            Vector3 tp = tg.transform.position, sp = s.transform.position;
            if (LookAtF != null && s.meshContainer != null)
                LookAtF.Invoke(s, new object[] { new Vector3(tp.x, s.meshContainer.position.y, tp.z) });
            float dist = Vector2.Distance(new Vector2(tp.x, tp.z), new Vector2(sp.x, sp.z));
            if (dist < 2.4f && Plugin.StalkGrab.Value && !Cocoon.IsCocooned(tg))
            {
                StartGrab(s, cs, tg);
                return;
            }
            if (dist < 2.4f)
            {
                SpiderWeb.Stop(s);
                s.targetPlayer = tg;
                if (WatchF != null) WatchF.SetValue(s, false);
                if (ChaseTimerF != null) ChaseTimerF.SetValue(s, 12.5f);
                s.SwitchToBehaviourState(2);
                cs.M = Mode.Done; cs.Since = Time.time;
                Plugin.Log.LogInfo("Spider web: reeled player " + tg.playerClientId + " in; the spider moves to bite.");
                return;
            }
            if (WebClear(s, tg)) cs.WebBlocked = 0f;
            else
            {
                if (cs.WebBlocked <= 0f)
                {
                    RaycastHit bh;
                    Vector3 from = SpiderWeb.Mouth(s, tp);
                    Vector3 to = tg.gameplayCamera.transform.position - Vector3.up * 0.3f;
                    if (WebBlocker(s, from, to, out bh))
                        Plugin.Log.LogInfo("Spider web: line blocked by '" + bh.collider.name + "' (layer " + bh.collider.gameObject.layer + ", " + bh.distance.ToString("0.00") + " m from the mouth; mouth " + from + ", player " + to + ").");
                }
                cs.WebBlocked += dt;
            }
            if (Time.time >= cs.NextLog)
            {
                cs.NextLog = Time.time + 0.5f;
                if (Plugin.VerboseLogs.Value) Plugin.Log.LogInfo("Spider web: reeling, distance " + dist.ToString("0.0") + " m after " + cs.WebT.ToString("0.0") + " s, blocked " + cs.WebBlocked.ToString("0.00") + " s.");
            }
            if (dist > Plugin.WebBreakMeters.Value)
            {
                SpiderWeb.Stop(s);
                Plugin.Log.LogInfo("Spider web: the line snapped; the player stretched it to " + dist.ToString("0.0") + " m. The spider charges after them.");
                ChaseAfterWeb(s, cs, tg);
                return;
            }
            if (cs.WebBlocked > 0f || cs.WebT > 7f)
            {
                SpiderWeb.Stop(s);
                Plugin.Log.LogInfo("Spider web: the line was broken (" + (cs.WebBlocked > 0f ? "blocked" : "too long") + "). The spider charges after them.");
                ChaseAfterWeb(s, cs, tg);
            }
        }

        // Feiopar-style stalk, once per frame on the host: frozen while anyone looks at it, creeping when nobody does.
        private static void StalkFrame(SandSpiderAI s, CS cs, float dt)
        {
            PlayerControllerB tg = cs.StalkTarget;
            if (tg == null || tg.isPlayerDead || !s.PlayerIsTargetable(tg))
            {
                Plugin.Log.LogInfo("Stalk: target lost (null " + (tg == null) + ", dead " + (tg != null && tg.isPlayerDead) + ", targetable " + (tg != null && s.PlayerIsTargetable(tg)) + ").");
                cs.M = Mode.Walk; cs.HasNode = false; cs.Frozen = false; return;
            }
            if (!cs.StalkLogged) { cs.StalkLogged = true; Plugin.Verbose("Stalk: first frame of the stalk."); }
            Vector3 sp = s.transform.position;
            Vector3 spot = sp + Vector3.up * 0.7f;
            bool seen = false; float seenAngle = 180f;
            PlayerControllerB[] players = StartOfRound.Instance.allPlayerScripts;
            for (int i = 0; i < players.Length; i++)
            {
                PlayerControllerB p = players[i];
                if (p == null || !s.PlayerIsTargetable(p)) continue;
                float a;
                if (SeenBy(p, spot, out a)) { seen = true; seenAngle = Mathf.Min(seenAngle, a); }
            }
            Vector3 tp = tg.transform.position;
            float dist = Vector3.Distance(new Vector3(tp.x, sp.y, tp.z), sp);
            cs.Frozen = seen;
            if (seen) cs.Meter += dt * (dist < 8f ? 2f : 1f);
            else cs.Meter = Mathf.Max(0f, cs.Meter - dt * 0.5f);
            if (!seen && dist < 6f) { if (cs.CloseSince < 0f) cs.CloseSince = Time.time; } else cs.CloseSince = -1f;

            if (Time.time >= cs.NextLog)
            {
                cs.NextLog = Time.time + 1f;
                UnityEngine.AI.NavMeshAgent ag = s.agent;
                if (Plugin.VerboseLogs.Value) Plugin.Log.LogInfo("Stalk: dist " + dist.ToString("0.0") + " seen=" + seen + " angle " + seenAngle.ToString("0") + " meter " + cs.Meter.ToString("0.0")
                    + " agentSpeed " + (ag != null ? ag.speed.ToString("0.0") : "-") + " vel " + (ag != null ? ag.velocity.magnitude.ToString("0.0") : "-")
                    + " stopped " + (ag != null && ag.isStopped) + " enabled " + (ag != null && ag.enabled) + " onMesh " + (ag != null && ag.isOnNavMesh)
                    + " path " + (ag != null && ag.enabled && ag.isOnNavMesh ? ag.pathStatus.ToString() : "-") + " special " + s.inSpecialAnimation
                    + " spiderSpeed " + s.spiderSpeed.ToString("0.0"));
            }
            // web only when the target is getting away: at least WebEscapeMeters off, 2.5 m further than the
            // closest the spider had got, and within WebMaxMeters. Up close it creeps and charges (td29's delay is gone).
            if (cs.StalkMinFor != cs.Since) { cs.StalkMinFor = cs.Since; cs.StalkMin = dist; }
            cs.StalkMin = Mathf.Min(cs.StalkMin, dist);
            bool escaping = dist >= Plugin.WebEscapeMeters.Value && dist - cs.StalkMin >= 2.5f;
            if (Plugin.WebPull.Value && escaping && (!seen || Plugin.WebEvenIfWatched.Value) && dist <= Plugin.WebRange.Value && WebShotClear(s, tg))
            {
                Plugin.Log.LogInfo("Stalk: player " + tg.playerClientId + " is getting away (" + cs.StalkMin.ToString("0.0") + " -> " + dist.ToString("0.0") + " m); the spider shoots its web.");
                BeginWeb(s, cs, tg);
                return;
            }
            bool charge = (!seen && dist < 2.5f) || (seen && dist < 3.5f && seenAngle < 25f)
                || (cs.CloseSince > 0f && Time.time - cs.CloseSince > 1.5f);
            if (charge)
            {
                s.targetPlayer = tg;
                if (WatchF != null) WatchF.SetValue(s, false);
                if (ChaseTimerF != null) ChaseTimerF.SetValue(s, 12.5f);
                s.SwitchToBehaviourState(2);
                cs.M = Mode.Done; cs.Frozen = false; cs.Since = Time.time;
                Plugin.Log.LogInfo((cs.Tree ? "Tree" : "Stalking") + " spider: charges player " + tg.playerClientId + " from " + dist.ToString("0.0") + " m.");
                return;
            }
            if (cs.Meter > 16f)
            {
                cs.M = Mode.Walk; cs.HasNode = false; cs.Frozen = false; cs.Since = Time.time;
                Plugin.Log.LogInfo("Tree spider: was watched too long; gives up the stalk and goes back to a tree.");
                return;
            }
            if (seen && LookAtF != null && s.meshContainer != null)
                LookAtF.Invoke(s, new object[] { new Vector3(tp.x, s.meshContainer.position.y, tp.z) });
        }

        // Runs after the game's own Update (which resets the speed every frame in this state).
        internal static void StalkSpeed(SandSpiderAI s)
        {
            if (s == null || !s.IsOwner || s.isEnemyDead || s.currentBehaviourStateIndex != 0) return;
            CS cs = Get(s, false);
            if (cs == null || (cs.M != Mode.Stalk && cs.M != Mode.Web) || cs.StalkTarget == null) return;
            Vector3 sp = s.transform.position, tp = cs.StalkTarget.transform.position;
            float d = Vector2.Distance(new Vector2(sp.x, sp.z), new Vector2(tp.x, tp.z));
            float v = (cs.Frozen || cs.M == Mode.Web) ? 0f : (d > 18f ? 7f : d > 10f ? 5f : d > 5f ? 4f : 3.2f);
            if (s.agent != null) s.agent.speed = v;
            s.spiderSpeed = v;
        }

        // 1 normally; the quiet fraction while this spider stalks.
        internal static float StalkQuiet(SandSpiderAI s)
        {
            CS cs = Get(s, false);
            return (cs != null && cs.M == Mode.Stalk) ? Mathf.Clamp01(Plugin.StalkFootstepPercent.Value / 100f) : 1f;
        }

        // Just before the game moves the model each frame: while it is up there, its walking target is where it is.
        internal static void PinModel(SandSpiderAI s)
        {
            if (s == null || !s.IsOwner) return;
            CS cs = Get(s, false);
            if (cs != null && (cs.M == Mode.Rising || cs.M == Mode.Waiting || cs.M == Mode.Dropping))
                s.meshContainerTarget = s.meshContainerPosition;
            // Walking to a tree outdoors: the visible body has no path of its own (the game's path for it fails on slopes and
            // it falls behind, then jumps to the tree). It simply follows the real spider, a little faster so it keeps up.
            if (cs != null && (cs.Tree || cs.Roam) && (cs.M == Mode.Walk || cs.M == Mode.Stalk || cs.M == Mode.Web) && s.meshContainer != null)
            {
                s.meshContainerTarget = s.transform.position;
                if (s.spiderSpeed > 0.01f)
                {
                    // The body must always be faster than the real spider (also during a web-alert burst of speed), otherwise it
                    // falls behind and then cuts straight across to it, through walls.
                    float ghost = (s.agent != null && s.agent.enabled) ? Mathf.Max(s.agent.speed, s.agent.velocity.magnitude) : 0f;
                    // Steady pace: the body moves as fast as the real spider does, plus a little more for each metre it is behind, so
                    // it always catches up but never rushes ahead and stops (those stop-and-go jumps made a joiner's legs jitter).
                    Vector3 gap = s.transform.position - s.meshContainerPosition; gap.y = 0f;
                    float body = Mathf.Max(ghost, cs.M == Mode.Stalk ? Mathf.Min(s.spiderSpeed, ghost + 0.5f) : 0f) + gap.magnitude * 3f;
                    s.spiderSpeed = Mathf.Max(body, 0.6f);
                }
                Vector3 v = (s.agent != null && s.agent.enabled) ? s.agent.desiredVelocity : Vector3.zero;
                v.y = 0f;
                if (v.sqrMagnitude > 0.04f && LookAtF != null)
                    LookAtF.Invoke(s, new object[] { s.meshContainer.position + v.normalized * 2f });
            }
        }

        internal static Quaternion PreRotation(SandSpiderAI s, Quaternion fallback)
        {
            RollHolder h;
            return (Rolls.TryGetValue(s, out h) && h.Has) ? h.Pre : fallback;
        }

        // The game moves the feet before the body is raised, so put them back on the body.
        internal static void LegsFollow(SandSpiderAI s)
        {
            try
            {
                if (s.legTargets == null || s.legDefaultPositions == null) return;
                for (int i = 0; i < s.legTargets.Length && i < s.legDefaultPositions.Length; i++)
                    if (s.legTargets[i] != null && s.legDefaultPositions[i] != null) s.legTargets[i].position = s.legDefaultPositions[i].position;
            }
            catch (Exception) { }
        }

        // For the see-through effect: how opaque the spider must be right now, or -1 to leave it to the normal fade.
        internal static float ForcedOpacity(SandSpiderAI s)
        {
            if (s == null) return -1f;
            if (s.IsOwner)
            {
                CS cs = Get(s, false);
                if (cs == null || !cs.FadeActive) return -1f;
                if (cs.Height <= 0.001f && !cs.Cloaked) cs.FadeActive = false;
                return cs.Opacity;
            }
            Unity.Netcode.NetworkObject no = s.NetworkObject;
            Trapdoor.RemoteInfo r;
            if (no == null || !Trapdoor.Remote.TryGetValue(no.NetworkObjectId, out r) || !r.Ceil) return -1f;
            return r.OpCur;
        }

        // Height of the highest foot right now (after raising, rolling and moving the feet), or a huge negative number.
        private static float TopY(SandSpiderAI s)
        {
            float top = -99999f;
            try
            {
                if (s.legTargets != null)
                    foreach (Transform lt in s.legTargets) if (lt != null && lt.position.y > top) top = lt.position.y;
            }
            catch (Exception) { }
            return top;
        }

        // DebugLogging only: where the legs are while the body is up, and which way up the body is.
        private static void LegDebug(SandSpiderAI s, CS cs)
        {
            try
            {
                Transform mc = s.meshContainer;
                Vector3 body = mc.position;
                int n = s.legTargets != null ? s.legTargets.Length : 0;
                float minDy = float.MaxValue, maxDy = float.MinValue, sumDy = 0f, maxReach = 0f, sumLag = 0f;
                int counted = 0, offFloor = 0, behind = 0;
                for (int i = 0; i < n; i++)
                {
                    Transform lt = s.legTargets[i];
                    if (lt == null) continue;
                    Vector3 lp = lt.position;
                    float dy = lp.y - body.y;
                    minDy = Mathf.Min(minDy, dy); maxDy = Mathf.Max(maxDy, dy); sumDy += dy;
                    maxReach = Mathf.Max(maxReach, Vector3.Distance(lp, body));
                    if (s.legDefaultPositions != null && i < s.legDefaultPositions.Length && s.legDefaultPositions[i] != null)
                        sumLag += Vector3.Distance(lp, s.legDefaultPositions[i].position);
                    if (dy < -(cs.Height * 0.5f)) offFloor++;
                    counted++;
                }
                float up = Vector3.Dot(mc.up, Vector3.up);
                if (cs.Tree)
                    Plugin.Dbg("Tree debug [" + cs.M + "]: pivot stand-off " + cs.Stand.ToString("0.00") + " m, feet stand " + FootDot(s, cs).ToString("0.00")
                        + " m off the trunk, trunk normal " + cs.WallN + ", body forward-dot-up " + Vector3.Dot(mc.forward, Vector3.up).ToString("0.00") + " (1 = head straight up).");
                Plugin.Dbg("Ceiling debug [" + cs.M + "]: height " + cs.Height.ToString("0.00") + " m, body y " + body.y.ToString("0.00")
                    + ", spider y " + s.transform.position.y.ToString("0.00") + ", body up-dot " + up.ToString("0.00")
                    + " (1 = upright, -1 = upside down), hidden renderers " + cs.Hidden.Count);
                if (counted > 0)
                    Plugin.Dbg("Ceiling debug legs: " + counted + " legs, foot height rel. body min/avg/max "
                        + minDy.ToString("0.00") + "/" + (sumDy / counted).ToString("0.00") + "/" + maxDy.ToString("0.00")
                        + " m, longest reach " + maxReach.ToString("0.00") + " m, avg distance from where the body wants them "
                        + (sumLag / counted).ToString("0.00") + " m, " + offFloor + " of " + counted + " still down near the floor");
            }
            catch (Exception e) { Plugin.Dbg("Ceiling leg debug failed: " + e.Message); }
        }
    }

    // The game's own position sync must send the surface position, never the lowered one (the depth has its own message).
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.SyncMeshContainerPositionToClients))]
    internal static class MeshSyncSurfacePatch
    {
        internal sealed class St { public bool Restore; public Vector3 Pos; public Quaternion Rot; public float Off; }

        private static void Prefix(SandSpiderAI __instance, out St __state)
        {
            __state = null;
            try
            {
                Transform mc = __instance.meshContainer;
                if (mc == null) return;
                Trapdoor.TD td = Trapdoor.Get(__instance, false);
                Ceiling.CS cs = Ceiling.Get(__instance, false);
                bool ceil = cs != null && cs.Height > 0f;
                float off = td != null ? td.Depth : 0f;
                if (!ceil && off <= 0f) return;
                __state = new St();
                if (ceil)
                {
                    __state.Restore = true; __state.Pos = mc.position; __state.Rot = mc.rotation;
                    mc.position = __instance.meshContainerPosition;
                    mc.rotation = Ceiling.PreRotation(__instance, mc.rotation);
                }
                else
                {
                    __state.Off = off;
                    Vector3 p = mc.position;
                    mc.position = new Vector3(p.x, p.y + off, p.z);
                }
            }
            catch (Exception) { }
        }

        private static void Postfix(SandSpiderAI __instance, St __state)
        {
            try
            {
                if (__state == null || __instance.meshContainer == null) return;
                Transform mc = __instance.meshContainer;
                if (__state.Restore) { mc.position = __state.Pos; mc.rotation = __state.Rot; }
                else { Vector3 p = mc.position; mc.position = new Vector3(p.x, p.y - __state.Off, p.z); }
            }
            catch (Exception) { }
        }
    }

    // Takes the roll off the model before the game's own per-frame turning runs (see Ceiling.ApplyRoll).
    [HarmonyPatch(typeof(SandSpiderAI), "LateUpdate")]
    internal static class CeilingUndoRollPatch
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(SandSpiderAI __instance) { try { Ceiling.UndoRoll(__instance); Ceiling.PinModel(__instance); } catch (Exception) { } }
    }

    // The owner tells every other game how deep each spider is and whether it is hidden.
    internal static class DepthSync
    {
        internal const string Name = "SpiderCocoon.Depth";
        private static float next;
        private static readonly HashSet<ulong> Active = new HashSet<ulong>();
        private static float nextLog;

        internal static void Tick()
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null || !CocoonNet.Ready) return;
            if (Time.time < next) return;
            next = Time.time + 0.1f;
            if (nm.ConnectedClientsIds.Count < 2) return;
            List<ulong> ids = new List<ulong>(); List<float> depths = new List<float>(); List<bool> hid = new List<bool>();
            List<float> rolls = new List<float>(); List<float> ops = new List<float>();
            foreach (Trapdoor.TD td in Trapdoor.AllStates())
            {
                SandSpiderAI s = td.Spider;
                if (s == null || !s.IsOwner || s.NetworkObject == null || !s.NetworkObject.IsSpawned) continue;
                ulong id = s.NetworkObject.NetworkObjectId;
                if (td.Depth > 0.001f) { Active.Add(id); }
                else if (!Active.Remove(id)) continue; // one last zero when it has surfaced
                ids.Add(id); depths.Add(td.Depth); hid.Add(td.Hidden.Count > 0 || td.WantHide); rolls.Add(0f); ops.Add(1f);
                if (Time.time >= nextLog) { nextLog = Time.time + 1f; Plugin.Log.LogInfo("Depth message sent: spider " + id + " depth " + td.Depth.ToString("F2") + ", hidden " + (td.Hidden.Count > 0)); }
            }
            foreach (Ceiling.CS cs in Ceiling.AllStates())
            {
                SandSpiderAI s = cs.Spider;
                if (s == null || !s.IsOwner || s.NetworkObject == null || !s.NetworkObject.IsSpawned) continue;
                ulong id = s.NetworkObject.NetworkObjectId;
                if (cs.Height > 0.001f) { Active.Add(id); }
                else if (!Active.Remove(id)) continue;
                ids.Add(id); depths.Add(-cs.Height); hid.Add(cs.Hidden.Count > 0); rolls.Add(cs.Roll); ops.Add(cs.Opacity);
            }
            if (ids.Count == 0) return;
            using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(16 + 32 * ids.Count, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(ids.Count);
                for (int i = 0; i < ids.Count; i++) { w.WriteValueSafe(ids[i]); w.WriteValueSafe(depths[i]); w.WriteValueSafe(hid[i]); w.WriteValueSafe(rolls[i]); w.WriteValueSafe(ops[i]); }
                nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
            }
        }

        internal static void OnMessage(ulong senderClientId, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                int n;
                reader.ReadValueSafe(out n);
                for (int i = 0; i < n; i++)
                {
                    ulong id; float depth; bool hidden; float roll; float op;
                    reader.ReadValueSafe(out id); reader.ReadValueSafe(out depth); reader.ReadValueSafe(out hidden);
                    reader.ReadValueSafe(out roll); reader.ReadValueSafe(out op);
                    Trapdoor.RemoteInfo r;
                    if (!Trapdoor.Remote.TryGetValue(id, out r)) { r = new Trapdoor.RemoteInfo(); Trapdoor.Remote[id] = r; }
                    if (Mathf.Abs(r.Target - depth) > 0.05f && (Mathf.Abs(depth) <= 0.001f || Mathf.Abs(r.Target) <= 0.001f))
                        Plugin.Log.LogInfo("Depth message received: spider " + id + " depth " + depth.ToString("F2") + ", hidden " + hidden);
                    r.Target = depth; r.Hidden = hidden; r.Stamp = Time.time; r.RollTarget = roll; r.OpTarget = op;
                }
            }
            catch (Exception e) { Plugin.Log.LogError("Depth sync failed: " + e); }
        }
    }

    // The spawn key marks a spider as outdoors on the host's game only. Every other game must agree, or the game's own
    // bite check (which compares the player's side with the spider's flag) never lets that spider hurt a joiner.
    // The host says which spiders are outdoors (OutdoorSync); this patch is the backup, judging by position.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Update))]
    internal static class SpiderSideSyncPatch
    {
        private static readonly HashSet<int> Reported = new HashSet<int>();

        private static void Prefix(SandSpiderAI __instance)
        {
            try
            {
                if (__instance == null || __instance.isOutside || __instance.isEnemyDead) return;
                if (!Cocoon.SpiderOutdoors(__instance))
                {
                    if (Reported.Add(__instance.GetInstanceID()) && RoundManager.Instance != null)
                    {
                        Vector3 pos = __instance.transform.position;
                        Plugin.Verbose("Spider side check: at " + pos + " this spider counts as indoors (nearest inside node "
                            + Cocoon.NearestNodeDistance(RoundManager.Instance.insideAINodes, pos).ToString("F0") + " m, nearest outside node "
                            + Cocoon.NearestNodeDistance(RoundManager.Instance.outsideAINodes, pos).ToString("F0") + " m).");
                    }
                    return;
                }
                __instance.isOutside = true;
                Plugin.Log.LogInfo("Spider side sync: this spider stands outdoors, so it is now treated as an outdoor monster on this game too.");
            }
            catch (Exception) { }
        }
    }

    // The host tells every other game which spiders are outdoors, so their bite check treats those spiders correctly.
    internal static class OutdoorSync
    {
        internal const string Name = "SpiderCocoon.Outdoor";
        private static float next;
        private static int scans;

        internal static void Tick()
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || !nm.IsServer || nm.CustomMessagingManager == null || !CocoonNet.Ready) return;
            if (Time.time < next) return;
            next = Time.time + 2f;
            if (nm.ConnectedClientsIds.Count < 2) return; // nobody else to tell
            List<ulong> ids = new List<ulong>();
            // The game keeps a list of every spawned enemy; scanning the whole scene for spiders (FindObjectsOfType) every two seconds
            // cost a few milliseconds each time, so that full scan now only runs every 30th time, as a safety net for any spider
            // that is not in the list.
            scans++;
            if (scans % 30 == 1 || RoundManager.Instance == null || RoundManager.Instance.SpawnedEnemies == null)
            {
                foreach (SandSpiderAI s in UnityEngine.Object.FindObjectsOfType<SandSpiderAI>())
                {
                    if (s == null || s.isEnemyDead || !s.isOutside) continue;
                    Unity.Netcode.NetworkObject no = s.NetworkObject;
                    if (no != null && no.IsSpawned) ids.Add(no.NetworkObjectId);
                }
            }
            else
            {
                foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
                {
                    SandSpiderAI s = e as SandSpiderAI;
                    if (s == null || s.isEnemyDead || !s.isOutside) continue;
                    Unity.Netcode.NetworkObject no = s.NetworkObject;
                    if (no != null && no.IsSpawned) ids.Add(no.NetworkObjectId);
                }
            }
            if (ids.Count == 0) return;
            using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(16 + 8 * ids.Count, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(ids.Count);
                foreach (ulong id in ids) w.WriteValueSafe(id);
                nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
            }
        }

        internal static void OnMessage(ulong senderClientId, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || nm.IsServer || nm.SpawnManager == null) return;
                int n;
                reader.ReadValueSafe(out n);
                for (int i = 0; i < n; i++)
                {
                    ulong id;
                    reader.ReadValueSafe(out id);
                    Unity.Netcode.NetworkObject no;
                    if (!nm.SpawnManager.SpawnedObjects.TryGetValue(id, out no) || no == null) continue;
                    SandSpiderAI s = no.GetComponent<SandSpiderAI>();
                    if (s != null && !s.isOutside)
                    {
                        s.isOutside = true;
                        Plugin.Log.LogInfo("Outdoor sync: the host says this spider is outdoors, so it is now treated as an outdoor monster on this game too.");
                    }
                }
            }
            catch (Exception e) { Plugin.Log.LogError("Outdoor sync failed: " + e); }
        }
    }

    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.DoAIInterval))]
    internal static class TrapdoorIntervalPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(SandSpiderAI __instance)
        {
            try { return Trapdoor.Interval(__instance) && Ceiling.Interval(__instance); }
            catch (Exception e) { Plugin.Log.LogError("Trapdoor interval failed: " + e); return true; }
        }
    }

    [HarmonyPatch(typeof(SandSpiderAI), "LateUpdate")]
    internal static class TrapdoorFramePatch
    {
        private static void Postfix(SandSpiderAI __instance)
        {
            // Once every player is dead the game stops placing the spider's body each frame (LateUpdate returns early).
            // Our raise/sink offsets are added to the body's current position, so they would pile up frame after frame
            // and fling the body into the sky (or deep underground). Freeze it where it is instead, like the game does.
            if (StartOfRound.Instance != null && StartOfRound.Instance.allPlayersDead) return;
            try { Trapdoor.Frame(__instance); Ceiling.Frame(__instance); SpiderWeb.Tick(__instance); Ceiling.Diag(__instance); }
            catch (Exception e) { Plugin.Log.LogError("Trapdoor frame failed: " + e); }
        }
    }

    // A hiding spider must not notice players from afar the way the game's patrol does...
    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.CheckLineOfSightForPosition))]
    internal static class TrapdoorNoSpottingPatch
    {
        private static bool Prefix(EnemyAI __instance, ref bool __result)
        {
            SandSpiderAI sp = __instance as SandSpiderAI;
            if (sp != null && (Trapdoor.Ambushing(sp) || Ceiling.Ambushing(sp) || Ceiling.Stalker(sp))) { __result = false; return false; }
            return true;
        }
    }

    // Hides the advanced and testing settings from the in-game LethalConfig menu (they stay in the .cfg file). LethalConfig is an
    // optional extra: when it is not installed, none of this runs and its code is never loaded.
    internal static class AdvancedHider
    {
        internal static void Apply(ConfigFile cfg)
        {
            try
            {
                if (Plugin.ShowAdvancedInMenu != null && Plugin.ShowAdvancedInMenu.Value) return;
                if (!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey("ainavt.lc.lethalconfig")) return;
                Hide(cfg);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Could not hide advanced settings from the LethalConfig menu: " + e.Message); }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void Hide(ConfigFile cfg)
        {
            int hidden = 0, shown = 0;
            foreach (ConfigDefinition def in cfg.Keys)
            {
                ConfigEntryBase e = cfg[def];
                string d = e.Description != null ? e.Description.Description : "";
                if (def.Section == "Testing" || d.StartsWith("Advanced. ") || d.Contains("Testing only")) { LethalConfig.LethalConfigManager.SkipAutoGenFor(e); hidden++; }
                else shown++;
            }
            Plugin.Log.LogInfo("LethalConfig menu: " + shown + " settings shown, " + hidden + " advanced/testing settings hidden (set ShowAdvancedInMenu = true to show them).");
        }
    }

    // Keeps a spider's webs apart: a new web too close to one it already laid is simply not made.
    internal static class WebSpacing
    {
        internal sealed class Laid { public List<Vector3[]> Strands = new List<Vector3[]>(); }
        internal static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, Laid> Table
            = new System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, Laid>();

        internal static bool TooClose(SandSpiderAI s, Vector3 a, Vector3 b)
        {
            float min = Plugin.WebMinSpacing.Value;
            if (min <= 0.01f || s == null) return false;
            Laid l;
            if (!Table.TryGetValue(s, out l)) return false;
            Vector3 mid = (a + b) * 0.5f;
            for (int i = 0; i < l.Strands.Count; i++)
            {
                Vector3 oa = l.Strands[i][0], ob = l.Strands[i][1], om = (oa + ob) * 0.5f;
                if (Vector3.Distance(mid, om) < min) return true;
                float endMin = min * 0.5f;
                if (Vector3.Distance(a, oa) < endMin || Vector3.Distance(a, ob) < endMin || Vector3.Distance(b, oa) < endMin || Vector3.Distance(b, ob) < endMin) return true;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.SpawnWebTrapServerRpc))]
    internal static class WebSpacingPatch
    {
        private static bool Prefix(SandSpiderAI __instance, Vector3 startPosition, Vector3 endPosition)
        {
            try { if (__instance != null && __instance.IsOwner && WebSpacing.TooClose(__instance, startPosition, endPosition)) return false; }
            catch (Exception) { }
            return true;
        }
    }

    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.SpawnWebTrapClientRpc))]
    internal static class WebSpacingRecordPatch
    {
        private static void Postfix(SandSpiderAI __instance, Vector3 startPosition, Vector3 endPosition)
        {
            try
            {
                if (__instance == null) return;
                WebSpacing.Laid l = WebSpacing.Table.GetValue(__instance, k => new WebSpacing.Laid());
                l.Strands.Add(new Vector3[] { startPosition, endPosition });
                // A strand hung from the ceiling is steep. Give it its own trigger running the whole length of the strand, on the
                // same object as the game's web script, so walking or jumping through ANY part of it trips it like a floor web.
                if (Mathf.Abs(startPosition.y - endPosition.y) > 2f && __instance.webTraps != null && __instance.webTraps.Count > 0)
                {
                    SandSpiderWebTrap trap = __instance.webTraps[__instance.webTraps.Count - 1];
                    if (trap != null && trap.GetComponent<CapsuleCollider>() == null)
                    {
                        CapsuleCollider cc = trap.gameObject.AddComponent<CapsuleCollider>();
                        cc.isTrigger = true; cc.direction = 2; cc.radius = 0.45f; cc.height = 4f; cc.center = new Vector3(0f, 0f, 2f);
                        Plugin.Dbg("Ceiling web: added a trigger along the whole strand (" + Vector3.Distance(startPosition, endPosition).ToString("0.0") + " m).");
                    }
                }
            }
            catch (Exception) { }
        }
    }

    // Ceiling webs: besides the game's floor-to-wall trip lines, a patrolling spider sometimes hangs a strand from the ceiling down
    // to the floor, across where you walk. The game's own web code never aims upward.
    [HarmonyPatch(typeof(SandSpiderAI), "AttemptPlaceWebTrap")]
    internal static class CeilingWebPatch
    {
        private static void Postfix(SandSpiderAI __instance)
        {
            try
            {
                SandSpiderAI s = __instance;
                if (s == null || s.isEnemyDead || !s.IsOwner || s.abdomen == null) return;
                float chance = Plugin.CeilingWebChance.Value;
                if (chance <= 0.01f) return;
                if (Trapdoor.Ambushing(s) || Ceiling.Ambushing(s)) return;
                if (UnityEngine.Random.Range(0f, 100f) >= chance) return;
                int mask = StartOfRound.Instance.collidersAndRoomMask;
                Vector3 o = s.abdomen.position;
                for (int i = 0; i < s.webTraps.Count; i++)
                {
                    SandSpiderWebTrap w = s.webTraps[i];
                    if (w == null || w.centerOfWeb == null) continue;
                    Vector3 wc = w.centerOfWeb.position;
                    if (Vector2.Distance(new Vector2(wc.x, wc.z), new Vector2(o.x, o.z)) < 1.5f) return;
                }
                RaycastHit up;
                if (!Physics.Raycast(o + Vector3.up * 0.4f, Vector3.up, out up, 9f, mask)) return;
                if (up.distance < 2.5f) return;
                Vector3 ceil = up.point + Vector3.down * 0.05f;
                float ang = UnityEngine.Random.Range(0f, 360f), dist = UnityEngine.Random.Range(1.5f, 4f);
                Vector3 flat = Quaternion.Euler(0f, ang, 0f) * Vector3.forward * dist;
                Vector3 probe = new Vector3(o.x + flat.x, ceil.y - 0.3f, o.z + flat.z);
                RaycastHit down;
                if (!Physics.Raycast(probe, Vector3.down, out down, ceil.y - o.y + 6f, mask)) return;
                Vector3 end = down.point + Vector3.up * 0.2f;
                RaycastHit block;
                if (Physics.Linecast(ceil, end, out block, mask))
                {
                    if (block.distance < 2f) return;
                    end = block.point;
                }
                if (Vector3.Distance(ceil, end) < 2.5f) return;
                s.SpawnWebTrapServerRpc(ceil, end);
                Plugin.Dbg("Spider web: hung a strand from the ceiling (" + Vector3.Distance(ceil, end).ToString("0.0") + " m long).");
            }
            catch (Exception) { }
        }
    }

    // ...and must not lay webs that give its spot away.
    [HarmonyPatch(typeof(SandSpiderAI), "AttemptPlaceWebTrap")]
    internal static class TrapdoorNoWebPatch
    {
        private static bool Prefix(SandSpiderAI __instance, ref bool __result)
        {
            if (Trapdoor.Ambushing(__instance) || Ceiling.Ambushing(__instance)) { __result = false; return false; }
            return true;
        }
    }

    // The game's web frees any player who is not flagged as inside the facility, so webs never hold anyone on the
    // surface. For a spider that lives outdoors (testing only so far) keep the web holding them as normal.
    [HarmonyPatch(typeof(SandSpiderWebTrap), "CallPlayerLeaveWebOnDeath")]
    internal static class OutdoorWebHoldPatch
    {
        private static bool Prefix(SandSpiderWebTrap __instance)
        {
            try
            {
                SandSpiderAI sp = __instance.mainScript;
                if (sp == null || !Cocoon.SpiderOutdoors(sp)) return true;
                PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (me != null && !me.isPlayerDead) return false; // stay stuck; the death case still runs the game's own code
            }
            catch (Exception) { }
            return true;
        }
    }

    // STAGE 4: the spider already tells every player's game when it hangs a body up.
    // We listen in, and that is when the death countdown starts.
    // (HangBodyFromCeiling is private, so we name it as text.)
    [HarmonyPatch(typeof(SandSpiderAI), "HangBodyFromCeiling")]
    internal static class SpiderHangPatch
    {
        private static bool Prefix(SandSpiderAI __instance, ref DeadBodyInfo ___currentlyHeldBody, ref bool ___decidedChanceToHangBodyEarly)
        {
            try
            {
                // Outdoors there is no ceiling to hang from: the spider drops the cocoon where it stands, and the victim
                // has to struggle free (or be cut down). Nothing is hung up.
                if (Cocoon.SpiderOutdoors(__instance))
                {
                    if (Trapdoor.Applies(__instance))
                    {
                        // Trapdoor spider: drag the catch underground (every game also marks the cocoon as hung).
                        if (__instance.IsOwner) Trapdoor.BeginPull(__instance, ___currentlyHeldBody);
                        else { Trapdoor.NoCollide(___currentlyHeldBody); Cocoon.OnBodyHung(___currentlyHeldBody, __instance); Trapdoor.MarkBuried(___currentlyHeldBody, __instance); }
                    }
                    else if ((TreePerch.Chosen(__instance) || TreePerch.Roams(__instance)) && TreePerch.TryHang(__instance, ref ___currentlyHeldBody, ref ___decidedChanceToHangBodyEarly)) { }
                    else Cocoon.OutdoorDrop(___currentlyHeldBody, __instance);
                    return false;
                }

                Cocoon.OnBodyHung(___currentlyHeldBody, __instance);

                // Same as the game's own hanging, but the victim hangs at a set height above the floor.
                float height = Plugin.HangHeightAboveGround.Value;
                DeadBodyInfo held = ___currentlyHeldBody;
                if (height <= 0f || held == null || held.bodyParts == null || held.bodyParts.Length <= 6 || __instance.hangBodyPhysicsPrefab == null) return true;

                if (!Physics.Raycast(__instance.abdomen.position, Vector3.up, out RaycastHit hit, 25f, StartOfRound.Instance.collidersAndRoomMaskAndDefault)) return true;
                Vector3 bodyPos = held.bodyParts[6].transform.position;
                if (!Physics.Raycast(bodyPos + Vector3.up * 0.3f, Vector3.down, out RaycastHit floor, 30f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return true;

                // Tight spaces (stacked catwalks, low ceilings): there is no room to lift the body, so let the game hang it its own way.
                if (hit.point.y - floor.point.y < 3.2f) return true;

                // Hang at a set height above the floor, but keep a little web showing under the ceiling.
                float y = Mathf.Min(floor.point.y + height, hit.point.y - 0.5f);
                y = Mathf.Max(y, floor.point.y + 0.5f);
                y = Mathf.Max(y, bodyPos.y); // never lower than where the spider was carrying them (stops victims ending up under a grate)

                SetLineRendererPoints line = UnityEngine.Object.Instantiate(__instance.hangBodyPhysicsPrefab, hit.point, Quaternion.identity,
                    RoundManager.Instance.mapPropsContainer.transform).GetComponent<SetLineRendererPoints>();
                line.target.position = new Vector3(bodyPos.x, y, bodyPos.z);
                held.attachedTo = line.target;
                ___decidedChanceToHangBodyEarly = false;
                held.bodyAudio.volume = 0.8f;
                held.bodyAudio.PlayOneShot(__instance.hangPlayerSFX);
                ___currentlyHeldBody = null;
                return false;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("SpiderHangPatch failed: " + e);
                return true;
            }
        }
    }

    // The spider speeds up as it closes in on the player it is chasing, but only while it can see them.
    // The spider's movement is worked out on the host (its "owner"), so this only runs there and
    // the other players just see the spider move faster.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Update))]
    internal static class SpiderSpeedPatch
    {
        private sealed class Boost { public float Multiplier = 1f; }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, Boost> Boosts
            = new System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, Boost>();

        private sealed class Alert { public float Until; public Vector3 Spot; }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, Alert> Alerts
            = new System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, Alert>();

        // Called when a player touches one of this spider's webs.
        internal static void RaiseAlert(SandSpiderAI spider, Vector3 spot)
        {
            Alert a = Alerts.GetOrCreateValue(spider);
            a.Until = Time.time + Mathf.Max(0.5f, Plugin.WebAlertSeconds.Value);
            a.Spot = spot;
        }

        // Burst of speed towards a disturbed web. Does not apply while carrying or wrapping a victim.
        private static float ApplyWebAlert(SandSpiderAI spider, DeadBodyInfo held, bool spooling)
        {
            if (!Plugin.WebAlertEnabled.Value) return 1f;
            if (!Alerts.TryGetValue(spider, out Alert a) || Time.time >= a.Until) return 1f;
            if (held != null || spooling || spider.stunNormalizedTimer > 0f || spider.spiderSpeed <= 1f) return 1f;
            float dist = Vector3.Distance(spider.meshContainer.position, a.Spot);
            if (dist < 2.5f) { a.Until = 0f; return 1f; }
            float far = Mathf.Max(1f, Plugin.WebAlertFarMeters.Value);
            float extra = Mathf.Max(0f, Plugin.WebAlertPercent.Value) + Mathf.Max(0f, Plugin.WebAlertFarBonusPercent.Value) * Mathf.Clamp01(dist / far);
            float mult = 1f + extra / 100f;
            spider.agent.speed *= mult;
            spider.spiderSpeed *= mult;
            return mult;
        }

        // A faster spider also needs to accelerate and turn faster, otherwise the path-follower brakes hard
        // for every corner and the spider seems to lose all its speed when turning.
        private sealed class Handling { public float Accel; public float Turn; public bool Captured; }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, Handling> HandlingStates
            = new System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, Handling>();

        private static void UpdateHandling(SandSpiderAI spider, float total)
        {
            Handling h = HandlingStates.GetOrCreateValue(spider);
            if (total > 1.001f)
            {
                if (!h.Captured)
                {
                    h.Accel = spider.agent.acceleration;
                    h.Turn = spider.agent.angularSpeed;
                    h.Captured = true;
                }
                spider.agent.acceleration = h.Accel * total * 1.5f;
                spider.agent.angularSpeed = h.Turn * total * 1.5f;
            }
            else if (h.Captured)
            {
                spider.agent.acceleration = h.Accel;
                spider.agent.angularSpeed = h.Turn;
                h.Captured = false;
            }
        }

        private static void Postfix(SandSpiderAI __instance, bool ___watchFromDistance, float ___timeSinceHittingPlayer, DeadBodyInfo ___currentlyHeldBody, bool ___spoolingPlayerBody)
        {
            try
            {
                if (!__instance.IsOwner || __instance.isEnemyDead) return;
                float total = ApplyWebAlert(__instance, ___currentlyHeldBody, ___spoolingPlayerBody);
                if (!Plugin.ChaseBoostEnabled.Value) { UpdateHandling(__instance, total); return; }
                Boost boost = Boosts.GetOrCreateValue(__instance);

                PlayerControllerB prey = __instance.targetPlayer;
                // Only while actually running at someone: not watching from a distance, not stunned,
                // not in the short pause after a bite, and not once the prey is already down.
                bool chasing = __instance.currentBehaviourStateIndex == 2
                    && prey != null && !prey.isPlayerDead
                    && !___watchFromDistance
                    && __instance.stunNormalizedTimer <= 0f
                    && ___timeSinceHittingPlayer >= 0.5f
                    && __instance.spiderSpeed > 1f;

                float maxExtra = Mathf.Max(0f, Plugin.ChaseBoostMaxPercent.Value) / 100f;
                float target = 1f;
                if (chasing)
                {
                    Vector3 from = __instance.meshContainer.position;
                    Vector3 eyes = prey.gameplayCamera.transform.position;
                    // "Direct line of sight": nothing solid between the spider and the player's eyes.
                    bool canSee = !Physics.Linecast(from, eyes, StartOfRound.Instance.collidersAndRoomMaskAndDefault);
                    if (canSee)
                    {
                        float near = Plugin.ChaseBoostNearMeters.Value;
                        float far = Mathf.Max(near + 0.1f, Plugin.ChaseBoostFarMeters.Value);
                        float closeness = 1f - Mathf.Clamp01((Vector3.Distance(from, eyes) - near) / (far - near));
                        target = 1f + maxExtra * closeness;
                    }
                }

                // Build up gradually, but let go quickly once the spider loses sight of its prey.
                float ramp = Mathf.Max(0.1f, Plugin.ChaseBoostRampSeconds.Value);
                float perSecond = maxExtra / ramp;
                float step = (target > boost.Multiplier ? perSecond : perSecond * 2f) * Time.deltaTime;
                boost.Multiplier = Mathf.MoveTowards(boost.Multiplier, target, step);

                if (chasing && boost.Multiplier > 1.001f)
                {
                    // The spider has two speed values: the invisible path-follower and the visible body.
                    __instance.agent.speed *= boost.Multiplier;
                    __instance.spiderSpeed *= boost.Multiplier;
                    total *= boost.Multiplier;
                }
                UpdateHandling(__instance, total);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("SpiderSpeedPatch failed: " + e);
            }
        }
    }

    // When a player steps in a web, tell the spider (on the host) where it happened.
    [HarmonyPatch(typeof(SandSpiderAI), "PlayerTripWebClientRpc")]
    internal static class SpiderWebAlertPatch
    {
        private static void Postfix(SandSpiderAI __instance, int trapID)
        {
            try
            {
                if (!__instance.IsOwner || __instance.isEnemyDead) return;
                if (trapID < 0 || trapID >= __instance.webTraps.Count) return;
                SpiderSpeedPatch.RaiseAlert(__instance, __instance.webTraps[trapID].centerOfWeb.position);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("SpiderWebAlertPatch failed: " + e);
            }
        }
    }

    // The game only hangs a victim once the spider is within 0.1 m of its chosen wall spot. A spider that
    // bumps into a wall, railing or grate and shuffles about may never get that close, so accept a little less.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Update))]
    internal static class SpiderWallReachPatch
    {
        private static void Postfix(SandSpiderAI __instance, ref bool ___reachedWallPosition, bool ___gotWallPositionInLOS, bool ___onWall)
        {
            try
            {
                float reach = Plugin.WallReachMeters.Value;
                if (reach <= 0.1f || !__instance.IsOwner || __instance.isEnemyDead) return;
                if (___reachedWallPosition || !__instance.lookingForWallPosition || !___gotWallPositionInLOS || !___onWall) return;
                float d = Vector3.Distance(__instance.meshContainer.position, __instance.wallPosition);
                if (d < reach)
                {
                    ___reachedWallPosition = true;
                    if (d >= 0.1f) Plugin.Dbg("Spider wall spot accepted at " + d.ToString("0.00") + " m (the game alone would have wanted 0.10 m).");
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("SpiderWallReachPatch failed: " + e);
            }
        }
    }

    // More webs, placed more often, over a wider area around where the spider started.
    // The spider's patrolling is worked out on the host, so only the host's settings matter.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Start))]
    internal static class SpiderWebCountPatch
    {
        private static void Postfix(SandSpiderAI __instance)
        {
            try
            {
                float m = Plugin.WebCountMultiplier.Value;
                if (m > 0f && Mathf.Abs(m - 1f) > 0.01f)
                {
                    __instance.maxWebTrapsToPlace = Mathf.Max(1, Mathf.RoundToInt(__instance.maxWebTrapsToPlace * m));
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("SpiderWebCountPatch failed: " + e);
            }
        }
    }

    // Turrets and spike traps both look for the local player's real body, which stays where it was (hidden) while the
    // player is wrapped up. A wrapped player is neither shot nor crushed.
    internal static class HazardIgnorePatch
    {
        internal static void TurretPostfix(ref PlayerControllerB __result)
        {
            try { if (__result != null && Cocoon.IsCocooned(__result)) __result = null; }
            catch (Exception) { }
        }

        internal static void TurretLosPrefix(PlayerControllerB ___targetPlayerWithRotation, ref bool ___targetingDeadPlayer)
        {
            try { if (___targetPlayerWithRotation != null && Cocoon.IsCocooned(___targetPlayerWithRotation)) ___targetingDeadPlayer = true; }
            catch (Exception) { }
        }

        // false = skip the trap's own code
        internal static bool SpikePrefix(Collider other)
        {
            try
            {
                PlayerControllerB pc = other != null ? other.gameObject.GetComponent<PlayerControllerB>() : null;
                if (pc != null && Cocoon.IsCocooned(pc)) return false;
            }
            catch (Exception) { }
            return true;
        }
    }

    // The game's landmine counts two things as "the local player": their real body (which this mod teleports around
    // while they are wrapped, and the mine reads a teleport as stepping off) and their stand-in body (the ragdoll the
    // spider carries and hangs). Neither may set a mine off while the player is wrapped.
    internal static class LandmineIgnorePatch
    {
        private static System.Reflection.FieldInfo onMine;
        private static bool onMineSearched;

        private static bool IsWrapped(Collider other)
        {
            if (other == null) return false;
            if (other.CompareTag("Player"))
            {
                PlayerControllerB pc = other.gameObject.GetComponent<PlayerControllerB>();
                return pc != null && Cocoon.IsCocooned(pc);
            }
            if (other.tag.StartsWith("PlayerRagdoll"))
            {
                DeadBodyInfo db = other.GetComponent<DeadBodyInfo>();
                return db != null && db.playerScript != null && Cocoon.IsCocooned(db.playerScript);
            }
            return false;
        }

        // false = skip the mine's own code
        internal static bool Prefix(Collider other)
        {
            try { return !IsWrapped(other); }
            catch (Exception) { return true; }
        }

        // The mine also sets itself off when the local player is "on" it and gets teleported: forget they are on it.
        internal static void UpdatePrefix(object __instance)
        {
            try
            {
                PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (me == null || !Cocoon.IsCocooned(me)) return;
                if (!onMineSearched)
                {
                    onMineSearched = true;
                    onMine = AccessTools.Field(__instance.GetType(), "localPlayerOnMine");
                }
                if (onMine != null) onMine.SetValue(__instance, false);
            }
            catch (Exception) { }
        }
    }

    // DebugLogging only: while the local player is wrapped in a cocoon (and for 6 s after), write down every sound
    // that starts or stops playing anywhere in the game, and every one-shot sound, with where it comes from.
    // Extra rolls while a victim is being wrapped. The game's wrap animation turns the body for about the first 2 s of its 4 s and then
    // holds it still. We keep turning it round the same axis for the rest of the wrap, ending on a whole number of turns.
    internal static class WrapSpin
    {
        private sealed class St
        {
            public SandSpiderAI S; public DeadBodyInfo Body; public float T0;
            public Quaternion Last; public bool Have; public Vector3 Sum, Axis;
            public float TStop = -1f, StillFor, Extra;
        }
        private static readonly Dictionary<int, St> BySpider = new Dictionary<int, St>();
        private static readonly Dictionary<DeadBodyInfo, St> ByBody = new Dictionary<DeadBodyInfo, St>();
        private static readonly FieldInfo Held = AccessTools.Field(typeof(SandSpiderAI), "currentlyHeldBody");

        internal static void Begin(SandSpiderAI s)
        {
            if (s == null || Plugin.WrapExtraRolls.Value <= 0.01f) return;
            int id = s.GetInstanceID();
            if (BySpider.ContainsKey(id)) return;
            CocoonRunner.Run(Drive(s, id));
        }

        private static IEnumerator Drive(SandSpiderAI s, int id)
        {
            St st = new St { S = s };
            BySpider[id] = st;
            float wait = 0f;
            while (s != null && Held.GetValue(s) == null && wait < 3f) { wait += Time.deltaTime; yield return null; }
            st.T0 = Time.time;
            const float total = 4.0f;
            while (s != null && !s.isEnemyDead && Time.time - st.T0 < total + 0.3f)
            {
                DeadBodyInfo b = Held.GetValue(s) as DeadBodyInfo;
                Transform mt = s.mouthTarget;
                if (b == null || mt == null) break;
                if (st.Body != b) { if (st.Body != null) ByBody.Remove(st.Body); st.Body = b; ByBody[b] = st; }
                float el = Time.time - st.T0, dt = Mathf.Max(Time.deltaTime, 0.001f);
                if (st.Have)
                {
                    Quaternion d = mt.rotation * Quaternion.Inverse(st.Last);
                    float ang; Vector3 ax; d.ToAngleAxis(out ang, out ax);
                    if (ang > 180f) ang -= 360f;
                    float speed = Mathf.Abs(ang) / dt;
                    if (el < 2.6f && Mathf.Abs(ang) > 0.3f) st.Sum += ax * ang;
                    if (st.TStop < 0f && el > 0.8f)
                    {
                        if (speed < 8f) { st.StillFor += dt; if (st.StillFor > 0.25f) st.TStop = el - 0.25f; }
                        else st.StillFor = 0f;
                    }
                }
                st.Last = mt.rotation; st.Have = true;
                if (st.TStop < 0f && el > 2.4f) st.TStop = el;
                if (st.TStop >= 0f && el < total)
                {
                    float u = Mathf.Clamp01((el - st.TStop) / Mathf.Max(0.3f, total - st.TStop));
                    u = u * u * (3f - 2f * u);
                    st.Extra = 360f * Plugin.WrapExtraRolls.Value * u;
                    if (st.Axis == Vector3.zero)
                    {
                        st.Axis = st.Sum.sqrMagnitude > 0.01f ? st.Sum.normalized : mt.up;
                        Plugin.Log.LogInfo("Wrap spin: the animation stopped rolling at " + st.TStop.ToString("0.0") + " s; adding " + Plugin.WrapExtraRolls.Value.ToString("0.#") + " extra rolls round " + st.Axis.ToString("0.00") + ".");
                    }
                }
                else if (el >= total) st.Extra = 0f;
                yield return null;
            }
            if (st.Body != null) ByBody.Remove(st.Body);
            BySpider.Remove(id);
        }

        internal static void Apply(DeadBodyInfo body)
        {
            if (ByBody.Count == 0) return;
            St st;
            if (!ByBody.TryGetValue(body, out st) || st.Extra <= 0.01f || st.Axis == Vector3.zero) return;
            Rigidbody l = body.attachedLimb;
            if (l == null || body.attachedTo == null) return;
            Quaternion q = Quaternion.AngleAxis(st.Extra, st.Axis) * body.attachedTo.rotation;
            l.rotation = q;
            l.transform.rotation = q;
        }
    }

    [HarmonyPatch(typeof(DeadBodyInfo), "LateUpdate")]
    internal static class WrapSpinPatch
    {
        private static void Postfix(DeadBodyInfo __instance)
        {
            try { WrapSpin.Apply(__instance); } catch (Exception) { }
        }
    }

    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.SpiderTurnBodyIntoWebClientRpc))]
    internal static class WrapSpinStartPatch
    {
        private static void Postfix(SandSpiderAI __instance)
        {
            try { WrapSpin.Begin(__instance); } catch (Exception) { }
        }
    }

    // Muffles the voice of anyone who is wrapped up, with the same settings the centipede uses (low-pass filter on their voice source).
    // On a joiner's game the game moves the spider's body in steps: the host only sends a new position once the spider has moved
    // half a metre, and the joiner nearly snaps to each one. The legs follow every step, which looks like jitter. Here the position the
    // game steers towards is smoothed first, so the body (and so the legs) glides.
    internal static class JoinerSmooth
    {
        internal sealed class JS { public Vector3 Received, Smoothed, Vel; public bool Has; }
        internal static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, JS> Table
            = new System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, JS>();
        private static bool logged;

        internal static void Received(SandSpiderAI s)
        {
            if (s == null || s.IsOwner || !Plugin.SmoothJoinerSpider.Value) return;
            JS j = Table.GetValue(s, k => new JS());
            j.Received = s.meshContainerServerPosition;
            if (!j.Has) { j.Smoothed = s.meshContainer != null ? s.meshContainer.position : j.Received; j.Has = true; }
        }

        internal static void Before(SandSpiderAI s)
        {
            if (s == null || s.IsOwner || s.isEnemyDead || !Plugin.SmoothJoinerSpider.Value) return;
            JS j;
            if (!Table.TryGetValue(s, out j) || !j.Has) return;
            if (Vector3.Distance(j.Smoothed, j.Received) > 6f) { j.Smoothed = j.Received; j.Vel = Vector3.zero; }
            else j.Smoothed = Vector3.SmoothDamp(j.Smoothed, j.Received, ref j.Vel, 0.2f);
            s.meshContainerServerPosition = j.Smoothed;
            if (!logged) { logged = true; Plugin.Log.LogInfo("Joiner spider smoothing is active on this game."); }
        }
    }

    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.SyncMeshContainerPositionClientRpc))]
    internal static class JoinerSmoothReceivePatch
    {
        private static void Postfix(SandSpiderAI __instance) { try { JoinerSmooth.Received(__instance); } catch (Exception) { } }
    }

    [HarmonyPatch(typeof(SandSpiderAI), "LateUpdate")]
    internal static class JoinerSmoothFramePatch
    {
        private static void Prefix(SandSpiderAI __instance) { try { JoinerSmooth.Before(__instance); } catch (Exception) { } }
    }

    // The web's "stuck" loop is started on every player's game when someone trips it, but the game only stops it for the
    // player it believes is held (which is never set on other players' games, and our own release code clears without
    // stopping it). So it could loop for ever. Here: while the loop plays, check a few times a second that a living,
    // un-cocooned player is really inside the web, and stop it if not.
    [HarmonyPatch(typeof(SandSpiderWebTrap), "Update")]
    internal static class WebLoopWatchdogPatch
    {
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderWebTrap, float[]> State
            = new System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderWebTrap, float[]>();

        private static void Postfix(SandSpiderWebTrap __instance)
        {
            try
            {
                AudioSource au = __instance.webAudio;
                if (au == null) return;
                float[] st = State.GetValue(__instance, k => new float[2]); // [0] playing since, [1] next check
                if (!au.isPlaying) { st[0] = 0f; return; }
                if (st[0] <= 0f) { st[0] = Time.time; st[1] = Time.time + 0.75f; return; }
                if (Time.time < st[1]) return;
                st[1] = Time.time + 0.25f;
                Collider area = __instance.GetComponent<Collider>();
                StartOfRound sor = StartOfRound.Instance;
                bool someoneInside = false;
                if (area != null && sor != null)
                {
                    foreach (PlayerControllerB p in sor.allPlayerScripts)
                    {
                        if (p == null || !p.isPlayerControlled || p.isPlayerDead || p.thisController == null) continue;
                        if (Cocoon.IsCocooned(p)) continue;
                        if (area.bounds.Intersects(p.thisController.bounds)) { someoneInside = true; break; }
                    }
                }
                if (!someoneInside)
                {
                    au.Stop();
                    st[0] = 0f;
                    Plugin.Dbg("Web stuck-sound was still looping with nobody in the web: stopped it.");
                }
            }
            catch (Exception) { }
        }
    }

    // Every game hangs the body for itself, from wherever its own copy of the body happened to be, so the cocoon could end up
    // up to a couple of metres apart (and inside a wall) on a joiner. The spider's owner says where its hang point ended up
    // and the other games move theirs to the same place.
    internal static class HangSync
    {
        internal const string Name = "HungToDry.HangPos";

        internal static void Announce(CocoonState st)
        {
            if (st == null || st.Spider == null || !st.Spider.IsOwner) return;
            CocoonRunner.Run(Send(st));
        }

        // The rope's end is a physics object, so each game's copy swings and settles a little differently (and can
        // catch on a wall). While the cocoon is hung the owner streams where its rope end is and the other games hold
        // theirs there.
        private static IEnumerator Send(CocoonState st)
        {
            yield return new WaitForSeconds(0.3f);
            int sent = 0;
            while (true)
            {
                try
                {
                    Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                    SandSpiderAI sp = st.Spider;
                    if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null || sp == null || sp.NetworkObject == null || !sp.NetworkObject.IsSpawned || !st.Hung) yield break;
                    if (nm.ConnectedClientsIds.Count >= 2)
                    {
                        DeadBodyInfo b = st.StandIn != null ? st.StandIn : (st.Player != null ? st.Player.deadBody : null);
                        if (b == null || b.attachedTo == null) yield break;
                        Vector3 pos = b.attachedTo.position;
                        using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(48, Unity.Collections.Allocator.Temp))
                        {
                            w.WriteValueSafe(sp.NetworkObject.NetworkObjectId);
                            w.WriteValueSafe(st.Player != null ? (int)st.Player.playerClientId : -1);
                            w.WriteValueSafe(pos.x); w.WriteValueSafe(pos.y); w.WriteValueSafe(pos.z);
                            nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                        }
                        if (sent++ == 0) Plugin.Dbg("Hang position sent: " + pos.ToString("F2") + " (and every 0.2 s while hung)");
                    }
                }
                catch (Exception e) { Plugin.Log.LogWarning("Hang sync: could not send: " + e.Message); yield break; }
                yield return new WaitForSeconds(0.2f);
            }
        }

        private sealed class Follow { public Vector3 Latest; public float Stamp; public bool Running; }
        private static readonly Dictionary<ulong, Follow> Following = new Dictionary<ulong, Follow>();

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong id; int pid; float x, y, z;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out pid); reader.ReadValueSafe(out x); reader.ReadValueSafe(out y); reader.ReadValueSafe(out z);
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                Unity.Netcode.NetworkObject no;
                if (nm == null || nm.SpawnManager == null || !nm.SpawnManager.SpawnedObjects.TryGetValue(id, out no) || no == null) return;
                SandSpiderAI sp = no.GetComponent<SandSpiderAI>();
                if (sp == null || sp.IsOwner) return;
                Follow f;
                ulong key = id * 16UL + (ulong)(pid & 15);
                if (!Following.TryGetValue(key, out f)) { f = new Follow(); Following[key] = f; }
                f.Latest = new Vector3(x, y, z); f.Stamp = Time.time;
                if (!f.Running) { f.Running = true; CocoonRunner.Run(Hold(sp, pid, f)); }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Hang sync: bad message: " + e.Message); }
        }

        private static List<DeadBodyInfo> BodiesOf(SandSpiderAI sp, int pid)
        {
            List<DeadBodyInfo> list = new List<DeadBodyInfo>();
            foreach (KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
            {
                CocoonState st = kv.Value;
                if (st.Spider != sp || !st.Hung || kv.Key != pid) continue;
                if (st.StandIn != null && st.StandIn.attachedTo != null) list.Add(st.StandIn);
                if (st.Player != null && st.Player.deadBody != null && st.Player.deadBody != st.StandIn && st.Player.deadBody.attachedTo != null) list.Add(st.Player.deadBody);
            }
            return list;
        }

        // Holds this game's rope end at the owner's position until the cocoon is gone or the messages stop.
        private static IEnumerator Hold(SandSpiderAI sp, int pid, Follow f)
        {
            Dictionary<Transform, Vector3> vel = new Dictionary<Transform, Vector3>();
            HashSet<Transform> done = new HashSet<Transform>();
            float firstSeen = -1f;
            while (sp != null && Time.time - f.Stamp < 3f)
            {
                try
                {
                    foreach (DeadBodyInfo b in BodiesOf(sp, pid))
                    {
                        Transform t = b.attachedTo;
                        // Only the hang rope's end: before this game has hung its own copy the body is still attached to the spider's mouth.
                        if (t.GetComponentInParent<SetLineRendererPoints>() == null) continue;
                        Rigidbody rb = t.GetComponent<Rigidbody>();
                        if (rb != null && !rb.isKinematic) rb.isKinematic = true;
                        Vector3 v; vel.TryGetValue(t, out v);
                        if (done.Add(t))
                        {
                            Plugin.Log.LogInfo("Hang position sync: holding the rope end at the spider owner's position (was " + Vector3.Distance(t.position, f.Latest).ToString("0.00") + " m away"
                                + (rb != null ? ", it was a physics object" : ", no physics object") + ").");
                            if (firstSeen < 0f) firstSeen = Time.time;
                        }
                        t.position = Vector3.SmoothDamp(t.position, f.Latest, ref v, 0.15f);
                        vel[t] = v;
                    }
                }
                catch (Exception e) { Plugin.Log.LogWarning("Hang sync: could not apply: " + e.Message); break; }
                yield return null;
            }
            f.Running = false;
        }
    }

    internal static class VoiceMuffle
    {
        private static float nextRefresh;
        private static readonly HashSet<int> On = new HashSet<int>();
        private static readonly HashSet<int> NoSrcLogged = new HashSet<int>();
        private static float next;

        internal static void Tick()
        {
            try
            {
                if (!Plugin.MuffleVoices.Value && On.Count == 0) return;
                if (Time.time < next) return;
                next = Time.time + 0.25f;
                StartOfRound sor = StartOfRound.Instance;
                if (sor == null || sor.allPlayerScripts == null) return;
                for (int i = 0; i < sor.allPlayerScripts.Length; i++)
                {
                    PlayerControllerB p = sor.allPlayerScripts[i];
                    if (p == null) continue;
                    int id = (int)p.playerClientId;
                    bool want = Plugin.MuffleVoices.Value && Cocoon.IsCocooned(p) && !p.isPlayerDead;
                    bool has = On.Contains(id);
                    if (!want && !has) continue;
                    AudioSource src = p.currentVoiceChatAudioSource;
                    if (src == null && Time.time >= nextRefresh) { nextRefresh = Time.time + 3f; sor.RefreshPlayerVoicePlaybackObjects(); src = p.currentVoiceChatAudioSource; } // the game logs a line each time, so not every tick
                    if (src == null)
                    {
                        if (want && NoSrcLogged.Add(id)) Plugin.Log.LogInfo("Voice muffle: player " + id + " is wrapped but has no voice source in this game (normal for your own player when playing alone).");
                        if (!want) { On.Remove(id); NoSrcLogged.Remove(id); p.voiceMuffledByEnemy = false; }
                        continue;
                    }
                    NoSrcLogged.Remove(id);
                    AudioLowPassFilter lp = src.GetComponent<AudioLowPassFilter>();
                    OccludeAudio oc = src.GetComponent<OccludeAudio>();
                    if (want)
                    {
                        if (lp != null) lp.lowpassResonanceQ = Plugin.MuffleResonance.Value;
                        if (oc != null) { oc.overridingLowPass = true; oc.lowPassOverride = Plugin.MuffleCutoff.Value; }
                        p.voiceMuffledByEnemy = true;
                        if (On.Add(id)) Plugin.Log.LogInfo("Voice muffle: player " + id + " is muffled while wrapped.");
                    }
                    else
                    {
                        if (lp != null) lp.lowpassResonanceQ = 1f;
                        if (oc != null) { oc.overridingLowPass = false; oc.lowPassOverride = 20000f; }
                        p.voiceMuffledByEnemy = false;
                        On.Remove(id);
                        Plugin.Log.LogInfo("Voice muffle: player " + id + " sounds normal again.");
                    }
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Voice muffle failed: " + e.Message); }
        }
    }

    internal static class SoundDebug
    {
        internal static bool Active;
        private static float lastCocoon = -100f, next, windowStart;
        private static int windowCount, suppressed;
        private static readonly Dictionary<int, string> Playing = new Dictionary<int, string>();

        private static string PathOf(Transform t)
        {
            string s = t != null ? t.name : "?";
            Transform p = t != null ? t.parent : null;
            for (int i = 0; i < 4 && p != null; i++) { s = p.name + "/" + s; p = p.parent; }
            return s;
        }

        private static string Describe(AudioSource a, Vector3 ear, string clipName)
        {
            string mix = a.outputAudioMixerGroup != null ? a.outputAudioMixerGroup.name : "-";
            return PathOf(a.transform) + " | clip=" + clipName + " | loop=" + a.loop + " | vol=" + a.volume.ToString("0.00")
                + " | 3D=" + a.spatialBlend.ToString("0.0") + " | " + Vector3.Distance(a.transform.position, ear).ToString("0.0") + " m away | mixer=" + mix
                + (a.mute ? " | MUTED" : "");
        }

        internal static void Tick()
        {
            try
            {
                PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (me == null || !Plugin.DebugLogging.Value || !Plugin.VerboseLogs.Value) { Active = false; return; }
                if (Cocoon.IsCocooned(me) && !me.isPlayerDead) lastCocoon = Time.time;
                bool was = Active;
                Active = Time.time - lastCocoon < 6f || (Plugin.LogAllSounds != null && Plugin.LogAllSounds.Value);
                if (!Active) { if (Playing.Count > 0) Playing.Clear(); return; }
                if (!was) Plugin.Log.LogInfo("Sound debug: watching every sound while you are wrapped up (and for 6 s afterwards).");
                if (Time.time < next) return;
                next = Time.time + 0.25f;
                Vector3 ear = me.gameplayCamera != null ? me.gameplayCamera.transform.position : me.transform.position;
                HashSet<int> now = new HashSet<int>();
                foreach (AudioSource a in UnityEngine.Object.FindObjectsOfType<AudioSource>())
                {
                    if (a == null || !a.isPlaying) continue;
                    int id = a.GetInstanceID();
                    now.Add(id);
                    if (Playing.ContainsKey(id)) continue;
                    string d = Describe(a, ear, a.clip != null ? a.clip.name : "(one-shot)");
                    Playing[id] = d;
                    Plugin.Log.LogInfo("Sound start: " + d);
                }
                List<int> gone = null;
                foreach (KeyValuePair<int, string> kv in Playing)
                    if (!now.Contains(kv.Key)) { if (gone == null) gone = new List<int>(); gone.Add(kv.Key); }
                if (gone != null)
                    foreach (int id in gone) { Plugin.Log.LogInfo("Sound stop: " + Playing[id]); Playing.Remove(id); }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Sound debug failed: " + e.Message); }
        }

        internal static void OneShot(AudioSource src, AudioClip clip, float volume)
        {
            if (!Plugin.VerboseLogs.Value) return;
            try
            {
                if (!Active) return;
                if (Time.time - windowStart > 1f) { windowStart = Time.time; windowCount = 0; if (suppressed > 0) { Plugin.Log.LogInfo("Sound one-shot: " + suppressed + " more in the last second not shown."); suppressed = 0; } }
                if (++windowCount > 15) { suppressed++; return; }
                Vector3 ear = Camera.main != null ? Camera.main.transform.position : src.transform.position;
                Plugin.Log.LogInfo("Sound one-shot: " + Describe(src, ear, clip.name) + " | scale=" + volume.ToString("0.00"));
            }
            catch (Exception) { }
        }
    }

    // Spider footsteps played as one-shot sounds: scale them by the footstep volume setting.
    internal static class SpiderStepSoundPatch
    {
        static int logged;
        internal static void Prefix(AudioSource __instance, AudioClip clip, ref float volumeScale)
        {
            try
            {
                if (clip == null || __instance == null) return;
                SoundDebug.OneShot(__instance, clip, volumeScale);
                string n = clip.name;
                bool stepLike = n.IndexOf("step", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("foot", StringComparison.OrdinalIgnoreCase) >= 0;
                if (!stepLike && !Plugin.DebugLogging.Value) return;
                if (__instance.GetComponentInParent<SandSpiderAI>() == null) return;
                if (Plugin.DebugLogging.Value && Plugin.VerboseLogs.Value && logged < 30)
                {
                    logged++;
                    Plugin.Dbg("Spider one-shot sound: clip='" + n + "' source='" + __instance.gameObject.name + "' scale=" + volumeScale.ToString("0.00") + " stepLike=" + stepLike);
                }
            }
            catch (Exception) { }
        }
    }

    // Stops any monster picking a wrapped-up player's hidden body as the answer to "who is nearest / who can I see".
    internal static class EnemyPickPlayerPatch
    {
        internal static void Postfix(ref PlayerControllerB __result)
        {
            try
            {
                if (__result != null && Cocoon.IsCocooned(__result)) __result = null;
            }
            catch (Exception) { }
        }
    }

    // Snare fleas and thumpers: if one has locked on to a wrapped-up player anyway, make it let go.
    internal static class EnemyDropTargetPatch
    {
        // A hiding snare flea drops when the local player is below it. If this game's own player is wrapped up
        // (their hidden body is still where they were caught), it must not fall. Run before AND after the
        // flea's own update so there is no frame where the check can fire.
        internal static void HoldFlea(EnemyAI e)
        {
            try
            {
                CentipedeAI flea = e as CentipedeAI;
                if (flea == null) return;
                PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                FieldInfo tf = TriggeredFallField;
                if (me == null || tf == null) return;
                if (Cocoon.IsCocooned(me)) { tf.SetValue(flea, true); FleaHeld.Add(flea); }
                else if (FleaHeld.Remove(flea)) tf.SetValue(flea, false);
            }
            catch (Exception) { }
        }

        internal static void Prefix(EnemyAI __instance) { HoldFlea(__instance); }

        // Looked up once (this runs every frame for every snare flea).
        private static readonly FieldInfo TriggeredFallField = typeof(CentipedeAI).GetField("triggeredFall", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        static float nextLog;
        static readonly HashSet<CentipedeAI> FleaHeld = new HashSet<CentipedeAI>();
        internal static void Postfix(EnemyAI __instance)
        {
            try
            {
                if (!(__instance is CentipedeAI) && !(__instance is CrawlerAI)) return;
                HoldFlea(__instance);
                PlayerControllerB t = __instance.targetPlayer;
                if (t == null || !Cocoon.IsCocooned(t)) return;
                __instance.targetPlayer = null;
                __instance.movingTowardsTargetPlayer = false;
                if (Time.time >= nextLog)
                {
                    nextLog = Time.time + 5f;
                    Plugin.Dbg(__instance.GetType().Name + " dropped its target: that player is wrapped up.");
                }
            }
            catch (Exception) { }
        }
    }

    // Turns the spider's footsteps down. Finds the spider's footstep audio sources once (by name), remembers
    // each one's original volume, and keeps them at the chosen fraction of it. Only affects this game's audio.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Update))]
    internal static class SpiderQuietStepsPatch
    {
        private sealed class Found
        {
            public List<AudioSource> Sources = new List<AudioSource>();
            public List<float> BaseVolumes = new List<float>();
            public List<float> BaseMax = new List<float>();
            public List<float> BaseMin = new List<float>();
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, Found> Table
            = new System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, Found>();

        private static readonly HashSet<AudioSource> Handled = new HashSet<AudioSource>();
        internal static bool IsHandled(AudioSource a) { return a != null && Handled.Contains(a); }

        private static bool LooksLikeSteps(string n)
        {
            if (string.IsNullOrEmpty(n)) return false;
            n = n.ToLowerInvariant();
            return n.Contains("foot") || n.Contains("step");
        }

        private static void Postfix(SandSpiderAI __instance)
        {
            try
            {
                Found f;
                if (!Table.TryGetValue(__instance, out f))
                {
                    f = new Found();
                    Table.Add(__instance, f);
                    HashSet<AudioSource> seen = new HashSet<AudioSource>();
                    // 1. fields of the spider script with "foot"/"step" in the name
                    foreach (FieldInfo fi in typeof(SandSpiderAI).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                    {
                        if (fi.FieldType != typeof(AudioSource) || !LooksLikeSteps(fi.Name)) continue;
                        AudioSource a = fi.GetValue(__instance) as AudioSource;
                        if (a != null && seen.Add(a)) { f.Sources.Add(a); f.BaseVolumes.Add(a.volume); f.BaseMax.Add(a.maxDistance); f.BaseMin.Add(a.minDistance); Handled.Add(a); }
                    }
                    // 2. audio sources on the spider whose own name has "foot"/"step" in it
                    foreach (AudioSource a in __instance.GetComponentsInChildren<AudioSource>(true))
                    {
                        if (a != null && LooksLikeSteps(a.gameObject.name) && seen.Add(a)) { f.Sources.Add(a); f.BaseVolumes.Add(a.volume); f.BaseMax.Add(a.maxDistance); f.BaseMin.Add(a.minDistance); Handled.Add(a); }
                    }
                    if (Plugin.DebugLogging.Value)
                    {
                        foreach (AudioSource a in __instance.GetComponentsInChildren<AudioSource>(true))
                        {
                            Plugin.Verbose("Spider audio source: '" + a.gameObject.name + "' volume=" + a.volume.ToString("0.00") + " min=" + a.minDistance.ToString("0.0") + " max=" + a.maxDistance.ToString("0.0") + " rolloff=" + a.rolloffMode + " spatial=" + a.spatialBlend.ToString("0.0") +
                                " clip=" + (a.clip != null ? a.clip.name : "-") + " quietened=" + seen.Contains(a));
                        }
                    }
                    Plugin.Verbose("Spider footsteps: found " + f.Sources.Count + " audio source(s) to turn down.");
                }
                for (int i = 0; i < f.Sources.Count; i++)
                {
                    if (f.Sources[i] == null) continue;
                    float q = Ceiling.StalkQuiet(__instance);
                    f.Sources[i].volume = f.BaseVolumes[i] * q;
                    float range = Mathf.Clamp(Plugin.SpiderFootstepRange.Value, 0.1f, 1f);
                    f.Sources[i].maxDistance = f.BaseMax[i] * range * Mathf.Max(q, 0.25f);
                    f.Sources[i].minDistance = Mathf.Min(f.BaseMin[i], f.Sources[i].maxDistance);
                }
            }
            catch (Exception) { }
        }
    }

    // The spider's web line, like the fox's tongue. The host decides when it starts and stops and tells every game.
    // Every game draws the line; only the pulled player's own game applies the pull (players move on their own game).
    internal static class SpiderWeb
    {
        internal const string Name = "SpiderCocoon.Web";

        private sealed class Entry
        {
            public SandSpiderAI Spider; public PlayerControllerB Target; public LineRenderer Line; public float Start, NextFear, NextSpool; public Transform Anchor;
        }

        private static readonly Dictionary<ulong, Entry> Active = new Dictionary<ulong, Entry>();

        private static ulong Id(SandSpiderAI s)
        {
            Unity.Netcode.NetworkObject no = s.NetworkObject;
            return no != null ? no.NetworkObjectId : (ulong)(uint)s.GetInstanceID();
        }

        // Where the line starts: the middle of the body, a little towards the player (the spider faces the player while it shoots,
        // so this does not depend on which way the model's own "forward" points).
        internal static Vector3 Mouth(SandSpiderAI s, Vector3 toward)
        {
            Transform m = s.meshContainer != null ? s.meshContainer : s.transform;
            Vector3 c;
            SkinnedMeshRenderer r = s.spiderNormalMesh;
            // The spider's own abdomen position (the game uses it for placing webs); fall back to the middle of the model.
            if (s.abdomen != null) c = s.abdomen.position;
            else if (r != null) c = r.bounds.center; else c = m.position + Vector3.up * 1f;
            Vector3 d = toward - c; d.y = 0f;
            if (d.sqrMagnitude < 0.01f) { d = m.forward; d.y = 0f; }
            d.Normalize();
            return c + d * Plugin.WebOriginForward.Value + Vector3.up * Plugin.WebOriginUp.Value;
        }

        internal static void Start(SandSpiderAI s, PlayerControllerB target)
        {
            Begin(Id(s), s, target);
            Send(true, Id(s), (int)target.playerClientId);
        }

        internal static void Stop(SandSpiderAI s)
        {
            if (s == null) return;
            End(Id(s));
            Send(false, Id(s), 0);
        }

        private static void Send(bool start, ulong id, int playerId)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsListening || !nm.IsServer || nm.CustomMessagingManager == null || !CocoonNet.Ready || nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(start);
                    w.WriteValueSafe(id);
                    w.WriteValueSafe(playerId);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Spider web: could not send: " + e.Message); }
        }

        internal static void OnMessage(ulong senderClientId, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                bool start; ulong id; int pid;
                reader.ReadValueSafe(out start);
                reader.ReadValueSafe(out id);
                reader.ReadValueSafe(out pid);
                if (!start) { End(id); return; }
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                Unity.Netcode.NetworkObject no;
                if (nm == null || nm.SpawnManager == null || !nm.SpawnManager.SpawnedObjects.TryGetValue(id, out no) || no == null) return;
                SandSpiderAI s = no.GetComponent<SandSpiderAI>();
                PlayerControllerB[] ps = StartOfRound.Instance.allPlayerScripts;
                if (s == null || pid < 0 || pid >= ps.Length) return;
                Begin(id, s, ps[pid]);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Spider web: bad message: " + e.Message); }
        }

        private static void Begin(ulong id, SandSpiderAI s, PlayerControllerB target)
        {
            End(id);
            List<ulong> dead = null;
            foreach (KeyValuePair<ulong, Entry> kv in Active) if (kv.Value.Spider == null) { if (dead == null) dead = new List<ulong>(); dead.Add(kv.Key); }
            if (dead != null) foreach (ulong d in dead) End(d);

            GameObject go = new GameObject("SpiderWebLine");
            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true; lr.positionCount = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            LineRenderer src = null;
            if (s.hangBodyPhysicsPrefab != null) src = s.hangBodyPhysicsPrefab.GetComponentInChildren<LineRenderer>(true);
            if (src != null)
            {
                lr.sharedMaterial = src.sharedMaterial; lr.startWidth = src.startWidth; lr.endWidth = src.endWidth; lr.textureMode = src.textureMode;
            }
            else
            {
                lr.material = new Material(Shader.Find("Sprites/Default"));
                lr.startWidth = 0.05f; lr.endWidth = 0.05f;
            }
            Vector3 m = Mouth(s, target.transform.position);
            lr.SetPosition(0, m); lr.SetPosition(1, m);
            // The start of the line is pinned to the spider itself: a point fixed to its abdomen that moves and turns with it.
            Transform anchor = null;
            try
            {
                if (s.abdomen != null)
                {
                    GameObject ag = new GameObject("SpiderWebAnchor");
                    anchor = ag.transform;
                    anchor.position = m;
                    anchor.SetParent(s.abdomen, true);
                }
            }
            catch (Exception) { }
            Active[id] = new Entry { Spider = s, Target = target, Line = lr, Start = Time.time, NextSpool = Time.time + 4f, Anchor = anchor };
            Spool(s);
            if (!hooked) { hooked = true; Application.onBeforeRender += BeforeRender; }
        }

        private static bool hooked;

        // Runs just before the frame is drawn, after the spider's animation and every other update, so the line start never lags behind the body.
        private static void BeforeRender()
        {
            try
            {
                if (Active.Count == 0) return;
                foreach (KeyValuePair<ulong, Entry> kv in Active) UpdateLine(kv.Value);
            }
            catch (Exception) { }
        }

        private static void UpdateLine(Entry e)
        {
            if (e == null || e.Line == null || e.Spider == null || e.Target == null) return;
            PlayerControllerB local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            Vector3 a = e.Anchor != null ? e.Anchor.position : Mouth(e.Spider, e.Target.transform.position);
            Transform spine = (e.Target == local) ? e.Target.upperSpineLocalPoint : e.Target.upperSpine;
            Vector3 b = spine != null ? spine.position : e.Target.transform.position + Vector3.up * 1.2f;
            float reach = Mathf.Clamp01((Time.time - e.Start) / 0.3f);
            e.Line.SetPosition(0, a);
            e.Line.SetPosition(1, Vector3.Lerp(a, b, reach));
        }

        // The same animation the spider plays when it wraps a body (its "spool" animation, about 4 s).
        private static void Spool(SandSpiderAI s)
        {
            try
            {
                if (s == null || s.creatureAnimator == null) return;
                s.overrideAnimation = 4.05f;
                s.creatureAnimator.SetTrigger("spool");
            }
            catch (Exception) { }
        }

        private static void End(ulong id)
        {
            Entry e;
            if (!Active.TryGetValue(id, out e)) return;
            Active.Remove(id);
            if (e.Line != null) UnityEngine.Object.Destroy(e.Line.gameObject);
            if (e.Anchor != null) UnityEngine.Object.Destroy(e.Anchor.gameObject);
            StopSpool(e.Spider);
        }

        // The line is gone: stop the reeling animation now (the game fades its override layer out once overrideAnimation is
        // used up, and the legs go back to walking), instead of letting the spider keep reeling an empty line for up to 4 s.
        private static void StopSpool(SandSpiderAI s)
        {
            try
            {
                if (s == null || s.isEnemyDead) return;
                s.overrideAnimation = 0f;
                if (s.creatureAnimator != null) s.creatureAnimator.ResetTrigger("spool");
            }
            catch (Exception) { }
        }

        // Each frame, on every game, for the spider that owns the line.
        internal static bool IsActive(SandSpiderAI s) { return s != null && Active.ContainsKey(Id(s)); }

        internal static void Tick(SandSpiderAI s)
        {
            if (s == null || Active.Count == 0) return;
            ulong id = Id(s);
            Entry e;
            if (!Active.TryGetValue(id, out e)) return;
            if (e.Target == null || e.Target.isPlayerDead || Time.time - e.Start > 9f || s.isEnemyDead) { End(id); return; }

            PlayerControllerB local = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            Vector3 a = Mouth(s, e.Target.transform.position);
            Transform spine = (e.Target == local) ? e.Target.upperSpineLocalPoint : e.Target.upperSpine;
            Vector3 b = spine != null ? spine.position : e.Target.transform.position + Vector3.up * 1.2f;
            float el = Time.time - e.Start;
            float reach = Mathf.Clamp01(el / 0.3f);
            UpdateLine(e);
            if (Time.time >= e.NextSpool) { e.NextSpool = Time.time + 4f; Spool(s); }

            if (e.Target == local && el > 0.35f)
            {
                Vector3 to = a - e.Target.transform.position;
                if (to.magnitude > 1.8f)
                {
                    float ru = Mathf.Clamp01((el - 0.35f) / Mathf.Max(0.5f, Plugin.WebRampSeconds.Value));
                    ru = ru * ru * (3f - 2f * ru);
                    float mult = Mathf.Lerp(0.8f, Plugin.WebPeakMultiplier.Value, ru);
                    Vector3 f = to.normalized * 7f * Plugin.WebStrength.Value * mult;
                    f.y = Mathf.Max(f.y, 0f);
                    e.Target.externalForces += f;
                }
                if (Time.time >= e.NextFear) { e.NextFear = Time.time + 1f; try { e.Target.JumpToFearLevel(1f); } catch (Exception) { } }
            }
        }
    }

    // End of a round (everyone is revived in orbit): cocoons left hanging dead and never cut open belong to the old
    // moon. Forget them, or next round a cut on that player would "open" the stale one instead of freeing them.
    [HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.ReviveDeadPlayers))]
    internal static class DormantRoundEndPatch
    {
        private static void Postfix()
        {
            AbandonedCocoons.RoundOver(); // before the dormant list is cleared below
            // forget trapdoor spiders that no longer exist (their lists only ever grew).
            try { Trapdoor.PruneGone(); TrapdoorBurrow.PruneGone(); TrapdoorGrip.PruneGone(); TrapdoorMinimum.RoundOver(); }
            catch (Exception e) { Plugin.Log.LogWarning("Round-end trapdoor clean-up failed: " + e.Message); }
            try
            {
                if (Cocoon.Dormants.Count == 0) return;
                Plugin.Log.LogInfo("Round over: forgetting " + Cocoon.Dormants.Count + " cocoon(s) still hanging dead and unopened.");
                Cocoon.Dormants.Clear();
            }
            catch (Exception e) { Plugin.Log.LogWarning("Round-end cocoon clean-up failed: " + e.Message); }
        }
    }

    // Abandoned cocoons: a cocoon still hanging (dead or alive) when the ship takes off is remembered, per save file and moon. When
    // the crew lands on that moon again a cocoon lies waiting at one of the burrow spots; cutting it open lets spiders out. The host
    // keeps the record in its own small file (never the game save) and decides everything; every game builds the prop itself.
    internal static class AbandonedCocoons
    {
        internal const string SpawnName = "HungToDry.AbSpawn";
        internal const string RequestName = "HungToDry.AbCutReq";
        internal const string OpenName = "HungToDry.AbOpen";
        internal const string SmallName = "HungToDry.AbSmall";
        private const int MaxPerMoon = 2;
        private const float CutRange = 3.2f;

        private class Prop { public int Id; public GameObject Root; public Vector3 Pos; public float Yaw; public float Ceil; public Transform Body, Strand; public bool Fallen; public float Len; public bool Loot, Opening; public byte Tell; }
        private static readonly Dictionary<int, Prop> Props = new Dictionary<int, Prop>();
        private static int nextId = 1;
        private static float prog, lastReq = -10f;
        private static int tgt = -1;
        private static bool shown;
        private static int lastLevelKey = int.MinValue;

        // ---------------- the record (host only)
        private static string FilePath() { return System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "Militus.HungToDry.Abandoned.txt"); }

        private static string SaveName()
        {
            try { GameNetworkManager g = GameNetworkManager.Instance; return g != null && !string.IsNullOrEmpty(g.currentSaveFileName) ? g.currentSaveFileName : "save"; }
            catch (Exception) { return "save"; }
        }

        private static string MoonName()
        {
            StartOfRound sor = StartOfRound.Instance;
            return sor != null && sor.currentLevel != null ? sor.currentLevel.PlanetName : null;
        }

        private static Dictionary<string, int> Load()
        {
            Dictionary<string, int> d = new Dictionary<string, int>();
            try
            {
                if (!System.IO.File.Exists(FilePath())) return d;
                foreach (string line in System.IO.File.ReadAllLines(FilePath()))
                {
                    string[] p = line.Split(';');
                    int n;
                    if (p.Length == 3 && int.TryParse(p[2], out n) && n > 0) d[p[0] + ";" + p[1]] = n;
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Abandoned cocoons: could not read the record: " + e.Message); }
            return d;
        }

        private static void Save(Dictionary<string, int> d)
        {
            try
            {
                List<string> lines = new List<string>();
                foreach (KeyValuePair<string, int> kv in d) if (kv.Value > 0) lines.Add(kv.Key + ";" + kv.Value);
                System.IO.File.WriteAllLines(FilePath(), lines.ToArray());
            }
            catch (Exception e) { Plugin.Log.LogWarning("Abandoned cocoons: could not write the record: " + e.Message); }
        }

        private static bool IsHost()
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            return nm != null && nm.IsServer;
        }

        // The ship is back in orbit: remember what was left hanging, and tidy the props away.
        internal static void RoundOver()
        {
            try
            {
                if (IsHost() && Plugin.AbandonedCocoons.Value)
                {
                    string moon = MoonName();
                    int n = Cocoon.Dormants.Count;
                    foreach (CocoonState s in Cocoon.ActiveStates.Values) if (s.Hung) n++;
                    if (moon != null && n > 0)
                    {
                        Dictionary<string, int> d = Load();
                        string key = SaveName() + ";" + moon;
                        int have; d.TryGetValue(key, out have);
                        int now = Mathf.Min(MaxPerMoon, have + n);
                        d[key] = now;
                        Save(d);
                        Plugin.Log.LogInfo("Abandoned cocoons: " + n + " left behind on " + moon + " (now " + now + " waiting there).");
                    }
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Abandoned cocoons: round-end record failed: " + e.Message); }
            ClearProps();
            lastLevelKey = int.MinValue;
        }

        // A lost run (everyone dead / fired) starts the record over.
        internal static void ResetRecord()
        {
            try
            {
                if (!IsHost()) return;
                Dictionary<string, int> d = Load();
                string pre = SaveName() + ";";
                foreach (string k in new List<string>(d.Keys)) if (k.StartsWith(pre)) d.Remove(k);
                Save(d);
                Plugin.Log.LogInfo("Abandoned cocoons: the run was reset, the record is cleared.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Abandoned cocoons: reset failed: " + e.Message); }
        }

        // ---------------- placing (host, once the level is built)
        internal static void PlaceAll()
        {
            try
            {
                StartOfRound sor = StartOfRound.Instance;
                if (!IsHost() || !Plugin.AbandonedCocoons.Value || sor == null || sor.currentLevel == null || !sor.currentLevel.spawnEnemiesAndScrap) return;
                string moon = MoonName();
                if (moon == null) return;
                int levelKey = sor.randomMapSeed * 31 + sor.currentLevelID; // the level message reaches the host twice: place once
                if (levelKey == lastLevelKey) return;
                lastLevelKey = levelKey;
                Dictionary<string, int> d = Load();
                int have;
                if (!d.TryGetValue(SaveName() + ";" + moon, out have) || have <= 0) return;
                have = Mathf.Min(have, MaxPerMoon);
                ClearProps();
                for (int i = 0; i < have; i++)
                {
                    Vector3 spot; float ceil;
                    if (!PickIndoor(out spot, out ceil)) { Plugin.Log.LogInfo("Abandoned cocoons: no free spot inside for cocoon " + (i + 1) + " of " + have + "."); break; }
                    float yaw = UnityEngine.Random.Range(0f, 360f);
                    int id = nextId++;
                    // what is inside is decided now (host only); the tell shown on the cocoon is right 7 times in 10
                    bool loot = UnityEngine.Random.Range(0, 100) < Mathf.Clamp(Plugin.AbandonedCocoonLootChance.Value, 0, 100);
                    byte tell = (byte)(loot ? 1 : 0);
                    if (UnityEngine.Random.value < 0.3f) tell = (byte)(1 - tell);
                    Create(id, spot, yaw, ceil, tell);
                    Prop made;
                    if (Props.TryGetValue(id, out made)) made.Loot = loot;
                    SendSpawn(id, spot, yaw, ceil, tell, null);
                    Plugin.Log.LogInfo("Abandoned cocoons: cocoon " + id + " is hanging inside on " + moon + " at " + spot.ToString("F1") + " (ceiling " + ceil.ToString("0.0") + " m up).");
                }
            }
            catch (Exception e) { Plugin.Log.LogError("Abandoned cocoons: placing failed: " + e); }
        }

        // A spot inside the facility: a random AI node with a ceiling 2.4 to 12 m above it.
        private static bool PickIndoor(out Vector3 spot, out float ceil)
        {
            spot = Vector3.zero; ceil = 0f;
            GameObject[] nodes = GameObject.FindGameObjectsWithTag("AINode");
            if (nodes == null || nodes.Length == 0) return false;
            for (int k = 0; k < 60; k++)
            {
                GameObject n = nodes[UnityEngine.Random.Range(0, nodes.Length)];
                if (n == null) continue;
                UnityEngine.AI.NavMeshHit nh;
                if (!UnityEngine.AI.NavMesh.SamplePosition(n.transform.position, out nh, 2f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                RaycastHit hit;
                if (!Physics.Raycast(nh.position + Vector3.up * 0.5f, Vector3.up, out hit, 14f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                float h = hit.point.y - nh.position.y;
                if (h < 2.4f || h > 12f) continue;
                if (!Clear(nh.position)) continue;
                spot = nh.position; ceil = h;
                return true;
            }
            return false;
        }

        // Not on a spider's burrow spot and not on another cocoon.
        private static bool Clear(Vector3 spot)
        {
            foreach (Prop p in Props.Values) if (Vector3.Distance(p.Pos, spot) < 10f) return false;
            foreach (SandSpiderAI sp in UnityEngine.Object.FindObjectsOfType<SandSpiderAI>())
                if (sp != null && !sp.isEnemyDead && Vector3.Distance(sp.transform.position, spot) < 10f) return false;
            return true;
        }

        internal static void SendAllTo(ulong client)
        {
            try
            {
                if (!IsHost() || Props.Count == 0 || client == Unity.Netcode.NetworkManager.ServerClientId) return;
                foreach (Prop p in Props.Values) SendSpawn(p.Id, p.Pos, p.Yaw, p.Ceil, p.Tell, client);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Abandoned cocoons: could not tell a joiner: " + e.Message); }
        }

        // ---------------- messages
        private static void SendSpawn(int id, Vector3 pos, float yaw, float ceil, byte tell, ulong? only)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null) return;
            using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(48, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(id); w.WriteValueSafe(pos); w.WriteValueSafe(yaw); w.WriteValueSafe(ceil); w.WriteValueSafe(tell);
                if (only.HasValue) nm.CustomMessagingManager.SendNamedMessage(SpawnName, only.Value, w);
                else nm.CustomMessagingManager.SendNamedMessageToAll(SpawnName, w);
            }
        }

        internal static void OnSpawn(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                int id; Vector3 pos; float yaw, ceil; byte tell;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out pos); reader.ReadValueSafe(out yaw); reader.ReadValueSafe(out ceil); reader.ReadValueSafe(out tell);
                if (IsHost()) return;
                Create(id, pos, yaw, ceil, tell);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Abandoned cocoons: spawn message failed: " + e.Message); }
        }

        internal static void OnRequest(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try { int id; reader.ReadValueSafe(out id); if (IsHost()) Open(id); }
            catch (Exception e) { Plugin.Log.LogWarning("Abandoned cocoons: cut request failed: " + e.Message); }
        }

        internal static void SendSmall(ulong id, float scale)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                CocoonRunner.Run(ApplySmall(id, scale)); // this game too (the host gets no copy of its own message)
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(id); w.WriteValueSafe(scale);
                    nm.CustomMessagingManager.SendNamedMessageToAll(SmallName, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Abandoned cocoons: could not shrink a spider: " + e.Message); }
        }

        internal static void OnSmall(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try { ulong id; float scale; reader.ReadValueSafe(out id); reader.ReadValueSafe(out scale); if (!IsHost()) CocoonRunner.Run(ApplySmall(id, scale)); }
            catch (Exception e) { Plugin.Log.LogWarning("Abandoned cocoons: shrink message failed: " + e.Message); }
        }

        // The spider object may reach this game a moment after the message: keep looking for a few seconds.
        private static System.Collections.IEnumerator ApplySmall(ulong id, float scale)
        {
            Spiderling.Mark(id); // on every game, before the object may even have arrived
            for (int i = 0; i < 100; i++)
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                Unity.Netcode.NetworkObject no;
                if (nm != null && nm.SpawnManager != null && nm.SpawnManager.SpawnedObjects.TryGetValue(id, out no) && no != null)
                {
                    no.transform.localScale = Vector3.one * scale;
                    Plugin.Dbg("Abandoned cocoons: spider " + id + " shrunk to " + scale.ToString("0.00") + ".");
                    yield break;
                }
                yield return new WaitForSeconds(0.1f);
            }
        }

        internal static void OnOpen(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try { int id; reader.ReadValueSafe(out id); if (!IsHost()) Remove(id); }
            catch (Exception e) { Plugin.Log.LogWarning("Abandoned cocoons: open message failed: " + e.Message); }
        }

        // ---------------- opening (host)
        internal const string WarnName = "HungToDry.AbWarn";
        private const float WarnSeconds = 1.3f;

        // The cut has gone through. If spiders are inside, the cocoon first wriggles and rattles for a moment (a chance to step back); scrap just falls out.
        private static void Open(int id)
        {
            Prop p;
            if (!Props.TryGetValue(id, out p) || p.Opening) return;
            p.Opening = true;
            if (p.Loot) { CocoonRunner.Run(Resolve(id, 0f)); return; } // scrap: no warning, it simply opens
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(8, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(id);
                nm.CustomMessagingManager.SendNamedMessageToAll(WarnName, w);
            }
            Plugin.Log.LogInfo("Abandoned cocoons: cocoon " + id + " is wriggling: spiders are coming.");
            Warn(id);
            CocoonRunner.Run(Resolve(id, WarnSeconds));
        }

        internal static void OnWarn(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try { int id; reader.ReadValueSafe(out id); if (!IsHost()) Warn(id); }
            catch (Exception e) { Plugin.Log.LogWarning("Abandoned cocoons: warning message failed: " + e.Message); }
        }

        private static void Warn(int id)
        {
            Prop p;
            if (Props.TryGetValue(id, out p)) CocoonRunner.Run(Shake(p));
        }

        // A slow wiggle, not a buzz: the whole cocoon sways and twists a few degrees as if something inside is pushing, easing in and out.
        private static System.Collections.IEnumerator Shake(Prop p)
        {
            Quaternion home = p.Body != null ? p.Body.localRotation : Quaternion.identity;
            Vector3 at = p.Pos + Vector3.up * 1f;
            Sfx(rattleClip, at, 1f, 0.6f);
            float t = 0f; bool second = false;
            while (t < WarnSeconds)
            {
                t += Time.deltaTime;
                if (p.Body == null) yield break;
                if (!second && t > 0.65f) { second = true; Sfx(rattleClip, at, 1f, 0.5f); }
                float env = Mathf.Sin(Mathf.Clamp01(t / WarnSeconds) * Mathf.PI);           // 0 -> 1 -> 0
                float sway = Mathf.Sin(t * 8f) * 7f * env;                                    // about 1.3 sways a second
                float twist = Mathf.Sin(t * 5.5f + 1.2f) * 5f * env;
                p.Body.localRotation = home * Quaternion.Euler(sway, twist, sway * 0.6f);
                yield return null;
            }
            if (p.Body != null) p.Body.localRotation = home;
        }

        // Host: the warning is over, the cocoon gives way: spiders or scrap.
        private static System.Collections.IEnumerator Resolve(int id, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);
            Prop p;
            if (!Props.TryGetValue(id, out p)) yield break;
            Vector3 pos = p.Pos; float yaw = p.Yaw; bool loot = p.Loot;
            Remove(id);
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(8, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(id);
                nm.CustomMessagingManager.SendNamedMessageToAll(OpenName, w);
            }
            string moon = MoonName();
            if (moon != null)
            {
                Dictionary<string, int> d = Load();
                string key = SaveName() + ";" + moon;
                int have; d.TryGetValue(key, out have);
                d[key] = Mathf.Max(0, have - 1);
                Save(d);
            }
            if (loot) { SpawnLoot(pos, id); yield break; }

            EnemyType et = null;
            foreach (EnemyType t in Resources.FindObjectsOfTypeAll<EnemyType>())
                if (t != null && t.enemyPrefab != null && t.enemyPrefab.GetComponentInChildren<SandSpiderAI>() != null) { et = t; break; }
            if (et == null) { Plugin.Log.LogWarning("Abandoned cocoons: no bunker spider type found; the cocoon is empty."); yield break; }
            PlayerControllerB victim = null; float best = 1e9f; int alive = 0;
            foreach (PlayerControllerB pl in StartOfRound.Instance.allPlayerScripts)
            {
                if (pl == null || !pl.isPlayerControlled || pl.isPlayerDead) continue;
                alive++;
                float dd = Vector3.Distance(pl.transform.position, pos);
                if (dd < best) { best = dd; victim = pl; }
            }
            int lo = Mathf.Clamp(Plugin.AbandonedCocoonSpiders.Value, 1, 10);
            int hi = Mathf.Clamp(Plugin.AbandonedCocoonSpidersMax.Value, lo, 10);
            if (Plugin.AbandonedCocoonScaleToCrew.Value) hi = Mathf.Min(hi, 2 + 2 * Mathf.Max(1, alive)); // a small crew meets a smaller swarm
            lo = Mathf.Min(lo, hi);
            int n = UnityEngine.Random.Range(lo, hi + 1);
            Plugin.Log.LogInfo("Abandoned cocoons: cocoon " + id + " was cut open; " + n + " spider(s) burst out at " + pos.ToString("F1") + " (range " + lo + "-" + hi + ", " + alive + " alive).");
            for (int i = 0; i < n; i++)
            {
                try
                {
                    Vector3 at = pos + new Vector3(UnityEngine.Random.Range(-0.8f, 0.8f), 0f, UnityEngine.Random.Range(-0.8f, 0.8f));
                    UnityEngine.AI.NavMeshHit nh;
                    if (UnityEngine.AI.NavMesh.SamplePosition(at, out nh, 3f, UnityEngine.AI.NavMesh.AllAreas)) at = nh.position;
                    Unity.Netcode.NetworkObjectReference r = RoundManager.Instance.SpawnEnemyGameObject(at, yaw, -1, et);
                    Unity.Netcode.NetworkObject no;
                    if (r.TryGet(out no))
                    {
                        SendSmall(no.NetworkObjectId, Mathf.Clamp(Plugin.AbandonedCocoonSpiderScale.Value, 0.15f, 1f));
                        SandSpiderAI sp = no.GetComponentInChildren<SandSpiderAI>();
                        if (sp != null && victim != null) { try { sp.SetMovingTowardsTargetPlayer(victim); sp.SwitchToBehaviourState(1); } catch (Exception) { } }
                    }
                }
                catch (Exception e) { Plugin.Log.LogWarning("Abandoned cocoons: a spider did not spawn: " + e.Message); }
                yield return new WaitForSeconds(0.2f); // they pour out one after another, not all in one frame
            }
        }

        // Host: the cocoon held a good piece of scrap: the game's own scrap spawning, near the top of the item's value range.
        private static void SpawnLoot(Vector3 pos, int id)
        {
            try
            {
                RoundManager rm = RoundManager.Instance;
                List<SpawnableItemWithRarity> list = rm != null && rm.currentLevel != null ? rm.currentLevel.spawnableScrap : null;
                if (list == null || list.Count == 0) { Plugin.Log.LogWarning("Abandoned cocoons: this moon has no scrap list; the cocoon is empty."); return; }
                // Like a present box (big pieces included), but a gamble should pay: only the more valuable half of this moon's scrap, picked
                // by the list's own rarity, with the present's value bonus (+25 to +35 on the item's range) and a quarter more on top.
                List<SpawnableItemWithRarity> valid = new List<SpawnableItemWithRarity>();
                foreach (SpawnableItemWithRarity r in list) if (r != null && r.spawnableItem != null && r.spawnableItem.spawnPrefab != null) valid.Add(r);
                if (valid.Count == 0) return;
                valid.Sort((x, y) => (y.spawnableItem.minValue + y.spawnableItem.maxValue).CompareTo(x.spawnableItem.minValue + x.spawnableItem.maxValue));
                int keep = Mathf.Max(1, valid.Count / 2);
                int total = 0;
                for (int i = 0; i < keep; i++) total += Mathf.Max(1, valid[i].rarity);
                int roll = UnityEngine.Random.Range(0, total);
                Item item = null;
                for (int i = 0; i < keep; i++)
                {
                    roll -= Mathf.Max(1, valid[i].rarity);
                    if (roll < 0) { item = valid[i].spawnableItem; break; }
                }
                if (item == null) return;
                int value = Mathf.RoundToInt(UnityEngine.Random.Range(item.minValue + 25, item.maxValue + 35) * rm.scrapValueMultiplier * 1.25f);
                GameObject go = UnityEngine.Object.Instantiate(item.spawnPrefab, pos + Vector3.up * 0.6f, Quaternion.identity, rm.spawnedScrapContainer);
                GrabbableObject g = go.GetComponent<GrabbableObject>();
                g.transform.rotation = Quaternion.Euler(g.itemProperties.restingRotation);
                g.fallTime = 0f;
                Unity.Netcode.NetworkObject no = go.GetComponent<Unity.Netcode.NetworkObject>();
                no.Spawn();
                g.SetScrapValue(value);
                rm.totalScrapValueInLevel += value;
                rm.SyncScrapValuesClientRpc(new Unity.Netcode.NetworkObjectReference[] { no }, new int[] { value });
                Plugin.Log.LogInfo("Abandoned cocoons: cocoon " + id + " was cut open; it held " + item.itemName + " worth " + value + " at " + pos.ToString("F1") + ".");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Abandoned cocoons: could not spawn the loot: " + e.Message); }
        }

        // ---------------- the prop (built on every game): the game's own cocoon mesh and silk material, hung from the ceiling on a strand
        private static Mesh cocoonMesh; private static Material cocoonMat, strandMat, fallbackMat;
        private static bool cocoonLooked;
        private static AudioClip rustleClip, rattleClip;

        // A one-off 3D sound where the cocoon is.
        private static void Sfx(AudioClip c, Vector3 at, float vol, float pitch)
        {
            try
            {
                if (c == null) return;
                GameObject g = new GameObject("HungToDry.CocoonSfx");
                g.transform.position = at;
                AudioSource a = g.AddComponent<AudioSource>();
                a.clip = c; a.volume = vol; a.pitch = pitch; a.spatialBlend = 1f; a.minDistance = 4f; a.maxDistance = 40f; a.rolloffMode = AudioRolloffMode.Linear;
                a.Play();
                UnityEngine.Object.Destroy(g, c.length / Mathf.Max(0.3f, pitch) + 0.5f);
            }
            catch (Exception) { }
        }

        // The floor's own landing thump (the sound a player makes landing from a jump).
        private static AudioClip ThudClip()
        {
            try
            {
                StartOfRound sor = StartOfRound.Instance;
                if (sor == null || sor.footstepSurfaces == null) return null;
                foreach (string tag in new string[] { "Concrete", "Dirt", "Grass", "Gravel" })
                    foreach (FootstepSurface fs in sor.footstepSurfaces)
                        if (fs != null && fs.surfaceTag == tag && fs.jumpLandSFX != null && fs.jumpLandSFX.Length > 0 && fs.jumpLandSFX[0] != null) return fs.jumpLandSFX[0];
                foreach (FootstepSurface fs in sor.footstepSurfaces)
                    if (fs != null && fs.jumpLandSFX != null && fs.jumpLandSFX.Length > 0 && fs.jumpLandSFX[0] != null) return fs.jumpLandSFX[0];
            }
            catch (Exception) { }
            return null;
        }

        // The bunker spider prefab carries the mesh and material it turns a victim into a cocoon with.
        private static void FindCocoonLook()
        {
            if (cocoonLooked) return;
            cocoonLooked = true;
            foreach (EnemyType t in Resources.FindObjectsOfTypeAll<EnemyType>())
            {
                if (t == null || t.enemyPrefab == null) continue;
                SandSpiderAI sp = t.enemyPrefab.GetComponentInChildren<SandSpiderAI>();
                if (sp == null) continue;
                cocoonMesh = sp.playerBodyWebMesh; cocoonMat = sp.playerBodyWebMat; rustleClip = sp.breakWebSFX; rattleClip = sp.hitWebSFX;
                break;
            }
            Plugin.Log.LogInfo("Abandoned cocoons: cocoon look " + (cocoonMesh != null ? "found, mesh '" + cocoonMesh.name + "' bounds " + cocoonMesh.bounds.size.ToString("F2") + " centre " + cocoonMesh.bounds.center.ToString("F2") : "NOT found (plain fallback)") + ".");
        }

        private static Material Plain(Color c)
        {
            Shader sh = Shader.Find("HDRP/Lit"); if (sh == null) sh = Shader.Find("Standard");
            Material m = new Material(sh);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            return m;
        }

        private static void Create(int id, Vector3 pos, float yaw, float ceil, byte tell)
        {
            if (Props.ContainsKey(id)) return;
            FindCocoonLook();
            if (strandMat == null) { strandMat = Plain(new Color(0.9f, 0.9f, 0.87f, 1f)); fallbackMat = Plain(new Color(0.9f, 0.89f, 0.85f, 1f)); }
            GameObject root = new GameObject("HungToDry.AbandonedCocoon");
            root.transform.position = pos; root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = root.transform;
            float len = 1.8f; // how tall the cocoon is, once stood upright
            GameObject body = new GameObject("Cocoon");
            body.transform.SetParent(t, false);
            if (cocoonMesh != null)
            {
                // stand the mesh's longest side upright and put its middle where the cocoon hangs
                Bounds b = cocoonMesh.bounds; Vector3 sz = b.size;
                Quaternion up = Quaternion.identity;
                if (sz.z >= sz.x && sz.z >= sz.y) up = Quaternion.Euler(-90f, 0f, 0f);       // long side along z -> y
                else if (sz.x >= sz.y && sz.x >= sz.z) up = Quaternion.Euler(0f, 0f, 90f);   // long side along x -> y
                float longest = Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z));
                float k = 1.9f / longest; // the mesh is in the rig's own units: scale it to a person-sized cocoon
                len = 1.9f;
                GameObject m = new GameObject("Mesh");
                m.transform.SetParent(body.transform, false);
                m.transform.localRotation = up;
                m.transform.localScale = Vector3.one * k;
                m.transform.localPosition = -(up * (b.center * k));
                m.AddComponent<MeshFilter>().sharedMesh = cocoonMesh;
                MeshRenderer mr = m.AddComponent<MeshRenderer>();
                mr.sharedMaterial = cocoonMat != null ? cocoonMat : fallbackMat;
            }
            else
            {
                GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Collider c = s.GetComponent<Collider>(); if (c != null) UnityEngine.Object.Destroy(c);
                s.transform.SetParent(body.transform, false); s.transform.localScale = new Vector3(0.5f, len, 0.45f);
                s.GetComponent<Renderer>().sharedMaterial = fallbackMat;
            }
            // the bottom hangs about half a metre above the floor; a thin strand runs from the top up to the ceiling
            float bottom = 0.5f;
            float centreY = bottom + len * 0.5f;
            body.transform.localPosition = new Vector3(0f, centreY, 0f);
            float topY = bottom + len;
            float strandLen = Mathf.Max(0.05f, ceil - topY);
            // two thin silk threads twisted round each other, like the real cocoon's, and a small knot of silk at the ceiling
            Vector3 lo = new Vector3(0f, topY, 0f), hi = new Vector3(0f, topY + strandLen, 0f);
            Transform strandRoot = new GameObject("Strand").transform; // pivots at the ceiling, so it can snap and shrink up to there
            strandRoot.SetParent(t, false); strandRoot.localPosition = hi;
            int segs = Mathf.Max(2, Mathf.CeilToInt(strandLen / 0.2f));
            for (int th = 0; th < 2; th++)
            {
                Vector3 prev = Vector3.zero;
                for (int i = 0; i <= segs; i++)
                {
                    float f = (float)i / segs, ang = f * strandLen * 9f + th * Mathf.PI;
                    float rad = i == 0 || i == segs ? 0f : 0.018f;
                    Vector3 pt = Vector3.Lerp(lo, hi, f) + new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                    if (i > 0)
                    {
                        Vector3 d = pt - prev; float l = d.magnitude;
                        GameObject sg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        Collider sc = sg.GetComponent<Collider>(); if (sc != null) UnityEngine.Object.Destroy(sc);
                        sg.transform.SetParent(strandRoot, false);
                        sg.transform.localPosition = (pt + prev) * 0.5f - hi;
                        sg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d / l);
                        sg.transform.localScale = new Vector3(0.011f, l * 0.5f, 0.011f);
                        sg.GetComponent<Renderer>().sharedMaterial = strandMat;
                    }
                    prev = pt;
                }
            }
            GameObject knot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Collider kc = knot.GetComponent<Collider>(); if (kc != null) UnityEngine.Object.Destroy(kc);
            knot.transform.SetParent(strandRoot, false); knot.transform.localPosition = Vector3.down * 0.02f; knot.transform.localScale = new Vector3(0.12f, 0.07f, 0.12f);
            knot.GetComponent<Renderer>().sharedMaterial = fallbackMat;
            // a scan node, so the cocoon can be scanned: the tell says what is probably inside (right 7 times in 10)
            try
            {
                int scanLayer = LayerMask.NameToLayer("ScanNode");
                if (scanLayer >= 0)
                {
                    GameObject sn = new GameObject("CocoonScanNode");
                    sn.layer = scanLayer;
                    sn.transform.SetParent(body.transform, false);
                    BoxCollider bc = sn.AddComponent<BoxCollider>();
                    bc.size = new Vector3(0.7f, 2f, 0.7f); bc.isTrigger = true;
                    ScanNodeProperties pr = sn.AddComponent<ScanNodeProperties>();
                    pr.headerText = "Cocoon";
                    pr.subText = tell == 1 ? "Something heavy inside." : "Something is moving inside.";
                    pr.minRange = 1; pr.maxRange = 14; pr.requiresLineOfSight = false; pr.nodeType = tell == 1 ? 0 : 1; // blue (neutral) for heavy, red (danger) for moving; not orange, that is the scrap colour and adds to the scrap total pr.creatureScanID = -1; pr.scrapValue = 0;
                }
            }
            catch (Exception) { }
            Props[id] = new Prop { Id = id, Root = root, Pos = pos, Yaw = yaw, Ceil = ceil, Body = body.transform, Strand = strandRoot, Len = len, Tell = tell };
        }

        private static void Remove(int id)
        {
            Prop p;
            if (!Props.TryGetValue(id, out p)) return;
            if (p.Root != null) UnityEngine.Object.Destroy(p.Root);
            Props.Remove(id);
        }

        private static void ClearProps()
        {
            foreach (Prop p in Props.Values) if (p.Root != null) UnityEngine.Object.Destroy(p.Root);
            Props.Clear(); prog = 0f; tgt = -1;
        }

        // The strand holding a cocoon gives way once somebody comes near: it snaps and the cocoon drops to the floor.
        private static void CheckDrop()
        {
            StartOfRound sor = StartOfRound.Instance;
            if (sor == null || sor.allPlayerScripts == null) return;
            foreach (Prop p in Props.Values)
            {
                if (p.Fallen) continue;
                foreach (PlayerControllerB pl in sor.allPlayerScripts)
                {
                    if (pl == null || !pl.isPlayerControlled || pl.isPlayerDead) continue;
                    if (Vector3.Distance(pl.transform.position, p.Pos) > 12f) continue;
                    p.Fallen = true;
                    CocoonRunner.Run(Drop(p));
                    break;
                }
            }
        }

        private static System.Collections.IEnumerator Drop(Prop p)
        {
            Plugin.Dbg("Abandoned cocoons: the strand holding cocoon " + p.Id + " snaps.");
            if (p.Strand != null) p.Strand.localScale = new Vector3(1f, 0.22f, 1f); // a short stub is left hanging from the ceiling
            Sfx(rustleClip, p.Pos + Vector3.up * Mathf.Max(1f, p.Ceil - 0.4f), 1f, 0.9f);
            Vector3 from = p.Body != null ? p.Body.localPosition : Vector3.zero;
            float lieY = 0.3f, t = 0f;
            while (t < 0.6f)
            {
                t += Time.deltaTime;
                if (p.Body == null) yield break;
                float f = Mathf.Clamp01(t / 0.6f);
                p.Body.localPosition = Vector3.Lerp(from, new Vector3(0f, Mathf.Max(lieY, p.Len * 0.5f), 0f), f * f);
                yield return null;
            }
            Sfx(ThudClip(), p.Pos + Vector3.up * 0.3f, 1f, 0.7f);
            // it lands on its feet and topples over onto its side
            t = 0f;
            Vector3 up = p.Body != null ? p.Body.localPosition : Vector3.zero;
            while (t < 0.45f)
            {
                t += Time.deltaTime;
                if (p.Body == null) yield break;
                float f = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.45f));
                p.Body.localRotation = Quaternion.Euler(0f, 0f, 90f * f);
                p.Body.localPosition = Vector3.Lerp(up, new Vector3(p.Len * 0.5f * f * 0.5f, lieY, 0f), f);
                yield return null;
            }
        }

        // ---------------- cutting (every game; the host decides)
        // Returns true while it is showing its prompt, so the normal rescue code leaves the tip alone.
        internal static bool Tick(PlayerControllerB me, bool canAct)
        {
            if (Props.Count > 0) CheckDrop();
            Prop near = null;
            if (canAct && Props.Count > 0)
            {
                float best = CutRange;
                foreach (Prop p in Props.Values)
                {
                    float d = Vector3.Distance(me.transform.position, p.Pos + Vector3.up * (p.Fallen ? 0.3f : 1.3f));
                    if (d < best) { best = d; near = p; }
                }
            }
            if (near == null)
            {
                if (shown) { me.cursorTip.text = ""; shown = false; }
                prog = 0f; tgt = -1;
                return false;
            }
            if (near.Id != tgt) { tgt = near.Id; prog = 0f; }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            bool held = kb != null && kb[Plugin.CutDownKey.Value].isPressed;
            prog = held ? prog + Time.deltaTime : 0f;
            float need = Mathf.Max(0.5f, Plugin.CutDownSeconds.Value);
            bool knife = Plugin.KnifeCutMultiplier.Value < 0.99f && me.isHoldingObject && me.currentlyHeldObjectServer is KnifeItem;
            if (knife) need = Mathf.Max(0.5f, need * Plugin.KnifeCutMultiplier.Value);
            int pct = Mathf.Min(100, Mathf.RoundToInt(prog / need * 100f));
            me.cursorTip.text = held ? "Cutting the cocoon open... " + pct + "%" + (knife ? " (knife)" : "") : "[Hold " + Plugin.CutDownKey.Value + "] Cut the cocoon open";
            shown = true;
            if (prog >= need && Time.time - lastReq > 2f)
            {
                prog = 0f; lastReq = Time.time;
                int id = near.Id;
                if (IsHost()) Open(id);
                else
                {
                    Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                    using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(8, Unity.Collections.Allocator.Temp))
                    {
                        w.WriteValueSafe(id);
                        nm.CustomMessagingManager.SendNamedMessage(RequestName, Unity.Netcode.NetworkManager.ServerClientId, w);
                    }
                }
            }
            return true;
        }
    }

    // The small spiders from an abandoned cocoon are too small to wrap or hang anyone: the mod leaves them out of every one of its spider
    // behaviours (trapdoor, ceiling, trees, stalking) and out of the venom/wrap chain; they just bite for a little damage.
    internal static class Spiderling
    {
        private static readonly HashSet<ulong> Ids = new HashSet<ulong>();
        internal static void Mark(ulong id) { Ids.Add(id); }
        internal static bool Is(SandSpiderAI s)
        {
            try { return s != null && Ids.Count > 0 && s.NetworkObject != null && Ids.Contains(s.NetworkObjectId); }
            catch (Exception) { return false; }
        }

        internal static void Bite(SandSpiderAI s, Collider other, ref float sinceHit, bool spooling)
        {
            PlayerControllerB p = s.MeetsStandardPlayerCollisionConditions(other, spooling);
            if (p == null || Cocoon.IsCocooned(p) || sinceHit < 2f) return;
            sinceHit = 0f;
            int dmg = Plugin.AbandonedCocoonSpiderBite.Value;
            if (dmg > 0) p.DamagePlayer(dmg, true, true, CauseOfDeath.Mauling, 0);
            s.HitPlayerServerRpc((int)p.playerClientId); // the bite animation and sound, on every game
        }
    }

    [HarmonyPatch(typeof(SandSpiderAI), "GrabBody")]
    internal static class SpiderlingNoGrabPatch
    {
        private static bool Prefix(SandSpiderAI __instance) { return !Spiderling.Is(__instance); }
    }

    // Trapdoor spiders only: scales the spider's root object to TrapdoorSpiderSize percent, once, on every game.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Update))]
    internal static class TrapdoorSizePatch
    {
        private static readonly HashSet<int> Done = new HashSet<int>();
        private static void Postfix(SandSpiderAI __instance)
        {
            try
            {
                int pct = Plugin.TrapdoorSpiderSize.Value;
                if (pct == 100 || __instance == null || __instance.isEnemyDead) return;
                int id = __instance.GetInstanceID();
                if (Done.Contains(id) || Spiderling.Is(__instance) || !Trapdoor.Applies(__instance)) return;
                Done.Add(id);
                __instance.transform.localScale = Vector3.one * Mathf.Clamp(pct, 40, 150) / 100f;
                Plugin.Log.LogInfo("Trapdoor spider: size set to " + pct + " %.");
            }
            catch (Exception) { }
        }
    }

    // JUMPING SPIDERS (new, off by default: JumpingSpiders = 0). A small bunker spider that waits hidden behind cover outside, freezes while any
    // player is looking at it, creeps closer when nobody is, then rears up and makes one long leap at a player. A landed leap bites
    // (JumpingSpiderBite damage, no venom, no wrap) and it runs back to cover for a while. The idea comes from the Puma's behaviour
    // (stalk from cover, freeze when seen, pounce) but none of its code is used. The host runs the brain; the leap is a transform arc
    // that every game sees through the spider's normal position sync; the bite damage is sent to the victim's own game.
    internal static class Jumper
    {
        internal const string Name = "HungToDry.Jumper";
        internal const string BiteName = "HungToDry.JumperBite";
        private static readonly HashSet<ulong> Ids = new HashSet<ulong>();          // every game: which spiders are jumpers
        private enum M { Hide, Curious, Stalk, Tell, Leap, Retreat }   // Hide = calm
        private class J
        {
            public M Mode = M.Hide; public float Since; public float Unseen; public float Cool;
            public Vector3 From, To, Dest; public float Dur; public bool Hit; public float NextPath; public bool Slow; public int Sent; public float CurLen;
            public bool OnTree, ToTree; public Vector3 ClingPos, ClingN, TreeC, ToN, ToC; public float HopAt;
            public int PS; public EnemyAI Prey; public bool PreyKilled; public float PreyCool; public float RePick, PSStart;
            public Vector3 ToTC; public float ToTR; public float Hunger;   // the visible trunk (centre, radius) of the tree it is hopping to
            public int TId = -1, PId = -1; public Vector3 TLast, TVel, PLast, PVel;   // what the targets are doing, to aim ahead of them
        }
        private static readonly Dictionary<ulong, J> Brains = new Dictionary<ulong, J>(); // host only

        private const float HungerPrey = 25f, HungerPlayers = 60f, EatHunger = 45f;
        private const float TreeLeapRange = 10f, CuriousRange = 32f, SpookRange = 3.5f, TriggerRange = 42f, LeapRange = 7f, PanicRange = 4.5f, TellSeconds = 0.8f, CooldownSeconds = 30f, SameVictimGap = 10f;
        private static float lastBiteAt = -100f;  // host: when any jumping spider last bit anybody (the others hold back for SameVictimGap)
        private static bool frozenLogged;
        private static float dbgAt;

        internal static bool Is(SandSpiderAI s)
        {
            try { return s != null && Ids.Count > 0 && s.NetworkObject != null && Ids.Contains(s.NetworkObjectId); }
            catch (Exception) { return false; }
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try { ulong id; reader.ReadValueSafe(out id); Ids.Add(id); }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping spider message failed: " + e.Message); }
        }

        internal static void OnBite(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                int dmg; reader.ReadValueSafe(out dmg);
                PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (me != null && !me.isPlayerDead && dmg > 0) me.DamagePlayer(dmg, true, true, CauseOfDeath.Mauling, 0);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping spider bite message failed: " + e.Message); }
        }

        internal static void RoundOver() { Ids.Clear(); Brains.Clear(); Modes.Clear(); Tinted.Clear(); ClingInfo.Clear(); VCache.Clear(); lastLevelKey = int.MinValue; }

        // ---------- look (every game) ----------
        // Reference: real jumping spiders (Phidippus): dark and fuzzy, a compact body, short stocky legs, the front legs lifted when
        // they are about to jump, all legs stretched out in the air. The vanilla rig is posed to match.
        internal const string ClingName = "HungToDry.JumperCling";
        private static readonly Dictionary<ulong, Vector4> ClingInfo = new Dictionary<ulong, Vector4>();   // every game: the trunk each clinging jumper is on (centre xyz, radius)

        internal static void OnCling(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try { ulong id; float x, y, z, r; reader.ReadValueSafe(out id); reader.ReadValueSafe(out x); reader.ReadValueSafe(out y); reader.ReadValueSafe(out z); reader.ReadValueSafe(out r); ClingInfo[id] = new Vector4(x, y, z, r); }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping spider cling message failed: " + e.Message); }
        }

        private static void SendCling(ulong id, Vector3 c, float r)
        {
            ClingInfo[id] = new Vector4(c.x, c.y, c.z, r);
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(id); w.WriteValueSafe(c.x); w.WriteValueSafe(c.y); w.WriteValueSafe(c.z); w.WriteValueSafe(r);
                    nm.CustomMessagingManager.SendNamedMessageToAll(ClingName, w);
                }
            }
            catch (Exception) { }
        }

        internal const string ModeName = "HungToDry.JumperMode";
        private static readonly Dictionary<ulong, int> Modes = new Dictionary<ulong, int>();      // 0 = normal, 1 = rearing up, 2 = in the air
        private static readonly Dictionary<ulong, float> ModeSince = new Dictionary<ulong, float>();
        private static readonly HashSet<int> Tinted = new HashSet<int>();

        internal static void OnMode(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try { ulong id; int m; reader.ReadValueSafe(out id); reader.ReadValueSafe(out m); SetMode(id, m); }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping spider mode message failed: " + e.Message); }
        }

        private static void SetMode(ulong id, int m)
        {
            int old; if (Modes.TryGetValue(id, out old) && old == m) return;
            Modes[id] = m; ModeSince[id] = Time.time;
        }

        private static void Announce(ulong id, int m)
        {
            SetMode(id, m);
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(id); w.WriteValueSafe(m);
                    nm.CustomMessagingManager.SendNamedMessageToAll(ModeName, w);
                }
            }
            catch (Exception) { }
        }

        private static void Tint(SandSpiderAI s)
        {
            int key = s.GetInstanceID();
            if (Tinted.Contains(key)) return;
            Tinted.Add(key);
            try
            {
                foreach (Renderer r in s.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer)) continue;
                    foreach (Material m in r.materials) // instances: the shared spider material stays untouched
                    {
                        if (m == null) continue;
                        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * new Color(0.42f, 0.4f, 0.45f, 1f));
                        else if (m.HasProperty("_Color")) m.SetColor("_Color", m.GetColor("_Color") * new Color(0.42f, 0.4f, 0.45f, 1f));
                    }
                }
            }
            catch (Exception) { }
        }

        // A jumping spider stands taller and tighter than the bunker spider it is built on: the body is lifted a little and the legs'
        // resting points are pulled in towards the body (they are children of the mesh container, so this is a one-off change of their
        // local position; the game's own leg stepping then keeps the feet at the new, closer spots).
        private const float BodyLift = 0.4f, LegPull = 0.7f;
        private static readonly Dictionary<int, Vector3> BaseBody = new Dictionary<int, Vector3>();
        private static readonly HashSet<int> LegsPulled = new HashSet<int>();

        // Clinging to a trunk: each foot is planted on the trunk's surface. The trunk's axis is estimated from where the body touches it
        // (the surface point, less a typical radius); each foot's ray runs towards that axis, so the outer feet wrap round the sides.
        private static void PlantLegs(SandSpiderAI s)
        {
            Transform mc = s.meshContainer;
            if (mc == null || s.legDefaultPositions == null || s.legTargets == null) return;
            Vector3 up = mc.up;
            if (Vector3.Dot(up, Vector3.up) > 0.6f) return;     // standing on the ground, not clinging
            Vector4 ci;
            if (ClingInfo.TryGetValue(s.NetworkObjectId, out ci))
            {
                // the trunk is a cylinder (centre, radius): each foot goes to the point of it that lies in its own direction from the axis
                Vector3 C = new Vector3(ci.x, ci.y, ci.z); float R = ci.w;
                for (int i = 0; i < s.legTargets.Length && i < s.legDefaultPositions.Length; i++)
                {
                    Transform d = s.legDefaultPositions[i]; Transform t = s.legTargets[i];
                    if (d == null || t == null) continue;
                    Vector3 f = d.position;
                    Vector3 off = f - C; off.y = 0f;
                    float mag = off.magnitude;
                    Vector3 dir = mag > 0.01f ? off / mag : new Vector3(up.x, 0f, up.z).normalized;
                    Vector3 pl = new Vector3(C.x + dir.x * (R + 0.03f), f.y, C.z + dir.z * (R + 0.03f));
                    t.position = pl;
                    if (s.legPositions != null && i < s.legPositions.Length) s.legPositions[i] = pl;
                }
                return;
            }
            RaycastHit body;
            if (!Physics.Raycast(mc.position + up * 1.5f, -up, out body, 4f, TreeMask, QueryTriggerInteraction.Ignore)) return;
            Vector3 axis = body.point - body.normal * 0.85f;
            for (int i = 0; i < s.legTargets.Length && i < s.legDefaultPositions.Length; i++)
            {
                Transform d = s.legDefaultPositions[i]; Transform t = s.legTargets[i];
                if (d == null || t == null) continue;
                Vector3 o = d.position + up * 2f;
                Vector3 dir = (axis - o).normalized;
                Vector3 planted;
                RaycastHit hit;
                if (Physics.Raycast(o, dir, out hit, 6f, TreeMask, QueryTriggerInteraction.Ignore)) planted = hit.point + hit.normal * 0.04f;
                else planted = d.position + (body.point - d.position) * 0.5f;
                t.position = planted;
                if (s.legPositions != null && i < s.legPositions.Length) s.legPositions[i] = planted;
            }
        }

        private static void Shape(SandSpiderAI s)
        {
            if (s.meshContainer == null) return;
            int key = s.GetInstanceID();
            Transform ac = s.meshContainer.Find("AnimContainer");
            if (ac != null)
            {
                Vector3 b;
                if (!BaseBody.TryGetValue(key, out b)) { b = ac.localPosition; BaseBody[key] = b; }
                int mm; float lift = (Modes.TryGetValue(s.NetworkObjectId, out mm) && mm == 4) ? 0.1f : BodyLift;   // crouched while eating
                ac.localPosition = b + Vector3.up * lift;
            }
            if (!LegsPulled.Contains(key) && s.legDefaultPositions != null && s.legDefaultPositions.Length > 0)
            {
                LegsPulled.Add(key);
                for (int i = 0; i < s.legDefaultPositions.Length; i++)
                {
                    Transform d = s.legDefaultPositions[i];
                    if (d == null) continue;
                    Vector3 lp = d.localPosition;
                    d.localPosition = new Vector3(lp.x * LegPull, lp.y, lp.z * LegPull);
                    if (s.legPositions != null && i < s.legPositions.Length) s.legPositions[i] = d.position;
                }
            }
        }

        // Called from the spider's LateUpdate on every game (after the rig's own pose is set, before the leg solver runs).
        internal static void Pose(SandSpiderAI s)
        {
            if (s == null || s.isEnemyDead || s.NetworkObject == null || s.legTargets == null) return;
            ulong id = s.NetworkObjectId;
            if (!Ids.Contains(id)) return;
            Tint(s);
            Shape(s);
            PlantLegs(s);
            int m; if (!Modes.TryGetValue(id, out m) || m == 0) return;
            float since = Time.time - ModeSince[id];
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(since / (m == 1 || m == 4 ? 0.3f : (m == 3 ? 0.5f : 0.1f))));
            float k = Mathf.Clamp(s.transform.localScale.x, 0.2f, 2f);
            Transform mc = s.meshContainer != null ? s.meshContainer : s.transform;
            Vector3 fwd = mc.forward; fwd.y = 0f;
            fwd = fwd.sqrMagnitude < 0.01f ? s.transform.forward : fwd.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 body = new Vector3(mc.position.x, s.transform.position.y, mc.position.z);
            if (m == 2) body = mc.position - Vector3.up * 0.3f * k; // in the air the legs hang from the body, not the ground
            for (int i = 0; i < s.legTargets.Length; i++)
            {
                Transform t = s.legTargets[i];
                if (t == null) continue;
                string n = t.name;
                float side = n.EndsWith("Left") ? -1f : 1f;
                Vector3 pt;
                if (m == 4)
                {
                    // eating: head down, the front legs working at the food
                    if (!n.StartsWith("Front") && !n.StartsWith("Tall")) continue;
                    float chew = 0.05f + 0.05f * Mathf.Sin(Time.time * 13f + side * 1.7f);
                    pt = body + fwd * (n.StartsWith("Front") ? 0.75f : 0.55f) * k + right * side * 0.32f * k + Vector3.up * chew * k;
                    t.position = Vector3.Lerp(t.position, pt, w * 0.9f);
                    continue;
                }
                if (m == 3)
                {
                    // curious: the front legs are held up and sway a little, like a jumping spider sizing something up
                    if (!n.StartsWith("Front")) continue;
                    pt = body + fwd * 0.7f * k + right * side * 0.5f * k + Vector3.up * (0.6f + 0.15f * Mathf.Sin(Time.time * 2.2f + side * 1.7f)) * k;
                    t.position = Vector3.Lerp(t.position, pt, w * 0.85f);
                    continue;
                }
                if (n.StartsWith("Front") || n.StartsWith("Tall"))
                    pt = m == 1 ? body + fwd * 0.95f * k + right * side * 0.45f * k + Vector3.up * 1.05f * k
                               : body + fwd * 1.9f * k + right * side * 0.7f * k + Vector3.up * 0.5f * k;
                else if (n.StartsWith("Second"))
                    pt = m == 1 ? body + fwd * 0.8f * k + right * side * 0.9f * k + Vector3.up * 0.45f * k
                               : body + fwd * 1.3f * k + right * side * 1.3f * k + Vector3.up * 0.1f * k;
                else if (n.StartsWith("Back"))
                {
                    if (m == 1) continue;   // the hind legs stay planted: they push off
                    pt = body - fwd * 1.9f * k + right * side * 0.6f * k + Vector3.up * 0.3f * k;
                }
                else
                {
                    if (m == 1) continue;
                    pt = body - fwd * 0.3f * k + right * side * 1.5f * k + Vector3.up * 0.0f;
                }
                t.position = Vector3.Lerp(t.position, pt, w);
            }
        }

        private static int lastLevelKey = int.MinValue;

        // Host only, from the level-generation patch.
        internal static void PlaceAll()
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                StartOfRound sor = StartOfRound.Instance;
                if (nm == null || !nm.IsServer || sor == null || sor.currentLevel == null) return;
                bool treeMoon = TreePerch.Trees().Length >= 10;
                int want = Mathf.Max(Plugin.JumpingSpiders.Value, treeMoon ? Plugin.JumpingSpidersOnTreeMoons.Value : 0);
                if (want <= 0) return;
                int key = sor.randomMapSeed * 31 + sor.currentLevelID;
                if (key == lastLevelKey) return;
                lastLevelKey = key;
                if (!sor.currentLevel.spawnEnemiesAndScrap) return;
                EnemyType spiderType = null;
                foreach (EnemyType t in Resources.FindObjectsOfTypeAll<EnemyType>())
                    if (t != null && t.enemyPrefab != null && t.enemyPrefab.GetComponentInChildren<SandSpiderAI>() != null) { spiderType = t; break; }
                if (spiderType == null) { Plugin.Log.LogWarning("Jumping spiders: no bunker spider type found."); return; }
                if (treeMoon && Plugin.JumpingSpidersOnTreeMoons.Value > 0) Plugin.Log.LogInfo("Jumping spiders: this moon has trees (" + TreePerch.Trees().Length + "), at least " + Plugin.JumpingSpidersOnTreeMoons.Value + " are placed.");
                List<Vector3> taken = new List<Vector3>();
                for (int i = 0; i < want; i++)
                {
                    Vector3 spot;
                    if (!PickCover(out spot, taken, treeMoon)) { Plugin.Log.LogInfo("Jumping spiders: no spot found for number " + (i + 1) + "."); break; }
                    taken.Add(spot);
                    GameObject go = UnityEngine.Object.Instantiate(spiderType.enemyPrefab, spot, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                    Unity.Netcode.NetworkObject no = go.GetComponentInChildren<Unity.Netcode.NetworkObject>();
                    if (no == null) { UnityEngine.Object.Destroy(go); break; }
                    no.Spawn(true);
                    Register(no, go.GetComponentInChildren<SandSpiderAI>(), spot);
                    Plugin.Log.LogInfo("Jumping spider " + (i + 1) + " of " + want + " placed at " + spot.ToString("F1") + ".");
                }
            }
            catch (Exception e) { Plugin.Log.LogError("Jumping spiders failed: " + e); }
        }

        // A dead spider's body is left where it was (the game stops moving it), so one that dies up a tree would hang in the air.
        // On every game: the body falls to the ground and the feet follow it.
        internal static void OnDeath(SandSpiderAI s)
        {
            try { if (Is(s) && s.meshContainer != null) CocoonRunner.Run(FallRoutine(s)); }
            catch (Exception) { }
        }

        private static System.Collections.IEnumerator FallRoutine(SandSpiderAI s)
        {
            if (s == null || s.meshContainer == null) yield break;
            Vector3 p = s.meshContainer.position;
            Vector3 ground = p;
            RaycastHit hit;
            if (Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, out hit, 60f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) ground = hit.point;
            if (p.y - ground.y < 0.5f) yield break;                 // already on the ground
            float v = 0f, t = 0f;
            while (s != null && s.meshContainer != null && t < 4f)
            {
                float dt = Time.deltaTime; t += dt; v += 20f * dt;
                p.y = Mathf.Max(ground.y, p.y - v * dt);
                s.meshContainer.position = p; s.meshContainerPosition = p;
                for (int i = 0; s.legTargets != null && s.legDefaultPositions != null && i < s.legTargets.Length && i < s.legDefaultPositions.Length; i++)
                    if (s.legTargets[i] != null && s.legDefaultPositions[i] != null) s.legTargets[i].position = s.legDefaultPositions[i].position;
                if (p.y <= ground.y + 0.001f) break;
                yield return null;
            }
            if (s != null) Plugin.Dbg("Jumping spider: its body fell to the ground after it died.");
        }

        // Host: tells every game, shrinks it, takes its brain away from the game's own spider AI.
        internal static void Register(Unity.Netcode.NetworkObject no, SandSpiderAI s, Vector3 home)
        {
            ulong id = no.NetworkObjectId;
            Ids.Add(id);
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(id);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping spider: could not tell the other games: " + e.Message); }
            AbandonedCocoons.SendSmall(id, Mathf.Clamp(Plugin.JumpingSpiderScale.Value, 0.2f, 1f)); // also marks it a Spiderling (no wrap, no hang, no other mod behaviour)
            J nj = new J { Mode = M.Hide, Dest = home, Hunger = UnityEngine.Random.Range(55f, 90f) };
            Brains[id] = nj;
            if (s != null)
            {
                if (RoundManager.Instance != null && RoundManager.Instance.SpawnedEnemies != null) RoundManager.Instance.SpawnedEnemies.Add(s);
                try { s.SwitchToBehaviourState(3); } catch (Exception) { } // a state the game's own spider code has no case for: it does nothing by itself
                Vector3 tp, tn, tc;
                if (Plugin.JumpingSpiderTrees.Value && PickTrunk(home, 0f, 30f, new Vector3(1e6f, 0f, 1e6f), false, Vector3.zero, out tp, out tn, out tc)) { Cling(s, nj, tp, tn, tc, lastTC, lastTR); Plugin.Log.LogInfo("Jumping spider: waits up a tree at " + nj.ClingPos.ToString("F1") + " (" + Flat(nj.ClingPos, tc).ToString("0.00") + " m from the trunk axis, " + (nj.ClingPos.y - s.transform.position.y).ToString("0.0") + " m above its foot)."); }
                CocoonRunner.Run(DebugSpawn.MakeOutdoors(s));
            }
        }

        // A spot out of sight of the ship (behind a rock, a tree, a slope), well away from it.
        private static bool TreeNear(Vector3 at, float r)
        {
            foreach (GameObject t in TreePerch.Trees()) if (t != null && Flat(t.transform.position, at) < r) return true;
            return false;
        }

        // On a moon with trees: the spot must have a tree within 25 m (so the jumper starts up one); jumpers start at least 30 m apart.
        private static bool PickCover(out Vector3 spot, List<Vector3> taken, bool treeMoon)
        {
            spot = Vector3.zero;
            StartOfRound sor = StartOfRound.Instance;
            Vector3 ship = sor.elevatorTransform != null ? sor.elevatorTransform.position : Vector3.zero;
            GameObject[] nodes = GameObject.FindGameObjectsWithTag("OutsideAINode");
            if (nodes.Length == 0) return false;
            Vector3 fallback = Vector3.zero; bool haveFallback = false;
            for (int k = 0; k < 100; k++)
            {
                GameObject n = nodes[UnityEngine.Random.Range(0, nodes.Length)];
                if (n == null || Vector3.Distance(n.transform.position, ship) < 45f) continue;
                UnityEngine.AI.NavMeshHit nh;
                if (!UnityEngine.AI.NavMesh.SamplePosition(n.transform.position, out nh, 3f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                bool apart = true;
                foreach (Vector3 q in taken) if (Vector3.Distance(q, nh.position) < 30f) { apart = false; break; }
                if (!apart && k < 80) continue;
                if (treeMoon && k < 70 && !TreeNear(nh.position, 25f)) continue;
                bool hidden = Physics.Linecast(ship + Vector3.up * 1.6f, nh.position + Vector3.up * 0.5f, sor.collidersAndRoomMaskAndDefault);
                if (hidden) { spot = nh.position; return true; }
                if (!haveFallback) { fallback = nh.position; haveFallback = true; }
            }
            if (haveFallback) { spot = fallback; return true; }
            return false;
        }

        private static void RunAway(SandSpiderAI s, J j, PlayerControllerB tgt)
        {
            Vector3 away = s.transform.position - (tgt != null ? tgt.transform.position : s.transform.position + s.transform.forward); away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -s.transform.forward;
            Vector3 want = s.transform.position + away.normalized * 28f;
            Vector3 nav = RoundManager.Instance != null ? RoundManager.Instance.GetNavMeshPosition(want, default(UnityEngine.AI.NavMeshHit), 12f) : want;
            j.Dest = nav == Vector3.zero ? want : nav;
            j.Mode = M.Retreat; j.Since = 0f; j.Cool = CooldownSeconds;
        }

        // ---------- trees (the Puma hops from tree to tree; so does the jumper, on moons that have trees) ----------
        private const int TreeMask = 33554432;   // the game's tree layer
        private static Vector3 lastTC; private static float lastTR = 0.85f;   // the trunk (centre, radius) PickTrunk last chose
        private static readonly float[] TreeHeights = { 9.5f, 7.5f, 5.5f, 4f };   // how high above the ground it perches: as high as the trunk reaches, up to the first
        private static readonly Collider[] treeBuf = new Collider[64];
        private static readonly System.Reflection.FieldInfo FRot = HarmonyLib.AccessTools.Field(typeof(SandSpiderAI), "meshContainerTargetRotation");
        private static float Flat(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }

        // The trees' colliders are plain upright cylinders about twice as wide as the trunk is higher up, and trunks lean and taper, so
        // the spider is placed against the VISIBLE trunk: the tree meshes are static-batched, unreadable on the CPU, so their vertices
        // are read back from the GPU once (they are in world space) and the trunk's centre and radius at a height are fitted to the
        // vertices nearest the tree's axis.
        private static readonly Dictionary<int, Vector3[]> VCache = new Dictionary<int, Vector3[]>();

        private static Vector3[] TreeVerts(GameObject tree)
        {
            try
            {
                MeshFilter mf = tree.GetComponentInChildren<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) return null;
                Mesh m = mf.sharedMesh;
                int key = m.GetInstanceID();
                Vector3[] arr;
                if (VCache.TryGetValue(key, out arr)) return arr;
                arr = null;
                if (m.name.IndexOf("Combined", StringComparison.OrdinalIgnoreCase) >= 0 && m.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Position)
                    && m.GetVertexAttributeFormat(UnityEngine.Rendering.VertexAttribute.Position) == UnityEngine.Rendering.VertexAttributeFormat.Float32)
                {
                    int stream = m.GetVertexAttributeStream(UnityEngine.Rendering.VertexAttribute.Position);
                    int off = m.GetVertexAttributeOffset(UnityEngine.Rendering.VertexAttribute.Position);
                    int stride = m.GetVertexBufferStride(stream);
                    using (UnityEngine.GraphicsBuffer gb = m.GetVertexBuffer(stream))
                    {
                        UnityEngine.Rendering.AsyncGPUReadbackRequest req = UnityEngine.Rendering.AsyncGPUReadback.Request(gb);
                        req.WaitForCompletion();
                        if (!req.hasError)
                        {
                            byte[] raw = req.GetData<byte>().ToArray();
                            arr = new Vector3[m.vertexCount];
                            for (int i = 0; i < arr.Length; i++)
                            {
                                int o = i * stride + off;
                                arr[i] = new Vector3(BitConverter.ToSingle(raw, o), BitConverter.ToSingle(raw, o + 4), BitConverter.ToSingle(raw, o + 8));
                            }
                            Plugin.Dbg("Jumping spider: read back " + arr.Length + " tree vertices from the GPU.");
                        }
                    }
                }
                VCache[key] = arr;
                return arr;
            }
            catch (Exception e) { Plugin.Dbg("Jumping spider: tree vertices unavailable: " + e.Message); return null; }
        }

        // Centre and radius of the visible trunk at world height y (false when the mesh is not available or has too few points there).
        private static bool VisibleTrunk(GameObject tree, float y, out Vector3 C, out float R)
        {
            C = tree.transform.position; R = 0f;
            Vector3[] vs = TreeVerts(tree);
            if (vs == null) return false;
            Vector3 b = tree.transform.position;
            List<Vector3> near = new List<Vector3>();
            for (int i = 0; i < vs.Length; i++) { Vector3 v = vs[i]; if (Mathf.Abs(v.y - y) < 1.5f && Flat(v, b) < 3.5f) near.Add(v); }
            if (near.Count < 6) return false;
            near.Sort((u, w) => Flat(u, b).CompareTo(Flat(w, b)));
            int k = Mathf.Clamp(near.Count / 4, 4, near.Count);
            Vector3 cen = Vector3.zero; for (int i = 0; i < k; i++) cen += near[i]; cen /= k;
            // second pass round the first centre: the closest half of the points within 1.2 m of it
            List<Vector3> ring = new List<Vector3>();
            foreach (Vector3 v in near) if (Flat(v, cen) < 1.2f) ring.Add(v);
            if (ring.Count >= 4)
            {
                ring.Sort((u, w) => Flat(u, cen).CompareTo(Flat(w, cen)));
                int k2 = Mathf.Max(4, ring.Count / 2);
                Vector3 c2 = Vector3.zero; for (int i = 0; i < k2; i++) c2 += ring[i]; c2 /= k2;
                float r2 = 0f; for (int i = 0; i < k2; i++) r2 += Flat(ring[i], c2); r2 /= k2;
                cen = c2; R = r2;
            }
            else { float r1 = 0f; for (int i = 0; i < k; i++) r1 += Flat(near[i], cen); R = r1 / k; }
            R = Mathf.Clamp(R, 0.15f, 1.1f);
            C = new Vector3(cen.x, y, cen.z);
            return true;
        }

        // The spot on this tree's trunk, h metres above the ground, on the side facing 'outward': the visible trunk if its mesh can be read,
        // else the collider. tc/tr = the trunk's centre and radius there.
        private static bool TrunkFit(GameObject tree, Vector3 outward, float h, out Vector3 p, out Vector3 n, out Vector3 tc, out float tr)
        {
            p = Vector3.zero; n = outward; tc = tree.transform.position; tr = 0.85f;
            float gy = tree.transform.position.y;
            UnityEngine.AI.NavMeshHit nh;
            if (UnityEngine.AI.NavMesh.SamplePosition(tree.transform.position, out nh, 10f, UnityEngine.AI.NavMesh.AllAreas)) gy = nh.position.y;
            Vector3 C; float R;
            if (VisibleTrunk(tree, gy + h, out C, out R)) { n = outward; p = C + outward * R; tc = C; tr = R; return true; }
            if (TrunkPoint(tree.transform.position, outward, h, out p, out n)) { tc = p - n * 0.85f; tr = 0.85f; return true; }
            return false;
        }

        // A point on a trunk's surface, h metres above the ground, on the side that faces 'outward'.
        private static bool TrunkPoint(Vector3 c, Vector3 outward, float h, out Vector3 p, out Vector3 n)
        {
            p = Vector3.zero; n = outward;
            float gy = c.y;
            UnityEngine.AI.NavMeshHit nh;
            if (UnityEngine.AI.NavMesh.SamplePosition(c, out nh, 10f, UnityEngine.AI.NavMesh.AllAreas)) gy = nh.position.y;
            Vector3 o = new Vector3(c.x, gy + h, c.z) + outward * 3f;
            RaycastHit[] hits = Physics.RaycastAll(o, -outward, 6f, TreeMask, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0) return false;
            RaycastHit hit = hits[0]; float nearest = 1e9f;
            foreach (RaycastHit hh in hits) { float da = Flat(hh.point, c); if (da < nearest) { nearest = da; hit = hh; } } // the trunk is what is nearest the axis; branches stick out
            p = hit.point; n = hit.normal; n.y = 0f;
            n = n.sqrMagnitude < 0.01f ? outward : n.normalized;
            return true;
        }

        // The best trunk within maxD of 'from' (not the one at center0): nearest to the target when there is one, else random.
        private static bool PickTrunk(Vector3 from, float minD, float maxD, Vector3 center0, bool hasTarget, Vector3 target, out Vector3 p, out Vector3 n, out Vector3 c)
        {
            p = Vector3.zero; n = Vector3.forward; c = Vector3.zero;
            GameObject[] trees = TreePerch.Trees();
            float bestScore = 1e9f; bool found = false;
            Vector3 bestTC = Vector3.zero; float bestTR = 0.85f;
            float curToT = hasTarget ? Flat(center0, target) : 0f;
            for (int i = 0; i < trees.Length; i++)
            {
                GameObject tg = trees[i];
                if (tg == null) continue;
                Vector3 cc = tg.transform.position;
                if (Flat(from, cc) > maxD) continue;
                if (Flat(from, cc) < minD || Flat(cc, center0) < 2.5f) continue;
                float score;
                if (hasTarget) { float dT = Flat(cc, target); if (dT > curToT - 2f) continue; score = dT; }
                else score = UnityEngine.Random.value;
                if (score >= bestScore) continue;
                Vector3 outward = from - cc; outward.y = 0f;
                outward = outward.sqrMagnitude < 0.01f ? Vector3.forward : outward.normalized;
                Vector3 pp, nn, ptc; float ptr;
                pp = Vector3.zero; nn = outward; ptc = cc; ptr = 0.85f;
                bool okTrunk = false;
                foreach (float hgt in TreeHeights) { if (TrunkFit(tg, outward, hgt, out pp, out nn, out ptc, out ptr)) { okTrunk = true; break; } }
                if (!okTrunk) continue;
                bestScore = score; found = true; p = pp; n = nn; c = cc; bestTC = ptc; bestTR = ptr;
            }
            if (found) { lastTC = bestTC; lastTR = bestTR; }
            return found;
        }

        // Settles the spider on a trunk: the body flat against it, head up. The nav agent waits at the foot of the tree.
        private static void Cling(SandSpiderAI s, J j, Vector3 p, Vector3 n, Vector3 c, Vector3 tc, float tr)
        {
            j.OnTree = true; j.ClingN = n; j.TreeC = c; j.ClingPos = p + n * 0.12f;
            SendCling(s.NetworkObjectId, tc, tr);
            try
            {
                UnityEngine.AI.NavMeshHit nh;
                Vector3 foot = UnityEngine.AI.NavMesh.SamplePosition(new Vector3(c.x, p.y, c.z), out nh, 14f, UnityEngine.AI.NavMesh.AllAreas) ? nh.position : s.transform.position;
                s.agent.enabled = true;
                if (!s.agent.Warp(foot)) { Plugin.Log.LogWarning("Jumping spider: could not put the nav agent at the tree's foot " + foot.ToString("F1")); s.transform.position = foot; }
                s.agent.speed = 0f;
            }
            catch (Exception) { }
            s.meshContainerPosition = j.ClingPos; s.meshContainerTarget = j.ClingPos; s.spiderSpeed = 60f;
        }

        // Every frame while it clings: the body stays on the trunk, turned to look at 'look' (or straight up).
        private static void ClingHold(SandSpiderAI s, J j, bool haveLook, Vector3 look)
        {
            s.meshContainerPosition = j.ClingPos; s.meshContainerTarget = j.ClingPos; s.spiderSpeed = 60f;
            Vector3 f = Vector3.up;
            if (haveLook) { Vector3 d = Vector3.ProjectOnPlane(look - j.ClingPos, j.ClingN); if (d.sqrMagnitude > 0.1f) f = d.normalized; }
            try { if (FRot != null) FRot.SetValue(s, Quaternion.LookRotation(f, j.ClingN)); } catch (Exception) { }
        }

        // Starts an arc to a trunk (a hop between trees, or a climb from the ground).
        private static void StartHop(SandSpiderAI s, J j, Vector3 p, Vector3 n, Vector3 c)
        {
            j.From = s.meshContainer.position; j.To = p + n * 0.12f; j.ToN = n; j.ToC = c; j.ToTC = lastTC; j.ToTR = lastTR;
            j.ToTree = true; j.Hit = true;
            j.Dur = Mathf.Clamp(Vector3.Distance(j.From, j.To) / 9f, 0.5f, 1.2f);
            j.Mode = M.Leap; j.Since = 0f;
            try { s.agent.enabled = false; } catch (Exception) { }
            Plugin.Dbg("Jumping spider: hops to another tree (" + Vector3.Distance(j.From, j.To).ToString("0.0") + " m).");
        }

        // ---------- prey: manticoils ----------
        private static DoublewingAI[] preyCache;
        private static FlowerSnakeEnemy[] snakeCache;
        private static float preyAt = -10f;

        // How many other creatures it could eat within 45 m (manticoils, tulip snakes): the more there are, the less it bothers the players.
        private static int Food(Vector3 from)
        {
            if (!Plugin.JumpingSpiderPrey.Value) return 0;
            FindPrey(from, 1f); // refreshes the lists
            int n = 0;
            if (preyCache != null) foreach (DoublewingAI e in preyCache) if (e != null && !e.isEnemyDead && e.isOutside && Flat(from, e.transform.position) < 45f) n++;
            if (snakeCache != null) foreach (FlowerSnakeEnemy e in snakeCache) if (e != null && !e.isEnemyDead && Flat(from, e.transform.position) < 45f) n++;
            return n;
        }
        private static float Mercy(int food) { return food >= 4 ? 0.2f : (food == 3 ? 0.35f : (food == 2 ? 0.55f : (food == 1 ? 0.8f : 1f))); }

        // Where to aim a leap so it meets a moving target: its position plus where it will have got to by the time the leap arrives.
        private static Vector3 LeadAim(Vector3 pos, Vector3 vel, Vector3 from, float speed)
        {
            Vector3 aim = pos;
            for (int i = 0; i < 3; i++)
            {
                float d = Vector3.Distance(from, aim);
                float t = Mathf.Clamp(d / speed, 0.3f, 0.7f) + 0.1f;
                Vector3 off = vel * t;
                if (off.magnitude > 4f) off = off.normalized * 4f;
                aim = pos + off;
            }
            return aim;
        }

        private static bool WantsPlayers(J j) { return !Plugin.JumpingSpiderHunger.Value || j.Hunger >= HungerPlayers; }

        private static bool OnPlayer(EnemyAI e) { FlowerSnakeEnemy f = e as FlowerSnakeEnemy; return f != null && f.clingingToPlayer != null; }
        private static string PreyName(EnemyAI e) { return e is FlowerSnakeEnemy ? "tulip snake" : "manticoil"; }

        private static EnemyAI FindPrey(Vector3 from, float maxD)
        {
            if (Time.time - preyAt > 1f)
            {
                preyAt = Time.time;
                try { preyCache = UnityEngine.Object.FindObjectsOfType<DoublewingAI>(); } catch (Exception) { preyCache = null; }
                try { snakeCache = UnityEngine.Object.FindObjectsOfType<FlowerSnakeEnemy>(); } catch (Exception) { snakeCache = null; }
            }
            EnemyAI best = null; float bd = maxD;
            if (preyCache != null)
                foreach (DoublewingAI e in preyCache)
                {
                    if (e == null || e.isEnemyDead || !e.isOutside) continue;
                    float d = Flat(from, e.transform.position);
                    if (d < bd) { bd = d; best = e; }
                }
            if (snakeCache != null)
                foreach (FlowerSnakeEnemy e in snakeCache)
                {
                    if (e == null || e.isEnemyDead) continue;
                    if (!e.isOutside && !(e.clingingToPlayer != null && !e.clingingToPlayer.isInsideFactory)) continue;
                    float d = Flat(from, e.transform.position) - (e.clingingToPlayer != null ? 6f : 0f); // one on a player is the better catch
                    if (d < bd) { bd = d; best = e; }
                }
            return best;
        }

        private static void KillPrey(EnemyAI e)
        {
            try { e.HitEnemyOnLocalClient(10, Vector3.zero, null, true); } catch (Exception) { }
            try { if (!e.isEnemyDead) e.KillEnemyOnOwnerClient(false); } catch (Exception) { }
            Plugin.Log.LogInfo("Jumping spider: catches a " + PreyName(e) + (OnPlayer(e) ? " that was clinging to a player" : "") + (e.isEnemyDead ? "." : " (it is still alive)."));
        }

        // A manticoil nearby (and no player close) is prey: stalk it (no freezing: it cannot look back), leap at it, kill it.
        // States: PS 0 none, 1 approach, 2 rear up, 3 leap, 4 settle after. Returns true when it handled this frame.
        private static bool PreyStep(SandSpiderAI s, J j, PlayerControllerB tgt, float best)
        {
            if (!Plugin.JumpingSpiderPrey.Value) { j.PS = 0; return false; }
            Vector3 me = s.meshContainer.position;
            if (j.Mode == M.Leap && j.PS != 3) return false;          // a hop between trees is under way
            if (j.PS == 0)
            {
                if (j.Mode != M.Hide && j.Mode != M.Curious && j.Mode != M.Stalk) return false;
                if (Time.time < j.PreyCool) return false;
                if (Plugin.JumpingSpiderHunger.Value && j.Hunger < HungerPrey) return false;
                EnemyAI e = FindPrey(me, 40f);
                if (e == null) return false;
                if (tgt != null && best < 14f && !OnPlayer(e)) return false;
                j.Prey = e; j.PS = 1; j.Since = 0f; j.PreyKilled = false; j.PSStart = Time.time;
                if (j.Mode != M.Stalk) j.Mode = M.Stalk;
                Plugin.Log.LogInfo("Jumping spider: spots a " + PreyName(e) + (OnPlayer(e) ? " clinging to a player" : "") + ", hunts it.");
            }
            EnemyAI pr = j.Prey;
            if (pr == null || (pr.isEnemyDead && j.PS < 3))
            {
                j.PS = 0; j.Prey = null; j.PreyCool = Time.time + 3f; return false;
            }
            Vector3 pp = pr.transform.position;
            float dP = Flat(me, pp);
            {
                float pdt = Time.deltaTime;
                if (j.PId == pr.GetInstanceID() && pdt > 0f) { Vector3 v = (pp - j.PLast) / pdt; if (v.magnitude > 14f) v = v.normalized * 14f; j.PVel = Vector3.Lerp(j.PVel, v, 0.2f); }
                else { j.PVel = Vector3.zero; j.PId = pr.GetInstanceID(); }
                j.PLast = pp;
            }
            switch (j.PS)
            {
                case 1:
                {
                    if (dP > 55f || Time.time - j.PSStart > 25f || (tgt != null && best < 10f && !OnPlayer(pr))) { j.PS = 0; j.Prey = null; j.PreyCool = Time.time + 5f; return false; }
                    if (Time.time >= j.RePick)
                    {
                        // a snake clinging to a player beats whatever it was after
                        j.RePick = Time.time + 2f;
                        EnemyAI e2 = FindPrey(me, 40f);
                        if (e2 != null && e2 != pr && OnPlayer(e2) && !OnPlayer(pr)) { j.Prey = e2; pr = e2; pp = pr.transform.position; dP = Flat(me, pp); Plugin.Log.LogInfo("Jumping spider: switches to a tulip snake clinging to a player."); }
                    }
                    float leapR = j.OnTree ? 11f : 8f;
                    if (j.OnTree)
                    {
                        Stop(s);
                        if (dP > leapR && Time.time >= j.HopAt)
                        {
                            Vector3 hp, hn, hc;
                            if (PickTrunk(me, 4f, 16f, j.TreeC, true, pp, out hp, out hn, out hc)) { StartHop(s, j, hp, hn, hc); return true; }
                            j.HopAt = Time.time + 3f;
                        }
                    }
                    else
                    {
                        Vector3 nav = RoundManager.Instance != null ? RoundManager.Instance.GetNavMeshPosition(pp, default(UnityEngine.AI.NavMeshHit), 8f) : pp;
                        Move(s, j, nav == Vector3.zero ? pp : nav, 4.8f);
                    }
                    bool clear = !Physics.Linecast(me + Vector3.up * 0.5f, pp, StartOfRound.Instance.collidersAndRoomMaskAndDefault);
                    if (dP <= leapR && clear) { j.PS = 2; j.Since = 0f; Stop(s); }
                    return true;
                }
                case 2:
                    Stop(s);
                    Face(s, pp);
                    if (j.Since >= 0.5f)
                    {
                        Vector3 to = LeadAim(pp, j.PVel, me, 14f);
                        if (!j.OnTree && to.y > me.y + 2.5f) to.y = me.y + 2.5f;
                        j.From = me; j.To = to; j.PreyKilled = false;
                        j.Dur = Mathf.Clamp(Vector3.Distance(me, to) / 14f, 0.3f, 0.7f);
                        j.PS = 3; j.Since = 0f; j.OnTree = false; j.ToTree = false;
                        try { s.agent.enabled = false; } catch (Exception) { }
                        Plugin.Log.LogInfo("Jumping spider: leaps at the " + PreyName(pr) + " (" + Vector3.Distance(me, to).ToString("0.0") + " m).");
                    }
                    return true;
                case 3:
                {
                    float t = Mathf.Clamp01(j.Since / j.Dur);
                    float dist = Vector3.Distance(j.From, j.To);
                    Vector3 pos = Vector3.Lerp(j.From, j.To, t) + Vector3.up * Mathf.Sin(Mathf.PI * t) * (0.6f + 0.06f * dist);
                    Vector3 look = j.To - j.From; look.y = 0f;
                    if (look.sqrMagnitude > 0.01f) s.transform.rotation = Quaternion.LookRotation(look, Vector3.up);
                    s.transform.position = pos;
                    s.meshContainerPosition = pos; s.meshContainerTarget = pos; s.spiderSpeed = 80f;
                    Face(s, j.To);
                    if (!j.PreyKilled && Vector3.Distance(pos, pp + Vector3.up * 0.3f) < 2.2f) { j.PreyKilled = true; KillPrey(pr); }
                    if (t >= 1f)
                    {
                        UnityEngine.AI.NavMeshHit nh; Vector3 land = j.To;
                        if (UnityEngine.AI.NavMesh.SamplePosition(j.To, out nh, 10f, UnityEngine.AI.NavMesh.AllAreas)) land = nh.position;
                        try { s.agent.enabled = true; s.agent.Warp(land); } catch (Exception) { s.transform.position = land; }
                        s.meshContainerPosition = land; s.meshContainerTarget = land; LookOverride(s, false);
                        j.PS = (j.PreyKilled && Plugin.JumpingSpiderHunger.Value) ? 5 : 4; j.Since = 0f;
                        Plugin.Log.LogInfo("Jumping spider: lands" + (j.PreyKilled ? " with its prey." : ", the prey got away."));
                    }
                    return true;
                }
                case 5:
                {
                    // walk up to the corpse
                    Vector3 cp = pr.transform.position;
                    Vector3 cnav = RoundManager.Instance != null ? RoundManager.Instance.GetNavMeshPosition(cp, default(UnityEngine.AI.NavMeshHit), 6f) : cp;
                    if (Flat(me, cp) > 0.9f && j.Since < 3.5f) { Move(s, j, cnav == Vector3.zero ? cp : cnav, 3.4f); return true; }
                    j.PS = 6; j.Since = 0f; Stop(s);
                    Plugin.Log.LogInfo("Jumping spider: stands over its kill and starts eating (hunger " + j.Hunger.ToString("0") + ").");
                    return true;
                }
                case 6:
                {
                    // eating: head down at the body; a player coming right up to it scares it off the meal
                    Stop(s);
                    Face(s, pr.transform.position);
                    j.Hunger = Mathf.Max(0f, j.Hunger - Time.deltaTime * EatHunger / Mathf.Max(1f, Plugin.JumpingSpiderEatSeconds.Value));
                    if (tgt != null && best < 3f)
                    {
                        j.PS = 0; j.Prey = null; j.PreyCool = Time.time + 10f;
                        RunAway(s, j, tgt);
                        Plugin.Log.LogInfo("Jumping spider: a player came too close, it abandons its meal.");
                        return true;
                    }
                    if (j.Since >= Plugin.JumpingSpiderEatSeconds.Value)
                    {
                        j.PS = 0; j.Prey = null; j.PreyCool = Time.time + 6f; j.Mode = M.Hide; j.Cool = 0f;
                        Plugin.Log.LogInfo("Jumping spider: finishes eating (hunger " + j.Hunger.ToString("0") + ").");
                        EndRetreat(s, j);
                    }
                    return true;
                }
                default:
                    Stop(s);
                    if (j.Since >= (j.PreyKilled ? 3f : 1.5f))
                    {
                        j.PS = 0; j.Prey = null; j.PreyCool = Time.time + 6f; j.Mode = M.Hide; j.Cool = 0f;
                        EndRetreat(s, j);
                    }
                    return true;
            }
        }

        // Done running: climb the nearest tree if there is one, else wait where it is.
        private static void EndRetreat(SandSpiderAI s, J j)
        {
            Stop(s);
            Vector3 p, n, c;
            if (Plugin.JumpingSpiderTrees.Value && PickTrunk(s.transform.position, 3f, 14f, new Vector3(1e6f, 0f, 1e6f), false, Vector3.zero, out p, out n, out c)) { StartHop(s, j, p, n, c); return; }
            j.Mode = M.Hide;
        }

        private static bool Watched(SandSpiderAI s)
        {
            Vector3 eye = (s.meshContainer != null ? s.meshContainer.position : s.transform.position) + Vector3.up * 0.4f;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead) continue;
                try { if (p.HasLineOfSightToPosition(eye, 55f, 60, 2.5f)) return true; } catch (Exception) { }
            }
            return false;
        }

        private static void Stop(SandSpiderAI s)
        {
            s.movingTowardsTargetPlayer = false;
            s.agent.speed = 0f;
            s.spiderSpeed = 3f; s.meshContainerTarget = s.transform.position; // the body settles on the stopped agent
        }

        private static void Move(SandSpiderAI s, J j, Vector3 dest, float speed)
        {
            s.movingTowardsTargetPlayer = false;
            LookOverride(s, false);
            if (!s.agent.enabled || !s.agent.isOnNavMesh) return;
            s.agent.isStopped = false;
            s.agent.speed = speed; s.spiderSpeed = speed + 0.6f;
            // The game points the visible body at the next path corner from its AI interval, which a jumper does not run: do it here, or the
            // agent (and its waypoint line) moves while the body stands still.
            s.meshContainerTarget = s.transform.position;
            try
            {
                Vector3 st = s.agent.steeringTarget; st.y = s.meshContainer.position.y;
                if (MLook != null && (st - s.meshContainer.position).sqrMagnitude > 0.05f) MLook.Invoke(s, new object[] { st });
            }
            catch (Exception) { }
            if (Time.time >= j.NextPath) { j.NextPath = Time.time + 0.25f; s.agent.SetDestination(dest); }
        }

        // The visible body (meshContainer) turns towards meshContainerTargetRotation, which the game sets from its path or, when
        // overrideSpiderLookRotation is on, from SetSpiderLookAtPosition. Turning only the root object did nothing the player could see.
        private static readonly System.Reflection.FieldInfo FOverride = HarmonyLib.AccessTools.Field(typeof(SandSpiderAI), "overrideSpiderLookRotation");
        private static readonly System.Reflection.MethodInfo MLook = HarmonyLib.AccessTools.Method(typeof(SandSpiderAI), "SetSpiderLookAtPosition");

        private static void LookOverride(SandSpiderAI s, bool on)
        {
            try { if (FOverride != null) FOverride.SetValue(s, on); } catch (Exception) { }
        }

        private static void Face(SandSpiderAI s, Vector3 at)
        {
            Vector3 d = at - s.transform.position; d.y = 0f;
            if (d.sqrMagnitude < 0.01f) return;
            s.transform.rotation = Quaternion.Slerp(s.transform.rotation, Quaternion.LookRotation(d, Vector3.up), 10f * Time.deltaTime);
            try
            {
                LookOverride(s, true);
                Vector3 look = at; look.y = s.meshContainer != null ? s.meshContainer.position.y : at.y;
                if (MLook != null) MLook.Invoke(s, new object[] { look });
            }
            catch (Exception) { }
        }

        // Every frame, from the end of the spider's own Update (host only).
        internal static void Drive(SandSpiderAI s)
        {
            if (s == null || s.isEnemyDead || !s.IsOwner || s.NetworkObject == null) return;
            J j;
            if (!Brains.TryGetValue(s.NetworkObjectId, out j)) return;
            float dt = Time.deltaTime;
            j.Since += dt;
            if (Plugin.JumpingSpiderHunger.Value) j.Hunger = Mathf.Min(100f, j.Hunger + dt * Plugin.JumpingSpiderHungerPerMinute.Value / 60f);

            PlayerControllerB tgt = null; float best = 80f;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || p.isInsideFactory || Cocoon.IsCocooned(p)) continue;
                float d = Vector3.Distance(p.transform.position, s.meshContainer != null ? s.meshContainer.position : s.transform.position);
                if (d < best) { best = d; tgt = p; }
            }
            s.targetPlayer = null;
            // Stunned (stun grenade, zap gun): the game's own AI would stand still, but the jumper is driven from here. Freeze where it is
            // (up a tree it keeps clinging) and hold its timers; a leap already under way finishes.
            if (s.stunNormalizedTimer > 0f && j.Mode != M.Leap && j.PS != 3)
            {
                j.Since -= dt;
                Stop(s);
                if (j.OnTree) ClingHold(s, j, false, Vector3.zero);
                return;
            }
            if (tgt != null)
            {
                Vector3 pn = tgt.transform.position;
                if (j.TId == (int)tgt.playerClientId && dt > 0f) { Vector3 v = (pn - j.TLast) / dt; v.y = 0f; if (v.magnitude > 12f) v = v.normalized * 12f; j.TVel = Vector3.Lerp(j.TVel, v, 0.25f); }
                else { j.TVel = Vector3.zero; j.TId = (int)tgt.playerClientId; }
                j.TLast = pn;
            }

            int announce = j.PS == 6 ? 4 : j.PS == 2 ? 1 : (j.PS == 3 ? 2 : (j.Mode == M.Tell ? 1 : (j.Mode == M.Leap ? 2 : (j.Mode == M.Curious ? 3 : 0))));
            if (announce != j.Sent) { j.Sent = announce; Announce(s.NetworkObjectId, announce); }
            if (PreyStep(s, j, tgt, best))
            {
                if (j.OnTree && j.Mode != M.Leap) ClingHold(s, j, false, Vector3.zero);
                return;
            }
            switch (j.Mode)
            {
                case M.Hide:
                    Stop(s);
                    if (j.Cool > 0f) j.Cool -= dt;
                    else if (tgt != null && best < CuriousRange && WantsPlayers(j))
                    {
                        j.Mode = M.Curious; j.Since = 0f; j.CurLen = UnityEngine.Random.Range(5f, 12f);
                        Plugin.Log.LogInfo("Jumping spider: gets curious (" + best.ToString("0.0") + " m from " + tgt.playerUsername + ", for " + j.CurLen.ToString("0.0") + " s).");
                    }
                    break;

                case M.Curious:
                {
                    if (tgt == null || best > CuriousRange + 8f || !WantsPlayers(j)) { j.Mode = M.Hide; Stop(s); break; }
                    Face(s, tgt.transform.position);
                    if (best < SpookRange && !j.OnTree)
                    {
                        // too close for comfort: it backs off instead of attacking
                        RunAway(s, j, tgt);
                        Plugin.Log.LogInfo("Jumping spider: spooked, the player came too close.");
                        break;
                    }
                    // it stares; while nobody is looking at it, it inches closer (never nearer than 12 m)
                    if (best > 12f && !j.OnTree && !Watched(s)) Move(s, j, tgt.transform.position, 1.3f); else Stop(s);
                    if (j.Since >= j.CurLen)
                    {
                        int food = Food(s.meshContainer.position);
                        float chance = Plugin.JumpingSpiderHuntChance.Value * (Plugin.JumpingSpiderHunger.Value ? 1f : Mercy(food));
                        Plugin.Log.LogInfo("Jumping spider: decides (" + chance.ToString("0") + " % to hunt, " + food + " other things to eat nearby, hunger " + j.Hunger.ToString("0") + ").");
                        if (UnityEngine.Random.Range(0f, 100f) < chance)
                        {
                            j.Mode = M.Stalk; j.Since = 0f; j.Unseen = 0f; Stop(s);
                            Plugin.Log.LogInfo("Jumping spider: decides to hunt.");
                        }
                        else
                        {
                            j.Mode = M.Hide; j.Cool = 25f + 10f * Mathf.Min(food, 4); Stop(s);
                            Plugin.Log.LogInfo("Jumping spider: loses interest.");
                        }
                    }
                    break;
                }

                case M.Stalk:
                {
                    if (tgt == null || best > TriggerRange + 15f) { j.Mode = M.Hide; Stop(s); break; }
                    if (!WantsPlayers(j)) { j.Mode = M.Hide; j.Cool = 10f; Stop(s); Plugin.Log.LogInfo("Jumping spider: no longer hungry, loses interest in the players."); break; }
                    if (!Plugin.JumpingSpiderHunger.Value && best > 10f && Food(s.meshContainer.position) >= 2) { j.Mode = M.Hide; j.Cool = 30f; Stop(s); Plugin.Log.LogInfo("Jumping spider: plenty to eat nearby, leaves the players alone."); break; }
                    bool watched = Watched(s);
                    if (Time.time - dbgAt > 1.5f) { dbgAt = Time.time; Plugin.Dbg("Jumping spider: stalk d=" + best.ToString("0.0") + " watched=" + watched + " unseen=" + j.Unseen.ToString("0.0") + " pos=" + s.transform.position.ToString("F1") + " mesh=" + s.meshContainer.position.ToString("F1")); }
                    if (watched) { j.Unseen = 0f; Stop(s); Face(s, tgt.transform.position); if (!frozenLogged) { frozenLogged = true; Plugin.Dbg("Jumping spider: freezes, somebody is looking at it."); } }
                    else
                    {
                        frozenLogged = false;
                        j.Unseen += dt;
                        if (j.OnTree)
                        {
                            Stop(s);
                            if (j.Unseen > 1.0f && Time.time >= j.HopAt && best > TreeLeapRange)
                            {
                                Vector3 hp, hn, hc;
                                if (PickTrunk(s.meshContainer.position, 4f, 16f, j.TreeC, true, tgt.transform.position, out hp, out hn, out hc)) StartHop(s, j, hp, hn, hc);
                                else { j.HopAt = Time.time + 3f; /* no tree nearer: it waits up here until the player comes within leaping range */ }
                            }
                        }
                        else if (j.Unseen > 1.0f) Move(s, j, tgt.transform.position, 4.6f); else Stop(s);
                    }
                    bool clear = !Physics.Linecast(s.meshContainer.position + Vector3.up * 0.5f, tgt.gameplayCamera.transform.position, StartOfRound.Instance.collidersAndRoomMaskAndDefault);
                    if (j.Mode == M.Stalk && best <= (j.OnTree ? TreeLeapRange : LeapRange) && best > 1.2f && clear && Time.time - lastBiteAt > SameVictimGap && (j.Unseen > 0.6f || best <= PanicRange))
                    {
                        j.Mode = M.Tell; j.Since = 0f; Stop(s);
                        Plugin.Log.LogInfo("Jumping spider: rears up (" + best.ToString("0.0") + " m from " + tgt.playerUsername + ").");
                    }
                    break;
                }

                case M.Tell:
                    Stop(s);
                    if (tgt == null) { j.Mode = M.Hide; break; }
                    Face(s, tgt.transform.position);
                    // a quick shiver, so the warning shows: the whole spider shakes a hair sideways
                    s.transform.position += s.transform.right * Mathf.Sin(Time.time * 60f) * 0.004f;
                    if (j.Since >= TellSeconds)
                    {
                        Vector3 from = s.meshContainer.position;
                        Vector3 to = LeadAim(tgt.transform.position, j.TVel, from, 13f);
                        Vector3 flat = to - from; flat.y = 0f;
                        if (flat.magnitude > 9f) to = from + flat.normalized * 9f;
                        j.From = from; j.To = to;
                        j.Dur = Mathf.Clamp(Vector3.Distance(from, to) / 13f, 0.35f, 0.7f);
                        j.Hit = false; j.ToTree = false; j.OnTree = false; j.Mode = M.Leap; j.Since = 0f;
                        try { s.agent.enabled = false; } catch (Exception) { }
                        Plugin.Log.LogInfo("Jumping spider: leaps (" + Vector3.Distance(from, to).ToString("0.0") + " m).");
                    }
                    break;

                case M.Leap:
                {
                    float t = Mathf.Clamp01(j.Since / j.Dur);
                    float dist = Vector3.Distance(j.From, j.To);
                    Vector3 pos = Vector3.Lerp(j.From, j.To, t) + Vector3.up * Mathf.Sin(Mathf.PI * t) * (1f + 0.08f * dist);
                    Vector3 look = j.To - j.From; look.y = 0f;
                    if (look.sqrMagnitude > 0.01f) s.transform.rotation = Quaternion.LookRotation(look, Vector3.up);
                    s.transform.position = pos;
                    s.meshContainerPosition = pos; s.meshContainerTarget = pos; s.spiderSpeed = 80f; // the body is carried along with the arc
                    Face(s, j.To);
                    if (!j.Hit)
                        foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                        {
                            if (p == null || !p.isPlayerControlled || p.isPlayerDead || Cocoon.IsCocooned(p)) continue;
                            Vector3 dd = p.transform.position + Vector3.up * 0.9f - pos;
                            if (dd.magnitude < 1.5f) { j.Hit = true; lastBiteAt = Time.time; j.Hunger = Mathf.Max(0f, j.Hunger - 10f); Bite(s, p); break; }
                        }
                    if (t >= 1f && j.ToTree)
                    {
                        j.ToTree = false;
                        Cling(s, j, j.To - j.ToN * 0.12f, j.ToN, j.ToC, j.ToTC, j.ToTR);
                        LookOverride(s, false);
                        j.Mode = (j.Cool <= 0f && tgt != null && best < TriggerRange) ? M.Stalk : M.Hide; j.Since = 0f; j.Unseen = 0f; j.HopAt = Time.time + 1.2f;   // after a bite it waits out its cooldown (Hide counts it down) instead of hunting again at once
                        Plugin.Dbg("Jumping spider: lands on a trunk at " + j.ClingPos.ToString("F1") + " (" + Flat(j.ClingPos, j.TreeC).ToString("0.00") + " m from the trunk axis).");
                        break;
                    }
                    if (t >= 1f)
                    {
                        UnityEngine.AI.NavMeshHit nh; Vector3 land = j.To;
                        if (UnityEngine.AI.NavMesh.SamplePosition(j.To, out nh, 4f, UnityEngine.AI.NavMesh.AllAreas)) land = nh.position;
                        try { s.agent.enabled = true; s.agent.Warp(land); } catch (Exception) { s.transform.position = land; }
                        s.meshContainerPosition = land; s.meshContainerTarget = land; LookOverride(s, false);
                        Vector3 away = (tgt != null ? s.transform.position - tgt.transform.position : -s.transform.forward); away.y = 0f;
                        if (away.sqrMagnitude < 0.01f) away = -s.transform.forward;
                        Vector3 want = s.transform.position + away.normalized * 28f;
                        Vector3 nav = RoundManager.Instance != null ? RoundManager.Instance.GetNavMeshPosition(want, default(UnityEngine.AI.NavMeshHit), 12f) : want;
                        j.Dest = nav == Vector3.zero ? want : nav;
                        j.Mode = M.Retreat; j.Since = 0f; j.Cool = CooldownSeconds;
                        Plugin.Log.LogInfo("Jumping spider: landed" + (j.Hit ? " and bit." : ", missed.") + " Runs for cover.");
                    }
                    break;
                }

                case M.Retreat:
                    Move(s, j, j.Dest, 6.5f);
                    if (Time.time - dbgAt > 1.5f) { dbgAt = Time.time; Plugin.Dbg("Jumping spider: retreat pos=" + s.transform.position.ToString("F1") + " mesh=" + s.meshContainer.position.ToString("F1")); }
                    if (j.Since > 4f && (tgt == null || best > 18f || Vector3.Distance(s.transform.position, j.Dest) < 2f)) EndRetreat(s, j);
                    else if (j.Since > 12f) EndRetreat(s, j);
                    break;
            }
            if (j.OnTree && j.Mode != M.Leap)
                ClingHold(s, j, tgt != null && (j.Mode == M.Curious || j.Mode == M.Stalk || j.Mode == M.Tell), tgt != null ? tgt.transform.position + Vector3.up : Vector3.zero);
        }

        private static void Bite(SandSpiderAI s, PlayerControllerB p)
        {
            int dmg = Plugin.JumpingSpiderBite.Value;
            Plugin.Log.LogInfo("Jumping spider: bites " + p.playerUsername + " for " + dmg + ".");
            try
            {
                PlayerControllerB me = GameNetworkManager.Instance.localPlayerController;
                if (p == me) { if (dmg > 0) p.DamagePlayer(dmg, true, true, CauseOfDeath.Mauling, 0); }
                else
                {
                    Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                    using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(8, Unity.Collections.Allocator.Temp))
                    {
                        w.WriteValueSafe(dmg);
                        nm.CustomMessagingManager.SendNamedMessage(BiteName, p.actualClientId, w);
                    }
                }
                s.HitPlayerServerRpc((int)p.playerClientId); // the bite animation and sound on every game (no venom: it is marked a small spider)
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping spider: the bite failed: " + e.Message); }
        }
    }

    // The game's own spider AI stays out of a jumper's way (host); the mod's brain drives it from the end of every Update.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.DoAIInterval))]
    internal static class JumperNoAiPatch
    {
        private static bool Prefix(SandSpiderAI __instance) { return !Jumper.Is(__instance); }
    }

    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Update))]
    internal static class JumperDrivePatch
    {
        private static void Postfix(SandSpiderAI __instance)
        {
            try { if (Jumper.Is(__instance)) Jumper.Drive(__instance); }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping spider drive failed: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(StartOfRound), "ResetShip")]
    internal static class AbandonedResetPatch
    {
        private static void Postfix() { AbandonedCocoons.ResetRecord(); Jumper.RoundOver(); }
    }

    // A player corpse that stands in for a Masked a trapdoor spider has taken: removed Masked, floppy ragdoll in the spider's grip.
    // Ragdolls are not networked, so every game builds its own from a message (the same way the player stand-in bodies work).
    internal static class MaskCorpse
    {
        internal const string Name = "HungToDry.MaskCorpse";
        private static readonly Dictionary<ulong, DeadBodyInfo> Corpses = new Dictionary<ulong, DeadBodyInfo>();
        private static readonly Dictionary<ulong, float> Locked = new Dictionary<ulong, float>(); // when each corpse reached the spider's mouth (this game)

        internal static float LockedAt(ulong id) { float t; return Locked.TryGetValue(id, out t) ? t : -1f; }

        internal static float ForceLock(ulong id)
        {
            DeadBodyInfo b;
            if (Corpses.TryGetValue(id, out b) && b != null) b.matchPositionExactly = true;
            Locked[id] = Time.time;
            return Time.time;
        }

        private static readonly Dictionary<ulong, float> LidHold = new Dictionary<ulong, float>(); // spiders whose lid is held open (this game)
        internal static bool LidHeld(ulong id) { float t; return LidHold.TryGetValue(id, out t) && Time.time - t < 20f; }

        // After the release the lid still waits for the spider to be nearly at the bottom, so its legs are well below it when it shuts.
        private static readonly Dictionary<ulong, float> LidLate = new Dictionary<ulong, float>();
        internal static float LidOffset(ulong id, float max, float start)
        {
            float t;
            if (!LidLate.TryGetValue(id, out t) || Time.time - t > 20f) return 0f;
            return Mathf.Clamp(max - start - 0.05f, 0f, 1.1f);
        }

        internal static void GrabStart(SandSpiderAI s, ulong masked, Vector3 dir, float y, float d0)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            float t0 = nm != null ? (float)nm.ServerTime.Time : Time.time;
            Vector3 packed = new Vector3(dir.x, y, dir.z);
            Send(s, packed, d0, 4, masked, t0);
            Apply(s.NetworkObjectId, packed, d0, 4, masked, t0);
        }
        internal static void Start(SandSpiderAI s, Vector3 at, float yaw) { Send(s, at, yaw, 1); Apply(s.NetworkObjectId, at, yaw, 1); }
        internal static void Stop(SandSpiderAI s) { Send(s, Vector3.zero, 0f, 0); Apply(s.NetworkObjectId, Vector3.zero, 0f, 0); }
        internal static void ReleaseLid(SandSpiderAI s) { Send(s, Vector3.zero, 0f, 2); Apply(s.NetworkObjectId, Vector3.zero, 0f, 2); }
        internal static void LidDone(SandSpiderAI s) { Send(s, Vector3.zero, 0f, 3); Apply(s.NetworkObjectId, Vector3.zero, 0f, 3); }

        private static void Send(SandSpiderAI s, Vector3 at, float yaw, byte kind, ulong extra = 0UL, float t0 = 0f)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.CustomMessagingManager == null) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(56, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(s.NetworkObjectId); w.WriteValueSafe(at); w.WriteValueSafe(yaw); w.WriteValueSafe(kind); w.WriteValueSafe(extra); w.WriteValueSafe(t0);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Mask corpse: could not send: " + e.Message); }
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong id, extra; Vector3 at; float yaw, t0; byte on;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out at); reader.ReadValueSafe(out yaw); reader.ReadValueSafe(out on); reader.ReadValueSafe(out extra); reader.ReadValueSafe(out t0);
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm != null && nm.IsServer) return; // the host already did it itself
                Apply(id, at, yaw, on, extra, t0);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Mask corpse: message failed: " + e.Message); }
        }

        // The tug of war, the same on every game: the Masked is put where the shared formula says for the time since the grab began
        // (the server's clock), so the host and every joiner see the same struggle, hauled in step by step and fighting each step.
        // The ground spot in front of the spider's face (a little way out from its head, along the way it faces).
        private static Vector3 FaceFront(SandSpiderAI s, float y)
        {
            float k = Mathf.Clamp(s.transform.localScale.x, 0.3f, 2f);
            Vector3 fwd = s.meshContainer != null ? s.meshContainer.forward : s.transform.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude < 0.01f ? Vector3.forward : fwd.normalized;
            Vector3 head = s.mouthTarget != null ? s.mouthTarget.position : s.transform.position + fwd * 1.0f * k;
            Vector3 f = head + fwd * 0.8f * k;
            return new Vector3(f.x, y, f.z);
        }

        private static System.Collections.IEnumerator TugMove(ulong spiderId, ulong maskedId, Vector3 packed, float d0, float t0)
        {
            SandSpiderAI s = null; MaskedPlayerEnemy m = null;
            float giveUp = Time.time + 3f;
            while (Time.time < giveUp && (s == null || m == null))
            {
                s = Find(spiderId);
                Unity.Netcode.NetworkManager nm0 = Unity.Netcode.NetworkManager.Singleton;
                Unity.Netcode.NetworkObject mo;
                if (nm0 != null && nm0.SpawnManager != null && nm0.SpawnManager.SpawnedObjects.TryGetValue(maskedId, out mo) && mo != null) m = mo.GetComponent<MaskedPlayerEnemy>();
                if (s == null || m == null) yield return null;
            }
            if (s == null || m == null) yield break;
            try
            {
                if (m.agent != null)
                {
                    // keep the agent ON but stopped and not driving the transform (other mods that draw agent paths choke on a disabled one)
                    m.agent.isStopped = true;
                    m.agent.updatePosition = false;
                    m.agent.updateRotation = false;
                    m.agent.velocity = Vector3.zero;
                }
                m.enabled = false; // its own AI (and the position updates it sends) must not fight the routine below
                if (m.creatureAnimator != null) m.creatureAnimator.SetBool("Running", true);
            }
            catch (Exception) { }
            Vector3 dir = new Vector3(packed.x, 0f, packed.z).normalized;
            float y = packed.y;
            while (m != null && s != null)
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                float el = nm != null ? (float)nm.ServerTime.Time - t0 : 0f;
                if (el > Trapdoor.TugSeconds + 0.6f) yield break;
                float f = Mathf.Clamp01(el / Trapdoor.TugSeconds);
                float eased = f * f * (3f - 2f * f);
                Vector3 sp = s.transform.position;
                Vector3 p0 = new Vector3(sp.x, y, sp.z) + dir * d0;          // where it stood when it was grabbed
                Vector3 face = FaceFront(s, y);                               // the spot in front of the spider's face
                Vector3 r0 = p0 - sp; r0.y = 0f; Vector3 r1 = face - sp; r1.y = 0f;
                float a0 = Mathf.Atan2(r0.x, r0.z) * Mathf.Rad2Deg, a1 = Mathf.Atan2(r1.x, r1.z) * Mathf.Rad2Deg;
                float ang = a0 + Mathf.DeltaAngle(a0, a1) * eased;           // swung round the burrow (never across the spider's body)
                float rad = Mathf.Lerp(Mathf.Max(0.9f, r0.magnitude), Mathf.Max(0.9f, r1.magnitude), eased) + 0.4f * Mathf.Sin(el * 9f + 1.2f) * (1f - f); // fights every step
                Vector3 radial = new Vector3(Mathf.Sin(ang * Mathf.Deg2Rad), 0f, Mathf.Cos(ang * Mathf.Deg2Rad));
                m.transform.position = new Vector3(sp.x, y, sp.z) + radial * Mathf.Max(0.8f, rad);
                m.transform.rotation = Quaternion.LookRotation(radial, Vector3.up); // facing away from the spider
                yield return null;
            }
        }

        private static SandSpiderAI Find(ulong id)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            Unity.Netcode.NetworkObject no;
            if (nm == null || nm.SpawnManager == null || !nm.SpawnManager.SpawnedObjects.TryGetValue(id, out no) || no == null) return null;
            return no.GetComponentInChildren<SandSpiderAI>();
        }

        private static void Apply(ulong id, Vector3 at, float yaw, byte on, ulong extra = 0UL, float t0 = 0f)
        {
            try
            {
                if (on == 4) { TrapdoorGrip.MaskHoldStart(id, extra); CocoonRunner.Run(TugMove(id, extra, at, yaw, t0)); return; }
                if (on == 1) TrapdoorGrip.MaskHoldCorpse(id);
                if (on == 2) { LidHold.Remove(id); LidLate[id] = Time.time; return; }
                if (on == 3) { LidLate.Remove(id); TrapdoorGrip.MaskHoldEnd(id); return; }
                if (on == 1) LidHold[id] = Time.time;
                SandSpiderAI s = Find(id);
                DeadBodyInfo old;
                if (Corpses.TryGetValue(id, out old))
                {
                    if (old != null) UnityEngine.Object.Destroy(old.gameObject);
                    Corpses.Remove(id);
                }
                Locked.Remove(id);
                if (on != 1) return;
                StartOfRound sor = StartOfRound.Instance;
                if (s == null || sor == null || sor.playerRagdolls == null || sor.playerRagdolls.Count == 0) return;
                GameObject go = UnityEngine.Object.Instantiate(sor.playerRagdolls[0], at + Vector3.up * 0.2f, Quaternion.Euler(0f, yaw, 0f));
                DeadBodyInfo b = go.GetComponent<DeadBodyInfo>();
                if (b == null) { UnityEngine.Object.Destroy(go); return; }
                b.playerObjectId = 0;
                b.canBeGrabbedBackByPlayers = false;
                ScanNodeProperties sn = go.GetComponentInChildren<ScanNodeProperties>();
                if (sn != null) sn.gameObject.SetActive(false);
                Corpses[id] = b;
                b.attachedLimb = b.bodyParts[6]; b.attachedTo = s.mouthTarget; // what GrabBody does, without telling the spider's AI it is carrying a body
                b.matchPositionExactly = false; // the game pulls the body to the mouth by force first, instead of snapping it there
                Trapdoor.NoCollide(b);
                CocoonRunner.Run(Keep(id, b, s));
            }
            catch (Exception e) { Plugin.Log.LogWarning("Mask corpse failed: " + e.Message); }
        }

        // The game switches the body's collisions back on now and then: keep them off while it is dragged through the ground.
        // Once the body has been pulled up to the spider's mouth, lock it there.
        private static System.Collections.IEnumerator Keep(ulong id, DeadBodyInfo b, SandSpiderAI s)
        {
            for (int i = 0; i < 200 && b != null; i++)
            {
                if (i % 3 == 0) Trapdoor.NoCollide(b);
                if (!Locked.ContainsKey(id) && s != null && s.mouthTarget != null && b.attachedLimb != null
                    && Vector3.Distance(b.attachedLimb.position, s.mouthTarget.position) < 0.7f)
                {
                    b.matchPositionExactly = true;
                    Locked[id] = Time.time;
                }
                yield return new WaitForSeconds(0.05f);
            }
            DeadBodyInfo cur;
            if (b != null && (!Corpses.TryGetValue(id, out cur) || cur == b)) { UnityEngine.Object.Destroy(b.gameObject); Corpses.Remove(id); } // safety: never leave one behind
        }
    }

    // Version check: everyone in a lobby needs the same Hung to Dry. A joiner tells the host its version when it asks for the host's
    // settings, the host answers with its own, and either side that sees a difference says so (log + a warning tip on screen).
    // A joiner that sends nothing, but does ask for settings, is on a version older than 1.12.0.
    internal static class VersionCheck
    {
        internal const string Name = "HungToDry.Version";
        internal static string Override; // testing only: pretend to be another version
        private static readonly HashSet<ulong> Heard = new HashSet<ulong>();

        internal static string Mine()
        {
            if (!string.IsNullOrEmpty(Override)) return Override;
            try
            {
                BepInPlugin a = (BepInPlugin)Attribute.GetCustomAttribute(typeof(Plugin), typeof(BepInPlugin));
                return a != null ? a.Version.ToString() : "?";
            }
            catch (Exception) { return "?"; }
        }

        private static void Send(ulong to)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || nm.CustomMessagingManager == null) return;
            string v = Mine();
            using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(Unity.Netcode.FastBufferWriter.GetWriteSize(v) + 8, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(v);
                nm.CustomMessagingManager.SendNamedMessage(Name, to, w);
            }
        }

        // A joiner: tell the host which version this is (sent together with the settings request).
        internal static void SendToHost() { try { Send(Unity.Netcode.NetworkManager.ServerClientId); } catch (Exception e) { Plugin.Log.LogWarning("Version check: could not send: " + e.Message); } }

        // The host: a joiner has asked for the settings. If it says nothing about its version soon, it is an older one.
        internal static void Expect(ulong client)
        {
            if (client == Unity.Netcode.NetworkManager.ServerClientId) return;
            CocoonRunner.Run(WaitFor(client));
        }

        private static System.Collections.IEnumerator WaitFor(ulong client)
        {
            yield return new WaitForSeconds(6f);
            if (Heard.Contains(client)) yield break;
            string who = NameOf(client);
            Plugin.Log.LogWarning("Version check: " + who + " (client " + client + ") sent no version: they have a Hung to Dry older than 1.12.0. Everyone in the lobby needs the same version.");
            Tip(who + " has an older Hung to Dry (before 1.12.0). Everyone in the lobby needs the same version.");
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                string theirs; reader.ReadValueSafe(out theirs);
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null) return;
                if (nm.IsServer) { HostSaw(sender, theirs); Send(sender); }  // a joiner: compare, and tell it ours
                else ClientSaw(theirs);                                       // the host's answer
            }
            catch (Exception e) { Plugin.Log.LogWarning("Version check: message failed: " + e.Message); }
        }

        internal static void HostSaw(ulong client, string theirs)
        {
            Heard.Add(client);
            string mine = Mine();
            if (theirs == mine) { Plugin.Log.LogInfo("Version check: " + NameOf(client) + " has the same version (" + mine + ")."); return; }
            string who = NameOf(client);
            Plugin.Log.LogWarning("Version check: " + who + " (client " + client + ") has Hung to Dry " + theirs + " and you have " + mine + ". Everyone in the lobby needs the same version.");
            Tip(who + " has Hung to Dry " + theirs + ", you have " + mine + ". Everyone in the lobby needs the same version.");
        }

        internal static void ClientSaw(string hosts)
        {
            string mine = Mine();
            if (hosts == mine) { Plugin.Log.LogInfo("Version check: the host has the same version (" + mine + ")."); return; }
            Plugin.Log.LogWarning("Version check: the host has Hung to Dry " + hosts + " and you have " + mine + ". Everyone in the lobby needs the same version.");
            Tip("The host has Hung to Dry " + hosts + " and you have " + mine + ". Everyone in the lobby needs the same version.");
        }

        internal static void Forget() { Heard.Clear(); }

        private static string NameOf(ulong client)
        {
            try
            {
                StartOfRound sor = StartOfRound.Instance;
                int idx;
                if (sor != null && sor.ClientPlayerList != null && sor.ClientPlayerList.TryGetValue(client, out idx) && idx >= 0 && idx < sor.allPlayerScripts.Length)
                {
                    string n = sor.allPlayerScripts[idx].playerUsername;
                    if (!string.IsNullOrEmpty(n) && !n.StartsWith("Player #")) return n;
                    return "Player " + idx;
                }
            }
            catch (Exception) { }
            return "A player";
        }

        private static void Tip(string text)
        {
            try { if (HUDManager.Instance != null) HUDManager.Instance.DisplayTip("Hung to Dry", text, true); } catch (Exception) { }
        }

        // Testing: run the two comparisons with a made-up version (kit: call SpiderCocoon.VersionCheck.TestHost 1.11.0).
        public static string TestHost(string theirs) { HostSaw(1UL, theirs); return "host check ran for " + theirs; }
        public static string TestClient(string hosts) { ClientSaw(hosts); return "client check ran for " + hosts; }
    }

    // Puts the bunker spider on the level's list of outdoor monsters, so it can turn up outside in a normal game.
    [HarmonyPatch(typeof(RoundManager), nameof(RoundManager.LoadNewLevel))]
    internal static class OutdoorSpawnPatch
    {
        private static void Prefix(SelectableLevel newLevel)
        {
            try
            {
                if (newLevel == null || newLevel.OutsideEnemies == null) return;
                int r = Mathf.RoundToInt(Plugin.OutdoorSpawnRarity.Value);
                EnemyType et = null;
                if (newLevel.Enemies != null)
                    foreach (SpawnableEnemyWithRarity e in newLevel.Enemies)
                        if (e != null && e.enemyType != null && e.enemyType.enemyPrefab != null && e.enemyType.enemyPrefab.GetComponent<SandSpiderAI>() != null) { et = e.enemyType; break; }
                if (et == null)
                    foreach (EnemyType e in Resources.FindObjectsOfTypeAll<EnemyType>())
                        if (e != null && e.enemyPrefab != null && e.enemyPrefab.GetComponent<SandSpiderAI>() != null) { et = e; break; }
                if (et == null) { Plugin.Log.LogWarning("Outdoor spawning: could not find the bunker spider's enemy type."); return; }
                SpawnableEnemyWithRarity existing = null;
                foreach (SpawnableEnemyWithRarity e in newLevel.OutsideEnemies) if (e != null && e.enemyType == et) { existing = e; break; }
                if (r <= 0)
                {
                    if (existing != null) newLevel.OutsideEnemies.Remove(existing);
                    return;
                }
                if (existing != null) existing.rarity = r;
                else newLevel.OutsideEnemies.Add(new SpawnableEnemyWithRarity(et, r));
                Plugin.Log.LogInfo("Outdoor spawning: bunker spiders can now spawn outside on '" + newLevel.PlanetName + "' (rarity " + r + ").");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Outdoor spawning: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Update))]
    internal static class SpiderStalkSpeedPatch
    {
        private static int fixes;

        private static void Postfix(SandSpiderAI __instance, ref bool ___onWall, ref bool ___reachedWallPosition, ref bool ___gotWallPositionInLOS, DeadBodyInfo ___currentlyHeldBody)
        {
            try
            {
                Ceiling.StalkSpeed(__instance);
                // A roaming spider never climbs walls, and the game only clears its "on a wall" flag when the visible body reaches a
                // wall spot, which the pinned body never does. Left set, the spider cannot bite anyone (the game ignores touches while
                // "on a wall"), keeps its body turned to a wall, and sits on the player. Clear it.
                Ceiling.CS cs = Ceiling.Get(__instance, false);
                if (cs != null && cs.Roam && !__instance.isEnemyDead
                    && (cs.M == Ceiling.Mode.Walk || cs.M == Ceiling.Mode.Stalk || cs.M == Ceiling.Mode.Web || __instance.currentBehaviourStateIndex == 2)
                    && (___onWall || ___reachedWallPosition || ___gotWallPositionInLOS || __instance.lookingForWallPosition)
                    && ___currentlyHeldBody == null)
                {
                    if (___onWall && fixes++ < 20) Plugin.Log.LogInfo("Roaming spider: cleared a stuck \"on a wall\" flag (it could not bite while that was set).");
                    ___onWall = false; ___reachedWallPosition = false; ___gotWallPositionInLOS = false;
                    __instance.lookingForWallPosition = false;
                }
            }
            catch (Exception) { }
        }
    }

    // A victim who was wrapped while a haunted mask was on them: the first cut-down finishes the mask's takeover.
    // The victim dies (as the mask would have killed them) and a Masked enemy that looks like them bursts out of the cocoon.
    internal static class MaskTrap
    {
        internal const string SpringName = "HungToDry.MaskSpring";
        internal const string MimicName = "HungToDry.MaskMimic";

        // Host only. Returns true if the cut-down was turned into the takeover (so the normal release must NOT run).
        internal static bool TrySpring(int id)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || !Plugin.MaskTrap.Value) return false;
                CocoonState s;
                if (!Cocoon.ActiveStates.TryGetValue(id, out s) && !Cocoon.Dormants.TryGetValue(id, out s)) return false;
                if (!s.MaskTrap || s.MaskSprung || s.Player == null) return false;
                s.MaskSprung = true; // only ever once, even if the spawn fails
                EnemyType et = null;
                foreach (EnemyType t in Resources.FindObjectsOfTypeAll<EnemyType>())
                    if (t != null && t.enemyPrefab != null && t.enemyPrefab.GetComponentInChildren<MaskedPlayerEnemy>() != null) { et = t; break; }
                if (et == null) { Plugin.Log.LogWarning("Mask trap: no Masked enemy type found; the victim is freed normally."); return false; }
                Vector3 basePos = s.StandIn != null ? s.StandIn.transform.position : s.Player.transform.position;
                // Stand the Masked on the floor UNDER the cocoon. The nearest nav mesh point can be on another
                // floor above the ceiling (seen in a test: 5 m above the cocoon), where nobody can see or reach it.
                Vector3 pos; string how;
                RaycastHit floorHit; UnityEngine.AI.NavMeshHit nh;
                if (s.Buried && UnityEngine.AI.NavMesh.SamplePosition(s.DigSpot, out nh, 4f, -1))
                {
                    // buried by a trapdoor spider: it climbs out of the burrow onto the ground there.
                    pos = nh.position; how = "on the ground at the burrow";
                }
                else if (Physics.Raycast(basePos + Vector3.up * 0.3f, Vector3.down, out floorHit, 40f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)
                    && UnityEngine.AI.NavMesh.SamplePosition(floorHit.point, out nh, 3f, -1) && Mathf.Abs(nh.position.y - floorHit.point.y) < 1.5f)
                {
                    pos = nh.position; how = "floor under the cocoon";
                }
                else
                {
                    pos = RoundManager.Instance.GetNavMeshPosition(basePos, default(UnityEngine.AI.NavMeshHit), 10f);
                    if (!RoundManager.Instance.GotNavMeshPositionResult) { Plugin.Log.LogWarning("Mask trap: no nav mesh near the cocoon; the victim is freed normally."); return false; }
                    how = "nearest nav mesh (no floor found under the cocoon)";
                    if (pos.y > basePos.y + 0.5f) Plugin.Log.LogWarning("Mask trap: the only walkable spot is " + (pos.y - basePos.y).ToString("0.0") + " m ABOVE the cocoon; the Masked may end up on another floor.");
                }
                Plugin.Dbg("Mask trap spawn: cocoon at " + basePos.ToString("F1") + ", Masked placed at " + pos.ToString("F1") + " (" + how + ").");
                Unity.Netcode.NetworkObjectReference r = RoundManager.Instance.SpawnEnemyGameObject(pos, s.Player.transform.eulerAngles.y, -1, et);
                Unity.Netcode.NetworkObject no;
                if (!r.TryGet(out no)) { Plugin.Log.LogWarning("Mask trap: the Masked enemy did not spawn; the victim is freed normally."); return false; }
                MaskedPlayerEnemy m = no.GetComponent<MaskedPlayerEnemy>();
                if (m == null) return false;
                bool outside = !s.Player.isInsideFactory;
                m.SetSuit(s.Player.currentSuitID);
                m.mimickingPlayer = s.Player; // set at once, or the game spawns a generic Masked with no player
                m.SetEnemyOutside(outside);
                m.SetMaskType(s.MaskTypeId);
                Plugin.Log.LogInfo("Mask trap: player " + id + " is taken over by the mask; a Masked enemy bursts out of the cocoon at " + pos.ToString("F1") + " (mask type " + s.MaskTypeId + ").");
                SendSpring(id);
                Cocoon.MaskDeath(id); // this game too (the host gets no copy of its own message)
                CocoonRunner.Run(Finish(m, s.Player, s.MaskTypeId, outside, no.NetworkObjectId));
                return true;
            }
            catch (Exception e) { Plugin.Log.LogWarning("Mask trap failed: " + e.Message); return false; }
        }

        private static void SendSpring(int id)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(2, Unity.Collections.Allocator.Temp))
            {
                w.WriteByteSafe((byte)id);
                nm.CustomMessagingManager.SendNamedMessageToAll(SpringName, w);
            }
        }

        internal static void OnSpring(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try { byte id; reader.ReadByteSafe(out id); Cocoon.MaskDeath(id); }
            catch (Exception e) { Plugin.Log.LogError("Mask spring message failed: " + e); }
        }

        // Host: once the victim's body exists, make the Masked "be" them, then tell every other game to do the same.
        private static System.Collections.IEnumerator Finish(MaskedPlayerEnemy m, PlayerControllerB victim, int maskType, bool outside, ulong netId)
        {
            float t0 = Time.time;
            while (Time.time - t0 < 10f && (victim == null || !victim.isPlayerDead || (victim.deadBody == null && Time.time - t0 < 3f))) yield return null;
            ApplyMimic(m, victim, maskType, outside);
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || victim == null) yield break;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(netId);
                    w.WriteByteSafe((byte)victim.playerClientId);
                    w.WriteValueSafe(maskType);
                    w.WriteValueSafe(outside);
                    nm.CustomMessagingManager.SendNamedMessageToAll(MimicName, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Mask mimic message failed: " + e.Message); }
        }

        internal static void OnMimic(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                ulong netId; byte vid; int mt; bool outside;
                reader.ReadValueSafe(out netId);
                reader.ReadByteSafe(out vid);
                reader.ReadValueSafe(out mt);
                reader.ReadValueSafe(out outside);
                CocoonRunner.Run(ClientApply(netId, vid, mt, outside));
            }
            catch (Exception e) { Plugin.Log.LogError("Mask mimic message failed: " + e); }
        }

        private static System.Collections.IEnumerator ClientApply(ulong netId, int vid, int maskType, bool outside)
        {
            StartOfRound sor = StartOfRound.Instance;
            if (sor == null || vid < 0 || vid >= sor.allPlayerScripts.Length) yield break;
            PlayerControllerB v = sor.allPlayerScripts[vid];
            Unity.Netcode.NetworkObject no = null;
            float t0 = Time.time;
            while (Time.time - t0 < 20f)
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm != null && nm.SpawnManager != null && nm.SpawnManager.SpawnedObjects.TryGetValue(netId, out no) && v != null && v.isPlayerDead && (v.deadBody != null || Time.time - t0 > 3f)) break;
                no = null;
                yield return null;
            }
            if (no == null) { Plugin.Log.LogWarning("Mask mimic: the Masked enemy or the body never arrived on this game."); yield break; }
            ApplyMimic(no.GetComponent<MaskedPlayerEnemy>(), v, maskType, outside);
        }

        // The same steps the game takes for a normal mask takeover: the Masked becomes the player, their body is hidden, the spectator view follows it.
        private static void ApplyMimic(MaskedPlayerEnemy m, PlayerControllerB v, int maskType, bool outside)
        {
            try
            {
                if (m == null || v == null) return;
                m.mimickingPlayer = v;
                m.SetSuit(v.currentSuitID);
                m.SetEnemyOutside(outside);
                m.SetMaskType(maskType);
                v.redirectToEnemy = m;
                if (v.deadBody != null) v.deadBody.DeactivateBody(false);
                m.SetVisibilityOfMaskedEnemy();
                Plugin.Log.LogInfo("Mask trap: the Masked now stands in for player " + v.playerClientId + " on this game.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Mask mimic setup failed: " + e.Message); }
        }
    }

    // A player who is wrapped cannot be taken over by a haunted comedy/tragedy mask: the mask comes off and the takeover is cancelled
    // (otherwise the mask hangs in the air and the hidden body wanders off). The game itself strips the mask item's model when it
    // clamps on, so nothing is left lying on the floor; only the floating head mask and the takeover are removed.
    internal static class MaskCancel
    {
        private static readonly Type MaskType = AccessTools.TypeByName("HauntedMaskItem");
        private static readonly FieldInfo HeldBy = MaskType != null ? AccessTools.Field(MaskType, "previousPlayerHeldBy") : null;
        private static readonly FieldInfo Attaching = MaskType != null ? AccessTools.Field(MaskType, "attaching") : null;
        private static readonly FieldInfo Clamped = MaskType != null ? AccessTools.Field(MaskType, "clampedToHead") : null;
        private static readonly FieldInfo HeadMask = MaskType != null ? AccessTools.Field(MaskType, "currentHeadMask") : null;
        private static readonly MethodInfo Cancel = MaskType != null ? AccessTools.Method(MaskType, "CancelAttachToPlayerOnLocalClient") : null;

        private static readonly FieldInfo TypeId = MaskType != null ? AccessTools.Field(MaskType, "maskTypeId") : null;

        // Is a haunted mask attaching to / clamped on this player right now? (checked before Run cancels it)
        internal static bool Detect(PlayerControllerB victim, out int typeId)
        {
            typeId = 0;
            try
            {
                if (MaskType == null || HeldBy == null || victim == null) return false;
                foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(MaskType))
                {
                    if (o == null || HeldBy.GetValue(o) != (object)victim) continue;
                    bool on = (Attaching != null && (bool)Attaching.GetValue(o)) || (Clamped != null && (bool)Clamped.GetValue(o))
                        || (HeadMask != null && HeadMask.GetValue(o) as Transform != null);
                    if (!on) continue;
                    if (TypeId != null) typeId = (int)TypeId.GetValue(o);
                    return true;
                }
            }
            catch (Exception) { }
            return false;
        }

        internal static void Run(PlayerControllerB victim)
        {
            try
            {
                if (MaskType == null || HeldBy == null || Cancel == null || victim == null) return;
                foreach (UnityEngine.Object o in UnityEngine.Object.FindObjectsOfType(MaskType))
                {
                    if (o == null || HeldBy.GetValue(o) != (object)victim) continue;
                    bool on = (Attaching != null && (bool)Attaching.GetValue(o)) || (Clamped != null && (bool)Clamped.GetValue(o))
                        || (HeadMask != null && HeadMask.GetValue(o) as Transform != null);
                    if (!on) continue;
                    Cancel.Invoke(o, null);
                    if (Clamped != null) Clamped.SetValue(o, false);
                    Plugin.Log.LogInfo("Player " + victim.playerClientId + " was wrapped while a mask was taking them over: the takeover is cancelled and the mask comes off.");
                }
            }
            catch (Exception e) { Plugin.Dbg("Mask cancel failed: " + e.Message); }
        }
    }

    // The game logs "Player is not targetable" every time a monster touches a wrapped player, which floods the log.
    // Remove just that one log call (unless verbose logging is on). The rest of the method is untouched.
    [HarmonyPatch(typeof(EnemyAI), nameof(EnemyAI.MeetsStandardPlayerCollisionConditions))]
    internal static class QuietNotTargetablePatch
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> list = new List<CodeInstruction>(instructions);
            try
            {
                if (Plugin.VerboseLogs != null && Plugin.VerboseLogs.Value) return list;
                for (int i = 0; i + 1 < list.Count; i++)
                {
                    if (list[i].opcode == System.Reflection.Emit.OpCodes.Ldstr && (list[i].operand as string) == "Player is not targetable"
                        && list[i + 1].opcode == System.Reflection.Emit.OpCodes.Call)
                    {
                        // keep any jump labels that pointed at the removed load
                        list[i + 1].opcode = System.Reflection.Emit.OpCodes.Nop; list[i + 1].operand = null;
                        list[i].opcode = System.Reflection.Emit.OpCodes.Nop; list[i].operand = null;
                        break;
                    }
                }
            }
            catch (Exception) { }
            return list;
        }
    }

    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Update))]
    internal static class SpiderVenomSlowPatch
    {
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, float[]> last = new System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, float[]>();
        private static bool logged;

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(SandSpiderAI __instance)
        {
            try
            {
                if (__instance == null || !__instance.IsOwner || __instance.isEnemyDead) return;
                float pct = Plugin.VenomSpiderSlowPercent.Value;
                if (pct < 1f || __instance.agent == null || !Cocoon.SpiderVenomActive(__instance)) return;
                float k = 1f - pct / 100f;
                float[] l = last.GetValue(__instance, k0 => new float[2]); // [0] = speed we set, [1] = body speed we set
                if (Mathf.Abs(__instance.agent.speed - l[0]) > 0.001f || l[0] == 0f) { __instance.agent.speed *= k; l[0] = __instance.agent.speed; }
                if (Mathf.Abs(__instance.spiderSpeed - l[1]) > 0.001f || l[1] == 0f) { __instance.spiderSpeed *= k; l[1] = __instance.spiderSpeed; }
                if (!logged) { logged = true; Plugin.Log.LogInfo("Venom working: spider slowed to " + (100f - pct).ToString("0") + "% speed."); }
            }
            catch (Exception) { }
        }
    }

    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Update))]
    internal static class SpiderWebSpreadPatch
    {
        private static void Postfix(SandSpiderAI __instance, ref float ___timeSincePlacingWebTrap)
        {
            try
            {
                if (!__instance.IsOwner || __instance.isEnemyDead || __instance.currentBehaviourStateIndex != 0) return;

                float rate = Plugin.WebPlaceRateMultiplier.Value;
                if (rate > 1f && ___timeSincePlacingWebTrap <= 4f)
                {
                    ___timeSincePlacingWebTrap += Time.deltaTime * (rate - 1f); // the game adds the normal amount itself
                }

                float radius = Plugin.PatrolRadiusMultiplier.Value;
                if (radius > 0f && __instance.patrolHomeBase != null)
                {
                    __instance.patrolHomeBase.searchWidth = 17f * radius;
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("SpiderWebSpreadPatch failed: " + e);
            }
        }
    }

    // Makes a waiting (motionless) spider partly see-through. The game draws the spider with an opaque
    // material that cannot be turned see-through at runtime, so this borrows one of the game's own
    // see-through materials, gives each spider a copy with the spider's own texture, and fades that.
    // If no suitable material exists the effect switches itself off and says so in the log.
    // This is purely visual and runs on every player's own game.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Update))]
    internal static class SpiderFadePatch
    {
        private sealed class FadeState
        {
            public float Opacity = 1f;
            public float StillFor;
            public Vector3 LastPos; public bool HasLast; public float Speed; // for a joiner, which never gets the game's own averageVelocity
            public bool Swapped;
            public Material[] Originals;
            public Material[] Faded;
            public bool Dissolve;
        }

        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, FadeState> States
            = new System.Runtime.CompilerServices.ConditionalWeakTable<SandSpiderAI, FadeState>();

        private static float nextFadeLog;
        private static int fadeSuppressed;

        // One of the see-through materials is no longer valid (destroyed, or built from a destroyed donor):
        // put the spider's own materials back and start again, looking for fresh donors.
        private static void ResetFade(FadeState st, SkinnedMeshRenderer r)
        {
            try { if (st.Originals != null && r != null) r.sharedMaterials = st.Originals; } catch (Exception) { }
            st.Originals = null; st.Faded = null; st.Swapped = false; st.Dissolve = false;
            donor = null; dissolveDonor = null;
        }

        // 1 = faded out, 0 = visible, -1 = this spider is not being faded (fade off or not set up).
        internal static int HiddenState(SandSpiderAI spider)
        {
            FadeState st;
            if (spider == null || !Plugin.WaitingFadeEnabled.Value || !States.TryGetValue(spider, out st)) return -1;
            float target = Mathf.Clamp01(Plugin.WaitingOpacityPercent.Value / 100f);
            return st.Opacity <= target + 0.05f ? 1 : 0;
        }

        private static Material donor;
        private static bool donorSearched;
        private static Material dissolveDonor;
        private static bool dissolveSearched;
        private static readonly Dictionary<Texture, Texture2D> NoisyTextures = new Dictionary<Texture, Texture2D>();

        // The Barber's material has an "alpha cutoff" that the Barber uses to dissolve itself.
        private static Material FindDissolveDonor()
        {
            if (dissolveSearched) return dissolveDonor;
            dissolveSearched = true;
            try
            {
                Material found = null;
                foreach (ClaySurgeonAI barber in Resources.FindObjectsOfTypeAll<ClaySurgeonAI>())
                {
                    if (barber != null && barber.scissorGuyMat != null && barber.scissorGuyMat.HasProperty("_AlphaCutoff")) { found = barber.scissorGuyMat; break; }
                }
                if (found == null)
                {
                    foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
                    {
                        if (m == null || !m.HasProperty("_AlphaCutoff") || !m.HasProperty("_BaseColorMap")) continue;
                        string n = m.name.ToLowerInvariant();
                        if (n.Contains("scissor") || n.Contains("barber") || n.Contains("clay")) { found = m; break; }
                    }
                }
                dissolveDonor = found;
                if (found != null) Plugin.Dbg("Spider dissolve: using the Barber's material '" + found.name + "' (shader " + found.shader.name + ").");
                else Plugin.Log.LogWarning("Spider dissolve: the Barber's material is not loaded, using the smooth fade instead.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Spider dissolve: search failed: " + e);
                dissolveDonor = null;
            }
            return dissolveDonor;
        }

        // Copy of the spider's texture with random speckle in its alpha channel, so the alpha cutoff
        // removes random pixels instead of nothing (the spider's own texture is fully opaque).
        private static Texture2D MakeNoisyTexture(Texture src)
        {
            if (src == null) return null;
            if (NoisyTextures.TryGetValue(src, out Texture2D cached)) return cached;
            Texture2D result = null;
            try
            {
                int w = Mathf.Min(src.width, 1024), h = Mathf.Min(src.height, 1024);
                RenderTexture rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                Graphics.Blit(src, rt);
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = rt;
                result = new Texture2D(w, h, TextureFormat.RGBA32, false);
                result.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                Color32[] px = result.GetPixels32();
                System.Random rng = new System.Random(12345);
                for (int i = 0; i < px.Length; i++) px[i].a = (byte)(rng.Next(0, 256));
                result.SetPixels32(px);
                result.filterMode = FilterMode.Point;
                result.wrapMode = src.wrapMode;
                result.Apply(false, false);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Spider dissolve: could not build the speckle texture: " + e);
                result = null;
            }
            NoisyTextures[src] = result;
            return result;
        }

        // Switches off a material's own light (emission), so a borrowed material cannot make the spider glow.
        private static void NoGlow(Material m)
        {
            try
            {
                if (m == null) return;
                if (m.HasProperty("_EmissiveColor")) m.SetColor("_EmissiveColor", Color.black);
                if (m.HasProperty("_EmissiveColorLDR")) m.SetColor("_EmissiveColorLDR", Color.black);
                if (m.HasProperty("_EmissiveColorMap")) m.SetTexture("_EmissiveColorMap", null);
                if (m.HasProperty("_EmissiveIntensity")) m.SetFloat("_EmissiveIntensity", 0f);
                m.DisableKeyword("_EMISSIVE_COLOR_MAP");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            }
            catch (Exception) { }
        }

        private static bool Glows(Material m)
        {
            try
            {
                if (m.HasProperty("_EmissiveColor")) { Color c = m.GetColor("_EmissiveColor"); if (c.r + c.g + c.b > 0.03f) return true; }
                if (m.HasProperty("_EmissiveColorMap") && m.GetTexture("_EmissiveColorMap") != null) return true;
            }
            catch (Exception) { }
            return false;
        }

        private static Material FindDonor()
        {
            if (donorSearched) return donor;
            donorSearched = true;
            try
            {
                Material best = null;
                int bestKeywords = int.MaxValue;
                foreach (Material m in Resources.FindObjectsOfTypeAll<Material>())
                {
                    if (m == null || m.shader == null || m.shader.name != "HDRP/Lit") continue;
                    if (!m.HasProperty("_SurfaceType") || m.GetFloat("_SurfaceType") < 0.5f) continue; // must be see-through
                    if (!m.HasProperty("_BaseColorMap") || !m.HasProperty("_BaseColor")) continue;
                    if (m.renderQueue < 2900) continue;
                    if (Glows(m)) continue; // prefer a donor that does not light up
                    string[] kw = m.shaderKeywords;
                    bool odd = false;
                    foreach (string k in kw)
                    {
                        if (k.Contains("REFRACTION") || k.Contains("DISTORTION") || k.Contains("ALPHATEST") || k.Contains("DISPLACEMENT") || k.Contains("PIXEL_DISPLACEMENT")) odd = true;
                    }
                    if (odd) continue;
                    if (kw.Length < bestKeywords)
                    {
                        best = m;
                        bestKeywords = kw.Length;
                    }
                }
                donor = best;
                if (donor != null) Plugin.Dbg("Spider fade: using the game's '" + donor.name + "' as the see-through material.");
                else Plugin.Log.LogWarning("Spider fade: the game has no suitable see-through material, so the waiting-spider fade is switched off.");
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Spider fade: material search failed, fade switched off: " + e);
                donor = null;
            }
            return donor;
        }

        private static void Apply(FadeState st, SkinnedMeshRenderer r, float opacity)
        {
            if (opacity >= 0.995f)
            {
                if (st.Swapped)
                {
                    r.sharedMaterials = st.Originals;
                    st.Swapped = false;
                }
                return;
            }
            if (!st.Swapped)
            {
                if (st.Originals == null)
                {
                    st.Originals = r.sharedMaterials;
                    st.Faded = new Material[st.Originals.Length];
                    for (int i = 0; i < st.Originals.Length; i++)
                    {
                        Material orig = st.Originals[i];
                        Texture origTex = (orig != null && orig.HasProperty("_BaseColorMap")) ? orig.GetTexture("_BaseColorMap") : null;
                        Texture2D noisy = (Plugin.WaitingDissolve.Value && FindDissolveDonor() != null) ? MakeNoisyTexture(origTex) : null;
                        if (noisy != null)
                        {
                            Material dm = new Material(dissolveDonor);
                            dm.name = (orig != null ? orig.name : "spider") + " (dissolve)";
                            dm.SetTexture("_BaseColorMap", noisy);
                            dm.SetTextureScale("_BaseColorMap", orig.GetTextureScale("_BaseColorMap"));
                            dm.SetTextureOffset("_BaseColorMap", orig.GetTextureOffset("_BaseColorMap"));
                            if (dm.HasProperty("_BaseColor")) dm.SetColor("_BaseColor", Color.white);
                            if (dm.HasProperty("_AlphaCutoffEnable")) dm.SetFloat("_AlphaCutoffEnable", 1f);
                            NoGlow(dm);
                            dm.EnableKeyword("_ALPHATEST_ON");
                            st.Faded[i] = dm;
                            st.Dissolve = true;
                            continue;
                        }
                        Material copy = new Material(donor);
                        copy.name = (orig != null ? orig.name : "spider") + " (faded)";
                        NoGlow(copy); // the donor (e.g. the door code) glowed bright yellow; the copy must not
                        if (orig != null && orig.HasProperty("_BaseColorMap"))
                        {
                            copy.SetTexture("_BaseColorMap", orig.GetTexture("_BaseColorMap"));
                            copy.SetTextureScale("_BaseColorMap", orig.GetTextureScale("_BaseColorMap"));
                            copy.SetTextureOffset("_BaseColorMap", orig.GetTextureOffset("_BaseColorMap"));
                        }
                        st.Faded[i] = copy;
                    }
                }
                r.sharedMaterials = st.Faded;
                st.Swapped = true;
            }
            for (int i = 0; i < st.Faded.Length; i++)
            {
                if (st.Faded[i] == null) { ResetFade(st, r); return; }
            }
            for (int i = 0; i < st.Faded.Length; i++)
            {
                if (st.Faded[i].name.EndsWith("(dissolve)"))
                {
                    st.Faded[i].SetFloat("_AlphaCutoff", Mathf.Clamp(1f - opacity, 0f, 0.99f));
                    continue;
                }
                Material orig = st.Originals[i];
                Color c = (orig != null && orig.HasProperty("_BaseColor")) ? orig.GetColor("_BaseColor") : Color.white;
                c.a = opacity;
                st.Faded[i].SetColor("_BaseColor", c);
            }
        }

        private static void Postfix(SandSpiderAI __instance, Vector3 ___averageVelocity, DeadBodyInfo ___currentlyHeldBody, bool ___spoolingPlayerBody)
        {
            try
            {
                if (!Plugin.WaitingFadeEnabled.Value && !States.TryGetValue(__instance, out _) && Ceiling.ForcedOpacity(__instance) < 0f) return;
                SkinnedMeshRenderer body = __instance.spiderNormalMesh;
                if (body == null) return;
                if (FindDonor() == null) return;

                FadeState st = States.GetOrCreateValue(__instance);
                float forced = Ceiling.ForcedOpacity(__instance);
                if (forced >= 0f) { st.Opacity = forced; Apply(st, body, forced); return; }

                // "Waiting": motionless for a moment, and not chasing, carrying or wrapping anyone.
                // The game only works out averageVelocity on the spider's owner, so on a joiner's game it stays zero and a
                // walking spider looked "motionless" (and dissolved) all the time. There, measure how far the body really moves.
                float moving = ___averageVelocity.magnitude;
                bool remoteStill = false;
                if (!__instance.IsOwner && __instance.meshContainer != null)
                {
                    Vector3 pnow = __instance.meshContainer.position;
                    float dtm = Mathf.Max(Time.deltaTime, 0.0001f);
                    float inst = st.HasLast ? (pnow - st.LastPos).magnitude / dtm : 0f;
                    st.LastPos = pnow; st.HasLast = true;
                    st.Speed = Mathf.Lerp(st.Speed, inst, Mathf.Clamp01(8f * Time.deltaTime));
                    remoteStill = st.Speed <= 0.15f;
                }
                bool still = !__instance.isEnemyDead
                    && !Trapdoor.Applies(__instance) && !TrapdoorGrip.Gripping(__instance) && Trapdoor.DepthOf(__instance) <= 0.01f // trapdoor spiders hide underground instead
                    && __instance.currentBehaviourStateIndex != 2
                    && ___currentlyHeldBody == null
                    && !___spoolingPlayerBody
                    && (__instance.IsOwner ? moving <= 0.001f : remoteStill);
                st.StillFor = still ? st.StillFor + Time.deltaTime : 0f;

                float target = 1f;
                if (Plugin.WaitingFadeEnabled.Value && st.StillFor > 1.5f)
                {
                    target = Mathf.Clamp01(Plugin.WaitingOpacityPercent.Value / 100f);
                    PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                    float reveal = Plugin.WaitingRevealMeters.Value;
                    if (me != null && reveal > 0f && Vector3.Distance(me.transform.position, __instance.transform.position) < reveal) target = 1f;
                }

                float fadeSeconds = Mathf.Max(0.1f, Plugin.WaitingFadeSeconds.Value);
                float perSecond = (1f - Mathf.Clamp01(Plugin.WaitingOpacityPercent.Value / 100f)) / fadeSeconds;
                if (perSecond < 0.05f) perSecond = 0.05f;
                float step = (target < st.Opacity ? perSecond : perSecond * 4f) * Time.deltaTime;
                st.Opacity = Mathf.MoveTowards(st.Opacity, target, step);
                Apply(st, body, st.Opacity);
            }
            catch (Exception e)
            {
                // This runs every frame, so say it once in a while, not every time.
                fadeSuppressed++;
                if (Time.time >= nextFadeLog)
                {
                    nextFadeLog = Time.time + 10f;
                    Plugin.Log.LogError("SpiderFadePatch failed (" + fadeSuppressed + " times since the last report): " + e.GetType().Name + ": " + e.Message);
                    fadeSuppressed = 0;
                }
                try
                {
                    FadeState bad;
                    if (States.TryGetValue(__instance, out bad)) ResetFade(bad, __instance.spiderNormalMesh);
                }
                catch (Exception) { }
            }
        }
    }

    // On other players' games the "wrap it" and "hang it" messages can arrive before that game has
    // finished handing the spider the body (the game then logs "could not be found" and skips the
    // wrap or hang, so the victim never gets hung up). If the body is not there yet, wait for it.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.SpiderTurnBodyIntoWebClientRpc))]
    internal static class SpiderWrapRpcPatch
    {
        private static bool Prefix(SandSpiderAI __instance, DeadBodyInfo ___currentlyHeldBody)
        {
            try
            {
                if (__instance.IsOwner || ___currentlyHeldBody != null) return true;
                CocoonRunner.Run(Cocoon.WrapWhenReady(__instance));
                return false;
            }
            catch (Exception)
            {
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.SpiderHangBodyClientRpc))]
    internal static class SpiderHangRpcPatch
    {
        private static bool Prefix(SandSpiderAI __instance, DeadBodyInfo ___currentlyHeldBody)
        {
            try
            {
                if (__instance.IsOwner || ___currentlyHeldBody != null) return true;
                CocoonRunner.Run(Cocoon.HangWhenReady(__instance));
                return false;
            }
            catch (Exception)
            {
                return true;
            }
        }
    }
}
