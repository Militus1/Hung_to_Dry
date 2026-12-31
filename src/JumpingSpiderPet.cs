// The named stowaway. Once a stowaway is aboard and showing itself (back in orbit), anyone can walk up to it under the desk, press E
// and type a name into the chat box. From then on it is the crew's spider: it still hops out on a new moon and roams like any jumper, but when the ship is told
// to leave it drops what it is doing, runs back and hops in through the doors. Still out when the ship lifts, it makes a last leap
// aboard (or, too far off to be seen doing it, cloaks and boards unseen). The name, and whether it is aboard, are kept with the save
// (DawnLib's per-save storage). If it dies the name goes with it. The host decides; the name and which creature carries it ride in the stowaway's message.
using System;
using System.Text;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderPet
    {
        // tuning, live with the kit on the host
        internal static float RecallSpeed = 9f;      // how fast it runs back to the ship (a walk is 2.7)
        internal static float BoardRange = 2.5f;     // this near its spot below the catwalk railing (flat) it jumps up and goes in
        internal static float LastLeapAfter = 4.5f;  // seconds after the ship starts leaving (it lifts off at about 5): still out, it boards anyway
        internal static float LastLeapWait = 0.4f;   // ...but a leap already in the air may land first, for up to this long
        internal static float LastLeapRange = 30f;   // ...with a leap in plain sight if this near the doors, otherwise it cloaks
        internal const int Longest = 16;
        internal const string RenameName = "HungToDry.JumpingSpiderName";

        internal static string Name = "";            // every game
        internal const ulong None = ulong.MaxValue;
        internal static ulong PetId = None;          // the creature carrying the name while it roams (every game)
        private static JumpingSpiderAI roaming;      // host: that creature
        private static bool roams;                   // host: the name is out on a moon (roaming may be gone without dying)
        private static float leavingSince;
        private static StartOfRound loadedFor, seenFor;
        private static ulong labelled = None;

        internal static bool Named { get { return Name.Length > 0; } }

        internal static bool Is(JumpingSpiderAI s)
        {
            if (s == null || !Named) return false;
            return Net.IsHost ? roams && s == roaming : s.NetworkObjectId == PetId;
        }

        // ---- host ----
        internal static void Tick(StartOfRound s)
        {
            if (s == null) return;
            if (s != seenFor) { seenFor = s; Reset(); }                   // another game session: nothing carries over until told or loaded
            LocalTick();
            if (!Net.IsHost) return;
            SpiderLeftBehind.Tick(s);
            if (loadedFor != s && s.inShipPhase && GameNetworkManager.Instance != null && s.localPlayerController != null && Load(s)) loadedFor = s;
            if (!roams) { leavingSince = 0f; return; }
            if (roaming == null) { Forget(Name + " was left behind."); return; }      // despawned without dying
            if (roaming.isEnemyDead) return;
            Label();
            if (!s.shipIsLeaving) { leavingSince = 0f; roaming.Recalled = StowWeather.CallsHome(roaming) || SpiderFight.Hurt(roaming); return; }   // (clipped by a tarantula: JumperTarantulaFight.cs)   // a storm: it runs back (JumpingSpiderWeather.cs)
            if (leavingSince <= 0f)
            {
                leavingSince = Time.time; roaming.Recalled = true;
                Plugin.Dbg("Jumping Spider: the ship is leaving, " + Name + " runs for it (" + Vector3.Distance(roaming.transform.position, Stowaway.DoorOutside()).ToString("0") + " m from the doors).");
            }
            if (Time.time - leavingSince >= LastLeapAfter && (!roaming.MidLeap || Time.time - leavingSince >= LastLeapAfter + LastLeapWait)) Stowaway.LastLeap(roaming);   // a leap in the air lands first
        }

        // the named stowaway has hopped out: this creature carries the name now
        internal static void Adopt(JumpingSpiderAI spider)
        {
            if (!Named || spider == null) return;
            roaming = spider; roams = true; PetId = spider.NetworkObjectId; leavingSince = 0f;
            SpiderGift.GoingOut(spider);                        // as hungry as it was aboard (JumpingSpiderGift.cs)
            Label();
            Stowaway.SendSoon();
            Plugin.Dbg("Jumping Spider: " + Name + " is out on the moon.");
        }

        internal static JumpingSpiderAI Roamer { get { return roams && roaming != null && !roaming.isEnemyDead ? roaming : null; } }   // host: the named one out on the moon

        // it is aboard again
        internal static void Boarded() { roaming = null; roams = false; PetId = None; Stowaway.SendSoon(); }

        internal static void Died(JumpingSpiderAI spider)
        {
            if (!Net.IsHost || !Is(spider)) return;
            Forget(Name + " has died.");
        }

        private static void Forget(string news)
        {
            Plugin.Dbg("Jumping Spider: " + news);
            if (Named) Net.Chat(news);
            Name = ""; roaming = null; roams = false; PetId = None; CompanionJumper.NewName();
            SpiderFavourite.Forget(); SpiderFavourite.Send();      // its favourite goes with it
            SpiderHammock.Reset();
            SpiderSchool.Reset();                                  // a new pet starts from scratch
            Unlabel();
            Stowaway.SendNow();
        }

        // fired, or a save started afresh
        internal static void Reset() { Name = ""; roaming = null; roams = false; PetId = None; labelled = None; SpiderLook.Reset(); SpiderFavourite.Forget(); SpiderGift.ForgetAppetite(); SpiderHammock.Reset(); SpiderSchool.Reset(); CompanionJumper.NewName(); }

        internal static void Rename(string want, string who)
        {
            string n = Clean(want);
            if (n.Length == 0 || !Stowaway.CanName) return;
            bool first = !Named;
            Name = n;
            if (first) { SpiderSchool.Reset(); CompanionJumper.NewName(); }   // (nothing left over from another pet or another lobby)
            Stowaway.SendSoon();
            Net.Chat((string.IsNullOrEmpty(who) ? "Someone" : who) + (first ? " named the stowaway " : " renamed the stowaway ") + n + ".");
            Plugin.Dbg("Jumping Spider: the stowaway is now called " + n + ".");
        }

        internal static string Clean(string want)
        {
            if (want == null) return "";
            var b = new StringBuilder();
            foreach (char c in want.Trim())
            {
                if (b.Length >= Longest) break;
                if (char.IsLetterOrDigit(c) || c == '-' || c == '\'') b.Append(c);
                else if (c == ' ' && b.Length > 0 && b[b.Length - 1] != ' ') b.Append(' ');
            }
            string n = b.ToString().Trim();
            return n.Length > 0 ? char.ToUpperInvariant(n[0]) + n.Substring(1) : n;
        }

        // ---- the save (host) ----
        // Kept in DawnLib's per-save "contract" storage (a file beside the save, cleared with it when the crew is fired or the save is deleted).
        // Without DawnLib the name simply is not kept.
        internal static void Save()
        {
            try
            {
                GameNetworkManager g = GameNetworkManager.Instance; StartOfRound s = StartOfRound.Instance;
                if (g == null || s == null || !g.isHostingGame || !s.inShipPhase || s.isChallengeFile || string.IsNullOrEmpty(g.currentSaveFileName))
                {
                    if (Named) Plugin.Dbg("Jumping Spider: " + Name + " not saved (" + WhyNoSave(g, s) + ").");
                    return;
                }
                if (!SpiderPetStore.Present) { if (Named) Plugin.Dbg("Jumping Spider: " + Name + " not saved (DawnLib is not installed)."); return; }
                if (!Plugin.JumpingSpiderStowaway.Value) { Plugin.Dbg("Jumping Spider: stowaways are switched off, the saved stowaway is left as it was."); return; }   // it was not loaded, so saving now would wipe it
                bool aboard = Named && Stowaway.Taken;
                SpiderHammock.CountMoons(s, Named && (Stowaway.Taken || Roamer != null));   // (the save can come before this frame's tick)
                if (!SpiderPetStore.Write(Name, aboard, Named ? SpiderFavourite.Blob() : "", Named ? SpiderHammock.Blob() : "", SpiderLook.Crew, SpiderSchool.Blob())) { if (Named) Plugin.Dbg("Jumping Spider: " + Name + " not saved (no DawnLib save storage yet)."); return; }
                if (Named) Plugin.Dbg("Jumping Spider: saved " + Name + (aboard ? " (aboard)" : " (not aboard)") + " for " + g.currentSaveFileName + ".");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: the stowaway's name was not saved (" + e.Message + ")"); }
        }

        private static string WhyNoSave(GameNetworkManager g, StartOfRound s)
        {
            if (g == null) return "no game";
            if (s == null) return "no round";
            if (!g.isHostingGame) return "not the host";
            if (!s.inShipPhase) return "not in orbit";
            if (s.isChallengeFile) return "challenge file";
            return "no save file";
        }

        // true once done (or there is nothing to do); false to try again next frame
        internal static bool Load(StartOfRound s)
        {
            try
            {
                GameNetworkManager g = GameNetworkManager.Instance;
                if (g == null || s.isChallengeFile || string.IsNullOrEmpty(g.currentSaveFileName) || !SpiderPetStore.Present) return true;
                string n; bool aboard;
                if (!SpiderPetStore.Read(out n, out aboard)) return false;   // DawnLib's storage is not up yet
                Plugin.Dbg("Jumping Spider: the save " + g.currentSaveFileName + " has " + (string.IsNullOrEmpty(n) ? "no named stowaway" : n + (aboard ? " aboard" : " (not aboard)")) + ".");
                if (string.IsNullOrEmpty(n) || !Plugin.JumpingSpiderStowaway.Value) return true;
                string pets; bool havePets = SpiderPetStore.ReadPets(out pets);
                bool waitingOnMoon = havePets && pets.Contains("\nleft\t") && !pets.Contains("\nleft\t\t");
                if (!aboard && !waitingOnMoon) return true;   // not aboard, and not waiting on a moon
                Name = Clean(n);
                if (!Named) return true;
                string mate; CompanionJumper.FromSave(SpiderPetStore.ReadMate(out mate), mate);
                if (havePets) SpiderFavourite.FromBlob(pets);
                string hammock; if (SpiderPetStore.ReadHammock(out hammock)) SpiderHammock.FromBlob(hammock);
                int look; if (SpiderPetStore.ReadLook(out look)) SpiderLook.Heard(look);    // the colours it was given (an older save has none: the regal ones)
                string school; SpiderPetStore.ReadSchool(out school); SpiderSchool.FromBlob(school);   // what it has learnt (none saved: nothing yet)
                if (aboard) Stowaway.PutAboard();
                Plugin.Dbg("Jumping Spider: " + Name + (aboard ? " is aboard" : " is waiting on " + SpiderLeftBehind.Moon) + " (from the save).");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: the stowaway's name was not loaded (" + e.Message + ")"); }
            return true;
        }

        // ---- every game ----
        // E on the stowaway: a moment later (so the key does not land in the box) the chat box opens for the name
        private static float openAt; private static bool naming; private static string oldHint;
        internal static void BeginNaming() { if (Stowaway.CanName) openAt = Time.time + 0.15f; }

        private static PlayerControllerB LocalPlayer() { return GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null; }

        private static void LocalTick()
        {
            PlayerControllerB me = LocalPlayer();
            HUDManager h = HUDManager.Instance;
            if (openAt > 0f && Time.time >= openAt)
            {
                openAt = 0f;
                if (me != null && h != null && !me.isPlayerDead && !me.inTerminalMenu && !me.isTypingChat && Stowaway.CanName)
                {
                    naming = true;
                    h.chatTextField.text = "";
                    TMPro.TMP_Text hint = h.chatTextField.placeholder as TMPro.TMP_Text;
                    if (hint != null) { oldHint = hint.text; hint.text = Named ? "Rename " + Name + "..." : "Name the spider..."; }
                    me.isTypingChat = true;
                    h.chatTextField.Select();
                    h.PingHUDElement(h.Chat, 0.1f, 1f, 1f);
                    h.typingIndicator.enabled = true;
                }
            }
            if (naming && (me == null || !me.isTypingChat)) EndNaming();     // closed some other way (Escape)
        }

        private static void EndNaming()
        {
            naming = false;
            HUDManager h = HUDManager.Instance;
            TMPro.TMP_Text hint = h != null ? h.chatTextField.placeholder as TMPro.TMP_Text : null;
            if (hint != null && oldHint != null) hint.text = oldHint;
            oldHint = null;
        }

        // true: the line was the name (and the chat box is closed)
        internal static bool Submit(HUDManager h, bool performed)
        {
            if (!naming || !performed) return false;
            PlayerControllerB me = GameNetworkManager.Instance.localPlayerController;
            if (me == null || !me.isTypingChat) { EndNaming(); return false; }
            string want = Clean(h.chatTextField.text);
            EndNaming();
            me.isTypingChat = false;
            h.chatTextField.text = "";
            UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);
            h.typingIndicator.enabled = false;
            if (want.Length > 0 && Stowaway.CanName) Ask(want);
            return true;
        }

        // ask the host to name it
        internal static void Ask(string name)
        {
            PlayerControllerB me = LocalPlayer();
            if (Net.IsHost) { Rename(name, me != null ? me.playerUsername : ""); return; }
            try
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || nm.CustomMessagingManager == null) return;
                using (var w = new Unity.Netcode.FastBufferWriter(128, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(Clean(name));
                    nm.CustomMessagingManager.SendNamedMessage(RenameName, Unity.Netcode.NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: the name was not sent (" + e.Message + ")"); }
        }

        private static readonly System.Collections.Generic.Dictionary<ulong, float> RenamedAt = new System.Collections.Generic.Dictionary<ulong, float>();
        internal static void OnRename(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (!Net.IsHost) return;
                float last; // one name a few seconds per player, so a joiner can't flood the chat
                if (RenamedAt.TryGetValue(sender, out last) && Time.time - last < 3f) return;
                RenamedAt[sender] = Time.time;
                string n; reader.ReadValueSafe(out n);
                string who = "";
                foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                    if (p != null && p.isPlayerControlled && p.actualClientId == sender) { who = p.playerUsername; break; }
                Rename(n, who);
            }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: name message failed: " + e.Message); }
        }

        // from the stowaway's message (clients)
        internal static void Heard(string name, ulong pet)
        {
            Name = name ?? "";
            if (labelled != None && (Name.Length == 0 || labelled != pet)) Unlabel();
            PetId = pet;
            Label();
        }

        // the roaming creature's scan node shows its name
        internal static void Label()
        {
            if (!Named || PetId == None || labelled == PetId) return;
            JumpingSpiderAI a = JumpingSpiderAI.Find(PetId);
            if (a == null) return;
            ScanNodeProperties node = a.GetComponentInChildren<ScanNodeProperties>(true);
            if (node == null) return;
            node.headerText = Name; node.subText = "The crew's jumping spider"; node.nodeType = 0;
            labelled = PetId;
        }

        // the name is gone (it died, or was left behind): the creature that carried it scans as a plain jumping spider again
        private static void Unlabel()
        {
            JumpingSpiderAI a = labelled != None ? JumpingSpiderAI.Find(labelled) : null;
            labelled = None;
            ScanNodeProperties node = a != null ? a.GetComponentInChildren<ScanNodeProperties>(true) : null;
            if (node == null) return;
            node.headerText = "Jumping Spider"; node.subText = ""; node.nodeType = 1;     // as JumpingSpiderEnemy.cs sets it up
        }
    }

    [HarmonyPatch(typeof(GameNetworkManager), nameof(GameNetworkManager.SaveGame))]
    internal static class SpiderPetSavePatch
    {
        private static void Postfix() { SpiderPet.Save(); }
    }

    // pressing Enter while naming: the line is the name, not a chat message
    [HarmonyPatch(typeof(HUDManager), nameof(HUDManager.SubmitChat_performed))]
    internal static class SpiderPetSubmitPatch
    {
        private static bool Prefix(HUDManager __instance, UnityEngine.InputSystem.InputAction.CallbackContext context)
        {
            try { return !SpiderPet.Submit(__instance, context.performed); }
            catch (Exception e) { Plugin.Log.LogWarning("Jumping Spider: naming failed (" + e.Message + ")"); return true; }
        }
    }

    public partial class JumpingSpiderAI
    {
        internal bool Recalled;     // host: the ship is leaving, it runs back

        internal bool MidLeap { get { return InFlight || mood == Mood.Landed; } }                        // host: a leap still finishing
        internal bool Settled { get { return !MidLeap && mood != Mood.Latch && mood != Mood.Perch && !Hoisting; } }   // host: on its own feet on the ground

        internal static JumpingSpiderAI Find(ulong id) { JumpingSpiderAI a; return All.TryGetValue(id, out a) && a != null ? a : null; }

        // neither recalled by the ship nor answering the horn (the horn waits while he is helping someone)
        private bool NotCalledHome { get { return !Recalled && (!HornBound || Saving); } }

        // Host, every frame, from AttackUpdate. True = the run back has dealt with this frame.
        private bool RecallUpdate()
        {
            if (NotCalledHome) return false;
            if (InFlight || mood == Mood.Landed || mood == Mood.Latch || CutOffAiming || LeapingHome) return false;     // a leap finishes; a ride may carry it in
            if (mood == Mood.Perch) { ComeDown("the ship is leaving"); onHull = hullHas = shelterHas = shelterIn = false; return true; }   // (as HullPerch does: its spot is free for others)
            if (mood != Mood.Calm)
            {
                helping = false; hopping = false; pouncing = false; prey = null; dancer = null; jamBox = null;
                victim = null; watching = null; looking = null; fleeUntil = 0f;
                SetMood(Mood.Calm);
            }
            if (shelterHas || hullHas || onHull) { onHull = hullHas = shelterHas = shelterIn = false; }   // running home: its storm shelter is free for others
            Unburden();
            Vector3 home = Stowaway.HomeSpot();
            if (home != Vector3.zero && Flat(transform.position, home) < SpiderPet.BoardRange && Mathf.Abs(home.y - transform.position.y) < 2f) Stowaway.RunIn(this);
            return true;
        }

        partial void TestShortPath(ref bool shortHere);

        // Host, from the AI interval: run for the doors.
        private bool RecallInterval()
        {
            if (NotCalledHome || mood != Mood.Calm) return false;
            Vector3 home = Stowaway.HomeSpot();       // below the catwalk railing, outside the doors
            watching = null;
            if (home != Vector3.zero)
            {
                agent.speed = HornBound ? RunMost : SpiderPet.RecallSpeed;
                // the ground by a facility door may join the ship on foot nowhere (seen on Experimentation): he leaps off it
                if (isOutside && !LeapingHome && Time.time >= homeLook)
                {
                    homeLook = Time.time + 2f;
                    bool shortHere = false; TestShortPath(ref shortHere);       // (testhooks builds only; with no *Test.cs the call is compiled away)
                    if ((shortHere || WalkedOut(home)) && HomeLeap(home, true)) { base.DoAIInterval(); return true; }
                }
                if (!LeapingHome) SetDestinationToPosition(home, false);       // (between the leaps of a chain: left to fly the next)
            }
            base.DoAIInterval();
            return true;
        }
    }
}

namespace SpiderCocoon
{
    // Everything that touches DawnLib's types lives here, so the mod still loads without DawnLib (each method is only compiled when called).
    internal static class SpiderPetStore
    {
        private static int present = -1;
        internal static bool Present { get { if (present < 0) present = BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(Plugin.DawnGuid) ? 1 : 0; return present == 1; } }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static bool Write(string name, bool aboard, string pets, string hammock, int look, string school)
        {
            global::Dawn.PersistentDataContainer c = global::Dawn.DawnLib.GetCurrentContract();
            if (c == null) return false;
            using (new global::Dawn.PersistentDataContainer.EditContext(c))   // one write to disk for both
            {
                if (string.IsNullOrEmpty(name)) { c.Remove(KeyName); c.Remove(KeyAboard); c.Remove(KeyPets); c.Remove(KeyHammock); c.Remove(KeyLook); c.Remove(KeySchool); c.Remove(KeyMate); }
                else { c.Set(KeyName, name); c.Set(KeyAboard, aboard); c.Set(KeyPets, pets ?? ""); c.Set(KeyHammock, hammock ?? ""); c.Set(KeyLook, look); c.Set(KeySchool, school ?? ""); c.Set(KeyMate, CompanionJumper.Blob()); }
            }
            return true;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static bool Read(out string name, out bool aboard)
        {
            name = ""; aboard = false;
            global::Dawn.PersistentDataContainer c = global::Dawn.DawnLib.GetCurrentContract();
            if (c == null) return false;
            string n; bool a;
            if (c.TryGet(KeyName, out n) && n != null) name = n;
            if (c.TryGet(KeyAboard, out a)) aboard = a;
            return true;
        }

        // whether he has a companion (CompanionPair.cs); false when the save is from before that was kept
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static bool ReadMate(out string mate)
        {
            mate = "";
            global::Dawn.PersistentDataContainer c = global::Dawn.DawnLib.GetCurrentContract();
            if (c == null) return false;
            string v; if (!c.TryGet(KeyMate, out v) || v == null) return false;
            mate = v;
            return true;
        }

        // who has petted it how often (JumpingSpiderFavourite.cs)
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static bool ReadPets(out string pets)
        {
            pets = "";
            global::Dawn.PersistentDataContainer c = global::Dawn.DawnLib.GetCurrentContract();
            if (c == null) return false;
            string p; if (c.TryGet(KeyPets, out p) && p != null) pets = p;
            return true;
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static bool ReadHammock(out string hammock)
        {
            hammock = "";
            global::Dawn.PersistentDataContainer c = global::Dawn.DawnLib.GetCurrentContract();
            if (c == null) return false;
            string h; if (c.TryGet(KeyHammock, out h) && h != null) hammock = h;
            return true;
        }

        // its colours (JumpingSpiderColours.cs); false when the save has none
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static bool ReadLook(out int look)
        {
            look = 0;
            global::Dawn.PersistentDataContainer c = global::Dawn.DawnLib.GetCurrentContract();
            return c != null && c.TryGet(KeyLook, out look);
        }

        // what it has learnt by watching the crew (JumpingSpiderSchool.cs)
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static bool ReadSchool(out string school)
        {
            school = "";
            global::Dawn.PersistentDataContainer c = global::Dawn.DawnLib.GetCurrentContract();
            if (c == null) return false;
            string v; if (c.TryGet(KeySchool, out v) && v != null) school = v;
            return true;
        }

        private static global::Dawn.NamespacedKey KeySchool { get { return global::Dawn.NamespacedKey.From("hung_to_dry", "stowaway_school"); } }
        private static global::Dawn.NamespacedKey KeyMate { get { return global::Dawn.NamespacedKey.From("hung_to_dry", "stowaway_mate"); } }
        private static global::Dawn.NamespacedKey KeyLook { get { return global::Dawn.NamespacedKey.From("hung_to_dry", "stowaway_look"); } }
        private static global::Dawn.NamespacedKey KeyHammock { get { return global::Dawn.NamespacedKey.From("hung_to_dry", "stowaway_hammock"); } }
        private static global::Dawn.NamespacedKey KeyPets { get { return global::Dawn.NamespacedKey.From("hung_to_dry", "stowaway_pets"); } }
        private static global::Dawn.NamespacedKey KeyName { get { return global::Dawn.NamespacedKey.From("hung_to_dry", "stowaway_name"); } }
        private static global::Dawn.NamespacedKey KeyAboard { get { return global::Dawn.NamespacedKey.From("hung_to_dry", "stowaway_aboard"); } }
    }
}
