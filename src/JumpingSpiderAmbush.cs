using System.Collections.Generic;
using GameNetcodeStuff;
using UnityEngine;

// The door ambush: now and then the named jumper walks home, slips into the ship, clings to the ceiling above the doors and goes
// invisible, watching a cone out of the doorway as far as the edge of the catwalk. When a crew member walks across it, it drops down
// and puts on a pretend threat display (no damage), then watches them.
namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // live with the kit on the host: 'set JumpingSpiderAI.AmbushForce true' makes the next chance certain
        internal static bool AmbushForce;
        internal static float AmbushNear = 30f, AmbushWait = 60f, ConeHold = 0.5f, AmbushScare = 12f, AmbushClear = 6f;
        internal static float ScaredWindow = 4f, ReactBeat = 1.5f, JigSeconds = 5f, DroopSeconds = 6f;
        private const float WalkHomeSeconds = 20f;

        private sealed class Seen { internal Vector3 Last; internal float At, Hold; internal bool Inside; }
        private enum Ambush : byte { None, Walking, Entering, Climbing, Waiting, Dropping, Watching, Reacting, Leaving }
        private Ambush ambush;
        private float ambushAt, droppedAt, nextAmbushLook;
        private PlayerControllerB ambushed;
        private Vector3 ambushGround;                                  // the ground below the catwalk: where it goes up from and comes back to
        private readonly Dictionary<PlayerControllerB, Seen> ambushSeen = new Dictionary<PlayerControllerB, Seen>();
        private bool ambushInShip;                                    // past the doorway: it must come out by the door, not through the hull
        private static int ambushDay = int.MinValue;
        private static bool ambushToday;                               // rolled once a moon, and used up by the first try

        private bool Posed { get { return mood == Mood.Perch || mood == Mood.Jig || mood == Mood.Droop || mood == Mood.Lurk || mood == Mood.Boo; } }

        // host, while calm: is this the moment to go and lie in wait?
        private bool LookForAmbush()
        {
            if (Time.time < nextAmbushLook || LightGameOn) return false;
            nextAmbushLook = Time.time + 1f;
            StartOfRound s = StartOfRound.Instance;
            if (!SpiderPet.Is(this) || Recalled || stunNormalizedTimer > 0f || !s.shipHasLanded || s.shipIsLeaving || s.hangarDoorsClosed || StowWeather.StaysAboard(s)) return false;
            if (!AmbushForce)
            {
                if (s.randomMapSeed != ambushDay)
                {
                    ambushDay = s.randomMapSeed;
                    ambushToday = Random.value < Plugin.JumpingSpiderAmbushChance.Value * SpiderHabits.AmbushBoost();
                }
                if (!ambushToday) return false;
            }
            Vector3 door = Stowaway.DoorOutside(), home = Stowaway.HomeSpot();
            if (door == Vector3.zero || home == Vector3.zero) return false;
            float far = Flat(transform.position, door);
            if (far > AmbushNear || !SomeoneToSurprise(door) || MonsterNear(door)) return false;
            ambushToday = AmbushForce = false;
            ambush = Ambush.Walking; ambushAt = Time.time; ambushGround = home; ambushInShip = false; watching = null;
            Plugin.Dbg("Jumping Spider: " + SpiderPet.Name + " heads for the doors to lie in wait (" + far.ToString("0") + " m).");
            return true;
        }

        // somebody is out and away from the doors, and nobody is by them to see it set up
        private static bool SomeoneToSurprise(Vector3 door)
        {
            bool away = false;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || p.isInHangarShipRoom || p.isInsideFactory) continue;
                float d = Flat(p.transform.position, door);
                if (d < AmbushClear) return false;
                if (d > 10f && !SpiderGrudge.Against(p)) away = true;
            }
            return away;
        }

        // no playing about with a real monster close
        private static bool MonsterNear(Vector3 at)
        {
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
                if (e != null && !e.isEnemyDead && !(e is JumpingSpiderAI) && !e.enemyType.isDaytimeEnemy && Vector3.Distance(e.transform.position, at) < AmbushScare) return true;
            return false;
        }

        // host, from the AI interval: the walk home
        private bool AmbushInterval()
        {
            if (ambush != Ambush.Walking) return false;
            watching = null; agent.speed = 3.6f;
            SetDestinationToPosition(ambushGround, false);
            base.DoAIInterval();
            return true;
        }

        // host, every frame. True = the ambush has the spider.
        private bool AmbushUpdate()
        {
            if (ambush == Ambush.None) return false;
            StartOfRound s = StartOfRound.Instance;
            // something else took it over (hit off its perch, a jump asked for by another mod)
            bool mine = ambush == Ambush.Walking ? mood == Mood.Calm : mood == Mood.Climb || Posed;
            if (!mine) { ambush = Ambush.None; return false; }
            if (Recalled || s.shipIsLeaving) return AmbushCalledHome();
            if (stunNormalizedTimer > 0f && ambush != Ambush.Leaving) return EndAmbush("stunned");
            if (ambush < Ambush.Waiting && s.hangarDoorsClosed) return EndAmbush("the doors shut");
            if (ambush < Ambush.Dropping && MonsterNear(transform.position)) return EndAmbush("a monster is close");
            if (ambush != Ambush.Dropping && ambush != Ambush.Leaving && !InFlight && !(ambushInShip && s.hangarDoorsClosed) && MedicUrgent()) return EndAmbush("someone is bleeding fast");   // (JumpingSpiderMedic.cs)
            // a leap under way: the mood switch after this moves and lands it (JumpingSpiderAttack.cs)
            if (InFlight) return false;
            Vector3 catwalk, rail; float top;
            switch (ambush)
            {
                case Ambush.Walking:
                    if (Time.time - ambushAt > WalkHomeSeconds) return EndAmbush("could not get to the doors");
                    if (Flat(transform.position, ambushGround) > 4f) return true;
                    if (!DoorRoute(out catwalk, out rail, out top)) return EndAmbush("found no way up to the doorway");
                    ambush = Ambush.Entering;
                    LeapOnTo(catwalk, Vector3.up, ambushGround, Stowaway.ArcOver(transform.position, catwalk, rail, top), "the catwalk, on the way in");
                    return true;
                case Ambush.Entering:
                    Vector3 at, n;
                    if (!AmbushSpot(out at, out n)) return EndAmbush("found nowhere to hide inside the doors");
                    ambush = Ambush.Climbing; ambushInShip = true;
                    LeapOnTo(at, n, ambushGround, 0.3f, "its ambush spot inside the doors");
                    return true;
                case Ambush.Climbing:
                    ambush = Ambush.Waiting; ambushAt = Time.time; ambushSeen.Clear();
                    FaceDoorway(); SetMood(Mood.Lurk);                   // gone from sight, on every screen
                    return true;
                case Ambush.Waiting:
                    if (Time.time - ambushAt > AmbushWait) return EndAmbush("nobody came");
                    PlayerControllerB crosser = Crosser();
                    if (crosser != null) DropOn(crosser);
                    return true;
                case Ambush.Dropping:
                    ambush = Ambush.Watching; ambushAt = Time.time; SetMood(Mood.Boo); FaceOn(ambushed);
                    return true;
                case Ambush.Watching:
                    FaceOn(ambushed);
                    bool scared = SpiderCower.StartedAt(ambushed) >= droppedAt - 0.5f;
                    if (Time.time - ambushAt > (scared ? ReactBeat : ScaredWindow))   // a beat to take them in first, even if they cower at once
                    {
                        ambush = Ambush.Reacting; victim = null; SetMood(scared ? Mood.Jig : Mood.Droop);
                        Plugin.Dbg("Jumping Spider: " + ambushed.playerUsername + (scared ? " acted scared, a happy jig." : " was not scared, it droops."));
                    }
                    return true;
                case Ambush.Reacting:
                    FaceOn(ambushed);
                    if (Time.time - moodAt < (mood == Mood.Jig ? JigSeconds : DroopSeconds)) return true;
                    return EndAmbush("done");
                default:                                                 // leaving: out by the doorway, then down off the catwalk
                    if (!ambushInShip) { AmbushHopDown(); return true; }
                    if (s.hangarDoorsClosed) return true;                // waits inside for the doors
                    if (!DoorRoute(out catwalk, out rail, out top)) return true;
                    ambushInShip = false;
                    LeapOnTo(catwalk, Vector3.up, ambushGround, 0.3f, "the catwalk, on the way out");
                    return true;
            }
        }

        // over: back to roaming if it never left the ground, otherwise out the way it came (from the next frame)
        private bool EndAmbush(string why)
        {
            SayAmbushOver(why);
            ambushed = null; victim = null; nextMove = 0f;
            if (ambush == Ambush.Walking) { ambush = Ambush.None; return false; }
            ambush = Ambush.Leaving;
            if (mood != Mood.Perch && Posed) SetMood(Mood.Perch);        // (back in sight)
            return true;
        }

        // the crew is leaving (or a storm calls it home): already inside, it goes straight to its spot; otherwise it runs back as usual
        private bool AmbushCalledHome()
        {
            Ambush was = ambush;
            ambush = Ambush.None; ambushed = null; victim = null; nextMove = 0f;
            SayAmbushOver("called home");
            if (was == Ambush.Walking) return false;
            if (ambushInShip) Stowaway.BoardFromInside(this); else AmbushHopDown();
            return true;
        }

        private static void SayAmbushOver(string why) { Plugin.Dbg("Jumping Spider: the door ambush is over (" + why + ")."); }

        private void AmbushHopDown()
        {
            ambush = Ambush.None;
            leapFrom = transform.position; leapTo = ambushGround; onWall = false;
            Vector3 catwalk, rail; float top;
            leapArc = DoorRoute(out catwalk, out rail, out top) ? Stowaway.ArcOver(leapFrom, leapTo, rail, top) : 1.6f;
            leapDur = Mathf.Clamp(Vector3.Distance(leapFrom, leapTo) / LeapSpeed, 0.5f, 1.1f);
            hopping = true; watching = null; nextHop = Time.time + Random.Range(HopEveryMin, HopEveryMax);
            SetMood(Mood.Hop);
        }

        // the stowaway's way in by the doors, only the parts the ambush uses
        private static bool DoorRoute(out Vector3 catwalk, out Vector3 rail, out float top)
        {
            Vector3 doorIn, ground;
            return Stowaway.Route(out doorIn, out catwalk, out ground, out rail, out top);
        }

        // hit while inside: out by the door rather than the usual drop off its perch, which would go through the hull
        private bool AmbushTakesHit()
        {
            if (ambush == Ambush.None || !ambushInShip) return false;
            if (ambush != Ambush.Leaving) EndAmbush("hit");
            return true;
        }

        // how far inside the doors the first lamp over the doorway hangs (less than 0: no lamp found)
        private static float LampBack(Vector3 door, Vector3 outward)
        {
            ShipLights lights = UnityEngine.Object.FindObjectOfType<ShipLights>();
            if (lights == null) return -1f;
            float best = -1f; string name = null;
            foreach (Light l in lights.GetComponentsInChildren<Light>(true))
            {
                Vector3 to = l.transform.position - door;
                float back = -Vector3.Dot(to, outward);
                if (to.y < 1f || back < 0.3f || back > 5f || Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, outward))) > 1.5f) continue;
                if (best < 0f || back < best) { best = back; name = l.name; }
            }
            if (name != null) Plugin.Dbg("Jumping Spider: the lamp by the doors (" + name + ") is " + best.ToString("0.00") + " m inside.");
            return best;
        }

        // the ceiling just past that lamp, on the side away from the doors
        private bool AmbushSpot(out Vector3 spot, out Vector3 normal)
        {
            Vector3 door = Stowaway.DoorOutside(), outward = Outward(door);
            int mask = StartOfRound.Instance.collidersAndRoomMaskAndDefault;
            float lamp = LampBack(door, outward), first = lamp < 0f ? 2f : lamp + 0.6f;
            for (float back = first; back > first - 1.3f; back -= 0.4f)   // nearer the doors only if that will not do
            {
                RaycastHit h;
                Vector3 from = door - outward * back + Vector3.up;
                if (!Physics.Raycast(from, Vector3.up, out h, 6f, mask, QueryTriggerInteraction.Ignore)) { Plugin.Dbg("Jumping Spider: no ceiling " + back.ToString("0.0") + " m inside the doors."); continue; }
                Plugin.Dbg("Jumping Spider: " + h.collider.name + " " + (h.point.y - door.y).ToString("0.00") + " m above the door point, " + back.ToString("0.0") + " m inside (normal " + h.normal.ToString("F1") + ").");
                if (h.normal.y > -0.7f) continue;                        // not the underside of anything
                spot = h.point + h.normal * WallGap; normal = h.normal;
                return true;
            }
            spot = normal = Vector3.zero;
            return false;
        }

        private static Vector3 Outward(Vector3 door)
        {
            Vector3 o = door - StartOfRound.Instance.middleOfShipNode.position; o.y = 0f;
            return o.normalized;
        }

        // the watched cone: out of the doorway, widening, as far as the edge of the catwalk, with nothing in the way
        private bool InCone(Vector3 at, Vector3 door, Vector3 outward, float reach)
        {
            Vector3 to = at - door;
            float d = Vector3.Dot(to, outward);
            if (d < 0f || d > reach || Mathf.Abs(to.y) > 2.5f || Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, outward))) > 0.9f + d * 0.6f) return false;
            return !Physics.Linecast(door + Vector3.up * 1.2f, at + Vector3.up * 1.2f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        // who has just stepped into the cone (one already standing there, or moved there at once, does not count)
        private PlayerControllerB Crosser()
        {
            Vector3 door = Stowaway.DoorOutside(), outward = Outward(door), catwalk, rail; float top;
            if (!DoorRoute(out catwalk, out rail, out top)) return null;
            float reach = Vector3.Dot(rail - door, outward);
            PlayerControllerB found = null;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!Fair(p) || SpiderGrudge.Against(p) || Avoiding(p)) continue;
                Seen seen; bool known = ambushSeen.TryGetValue(p, out seen);
                if (!known) ambushSeen[p] = seen = new Seen();
                Vector3 here = p.transform.position;
                float dt = Time.time - seen.At;
                if (known && dt > 0f && Vector3.Distance(here, seen.Last) / dt > SpiderThreat.MostSpeed) seen.Hold = Time.time + ConeHold;   // teleported
                bool inside = InCone(here, door, outward, reach);
                if (known && inside && !seen.Inside && Time.time >= seen.Hold) found = p;
                seen.Last = here; seen.At = Time.time; seen.Inside = inside;
            }
            if (found != null) Plugin.Dbg("Jumping Spider: " + found.playerUsername + " walked across the doorway (watching " + reach.ToString("0.0") + " m out).");
            return found;
        }

        // the drop: straight down from where it hangs, between the door and the rest of the ship
        private void DropOn(PlayerControllerB p)
        {
            Vector3 land = transform.position + Vector3.down * 2f;
            RaycastHit h;
            if (Physics.Raycast(transform.position + Vector3.down * 0.3f, Vector3.down, out h, 5f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore)) land = h.point;
            ambush = Ambush.Dropping; ambushed = p; victim = p; droppedAt = Time.time;   // (victim goes out with the mood: that game shows the key prompt)
            LeapOnTo(land, Vector3.up, ambushGround, 0.1f, "the floor inside the doors (drops on " + p.playerUsername + ")");
        }

        private bool promptedThisDrop;

        // every game, from AttackDraw: it has just reared up at this game's own player
        private void BooDraw()
        {
            if (mood != Mood.Boo) { promptedThisDrop = false; return; }
            if (promptedThisDrop || isEnemyDead || victim == null || victim != GameNetworkManager.Instance.localPlayerController) return;
            promptedThisDrop = true;
            SpiderCower.Prompt();
        }

        // turn to face them where it sits
        private void FaceOn(PlayerControllerB p) { if (p != null) FacePoint(p.transform.position + Vector3.up * 1.4f); }
        private void FaceDoorway() { Vector3 door = Stowaway.DoorOutside(); FacePoint(door + Outward(door) * 2f); }

        private void FacePoint(Vector3 at)
        {
            if (clingR <= 5f) return;
            Vector3 to = Vector3.ProjectOnPlane(at - transform.position, clingN);
            if (to.sqrMagnitude < 0.01f) return;
            float a = Vector3.SignedAngle(PerchBase() * Vector3.forward, to, clingN);
            if (Mathf.Abs(Mathf.DeltaAngle(a, perchSpinTo)) < 15f) return;
            perchSpinTo = a; SendMood();
        }
    }

    internal static partial class Stowaway
    {
        // host: the named one, already in the ship (its door ambush), is called home: straight to its spot
        internal static void BoardFromInside(JumpingSpiderAI spider)
        {
            if (state != State.None || Ship == null || spider == null || spider.isEnemyDead) return;
            spider.Unburden();
            Board(spider, new[] { spider.transform.position, Ship.TransformPoint(Corner()) }, "was already in the ship", null, false);
        }
    }
}
