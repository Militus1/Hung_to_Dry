using System;
using System.Collections;
using System.Collections.Generic;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    // The player's side of the tarantula's leg flick (TarantulaAI.Flick.cs): they are knocked flying as a ragdoll and get up where
    // they come down. The ragdoll is the mod's own cocoon state (the stand-in body, locked input, the camera that follows it) with
    // the body given a speed.
    //
    //   Hit (host to all)  -> the victim's own game hurts them; dead, and the game throws the corpse itself
    //   Fly (victim)       -> every game makes the stand-in and throws it
    //   Land (victim)      -> once their own body has come to rest, they are put there and stood up
    internal static class TarantulaFlick
    {
        internal static float ThrowSpeed = 16f, ThrowUp = 35f;      // m/s and degrees: about 10 m on flat ground (measured; 14 gave 8, 9 gave under 4)
        internal static int Damage = 20;
        private const float AfterImmune = 2f;                       // no spider takes them again while they find their feet
        private const float MinAir = 0.6f, RestSpeed = 1.2f, RestFor = 0.3f, MaxAir = 4f;
        private const float GiveUp = 8f;                            // no word from their game: stand them up anyway
        private const float Crouched = 0.6f;
        private const string Name = "HungToDry.TarFlick";

        private enum Kind : byte { Hit, Fly, Land }

        private sealed class Flight
        {
            public PlayerControllerB Player;
            public CocoonState State;
            public float At, StillSince = -1f;
            public Vector3 From, Last;
            public bool Landing;
        }

        private static readonly Dictionary<int, Flight> Flights = new Dictionary<int, Flight>();

        // Host: the spider's legs have caught this player.
        internal static void Knock(PlayerControllerB victim, Vector3 away)
        {
            if (!Net.IsHost || victim == null) return;
            float up = ThrowUp * Mathf.Deg2Rad;
            away.y = 0f;
            Send(Kind.Hit, (int)victim.playerClientId, away.normalized * (ThrowSpeed * Mathf.Cos(up)) + Vector3.up * (ThrowSpeed * Mathf.Sin(up)));
        }

        private static void Apply(Kind kind, int id, Vector3 value)
        {
            PlayerControllerB p = Net.Player(id);
            if (p == null) return;
            switch (kind)
            {
                case Kind.Hit: Hit(p, value); break;
                case Kind.Fly: Fly(p, value); break;
                default: Land(p, value); break;
            }
        }

        // Only the victim's own game can hurt them.
        private static void Hit(PlayerControllerB p, Vector3 speed)
        {
            if (!Cocoon.IsLocal(p) || p.isPlayerDead || Cocoon.IsCocooned(p) || Cocoon.IsVenomed(p)) return;
            p.DamagePlayer(Damage, causeOfDeath: CauseOfDeath.Mauling, force: speed);
            Plugin.Log.LogInfo("[TAFLICK] player " + p.playerClientId + " hit (health " + p.health + (p.isPlayerDead ? ", dead" : "") + ").");
            if (!p.isPlayerDead) Send(Kind.Fly, (int)p.playerClientId, speed);
        }

        private static void Fly(PlayerControllerB p, Vector3 speed)
        {
            int id = (int)p.playerClientId;
            Vector3 from = p.transform.position;
            if (Cocoon.IsCocooned(p)) return;
            Cocoon.Begin(p, null);
            CocoonState state;
            if (!Cocoon.ActiveStates.TryGetValue(id, out state) || state.StandIn == null) return;
            state.Flick = true;
            state.Catcher = "tarantula_flick";
            state.MaskTrap = false;
            foreach (Rigidbody part in state.StandIn.GetComponentsInChildren<Rigidbody>())
                part.velocity = speed;
            HungToDry.HungToDryAPI.Tarantula.Note(HungToDry.HungToDryAPI.Tarantula.Bite.Flicked, p);
            Flights[id] = new Flight { Player = p, State = state, At = Time.time, From = from, Last = from };
            Plugin.Log.LogInfo("[TAFLICK] player " + id + " thrown at " + speed.magnitude.ToString("0.0") + " m/s.");
        }

        private static void Land(PlayerControllerB p, Vector3 spot)
        {
            int id = (int)p.playerClientId;
            Flight f;
            if (!Flights.TryGetValue(id, out f)) return;
            Flights.Remove(id);
            CocoonState now;
            if (!Cocoon.ActiveStates.TryGetValue(id, out now) || now != f.State) return;     // something else ended it
            bool local = Cocoon.IsLocal(p);
            float drop = f.From.y - spot.y;
            if (local)
            {
                p.TeleportPlayer(spot);
                p.ResetFallGravity();
                p.externalForceAutoFade = Vector3.zero;
            }
            else
            {
                p.transform.position = spot;                        // else they are seen sliding there from where they were hit
                p.serverPlayerPosition = p.transform.localPosition;
            }
            Cocoon.End(id);
            Cocoon.FlickImmunity(id, AfterImmune);
            if (local)
            {
                int hurt = FallDamage(drop);
                if (hurt > 0) p.DamagePlayer(hurt, causeOfDeath: CauseOfDeath.Gravity, fallDamage: true);
                if (!p.isPlayerDead) CocoonRunner.Run(GetUp(p));
            }
            Plugin.Log.LogInfo("[TAFLICK] player " + id + " lands " + Vector3.Distance(f.From, spot).ToString("0.0") + " m from where they were hit.");
        }

        // The game's own fall damage, by how far down they came (its speed bands at 38 m/s2 of fall).
        private static int FallDamage(float drop)
        {
            if (drop > 31f) return 100;
            if (drop > 26.5f) return 80;
            if (drop > 21f) return 50;
            if (drop > 19f) return 30;
            return 0;
        }

        // The game has no lying-to-standing animation: they come up out of a crouch.
        private static IEnumerator GetUp(PlayerControllerB p)
        {
            p.Crouch(true);
            yield return new WaitForSeconds(Crouched);
            if (p != null && !p.isPlayerDead && p.isCrouching) p.Crouch(false);
        }

        // Every game, every frame.
        internal static void Tick()
        {
            if (Flights.Count == 0) return;
            NetworkManager nm = NetworkManager.Singleton;
            StartOfRound sor = StartOfRound.Instance;
            if (nm == null || !nm.IsListening || sor == null) { Flights.Clear(); return; }
            foreach (int id in new List<int>(Flights.Keys))
            {
                Flight f = Flights[id];
                PlayerControllerB p = f.Player;
                CocoonState now;
                if (p == null || p.isPlayerDead || !p.isPlayerControlled || sor.inShipPhase || !Cocoon.ActiveStates.TryGetValue(id, out now) || now != f.State)
                {
                    Flights.Remove(id);
                    if (Cocoon.ActiveStates.TryGetValue(id, out now) && now == f.State) Cocoon.End(id);
                    continue;
                }
                float age = Time.time - f.At;
                if (age > GiveUp) { Land(p, p.transform.position); continue; }
                if (!Cocoon.IsLocal(p) || f.Landing) continue;

                DeadBodyInfo body = f.State.StandIn;
                if (body == null || body.bodyParts == null || body.bodyParts.Length <= 5) continue;
                Vector3 hips = body.bodyParts[5].transform.position;
                float speed = Time.deltaTime > 0f ? (hips - f.Last).magnitude / Time.deltaTime : 0f;
                f.Last = hips;
                if (speed > RestSpeed) f.StillSince = -1f;
                else if (f.StillSince < 0f) f.StillSince = Time.time;
                bool rest = age > MinAir && f.StillSince >= 0f && Time.time - f.StillSince > RestFor;
                if (!rest && age < MaxAir) continue;
                f.Landing = true;
                // the ground under the body; none (a pit, or off the map) and they are put where the body is, for the game to deal with
                RaycastHit ground;
                Vector3 spot = Physics.Raycast(hips + Vector3.up * 0.5f, Vector3.down, out ground, 3f, sor.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)
                    ? ground.point + Vector3.up * 0.1f : hips;
                Send(Kind.Land, id, spot);
            }
        }

        // ---- network ----

        private static void Send(Kind kind, int id, Vector3 value)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null) return;
            using (FastBufferWriter w = new FastBufferWriter(32, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe((byte)kind);
                w.WriteValueSafe((byte)id);
                w.WriteValueSafe(value);
                if (!nm.IsServer) nm.CustomMessagingManager.SendNamedMessage(Name, NetworkManager.ServerClientId, w);
                else nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
            }
            if (nm.IsServer) Apply(kind, id, value);        // the host does not receive its own broadcast
        }

        internal static void Register(CustomMessagingManager mm)
        {
            Flights.Clear();
            mm.RegisterNamedMessageHandler(Name, OnMessage);
        }

        private static void OnMessage(ulong sender, FastBufferReader r)
        {
            try
            {
                byte raw, id; Vector3 value;
                r.ReadValueSafe(out raw); r.ReadValueSafe(out id); r.ReadValueSafe(out value);
                Kind kind = (Kind)raw;
                if (Net.JoinerToHost(sender))
                {
                    // a joiner may only speak for their own flight
                    PlayerControllerB p = Net.Player(id);
                    if (p != null && p.actualClientId == sender && kind != Kind.Hit) Send(kind, id, value);
                    return;
                }
                if (!Net.IsHost) Apply(kind, id, value);
            }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E083] [TAFLICK] message failed: " + e); }
        }
    }

    internal partial class CocoonState
    {
        public bool Flick;  // knocked flying by a tarantula: no web, hang, struggle or failsafe (TarantulaFlick owns it)
    }

    internal static partial class Cocoon
    {
        // Instead of the long immunity a release from a cocoon gives.
        internal static void FlickImmunity(int id, float seconds)
        {
            ImmuneUntil[id] = Time.time + seconds;
        }
    }
}
