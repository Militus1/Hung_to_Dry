// Spiders slowly repair webs that were cut (Trello "Spiders slowly repair cut webs").
//
// A cut web (a player's shovel/knife, a mod, or anything else that ends in the game's own RemoveWeb) is remembered with the two points it
// was strung between. After WebRepairDelaySeconds, once the spider is calm and close to the spot and nobody is standing near it, the spider
// strings the same strand again, one web at a time (WebRepairIntervalSeconds apart), through the game's own SpawnWebTrapServerRpc (so the
// spacing and nearby-web limits still apply). Webs the ProperBritishButler swept away on purpose are not repaired, so the two never fight.
// Only the spider's owner (the host) keeps the list; the new web reaches everyone through the game's own web message.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class WebRepair
    {
        private const string Tag = "[WEBREPAIR] ";
        private const float NearSpot = 10f;       // the spider must be this close to the old web's middle
        private const float NobodyNear = 8f;      // and no living player this close to it
        private const int MaxTries = 3;           // web refused (too many webs close by, spacing) this many times: forget it
        private const float GiveUpAfter = 600f;   // seconds; a spider that never comes back to the spot forgets the cut web

        internal static ConfigEntry<bool> Enabled;
        internal static ConfigEntry<float> DelaySeconds, IntervalSeconds;

        // A web that was cut: its two end points, when it may be repaired, when it was cut, and how often its repair was refused.
        private sealed class Cut
        {
            public Vector3 A, B;
            public float Due, Born;
            public int Tries;
        }

        // One spider's cut webs. Last = the repair just tried, WebsBefore = its web count before that try, Next = the earliest next try.
        private sealed class Book
        {
            public List<Cut> Cuts = new List<Cut>();
            public float Next;
            public int WebsBefore = -1;
            public Cut Last;
        }

        private static readonly ConditionalWeakTable<SandSpiderAI, Book> Books = new ConditionalWeakTable<SandSpiderAI, Book>();
        // Every web's two end points, noted when the web is made (every game; only the owner's game uses them).
        private static readonly ConditionalWeakTable<SandSpiderWebTrap, Vector3[]> Ends = new ConditionalWeakTable<SandSpiderWebTrap, Vector3[]>();
        // Set by the Butler sweep right before it breaks a web on purpose: that one is not repaired.
        internal static SandSpiderWebTrap SweptOnPurpose;

        internal static void Bind(ConfigFile cfg)
        {
            Enabled = cfg.BindDoc("Webs", "SpidersRepairWebs", true,
                "Spiders slowly string webs again that were cut (by a shovel, knife or anything else). A spider only does it while calm, close to the old spot and with nobody standing near it; webs a Butler swept away are left alone. Only the host's setting matters.");
            DelaySeconds = cfg.BindDoc("Webs", "WebRepairDelaySeconds", 90f,
                new ConfigDescription("Advanced. How long after a web was cut before its spider starts to repair it, in seconds.", new AcceptableValueRange<float>(5f, 600f)));
            IntervalSeconds = cfg.BindDoc("Webs", "WebRepairIntervalSeconds", 30f,
                new ConfigDescription("Advanced. The shortest time between two repairs by the same spider, in seconds.", new AcceptableValueRange<float>(5f, 300f)));
        }

        // Only spiders that lay ordinary webs: not Wesley's plain spider, hatchlings, the trapdoor or the tarantula (they lay none).
        private static bool Eligible(SandSpiderAI s)
            => s != null && !PlainSpider.Is(s) && !Spiderling.Is(s) && !Trapdoor.Applies(s) && !TarantulaSpider.Is(s);

        // Repairs are on and this game runs the (living) spider.
        private static bool Active(SandSpiderAI s)
            => Enabled != null && Enabled.Value && s.IsOwner && !s.isEnemyDead;

        internal static void NoteMade(SandSpiderAI s, Vector3 a, Vector3 b)
        {
            if (s == null || s.webTraps == null || s.webTraps.Count == 0) return;
            SandSpiderWebTrap w = s.webTraps[s.webTraps.Count - 1];
            if (w == null) return;
            if (Ends.TryGetValue(w, out _)) return;   // already noted (a host runs this once per stage of the message)
            Ends.Add(w, new[] { a, b });
        }

        internal static void NoteCut(SandSpiderAI s, int trapId)
        {
            if (s == null || s.webTraps == null || trapId < 0 || trapId >= s.webTraps.Count) return;
            SandSpiderWebTrap w = s.webTraps[trapId];
            if (w == null || !Ends.TryGetValue(w, out Vector3[] ends))
            {
                Plugin.Dbg(Tag + "web cut, but its end points were never noted (w=" + (w != null) + "); cannot repair it.");
                return;
            }
            // The spacing list still holds the cut web, which would keep the spider from ever stringing near it again.
            if (WebSpacing.Table.TryGetValue(s, out WebSpacing.Laid laid))
                laid.Strands.RemoveAll(st => st[0] == ends[0] && st[1] == ends[1]);
            if (!Active(s) || !Eligible(s))
            {
                Plugin.Dbg(Tag + "web cut, not queued: active=" + Active(s) + " eligible=" + Eligible(s) + ".");
                return;
            }
            if (SweptOnPurpose == w)
            {
                SweptOnPurpose = null;
                Plugin.Dbg(Tag + "a Butler swept this web away; not repairing it.");
                return;
            }
            Book b = Books.GetOrCreateValue(s);
            b.Cuts.Add(new Cut { A = ends[0], B = ends[1], Due = Time.time + DelaySeconds.Value, Born = Time.time });
            Plugin.Dbg(Tag + "web cut, repair in " + DelaySeconds.Value.ToString("0") + " s (" + b.Cuts.Count + " waiting).");
        }

        // Why a due repair is waiting, at most once every 10 s per reason, so a repair that never happens explains itself in the log.
        private static string lastWhy;
        private static float nextWhy;
        private static void Wait(string why)
        {
            if (why == lastWhy && Time.time < nextWhy) return;
            lastWhy = why; nextWhy = Time.time + 10f;
            Plugin.Dbg(Tag + "waiting: " + why + ".");
        }

        private static bool PlayerNear(Vector3 p)
        {
            StartOfRound sor = StartOfRound.Instance;
            if (sor == null) return false;
            foreach (PlayerControllerB pl in sor.allPlayerScripts)
                if (pl != null && pl.isPlayerControlled && !pl.isPlayerDead && Vector3.Distance(pl.transform.position, p) < NobodyNear) return true;
            return false;
        }

        internal static void Tick(SandSpiderAI s)
        {
            if (!Active(s) || !Books.TryGetValue(s, out Book b)) return;
            // Last repair attempt: was the web made? (the call can be refused by the spacing or nearby-web limits)
            if (b.Last != null)
            {
                if (s.webTraps.Count > b.WebsBefore)
                {
                    b.Cuts.Remove(b.Last);
                    Plugin.Dbg(Tag + "repaired a web (" + b.Cuts.Count + " still waiting).");
                }
                else if (++b.Last.Tries >= MaxTries)
                {
                    b.Cuts.Remove(b.Last);
                    Plugin.Dbg(Tag + "web refused " + MaxTries + " times; giving it up.");
                }
                b.Last = null;
            }
            b.Cuts.RemoveAll(c => Time.time - c.Born > GiveUpAfter);
            if (b.Cuts.Count == 0 || Time.time < b.Next) return;
            // Calm only: patrolling (0) or resting on the wall (1), not carrying or wrapping anyone, not stunned.
            if (s.currentBehaviourStateIndex > 1 || s.currentlyHeldBody != null || s.spoolingPlayerBody || s.stunNormalizedTimer > 0f)
            {
                Wait("not calm: state " + s.currentBehaviourStateIndex);
                return;
            }
            if (s.webTraps.Count >= s.maxWebTrapsToPlace) { Wait("web limit " + s.webTraps.Count + "/" + s.maxWebTrapsToPlace); return; }
            if (Ceiling.Ambushing(s)) { Wait("ceiling ambush"); return; }
            foreach (Cut c in b.Cuts)
            {
                if (Time.time < c.Due) { Wait("not due for " + (c.Due - Time.time).ToString("0") + " s"); continue; }
                Vector3 mid = (c.A + c.B) * 0.5f;
                float far = Vector3.Distance(s.transform.position, mid);
                if (far > NearSpot) { Wait("spider " + far.ToString("0.0") + " m from the spot (needs " + NearSpot + ")"); continue; }
                if (PlayerNear(mid)) { Wait("a player is within " + NobodyNear + " m of the spot"); continue; }
                float len = Vector3.Distance(c.A, c.B);
                if (Physics.Linecast(c.A, c.B, out RaycastHit hit, StartOfRound.Instance.collidersAndRoomMask) && hit.distance < len - 0.6f)
                {
                    b.Cuts.Remove(c);
                    Plugin.Dbg(Tag + "the spot is blocked now; giving it up.");
                    return;
                }
                b.Last = c;
                b.WebsBefore = s.webTraps.Count;
                b.Next = Time.time + IntervalSeconds.Value;
                s.SpawnWebTrapServerRpc(c.A, c.B);
                return;
            }
        }
    }

    // Every game: note a web's two end points when it is made.
    // guardcheck: ok - only notes webs; a repair is only queued for an Eligible spider (PlainSpider.Is), see NoteCut
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.SpawnWebTrapClientRpc))]
    internal static class WebRepairNoteMadePatch
    {
        private static void Postfix(SandSpiderAI __instance, Vector3 startPosition, Vector3 endPosition)
        {
            try { WebRepair.NoteMade(__instance, startPosition, endPosition); } catch (Exception e) { CaughtLog.Once(e); }
        }
    }

    // Every game: a web is being taken away (the game's own RemoveWeb). Runs before the web is gone, so its ends can still be looked up.
    // guardcheck: ok - queues a repair only for an Eligible spider (PlainSpider.Is)
    [HarmonyPatch(typeof(SandSpiderAI), "RemoveWeb")]
    internal static class WebRepairNoteCutPatch
    {
        private static void Prefix(SandSpiderAI __instance, int trapID)
        {
            try { WebRepair.NoteCut(__instance, trapID); } catch (Exception e) { CaughtLog.Once(e); }
        }
    }

    // The owner's spider: now and then, string a cut web again.
    // guardcheck: ok - WebRepair.Tick works only on spiders that have a repair queue, and a queue is only made for an Eligible spider (PlainSpider.Is)
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.DoAIInterval))]
    internal static class WebRepairTickPatch
    {
        private static void Postfix(SandSpiderAI __instance)
        {
            try { WebRepair.Tick(__instance); } catch (Exception e) { CaughtLog.Once(e); }
        }
    }
}
