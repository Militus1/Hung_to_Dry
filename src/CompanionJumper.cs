// A second jumping spider, a female a little bigger than him, that tags along with the named one, on moons and aboard
// (Trello "Hitchhiker jumpers on the ship"). It is not a creature: each game draws it and walks it along the path Bob has just taken
// (CompanionTrail.cs), or she strolls a few metres off on her own while he is near (CompanionWander.cs), so none of the jumper's or
// Bob's behaviour can happen to it. The host only says whether it is there, what it wears, where she is strolling to, and whether
// it has been killed: it stays dead until the next moon. How she comes to him, and what the save keeps of it: CompanionPair.cs. Log tag: [COMPANION].
using System;
using BepInEx.Configuration;
using GameNetcodeStuff;
using Unity.Netcode;
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class CompanionJumper
    {
        internal const string Name = "HungToDry.CompanionJumper", HitName = "HungToDry.CompanionHit";
        private static ConfigEntry<bool> On;
        internal static void Bind(ConfigFile c)
        {
            On = c.BindDoc("Jumping", "CompanionJumper", true,
                "A female jumping spider, a little bigger, joins your named jumping spider: he dances for a wild one on a moon and she goes home with him (after three moons without one, a wild one comes to him). She then tags along on moons and aboard the ship. If she is killed, he can meet another from the next moon. The host decides.");
        }

        private const float Size = 1.12f;                             // her size against Bob's: the one number to change (aboard, times Stowaway.Size too)
        private const float Jumped = 3f;                              // this far from him on stepping in or out of the ship: no walking there (the hull)
        private const float Keep = BobGap + 0.3f, Again = 0.6f;       // stops this far behind him (along his path); sets off again this much further
        private const float Slowest = 2.5f, Fastest = 9f;             // metres a second
        private const float Drop = 30f;                               // how far down it looks for a floor
        private const float HitReach = 30f;                           // a joiner's hit from further off than this is not believed (room for a shotgun, and for her being drawn a little elsewhere there)
        private const float SendEvery = 1f, Stale = 3f, Linger = 3f;
        // how near her middle may come to his, and to a player's: both grow with her
        private const float BobGap = 0.5f * (1f + Size), PlayerGap = 0.4f + 0.5f * Size, PlayerTall = 2.4f;
        private const float AirAbove = 0.35f;                         // this far off the floor is in the air
        private const float Overhang = 0.3f * Size;                   // floor wanted this far past where she steps to
        private const float StepDown = 0.6f;                          // floor this near its own height counts as beside it
        private static readonly float[] Sides = { 0f, 90f, -90f, 180f };          // ways out from too near, the first one with no wall in it (degrees from straight out)

        private const byte TanCoat = 1, GreyCoat = 3;                 // in SpiderLook.All
        private enum State : byte { None, Alive, Dead }
        private static State state;
        private static byte look, dressed;
        private static bool killed;                                   // host: dead until the next moon
        private static float nextSend, heardAt, lostAt = -1f;
        private static StartOfRound owner;

        private static GameObject body;                               // this game's little one
        private static Transform model;                               // what is seen of it
        private static GameObject target;                             // what a shovel finds
        private static Transform frame;                               // the ship while he is aboard, else null (the world)
        private static SpiderLegs legs;
        private static SpiderLife life;
        private static bool walking, dead, failed;
        private static bool held;                                     // stopped short of him: it stays until he moves from 'heldAt'
        private static Vector3 heldAt;
        private const float Settled = 1.5f;                           // this long without moving: he is staying where he is
        private static Vector3 stillAt;                               // where he last moved to, and when
        private static float stillSince;
        private static readonly CompanionTrail trail = new CompanionTrail();

        internal static void NewMoon()
        {
            killed = false; failed = false; sent = false; comer = null; leaving = null; Remove();
            if (Net.IsHost && !paired && On.Value && SpiderPet.Named) alone++;
        }

        // every game, every frame
        internal static void Tick()
        {
            StartOfRound s = StartOfRound.Instance;
            if (s != owner) { owner = s; killed = false; sent = false; comer = null; leaving = null; metUntil = 0f; state = State.None; Remove(); }
            if (s == null) return;
            if (!Net.IsHost)
            {
                if (state != State.None && Time.time - heardAt > Stale) state = State.None;
                return;
            }
            PairTick(s);
            State was = state;
            if (!On.Value || !SpiderPet.Named) state = State.None;
            else state = killed ? State.Dead : paired ? State.Alive : State.None;
            // the colours of the wild one he danced for; else a female regal jumper's colouring (tan; the grey one if Bob himself is tan): UF/IFAS Featured Creatures IN309
            byte want = mateLook >= 0 ? (byte)SpiderLook.Clamp(mateLook) : (byte)(SpiderLook.CrewLook == TanCoat ? GreyCoat : TanCoat);
            if (state == State.Alive && (was != State.Alive || look != want))
            {
                look = want;
                Plugin.Dbg("[COMPANION] one is tagging along (" + SpiderLook.All[look].Name + ").");
            }
            ColdTick();
            if (Time.time >= nextSend || state != was) { nextSend = Time.time + SendEvery; Send(); }
        }

        private static void Send()
        {
            try
            {
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || nm.ConnectedClientsIds.Count < 2 || nm.CustomMessagingManager == null) return;
                using (FastBufferWriter w = new FastBufferWriter(64, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe((byte)state); w.WriteValueSafe(look);
                    w.WriteValueSafe(wandering); w.WriteValueSafe(spot); w.WriteValueSafe(frame != null); w.WriteValueSafe(warm);
                    w.WriteValueSafe(Time.time < metUntil ? metAt : Vector3.zero);
                    nm.CustomMessagingManager.SendNamedMessageToAll(Name, w);
                }
            }
            catch (Exception e) { CaughtLog.Once(e); }
        }

        internal static void OnMessage(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (Net.IsHost || sender != NetworkManager.ServerClientId) return;
                byte s, l; reader.ReadValueSafe(out s); reader.ReadValueSafe(out l);
                reader.ReadValueSafe(out wandering); reader.ReadValueSafe(out spot); reader.ReadValueSafe(out spotAboard); reader.ReadValueSafe(out warm);
                Vector3 met; reader.ReadValueSafe(out met);
                if (met != Vector3.zero) { metAt = met; metUntil = Time.time + MetShown; }
                state = (State)s; look = l; heardAt = Time.time;
            }
            catch (Exception e) { CaughtLog.Once(e); }
        }

        // a blow landed on it in this game
        internal static void Hit()
        {
            try
            {
                if (dead) return;
                if (Net.IsHost) { Kill(); return; }
                NetworkManager nm = NetworkManager.Singleton;
                if (nm == null || nm.CustomMessagingManager == null) return;
                using (FastBufferWriter w = new FastBufferWriter(4, Unity.Collections.Allocator.Temp))
                {
                    w.WriteValueSafe((byte)0);
                    nm.CustomMessagingManager.SendNamedMessage(HitName, NetworkManager.ServerClientId, w);
                }
            }
            catch (Exception e) { CaughtLog.Once(e); }
        }

        // a joiner says their blow landed: never while she is aboard here (nothing can hurt her there), and only from a living player near her
        internal static void OnHit(ulong sender, FastBufferReader reader)
        {
            try
            {
                if (!Net.IsHost || body == null || frame != null) return;   // (frame: the ship, while she is aboard)
                PlayerControllerB by = Net.Player(Net.SlotOf(sender));
                if (by == null || !by.isPlayerControlled || !Net.SenderNear(sender, body.transform.position, HitReach))
                {
                    Plugin.Dbg("[COMPANION] a hit from client " + sender + " ignored: dead or too far.");
                    return;
                }
                Kill();
            }
            catch (Exception e) { CaughtLog.Once(e); }
        }

        private static void Kill()
        {
            if (state != State.Alive) return;
            killed = true; nextSend = 0f;
            NewName();                                                 // he has to meet another
            Plugin.Dbg("[COMPANION] killed; he can meet another from the next moon.");
        }

        // where the named one is in this game: out as a creature, or aboard as the stowaway. Null: nowhere to be seen.
        private static Transform Bob(out Transform on, out bool ridden)
        {
            on = null; ridden = false;
            if (!SpiderPet.Named) return null;
            JumpingSpiderAI a = JumpingSpiderAI.Find(SpiderPet.PetId);
            if (a != null && !a.isEnemyDead)
            {
                PlayerControllerB rider = a.ApiRidden;                 // on somebody's head: it trails after them, on the floor
                ridden = rider != null;
                return ridden ? rider.transform : a.transform;
            }
            GameObject prop = Stowaway.Prop;
            if (prop == null || Stowaway.Hidden) return null;
            on = Stowaway.Ship;
            return prop.transform;
        }

        // every game, late in the frame (after the stowaway is placed)
        internal static void Draw()
        {
            if (state == State.None) { if (body != null) Remove(); return; }
            if (dead) { if (state != State.Dead || (StartOfRound.Instance != null && StartOfRound.Instance.inShipPhase)) Remove(); return; }
            if (state == State.Dead) { if (body != null) Fall(); return; }

            Transform on; bool ridden;
            Transform bob = Bob(out on, out ridden);
            if (bob == null)
            {
                // between aboard and outdoors he is in neither for a moment; in stealth it goes with him at once
                if (lostAt < 0f) lostAt = Time.time;
                if (body == null) return;
                if (Stowaway.Hidden || Time.time - lostAt > Linger) Remove(); else { Hop(body.transform); Animate(); }
                return;
            }
            lostAt = -1f;
            Vector3 at = on != null ? on.InverseTransformPoint(bob.position) : bob.position;
            Quaternion rot = on != null ? Quaternion.Inverse(on.rotation) * bob.rotation : bob.rotation;
            if (ridden) rot = Quaternion.Euler(0f, rot.eulerAngles.y, 0f);

            if (body == null) { if (!Make(on, at)) return; }
            else if (frame != on) Move(on, at, rot);
            if (look != dressed) Dress();
            Transform me = body.transform;

            if (Vector3.Distance(at, stillAt) >= 0.1f) { stillAt = at; stillSince = Time.time; }
            trail.Add(at, rot, Airborne(InWorld(on, at)));
            if (trail.Broken) { trail.Clear(); me.localPosition = Beside(on, at, rot); walking = false; EndHop(); EndWander(); }
            else if (!hopping && !Wander(me, on, ridden, at)) Follow(me, on, bob, ridden, at);
            // in a leap (or crouched for one) nothing moves her but the leap: where it ends was chosen clear before it began
            if (!Hop(me))
            {
                StayClear(me, on, bob, ridden, at);
                Ground(me, on);
            }
            if (!hopping) HuddleUp(me, on, at);
            Animate();
        }

        // along his path until it is near enough, then it stands and turns to him ('at': where he is, in the frame's terms)
        private static void Follow(Transform me, Transform on, Transform bob, bool ridden, Vector3 at)
        {
            float far = trail.Length(me.localPosition);
            if (held && Vector3.Distance(at, heldAt) >= Again) held = false;
            if (!walking && !held && far > Keep + Again) walking = true;
            // the floor ends here: she leaps it, once he is down (until then she waits, looking at him)
            if (walking && trail.NeedsLeap(me.localPosition))
            {
                if (BeginHop(me, on, bob, ridden, at)) return;
                walking = false;
            }
            if (walking)
            {
                float step = Mathf.Clamp(Slowest + (far - Keep) * 2f, Slowest, Fastest) * Time.deltaTime;
                Quaternion to = me.localRotation;
                me.localPosition = trail.Walk(me.localPosition, far > Keep ? Mathf.Min(step, far - Keep + 0.01f) : step, ref to);
                me.localRotation = Quaternion.Slerp(me.localRotation, to, 12f * Time.deltaTime);
                Stick(me, on);
                // near enough: it stops, but only with something under its feet, never half way through one of his leaps
                if (trail.Count == 0 || (far - step <= Keep && Footing(me))) walking = false;
                return;
            }
            Vector3 up = me.localRotation * Vector3.up;
            Vector3 toBob = Vector3.ProjectOnPlane(at - me.localPosition, up);
            if (toBob.sqrMagnitude > 0.01f) me.localRotation = Quaternion.RotateTowards(me.localRotation, Quaternion.LookRotation(toBob, up), 120f * Time.deltaTime);
        }

        // kept out of him and players: it gets out of the way sideways. Short of him (on a perch, on somebody's head) it
        // stops there (Ground puts it on the floor) instead of walking on to the very spot.
        private static void StayClear(Transform me, Transform on, Transform bob, bool ridden, Vector3 at)
        {
            Vector3 want = me.localPosition;
            bool nearBob = false, nearPlayer = false;
            // ridden: 'bob' is the player he sits on, who is in the list below
            if (!ridden) nearBob = OutOf(me, on, ref want, at, 0f, GapToBob(on));
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!Present(p)) continue;
                if (!OutOf(me, on, ref want, InFrame(on, p.transform.position), PlayerTall, PlayerGap)) continue;
                nearPlayer = true;
                if (p.transform == bob) nearBob = true;
            }
            if (!nearBob && !nearPlayer) return;
            bool stopped = going;                                     // a stroll ends where somebody is in the way
            going = false;
            if (nearBob) { walking = false; held = true; heldAt = at; }
            me.localPosition = Vector3.MoveTowards(me.localPosition, want, Fastest * Time.deltaTime);
            if (stopped && Net.IsHost && wandering) { spot = heading = me.localPosition; nextSend = 0f; }   // the others stop there too
        }

        // standing still with nothing under it (stopped short of a perch or a rider, or pushed off an edge): down to the floor
        private static void Ground(Transform me, Transform on)
        {
            RaycastHit floor;
            if (walking || Footing(me) || !FloorUnder(me.position + Vector3.up * 0.5f, Drop, out floor)) return;
            me.localPosition = InFrame(on, floor.point);
            me.localRotation = Quaternion.Euler(0f, me.localEulerAngles.y, 0f);
        }

        // 'want' moved clear of one body, to a side with no wall in the way and, if it is standing on a floor, floor there too
        // (off a ledge it would be put down below). No such side: 'want' is left as it was and it stays. True if it was too near.
        private static bool OutOf(Transform me, Transform on, ref Vector3 want, Vector3 foot, float tall, float gap)
        {
            Vector3 clear = want;
            if (!CompanionTrail.KeepOff(ref clear, foot, tall, gap, me.localRotation * Vector3.back)) return false;
            trail.Skip(foot, tall, gap);
            Vector3 centre = new Vector3(foot.x, clear.y, foot.z), middle = InWorld(on, centre);
            bool standing = FloorBy(me.position);
            foreach (float turn in Sides)
            {
                Vector3 side = centre + Quaternion.Euler(0f, turn, 0f) * (clear - centre);
                Vector3 there = InWorld(on, side);
                if (Blocked(me.position + Vector3.up * 0.25f, there + Vector3.up * 0.25f)) continue;
                // ...and floor a little further out too, as far as her body reaches past her middle
                if (standing && !(FloorBy(there) && FloorBy(there + (there - middle).normalized * Overhang))) continue;
                want = side;
                break;
            }
            return true;
        }

        // he has nothing under him: a leap, a wall, somebody's head (lower than any of his arcs, higher than a stair step)
        private static bool Airborne(Vector3 world)
        {
            RaycastHit floor;
            return !FloorUnder(world + Vector3.up * 0.3f, 0.3f + AirAbove, out floor);
        }

        private static bool FloorBy(Vector3 world)
        {
            RaycastHit floor;
            return FloorBeside(world, out floor);
        }

        // the floor within StepDown above or below a place in the world
        private static bool FloorBeside(Vector3 world, out RaycastHit floor)
        {
            return FloorUnder(world + Vector3.up * StepDown, 2f * StepDown, out floor);
        }

        // the first floor at most 'down' below a place in the world
        private static bool FloorUnder(Vector3 world, float down, out RaycastHit floor)
        {
            return Physics.Raycast(world, Vector3.down, out floor, down, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        // a wall, a floor or a ceiling between two places in the world
        private static bool Blocked(Vector3 from, Vector3 to)
        {
            return Physics.Linecast(from, to, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        // a player to keep clear of: in the game and alive
        private static bool Present(PlayerControllerB p) { return p != null && p.isPlayerControlled && !p.isPlayerDead; }

        // aboard he is drawn smaller, and so is she
        private static float GapToBob(Transform on) { return on != null ? BobGap * Stowaway.Size : BobGap; }

        // a place in the world, in the frame's terms
        private static Vector3 InFrame(Transform on, Vector3 world) { return on != null ? on.InverseTransformPoint(world) : world; }

        // and the other way round
        private static Vector3 InWorld(Transform on, Vector3 local) { return on != null ? on.TransformPoint(local) : local; }

        private static bool Footing(Transform me)
        {
            return Physics.Raycast(me.position + me.up * 0.15f, -me.up, 0.45f, StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        // a clear spot to appear at, in the frame's terms: beside his place aboard, else just behind him on the floor
        private static Vector3 Beside(Transform on, Vector3 at, Quaternion rot)
        {
            if (on != null) return on.InverseTransformPoint(Stowaway.DropSpot());
            Vector3 back = rot * Vector3.back; back.y = 0f;
            return Stowaway.FloorAt(at + back.normalized * Keep);
        }

        private static void Animate()
        {
            if (life != null)
            {
                try { life.Tick(); } catch (Exception e) { life = null; Plugin.Log.LogWarning("[COMPANION] its idle movement stopped (" + e.Message + ")"); }
                // apart from the above: an error in her cold pose must not stop the rest of her movement, and says what it was
                try { ColdPose(); } catch (Exception e) { CaughtLog.Once(e, "[COMPANION] her cold pose failed"); }
            }
            if (legs != null)
            {
                try { legs.Tick(); } catch (Exception e) { legs = null; Plugin.Log.LogWarning("[COMPANION] its legs stopped (" + e.Message + ")"); }
            }
        }

        private static bool Make(Transform on, Vector3 at)
        {
            if (failed) return false;
            GameObject g = null;
            try
            {
                g = new GameObject("HungToDry_CompanionJumper");
                g.transform.SetParent(on, false);
                g.transform.localPosition = on == null && Time.time < metUntil && Vector3.Distance(metAt, at) < Drop ? metAt : Beside(on, at, Quaternion.identity);
                GameObject worn = JumperModel.WearOn(g.transform);
                if (worn == null) { UnityEngine.Object.Destroy(g); failed = true; return false; }
                // something for a shovel to find: a trigger on the enemy layer (19), so nothing bumps into it
                GameObject hit = new GameObject("Hit");
                hit.layer = 19;
                hit.transform.SetParent(g.transform, false);
                hit.transform.localPosition = Vector3.up * 0.3f;
                SphereCollider ball = hit.AddComponent<SphereCollider>();
                ball.isTrigger = true; ball.radius = 0.35f;
                hit.AddComponent<CompanionHit>();
                hit.SetActive(on == null);                                 // not aboard, where Bob cannot be hurt either
                body = g; model = worn.transform; target = hit; frame = on; walking = false; trail.Clear();
                Dress();
                Scale();
                Rig();
                return true;
            }
            catch (Exception e)
            {
                if (g != null) UnityEngine.Object.Destroy(g);
                Remove(); failed = true;
                Plugin.Log.LogWarning("[COMPANION] could not be shown (" + e.Message + ")");
                return false;
            }
        }

        private static void Dress()
        {
            dressed = look;
            JumperModel.Dress(model.GetComponentInChildren<SkinnedMeshRenderer>(), Plugin.JumperColours.Value ? SpiderLook.Clamp(look) : 0);
        }

        // after the model is put on: putting it on keeps its own world size, so the root is sized afterwards
        private static void Scale() { body.transform.localScale = Vector3.one * (frame != null ? Size * Stowaway.Size : Size); }

        private static void Rig()
        {
            legs = new SpiderLegs(model) { Carrier = frame };
            life = new SpiderLife(model, legs, 5UL) { Carrier = frame, Calm = false };    // not calm: none of the little touches that are Bob's
            EndHop(); EndWander(); EndCold();
        }

        // stepping between the ship and the moon: the same spider, in the other's terms
        private static void Move(Transform on, Vector3 at, Quaternion rot)
        {
            body.transform.SetParent(on, true);
            frame = on; walking = false; held = false; trail.Clear();
            Settle();
            if (Vector3.Distance(body.transform.localPosition, at) > Jumped) body.transform.localPosition = Beside(on, at, rot);
            Scale();
            target.SetActive(on == null);
            Rig();
        }

        // every joint back as the model was made
        private static void Settle()
        {
            if (legs != null) legs.Rest();
            if (life != null) life.Rest();
        }

        // killed: on its back where it was, until the crew leaves
        private static void Fall()
        {
            dead = true;
            if (hopping) { EndHop(); walking = false; Ground(body.transform, frame); }   // killed in a leap: down she goes
            Settle();
            legs = null; life = null;
            model.localPosition = new Vector3(0f, 0.9f, 0f);              // (as a dead jumper without a ragdoll: JumpingSpiderEnemy.KillEnemy)
            model.localRotation = Quaternion.Euler(0f, 0f, 180f);
            UnityEngine.Object.Destroy(target);
        }

        private static void Remove()
        {
            if (body != null) UnityEngine.Object.Destroy(body);
            EndCold(); warm = false;
            body = null; model = null; target = null; frame = null; legs = null; life = null; walking = false; held = false; dead = false; lostAt = -1f;
            EndHop(); EndWander();
            trail.Clear();
        }
    }

    internal sealed class CompanionHit : MonoBehaviour, IHittable
    {
        bool IHittable.Hit(int force, Vector3 hitDirection, PlayerControllerB playerWhoHit, bool playHitSFX, int hitID)
        {
            CompanionJumper.Hit();
            return true;
        }
    }
}
