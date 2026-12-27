// The jumping spider's own eight legs. Every game works them out for itself from where the body is (nothing extra is sent over the network):
// a foot stays planted on the ground until its resting spot (which moves and turns with the body) has got too far from it, then it steps
// there in a short arc. The legs go in two alternating sets of four (left 1, right 2, left 3, right 4, then the others), and each leg is
// bent to reach its foot: the first piece swings sideways at the hip, the next two bend like a knee.
// The pose numbers in this file (angles, lengths, timings) are hand-set to look right in game; they are not taken from the game.
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal sealed class SpiderLegs
    {
        // tuning (model units; the model is about 1.9 wide), set live with the kit: 'set SpiderLegs.StepAt 0.25'
        internal static float StepAt = 0.24f;       // a foot steps once its resting spot is this far from it
        internal static float StepTime = 0.13f;     // seconds a step takes
        internal static float Stride = 0.30f;       // how far (model units) the body goes over a planted foot while walking: sets the step rate
        internal static float StepHigh = 0.16f;     // how high the foot lifts
        internal static float Lead = 0.7f;          // how much of the body's movement during a step the foot aims ahead by
        internal static float Crouch = 0.10f;      // how much lower the body is held than modelled, which gives the legs room to reach
        internal static float WaveSide = 0.62f, WaveHeight = 1.70f, WaveForward = 0.84f;   // where the waving foot is held (model units from the spider's middle on the ground)
        // running (JumpingSpiderSprint.cs): longer, higher steps, blended in between these two speeds (metres a second)
        internal static float RunFrom = 5f, RunFull = 9f, RunStride = 0.9f, RunStepTime = 0.07f, RunStepHigh = 0.24f;
        internal float RunW;                                        // 0 = walking, 1 = flat out: worked out here, read by SpiderLife
        private const float MaxYaw = 40f;           // how far a hip swings from its resting direction

        private sealed class Leg
        {
            public string Name; public int Set, N; public bool Front, Left;
            public Transform Coxa, Femur, Shin;
            public Vector3 Hip, Knee0, Knee1, Toe;                 // resting joints, model space
            public float L1, L2; public Quaternion Basis1, Basis2;
            public Vector3 Foot, From, To; public float T = -1f;  // world; T >= 0 while stepping
            public Vector3 LastHome, Here; public bool Has; public float Dur = 0.13f;
            public bool Held;                                      // this step's landing spot was moved by the terrain (a wall, an edge): no re-aiming in the air
            public float Over;                                     // extra height of this step's arc, to clear a rise between its two ends
        }

        private readonly Transform model;
        internal Transform Carrier;                               // what it stands on, if that moves (the ship): feet ride along
        internal float? FlatFloor;                                // a level floor at this height on the carrier, in place of looking for ground
        private Matrix4x4 carried; private bool riding;
        internal float Greeting;                                  // set by SpiderLife: 0..1 while it is greeting (the other legs fidget)
        private float nextFidget;
        internal static float WallFootY = 0.02f;                  // flat wall: the feet's height in the model (the surface is at 0)
        internal float PerchW, TrunkRadius;                       // on a trunk: the feet round the bark
        internal float LatchW;                                     // riding on a head
        internal Vector3[] LatchFeet = new Vector3[8]; internal bool LatchGrip;   // set by the spider while riding: where each foot grips the player (world; left legs 0-3)
        internal bool ShoulderKnees;                                             // clinging behind a shoulder: the knees point back, not out
        private float shoulderKneeW;                                              // eased, so the knees swing over instead of flipping
        // which way each knee points there, in the model's space (left legs from the front, then right); goes with the foot spots of the
        // shoulder pose, so that neither shin nor knee goes into the body
        private static readonly Vector3[] ShoulderPoles =
        {
            new Vector3(0.82f, -0.33f, -0.46f), new Vector3(-0.22f, 0.11f, -0.97f), new Vector3(0.5f, -0.04f, -0.87f), new Vector3(0.82f, 0.2f, -0.55f),
            new Vector3(-0.16f, 0.88f, -0.45f), new Vector3(0.24f, 0.36f, -0.9f), new Vector3(-0.48f, 0.54f, -0.69f), new Vector3(-0.07f, 0.57f, -0.82f),
        };
        internal float EatW; internal Vector3 Food;                // eating (set by SpiderLife and the stowaway): the front feet hold the food (model space)
        internal static float FoodSide = 0.2f, FoodUnder = 0.04f;
        internal Vector3 ModelPoint(Vector3 world) { return model.InverseTransformPoint(world); }
        internal float SadW;                                      // set by SpiderLife: sad, the front legs drawn in under it
        internal float LoafW;                                     // set by SpiderLife: loafing, every leg folded in close and still
        internal float StretchW;                                  // set by SpiderLife: the waking stretch, front legs reached out ahead
        internal float TuckW;                                     // set by SpiderLife: napping, legs tucked in against the body
        // the nap tuck, by pair, for the right side (x mirrored on the left): where the foot rests and which way the knee points.
        // The lower piece of a leg is much the longer, so a foot under 0.55 to 0.7 from the hip cannot be reached (it goes through
        // the floor): the feet are drawn in along the body instead. Worked out offline (handoff_napspots\legpose.py).
        private static readonly Vector3[] TuckFeet = { new Vector3(0.18f, 0.04f, 0.90f), new Vector3(0.32f, 0.04f, 0.65f), new Vector3(0.18f, 0.04f, -0.70f), new Vector3(0.37f, 0.04f, -1.04f) };
        private static readonly Vector3[] TuckKnees = { new Vector3(1.6f, 1f, -0.6f), new Vector3(0.25f, 1f, 0.3f), new Vector3(0f, 1f, -0.3f), new Vector3(1f, 1f, -0.15f) };
        private static Vector3 Mirrored(Leg l, Vector3 v) { v.x *= Mathf.Sign(l.Toe.x); return v; }
        internal float TendW; internal Vector3 TendAt;            // set by SpiderLife: first aid, the front feet working on this spot (world)
        internal static float TendSide = 0.14f, TendBeat = 9f, TendLift = 0.08f;
        internal float TellW, AirW;                               // rearing up before a leap, and in the air
        internal float ThreatW, ThreatBeat;                       // set by SpiderLife: the threat display (JumpingSpiderThreat.cs), and its sway
        internal static float ThreatSide = 0.98f, ThreatHigh = 1.9f, ThreatAhead = 0.6f;   // where each raised front foot is held (model units)
        internal Vector2 AirDir = new Vector2(0f, 1f);            // set by SpiderLife: the way a leap goes (x right, y ahead)
        internal float Wave, WaveClock; internal bool WaveLeft;   // set by SpiderLife: how far one front leg is raised to wave, and which
        private bool Waving(Leg l) { return l.Front && l.Left == WaveLeft && Wave > 0f; }
        internal float TouchW; internal Vector3 TouchTarget; internal bool TouchLeft;   // set by JumpingSpiderTouch.cs: one front leg reaching for a pointing player's fingertip (world)
        private bool Touching(Leg l) { return l.Front && l.Left == TouchLeft && TouchW > 0f; }
        // where that side's front leg starts (world), for a straight line out along it
        internal bool Shoulder(bool left, out Vector3 at)
        {
            foreach (Leg l in legs) if (l.Front && l.Left == left) { at = l.Coxa.position; return true; }
            at = Vector3.zero; return false;
        }
        internal float DanceW, DanceT, Room = 1f; internal byte DanceKind;   // set by SpiderLife

        // dancing: how far this leg is off the ground (0..1) and where its foot is held up there
        private float DanceRaise(Leg l, out Vector3 hold)
        {
            hold = Vector3.zero;
            if (DanceW <= 0f) return 0f;
            float two = Mathf.PI * 2f, side = Mathf.Sign(l.Toe.x), high = Mathf.Lerp(0.55f, 1f, Room);
            if (DanceKind == SpiderDancing.Partner)
            {
                if (!l.Front) return 0f;
                float up = Mathf.Max(0f, Mathf.Sin(two * DanceT) * -side);
                hold = new Vector3(side * (0.74f + 0.08f * Mathf.Sin(two * 2f * DanceT)), 1.55f * high, 0.86f);
                return Mathf.Sqrt(up) * DanceW;
            }
            if (DanceKind == SpiderDancing.Court)
            {
                if (!l.Front) return 0f;                                  // both front legs up and out in a V, waving in turn
                float wave = Mathf.Sin(two * 2.2f * DanceT + (side > 0f ? 0f : Mathf.PI));
                hold = new Vector3(side * (0.85f + 0.18f * wave), (1.5f + 0.2f * wave) * high, 0.8f);
                return DanceW;
            }
            float u = SpiderLife.Shuffle(DanceT);
            if (l.N == 3)
            {
                hold = new Vector3(side * 1.05f, (1.45f + 0.22f * Mathf.Sin(two * 2f * DanceT + (side > 0f ? Mathf.PI : 0f))) * high, -0.12f + 0.12f * Mathf.Cos(two * 2f * DanceT));
                return (1f - u) * DanceW;
            }
            if (!l.Front) return 0f;
            hold = new Vector3(side * (0.78f + 0.12f * Mathf.Sin(two * 2f * DanceT)), (1.25f + 0.3f * Mathf.Abs(Mathf.Sin(two * 2f * DanceT))) * high, 0.9f);
            return u * DanceW;
        }
        private readonly List<Leg> legs = new List<Leg>();
        private Vector3 lastPos; private Quaternion lastRot; private bool started; private int lastSet = 1; private Vector3 smoothVel;
        internal bool Ready { get { return legs.Count == 8; } }

        internal SpiderLegs(Transform model)
        {
            this.model = model;
            var found = new Dictionary<string, Transform>();
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) found[t.name] = t;
            foreach (string side in new[] { "L", "R" })
                for (int n = 1; n <= 4; n++)
                {
                    string key = "leg" + n + "_" + side;
                    Transform c, f, s; Vector3 toe;
                    if (!found.TryGetValue(key + "_coxa", out c) || !found.TryGetValue(key + "_femur", out f) || !found.TryGetValue(key + "_shin", out s) || !JumperModel.EndOf(key + "_shin", out toe)) continue;
                    Leg l = new Leg { Name = key, N = n, Front = n == 1, Left = side == "L", Coxa = c, Femur = f, Shin = s, Set = ((n % 2 == 1) == (side == "L")) ? 0 : 1 };
                    l.Hip = model.InverseTransformPoint(c.position); l.Knee0 = model.InverseTransformPoint(f.position); l.Knee1 = model.InverseTransformPoint(s.position); l.Toe = toe;
                    l.L1 = Vector3.Distance(l.Knee0, l.Knee1); l.L2 = Vector3.Distance(l.Knee1, l.Toe);
                    Vector3 flat = l.Toe - l.Knee0; flat.y = 0f;
                    Vector3 normal = Vector3.Cross(flat.normalized, Vector3.up);
                    l.Basis1 = Quaternion.Inverse(Quaternion.LookRotation((l.Knee1 - l.Knee0).normalized, normal));
                    l.Basis2 = Quaternion.Inverse(Quaternion.LookRotation((l.Toe - l.Knee1).normalized, normal));
                    legs.Add(l);
                }
        }

        private Vector3 OnGround(Vector3 p, Vector3 up, float scale, Leg l = null)
        {
            if (FlatFloor.HasValue && Carrier != null)
            {
                Vector3 own = Carrier.InverseTransformPoint(p); own.y = FlatFloor.Value;
                return Carrier.TransformPoint(own) + up * (0.03f * scale);
            }
            // each leg feels for the ground on its own: walls in the way, low roofs, drops (LegGround; Militus, 7 Dec 2026)
            if (l != null && l.Coxa != null) return LegGround.Plant(l.Coxa.position, p, up, scale, model.position);
            RaycastHit h;
            int mask = StartOfRound.Instance != null ? StartOfRound.Instance.collidersAndRoomMaskAndDefault : ~0;
            if (Physics.Raycast(p + up * (1.1f * scale), -up, out h, 2.6f * scale, mask, QueryTriggerInteraction.Ignore)) return h.point + up * (0.03f * scale);
            return p;
        }

        // Every frame, after the body has been put where it belongs.
        internal void Tick()
        {
            if (model == null || legs.Count == 0) return;
            float dt = Time.deltaTime; if (dt <= 0f) return;
            shoulderKneeW = Mathf.MoveTowards(shoulderKneeW, ShoulderKnees ? 1f : 0f, 3f * dt);
            if (Carrier != null)
            {
                if (riding)
                {
                    Matrix4x4 moved = Carrier.localToWorldMatrix * carried.inverse;
                    lastPos = moved.MultiplyPoint3x4(lastPos);
                    foreach (Leg l in legs) { l.Foot = moved.MultiplyPoint3x4(l.Foot); l.From = moved.MultiplyPoint3x4(l.From); l.To = moved.MultiplyPoint3x4(l.To); }
                }
                carried = Carrier.localToWorldMatrix; riding = true;
            }
            float scale = model.lossyScale.x; Vector3 up = Vector3.up;
            Vector3 pos = model.position;
            Vector3 vel = started ? (pos - lastPos) / dt : Vector3.zero;
            float turn = started ? Mathf.DeltaAngle(lastRot.eulerAngles.y, model.eulerAngles.y) / dt : 0f;
            bool jumped = !started || (pos - lastPos).magnitude > 1.5f;   // over 1.5 m in one frame: moved there at once (teleport, spawn), not walked
            lastPos = pos; lastRot = model.rotation; started = true;
            if (vel.magnitude > 12f) vel = Vector3.zero;                  // faster than it can run: a glitch in the position, ignored
            vel.y = 0f;
            smoothVel = Vector3.Lerp(smoothVel, vel, 1f - Mathf.Exp(-18f * dt)); vel = smoothVel;
            // Walking (or turning fast) it is a continuous gait: one set of four is always in the air, the quicker it goes the quicker the
            // steps, and each foot is put down ahead of its resting spot by as much as the body will pass over it. (Waiting for a foot to
            // fall behind did not keep up: measured, nearly every step of a walking spider was an emergency one.)
            float speed = vel.magnitude / Mathf.Max(0.01f, scale);                       // model units per second
            float effort = speed + Mathf.Abs(turn) * Mathf.Deg2Rad * 0.9f;
            bool moving = effort > 0.9f;
            float runTo = AirW > 0.05f || LatchW > 0.05f ? 0f : Mathf.InverseLerp(RunFrom, RunFull, vel.magnitude);
            RunW = Mathf.MoveTowards(RunW, runTo, 4f * dt);
            float swing = moving ? Mathf.Clamp(Mathf.Lerp(Stride, RunStride, RunW) / effort, Mathf.Lerp(0.055f, RunStepTime, RunW), StepTime) : StepTime;

            bool busy0 = false, busy1 = false;
            foreach (Leg l in legs) if (l.T >= 0f) { if (l.Set == 0) busy0 = true; else busy1 = true; }

            // where each foot would like to be now (not yet on the ground), a little ahead of the movement and the turn
            Leg worst = null; float worstBy = 0f;
            foreach (Leg l in legs)
            {
                Vector3 rest = model.TransformPoint(l.Toe);
                Vector3 arm = rest - pos;
                // in the air: where its resting spot will be when it lands, and half a stance further; planted: judged from a little ahead
                float ahead = !moving ? StepTime * Lead : l.T >= 0f ? (1f - Mathf.Clamp01(l.T)) * l.Dur + 0.5f * l.Dur : 1.5f * swing;
                Vector3 home = pos + Quaternion.AngleAxis(Mathf.Clamp(turn * ahead, -25f, 25f), up) * arm + vel * ahead;
                l.LastHome = home; l.Here = rest;
                if (jumped || !l.Has) { l.Foot = OnGround(rest, up, scale, l); l.T = -1f; l.Has = true; continue; }
                if (l.T >= 0f) continue;
                float by = FlatDistance(rest, l.Foot) / (StepAt * scale);
                if (by > worstBy && by > 1f) { worstBy = by; worst = l; }
            }
            // the set that holds the furthest-behind foot steps next, as a set, unless the other set is still in the air
            // (a foot left more than twice as far behind steps whatever happens, so no leg is ever stretched out)
            if (moving)
            {
                if (!busy0 && !busy1 && !jumped)
                {
                    lastSet ^= 1;
                    foreach (Leg l in legs)
                        if (l.Set == lastSet && FlatDistance(l.LastHome, l.Foot) > 0.07f * scale) Begin(l, up, scale, swing);
                }
            }
            else if (worst != null && !(worst.Set == 0 ? busy1 : busy0))
            {
                lastSet = worst.Set;
                foreach (Leg l in legs)
                {
                    if (l.Set != worst.Set || l.T >= 0f) continue;
                    if (FlatDistance(l.LastHome, l.Foot) > StepAt * scale * 0.45f) Begin(l, up, scale, swing);
                }
            }
            foreach (Leg l in legs)
            {
                if (l.T >= 0f) continue;
                if (FlatDistance(l.Here, l.Foot) > StepAt * scale * Mathf.Lerp(2.2f, 2.8f, RunW)) Begin(l, up, scale, swing);
            }

            if (Greeting > 0.6f && !moving && Time.time >= nextFidget)
            {
                float live = Mathf.Clamp(SpiderLife.Liveliness, 0.1f, 2f);
                nextFidget = Time.time + UnityEngine.Random.Range(0.28f, 0.7f) / live;
                Leg f = legs[UnityEngine.Random.Range(0, legs.Count)];
                if (!Waving(f) && f.T < 0f)
                {
                    Vector3 off = model.rotation * new Vector3(UnityEngine.Random.Range(-0.1f, 0.1f), 0f, UnityEngine.Random.Range(-0.1f, 0.1f)) * scale;
                    f.LastHome = f.Here + off; Begin(f, up, scale, 0.17f);
                }
            }
            foreach (Leg l in legs)
            {
                // a waving front leg is off the ground: keep its planted spot under it for when it comes down
                if (LiftedByPose(l)) { l.Foot = OnGround(l.Here, up, scale); l.T = -1f; }
                if (l.T >= 0f)
                {
                    l.T += dt / l.Dur;
                    float k = Mathf.Clamp01(l.T);
                    if (!l.Held) l.To = new Vector3(l.LastHome.x, l.To.y, l.LastHome.z);     // keep aiming at where it will be needed
                    l.Foot = Vector3.Lerp(l.From, l.To, k * k * (3f - 2f * k)) + up * (Mathf.Sin(k * Mathf.PI) * (Mathf.Lerp(StepHigh, RunStepHigh, RunW) * scale + l.Over));
                    if (l.T >= 1f) { l.Foot = l.To; l.T = -1f; }
                }
                Bend(l);
            }
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            Vector3 off = a - b; off.y = 0f;
            return off.magnitude;
        }

        // is a pose holding this leg's foot off the ground?
        private bool LiftedByPose(Leg l)
        {
            if (AirW > 0.05f || LatchW > 0.05f || PerchW > 0.05f) return true;
            if ((Waving(l) && Wave > 0.05f) || (Touching(l) && TouchW > 0.05f)) return true;
            if (l.Front && ((TellW > 0.05f && TouchW <= 0f) || ThreatW > 0.05f || EatW > 0.05f || TendW > 0.05f)) return true;
            return DanceW > 0.05f && (l.Front || (DanceKind == SpiderDancing.Jam && l.N == 3));
        }

        private void Begin(Leg l, Vector3 up, float scale, float swing)
        {
            Vector3 aim = l.LastHome;
            Vector3 to = OnGround(aim, up, scale, l);
            // nowhere new to go (the terrain holds the foot where it already is): it stays planted instead of lifting and coming down on the same spot
            if ((to - l.Foot).magnitude < 0.06f * scale) { l.Held = true; return; }
            l.Dur = swing; l.From = l.Foot; l.To = to; l.T = 0f;
            Vector3 moved = l.To - aim; moved -= up * Vector3.Dot(moved, up); l.Held = moved.magnitude > 0.05f * scale;
            l.Over = FlatFloor.HasValue && Carrier != null ? 0f : LegGround.Over(l.From, l.To, up, scale, StepHigh * scale);   // lifted over any rise on the way
        }

        // where this leg's foot is drawn: its spot on the ground, moved by whatever poses are on (model space; later ones win)
        private Vector3 PosedFoot(Leg l, float danceUp, Vector3 danceHold)
        {
            Vector3 foot = model.InverseTransformPoint(l.Foot);
            if (Waving(l))
            {
                // one front leg held up high like a raised hand (from the user's photo): beside the head, the tip well above the eyes and a
                // little towards the player it faces, with a small wave at the top
                float ph = WaveClock * 6.5f;
                Vector3 hold = new Vector3(Mathf.Sign(l.Toe.x) * (WaveSide + 0.06f * Mathf.Sin(ph)), WaveHeight + 0.07f * Mathf.Cos(ph * 2f), WaveForward + 0.08f * Mathf.Sin(ph));
                foot = Vector3.Lerp(foot, hold, Wave);
            }
            if (l.Front && !Waving(l) && Greeting > 0f)
            {
                float tap = Mathf.Max(0f, Mathf.Sin(WaveClock * 3f + 1.3f));
                foot += new Vector3(Mathf.Sign(l.Toe.x) * 0.10f, tap * tap * 0.24f * SpiderLife.Liveliness, 0.08f) * Greeting;   // (out to the side, clear of the head)
            }
            if (Touching(l)) foot = Vector3.Lerp(foot, model.InverseTransformPoint(TouchTarget), TouchW);
            if (danceUp > 0f) foot = Vector3.Lerp(foot, danceHold, danceUp);
            else if (DanceW > 0f) foot.y += 0.13f * Room * DanceW * Mathf.Max(0f, Mathf.Sin(Mathf.PI * 4f * DanceT + l.Set * Mathf.PI));   // the others tap in time
            if (l.Front && TellW > 0f && TouchW <= 0f)      // (rearing up to reach a fingertip: neither front leg is thrown up; one reaches, the other stays down)
            {
                // rearing up: both front legs thrown up and apart, quivering
                Vector3 high = new Vector3(Mathf.Sign(l.Toe.x) * (0.70f + 0.02f * Mathf.Sin(Time.time * 43f + l.Toe.x * 9f)), 1.62f + 0.03f * Mathf.Sin(Time.time * 51f), 0.92f);
                foot = Vector3.Lerp(foot, high, TellW);
            }
            if (l.Front && ThreatW > 0f)
            {
                // the threat display: both front legs held up high and spread wide, swaying with the body and quivering
                float side = Mathf.Sign(l.Toe.x);
                Vector3 high = new Vector3(side * (ThreatSide + 0.07f * ThreatBeat * side + 0.015f * Mathf.Sin(Time.time * 41f + l.Toe.x * 7f)), ThreatHigh + 0.04f * Mathf.Sin(Time.time * 37f + side), ThreatAhead);
                foot = Vector3.Lerp(foot, high, ThreatW);
            }
            if (AirW > 0f)
            {
                // in the air: front legs reaching ahead to grab, the middle pairs out to the sides, the back pair trailing from the push
                float x = ByPair(l.N, 0.60f, 1.02f, 1.06f, 0.52f);
                float y = ByPair(l.N, 0.78f, 0.58f, 0.52f, 0.34f);
                float z = ByPair(l.N, 1.50f, 0.72f, -0.48f, -1.22f);
                // sideways (JumpingSpiderSideways.cs): the legs on the side it left stretch out behind from the push, the others tuck in under it,
                // fanned front to back as when it stands
                float across = Mathf.Abs(AirDir.x);
                if (across > 0.05f)
                {
                    bool stretched = Mathf.Sign(l.Toe.x) != Mathf.Sign(AirDir.x);
                    float sx = stretched ? 1.30f : 0.50f, sy = stretched ? 0.66f : 0.36f;
                    float sz = ByPair(l.N, 0.95f, 0.38f, -0.30f, -0.85f);
                    x = Mathf.Lerp(x, sx, across); y = Mathf.Lerp(y, sy, across); z = Mathf.Lerp(z, sz, across);
                }
                foot = Vector3.Lerp(foot, new Vector3(Mathf.Sign(l.Toe.x) * x, y, z), AirW);
            }
            if (EatW > 0f && l.Front)
            {
                // holding its food: a front foot each side of it, shifting a little as it turns the food over
                float side = Mathf.Sign(l.Toe.x);
                Vector3 grip = Food + new Vector3(side * FoodSide, -FoodUnder + 0.03f * Mathf.Sin(Time.time * 9f + side), 0f);
                foot = Vector3.Lerp(foot, grip, EatW);
            }
            if (TendW > 0f && l.Front)
            {
                // first aid: both front feet out to the part, as far as they reach, patting at it in turn
                float side = Mathf.Sign(l.Toe.x);
                Vector3 at = model.InverseTransformPoint(TendAt);
                Vector3 work = new Vector3(Mathf.Clamp(at.x, -0.35f, 0.35f) + side * TendSide,
                    Mathf.Clamp(at.y, 0.08f, 0.7f) + TendLift * Mathf.Max(0f, Mathf.Sin(Time.time * TendBeat + (side > 0f ? 0f : Mathf.PI))),
                    Mathf.Clamp(at.z, 0.55f, 1.05f));
                foot = Vector3.Lerp(foot, work, TendW);
            }
            if (SadW > 0f && l.Front) foot = Vector3.Lerp(foot, new Vector3(l.Toe.x * 0.45f, foot.y, l.Toe.z * 0.6f), SadW);
            if (LatchW > 0f)
            {
                // riding: hugging, feet down on the shoulders and upper back, fanned out front to back as when it stands
                float x = ByPair(l.N, 0.56f, 0.62f, 0.60f, 0.42f);
                float y = ByPair(l.N, -0.18f, -0.24f, -0.20f, -0.12f);
                float z = ByPair(l.N, 0.62f, 0.36f, -0.12f, -0.46f);
                Vector3 hug = new Vector3(Mathf.Sign(l.Toe.x) * x, y, z);
                if (LatchGrip) hug = model.InverseTransformPoint(LatchFeet[(l.Left ? 0 : 4) + l.N - 1]);   // on the player's own body
                foot = Vector3.Lerp(foot, hug, l.Front ? LatchW * (1f - Mathf.Max(ThreatW, Touching(l) ? TouchW : 0f)) : LatchW);   // front legs free for a threat display
            }
            if (PerchW > 0f)
            {
                Vector3 grip;
                if (TrunkRadius > 5f)
                {
                    // flat on a wall or ceiling: splayed wide and low, the front pair reaching ahead and the back pair behind, as a
                    // jumping spider sits on a window
                    float reachOut = ByPair(l.N, 1.05f, 1.15f, 1.15f, 1.08f);
                    float ahead = ByPair(l.N, 0.12f, 0.04f, -0.03f, -0.1f);
                    grip = new Vector3(l.Toe.x * reachOut, WallFootY, l.Toe.z * 1.05f + ahead);
                }
                else
                {
                    // on a trunk: each foot on the bark, following the trunk round (not found by a ray: the collider is not where the bark is drawn)
                    float r = Mathf.Max(0.3f, TrunkRadius / Mathf.Max(0.01f, model.lossyScale.x));
                    float x = l.Toe.x * 0.9f, side = Mathf.Min(Mathf.Abs(x), r * 0.94f);
                    float drop = r - Mathf.Sqrt(r * r - side * side);
                    grip = new Vector3(x, 0.02f - Mathf.Min(drop, 0.6f), l.Toe.z * 0.95f);
                }
                foot = Vector3.Lerp(foot, grip, PerchW);
            }
            if (LoafW > 0f) foot = Vector3.Lerp(foot, new Vector3(l.Toe.x * 0.34f, 0.06f, l.Toe.z * 0.5f), LoafW);
            if (TuckW > 0f) foot = Vector3.Lerp(foot, Mirrored(l, TuckFeet[l.N - 1]), TuckW);
            if (StretchW > 0f && l.N <= 2) foot = Vector3.Lerp(foot, new Vector3(l.Toe.x * 0.8f, 0.04f, l.Toe.z * 1.3f), StretchW);
            return foot;
        }

        // a value for each pair of legs, front to back (n is 1..4)
        private static float ByPair(int n, float first, float second, float third, float fourth)
        {
            switch (n)
            {
                case 1: return first;
                case 2: return second;
                case 3: return third;
                default: return fourth;
            }
        }

        // which way the knee points (model space)
        private Vector3 KneePole(Leg l, float danceUp)
        {
            // A knee bends upwards. A raised, waving front leg points up itself, so 'upwards' no longer says which way the knee goes and it
            // went in through the head: while waving, the knee is bent out to the leg's own side instead.
            Vector3 pole = Vector3.up;
            float raised = Mathf.Max(Mathf.Max(danceUp, l.Front ? Mathf.Max(EatW, TendW) : 0f), Mathf.Max(Waving(l) ? Wave : 0f, Touching(l) ? TouchW : 0f, l.Front ? Mathf.Max(Mathf.Max(TouchW > 0f ? 0f : TellW, ThreatW), AirW) : 0f));
            if (raised > 0f) pole = Vector3.Slerp(Vector3.up, new Vector3(Mathf.Sign(l.Toe.x), 0.05f, l.N == 3 ? -0.35f : 0.35f).normalized, Mathf.Clamp01(raised * 1.6f));
            if (LoafW > 0f) pole = Vector3.Slerp(pole, new Vector3(Mathf.Sign(l.Toe.x), 0.15f, l.N <= 2 ? 0.6f : -0.6f).normalized, LoafW);   // loafing: knees laid out flat, not stuck up
            if (TuckW > 0f) pole = Vector3.Slerp(pole, Mirrored(l, TuckKnees[l.N - 1]).normalized, TuckW);         // napping: knees up beside the body
            if (LatchW > 0f) pole = Vector3.Slerp(pole, new Vector3(Mathf.Sign(l.Toe.x), 1f, 0f).normalized, 0.5f * LatchW);   // riding: knees arched up and out round the head
            if (LatchW > 0f && shoulderKneeW > 0f)                                        // clinging behind a shoulder: knees up and back
                pole = Vector3.Slerp(pole, ShoulderPoles[(l.Left ? 0 : 4) + l.N - 1].normalized, LatchW * shoulderKneeW);
            return pole;
        }

        private void Bend(Leg l)
        {
            Vector3 danceHold; float danceUp = DanceRaise(l, out danceHold);
            Vector3 foot = PosedFoot(l, danceUp, danceHold);
            // hip: swing sideways towards the foot
            Vector3 a = l.Toe - l.Hip; a.y = 0f; Vector3 b = foot - l.Hip; b.y = 0f;
            float yaw = Mathf.Clamp(Vector3.SignedAngle(a, b, Vector3.up), -MaxYaw, MaxYaw);
            Quaternion hip = Quaternion.AngleAxis(yaw, Vector3.up);
            Vector3 s = model.InverseTransformPoint(l.Coxa.position) + hip * (l.Knee0 - l.Hip);
            // knee: two pieces from there to the foot, bent upwards
            Vector3 to = foot - s; float d = to.magnitude; if (d < 0.001f) return;
            Vector3 dir = to / d;
            float reach = l.L1 + l.L2 - 0.002f;
            if (d > reach) d = reach;
            d = Mathf.Max(d, Mathf.Abs(l.L1 - l.L2) + 0.002f);
            // law of cosines: the angle at the first joint between the line to the foot and the first piece (pieces L1 and L2, distance d;
            // d was kept between |L1 - L2| and L1 + L2 above, so the triangle always exists)
            float cos = Mathf.Clamp((l.L1 * l.L1 + d * d - l.L2 * l.L2) / (2f * l.L1 * d), -1f, 1f);
            Vector3 pole = KneePole(l, danceUp);
            Vector3 axis = Vector3.Cross(dir, pole); if (axis.sqrMagnitude < 0.0001f) axis = Vector3.Cross(dir, Vector3.forward);
            axis.Normalize();
            Vector3 d1 = Quaternion.AngleAxis(Mathf.Acos(cos) * Mathf.Rad2Deg, axis) * dir;
            Vector3 knee = s + d1 * l.L1;
            Vector3 d2 = (s + dir * d - knee).normalized;
            Quaternion world = model.rotation;
            l.Coxa.rotation = world * hip;
            l.Femur.rotation = world * (Quaternion.LookRotation(d1, axis) * l.Basis1);
            l.Shin.rotation = world * (Quaternion.LookRotation(d2, axis) * l.Basis2);
        }

        // For the stance (JumpingSpiderStance.cs): where the feet are on the ground (a stepping foot counts where it will land), as the
        // middle of the left feet less the right feet, of the front pairs less the back pairs, and their mean height above 'from' along
        // 'up' less the resting toes' own height. False until every foot has been put down once.
        internal bool FootPlane(Vector3 from, Vector3 up, out Vector3 leftToRight, out Vector3 backToFront, out float height)
        {
            leftToRight = backToFront = Vector3.zero; height = 0f;
            if (model == null || legs.Count != 8) return false;
            Vector3 left = Vector3.zero, right = Vector3.zero, front = Vector3.zero, back = Vector3.zero; float toes = 0f, sum = 0f;
            foreach (Leg l in legs)
            {
                if (!l.Has) return false;
                Vector3 f = l.T >= 0f ? l.To : l.Foot;
                if (l.Left) left += f; else right += f;
                if (l.N <= 2) front += f; else back += f;
                sum += Vector3.Dot(f - from, up); toes += l.Toe.y;
            }
            float scale = model.lossyScale.x;
            leftToRight = (right - left) * 0.25f; backToFront = (front - back) * 0.25f;
            height = sum / 8f - (toes / 8f + 0.03f) * scale;   // (0.03: the feet are put that far above the ground)
            return true;
        }

        // Dead (or switched off): the legs as modelled.
        internal void Rest()
        {
            foreach (Leg l in legs) { l.Coxa.localRotation = Quaternion.identity; l.Femur.localRotation = Quaternion.identity; l.Shin.localRotation = Quaternion.identity; l.Has = false; }
            started = false;
        }
    }
}
