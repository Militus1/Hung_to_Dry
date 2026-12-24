using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    // Who the tarantula picks on (Matthew, 18 Dec 2026): a player on their own is fair game, a group is not (it slinks away from them),
    // and a player with a weapon in their hands makes it rear up in the threat pose instead of attacking. Owner only. [TAILONER] in the log.
    public partial class TarantulaAI
    {
        private const float WaryFor = 30f, FrozenGiveUp = 5f, CloseCharge = 10f, SlinkStep = 8f;
        private static readonly Dictionary<ulong, float> waryUntil = new Dictionary<ulong, float>();   // (shared by every tarantula)
        private float frozeSince = -1f, slinkUntil = -1f, slinkLogAt;
        private PlayerControllerB threatFace;   // who it is posing at: it turns to face them (Matthew, 18 Dec 2026)

        // Hotfix 1.23.1: a player who hits it is no longer "just holding a weapon": for ProvokedFor seconds the weapon fear skips them,
        // so it fights back instead of posing at someone who is beating on it. [TAILONER] "provoked" in the log.
        private const float ProvokedFor = 30f;
        private static readonly Dictionary<ulong, float> provokedUntil = new Dictionary<ulong, float>();

        private static bool Provoked(PlayerControllerB p)
        {
            float until;
            return p != null && provokedUntil.TryGetValue(p.playerClientId, out until) && Time.time < until;
        }

        // Owner, when a player hits it: drop the pose and the wariness for them so it can attack them.
        private void Provoke(PlayerControllerB p)
        {
            if (p == null) return;
            provokedUntil[p.playerClientId] = Time.time + ProvokedFor;
            waryUntil.Remove(p.playerClientId);
            sparedUntil.Remove(p.playerClientId);
            if (Phase == Attack.Threat) standUntil = 0f;
            Plugin.Log.LogInfo("[TAILONER] player " + p.playerClientId + " hit it: provoked, it stops posing and fights back for " + ProvokedFor.ToString("0") + " s.");
        }

        internal static bool Armed(PlayerControllerB p)
        {
            return p != null && p.isHoldingObject && p.currentlyHeldObjectServer != null && p.currentlyHeldObjectServer.itemProperties.isDefensiveWeapon;
        }

        // Is anyone else (alive, not cocooned) within TarantulaGroupRadius of them? Someone aboard the ship counts like anyone.
        internal static bool Grouped(PlayerControllerB p)
        {
            float radius = Plugin.TarantulaGroupRadius.Value;
            foreach (PlayerControllerB o in StartOfRound.Instance.allPlayerScripts)
            {
                if (o == null || o == p || !o.isPlayerControlled || o.isPlayerDead || Cocoon.IsCocooned(o)) continue;
                if (Vector3.Distance(o.transform.position, p.transform.position) <= radius) return true;
            }
            return false;
        }

        // May it go after them? Not while it is wary of them (it saw their weapon, or they kept watching it), and, with TarantulaLonersOnly, not in a group.
        internal static bool Fair(PlayerControllerB p)
        {
            if (Provoked(p)) return true;   // Matthew, 21 Dec: whoever has hit it is fair game, group or not, wary or not
            float until;
            if (waryUntil.TryGetValue(p.playerClientId, out until) && Time.time < until) return false;
            return !Plugin.TarantulaLonersOnly.Value || !Grouped(p) || Bold(p);
        }

        // Matthew, 18 Dec 2026: the later in the day, the less likely it is to back off from a group. Boldness is 0 before the hunt hour
        // and climbs to TarantulaLateBoldness at the end of the day. It rolls once per player per BoldHold seconds, so it does not flip every look.
        private const float BoldHold = 20f;
        private static readonly Dictionary<ulong, float> groupBoldUntil = new Dictionary<ulong, float>();
        private static readonly Dictionary<ulong, bool> groupBoldNow = new Dictionary<ulong, bool>();

        internal static float Boldness()
        {
            TimeOfDay t = TimeOfDay.Instance;
            if (t == null) return 0f;
            float hour = t.normalizedTimeOfDay * t.numberOfHours + 6f, from = Plugin.TarantulaHuntHour.Value;
            if (from >= 24f || hour <= from) return 0f;
            return Mathf.Clamp01((hour - from) / (24f - from)) * Plugin.TarantulaLateBoldness.Value;
        }

        private static bool Bold(PlayerControllerB p)
        {
            ulong id = p.playerClientId; float until; bool bold;
            if (groupBoldUntil.TryGetValue(id, out until) && Time.time < until && groupBoldNow.TryGetValue(id, out bold)) return bold;
            float chance = Boldness();
            bold = Random.value < chance;
            groupBoldUntil[id] = Time.time + BoldHold; groupBoldNow[id] = bold;
            if (chance > 0f) Plugin.Log.LogInfo("[TAILONER] player " + id + " is in a group: " + (bold ? "it is bold enough to go for them anyway" : "it keeps away") + " (boldness " + chance.ToString("0.00") + ").");
            return bold;
        }

        private static void Wary(PlayerControllerB p, string why)
        {
            float was;
            if (!waryUntil.TryGetValue(p.playerClientId, out was) || Time.time >= was) Plugin.Log.LogInfo("[TAILONER] wary of player " + p.playerClientId + " (" + why + ") for " + WaryFor.ToString("0") + " s.");
            waryUntil[p.playerClientId] = Time.time + WaryFor;
        }

        private static void WaryOfWeapon(PlayerControllerB p) { Wary(p, "holding " + p.currentlyHeldObjectServer.itemProperties.itemName); }

        // Is this armed player close enough to scare it? (Called by the burrow look-out, which has already checked what it can see.)
        private static bool Menacing(PlayerControllerB p, float d)
        {
            return Plugin.TarantulaWeaponFear.Value && Armed(p) && !Provoked(p) && d <= Plugin.TarantulaWeaponRange.Value;
        }

        // Owner: an armed player close by with a clear line to it (whichever way it faces).
        private PlayerControllerB Menaced()
        {
            if (!Plugin.TarantulaWeaponFear.Value) return null;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!TarantulaHunt.Prey(this, p) || !Armed(p) || Provoked(p)) continue;
                float d = Vector3.Distance(p.transform.position, transform.position);
                if (d <= Plugin.TarantulaWeaponRange.Value && InSight(p)) { WaryOfWeapon(p); return p; }
            }
            return null;
        }

        // Owner, out hunting: it rears up in the threat pose where it stands.
        private void BeginThreat(PlayerControllerB p)
        {
            hasGoal = false; speedNow = 0f; CancelFeel(); alert = 0f; standUntil = Time.time + StandFor; threatFace = p;
            SetPhase(Attack.Threat);
            Plugin.Log.LogInfo("[TAILONER] player " + p.playerClientId + " has a weapon out: it rears up and hisses.");
        }

        // Owner, every frame while it poses: turn to the player it is posing at (out in the open; sitting in its burrow mouth it already faces out).
        private void FaceThreat(float dt)
        {
            if (Phase != Attack.Threat || threatFace == null || threatFace.isPlayerDead || sitW > 0.5f) return;
            FaceTo(Flat(threatFace.transform.position - transform.position), dt);
        }

        // Owner: it will not go for this player (a group, or one it is wary of): it moves off away from them, low to the ground.
        private void Slink(PlayerControllerB from)
        {
            Vector3 away = Flat(transform.position - from.transform.position);
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            target = null; slinkUntil = Time.time + 1f;
            GoTo(transform.position + away.normalized * SlinkStep, Gait.Walk);
            if (Time.time >= slinkLogAt) { slinkLogAt = Time.time + 5f; Plugin.Log.LogInfo("[TAILONER] player " + from.playerClientId + " is not fair game (" + (Grouped(from) ? "in a group" : "it is wary of them") + "): it slinks away."); }
        }
    }
}
