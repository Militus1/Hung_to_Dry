// The apparatus is a power core and gives off some warmth (Militus, 26 Dec 2026). With one lying loose in the ship and a finished den
// (or hammock), Bob walks over to it and drags it, slowly and backwards, to a clear spot beside his home. It is also a heat source for
// his cold level (JumpingSpiderSnowRain.cs). It stays an ordinary item all along: anybody may pick it up, and once somebody has moved it
// after him he leaves it be until the next day. The host decides; the walk goes out with the rest of his trips and the item follows him
// on every game. Log tag: [HTD-BOBHEAT].
using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class Stowaway
    {
        internal const string HeatName = "HungToDry.BobApparatus";
        private const byte RoamGrab = 16, RoamDrag = 17;            // two more trip kinds: over to the apparatus, and hauling it home
        internal static float HeatRadius = 3f, DragPace = 0.45f;    // m; m a second
        private const float Reach = 0.65f;                          // from his spot to the middle of what he drags
        private const float GrabTime = 1f, DragRest = 0.5f;         // s taking hold; s at the far end before he lets go
        private const float NearEnough = 1.8f;                      // one this near his home is near enough already

        internal static ConfigEntry<bool> DragsApparatus;
        private static LungProp hauled;                             // every game: the one being dragged
        private static ulong hauledId;
        private static bool gripped;                                // host: he has taken hold of it (only then is it one he moved)
        private static Vector3 haulTo;                              // host: where it is to end up (ship's own)
        private static float haulLook, haulSend;                    // host
        private static int haulDay = -1;                            // host: the day (and the game) the two lists below are about
        private static StartOfRound haulFor;
        private static readonly Dictionary<ulong, Vector3> leftAt = new Dictionary<ulong, Vector3>();   // host: where he put each down (ship's own)
        private static readonly HashSet<ulong> leftAlone = new HashSet<ulong>();                        // host: somebody moved it after him

        private static LungProp[] cores = new LungProp[0];          // for the heat: looked up now and then, asked about every frame
        private static float coresAt;

        internal static void BindHeat(ConfigFile c)
        {
            DragsApparatus = c.BindDoc("Jumping", "PetDragsApparatus", true,
                "The apparatus is a power core and gives off some warmth: with one lying loose in the ship and his den finished, the named jumping spider drags it over beside his den, warms up by it when he is cold, and now and then curls up against it (false = none of this). Only the host's setting matters.");
            JumpingSpiderAI.HeatSources.Add(ByApparatus);
        }

        // is this spot (world) warmed by an apparatus?
        private static bool ByApparatus(Vector3 at)
        {
            if (!DragsApparatus.Value) return false;
            if (Time.time >= coresAt) { coresAt = Time.time + 5f; cores = UnityEngine.Object.FindObjectsOfType<LungProp>(); }
            foreach (LungProp l in cores)
                // (one still plugged into the facility is not counted; one loaded with the ship may still say it is docked)
                if (l != null && !l.deactivated && (l.transform.position - at).sqrMagnitude <= HeatRadius * HeatRadius
                    && (!l.isLungDocked || StartOfRound.Instance.shipInnerRoomBounds.bounds.Contains(l.transform.position))) return true;
            return false;
        }

        private static bool Hauling { get { return state == State.Roam && (roamKind == RoamGrab || roamKind == RoamDrag); } }

        private static bool Held(GrabbableObject g) { return g.isHeld || g.isHeldByEnemy || g.parentObject != null; }

        // lying still in the ship room
        private static bool Loose(StartOfRound s, LungProp l)
        {
            return l != null && !l.deactivated && l.grabbable && !Held(l) && l.fallTime >= 1f && l.NetworkObject != null && l.NetworkObject.IsSpawned
                && s.shipInnerRoomBounds != null && s.shipInnerRoomBounds.bounds.Contains(l.transform.position);
        }

        // ---- host ----
        // every tick, from Stowaway.Tick
        private static void HeatTick()
        {
            if (!Net.IsHost) return;
            StartOfRound s = StartOfRound.Instance;
            if (s == null || Ship == null) return;
            if (s != haulFor || s.gameStats.daysSpent != haulDay) { haulFor = s; haulDay = s.gameStats.daysSpent; leftAt.Clear(); leftAlone.Clear(); }
            if (hauledId != 0UL) { Haul(s); return; }
            if (Time.time < haulLook) return;
            haulLook = Time.time + 1f;
            NoticeMoved();
            if (DragsApparatus.Value && SpiderHammock.Finished && !Napping && NapFree(s)) StartHaul(s);
        }

        // one he put down that has since been picked up or shifted: leave it be today
        private static void NoticeMoved()
        {
            foreach (var p in leftAt)
            {
                NetworkObject o;
                if (leftAlone.Contains(p.Key) || !NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(p.Key, out o)) continue;
                GrabbableObject g = o.GetComponent<GrabbableObject>();
                if (g != null && (Held(g) || (Ship.InverseTransformPoint(g.transform.position) - p.Value).sqrMagnitude > 0.25f))
                {
                    leftAlone.Add(p.Key);
                    Plugin.Log.LogInfo("[HTD-BOBHEAT] somebody moved the apparatus: left alone till tomorrow.");
                }
            }
        }

        private static void StartHaul(StartOfRound s)
        {
            haulLook = Time.time + 15f;                             // (nothing to do, or no way: not again for a while)
            Vector3 corner = Ship.TransformPoint(Corner());
            Vector3 home = SpiderHammock.Den ? corner : Ship.TransformPoint(SpiderHammock.Foot);
            LungProp[] all = UnityEngine.Object.FindObjectsOfType<LungProp>();
            foreach (LungProp l in all)
            {
                if (!Loose(s, l) || leftAlone.Contains(l.NetworkObjectId)) continue;
                Vector3 at = l.transform.position;
                at.y = corner.y;
                // (not one on a shelf or the desk, and not to a hammock on another floor)
                if (l.transform.position.y - corner.y > l.itemProperties.verticalOffset + 0.3f || Mathf.Abs(home.y - corner.y) > 0.5f || FlatFar(at, home) <= NearEnough) continue;
                Vector3 spot, stand, end;
                if (!SpotBeside(corner, home, l, all, out spot, out stand, out end)) continue;
                hauled = l; hauledId = l.NetworkObjectId; gripped = false; haulTo = Ship.InverseTransformPoint(spot);
                roamKind = RoamGrab; roamWho = NoRider; greet = false;
                SetPath(State.Roam, new[] { corner, stand, stand + (at - stand).normalized * 0.01f, corner }, new[] { 0f, -30f, 0f });
                Plugin.Log.LogInfo("[HTD-BOBHEAT] off to fetch the apparatus at " + Ship.InverseTransformPoint(at).ToString("F2") + " to " + haulTo.ToString("F2") + ".");
                return;
            }
        }

        private static float FlatFar(Vector3 a, Vector3 b) { return new Vector2(a.x - b.x, a.z - b.z).magnitude; }

        // A clear floor spot beside his home for it (all world): not in the den's mouth, by the lever, the terminal or the doors, with a
        // straight haul to it. 'stand' is where he takes hold, 'end' where he stops (he walks backwards, so he ends beyond the spot).
        private static bool SpotBeside(Vector3 corner, Vector3 home, LungProp it, LungProp[] all, out Vector3 spot, out Vector3 stand, out Vector3 end)
        {
            Vector3 from = it.transform.position;
            from.y = corner.y;
            var lever = UnityEngine.Object.FindObjectOfType<StartMatchLever>();
            var terminal = UnityEngine.Object.FindObjectOfType<Terminal>();
            Vector3 door = DoorOutside();
            int solid = 0, inWay = 0, noWalk = 0, keepOff = 0;
            foreach (float far in new[] { 1.05f, 1.35f, 1.7f, 2.1f })
                for (int turn = 0; turn < 12; turn++)
                {
                    spot = home + Quaternion.Euler(0f, turn * 30f, 0f) * Vector3.forward * far;
                    spot.y = corner.y;
                    Vector3 way = spot - from; way.y = 0f;
                    way.Normalize();
                    stand = from + way * Reach; end = spot + way * Reach;
                    if (KeptClear(spot, lever, terminal, door)) { keepOff++; continue; }
                    if (FlatFar(spot, home) > FlatFar(from, home) - 0.5f) continue;     // no nearer than it is
                    Vector3 here = spot;                                                 // (not into another one: the solid check does not see items)
                    if (Array.Exists(all, o => o != null && o != it && FlatFar(here, o.transform.position) < 0.6f)) { solid++; continue; }
                    if (!FloorAlike(spot) || !FloorAlike(end) || Physics.CheckSphere(spot + Vector3.up * 0.35f, 0.3f, Mask, QueryTriggerInteraction.Ignore)
                        || Physics.CheckSphere(end + Vector3.up * 0.3f, 0.2f, Mask, QueryTriggerInteraction.Ignore)) { solid++; continue; }
                    if (ShipWalk.Blocked(stand, end) || ShipWalk.Blocked(from, spot)) { inWay++; continue; }
                    if (!ShipWalk.Reaches(corner, stand)) { noWalk++; continue; }
                    return true;
                }
            spot = stand = end = Vector3.zero;
            Plugin.Dbg("[HTD-BOBHEAT] no spot for the apparatus beside his home (kept off " + keepOff + ", not clear " + solid + ", straight haul blocked " + inWay + ", no walk " + noWalk + ").");
            return false;
        }

        // a spot to leave free: the den's mouth, and round the lever, the terminal and the doors
        private static bool KeptClear(Vector3 spot, StartMatchLever lever, Terminal terminal, Vector3 door)
        {
            Vector3 own = Ship.InverseTransformPoint(spot), den = Corner();
            bool mouth = SpiderHammock.Den && own.x < den.x + 0.1f && Mathf.Abs(own.z - den.z) < 0.85f;
            return mouth || (lever != null && FlatFar(spot, lever.transform.position) < 1.1f) || (terminal != null && FlatFar(spot, terminal.transform.position) < 1.5f)
                || (door != Vector3.zero && FlatFar(spot, door) < 3f);
        }

        // the ship's floor under it, at the same height
        private static bool FloorAlike(Vector3 at)
        {
            RaycastHit hit;
            return StartOfRound.Instance.shipInnerRoomBounds.bounds.Contains(at + Vector3.up * 0.5f)
                && Physics.Raycast(at + Vector3.up * 0.7f, Vector3.down, out hit, 1f, Mask, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.point.y - at.y) < 0.2f;
        }

        private static void Haul(StartOfRound s)
        {
            string why = null;
            if (hauled == null) why = "it is gone";
            else if (Held(hauled)) { why = "somebody took it"; if (gripped) leftAlone.Add(hauledId); }
            else if (!Hauling) why = "something else came up";
            else if (!hauled.grabbable) why = "it is webbed";                  // (his sulk webs scrap: JumpingSpiderManners.cs)
            else if (s.shipIsLeaving) why = "the ship is leaving";
            else if (!DragsApparatus.Value) why = "switched off";
            else if (Sulking || dance != SpiderDancing.None || warnId != 0UL || hornStayUntil > 0f || MonsterAboard()) why = "trouble";
            if (why != null)
            {
                Plugin.Log.LogInfo("[HTD-BOBHEAT] lets go: " + why + ".");
                EndHaul(false);
                return;
            }
            float there = Time.time - since - UntilStand();
            if (roamKind == RoamGrab)
            {
                if (there < GrabTime) return;
                // (the far end of the haul: the spot, and on past it by his reach)
                Vector3 here = prop != null ? prop.transform.position : Ship.TransformPoint(pts[1]);
                Vector3 spot = Ship.TransformPoint(haulTo), way = spot - hauled.transform.position; way.y = 0f;
                Vector3 end = spot + way.normalized * Reach;
                roamKind = RoamDrag; gripped = true;
                SetPath(State.Roam, new[] { here, end, end - way.normalized * 0.01f }, new[] { 0f, -30f });
                SendHaul(true, false);
            }
            else if (there >= DragRest)
            {
                Put(hauled, Ship.TransformPoint(new Vector3(haulTo.x, Ship.InverseTransformPoint(hauled.transform.position).y, haulTo.z)));
                Plugin.Log.LogInfo("[HTD-BOBHEAT] the apparatus is beside his home at " + haulTo.ToString("F2") + ".");
                EndHaul(true);
            }
            else if (Time.time >= haulSend) SendHaul(true, false);
        }

        // host: done, or broken off: every game is told where it stands, and he goes back to his corner
        private static void EndHaul(bool done)
        {
            bool lies = hauled != null && !Held(hauled);
            if (lies && gripped) leftAt[hauledId] = Ship.InverseTransformPoint(hauled.transform.position);
            SendHaul(false, lies);
            bool mine = Hauling;
            hauled = null; hauledId = 0UL;
            haulLook = Time.time + (done ? 15f : 60f);
            if (!mine || prop == null) return;
            roamKind = RoamLook;
            SetPath(State.Roam, new[] { prop.transform.position, Ship.TransformPoint(Corner()) }, new[] { 0f });
        }

        // host, after an error: let go, tell the others
        private static void DropHaul()
        {
            try { if (hauledId != 0UL) EndHaul(false); }
            catch (Exception e) { CaughtLog.Once(e); }
            hauled = null; hauledId = 0UL;
        }

        // ---- every game ----
        private static void Put(GrabbableObject g, Vector3 world)
        {
            Transform p = g.transform.parent;
            Vector3 local = p != null ? p.InverseTransformPoint(world) : world;
            g.startFallingPosition = g.targetFloorPosition = local;
            g.transform.localPosition = local;
        }

        // from Draw, after the figure has been moved: the apparatus comes along at its reach, and he faces it (he walks backwards)
        private static void HeatDrag(Transform ship, ref Vector3 look)
        {
            if (hauled == null || state != State.Roam || roamKind != RoamDrag || Held(hauled) || !hauled.grabbable) return;
            Vector3 it = ship.InverseTransformPoint(hauled.transform.position), me = prop.transform.localPosition;
            Vector3 off = new Vector3(it.x - me.x, 0f, it.z - me.z);
            if (off.magnitude > Reach)
            {
                off = off.normalized * Reach;
                Put(hauled, ship.TransformPoint(new Vector3(me.x + off.x, it.y, me.z + off.z)));
            }
            look = off;
        }

        // Message: being dragged, has been put down, which item, where it stands (ship's own)
        private static void SendHaul(bool on, bool down)
        {
            try
            {
                haulSend = Time.time + 1f;
                var nm = NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2 || nm.CustomMessagingManager == null) return;
                using (var w = new FastBufferWriter(32, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(on); w.WriteValueSafe(down); w.WriteValueSafe(hauledId);
                    w.WriteValueSafe(hauled != null ? Ship.InverseTransformPoint(hauled.transform.position) : Vector3.zero);
                    nm.CustomMessagingManager.SendNamedMessageToAll(HeatName, w);
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-BOBHEAT] message not sent: " + e.Message); }
        }

        internal static void OnHeat(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost || sender != NetworkManager.ServerClientId || Ship == null) return;
                bool on, down; ulong id; Vector3 at;
                reader.ReadValueSafe(out on); reader.ReadValueSafe(out down); reader.ReadValueSafe(out id); reader.ReadValueSafe(out at);
                NetworkObject o;
                LungProp l = NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(id, out o) ? o.GetComponent<LungProp>() : null;
                hauled = on ? l : null;
                if (down && l != null && !Held(l))
                {
                    Put(l, Ship.TransformPoint(at));
                    Plugin.Dbg("[HTD-BOBHEAT] the apparatus was put down at " + at.ToString("F2") + ".");
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("[HTD-BOBHEAT] message failed: " + e.Message); }
        }
    }
}
