// The ogre-faced spider's net on a player's head: the screen goes white-grey and thick (blind), they suffocate (100 hp over
// SuffocateSeconds), and they have to mash the struggle key to rip it off. A teammate within HelperRange holding interact tears it at
// HelperTearMultiplier times the mash rate. Authority: the VICTIM'S game owns progress and suffocation damage; the host starts the net
// (OgreSpiderAI) and everyone's game keeps a copy of who is netted (for helper prompts). Log tag [OGRENET].
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class OgreNet
    {
        internal const string MessageName = "HtD_OgreNet";
        internal static float SuffocateSeconds = 12f;       // 100 hp over this long
        internal static float HelperTearMultiplier = 2f;    // a helper's hold tears this many times faster than mashing
        internal static float HelperRange = 2.5f;
        internal static float MashStep = 0.07f;             // progress per key press (about 14 presses)
        internal static float MashRate = 4f;                // presses a second the helper rate is measured against
        internal static float SlowFactor = 0.8f;            // hinderedMultiplier: the game walks at 1 / (2 x this) of normal speed while hindered (OrbSlow)
        private const byte Applied = 1, Torn = 2, Cleared = 3, Progressed = 4, HelperPull = 5;

        private class NetState { public float Progress, Since, DmgAcc, SentAt; public bool Slowed; }
        private static readonly Dictionary<int, NetState> nets = new Dictionary<int, NetState>();
        private static OgreNetRunner runner;

        internal static bool Holding
        {
            get
            {
                PlayerControllerB me = Local();
                NetState s;
                return me != null && nets.TryGetValue((int)me.playerClientId, out s) && s.Slowed;
            }
        }
        internal static bool IsNetted(PlayerControllerB p) { return p != null && nets.ContainsKey((int)p.playerClientId); }
        internal static float Progress(PlayerControllerB p) { NetState s; return p != null && nets.TryGetValue((int)p.playerClientId, out s) ? s.Progress : 0f; }
        private static PlayerControllerB Local() { return StartOfRound.Instance != null ? StartOfRound.Instance.localPlayerController : null; }

        private static void Log(string s) { Plugin.Log.LogInfo("[OGRENET] " + s); }

        // Host (the spider's owner): the net lands on this player.
        internal static void Apply(PlayerControllerB p)
        {
            if (p == null || IsNetted(p)) return;
            Both(Applied, (int)p.playerClientId, 0f);
        }

        // Anyone (victim's game, or a kill/cleanup): the net is gone. torn = they tore it off.
        internal static void Remove(PlayerControllerB p, bool torn)
        {
            if (p == null || !IsNetted(p)) return;
            Both(torn ? Torn : Cleared, (int)p.playerClientId, 0f);
        }

        // Round over: this game's player is freed and every net is forgotten.
        internal static void Reset()
        {
            PlayerControllerB me = Local();
            if (me != null && IsNetted(me)) Unslow(me, nets[(int)me.playerClientId]);
            nets.Clear();
        }

        // ---------------------------------------------------------------- sync

        private static void Both(byte kind, int victim, float value) { Send(kind, victim, value); ApplyMsg(kind, victim, value, true); }

        private static void Send(byte kind, int victim, float value)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null || nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(16, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(kind); w.WriteValueSafe(victim); w.WriteValueSafe(value);
                    if (nm.IsServer) nm.CustomMessagingManager.SendNamedMessageToAll(MessageName, w);
                    else nm.CustomMessagingManager.SendNamedMessage(MessageName, Unity.Netcode.NetworkManager.ServerClientId, w);
                }
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[OGRENET] message failed: " + e.Message); }
        }

        internal static void OnMessage(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                byte kind; int victim; float value;
                reader.ReadValueSafe(out kind); reader.ReadValueSafe(out victim); reader.ReadValueSafe(out value);
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                // a joiner's message: the host passes it on to everyone; SendNamedMessageToAll also reaches the host itself, so it is
                // applied by that second delivery (applying here too would count a helper's tear twice)
                if (nm != null && nm.IsServer && sender != Unity.Netcode.NetworkManager.ServerClientId) { Send(kind, victim, value); return; }
                ApplyMsg(kind, victim, value, false);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("[OGRENET] message read failed: " + e.Message); }
        }

        private static void ApplyMsg(byte kind, int victim, float value, bool mine)
        {
            StartOfRound sor = StartOfRound.Instance;
            if (sor == null || victim < 0 || victim >= sor.allPlayerScripts.Length) return;
            PlayerControllerB p = sor.allPlayerScripts[victim];
            bool me = p == Local();
            NetState s;
            switch (kind)
            {
                case Applied:
                    if (nets.ContainsKey(victim)) return;
                    s = new NetState { Since = Time.time };
                    nets[victim] = s;
                    Log("player " + victim + " is netted" + (me ? " (you: mash " + Plugin.StruggleKey.Value + ")." : "."));
                    if (me) { Slow(p, s); Ensure(); }
                    break;
                case Torn:
                case Cleared:
                    if (!nets.TryGetValue(victim, out s)) return;
                    if (me) Unslow(p, s);
                    nets.Remove(victim);
                    Log("player " + victim + (kind == Torn ? " tore the net off." : " is free of the net."));
                    break;
                case Progressed:
                    if (!me && nets.TryGetValue(victim, out s)) s.Progress = Mathf.Max(s.Progress, value);
                    break;
                case HelperPull:
                    if (me && nets.TryGetValue(victim, out s)) s.Progress += value;
                    break;
            }
        }

        private static void Slow(PlayerControllerB me, NetState s)
        {
            if (s.Slowed) return;
            s.Slowed = true; me.isMovementHindered++; me.hinderedMultiplier *= SlowFactor;
        }

        private static void Unslow(PlayerControllerB me, NetState s)
        {
            if (!s.Slowed) return;
            s.Slowed = false; me.isMovementHindered = Mathf.Clamp(me.isMovementHindered - 1, 0, 1000); me.hinderedMultiplier /= SlowFactor;
        }

        // ---------------------------------------------------------------- this game's player

        internal static void Ensure()
        {
            if (runner != null) return;
            GameObject g = new GameObject("HungToDry_OgreNet");
            Object.DontDestroyOnLoad(g);
            runner = g.AddComponent<OgreNetRunner>();
        }

        internal static void Tick(float dt)
        {
            PlayerControllerB me = Local();
            if (me == null) return;
            UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
            bool busy = me.isTypingChat || me.inTerminalMenu || (me.quickMenuManager != null && me.quickMenuManager.isMenuOpen);

            // my own net
            NetState s;
            if (nets.TryGetValue((int)me.playerClientId, out s))
            {
                if (me.isPlayerDead || !me.isPlayerControlled || me.isInHangarShipRoom || !me.isInsideFactory) Remove(me, false);
                else
                {
                    if (!busy && kb != null && kb[Plugin.StruggleKey.Value].wasPressedThisFrame) s.Progress += MashStep;
                    s.DmgAcc += 100f / SuffocateSeconds * dt;
                    if (s.DmgAcc >= 4f)
                    {
                        s.DmgAcc -= 4f;
                        me.DamagePlayer(4, true, true, CauseOfDeath.Suffocation, 0);
                        if (me.isPlayerDead) { Remove(me, false); return; }
                    }
                    if (Time.time - s.SentAt > 0.3f) { s.SentAt = Time.time; Send(Progressed, (int)me.playerClientId, s.Progress); }
                    if (s.Progress >= 1f) Remove(me, true);
                }
            }
            else if (!busy && !me.isPlayerDead && me.isPlayerControlled) HelpSomeone(me);
        }

        private static float lastPull;
        // A teammate holding interact next to a netted player tears at the helper rate.
        private static void HelpSomeone(PlayerControllerB me)
        {
            if (nets.Count == 0 || Time.time - lastPull < 0.1f || !InteractHeld(me)) return;
            foreach (int id in nets.Keys)
            {
                PlayerControllerB v = StartOfRound.Instance.allPlayerScripts[id];
                if (v == null || v == me || v.isPlayerDead) continue;
                if ((v.transform.position - me.transform.position).magnitude > HelperRange) continue;
                float held = Time.time - lastPull;
                if (held > 0.5f) held = 0.1f;   // the first pull after a pause counts as one short tug
                float add = MashStep * MashRate * HelperTearMultiplier * held;
                lastPull = Time.time;
                Send(HelperPull, id, add);
                return;
            }
        }

        internal static PlayerControllerB NearbyNetted(PlayerControllerB me)
        {
            foreach (int id in nets.Keys)
            {
                PlayerControllerB v = StartOfRound.Instance.allPlayerScripts[id];
                if (v != null && v != me && !v.isPlayerDead && (v.transform.position - me.transform.position).magnitude <= HelperRange) return v;
            }
            return null;
        }

        private static bool InteractHeld(PlayerControllerB me)
        {
            try { return me.playerActions.Movement.Interact.IsPressed(); } catch (System.Exception) { return false; }
        }

        // ---------------------------------------------------------------- the screen

        private static Texture2D tex;
        private static GUIStyle big, shadow;

        internal static void Draw()
        {
            PlayerControllerB me = Local();
            if (me == null || Event.current.type != EventType.Repaint) return;
            NetState s;
            if (nets.TryGetValue((int)me.playerClientId, out s))
            {
                if (tex == null) tex = OgreSpiderModel.Overlay ?? MakeTex();
                float a = Mathf.Clamp01((Time.time - s.Since) / 0.3f) * 0.94f;
                GUI.color = new Color(1f, 1f, 1f, a);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), tex, ScaleMode.StretchToFill);
                GUI.color = Color.white;
                Text("STRUGGLE! Mash [" + Plugin.StruggleKey.Value + "]", 0.12f, new Color(0.1f, 0.1f, 0.1f));
                float bw = Screen.width * 0.3f, bx = (Screen.width - bw) * 0.5f, by = Screen.height * 0.12f + 62f;
                GUI.color = new Color(0f, 0f, 0f, 0.6f);
                GUI.DrawTexture(new Rect(bx - 3f, by - 3f, bw + 6f, 22f), Texture2D.whiteTexture);
                GUI.color = new Color(1f, 0.85f, 0.3f, 0.95f);
                GUI.DrawTexture(new Rect(bx, by, bw * Mathf.Clamp01(s.Progress), 16f), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            else
            {
                PlayerControllerB nearby = NearbyNetted(me);
                if (nearby != null) Text("Hold [interact] to tear the net off " + nearby.playerUsername, 0.62f, new Color(1f, 0.95f, 0.8f));
            }
        }

        private static void Text(string t, float y, Color c)
        {
            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { fontSize = 34, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                shadow = new GUIStyle(big);
                shadow.normal.textColor = new Color(1f, 1f, 1f, 0.5f);
            }
            big.normal.textColor = c;
            Rect r = new Rect(0f, Screen.height * y, Screen.width, 60f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), t, shadow);
            GUI.Label(r, t, big);
        }

        // Fallback woolly silk when the overlay picture (OgreSpiderModel.Overlay) is missing: thick white-grey with wavy, crinkled strands.
        private static Texture2D MakeTex()
        {
            int n = 256;
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float wave = Mathf.Sin(x * 0.11f + Mathf.PerlinNoise(x * 0.03f, y * 0.01f) * 9f) * 0.5f + 0.5f;
                    float fibre = Mathf.PerlinNoise(x * 0.45f, y * 0.06f);
                    float v = 0.72f + 0.18f * wave + 0.1f * fibre;
                    t.SetPixel(x, y, new Color(v, v, v * 0.98f, 1f));
                }
            t.wrapMode = TextureWrapMode.Clamp; t.Apply();
            return t;
        }
    }

    internal class OgreNetRunner : MonoBehaviour
    {
        private void Update() { OgreNet.Tick(Time.deltaTime); }
        private void OnGUI() { OgreNet.Draw(); }
    }
}
