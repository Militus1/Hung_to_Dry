using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    // The last seconds in the burrow mouth: a tug of war over the victim's head (Matthew, 14 Dec 2026).
    // The victim's own game owns the grip (1 = in its fangs, 0 = torn free) and tells the host; a crewmate holding the key
    // on the body helps. The host decides: alone, a win only buys time (once); with help the spider lets go.
    internal static partial class TarantulaVenom
    {
        internal static float TugSeconds = 6f;
        internal static float TugStart = 0.5f;          // grip when the window opens
        internal static float TugCreep = 0.15f;         // grip gained each second
        internal static float TugPress = 0.05f;         // grip lost per press of the struggle key
        internal static float TugHelp = 0.2f;           // grip lost each second while a crewmate pulls too
        internal static float ReprieveSeconds = 20f;    // what winning alone buys
        private const float TiredFloor = 0.25f;         // once used, alone they can not get the bar all the way
        private const float HelpLasts = 0.5f, HelpEvery = 0.2f, GripEvery = 0.1f;
        private const float EatGrace = 0.3f;            // a winning press from a joiner may still be on its way

        // Host only: torn out of its jaws by two pulling together.
        internal static event System.Action<PlayerControllerB> TornFree;

        private static float nextGripSend, nextHelpSend;

        static partial void TestInput(ref int presses, ref bool pulling);

        private static bool InTug(Victim s) { return s.Stage == Kind.Held && s.At + BurrowSeconds - Time.time <= TugSeconds; }
        private static bool Helped(Victim s) { return Time.time - s.HelpAt < HelpLasts; }

        internal static bool Tugging(int id) { Victim s; return Victims.TryGetValue(id, out s) && InTug(s); }

        internal static float Grip(int id) { Victim s; return Victims.TryGetValue(id, out s) ? s.Grip : 1f; }

        // Every frame, on every game, after the other struggle bars have had their say.
        internal static void TickTug()
        {
            if (Victims.Count == 0) return;
            GameNetworkManager gnm = GameNetworkManager.Instance;
            PlayerControllerB me = gnm != null ? gnm.localPlayerController : null;
            Victim s = me != null ? Find(me) : null;
            if (s == null || me.isPlayerDead || !InTug(s)) return;

            int presses = 0; bool pulling = false;
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            bool busy = me.isTypingChat || me.inTerminalMenu || (me.quickMenuManager != null && me.quickMenuManager.isMenuOpen);
            if (!busy && keyboard != null && keyboard[Plugin.StruggleKey.Value].wasPressedThisFrame) presses = 1;
            TestInput(ref presses, ref pulling);

            bool helped = Helped(s);
            float before = s.Grip;
            float grip = before + TugCreep * Time.deltaTime - presses * TugPress - (helped ? TugHelp * Time.deltaTime : 0f);
            s.Grip = Mathf.Clamp(grip, s.Reprieved && !helped ? TiredFloor : 0f, 1f);
            Cocoon.StruggleActive = true;
            Cocoon.StruggleBar = 1f - s.Grip;
            bool won = s.Grip <= 0f && before > 0f;
            if (won || Time.time >= nextGripSend)
            {
                nextGripSend = Time.time + GripEvery;
                Send(Kind.Grip, (int)me.playerClientId, new Vector3(s.Grip, 0f, 0f), Vector3.zero);
            }
        }

        // The helper's own game, every frame the key is held on the body.
        internal static void RequestHelp(int id)
        {
            if (Time.time < nextHelpSend) return;
            nextHelpSend = Time.time + HelpEvery;
            Send(Kind.Help, id, Vector3.zero, Vector3.zero);
        }

        // Host, every frame while they are held: has anybody won?
        private static void HostTug(int id, Victim s)
        {
            if (InTug(s) && s.Grip <= 0f)
            {
                if (Helped(s))
                {
                    Plugin.Log.LogInfo("[TARTUG] player " + id + " is torn free by two pulling.");
                    TornFree?.Invoke(s.Player); // the spider drops them and backs off
                    Release(s.Player);          // (no spider listening: they are freed all the same)
                }
                else if (!s.Reprieved) Send(Kind.Reprieve, id, Vector3.zero, Vector3.zero);
            }
            else if (Time.time - s.At >= BurrowSeconds + EatGrace) Send(Kind.Eaten, id, Vector3.zero, Vector3.zero);
        }

        // The tug's own messages: they change no stage and restart no clock, except the reprieve.
        // Returns true when the message was a tug message (handled here), false for any other kind.
        private static bool ApplyTug(Kind kind, Victim s, int id, float grip)
        {
            switch (kind)
            {
                case Kind.Grip:
                    if (InTug(s) && !Cocoon.IsLocal(s.Player)) s.Grip = Mathf.Clamp01(grip); // my own bar is mine
                    return true;
                case Kind.Help:
                    s.HelpAt = Time.time;
                    return true;
                case Kind.Reprieve:
                    if (s.Stage == Kind.Held)
                    {
                        s.At = Time.time - (BurrowSeconds - ReprieveSeconds);
                        s.Grip = TugStart; s.Reprieved = true;
                        HungToDry.HungToDryAPI.Tarantula.Note(HungToDry.HungToDryAPI.Tarantula.Bite.Reprieved, s.Player);
                        Plugin.Log.LogInfo("[TARTUG] player " + id + " pulls their head free: " + ReprieveSeconds.ToString("0") + " more seconds.");
                    }
                    return true;
                default:
                    return false;
            }
        }
    }
}
