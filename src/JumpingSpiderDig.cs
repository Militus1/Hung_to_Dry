// The shovel lesson: once the named jumping spider has seen the crew dig players out of a trapdoor burrow, it digs too. It learns it in
// SpiderSchool (JumpingSpiderSchool.cs: same counting, save, tip and moons), with or without Injury Overhaul. Slower than a player, one victim at
// a time, only the living, only outdoors. The host decides everything; every game draws the dust and the pawing legs from its message.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderDig
    {
        internal const string Name = "HungToDry.JumpingSpiderDig";

        internal static ConfigEntry<bool> Learns, KnowsAlready;
        internal static float Hear = 25f;       // m: how far off he notices someone has been dragged under
        internal static float Takes = 2f;       // his dig takes this many times DigOutSeconds

        internal static void Bind(ConfigFile c)
        {
            Learns = c.Bind("Jumping", "PetLearnsDigging", true,
                "The named jumping spider can learn to dig. Host's setting.");
            KnowsAlready = c.Bind("Jumping", "PetDigKnowsAlready", false,
                "The named jumping spider can dig from the start. Off: it has to learn it. Host's setting.");
        }

        private static bool On { get { return Learns == null || Learns.Value; } }
        internal static bool Knows { get { return On && ((KnowsAlready != null && KnowsAlready.Value) || SpiderSchool.Knows(SpiderSchool.Dig)); } }

        // host, just before a hand rescue frees 'victim' (Plugin.cs, CocoonNet.Broadcast): if it was a dig and he saw who did it, count it
        internal static void Rescue(int victim)
        {
            try
            {
                CocoonState s;
                StartOfRound round = StartOfRound.Instance;
                if (round == null || !On || Knows || !SpiderPet.Named || !Cocoon.ActiveStates.TryGetValue(victim, out s) || !s.Buried) return;
                PlayerControllerB digger = null;
                float best = 4.5f;      // (the dig prompt reaches 3 m)
                foreach (PlayerControllerB p in round.allPlayerScripts)
                {
                    if (p == null || p == s.Player || !p.isPlayerControlled || p.isPlayerDead) continue;
                    float d = Vector3.Distance(p.transform.position, s.DigSpot);
                    if (d < best) { best = d; digger = p; }
                }
                if (digger == null) return;         // nobody at the hole: he dug it himself, or something else ended it
                SpiderSchool.SawDig(digger);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-DIG] could not count a rescue: " + e.Message); }
        }

        internal static List<string> PageLines()
        {
            if (!On) return null;
            var lines = new List<string>();
            if (SpiderPet.Named && Knows) lines.Add("Digging out burrows");
            return lines;
        }

        internal static void OnMessage(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost || sender != NetworkManager.ServerClientId) return;
                ulong id; Vector3 spot;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out spot);
                JumpingSpiderAI a = JumpingSpiderAI.Find(id);
                if (a != null) a.ShowDigging(spot);
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-DIG] message failed: " + e.Message); }
        }

        // host: one scrape, on every game
        internal static void Scrape(JumpingSpiderAI a, Vector3 spot)
        {
            a.ShowDigging(spot);
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2 || nm.CustomMessagingManager == null) return;
                using (var w = new FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(a.NetworkObjectId); w.WriteValueSafe(spot);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-DIG] message not sent: " + e.Message); }
        }
    }

    public partial class JumpingSpiderAI
    {
        private const float DigReach = 1.3f, DigScrapeEvery = 0.6f, DigGiveUp = 20f;
        private int digFor = -1;                // host: the victim's slot
        private float digDone, digSince, digSeen, digScrapeAt, digLook;
        private readonly Dictionary<int, float> digNotBefore = new Dictionary<int, float>();

        internal void ShowDigging(Vector3 spot)
        {
            if (life != null) life.DigUntil = Time.time + DigScrapeEvery + 0.2f;
            Trapdoor.Puff(spot);
        }

        // is this someone he can dig for?
        private bool DigVictim(int slot, out CocoonState s)
        {
            return Cocoon.ActiveStates.TryGetValue(slot, out s) && s.Buried && s.Hung && s.Player != null && !s.Player.isPlayerDead
                && Vector3.Distance(transform.position, s.DigSpot) <= SpiderDig.Hear * SpiderManners.DigHear;
        }

        private bool DigAllowed()
        {
            StartOfRound r = StartOfRound.Instance;
            return SpiderPet.Is(this) && SpiderDig.Knows && r != null && r.shipHasLanded && !r.shipIsLeaving && !isEnemyDead && !stowed && !Recalled && isOutside
                && mood == Mood.Calm && !(stunNormalizedTimer > 0f) && medicFor == null && medicBoss == null && rescueFor == null && foe == null
                && !Stowaway.Taken && agent != null && agent.enabled && agent.isOnNavMesh;
        }

        private void DigStop(string why)
        {
            if (digFor < 0) return;
            Plugin.Dbg("[HTD-DIG] " + SpiderPet.Name + " stops digging for player " + digFor + " (" + why + ").");
            digNotBefore[digFor] = Time.time + 10f;
            digFor = -1;
        }

        // host, twice a second at most: picks the nearest victim he can get to. True = he has set off for one.
        private bool DigLookForVictim()
        {
            if (Time.time < digLook) return false;
            digLook = Time.time + 0.5f;
            if (!DigAllowed()) return false;
            float best = float.MaxValue;
            foreach (int slot in Cocoon.ActiveStates.Keys)
            {
                CocoonState s;
                float not;
                if (!DigVictim(slot, out s) || (digNotBefore.TryGetValue(slot, out not) && Time.time < not)) continue;
                float d = Vector3.Distance(transform.position, s.DigSpot);
                if (d < best && SetDestinationToPosition(s.DigSpot, true)) { best = d; digFor = slot; }
            }
            if (digFor < 0) return false;
            digDone = 0f; digSince = Time.time;
            if (fetchStep != FetchStep.None || SpiderFetch.Carrying(this)) FetchStop("someone is buried", true);
            TripStop("someone is buried");
            Plugin.Dbg("[HTD-DIG] " + SpiderPet.Name + " runs to dig out player " + digFor + " (" + best.ToString("0.0") + " m).");
            return true;
        }

        // Host, every frame, before the medic: someone dragged under comes first. True = the dig has dealt with this frame.
        private bool DigUpdate()
        {
            if (digFor >= 0 && Time.time - digSeen > 1f) DigStop("he was busy");     // something higher up had him
            digSeen = Time.time;
            if (digFor < 0 && !DigLookForVictim()) return false;
            CocoonState s;
            if (!DigVictim(digFor, out s)) { DigStop("nothing left to dig"); return false; }
            if (!DigAllowed()) { DigStop("something else came up"); return false; }
            if (Flat(transform.position, s.DigSpot) > DigReach)
            {
                if (Time.time - digSince > DigGiveUp) { DigStop("could not get there"); return false; }
                return true;
            }
            digSince = Time.time;
            Vector3 to = s.DigSpot - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 360f * Time.deltaTime);
            if (Time.time >= digScrapeAt) { digScrapeAt = Time.time + DigScrapeEvery; SpiderDig.Scrape(this, s.DigSpot); }
            digDone += Time.deltaTime;
            if (digDone < Mathf.Max(0.5f, Plugin.DigOutSeconds.Value) * SpiderDig.Takes * SpiderManners.DigTakes) return true;
            int victim = digFor;
            digFor = -1;
            digNotBefore[victim] = Time.time + 30f;     // (a Masked may burst out instead and leave them down there)
            SpiderManners.Did("dig");
            Plugin.Log.LogInfo("[HTD-DIG] " + SpiderPet.Name + " dug out player " + victim + ".");
            CocoonNet.RequestRelease(victim, true);
            return true;
        }

        // Host, from the AI interval: running to the hole, then standing on it.
        private bool DigInterval()
        {
            CocoonState s;
            if (digFor < 0 || mood != Mood.Calm || !Cocoon.ActiveStates.TryGetValue(digFor, out s)) return false;
            watching = null; moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            if (Flat(transform.position, s.DigSpot) <= DigReach) { agent.speed = 0f; agent.velocity = Vector3.zero; if (agent.hasPath) agent.ResetPath(); }
            else { agent.speed = SpiderPet.RecallSpeed; SetDestinationToPosition(s.DigSpot, false); }
            base.DoAIInterval();
            return true;
        }
    }
}
