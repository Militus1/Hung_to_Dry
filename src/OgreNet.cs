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

        internal static void TestHelp(int victim, float amount) { Send(HelperPull, victim, amount); }
        internal static void TestAdd(PlayerControllerB p, float amount) { NetState s; if (p != null && nets.TryGetValue((int)p.playerClientId, out s)) s.Progress += amount; }

        // test hook and helpers: this game's player is netted / not
        internal static void Reset()
        {
            PlayerControllerB me = Local();
            if (me != null && IsNetted(me)) Unslow(me, nets[(int)me.playerClientId]);
            nets.Clear();
            fadeAt = -10f;
        }

        // a player who left takes their net with them: the slot may be used again before the round ends
        internal static void Left(int slot) { nets.Remove(slot); }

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
                // applied by that second delivery (applying here too counted a helper's tear twice, seen in the test)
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
                    if (me) { tint = tintWant = TintDark; nextLook = 0f; lookLogged = false; fadeAt = -10f; }   // starts dim, so it never flashes
                    nets[victim] = s;
                    Stats.Catch("ogre");
                    Log("player " + victim + " is netted" + (me ? " (you: mash " + Plugin.StruggleKey.Value + ")." : "."));
                    Ensure();   // every game: the netted one, and teammates (their prompt and their tearing run on it too)
                    if (me) Slow(p, s);
                    break;
                case Torn:
                case Cleared:
                    if (!nets.TryGetValue(victim, out s)) return;
                    if (me)
                    {
                        Unslow(p, s);
                        if (!p.isPlayerDead && p.isInsideFactory) { fadeAt = Time.time; fadeTorn = kind == Torn; fadeFrom = Solid(s); }
                    }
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
                Look(me);
                // (wrapped or grabbed by something else: that has them now, so the net comes off and stops suffocating them)
                if (me.isPlayerDead || !me.isPlayerControlled || me.isInHangarShipRoom || !me.isInsideFactory
                    || Cocoon.IsCocooned(me) || TrapdoorGrip.Holds((int)me.playerClientId) || SpiderRide.Grabbed(me)) Remove(me, false);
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
            try { return me.playerActions.Movement.Interact.IsPressed(); } catch (System.Exception swallowed) { CaughtLog.Once(swallowed); return false; }
        }

        // ---------------------------------------------------------------- the screen

        private static Texture2D tex;
        private const float FadeSeconds = 0.35f;                     // the net leaving this game's screen
        private static float fadeAt = -10f, fadeFrom;                 // when it came off, and how solid it was then
        private static bool fadeTorn;                                 // torn: the two halves slide apart
        private static GUIStyle big, shadow;

        // ---- how bright the net is drawn. A screen picture is not lit by the world, so it follows what the player's camera sees. ----
        internal const float TintDark = 0.42f, TintLit = 0.70f;       // the picture's brightness in the dark / in a bright place
        private const float LumDark = 0.02f, LumLit = 0.30f;          // average brightness of the view that counts as dark / bright
        private static float tint = TintDark, tintWant = TintDark;
        private static float nextLook, lookAt;                        // when the next reading is due / when the last one was asked for
        private static bool looking, lookLogged;
        private static RenderTexture small;

        // Netted player's game only: a few times a second, shrink the camera's picture (the net is not in it) and read its average brightness.
        private static void Look(PlayerControllerB me)
        {
            tint = Mathf.MoveTowards(tint, tintWant, Time.deltaTime * 0.6f);
            // a reading whose answer never comes back (a scene change) is given up after a second
            if ((looking && Time.time - lookAt < 1f) || Time.time < nextLook) return;
            nextLook = Time.time + 0.25f;
            RenderTexture view = me.gameplayCamera != null ? me.gameplayCamera.targetTexture : null;
            if (view == null) return;
            if (small == null) small = new RenderTexture(16, 16, 0, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture was = RenderTexture.active;
            Graphics.Blit(view, small);
            RenderTexture.active = was;
            looking = true;
            lookAt = Time.time;
            UnityEngine.Rendering.AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32, req =>
            {
                looking = false;
                if (req.hasError) return;
                var px = req.GetData<Color32>();
                float sum = 0f;
                for (int i = 0; i < px.Length; i++) sum += 0.2126f * px[i].r + 0.7152f * px[i].g + 0.0722f * px[i].b;
                float lum = sum / (255f * px.Length);
                tintWant = Mathf.Lerp(TintDark, TintLit, Mathf.InverseLerp(LumDark, LumLit, lum));
                if (lookLogged) return;
                lookLogged = true;
                Log("view brightness " + lum.ToString("0.000") + " -> net drawn at " + tintWant.ToString("0.00"));
            });
        }

        // How solid the dim film behind the strands is: 1 = nothing shows through.
        internal const float Murk = 1f;

        // The net on the screen: a sheet and mesh of silk over a dim film, painted once (OgreNetArt). Painting takes a few seconds of CPU, so it
        // runs on its own thread, started when an ogre spider appears.
        private const int PictureWidth = 1600, PictureHeight = 900;
        private static System.Threading.Tasks.Task<Color32[]> painting;
        private static bool paintFailLogged;

        internal static void Prepare()
        {
            if (tex == null && painting == null) painting = System.Threading.Tasks.Task.Run((System.Func<Color32[]>)PaintPixels);
        }

        private static Color32[] PaintPixels()
        {
            float[] art = OgreNetArt.Paint(PictureWidth, PictureHeight, Murk, 7);
            Color32[] px = new Color32[PictureWidth * PictureHeight];
            for (int y = 0; y < PictureHeight; y++)
                for (int x = 0; x < PictureWidth; x++)
                {
                    int i = (y * PictureWidth + x) * 4;   // the painter's rows run top down, a texture's bottom up
                    px[(PictureHeight - 1 - y) * PictureWidth + x] = new Color(art[i], art[i + 1], art[i + 2], art[i + 3]);
                }
            return px;
        }

        // Null while the picture is still being painted.
        private static Texture2D NetPicture()
        {
            Prepare();
            if (painting.IsFaulted && !paintFailLogged)
            {
                paintFailLogged = true;
                Plugin.Log.LogWarning("[OGRENET] painting the net picture failed, the view is only darkened: " + painting.Exception.GetBaseException());
            }
            if (painting.Status != System.Threading.Tasks.TaskStatus.RanToCompletion) return null;
            Texture2D t = new Texture2D(PictureWidth, PictureHeight, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(painting.Result);
            t.Apply(true, true);
            painting = null;
            return t;
        }

        private static float Solid(NetState s) { return Mathf.Clamp01((Time.time - s.Since) / 0.3f) * 0.94f; }

        // The picture to put on the screen this solid; leaves GUI.color set for drawing it.
        private static Texture2D ScreenPicture(float a)
        {
            if (tex == null) tex = NetPicture();
            if (tex != null) { GUI.color = new Color(tint, tint, tint, a); return tex; }
            // no picture yet (an ogre's first seconds): the view is just darkened, so the player is still blinded
            GUI.color = new Color(0.03f, 0.035f, 0.045f, a);
            return Texture2D.whiteTexture;
        }

        // The net just came off: it fades out, and a torn one parts down the middle.
        private static void DrawLeaving(PlayerControllerB me)
        {
            float k = (Time.time - fadeAt) / FadeSeconds;
            if (k >= 1f || me.isPlayerDead) return;
            Texture2D picture = ScreenPicture(fadeFrom * (1f - k));
            float w = Screen.width, h = Screen.height;
            if (fadeTorn)
            {
                float apart = w * 0.35f * k;
                GUI.DrawTextureWithTexCoords(new Rect(-apart, 0f, w * 0.5f, h), picture, new Rect(0f, 0f, 0.5f, 1f));
                GUI.DrawTextureWithTexCoords(new Rect(w * 0.5f + apart, 0f, w * 0.5f, h), picture, new Rect(0.5f, 0f, 0.5f, 1f));
            }
            else GUI.DrawTexture(new Rect(0f, 0f, w, h), picture, ScaleMode.StretchToFill);
            GUI.color = Color.white;
        }

        internal static void Draw()
        {
            PlayerControllerB me = Local();
            if (me == null || Event.current.type != EventType.Repaint) return;
            NetState s;
            if (nets.TryGetValue((int)me.playerClientId, out s))
            {
                Texture2D picture = ScreenPicture(Solid(s));
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), picture, ScaleMode.StretchToFill);
                GUI.color = Color.white;
                Text("STRUGGLE! Mash [" + Plugin.StruggleKey.Value + "]", 0.12f, new Color(0.95f, 0.92f, 0.85f));
                float bw = Screen.width * 0.3f, bx = (Screen.width - bw) * 0.5f, by = Screen.height * 0.12f + 62f;
                GUI.color = new Color(0f, 0f, 0f, 0.6f);
                GUI.DrawTexture(new Rect(bx - 3f, by - 3f, bw + 6f, 22f), Texture2D.whiteTexture);
                GUI.color = new Color(1f, 0.85f, 0.3f, 0.95f);
                GUI.DrawTexture(new Rect(bx, by, bw * Mathf.Clamp01(s.Progress), 16f), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            else
            {
                DrawLeaving(me);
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
                shadow.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
            }
            big.normal.textColor = c;
            Rect r = new Rect(0f, Screen.height * y, Screen.width, 60f);
            GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), t, shadow);
            GUI.Label(r, t, big);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(StartOfRound), nameof(StartOfRound.OnPlayerDC))]
    internal static class OgreNetLeftPatch
    {
        private static void Postfix(int playerObjectNumber) { OgreNet.Left(playerObjectNumber); }
    }

    internal class OgreNetRunner : MonoBehaviour
    {
        private void Awake() { useGUILayout = false; }   // Draw() uses GUI.* only: no layout pass needed
        private void Update() { OgreNet.Tick(Time.deltaTime); }
        private void OnGUI() { OgreNet.Draw(); }
    }
}
