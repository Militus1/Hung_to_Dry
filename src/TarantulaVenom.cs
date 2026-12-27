using System;
using System.Collections;
using System.Collections.Generic;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    // The player's side of the tarantula's bite. The spider side calls Bite, StartHold and Release on the host; everything
    // else (stagger, collapse, the burrow timer, pull-out, being eaten) runs here and is sent to every game.
    //
    //   Bitten (4 s stagger) -> Down (collapsed, no web) -> Held (burrow mouth, 60 s) -> eaten
    //                              \______________________________\-> Freed (spider let go) -> Pulled (crewmate) -> up 5 s later
    //
    // The collapse is the mod's own cocoon state with CocoonState.Venom set, so input lock, camera and "monsters leave a
    // cocooned player alone" all apply, and none of the web, hang or struggle code does.
    internal static partial class TarantulaVenom
    {
        private const float StaggerSeconds = 4f;
        // How long it holds them at the burrow mouth before it eats them (Militus, 16 Dec 2026): 60 s with company, 30 s when the player is
        // alone in the game, so a solo player is not left waiting for ages. Both are settings.
        private static float BurrowSeconds
        {
            get
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                bool solo = nm != null && nm.ConnectedClientsIds.Count <= 1;
                return solo ? Plugin.TarantulaHoldSolo.Value : Plugin.TarantulaHoldSeconds.Value;
            }
        }
        private const float GetUpSeconds = 5f;
        private const float UnheldSeconds = 45f;      // collapsed, but the spider never brought them to its burrow: it has let go
        private const float SelfRecoverSeconds = 30f; // let go and nobody pulls them out (or nobody is left to): they come round
        private const float PullOut = 1.5f;           // how far out of the burrow mouth a pull moves them
        private const string Name = "HungToDry.TarVenom";

        private enum Kind : byte { Bitten, Down, Held, Freed, Pull, Pulled, Up, Eaten, Grip, Help, Reprieve }

        private sealed class Victim
        {
            public PlayerControllerB Player;
            public Kind Stage;
            public float At;          // when this stage began, on this game's clock
            public bool LetGo;        // the spider let go while they were still staggering
            public bool Held;         // they have been in a burrow mouth
            public Vector3 Mouth, Face;
            public float Grip, HelpAt = -10f;   // the tug of war (TarantulaTug.cs)
            public bool Reprieved;
        }

        private static readonly Dictionary<int, Victim> Victims = new Dictionary<int, Victim>();

        // Host only: the bite is over for this player (eaten, pulled out, dead, gone, or the round ended).
        internal static event Action<PlayerControllerB> Ended;

        // Every game: the timer ran out and this player is being eaten now.
        internal static event Action<PlayerControllerB> Chomped;
        private const int HeadlessBody = 1; // the game's ragdoll with its head gone (what the Ghost Girl's kill leaves)

        // ---- what the spider side calls ----

        internal static bool Bite(PlayerControllerB v)
        {
            if (!Net.IsHost || v == null || v.isPlayerDead || !v.isPlayerControlled) return false;
            if (Busy(v) || Cocoon.IsCocooned(v) || Cocoon.IsVenomed(v) || Cocoon.IsImmune(v)) return false;
            Send(Kind.Bitten, (int)v.playerClientId, Vector3.zero, Vector3.zero);
            return true;
        }

        internal static bool Busy(PlayerControllerB v) { return Find(v) != null; }

        // Bitten and still staggering (not yet down): the spider that bit them is slowed by TarantulaVenomSlowPercent meanwhile (TarantulaAI.Move).
        internal static bool Staggering(PlayerControllerB v) { Victim s = Find(v); return s != null && s.Stage == Kind.Bitten; }
        internal static bool Bitten(int id) { Victim s; return Victims.TryGetValue(id, out s) && s.Stage == Kind.Bitten; }
        // Host: the antidote. Stands them up for everyone while they are still staggering (nobody has collapsed, so there is nothing to lift).
        internal static void Cure(int id) { if (Net.IsHost && Bitten(id)) Send(Kind.Up, id, Vector3.zero, Vector3.zero); }

        // Collapsed and draggable: v.deadBody is the body.
        internal static bool Down(PlayerControllerB v)
        {
            Victim s = Find(v);
            return s != null && s.Stage != Kind.Bitten && v.deadBody != null;
        }

        internal static void StartHold(PlayerControllerB v, Vector3 burrowPos, Vector3 faceDir)
        {
            Victim s = Find(v);
            if (Net.IsHost && s != null && s.Stage == Kind.Down) Send(Kind.Held, (int)v.playerClientId, burrowPos, faceDir);
        }

        internal static void Release(PlayerControllerB v)
        {
            Victim s = Find(v);
            if (!Net.IsHost || s == null) return;
            if (s.Stage == Kind.Bitten) s.LetGo = true; // the venom is in them: they still collapse, then lie free
            else if (s.Stage == Kind.Down || s.Stage == Kind.Held) Send(Kind.Freed, (int)v.playerClientId, Vector3.zero, Vector3.zero);
        }

        // Host, every frame the spider has them in its mouth: the give-up clock (UnheldSeconds) only runs while nobody carries them.
        internal static void Carried(int id)
        {
            Victim s;
            if (Net.IsHost && Victims.TryGetValue(id, out s) && s.Stage == Kind.Down) s.At = Time.time;
        }

        // ---- what the rescue prompt and the HUD ask ----

        internal static bool CanPull(int id) { Victim s; return Victims.TryGetValue(id, out s) && s.Stage == Kind.Freed; }

        // Seconds left in the burrow mouth, or -1 when they are not held there.
        internal static float SecondsLeft(int id)
        {
            Victim s;
            return Victims.TryGetValue(id, out s) && s.Stage == Kind.Held ? Mathf.Max(0f, s.At + BurrowSeconds - Time.time) : -1f;
        }

        internal static void RequestPull(int id)
        {
            if (Net.IsHost) HostPull(id);
            else Send(Kind.Pull, id, Vector3.zero, Vector3.zero);
        }

        private static Victim Find(PlayerControllerB v)
        {
            Victim s;
            return v != null && Victims.TryGetValue((int)v.playerClientId, out s) && s.Player == v ? s : null;
        }

        private static void HostPull(int id)
        {
            if (CanPull(id)) Send(Kind.Pulled, id, Vector3.zero, Vector3.zero);
        }

        // ---- every frame, on every game ----

        internal static void Tick()
        {
            if (Victims.Count == 0) return;
            NetworkManager nm = NetworkManager.Singleton;
            StartOfRound sor = StartOfRound.Instance;
            if (nm == null || !nm.IsListening || sor == null) { Forget(); return; }
            foreach (int id in new List<int>(Victims.Keys))
            {
                Victim s;
                if (!Victims.TryGetValue(id, out s)) continue;
                PlayerControllerB p = s.Player;
                CocoonState cs;
                bool gone = p == null || p.isPlayerDead || !p.isPlayerControlled;
                // Collapsed but no longer in a venom cocoon: something else ended it (F9, another mod, the dead-victim tidy-up).
                bool lost = s.Stage != Kind.Bitten && !(Cocoon.ActiveStates.TryGetValue(id, out cs) && cs.Venom);
                if (gone || lost || sor.inShipPhase) { Finish(id, "the bite is over (" + (gone ? "dead or gone" : lost ? "no longer collapsed" : "round over") + ")"); continue; }
                if (!nm.IsServer) continue;
                float age = Time.time - s.At;
                if (s.Stage == Kind.Bitten && age >= StaggerSeconds)
                {
                    bool letGo = s.LetGo;
                    Send(Kind.Down, id, Vector3.zero, Vector3.zero);
                    if (letGo && Victims.ContainsKey(id)) Send(Kind.Freed, id, Vector3.zero, Vector3.zero);
                }
                else if (s.Stage == Kind.Down && age >= UnheldSeconds) Send(Kind.Freed, id, Vector3.zero, Vector3.zero);
                else if (s.Stage == Kind.Held) HostTug(id, s);
                else if (s.Stage == Kind.Freed && age >= SelfRecoverSeconds) Send(Kind.Up, id, Vector3.zero, Vector3.zero);
                else if (s.Stage == Kind.Pulled && age >= GetUpSeconds) Send(Kind.Up, id, Vector3.zero, Vector3.zero);
            }
        }

        // The lobby is gone (or a new one is starting): nobody stays marked as venomed or collapsed.
        private static void Forget()
        {
            foreach (int id in Victims.Keys)
            {
                try { Cocoon.VenomEnd(id); }
                catch (Exception e) { Plugin.Log.LogError("[HTD-E086] [TARVENOM] could not clear player " + id + ": " + e); }
            }
            Victims.Clear();
        }

        // Forgets a victim and, if they are still alive and collapsed, stands them up.
        private static void Finish(int id, string why)
        {
            Victim s;
            if (!Victims.TryGetValue(id, out s)) return;
            Victims.Remove(id);
            Cocoon.VenomEnd(id);
            Plugin.Log.LogInfo("[TARVENOM] player " + id + ": " + why + ".");
            if (s.Player != null && !s.Player.isPlayerDead && s.Player.isPlayerControlled) HungToDry.HungToDryAPI.Tarantula.Note(HungToDry.HungToDryAPI.Tarantula.Bite.Recovered, s.Player);
            if (Net.IsHost && s.Player != null)
            {
                try { Ended?.Invoke(s.Player); }
                catch (Exception e) { Plugin.Log.LogError("[HTD-E087] [TARVENOM] the Ended listener failed: " + e); }
            }
        }

        // The bunker spider's own bite, heard from where they are (Militus, 14 Dec 2026).
        private static AudioClip biteClip;
        private static void BiteSound(PlayerControllerB p)
        {
            if (biteClip == null)
                foreach (SandSpiderAI s in Resources.FindObjectsOfTypeAll<SandSpiderAI>())
                    if (s.attackSFX != null) { biteClip = s.attackSFX; break; }
            Plugin.Log.LogInfo("[TARVENOM] bite sound " + (biteClip != null ? biteClip.name : "none") + ".");
            if (biteClip == null || p.movementAudio == null) return;
            p.movementAudio.PlayOneShot(biteClip);
            WalkieTalkie.TransmitOneShotAudio(p.movementAudio, biteClip);
        }

        // ---- applying a stage (runs on every game, the host included) ----

        private static void Apply(Kind kind, int id, Vector3 mouth, Vector3 face)
        {
            PlayerControllerB p = Net.Player(id);
            if (p == null) return;
            Victim s;
            Victims.TryGetValue(id, out s);
            if (kind == Kind.Bitten)
            {
                if (p.isPlayerDead) return;
                Victims[id] = new Victim { Player = p, Stage = Kind.Bitten, At = Time.time };
                Plugin.Log.LogInfo("[TARVENOM] player " + id + " bitten (this is my own player: " + Cocoon.IsLocal(p) + ").");
                Cocoon.VenomStagger(p, StaggerSeconds);
                HungToDry.HungToDryAPI.Tarantula.Note(HungToDry.HungToDryAPI.Tarantula.Bite.Bitten, p);
                BiteSound(p);
                return;
            }
            if (s == null) return; // a game that joined after the bite
            if (ApplyTug(kind, s, id, mouth.x)) return;
            s.Stage = kind;
            s.At = Time.time;
            Plugin.Log.LogInfo("[TARVENOM] player " + id + ": " + kind + ".");
            if (kind == Kind.Freed) HungToDry.HungToDryAPI.Tarantula.Note(HungToDry.HungToDryAPI.Tarantula.Bite.LetGo, p);
            switch (kind)
            {
                case Kind.Down:
                    if (!Cocoon.VenomDown(p)) Finish(id, "could not collapse (another monster has them)");
                    else HungToDry.HungToDryAPI.Tarantula.Note(HungToDry.HungToDryAPI.Tarantula.Bite.Collapsed, p);
                    break;
                case Kind.Held:
                    s.Held = true; s.Grip = TugStart; s.Mouth = mouth; s.Face = face.sqrMagnitude > 0.01f ? face.normalized : Vector3.forward;
                    HungToDry.HungToDryAPI.Tarantula.Note(HungToDry.HungToDryAPI.Tarantula.Bite.Held, p);
                    break;
                case Kind.Pulled:
                    if (s.Held) MoveBody(p, s.Face * PullOut);
                    HungToDry.HungToDryAPI.Tarantula.Note(HungToDry.HungToDryAPI.Tarantula.Bite.PulledOut, p);
                    break;
                case Kind.Up:
                    Vector3? clear = s.Held ? s.Mouth + s.Face * PullOut : (Vector3?)null;
                    Cocoon.VenomStandUp(p, clear);
                    Finish(id, "got up");
                    break;
                case Kind.Eaten:
                    // Ended goes first, so the spider lets the body go before the game swaps it for a real corpse.
                    try { Chomped?.Invoke(p); }
                    catch (Exception e) { Plugin.Log.LogError("[HTD-E088] [TARVENOM] the Chomped listener failed: " + e); }
                    Victims.Remove(id);
                    HungToDry.HungToDryAPI.Tarantula.Note(HungToDry.HungToDryAPI.Tarantula.Bite.Eaten, p);
                    if (Net.IsHost)
                    {
                        try { Ended?.Invoke(p); }
                        catch (Exception e) { Plugin.Log.LogError("[HTD-E089] [TARVENOM] the Ended listener failed: " + e); }
                    }
                    Cocoon.Kill(id, HeadlessBody);
                    break;
            }
        }

        private static void MoveBody(PlayerControllerB p, Vector3 by)
        {
            DeadBodyInfo body = p.deadBody;
            if (body == null || body.bodyParts == null) return;
            body.attachedTo = null; body.attachedLimb = null; body.matchPositionExactly = false;
            foreach (Rigidbody part in body.bodyParts)
                if (part != null) part.position += by;
        }

        // ---- network ----

        private static void Send(Kind kind, int id, Vector3 mouth, Vector3 face)
        {
            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null) return;
            using (FastBufferWriter w = new FastBufferWriter(32, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe((byte)kind);
                w.WriteValueSafe((byte)id);
                w.WriteValueSafe(mouth);
                w.WriteValueSafe(face);
                if (!nm.IsServer) nm.CustomMessagingManager.SendNamedMessage(Name, NetworkManager.ServerClientId, w);
                else nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
            }
            if (nm.IsServer) Apply(kind, id, mouth, face); // the host does not receive its own broadcast
        }

        internal static void Register(CustomMessagingManager mm)
        {
            Forget();
            mm.RegisterNamedMessageHandler(Name, OnMessage);
        }

        private static void OnMessage(ulong sender, FastBufferReader r)
        {
            try
            {
                byte kind, id; Vector3 mouth, face;
                r.ReadValueSafe(out kind); r.ReadValueSafe(out id); r.ReadValueSafe(out mouth); r.ReadValueSafe(out face);
                if (Net.JoinerToHost(sender))
                {
                    // A joiner may only pull at someone from beside them, or say how their own tug of war is going.
                    Victim s;
                    if (!Victims.TryGetValue(id, out s)) return;
                    if ((Kind)kind == Kind.Grip)
                    {
                        if (s.Player.actualClientId == sender && InTug(s)) Send(Kind.Grip, id, mouth, face);
                        return;
                    }
                    if (s.Player.deadBody == null || !Net.SenderNear(sender, s.Player.deadBody.bodyParts[6].transform.position, 8f)) return;
                    if ((Kind)kind == Kind.Pull) HostPull(id);
                    else if ((Kind)kind == Kind.Help && s.Player.actualClientId != sender) Send(Kind.Help, id, Vector3.zero, Vector3.zero);
                    return;
                }
                if (!Net.IsHost) Apply((Kind)kind, id, mouth, face);
            }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E090] [TARVENOM] message failed: " + e); }
        }
    }

    internal partial class CocoonState
    {
        public bool Venom; // collapsed from a tarantula bite: no web, hang, struggle or failsafe (TarantulaVenom owns it)
    }

    internal static partial class Cocoon
    {
        private const int VenomCriticalHealth = 5;

        internal static void VenomStagger(PlayerControllerB victim, float seconds)
        {
            int id = (int)victim.playerClientId;
            Venomed.Add(id);
            VenomWalkSlow.Begin(victim, seconds);
            VenomIdeas.Mark(victim, seconds);
            if (!IsLocal(victim)) return;
            VenomEpoch++;
            swayLogged = false;
            try { HUDManager.Instance.DisplayStatusEffect("VENOM DETECTED!\nMOTOR FUNCTION FAILING"); } catch (Exception swallowed) { CaughtLog.Once(swallowed); }
            CocoonRunner.Run(VenomStaggerLook(victim, seconds));
        }

        private static IEnumerator VenomStaggerLook(PlayerControllerB victim, float seconds)
        {
            int id = (int)victim.playerClientId;
            for (float t = 0f; t < seconds && Venomed.Contains(id) && !Active.ContainsKey(id) && !victim.isPlayerDead; t += Time.deltaTime)
            {
                ApplyVenomLook(victim, t / seconds);
                ApplyVenomSway(victim, seconds - t, seconds);
                yield return null;
            }
        }

        // The collapse, on every game. False when something else has the player and no collapse happened.
        internal static bool VenomDown(PlayerControllerB victim)
        {
            int id = (int)victim.playerClientId;
            Venomed.Remove(id);
            VenomCritical(victim);
            Begin(victim, null);
            CocoonState state;
            if (!Active.TryGetValue(id, out state) || state.StandIn == null) return false;
            state.Venom = true;
            state.Catcher = "tarantula_venom";
            state.MaskTrap = false;
            if (IsLocal(victim)) CocoonRunner.Run(VenomDownLook(victim, state));
            return true;
        }

        private static IEnumerator VenomDownLook(PlayerControllerB victim, CocoonState mine)
        {
            int id = (int)victim.playerClientId;
            int epoch = VenomEpoch;
            CocoonState now;
            float clear = 0f; // 1 = the red and the blur are off: the last seconds, so they see what is coming (Militus, 14 Dec 2026)
            for (float t = 0f; Active.TryGetValue(id, out now) && now == mine && !victim.isPlayerDead; t += Time.deltaTime)
            {
                ApplyVenomLook(victim, t < 8f ? 1f : 0.4f);
                clear = Mathf.MoveTowards(clear, TarantulaVenom.Tugging(id) ? 1f : 0f, Time.deltaTime * 1.5f);
                if (clear > 0f)
                {
                    victim.poison = Mathf.Min(victim.poison, 0.8f * (1f - clear));
                    if (HUDManager.Instance != null) HUDManager.Instance.cadaverFilter *= 1f - clear;
                }
                yield return null;
            }
            if (!victim.isPlayerDead && epoch == VenomEpoch) yield return VenomFade(victim, epoch, 8f);
        }

        // Only the victim's own game can hurt them. 5 health is the game's "critically injured": limping, slowly healing.
        private static void VenomCritical(PlayerControllerB victim)
        {
            if (IsLocal(victim) && victim.health > VenomCriticalHealth)
                InjuryOverhaulCompat.Exact(() => victim.DamagePlayer(victim.health - VenomCriticalHealth, hasDamageSFX: false, causeOfDeath: CauseOfDeath.Mauling));
        }

        internal static void VenomStandUp(PlayerControllerB victim, Vector3? clear)
        {
            int id = (int)victim.playerClientId;
            CocoonState state;
            if (!Active.TryGetValue(id, out state) || !state.Venom) return;
            // Their real player is still where they were bitten: bring it to the body (or clear of the burrow) first.
            if (IsLocal(victim) && victim.deadBody != null) MoveVictimUnderBody(victim, null, clear ?? victim.deadBody.bodyParts[6].transform.position);
            End(id);
            VenomCritical(victim); // they healed a little while they lay there
        }

        // Clears whatever the bite left on this player: the stagger, or the collapse if nothing else has ended it.
        internal static void VenomEnd(int id)
        {
            Venomed.Remove(id);
            CocoonState state;
            if (Active.TryGetValue(id, out state) && state.Venom && state.Player != null && !state.Player.isPlayerDead) End(id);
        }
    }
}
