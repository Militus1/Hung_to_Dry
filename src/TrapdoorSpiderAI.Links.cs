// Linked lids (Trello "Trapdoor spider: several lids joined by tunnels", 25 Dec 2026). One trapdoor spider owns several lids and travels
// between them underground, so it holds a patch of ground and nobody knows which lid is live. It does not teleport: it follows a NavMesh
// path at TunnelSpeed (the way the Earth Leviathan steers its agent while it is under the ground), with a faint dry scratching as it goes.
// It goes to the lid where it feels someone walking (TrapdoorFootfalls, so sneaking and standing still draw it less), now and then moves
// on for no reason, and stays where it is while someone is buried there. The host decides; every game runs the same trip.
// Setting TrapdoorSpiderLids (1 = one lid, as before). Log tag [TDLINK].
using System;
using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    public partial class TrapdoorSpiderAI
    {
        internal const string LinksName = "HungToDry.TrapdoorLinks";
        private const float TunnelSpeed = 7f;                       // metres a second underground (was 3 when the lids were 8-14 m apart)
        private const float LidApart = BurrowSpacing.Floor;         // lids keep this far from each other, so two are not seen together
        private const float LidNear = LidApart, LidFar = 35f;       // how far from the first lid the others are dug
        private const float LidMost = 45f;                          // ... and no two further apart than this (about 6 s underground)
        private const float LidSpotFar = 40f;                       // a hand-picked spot this close may be used as another lid
        private const float FeltWithin = 8f;                        // a walking player this close to a lid draws it there
        private const float SettleSecs = 0.75f;                     // after arriving, before it can strike
        private const float StayAfterTrip = 6f;                     // before it will travel again
        private const float WanderMin = 25f, WanderMax = 45f;       // with nobody felt, how long it stays before moving on anyway
        private const float ScratchEvery = 0.28f;
        private const int MaxCorners = 24;

        private sealed class Lair { internal Vector3 Pos; internal float Yaw; internal TrapdoorBurrow.B Burrow; }
        private readonly List<Lair> lairs = new List<Lair>();       // [0] = the burrow it appeared in
        private int lairAt, goingTo = -1;
        private byte trip;                                          // counts trips, so a repeated message does not restart one
        private Vector3[] path;
        private float pathLength, travelled;
        private float digAt = -1f, nextSense, noTravelUntil, wanderAt, nextScratch, nextLinkSend;
        private AudioSource scratch;
        private static AudioClip[] scratchClips;

        internal bool Travelling { get { return goingTo >= 0; } }

        private static void LinkLog(string s) { if (LogEvents) Plugin.Log.LogInfo("[TDLINK] " + s); }

        // Every lid of this spider (only the burrow it is in, until the others are dug).
        internal void AddLids(List<Vector3> into)
        {
            if (lairs.Count == 0) { into.Add(home); return; }
            foreach (Lair l in lairs) into.Add(l.Pos);
        }

        internal float NearestLid(Vector3 p)
        {
            float best = lairs.Count == 0 ? Flat(home, p) : float.MaxValue;
            foreach (Lair l in lairs) best = Mathf.Min(best, Flat(l.Pos, p));
            return best;
        }

        private static float Flat(Vector3 a, Vector3 b) { return new Vector2(a.x - b.x, a.z - b.z).magnitude; }

        // Every game, every frame.
        private void LinksTick()
        {
            if (oldBurrow == null) return;   // only the full burrow model can be dug more than once
            if (IsOwner)
            {
                if (digAt < 0f) digAt = Time.time + 2f;   // after every burrow spider of the moon has been placed
                else if (lairs.Count == 0 && Time.time >= digAt) DigLids();
                if (lairs.Count > 1 && Time.time >= nextLinkSend) { nextLinkSend = Time.time + 1f; SendLinks(); }   // for late joiners
            }
            if (!Travelling) return;
            if (isEnemyDead) { Arrive(goingTo); return; }
            travelled += TunnelSpeed * Time.deltaTime;
            Vector3 at = AlongPath(travelled);
            transform.position = at; serverPosition = at;
            if (Time.time >= nextScratch) { nextScratch = Time.time + ScratchEvery; Scratch(); }
            if (travelled >= pathLength) Arrive(goingTo);
        }

        private void LinksDestroy()
        {
            foreach (Lair l in lairs) if (l.Burrow != null && l.Burrow.Root != null) Destroy(l.Burrow.Root);
            lairs.Clear();
        }

        // ---------------------------------------------------------------- digging the other lids (owner)

        private void DigLids()
        {
            lairs.Add(new Lair { Pos = home, Yaw = transform.eulerAngles.y, Burrow = oldBurrow });
            int want = Mathf.Clamp(Plugin.TrapdoorSpiderLids.Value, 1, 4);
            if (want < 2) return;
            try
            {
                if (BurrowRoutes.On)
                {
                    // other lids where a route passes first, away from the last landings' spots if it can be; anywhere in reach only if that is not enough
                    BurrowRoutes.Ready();
                    for (int k = 0; k < 80 && lairs.Count < want; k++) TryDig(RingSpot(), false, true, true);
                    for (int k = 0; k < 80 && lairs.Count < want; k++) TryDig(RingSpot(), false, true);
                }
                List<Vector3> picked = Plugin.TrapdoorHandPickedSpots.Value ? BurrowSpots.ForCurrentMoon() : null;
                if (picked != null)
                    foreach (Vector3 spot in picked)
                    {
                        if (lairs.Count >= want) break;
                        if (Flat(spot, home) <= LidSpotFar) TryDig(spot, true);
                    }
                for (int k = 0; k < 80 && lairs.Count < want; k++) TryDig(RingSpot());
                LinkLog("spider at " + home.ToString("F1") + " has " + lairs.Count + " of " + want + " lids.");
                for (int i = 0; i < lairs.Count; i++) LinkLog("[TDSPREAD] " + Spread(i));
            }
            catch (Exception e) { Plugin.Log.LogWarning("TrapdoorSpiderAI: could not dig more lids: " + e); }
            wanderAt = Time.time + UnityEngine.Random.Range(WanderMin, WanderMax);
            if (lairs.Count > 1) SendLinks();
        }

        // For the log: how far this lid is from this spider's other lids and from every other burrow.
        private string Spread(int lid)
        {
            Vector3 p = lairs[lid].Pos;
            float own = float.MaxValue;
            for (int i = 0; i < lairs.Count; i++) if (i != lid) own = Mathf.Min(own, Flat(lairs[i].Pos, p));
            float other = BurrowSpacing.Nearest(p, null, null, this);
            return "lid " + lid + " at " + p.ToString("F1") + ": nearest own lid " + (own < float.MaxValue ? own.ToString("0.0") + " m" : "none")
                + ", nearest other burrow " + (other < float.MaxValue ? other.ToString("0.0") + " m" : "none") + ".";
        }

        private Vector3 RingSpot()
        {
            Vector2 dir = UnityEngine.Random.insideUnitCircle.normalized;
            return home + new Vector3(dir.x, 0f, dir.y) * UnityEngine.Random.Range(LidNear, LidFar);
        }

        private void TryDig(Vector3 near, bool marked = false, bool routeOnly = false, bool freshOnly = false)    // marked: a hand-picked spot, used as marked
        {
            NavMeshHit nh;
            if (!NavMesh.SamplePosition(near, out nh, 2f, NavMesh.AllAreas)) return;
            Vector3 p = nh.position;
            if (Mathf.Abs(p.y - home.y) > 3f) return;
            if (BurrowRoutes.On && (BurrowRoutes.Blocks(p) || (routeOnly && !BurrowRoutes.Near(p)) || (freshOnly && BurrowRoutes.Recent(p)))) return;
            foreach (Lair l in lairs) if (Flat(l.Pos, p) < LidApart || Flat(l.Pos, p) > LidMost) return;
            if (BurrowSpacing.Nearest(p, null, null, this) < BurrowSpacing.Floor) return;
            Transform ship = StartOfRound.Instance.elevatorTransform;
            if (ship != null && Vector3.Distance(p, ship.position) < 40f) return;   // as far out as the first burrow
            RaycastHit ground;
            if (!Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out ground, 4f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)
                || Mathf.Abs(ground.point.y - p.y) > 0.5f || ground.normal.y < 0.8f) return;
            string built;
            if (!NaturalGround.At(p, out built)) return;
            if (!marked && !FlatEnough(p)) { LinkLog("no lid at " + p.ToString("F1") + ": the ground falls away under its rim."); return; }
            float length;
            if (PathTo(home, p, out length) == null || length > Flat(home, p) * 2.5f) return;
            foreach (Lair l in lairs) if (PathTo(l.Pos, p, out length) == null) return;   // it must be able to travel between any two
            if (AddLair(p, UnityEngine.Random.Range(0f, 360f)) && BurrowRoutes.On) BurrowRoutes.Used(p);   // the next landings keep off it too
        }

        // The burrow is tilted to the ground at its middle and only raised for bumps, never lowered into dips (TrapdoorBurrow.Create), so
        // where the ground drops away round it the rim hangs in the air and gives it away. Looks under the lid's edge and the collar's.
        private const float MostDrop = 0.2f;        // metres the ground may lie below the burrow's own slope
        internal static bool FlatEnough(Vector3 at)
        {
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            RaycastHit mid;
            if (!Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out mid, 6f, mask, QueryTriggerInteraction.Ignore)) return false;
            Vector3 n = mid.normal.y > 0.5f ? mid.normal : Vector3.up;   // the same tilt Create gives it
            float rim = TrapdoorBurrow.R0 * BurrowScale;
            foreach (float r in new[] { rim, rim * 1.6f })
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI / 6f;
                    Vector3 e = mid.point + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    RaycastHit hit;
                    if (!Physics.Raycast(e + Vector3.up * 3f, Vector3.down, out hit, 6f, mask, QueryTriggerInteraction.Ignore)) return false;
                    if (Vector3.Dot(mid.point - hit.point, n) > MostDrop) return false;
                }
            return true;
        }

        // Every game: dig one more lid.
        private bool AddLair(Vector3 at, float yaw)
        {
            TrapdoorBurrow.B b = TrapdoorBurrow.CreateStandalone(at, BurrowScale, yaw, 1.0f);
            if (b == null) return false;
            StretchFeelers(b);
            lairs.Add(new Lair { Pos = at, Yaw = yaw, Burrow = b });
            return true;
        }

        // The silk on the ground is drawn as long as the trigger reaches (as for the first burrow, Build). Longer than modelled: only what
        // lies beyond the innermost ends is drawn out, so the lines still start under the burrow's rim (scaling the whole set moved those
        // ends out and left the lines lying loose round the burrow). Shorter: the whole set shrinks.
        private static void StretchFeelers(TrapdoorBurrow.B b)
        {
            if (!BurrowModel.V6) return;
            Transform feelers = b.Root.transform.Find("Feelers");
            if (feelers == null) return;
            float stretch = TripReach / FeelerReach;
            if (stretch <= 1f) { feelers.localScale = new Vector3(stretch, 1f, stretch); return; }
            MeshFilter filter = feelers.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return;
            Vector3[] v = filter.sharedMesh.vertices;
            float inner = float.MaxValue, outer = 0f;
            foreach (Vector3 p in v) { float r = new Vector2(p.x, p.z).magnitude; inner = Mathf.Min(inner, r); outer = Mathf.Max(outer, r); }
            if (outer <= inner) return;
            float grow = (outer * stretch - inner) / (outer - inner);
            for (int i = 0; i < v.Length; i++)
            {
                float r = new Vector2(v[i].x, v[i].z).magnitude;
                if (r <= inner) continue;
                float to = (inner + (r - inner) * grow) / r;
                v[i] = new Vector3(v[i].x * to, v[i].y, v[i].z * to);
            }
            filter.sharedMesh.vertices = v;
            filter.sharedMesh.RecalculateBounds();
            Plugin.Verbose("[TRIPLINES] silk drawn from " + (inner * b.Root.transform.lossyScale.x).ToString("0.00") + " to " + (outer * stretch * b.Root.transform.lossyScale.x).ToString("0.00") + " m (rim ends about 2.74 m).");
        }

        // ---------------------------------------------------------------- travelling

        // Owner, while it is hidden and has not struck: is it time to be somewhere else? True if it set off.
        private bool MaybeTravel()
        {
            float now = Time.time;
            if (lairs.Count < 2 || now < noTravelUntil || now < nextSense) return false;
            nextSense = now + 0.5f;
            if (SomeoneBuried()) return false;   // it stays with its catch

            int best = -1; float bestD = float.MaxValue;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!OutsideAndAlive(p) || p.inVehicleAnimation) continue;
                if (Cocoon.IsCocooned(p) || Cocoon.IsDormant(p) || Cocoon.IsVenomed(p) || Cocoon.IsImmune(p)) continue;
                float reach = TrapdoorFootfalls.Reach(p, LidRadius, Mathf.Max(FeltWithin, TripReach + 2f) - LidRadius);
                for (int i = 0; i < lairs.Count; i++)
                {
                    if (Mathf.Abs(p.transform.position.y - lairs[i].Pos.y) > TouchHeight * 2f) continue;
                    float d = Flat(p.transform.position, lairs[i].Pos);
                    if (d > reach) continue;
                    if (i == lairAt) { wanderAt = now + UnityEngine.Random.Range(WanderMin, WanderMax); return false; }   // someone is by this one: wait for them
                    if (d < bestD) { bestD = d; best = i; }
                }
            }
            if (best >= 0) return SetOff(best, "it feels someone " + bestD.ToString("0.0") + " m from lid " + best);
            if (now < wanderAt) return false;
            wanderAt = now + UnityEngine.Random.Range(WanderMin, WanderMax);
            int other = UnityEngine.Random.Range(0, lairs.Count - 1);
            if (other >= lairAt) other++;
            return SetOff(other, "it moves on");
        }

        private bool SomeoneBuried()
        {
            foreach (CocoonState st in Cocoon.ActiveStates.Values)
                if (st != null && st.Buried && ReferenceEquals(st.Jaws, this)) return true;
            return false;
        }

        private static Vector3[] PathTo(Vector3 from, Vector3 to, out float length)
        {
            length = 0f;
            NavMeshPath p = new NavMeshPath();
            NavMeshHit a, b;
            if (!NavMesh.SamplePosition(from, out a, 2f, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out b, 2f, NavMesh.AllAreas)) return null;
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, p) || p.status != NavMeshPathStatus.PathComplete) return null;
            Vector3[] c = p.corners;
            if (c.Length < 2 || c.Length > MaxCorners) return null;
            length = Length(c);
            return c;
        }

        private static float Length(Vector3[] c)
        {
            float sum = 0f;
            for (int i = 1; i < c.Length; i++) sum += Vector3.Distance(c[i - 1], c[i]);
            return sum;
        }

        private bool SetOff(int to, string why)
        {
            float length;
            Vector3[] c = PathTo(lairs[lairAt].Pos, lairs[to].Pos, out length);
            if (c == null) { noTravelUntil = Time.time + StayAfterTrip; return false; }
            LinkLog("sets off from lid " + lairAt + " to lid " + to + " (" + length.ToString("0.0") + " m): " + why + ".");
            trip++;
            StartTrip(to, c, 0f);
            SendLinks();
            return true;
        }

        private void StartTrip(int to, Vector3[] corners, float done)
        {
            goingTo = to; path = corners; pathLength = Length(corners); travelled = done;
            if (agent != null) agent.updatePosition = false;   // we place it ourselves; the agent would drag it back
            lairs[lairAt].Burrow.Lid.localRotation = Quaternion.identity;
        }

        private Vector3 AlongPath(float d)
        {
            for (int i = 1; i < path.Length; i++)
            {
                float step = Vector3.Distance(path[i - 1], path[i]);
                if (d <= step) return Vector3.Lerp(path[i - 1], path[i], step > 0f ? d / step : 1f);
                d -= step;
            }
            return path[path.Length - 1];
        }

        // Every game: it is under this lid now, so this burrow is the one that strikes.
        private void Arrive(int lid)
        {
            goingTo = -1; path = null; lairAt = lid;
            Lair l = lairs[lid];
            home = l.Pos; oldBurrow = l.Burrow; lidPivot = l.Burrow.Lid;
            root.position = home; root.rotation = Quaternion.Euler(0f, l.Yaw, 0f);
            lastLid = lidFrom = 0f; rise = riseFrom = 0f; dash = dashFrom = 0f;
            transform.position = home; serverPosition = home;
            if (agent != null)
            {
                if (agent.enabled && agent.isOnNavMesh) agent.Warp(home);
                agent.updatePosition = true;
            }
            if (IsOwner)
            {
                restUntil = Mathf.Max(restUntil, Time.time + SettleSecs);
                noTravelUntil = Time.time + StayAfterTrip;
                wanderAt = Time.time + UnityEngine.Random.Range(WanderMin, WanderMax);
                LinkLog("arrived at lid " + lid + ".");
                SendLinks();
            }
        }

        // The faint scratching underfoot: the bunker spider's footsteps, small, high and muffled, from where it is now.
        private void Scratch()
        {
            try
            {
                if (scratchClips == null)
                {
                    EnemyType bt = BunkerSpiderType.Get();
                    SandSpiderAI sp = bt != null && bt.enemyPrefab != null ? bt.enemyPrefab.GetComponentInChildren<SandSpiderAI>(true) : null;
                    scratchClips = sp != null && sp.footstepSFX != null ? sp.footstepSFX : new AudioClip[0];
                    LinkLog("scratching sounds found: " + scratchClips.Length + ".");
                }
                if (scratchClips.Length == 0) return;
                if (scratch == null)
                {
                    GameObject g = new GameObject("Scratch");
                    g.transform.SetParent(transform, false);
                    scratch = g.AddComponent<AudioSource>();
                    scratch.playOnAwake = false; scratch.spatialBlend = 1f; scratch.rolloffMode = AudioRolloffMode.Linear;
                    scratch.minDistance = 1.5f; scratch.maxDistance = 12f;
                    if (creatureSFX != null) scratch.outputAudioMixerGroup = creatureSFX.outputAudioMixerGroup;
                    g.AddComponent<AudioLowPassFilter>().cutoffFrequency = 2500f;
                }
                scratch.pitch = UnityEngine.Random.Range(1.3f, 1.7f);
                scratch.PlayOneShot(scratchClips[UnityEngine.Random.Range(0, scratchClips.Length)], 0.6f);
            }
            catch (Exception e) { CaughtLog.Once(e); }
        }

        // ---------------------------------------------------------------- the other games

        private void SendLinks()
        {
            try
            {
                Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
                if (nm == null || !nm.IsServer || nm.ConnectedClientsIds.Count < 2) return;
                using (Unity.Netcode.FastBufferWriter w = new Unity.Netcode.FastBufferWriter(512, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe(NetworkObjectId);
                    w.WriteValueSafe((byte)lairs.Count);
                    foreach (Lair l in lairs) { w.WriteValueSafe(l.Pos); w.WriteValueSafe(l.Yaw); }
                    w.WriteValueSafe((byte)lairAt); w.WriteValueSafe((byte)(goingTo + 1)); w.WriteValueSafe(trip); w.WriteValueSafe(travelled);
                    w.WriteValueSafe((byte)(path != null ? path.Length : 0));
                    if (path != null) foreach (Vector3 c in path) w.WriteValueSafe(c);
                    nm.CustomMessagingManager.SendNamedMessageToAll(LinksName, w);
                }
            }
            catch (Exception e) { CaughtLog.Once(e); }
        }

        internal static void OnLinks(ulong sender, Unity.Netcode.FastBufferReader reader)
        {
            try
            {
                if (Net.JoinerToHost(sender)) return;
                ulong id; byte count, at, to, sq, corners; float done;
                reader.ReadValueSafe(out id); reader.ReadValueSafe(out count);
                Vector3[] pos = new Vector3[count]; float[] yaw = new float[count];
                for (int i = 0; i < count; i++) { reader.ReadValueSafe(out pos[i]); reader.ReadValueSafe(out yaw[i]); }
                reader.ReadValueSafe(out at); reader.ReadValueSafe(out to); reader.ReadValueSafe(out sq); reader.ReadValueSafe(out done);
                reader.ReadValueSafe(out corners);
                Vector3[] c = new Vector3[corners];
                for (int i = 0; i < corners; i++) reader.ReadValueSafe(out c[i]);

                TrapdoorSpiderAI a;
                if (!All.TryGetValue(id, out a) || a == null || a.IsOwner || a.oldBurrow == null || !a.built) return;
                if (a.lairs.Count == 0)
                {
                    // a late joiner's copy appears where the spider is now, which may not be its first lid: dig that one where the host has it
                    if (Flat(a.home, pos[0]) < 0.5f) a.lairs.Add(new Lair { Pos = a.home, Yaw = a.root.eulerAngles.y, Burrow = a.oldBurrow });
                    else
                    {
                        GameObject wrong = a.oldBurrow.Root;
                        if (!a.AddLair(pos[0], yaw[0])) return;
                        Destroy(wrong);
                        a.Arrive(0);
                    }
                }
                while (a.lairs.Count < count)
                {
                    if (!a.AddLair(pos[a.lairs.Count], yaw[a.lairs.Count])) return;   // (no burrow to copy yet: the next message tries again)
                    LinkLog("(not the owner) dug lid " + (a.lairs.Count - 1) + " at " + pos[a.lairs.Count - 1].ToString("F1") + ".");
                }
                if (to > 0)
                {
                    if (sq == a.trip || corners < 2) return;
                    if (a.Travelling) a.Arrive(a.goingTo);
                    if (a.lairAt != at) a.Arrive(at);
                    a.trip = sq;
                    a.StartTrip(to - 1, c, done);
                    LinkLog("(not the owner) travelling to lid " + (to - 1) + ".");
                }
                else if (sq != a.trip || a.Travelling || a.lairAt != at) { a.trip = sq; a.Arrive(at); }
            }
            catch (Exception e) { Plugin.Log.LogWarning("TrapdoorSpiderAI links message failed: " + e.Message); }
        }
    }
}
