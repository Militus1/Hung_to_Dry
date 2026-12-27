// Bob's silk reel (Trello "Bob shoots a web line and reels himself to it"). Only for spots a leap cannot reach: a wall or ledge too high,
// a place too far, a gap too wide, a roof whose leap arc is blocked. The named jumping spider (Bob) spits a line of silk at the spot,
// and is pulled along it in a quick straight flight (about half a second to one second), then lands, clings or perches the usual way.
// The line stays fixed to the spot while he flies, is held a moment and then fades. Never a show-off move: nothing here aims at a player.
//
// The flight is the ordinary leap (Mood.Hop to the ground, Mood.Climb to a wall or ledge) with a flat arc, so every game flies him from the
// mood message the host already sends. What is new is one named message (HungToDry.Reel) that every game draws the line from.
// Plugs in at two places: the jump queue (JumpingSpiderJumps.cs, StartLeg: Reel.Wanted) and the natural tall-wall perch (TryWall in
// JumpingSpiderWalls.cs calls TryReelWall). The host decides. Only the host's setting matters. Log tag: [HTD-REEL].
using System;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class Reel
    {
        internal const string Name = "HungToDry.Reel";
        // tuning, live with the kit on the host: 'set Reel.MaxLen 25'
        internal static float MaxLen = 30f;             // m: the longest line
        internal static float RiseOver = 5f;            // m: a spot higher than this above him is out of leaping reach (a wall perch is 1.2 to 3.6 m)
        internal static float Speed = 16f;              // m/s along the line
        internal static float MinSeconds = 0.5f, MaxSeconds = 1f;   // how long the pull takes, whatever the length
        internal static float Share = 0.25f;            // of the natural wall perches, the share that go for a tall wall when there is one
        internal static float MaxH = 10f, Reach = 18f;  // m: how high up and how far out a tall wall spot is looked for
        internal static float HoldAfter = 0.4f, Fade = 0.6f;   // s the line stays after he lands, then s it takes to fade

        internal static bool TestOff;                   // kit only: switch the reel off for this run without touching the saved setting

        internal static bool On(JumpingSpiderAI s)
        {
            return !TestOff && Net.IsHost && s != null && Plugin.JumpingSpiderReel.Value && SpiderPet.Is(s);
        }

        // a leg that asks for a line, or that a leap cannot do (too far / too high / roof arc blocked), for Bob with the setting on
        internal static bool Wanted(JumpingSpiderAI s, bool asked, bool tooFar, bool blocked)
        {
            return (asked || tooFar || blocked) && On(s);
        }

        // flight time as the leap code wants it: it divides by JumpSpeed when the flight starts, so the pull takes the time worked out here
        internal static float Dur(float len)
        {
            float seconds = Mathf.Clamp(len / Speed, MinSeconds, MaxSeconds);
            return seconds * (JumpingSpiderAI.JumpSpeed > 0f ? JumpingSpiderAI.JumpSpeed : 1f);
        }

        // Host: the line goes out to 'anchor' and he is pulled along it for 'seconds' (the flight's own, after JumpSpeed)
        internal static void Fire(JumpingSpiderAI from, Vector3 anchor, float seconds, string why)
        {
            if (from == null) return;
            Plugin.Dbg("[HTD-REEL] silk line to " + anchor.ToString("F1") + " (" + why + "), " + seconds.ToString("0.00") + " s.");
            Tell(from, anchor, seconds);
            Draw(from, anchor, seconds);
        }

        private static void Tell(JumpingSpiderAI from, Vector3 anchor, float seconds)
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(48, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(from.NetworkObjectId); w.WriteValueSafe(anchor); w.WriteValueSafe(seconds);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-REEL] could not tell the others about the line: " + e.Message); }
        }

        internal static void OnReel(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.JoinerToHost(sender) || Net.IsHost) return;
                ulong id; Vector3 anchor; float seconds;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out anchor); reader.ReadValueSafe(out seconds);
                JumpingSpiderAI a;
                if (JumpingSpiderAI.All.TryGetValue(id, out a) && a != null) Draw(a, anchor, Mathf.Clamp(seconds, 0.1f, 5f));
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-REEL] line message failed: " + e.Message); }
        }

        private static void Draw(JumpingSpiderAI from, Vector3 anchor, float seconds)
        {
            GameObject g = new GameObject("HungToDry_reel");
            g.AddComponent<ReelLine>().Init(from, anchor, seconds);
        }
    }

    // every game: the silk from Bob's mouth to the spot, taut while he is pulled along it, then held a moment and faded
    internal class ReelLine : MonoBehaviour
    {
        private JumpingSpiderAI spider; private Vector3 anchor; private float born, seconds;
        private LineRenderer line; private const int Points = 14;

        internal void Init(JumpingSpiderAI s, Vector3 to, float flight) { spider = s; anchor = to; seconds = flight; born = Time.time; }

        private void LateUpdate()
        {
            float t = Time.time - born;
            if (spider == null || spider.isEnemyDead || t > seconds + Reel.HoldAfter + Reel.Fade) { Destroy(gameObject); return; }
            if (line == null)
            {
                Material m = WebShotLine.SilkMaterial();
                if (m == null) { Destroy(gameObject); return; }
                GameObject o = new GameObject("silk"); o.transform.SetParent(transform, false);
                line = o.AddComponent<LineRenderer>();
                line.useWorldSpace = true; line.positionCount = Points; line.generateLightingData = true;
                line.sharedMaterial = m; line.startWidth = 0.09f; line.endWidth = 0.05f;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                WebSilk.Dress(line, 0.09f, 0.05f);
            }
            Vector3 a = spider.MouthPoint();
            float reach = Mathf.Clamp01(t / WebShot.FlyOut);                              // the silk flies out first
            Vector3 end = Vector3.Lerp(a, anchor, reach);
            float taut = Mathf.Clamp01(t / Mathf.Max(0.1f, seconds));                     // and pulls straight as he is drawn along it
            float sag = Mathf.Min(0.6f, Vector3.Distance(a, anchor) * 0.04f) * (1f - taut) * (1f - reach * 0.5f);
            for (int i = 0; i < Points; i++)
            {
                float k = i / (float)(Points - 1);
                line.SetPosition(i, Vector3.Lerp(a, end, k) + Vector3.down * (Mathf.Sin(k * Mathf.PI) * sag));
            }
            float over = t - seconds - Reel.HoldAfter;
            line.widthMultiplier = over > 0f ? Mathf.Max(0.02f, 1f - over / Reel.Fade) : 1f;
        }
    }

    public partial class JumpingSpiderAI
    {
        // host: a wall too high to leap on, in sight, within Reel.Reach. Looks like TryWall's wall search, but higher up and further out.
        // Reels on to it (a perch like any wall perch). False = none found, nothing started.
        private bool TryReelWall(Vector3 from, bool dry = false)
        {
            StartOfRound s = StartOfRound.Instance; if (s == null || agent == null) return false;
            int mask = s.collidersAndRoomMaskAndDefault;
            Transform ship = s.elevatorTransform;
            Vector3 start0 = mood == Mood.Perch ? from + clingN * 0.6f : from + Vector3.up * 0.8f;
            float first = UnityEngine.Random.value * 360f;
            for (int k = 0; k < 20; k++)
            {
                Vector3 dir = Quaternion.Euler(0f, first + k * 18f, 0f) * Vector3.forward;
                float hgt = UnityEngine.Random.Range(Reel.RiseOver + 0.5f, Reel.MaxH);
                RaycastHit h;
                if (!Physics.Raycast(from + Vector3.up * hgt, dir, out h, Reel.Reach, mask, QueryTriggerInteraction.Ignore)) continue;
                if (Mathf.Abs(h.normal.y) > 0.3f || h.distance < 1.5f) continue;
                if (ship != null && h.transform.IsChildOf(ship)) continue;
                if (IsCruiser(h.collider)) continue;
                if (!GoodSpot(h.point, h.normal, mask)) continue;
                RaycastHit g; Vector3 foot = h.point + h.normal * 0.6f;
                if (!Physics.Raycast(foot, Vector3.down, out g, hgt + 3f, mask, QueryTriggerInteraction.Ignore)) continue;   // ground at the foot, to come down on
                if (foot.y - g.point.y < Reel.RiseOver) continue;                           // not high enough to need a line
                if (IsWet(h.point + Vector3.down * 0.6f)) continue;
                Vector3 to = h.point + h.normal * WallGap;
                if (Vector3.Distance(from, to) > Reel.MaxLen) continue;
                if (Physics.Linecast(start0, to + h.normal * 0.4f, mask, QueryTriggerInteraction.Ignore)) continue;           // the line must reach it
                if (MeteorWatch.Unsafe(to)) continue;
                if (CompanyNav.Barred(to)) continue;
                if (dry) { LastWall = "tall wall " + h.collider.name + " at " + to.ToString("F1") + " from " + from.ToString("F1"); return true; }
                ReelOnTo(to, h.normal, g.point, h.collider.name);
                return true;
            }
            if (dry) LastWall = "tall wall: nothing found";
            return false;
        }

        // host: the reel on to a wall spot (Mood.Climb with a flat arc; Clung makes it a perch)
        private void ReelOnTo(Vector3 to, Vector3 n, Vector3 ground, string what)
        {
            Vector3 from = transform.position;
            leapFrom = from; leapTo = to; clingN = n; clingR = 30f; trunkAt = ground; onWall = true;
            float len = Vector3.Distance(from, to);
            leapDur = Reel.Dur(len); leapArc = 0f;
            hopping = false; watching = null; moveTowardsDestination = false;
            if (agent.enabled) { if (agent.isOnNavMesh) agent.ResetPath(); agent.enabled = false; }
            SetMood(Mood.Climb);
            LastWall = what + " at " + to.ToString("F1") + " (" + len.ToString("0.0") + " m, " + (to.y - ground.y).ToString("0.0") + " m up, by silk line)";
            Reel.Fire(this, to, leapDur, "a tall wall " + what);
        }
    }
}
