// Keeps hung cocoons within reach of a rescuer standing on the floor.
//
// Two things could leave a victim hanging far too high in a tall room:
// 1. Where the spider hangs them. The game's spider hangs its catch right where it wrapped them, from the ceiling above; if it
//    does not, it climbs a wall to 2 m under the ceiling (SandSpiderAI.GetWallPositionForSpiderMesh) and hangs them from there.
//    HangMaxCeilingMeters rules rooms with a higher ceiling out: there the spider skips the on-the-spot hang, takes the victim
//    to the nearest spot with a low enough ceiling (within about 35 m), and only hangs them where it is if there is none.
// 2. How high the cocoon ends up. The hanging height used to be "never lower than where the spider carried the body", which on
//    a tall wall is near the ceiling, and the game's hang rope has a fixed length, so a rope top far up a ceiling pulls the
//    cocoon up to a rope's length under it. Plan() now measures from the floor the spider walks on, and FitRope() keeps the rope's
//    top within a rope's length of the cocoon (the same fix the tree hang already uses), then checks where it settled.
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class HangHeight
    {
        private sealed class Carry
        {
            public DeadBodyInfo Body;      // the victim this was worked out for
            public Transform Node;         // the low-ceiling spot it is taking them to (null = none chosen)
            public Transform OldHome;      // the spider's own home spot, put back after the hang
            public bool None;              // looked, found nowhere: hang where it is
            public int Redirects;          // times the stuck / too-long safety net sent it on to a better spot instead (NestRooms)
            public float GraceUntil;       // the too-long safety net waits until then
        }

        private static readonly ConditionalWeakTable<SandSpiderAI, Carry> Carries = new ConditionalWeakTable<SandSpiderAI, Carry>();
        private const float SearchMeters = 35f;   // how far (straight line) it looks for a lower ceiling
        private const float PathMeters = 50f;     // and how far it will walk to get there
        internal const float MinRoom = 3.2f;       // the hang needs this much room between floor and ceiling
        private const float AboveCeiling = 3f;    // how far into the ceiling the rope's top may be moved to lift a sagging cocoon

        // Height of the ceiling over a spot on the floor (metres); +infinity when there is none within 30 m.
        internal static float CeilingOver(Vector3 floorSpot)
        {
            RaycastHit hit;
            if (Physics.Raycast(floorSpot + Vector3.up * 0.2f, Vector3.up, out hit, 30f, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore))
                return hit.distance + 0.2f;
            return float.PositiveInfinity;
        }

        private static bool Applies(SandSpiderAI s)
        {
            return s != null && !s.isEnemyDead && !PlainSpider.Is(s) && !Spiderling.Is(s) && s.currentlyHeldBody != null
                && NestRooms.Active && !Cocoon.SpiderOutdoors(s) && IsPlayersBody(s.currentlyHeldBody);
        }

        // Only a player's body needs a good spot (someone has to reach it to cut it down). Another mod's decoration body
        // (Arachnophilia's nest bodies) is hung where the game hangs it, without the long carry.
        internal static bool IsPlayersBody(DeadBodyInfo b)
        {
            foreach (GameNetcodeStuff.PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                if (p != null && p.deadBody == b) return true;
            return false;
        }

        // Taking a victim to a spot it chose (NestRooms leaves its home alone meanwhile).
        internal static bool Carrying(SandSpiderAI s)
        {
            Carry c;
            return s != null && Carries.TryGetValue(s, out c) && c.Node != null && c.Body != null && c.Body == s.currentlyHeldBody;
        }

        private static Carry CarryFor(SandSpiderAI s)
        {
            Carry c = Carries.GetOrCreateValue(s);
            if (c.Body != s.currentlyHeldBody) { c.Body = s.currentlyHeldBody; c.Node = null; c.None = false; c.Redirects = 0; c.GraceUntil = 0f; }
            return c;
        }

        // The "carried too long" safety net (Plugin.cs) holds off while this is true: the spider was just sent on to a better spot.
        internal static bool InGrace(SandSpiderAI s)
        {
            Carry c;
            return s != null && Carries.TryGetValue(s, out c) && c.Body == s.currentlyHeldBody && Time.time < c.GraceUntil;
        }

        // The stuck / too-long safety net is about to hang the victim where the spider stands. If that spot is no good (tall or
        // catwalk room) and a good one is close, send the spider there instead (twice at most per victim) and return true.
        internal static bool Redirect(SandSpiderAI s, string reason)
        {
            if (!Applies(s) || !s.IsOwner) return false;
            string why = NestRooms.WhyBadHang(s.transform.position);
            if (why == null) return false;
            Carry c = CarryFor(s);
            if (c.Redirects >= 2)
            {
                Plugin.Log.LogInfo("Spider " + reason + " in a bad spot (" + why + ") and was already sent on twice: it hangs its victim here.");
                return false;
            }
            float len;
            Transform node = NestRooms.FindGood(s, s.transform.position, SearchMeters, PathMeters, true, out len);
            if (node == null || Vector3.Distance(OnFloor(node.position), s.transform.position) < 3f)
            {
                Plugin.Log.LogInfo("Spider " + reason + " in a bad spot (" + why + ") and there is no better one close by: it hangs its victim here.");
                return false;
            }
            c.Redirects++;
            c.Node = node;
            c.None = false;
            c.GraceUntil = Time.time + 25f;
            if (c.OldHome == null) c.OldHome = s.homeNode;
            s.homeNode = node;
            if (s.patrolHomeBase != null && s.patrolHomeBase.inProgress) s.StopSearch(s.patrolHomeBase);
            s.lookingForWallPosition = false;
            s.gotWallPositionInLOS = false;
            s.reachedWallPosition = false;
            Plugin.Log.LogInfo("Spider " + reason + " in a bad spot (" + why + "): instead of hanging its victim here it carries them "
                + len.ToString("0") + " m on, to a better one.");
            return true;
        }

        // The game's own wall search (GetWallPositionForSpiderMesh), but from any spot on the floor. Writes the spider's
        // wallPosition, wallNormal and floorPosition; the spider then walks to floorPosition and climbs to wallPosition.
        private static bool WallFrom(SandSpiderAI s, Vector3 origin)
        {
            float up = 6f;
            RaycastHit hit;
            if (Physics.Raycast(origin, Vector3.up, out hit, 22f, StartOfRound.Instance.collidersAndRoomMask, QueryTriggerInteraction.Ignore))
                up = hit.distance - 2f;
            float yRot = RoundManager.Instance.YRotationThatFacesTheNearestFromPosition(origin + Vector3.up * up, 10f);
            if (yRot == -777f) return false;
            Ray ray = new Ray(origin + Vector3.up * up, Quaternion.Euler(0f, yRot, 0f) * Vector3.forward);
            if (!Physics.Raycast(ray, out hit, 10.1f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return false;
            Vector3 wall = ray.GetPoint(hit.distance - 0.2f);
            RaycastHit down;
            if (!Physics.Raycast(wall, Vector3.down, out down, 7f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) return false;
            s.wallPosition = wall;
            s.wallNormal = hit.normal;
            s.floorPosition = down.point;
            return true;
        }

        private static Vector3 OnFloor(Vector3 p)
        {
            NavMeshHit nh;
            return NavMesh.SamplePosition(p, out nh, 2f, NavMesh.AllAreas) ? nh.position : p;
        }

        // Runs where the game looks for the wall to hang a victim from (on the spider's owner only, from DoAIInterval).
        // Returns false to skip the game's own search; result is then the search's answer.
        internal static bool WallSearch(SandSpiderAI s, ref bool result)
        {
            if (!Applies(s)) return true;
            Carry c = CarryFor(s);
            if (c.None) return true;
            Vector3 here = s.transform.position;
            if (c.Node == null)
            {
                string why = NestRooms.WhyBadHang(here);
                if (why == null) return true;
                float len;
                Transform node = NestRooms.FindGood(s, here, SearchMeters, PathMeters, true, out len);
                if (node == null)
                {
                    c.None = true;
                    Plugin.Log.LogInfo("Spider: this is no place to hang a victim (" + why + ") but no better spot is within reach, so it hangs them here, low enough to cut down.");
                    return true;
                }
                c.Node = node;
                if (c.OldHome == null) c.OldHome = s.homeNode;
                Plugin.Log.LogInfo("Spider: this is no place to hang a victim (" + why + "); it carries them " + len.ToString("0") + " m to a spot with a "
                    + CeilingOver(OnFloor(node.position)).ToString("0.0") + " m ceiling.");
            }
            if (Vector3.Distance(here, c.Node.position) > 7f)
            {
                // Make that spot its home for now: the game's carrying code walks it home and starts this search again once
                // within 7 m of it.
                s.homeNode = c.Node;
                s.lookingForWallPosition = false;
                result = false;
                return false;
            }
            if (NestRooms.WhyBadHang(here) == null) return true; // there, and in a good spot: the game's own search
            if (WallFrom(s, OnFloor(c.Node.position))) { result = true; return false; }
            return true;
        }

        // Owner only, before the game's DoAIInterval (see HangEarlyLimitPatch): skip the on-the-spot hang under a too-high ceiling,
        // and stop at the first low enough ceiling on the way to the spot it chose (a carry that takes too long is hung wherever
        // the spider is, see CarryTimeoutSeconds, so the shorter the walk the better).
        internal static void Interval(SandSpiderAI s)
        {
            if (s == null || !s.IsOwner || s.currentBehaviourStateIndex != 1 || !s.spooledPlayerBody || !Applies(s)) return;
            float ceil = CeilingOver(s.transform.position);
            if (!s.decidedChanceToHangBodyEarly)
            {
                string why = NestRooms.WhyBadHang(s.transform.position);
                if (why == null) return;
                s.decidedChanceToHangBodyEarly = true;
                Plugin.Log.LogInfo("Spider: wrapped its victim in a bad spot (" + why + "), so it does not hang them here; it carries them off to hang from a wall.");
                return;
            }
            Carry c;
            if (s.lookingForWallPosition || !Carries.TryGetValue(s, out c) || c.Body != s.currentlyHeldBody || c.Node == null) return;
            if (ceil < MinRoom || NestRooms.WhyBadHang(s.transform.position) != null) return;
            c.Node = null;
            if (s.patrolHomeBase != null && s.patrolHomeBase.inProgress) s.StopSearch(s.patrolHomeBase);
            s.lookingForWallPosition = true;
            s.gotWallPositionInLOS = false;
            s.reachedWallPosition = false;
            Plugin.Log.LogInfo("Spider: passing under a " + ceil.ToString("0.0") + " m ceiling, low enough: it hangs its victim here.");
        }

        // Called on every game when a victim is hung up: the spider's owner gets its own home spot back.
        internal static void Hung(SandSpiderAI s)
        {
            Carry c;
            if (s == null || !Carries.TryGetValue(s, out c)) return;
            if (s.IsOwner && c.OldHome != null) s.homeNode = c.OldHome;
            c.OldHome = null; c.Node = null; c.Body = null; c.None = false;
        }

        // Where to hang the victim: the rope's top (the ceiling, or a point above when there is none) and the victim's spot,
        // measured from the floor the spider walks on. False = leave it to the game (no room to lift the body).
        internal static bool Plan(SandSpiderAI s, DeadBodyInfo held, float height, out Vector3 top, out Vector3 spot, out float floorY, out float ceilY)
        {
            Vector3 bodyPos = held.bodyParts[6].transform.position;
            top = spot = Vector3.zero;
            float walkY = s.transform.position.y; // the spider's nav agent: on the walkable floor, also while its body is up a wall
            RaycastHit floor;
            floorY = Physics.Raycast(bodyPos + Vector3.up * 0.3f, Vector3.down, out floor, 30f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)
                ? floor.point.y : walkY;
            // The ray from the body can pass through a grate or catwalk (to a floor far below), or stop on a shelf or ledge:
            // then trust the level the spider walks on.
            if (Mathf.Abs(floorY - walkY) > 1f) floorY = walkY;
            RaycastHit hit;
            bool gotCeil = Physics.Raycast(s.abdomen.position, Vector3.up, out hit, 25f, StartOfRound.Instance.collidersAndRoomMaskAndDefault);
            ceilY = gotCeil ? hit.point.y : float.PositiveInfinity;
            // Tight spaces (stacked catwalks, low ceilings): there is no room to lift the body, so let the game hang it its own way.
            if (gotCeil && ceilY - floorY < MinRoom) return false;
            float y = floorY + height;
            if (gotCeil) y = Mathf.Min(y, ceilY - 0.5f); // keep a little web showing under the ceiling
            y = Mathf.Max(y, floorY + 0.5f);
            spot = new Vector3(bodyPos.x, y, bodyPos.z);
            top = gotCeil ? hit.point : new Vector3(bodyPos.x, y + 6f, bodyPos.z);
            Plugin.Dbg("Hang plan: floor y " + floorY.ToString("0.00") + " (spider walks at " + walkY.ToString("0.00") + ", body carried at " + bodyPos.y.ToString("0.00")
                + "), ceiling " + (gotCeil ? (ceilY - floorY).ToString("0.0") + " m up" : "none within 25 m") + ", victim at " + (y - floorY).ToString("0.0") + " m.");
            return true;
        }

        // Decoration bodies (another mod's, not a player's) are hung wherever the spider happens to stand, which at the nest is the
        // same spot every time. If a cocoon already hangs within the spacing of this one, move the hang point sideways to the nearest
        // free place in the same room (clear line from here, floor under it, and room above). Player cocoons are never moved: the
        // caller (SpiderHangPatch) only asks for decoration bodies.
        private static readonly float[] SpreadRings = { 3.2f, 4.2f, 5.2f };

        internal static void Spread(DeadBodyInfo held, ref Vector3 top, ref Vector3 spot, float floorY)
        {
            DeadBodyInfo[] bodies = Object.FindObjectsOfType<DeadBodyInfo>();
            int hungN = 0; float nearest = float.PositiveInfinity;
            foreach (DeadBodyInfo b in bodies)
            {
                if (b == null || b == held || b.bodyParts == null || b.bodyParts.Length == 0) continue;
                if (b.attachedTo != null) hungN++;
                Vector3 bp = b.bodyParts[0].transform.position;
                nearest = Mathf.Min(nearest, Vector2.Distance(new Vector2(bp.x, bp.z), new Vector2(spot.x, spot.z)));
            }
            Plugin.Log.LogInfo("Hang spacing check: " + bodies.Length + " bodies in the level, " + hungN + " hung, nearest " + (float.IsInfinity(nearest) ? "-" : nearest.ToString("0.0") + " m") + ".");
            if (HangWallReachPatch.Free(spot, bodies, held)) return;
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            float drop = top.y - spot.y;
            foreach (float r in SpreadRings)
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45f * Mathf.Deg2Rad;
                    Vector3 p = spot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    if (Physics.Linecast(spot, p, mask, QueryTriggerInteraction.Ignore)) continue;           // a wall in between
                    NavMeshHit nav;
                    if (!NavMesh.SamplePosition(new Vector3(p.x, floorY, p.z), out nav, 0.8f, NavMesh.AllAreas) || Mathf.Abs(nav.position.y - floorY) > 0.6f) continue;
                    if (!HangWallReachPatch.Free(p, bodies, held)) continue;
                    RaycastHit up;
                    Vector3 t = Physics.Raycast(p, Vector3.up, out up, drop + 2f, mask, QueryTriggerInteraction.Ignore) ? up.point : p + Vector3.up * drop;
                    if (t.y - p.y < 0.4f) continue;
                    top = t;
                    spot = p;
                    Plugin.Log.LogInfo("Hang: a cocoon already hangs here, so this one hangs " + r.ToString("0.0") + " m to the side.");
                    return;
                }
        }

        // The game's hang rope has a fixed length: a top further up than that pulls the cocoon up to a rope's length under it.
        // Keep the top within reach of the rope, then check where the cocoon settles and correct the top (as the tree hang does).
        internal static void FitRope(SetLineRendererPoints line, Vector3 spot, float floorY, float ceilY)
        {
            if (line == null || line.target == null) return;
            float ropeLen = line.anchor != null ? Vector3.Distance(line.anchor.position, line.target.position) : 0f;
            if (ropeLen < 2f) ropeLen = 8f;
            Vector3 top = line.transform.position;
            float maxTop = spot.y + ropeLen - 0.4f;
            Plugin.Dbg("Hang: rope " + ropeLen.ToString("0.0") + " m, top " + (top.y - floorY).ToString("0.0") + " m up, victim at " + (spot.y - floorY).ToString("0.0") + " m.");
            if (top.y > maxTop)
            {
                line.transform.position = new Vector3(top.x, maxTop, top.z);
                Plugin.Log.LogInfo("Hang: the ceiling is " + (float.IsInfinity(ceilY) ? "out of sight" : (ceilY - floorY).ToString("0.0") + " m up")
                    + ", further than the rope reaches (" + ropeLen.ToString("0.0") + " m), so its top is hung lower.");
            }
            if (Plugin.DebugLogging.Value)
            {
                try
                {
                    string parts = "";
                    foreach (Component c in line.GetComponentsInChildren<Component>(true))
                        if (!(c is Transform)) parts += " " + c.gameObject.name + ":" + c.GetType().Name;
                    Plugin.Dbg("Hang rope parts: root '" + line.gameObject.name + "', anchor '" + (line.anchor != null ? line.anchor.name : "none") + "' (is root " + (line.anchor == line.transform)
                        + "), target '" + line.target.name + "' |" + parts);
                }
                catch (System.Exception swallowed) { CaughtLog.Once(swallowed); }
            }
            CocoonRunner.Run(Settle(line, floorY, spot.y - floorY, ceilY));
        }

        private static IEnumerator Settle(SetLineRendererPoints line, float floorY, float h, float ceilY)
        {
            float want = floorY + h;
            for (int pass = 0; pass < 5; pass++)
            {
                yield return new WaitForSeconds(pass == 0 ? 1.2f : 0.8f);
                if (line == null || line.target == null) yield break;
                float off = line.target.position.y - want;
                if (Mathf.Abs(off) < 0.3f) continue;   // fine for now; it may still be swinging or sagging, so look again next pass
                Vector3 top = line.transform.position;
                // Under a low ceiling the cocoon sags well below the set height with the rope's top at the ceiling, so the top may
                // go up to AboveCeiling m into the ceiling (the strand then simply runs up into it).
                float newTop = Mathf.Clamp(top.y - off, want + 2f, Mathf.Min(ceilY + AboveCeiling, top.y + 6f));
                if (Mathf.Abs(newTop - top.y) < 0.05f) continue;
                line.transform.position = new Vector3(top.x, newTop, top.z);
                Plugin.Dbg("Hang: cocoon settled " + off.ToString("0.0") + " m off its height; rope top moved to " + (newTop - floorY).ToString("0.0") + " m up.");
            }
            yield return new WaitForSeconds(0.8f);
            if (line != null && line.target != null)
                Plugin.Log.LogInfo("Hang: cocoon is " + (line.target.position.y - floorY).ToString("0.0") + " m above the floor (wanted " + h.ToString("0.0") + ").");
        }
    }

    // Right after wrapping its catch the game's spider hangs it on the spot (DoAIInterval, "decidedChanceToHangBodyEarly", a 150 in
    // 100 chance, so always). Under a ceiling higher than HangMaxCeilingMeters, mark that early hang as already decided (not done),
    // so the spider carries the victim on and hangs them from a wall instead, where HangCeilingLimitPatch picks a lower room.
    // guardcheck: ok - HangHeight.Applies guards with PlainSpider.Is
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.DoAIInterval))]
    internal static class HangEarlyLimitPatch
    {
        private static void Prefix(SandSpiderAI __instance)
        {
            try { HangHeight.Interval(__instance); }
            catch (System.Exception e) { Plugin.Log.LogError("[HTD-E006] HangEarlyLimitPatch failed: " + e); }
        }
    }

    // The game looks for a hang wall up to 10 m away. Other mods can stretch that (Arachnophilia makes it 100 m), and the spider then
    // carries its wrapped victim to a far wall our hang rules never planned for. While it carries a wrapped body, a wall further than
    // MaxWallMeters counts as no wall (in the game's own range this changes nothing). Last, after every other patch on the search.
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.GetWallPositionForSpiderMesh))]
    internal static class HangWallReachPatch
    {
        private const float MaxWallMeters = 12f;
        private static bool logged;

        [HarmonyPriority(Priority.Last)]
        private static void Postfix(SandSpiderAI __instance, ref bool __result)
        {
            try
            {
                SandSpiderAI s = __instance;
                if (!__result || PlainSpider.Is(s) || s.currentlyHeldBody == null || !s.spooledPlayerBody) return;
                float d = UnityEngine.Vector3.Distance(s.transform.position, s.wallPosition);
                if (d > MaxWallMeters)
                {
                    __result = false;
                    if (!logged) { logged = true; Plugin.Log.LogInfo("Spider: skipped a hang wall " + d.ToString("0") + " m away (another mod widened the wall search); it looks for a nearer one."); }
                    return;
                }
                Spread(s);
                FootOnFloor(s);
            }
            catch (System.Exception swallowed) { CaughtLog.Once(swallowed); }
        }

        // The foot of the climb is whatever lies straight under the wall spot, and that can be the top of a storage shelf or a crate.
        // The climb only starts once the body is within 0.7 m of it, so the spider then stood below it until the stuck check hung its
        // victim. Step out from the wall to the first floor it can walk to; if there is none, keep the game's spot.
        private static void FootOnFloor(SandSpiderAI s)
        {
            NavMeshHit nav;
            if (!s.agent.enabled) return;
            NavMeshPath path = new NavMeshPath();
            if (NavMesh.SamplePosition(s.floorPosition, out nav, 0.7f, NavMesh.AllAreas))
            {
                // Close to the walkable floor is not enough: from 0.4 m off it the game finds no path there and the body stops.
                // Put the spot on the floor itself.
                if (s.agent.CalculatePath(nav.position, path) && path.status == NavMeshPathStatus.PathComplete)
                {
                    s.floorPosition = nav.position;
                    return;
                }
            }
            for (float far = 0.5f; far <= 3f; far += 0.5f)
            {
                RaycastHit down;
                if (!Physics.Raycast(s.wallPosition + s.wallNormal * far, Vector3.down, out down, 7f,
                    StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) continue;
                if (!NavMesh.SamplePosition(down.point, out nav, 0.7f, NavMesh.AllAreas)) continue;
                if (!s.agent.CalculatePath(nav.position, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                Plugin.Log.LogInfo("Spider: something stands under its hang wall, so it climbs from the floor " + far.ToString("0.0") + " m in front of it.");
                s.floorPosition = nav.position;
                return;
            }
        }

        // The game always picks the wall nearest to where the spider stands, so every body it brings home (Arachnophilia's nest
        // bodies, or several victims) hangs in one bunch. If a body already hangs within Spacing of the chosen spot, slide the spot
        // along the wall to the nearest free place that still has wall and floor; if there is none, keep the game's spot.
        private const float Spacing = 3f;
        private static readonly float[] Slides = { 3.2f, -3.2f, 5f, -5f, 7f, -7f };

        private static void Spread(SandSpiderAI s)
        {
            DeadBodyInfo[] bodies = Object.FindObjectsOfType<DeadBodyInfo>();
            if (Free(s.wallPosition, bodies, s.currentlyHeldBody)) return;
            Vector3 along = Vector3.Cross(Vector3.up, s.wallNormal);
            if (along.sqrMagnitude < 0.01f) return;
            along.Normalize();
            int wallMask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            foreach (float k in Slides)
            {
                Vector3 p = s.wallPosition + along * k;
                // still against a wall: from 1 m out, straight back in
                RaycastHit hit;
                if (!Physics.Raycast(p + s.wallNormal * 1f, -s.wallNormal, out hit, 1.5f, wallMask, QueryTriggerInteraction.Ignore)) continue;
                Vector3 wall = hit.point + s.wallNormal * 0.2f;
                if (!Free(wall, bodies, s.currentlyHeldBody)) continue;
                RaycastHit down;
                if (!Physics.Raycast(wall, Vector3.down, out down, 7f, wallMask, QueryTriggerInteraction.Ignore)) continue;
                NavMeshHit nav;
                if (!NavMesh.SamplePosition(down.point, out nav, 1f, NavMesh.AllAreas)) continue;
                s.wallPosition = wall;
                s.wallNormal = hit.normal;
                s.floorPosition = down.point;
                Plugin.Log.LogInfo("Spider: a body already hangs there; it hangs this one " + Mathf.Abs(k).ToString("0") + " m along the wall.");
                return;
            }
        }

        internal static bool Free(Vector3 at, DeadBodyInfo[] bodies, DeadBodyInfo held)
        {
            Vector2 a = new Vector2(at.x, at.z);
            foreach (DeadBodyInfo b in bodies)
            {
                if (b == null || b == held || b.attachedTo == null || b.bodyParts == null || b.bodyParts.Length == 0) continue;
                Vector3 bp = b.bodyParts[0].transform.position;
                if (Mathf.Abs(bp.y - at.y) > 8f) continue; // another floor
                if (Vector2.Distance(a, new Vector2(bp.x, bp.z)) < Spacing) return false;
            }
            return true;
        }
    }

    // A spider carrying a victim looks for the wall to hang them from: rule out rooms whose ceiling is too high (HangHeight.WallSearch).
    // guardcheck: ok - HangHeight.Applies guards with PlainSpider.Is
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.GetWallPositionForSpiderMesh))]
    internal static class HangCeilingLimitPatch
    {
        private static bool Prefix(SandSpiderAI __instance, ref bool __result)
        {
            try { return HangHeight.WallSearch(__instance, ref __result); }
            catch (System.Exception e) { Plugin.Log.LogError("[HTD-E007] HangCeilingLimitPatch failed: " + e); return true; }
        }
    }
}
