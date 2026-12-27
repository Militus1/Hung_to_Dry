// Cocoon HUD extras (21 Dec): what a wrapped player and their crew see on screen.
//  - rescue progress: a rescuer's hold-to-cut progress is shared, so the victim sees "Alex is cutting you free 45%"
//  - crew line: everyone else sees who is hanging and how long they have left
//  - timer pacing: the last HeartSeconds of the death timer pulse the text and play the game's heartbeat
//  - fade: a short fade from black when a wrap is ended by the round ending or a refused kill (instead of a hard camera cut)
// All of it is drawn on the local screen only; the one message (rescuer -> host -> everyone) carries the cut progress.
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class CocoonHud
    {
        internal const string CutReqName = "HungToDry.CutProgReq";
        internal const string CutName = "HungToDry.CutProg";
        private const int StopPct = 255;
        private const float CutFresh = 1.5f;   // progress older than this (seconds, real time) is forgotten
        internal const float HeartSeconds = 15f;

        private class Prog { public int Rescuer; public int Pct; public float At; }
        private static readonly Dictionary<int, Prog> Cuts = new Dictionary<int, Prog>();

        // ---------------- sending (the rescuer's own game)
        private static int lastTarget = -1, lastPct = -1;
        private static float lastSent;

        // pct 0..100 while holding the cut key on `victim`; pct < 0 when not holding / out of range / done.
        internal static void ReportCut(int victim, int pct)
        {
            if (pct < 0)
            {
                SendStop();
                lastTarget = -1; lastPct = -1;
                return;
            }
            if (victim != lastTarget) SendStop();
            bool first = victim != lastTarget || lastPct < 0;
            if (first || (pct - lastPct >= 5 && Time.unscaledTime - lastSent > 0.2f) || Time.unscaledTime - lastSent > 0.6f)
            {
                Send(victim, Mathf.Clamp(pct, 0, 100));
                lastSent = Time.unscaledTime;
            }
            lastTarget = victim; lastPct = pct;
        }

        // Tells the others that the last reported cut has stopped, if one is still being reported.
        private static void SendStop()
        {
            if (lastTarget >= 0 && lastPct >= 0) Send(lastTarget, StopPct);
        }

        private static int LocalId()
        {
            GameNetworkManager g = GameNetworkManager.Instance;
            return g != null && g.localPlayerController != null ? (int)g.localPlayerController.playerClientId : -1;
        }

        private static void Send(int victim, int pct)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            if (nm == null || !nm.IsListening || nm.CustomMessagingManager == null) return;
            int me = LocalId();
            if (me < 0) return;
            if (nm.IsServer) { Broadcast(victim, me, pct); return; }
            using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(4, Unity.Collections.Allocator.Temp))
            {
                w.WriteByteSafe((byte)victim); w.WriteByteSafe((byte)me); w.WriteByteSafe((byte)pct);
                nm.CustomMessagingManager.SendNamedMessage(CutReqName, Unity.Netcode.NetworkManager.ServerClientId, w);
            }
        }

        private static void Broadcast(int victim, int rescuer, int pct)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(4, Unity.Collections.Allocator.Temp))
            {
                w.WriteByteSafe((byte)victim); w.WriteByteSafe((byte)rescuer); w.WriteByteSafe((byte)pct);
                nm.CustomMessagingManager.SendNamedMessageToAll(CutName, w);
            }
            Apply(victim, rescuer, pct); // the host does not receive its own broadcast
        }

        internal static void Register(Unity.Netcode.CustomMessagingManager mm)
        {
            mm.RegisterNamedMessageHandler(CutReqName, OnRequest);
            mm.RegisterNamedMessageHandler(CutName, OnCut);
        }

        private static void OnRequest(ulong senderClientId, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer) return;
                byte victim, rescuer, pct;
                reader.ReadByteSafe(out victim); reader.ReadByteSafe(out rescuer); reader.ReadByteSafe(out pct);
                if (Net.SlotOf(senderClientId) != rescuer) return; // only a player's own game may report their cutting
                Broadcast(victim, rescuer, pct);
            }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E002] Cut progress request failed: " + e); }
        }

        private static void OnCut(ulong senderClientId, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.JoinerToHost(senderClientId)) return;
                byte victim, rescuer, pct;
                reader.ReadByteSafe(out victim); reader.ReadByteSafe(out rescuer); reader.ReadByteSafe(out pct);
                Apply(victim, rescuer, pct);
            }
            catch (Exception e) { Plugin.Log.LogError("[HTD-E003] Cut progress message failed: " + e); }
        }

        private static void Apply(int victim, int rescuer, int pct)
        {
            if (pct == StopPct) { Cuts.Remove(victim); return; }
            Prog p;
            if (!Cuts.TryGetValue(victim, out p)) { p = new Prog(); Cuts[victim] = p; }
            p.Rescuer = rescuer; p.Pct = Mathf.Clamp(pct, 0, 100); p.At = Time.unscaledTime;
        }

        internal static void SessionOver() { Cuts.Clear(); lastTarget = -1; lastPct = -1; fadeUntil = 0f; }

        private static bool CutOn(int victim, out Prog p)
        {
            return Cuts.TryGetValue(victim, out p) && Time.unscaledTime - p.At < CutFresh;
        }

        private static string NameOf(int id)
        {
            try
            {
                PlayerControllerB[] all = StartOfRound.Instance.allPlayerScripts;
                if (id >= 0 && id < all.Length && all[id] != null && !string.IsNullOrEmpty(all[id].playerUsername)) return all[id].playerUsername;
            }
            catch (Exception swallowed) { CaughtLog.Once(swallowed); }
            return "Someone";
        }

        // ---------------- timer pacing
        // The text grows a little with each beat in the last HeartSeconds.
        internal static float Pulse()
        {
            return 1f + 0.10f * Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.unscaledTime * Mathf.PI * 1.2f)), 6f);
        }

        // Every frame (CocoonRunner): the local hung player hears the game's heartbeat, faster as the time runs out.
        internal static void Tick()
        {
            if (!Plugin.HangHeartbeat.Value || Cocoon.ActiveStates.Count == 0) return;
            foreach (KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
            {
                CocoonState s = kv.Value;
                if (!s.Hung || s.Dormant || s.KillFailed || !Cocoon.IsLocal(s.Player) || s.Player.isPlayerDead) continue;
                float left = Cocoon.SecondsLeft(s);
                if (left > 0f && left <= HeartSeconds) Cocoon.VenomHeartbeat(s.Player, 1f - left / HeartSeconds);
                return;
            }
        }

        // ---------------- fade from black
        private static float fadeUntil, fadeLen = 1f;
        internal static void Fade(float seconds)
        {
            if (!Plugin.WrapEndFade.Value) return;
            fadeLen = Mathf.Max(0.1f, seconds);
            fadeUntil = Time.unscaledTime + fadeLen;
        }

        // ---------------- drawing (OnGUI, Repaint only)
        private static GUIStyle small, smallShadow;
        private static float styleScale = -1f;

        private static void EnsureStyles()
        {
            float ui = CocoonRunner.Ui;
            if (small != null && Mathf.Approximately(ui, styleScale)) return;
            styleScale = ui;
            small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(24 * ui) };
            smallShadow = new GUIStyle(small);
            smallShadow.normal.textColor = Color.black;
        }

        private static void Label(Rect r, string text, Color c)
        {
            float ui = CocoonRunner.Ui;
            small.normal.textColor = c;
            GUI.Label(new Rect(r.x + 2f * ui, r.y + 2f * ui, r.width, r.height), text, smallShadow);
            GUI.Label(r, text, small);
        }

        internal static Color Urgent { get { return Plugin.HudColourBlind.Value ? new Color(0.3f, 0.85f, 1f) : new Color(1f, 0.25f, 0.2f); } }

        // The victim's own view: who is cutting them free, and how far along.
        private static void DrawRescueProgress(int mine, float timerY, float ui)
        {
            Prog p;
            if (!Plugin.ShowRescueProgress.Value || !CutOn(mine, out p)) return;
            Rect r = new Rect(0f, timerY + 62f * ui, Screen.width, 36f * ui);
            Label(r, NameOf(p.Rescuer) + " is cutting you free  " + p.Pct + "%", new Color(0.6f, 1f, 0.6f));
            float bw = Screen.width * 0.25f, bx = (Screen.width - bw) * 0.5f, by = r.y + 38f * ui;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(bx - 3f * ui, by - 3f * ui, bw + 6f * ui, 18f * ui), Texture2D.whiteTexture);
            GUI.color = new Color(0.5f, 1f, 0.5f, 0.95f);
            GUI.DrawTexture(new Rect(bx, by, bw * p.Pct / 100f, 12f * ui), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        // Everyone else's view: up to four lines, one per hanging player.
        private static void DrawCrewLines(float timerY, float ui)
        {
            int line = 0;
            foreach (KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
            {
                CocoonState s = kv.Value;
                if (!s.Hung || s.Dormant || s.Player == null || s.Player.isPlayerDead || Cocoon.IsLocal(s.Player)) continue;
                if (line >= 4) break;
                float left = Cocoon.SecondsLeft(s);
                string text = NameOf(kv.Key) + " is wrapped" + (s.KillFailed ? "" : "  " + Cocoon.FormatTime(left));
                Prog p;
                if (CutOn(kv.Key, out p)) text += "  (being cut free " + p.Pct + "%)";
                Label(new Rect(0f, timerY + line * 30f * ui, Screen.width, 30f * ui), text, left <= 15f ? Urgent : new Color(1f, 0.85f, 0.6f));
                line++;
            }
        }

        private static void DrawFade()
        {
            float a = (fadeUntil - Time.unscaledTime) / fadeLen;
            if (a <= 0f) return;
            GUI.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a) * 0.95f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        // timerY: the top of the "Time left" line. The victim's rescue progress sits under it; the crew lines take its place for everyone else.
        internal static void Draw(float timerY)
        {
            EnsureStyles();
            float ui = CocoonRunner.Ui;
            GameNetworkManager g = GameNetworkManager.Instance;
            PlayerControllerB me = g != null ? g.localPlayerController : null;
            int mine = -1;
            foreach (KeyValuePair<int, CocoonState> kv in Cocoon.ActiveStates)
                if (Cocoon.IsLocal(kv.Value.Player)) { mine = kv.Key; break; }

            if (mine >= 0) DrawRescueProgress(mine, timerY, ui);
            else if (Plugin.ShowCrewWrapped.Value && me != null && !me.isPlayerDead) DrawCrewLines(timerY, ui);

            DrawFade();
        }
    }
}
