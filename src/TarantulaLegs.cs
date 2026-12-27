// The burrowing tarantula's eight walking legs: a copy of the jumper's SpiderLegs (JumpingSpiderLegs.cs) reading TarantulaModel, so the
// two creatures can be tuned apart. The jumper-only poses (wave, dance, latch, perch, leap) stay unused here.
// The jumping spider's own eight legs. Every game works them out for itself from where the body is (nothing extra is sent over the network):
// a foot stays planted on the ground until its resting spot (which moves and turns with the body) has got too far from it, then it steps
// there in a short arc. The legs go in two alternating sets of four (left 1, right 2, left 3, right 4, then the others), and each leg is
// bent to reach its foot: the first piece swings sideways at the hip, the next two bend like a knee.
// The pose numbers in this file (angles, lengths, timings) are hand-set to look right in game; they are not taken from the game.
using System.Collections.Generic;
using UnityEngine;

namespace SpiderCocoon
{
    internal sealed class TarantulaLegs
    {
        // tuning (model units; the model is about 1.9 wide), set live with the kit: 'set SpiderLegs.StepAt 0.25'
        internal static float StepAt = 0.24f;       // a foot steps once its resting spot is this far from it
        internal static float EmergencyAt = 2.2f;    // a foot left more than this many StepAt behind its spot steps whatever the wave says (the wave gait's only override of its gate); lower = the distance trigger wins sooner
        internal static float StanceWidth = 0.85f;   // how wide the feet stand sideways, 1 = as modelled (Militus 13 Dec: "bring the tarantula feet in a bit, its posture looks too wide"); a doorway squeeze (Stance) can still narrow it further
        internal static bool GaitWave = true;      // walking: legs step in a wave, front to back on each side (Militus, 13 Dec: "the next leg doesnt leave its spot until the one before it has moved"); false = the old two sets
        internal static float TrackBlend = 0f, TrackMax = 0.9f, TrackTurnMax = 25f;   // follow-the-leader: how much of the way to the leader's old spot; how far (model units) that spot may be from the usual aim; no following while turning faster than this (deg/s)
        internal static float StrideReach = 1.0f;   // (1.4 until 13 Dec 2026: smaller hip swings) while walking, each foot lands this many times as far ahead of its resting spot as before (longer strides; Militus 13 Dec: "wider strides if you can")
        internal static float StepTime = 0.38f;     // (0.22 until Militus, 13 Dec 2026: lift high, do not swing back and forth rapidly) seconds a step takes (0.13 until 13 Dec 2026: Militus asked for less snappy legs; a 6 m spider)
        internal static float SwingMin = 0.1f;      // the quickest a step gets at speed (0.055 before)
        internal static bool SoftEase = false;      // (on until 13 Dec 2026: its middle moves a quarter faster) on: steps ease in and out more gently (smoother-step) instead of smooth-step
        private float underLogAt;
        // The front pair as feelers (Militus, 13 Dec 2026: "have the two front legs taken off of the walking logic, have them used primarily
        // for feeling the area in front of it"): they take no step and carry nothing. Each is held up and out ahead, moves slowly about, and
        // every so often reaches down to touch what is there, the two half a turn apart. It walks on the other six.
        internal bool FrontFeel;                                   // set by TarantulaAI (the old tarantula keeps eight walking legs)
        internal static float ProbeHigh = 0.55f;                   // how high the tip is held between touches (model units)
        internal static float ProbeAhead = 1.12f;                  // how far ahead, as a share of where the front foot is modelled
        internal static float ProbeSide = 0.85f;                   // how far out, the same
        internal static float ProbeOverHip = 0.10f;              // the most the tip may be above that leg's hip (model units)
        internal static float ProbeWalk = 1.6f;                      // seconds from one touch to the next while it walks
        private float probeClock;
        private float probeW;                                      // 0 standing: the pair rests on the floor, still. 1 walking: it feels ahead
                                                                   // (Militus, 13 Dec 2026: "when the tarantula is stationary the front legs dont need to wave about, only when its patrolling")
        private bool Probing(Leg l)
        {
            return FrontFeel && l.Front && AirW <= 0.05f && TellW <= 0.05f && FlickW <= 0.05f && StrikeW <= 0.05f && ShadeW <= 0.05f && !(NipW > 0.05f && l.Left == NipLeft) && FollowW <= 0.05f && LatchW <= 0.05f && PerchW <= 0.05f && DanceW <= 0.05f && !Waving(l);
        }
        private void Probe(Leg l, Vector3 up, float scale, Vector3 vel, float dt)
        {
            float side = Mathf.Sign(l.Toe.x), p = Mathf.Repeat(probeClock + (l.Left ? 0f : 0.5f), 1f), two = Mathf.PI * 2f;
            float dip = p > 0.6f ? Mathf.Sin((p - 0.6f) / 0.4f * Mathf.PI) : 0f;       // 0 held up, 1 touching
            Vector3 at = l.Toe - Vector3.up * StandHigh;
            at.x *= Mathf.Lerp(1f, ProbeSide * (1f + 0.18f * Mathf.Sin(two * p)), probeW) * Mathf.Min(1f, Stance);      // sweeping a little from side to side
            at.z *= Mathf.Lerp(1f, ProbeAhead * (1f + 0.05f * Mathf.Cos(two * p)), probeW);
            Vector3 want = model.TransformPoint(at);
            int mask = RoomMask() | LegGround.TreeLayerMask;
            RaycastHit h;
            // the ground under the tip: what it reaches down to, and what it is held clear above
            Vector3 ground = want;
            if (Physics.Raycast(want + up * (0.35f * scale), -up, out h, 1.6f * scale, mask, QueryTriggerInteraction.Ignore)) ground = h.point + up * (0.04f * scale);
            want = ground + up * (ProbeHigh * scale * (1f - dip) * probeW);
            // something between the hip and there (a wall, a trunk, a bank): the tip stops against it instead of going through
            Vector3 hip = l.Coxa.position, line = want - hip; float far = line.magnitude;
            if (far > 0.01f && Physics.Raycast(hip, line / far, out h, far, mask, QueryTriggerInteraction.Ignore)) want = h.point - line / far * (0.05f * scale);
            // never much above its own hip: held over a ramp or a ledge the leg otherwise went up over its head (Militus's picture, 13 Dec)
            want.y = Mathf.Min(want.y, hip.y + ProbeOverHip * scale);
            // resting: once down it stays where it is, unless the body has moved well off it
            if (probeW <= 0f && (l.Foot - want).magnitude < 0.3f * scale) want = l.Foot;
            l.Foot += vel * dt;                                                        // carried along with the body, then eased to the spot
            l.Foot = (l.Foot - want).magnitude > 2f * scale ? want : Vector3.Lerp(l.Foot, want, 1f - Mathf.Exp(-9f * dt));
            l.T = -1f; l.From = l.To = l.Foot; l.OnGround = false; l.Here = l.LastHome = l.Foot;
            if (StepLog && Time.time >= l.HeldLogAt)
            {
                l.HeldLogAt = Time.time + 0.4f;
                Plugin.Log.LogInfo("[TAIPROBE] " + l.Label + " tip " + Vector3.Dot(l.Foot - ground, up).ToString("0.00") + " m over the ground, hip " + Vector3.Dot(hip - ground, up).ToString("0.00") + " m over it, hip to tip " + (l.Foot - hip).magnitude.ToString("0.00") + " of reach " + ((l.L1 + l.L2 + (l.Tarsus != null ? l.L3 : 0f)) * scale).ToString("0.00") + " dip " + dip.ToString("0.00") + " found " + (ground.y - model.position.y).ToString("0.00") + " m up, tip " + (l.Foot.y - model.position.y).ToString("0.00") + " m up, touch " + (l.Left ? FeelL : FeelR).ToString("0.00") + " walk " + probeW.ToString("0.00") + " at " + l.Foot.ToString("F2"));
            }
        }

        // Walking, a foot stays where it is planted until the body has left it this far behind (model units, x scale = metres) (Militus,
        // 13 Dec 2026: "they need to stay locked to the floor until they need to move"). 0 = the old rule: it lifted again as soon as it was
        // MinStep from the spot it was aimed at, which is always ahead of it, so it lifted whenever its neighbours were down.
        internal static float StepBehind = 0.28f;
        internal static float MoveAt = 0.15f;       // model units a second (turning counts too) above which it walks rather than stands; 0.9 until the walk got slower than that
        internal float FeelL, FeelR;                // 0..1, set by TarantulaAI: that front leg is lifted off something it has felt (TarantulaFeelers.cs)
        internal float Brace;                          // 0..1: how hard it is bracing (turning hard or braking): the stance widens
        internal float Stance = 1f;                    // 1 = full stance; below 1 the legs are drawn in to fit a gap (set from the room measured at the sides)
        internal float? BodyGround;                    // world height of the ground right under the body (its centre ray), when it hit
        internal float Squeeze;                        // 0..1: how tight the room is (walls closer than its foot span): legs drawn in
        internal static float BraceWiden = 0.18f;      // at full brace the feet's resting spots go this much further out sideways (fraction of the spot's own distance from the middle)
        internal static float Stride = 0.30f;       // how far (model units) the body goes over a planted foot while walking: sets the step rate
        internal static float StepHigh = 0.30f;     // how high the foot lifts (0.16 until 13 Dec 2026)
        internal static float Lead = 0.7f;          // how much of the body's movement during a step the foot aims ahead by
        internal static float Crouch = 0.10f;      // how much lower the body is held than modelled, which gives the legs room to reach
        internal static float WaveSide = 0.62f, WaveHeight = 1.70f, WaveForward = 0.84f;   // where the waving foot is held (model units from the spider's middle on the ground)
        // Terrain feel (each foot looking for its own ground, the body carried on the feet): ON since 13 Dec 2026 (Militus: "yes on by default").
        // It was switched off on 7 Dec after the legs "freaking out when moving up terrain"; since then the retry storm, the edge-sample tilt,
        // the feet under a slab and feet past an edge were found and fixed (tarmove10 to 18), and the Vow slope test passed (tarmove14).
        internal static bool TerrainFeel = true;
        internal static bool StepLog;               // test: one [TAILEGS] line for every step a foot begins
        internal float StandHigh;                   // set by TarantulaAI: the body is carried this much higher (model units), so each foot rests that much lower in the model
        internal bool GroundRay;                    // set by TarantulaAI: each foot finds the ground under its spot by one ray straight down (not the terrain feel)
        internal static float FootOut = 0.35f;      // how far outwards the foot piece leans from straight down (0: plumb)
        private const float MaxYaw = 40f;           // how far a hip swings from its resting direction
        internal static float PoseEase = 0.2f;      // seconds for a foot to ease from where it was into a pose (a raised feeler at rear-up)

        private sealed class Leg
        {
            public string Name; public int Set, N; public bool Front, Left;
            public Transform Coxa, Femur, Shin;
            public Vector3 Hip, Knee0, Knee1, Toe;                 // resting joints, model space
            public float L1, L2; public Quaternion Basis1, Basis2;
            // A second lower piece, where the model has one (legN_S_foot under legN_S_shin; Militus, 7 Dec 2026, on why the legs look
            // stiff next to the Arachnid-dev spider: "ok do it"). Null on a model whose lower leg is one piece: then it is as before.
            public Transform Tarsus; public Vector3 Knee2; public float L3; public Quaternion Basis3;
            public Vector3 Foot, From, To; public float T = -1f;  // world; T >= 0 while stepping
            public Vector3 LastHome, Here; public bool Has; public float Dur = 0.13f;
            public char Src = '?';                                 // test: which rule gave the latest landing spot: F flat floor, R plain ray, L long ray (Plant found none), T ray from above the body's ground, P Plant, ? kept
            public float BeganAt = -9f;                            // when its latest step began (test: simultaneous lift-offs)
            public float HeldLogAt;                                // test: next time a refusal may be logged
            public float WantLag;                                  // (neighbour gait) how far behind its spot it was when it asked to step
            public int Seq;                                        // steps begun (a refused one counts: the leg has "moved on"), for the wave gait
            public bool Stepped;                                   // it has taken a step, so From is the spot it stood on before its latest one
            public float YawLast, YawLo = 999f, YawHi = -999f;     // test: the hip swing seen since the last read-out
            public int Taps;                                       // drumming: taps this foot has made
            public float NextTry;                                  // a refused step is not asked again before this time
            public bool Held;                                      // this step's landing spot was moved by the terrain (a wall, an edge): no re-aiming in the air
            public bool OnGround;                                  // its latest landing spot is real ground it found (not its usual spot kept for want of any)
            public float Over;                                     // extra height of this step's arc, to clear a rise between its two ends
            public readonly Quaternion[] Was = new Quaternion[4];  // the joints as last posed (hip, femur, shin, foot piece), for the joint speed limit
            public readonly Quaternion[] Asked = new Quaternion[4];// the pose each joint was last asked for (the [TAIFLIP] one-frame jump check)
            public bool Eased;                                     // Was and Asked hold a real pose (false: the next pose is taken at once)
            public float DbgYaw, DbgSide, DbgUp, DbgD, DbgFoot;    // what the last pose was worked out from, for the [TAIFLIP] read-out
            public bool Posed; public Vector3 PoseOff; public float PoseT;   // held by a pose: how far off its resting spot it was as it went in, and how much of the ease is done
            public string Label { get { return (Left ? "L" : "R") + N; } }   // as the test logs name it: L1..L4, R1..R4
            public int Index { get { return (Left ? 0 : 4) + N - 1; } }          // left legs I-IV are 0-3, then the right ones
            public Vector3 Spot { get { return T >= 0f ? To : Foot; } }          // where it stands, or is about to land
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
        // Test read-out ([TAILEGS]), counted here and read and cleared by the AI every 2 s.
        internal sealed class Stats
        {
            public float YawRate;                                       // the fastest a hip swung (degrees a second)
            public float JointRate, JointLag;                           // the fastest any joint turned after the speed limit (degrees a second), and the furthest one was held behind (degrees)
            public int Pulled, Tried, Steps, Braced, Held, Emerg, Gated; public float High;   // steps asked for, taken, put at a wall, held in place; emergency steps (the EmergencyAt rule fired); frames a foot wanted to step but the gait held it; the highest landing above the body's base
            public float Lag; public string LagLeg = "";                              // the furthest a foot was left behind its resting spot (metres), and which leg
            public float TravelSum, CycleSum, SwingSum, SpeedSum; public int CycleN;   // per step taken while walking: how far the foot moved, the time since that leg's previous step began, the step's duration, the body's speed (m/s)
            public int LegFrames, Over; public float OverMax; public string OverLeg = "";   // leg-frames counted, leg-frames with the foot beyond the leg's reach, the most beyond (m) and which leg
            public int SimAdj, SimOpp, SimOther, MaxAir; public string SimLast = "";   // legs that began a step within SimWindow of another: next to each other on a side, across from each other, or other; the most that were in the air; the latest adjacent/opposite pair

            public void Reset()
            {
                Tried = 0; Steps = 0; Braced = 0; Held = 0; Emerg = 0; Gated = 0; High = -9f;
                Lag = 0f; LagLeg = "";
                TravelSum = 0f; CycleSum = 0f; SwingSum = 0f; SpeedSum = 0f; CycleN = 0;
                LegFrames = 0; Over = 0; OverMax = 0f; OverLeg = "";
                SimAdj = 0; SimOpp = 0; SimOther = 0; MaxAir = 0; SimLast = ""; YawRate = 0f; JointRate = 0f; JointLag = 0f;
            }
        }
        internal readonly Stats Stat = new Stats();
        internal static float SimWindow = 0.06f;
        private float speedNow;
        // The fastest a leg joint may turn, degrees a second; 0 = no limit (Militus, 14 Dec 2026: "need to limit joint velocity").
        // Off while a pose has to be quick: rearing, leaping, striking, riding a head, on a wall or trunk.
        internal float JointSpeed;
        internal float JointEase;      // how quickly a joint closes on its pose under the limit (per second; 0 = at once)
        internal System.Action Planted;      // a foot has just come down from a step that moved it
        private bool Quick { get { return KickW > 0.01f || DrumW > 0.01f || FlickW > 0.01f || TellW > 0.01f || AirW > 0.01f || StrikeW > 0.01f || ShadeW > 0.01f || NipW > 0.01f || RearUp > 0.01f || LatchW > 0.01f || PerchW > 0.01f; } }
        internal float FollowW; internal Vector3[] FollowFeet = new Vector3[8];   // the tarantula: each foot put where the bunker spider's leg would be (world; left legs 0-3), so the trapdoor's leg moves carry over
        internal float SadW;                                      // set by SpiderLife: sad, the front legs drawn in under it
        internal float DrumW, DrumT;                              // drumming before a charge: the front legs tap the ground in turn
        private const float DrumRate = 5f, DrumHigh = 0.28f;      // taps a second for each leg; how high the foot lifts (model units)
        internal float KickW, KickT;                              // kicking bristles off its abdomen: the back pair scrapes
        internal float ShadeW, NipW; internal bool NipLeft;   // NipW: that front leg yanked up (JumperTarantulaNip.cs)
        internal bool FrontFeet(out Vector3 left, out Vector3 right)
        {
            left = right = Vector3.zero; int found = 0;
            foreach (Leg l in legs) if (l.Front) { if (l.Left) left = l.Foot; else right = l.Foot; found++; }
            return found == 2;
        }
        internal static Vector3 ShadeTip = new Vector3(-0.12f, 0.60f, 0.84f), ShadeLay = new Vector3(-0.8f, 0.25f, 0.1f);   // front feet over its eyes (right leg; model units, mirrored by side)
        internal float TellW, AirW;                               // rearing up before a leap, and in the air
        internal float FlickW, FlickT;                            // the flick (TarantulaAI.Flick.cs): how far into it, and seconds since it began
        internal static float FrontY0 = 1.30f, FrontY1 = 1.42f;   // reared front pair's hold height (1.62 / 1.78 until 15 Dec 2026). Live: 'set SpiderCocoon.TarantulaLegs.FrontY1 1.78'
        internal static float Rear2X = 1.05f, Rear2Y = 1.25f, Rear2Z = 0.55f;   // reared right up: where the second pair's feet are held (model units; wider and a little lower than the first pair's). Live: 'set SpiderCocoon.TarantulaLegs.Rear2Y 1.6'
        private bool Rear2(Leg l) { return l.N == 2 && RearUp > 0.05f && TellW > 0.05f; }   // the second pair is up too (Militus, 11 Dec 2026: four legs up in all)
        internal float RearUp, StrikeW, StrikeK;                  // against a jumping spider (JumperTarantulaFight.cs): reared right up (0..1, on top of TellW); the front legs raised to strike (StrikeW) and struck down (StrikeK 0 up .. 1 down)
        internal Vector2 AirDir = new Vector2(0f, 1f);            // set by SpiderLife: the way a leap goes (x right, y ahead)
        internal float Wave, WaveClock; internal bool WaveLeft;   // set by SpiderLife: how far one front leg is raised to wave, and which
        private bool Waving(Leg l) { return l.Front && l.Left == WaveLeft && Wave > 0f; }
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

        internal TarantulaLegs(Transform model)
        {
            this.model = model;
            var found = new Dictionary<string, Transform>();
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) found[t.name] = t;
            foreach (string side in new[] { "L", "R" })
                for (int n = 1; n <= 4; n++)
                {
                    string key = "leg" + n + "_" + side;
                    Transform c, f, s, ft = null; Vector3 toe, footEnd;
                    if (!found.TryGetValue(key + "_coxa", out c) || !found.TryGetValue(key + "_femur", out f) || !found.TryGetValue(key + "_shin", out s) || !TarantulaModel.EndOf(key + "_shin", out toe)) continue;
                    if (found.TryGetValue(key + "_foot", out ft) && TarantulaModel.EndOf(key + "_foot", out footEnd)) toe = footEnd; else ft = null;
                    Leg l = new Leg { Name = key, N = n, Front = n == 1, Left = side == "L", Coxa = c, Femur = f, Shin = s, Set = ((n % 2 == 1) == (side == "L")) ? 0 : 1 };
                    l.Hip = model.InverseTransformPoint(c.position); l.Knee0 = model.InverseTransformPoint(f.position); l.Knee1 = model.InverseTransformPoint(s.position); l.Toe = toe;
                    l.L1 = Vector3.Distance(l.Knee0, l.Knee1); l.L2 = Vector3.Distance(l.Knee1, l.Toe);
                    if (ft != null) { l.Tarsus = ft; l.Knee2 = model.InverseTransformPoint(ft.position); l.L2 = Vector3.Distance(l.Knee1, l.Knee2); l.L3 = Vector3.Distance(l.Knee2, l.Toe); }
                    Vector3 flat = l.Toe - l.Knee0; flat.y = 0f;
                    Vector3 normal = Vector3.Cross(flat.normalized, Vector3.up);
                    l.Basis1 = Quaternion.Inverse(Quaternion.LookRotation((l.Knee1 - l.Knee0).normalized, normal));
                    l.Basis2 = Quaternion.Inverse(Quaternion.LookRotation(((ft != null ? l.Knee2 : l.Toe) - l.Knee1).normalized, normal));
                    if (ft != null) l.Basis3 = Quaternion.Inverse(Quaternion.LookRotation((l.Toe - l.Knee2).normalized, normal));
                    legs.Add(l);
                }
        }

        // The ground as the feet have it (Militus, 7 Dec 2026: "the main body doesn't lift in correlation to the ground height"): the plane
        // through where the eight feet stand or are about to land, as its height at the spider's middle (above 'at') and its rise per
        // metre ahead and to the right. The body is carried on this, so it rides up with the feet instead of staying down between them.
        internal bool PlaneOk; internal float PlaneH, PlaneA, PlaneR;   // the ground under the body: height at its middle (above 'at'), rise per metre ahead and to the right
        internal static float PlaneTol = 0.25f;                          // model units: a foot further than this from that plane is not carried on
        internal static float FeetSpan = 0.5f;   // a foot more than this far (model units) above or below the ground under the body (else the middle foot height) is not carried on
        internal bool FeetPlane(Vector3 at, Vector3 fwd, Vector3 right, float? groundY, out float height, out float riseAhead, out float riseRight)
        {
            height = 0f; riseAhead = 0f; riseRight = 0f;
            // Feet far from the others in height (past an edge, down a drop: tester 13 Dec saw landings up to 3 m below) are not ground the body
            // stands on: they are left out, as the ground lean leaves out a sample past an edge. The middle height of the feet is the reference.
            var ys = new List<float>();
            foreach (Leg l in legs) { if (Supports(l)) ys.Add((l.Spot - at).y); }
            if (ys.Count < 5) return false;
            ys.Sort(); float med = groundY.HasValue ? groundY.Value - at.y : ys[ys.Count / 2], span = FeetSpan * model.lossyScale.x;
            // With the ground under the body known (a plane from the samples under and around it), a foot counts only if it is on THAT surface:
            // within PlaneTol of the plane. Feet past a ramp's side or a deck's edge stand on the floor below, level with each other and
            // well under the body's ground (tarmove17 log: 57 windows on the 4 m ramp, 7 below -0.3 m), and are no support for the body.
            float tol = PlaneTol * model.lossyScale.x;
            bool OffPlane(Vector3 f)
            {
                if (PlaneOk) return Mathf.Abs(f.y - (PlaneH + PlaneA * Vector3.Dot(f, fwd) + PlaneR * Vector3.Dot(f, right))) > tol;
                return Mathf.Abs(f.y - med) > span;
            }
            int n = 0; float my = 0f, mx = 0f, mz = 0f;
            foreach (Leg l in legs) { if (!Supports(l)) continue; Vector3 f = l.Spot - at; if (OffPlane(f)) continue; n++; my += f.y; mx += Vector3.Dot(f, right); mz += Vector3.Dot(f, fwd); }
            if (n < 5) return false;   // (only feet on ground they found count: a foot left at its usual spot moves with the body and would lift it by its own bootstraps)
            my /= n; mx /= n; mz /= n;
            float sxx = 0f, szz = 0f, sxy = 0f, szy = 0f;
            foreach (Leg l in legs)
            {
                if (!Supports(l)) continue; Vector3 f = l.Spot - at;
                if (OffPlane(f)) continue;
                float x = Vector3.Dot(f, right) - mx, z = Vector3.Dot(f, fwd) - mz, y = f.y - my;
                sxx += x * x; szz += z * z; sxy += x * y; szy += z * y;
            }
            if (sxx < 0.01f || szz < 0.01f) return false;
            riseRight = sxy / sxx; riseAhead = szy / szz;
            height = my - riseRight * mx - riseAhead * mz;
            return true;
        }

        // a foot the body can be carried on: one standing (or landing) on ground it found, not held up
        private bool Supports(Leg l) { return l.Has && l.OnGround && !Waving(l) && !Probing(l); }

        // Test read-out: the hips' swing, averaged over the eight legs (degrees from one end to the other) and the fastest; then cleared.
        internal string HipReport()
        {
            float sum = 0f, worst = 0f; int n = 0;
            foreach (Leg l in legs) { if (l.YawHi >= l.YawLo) { float r = l.YawHi - l.YawLo; sum += r; worst = Mathf.Max(worst, r); n++; } l.YawLo = 999f; l.YawHi = -999f; }
            return "hip swing mean " + (n > 0 ? sum / n : 0f).ToString("0") + " deg, widest " + worst.ToString("0") + ", fastest " + Stat.YawRate.ToString("0") + " deg/s; joints turned at most " + Stat.JointRate.ToString("0") + " deg/s (limit " + JointSpeed.ToString("0") + "), held back at most " + Stat.JointLag.ToString("0") + " deg";
        }

        // Test read-out ([TAIFEET]): each foot's height above the body's base, and whether it stands on ground it found.
        internal string FeetDump(Vector3 at)
        {
            var sb = new System.Text.StringBuilder();
            foreach (Leg l in legs) sb.Append(" " + l.Label + "=" + (l.Spot.y - at.y).ToString("0.00") + (l.OnGround ? "g" : "-") + l.Src + "@" + l.Spot.y.ToString("0.00"));
            return sb.ToString();
        }

        private static int RoomMask() { return StartOfRound.Instance != null ? StartOfRound.Instance.collidersAndRoomMaskAndDefault : ~0; }

        private static Vector3 JustAbove(Vector3 point, Vector3 up, float scale) { return point + up * (0.03f * scale); }

        // from a step above the spot, down as far as the leg could ever reach (trees left out)
        private static bool LongRay(Vector3 p, Vector3 up, float scale, out RaycastHit hit)
        {
            int mask = RoomMask() & ~LegGround.TreeLayerMask;
            return Physics.Raycast(p + up * (0.45f * scale), -up, out hit, 1.65f * scale, mask, QueryTriggerInteraction.Ignore);
        }

        private Vector3 OnGround(Vector3 p, Vector3 up, float scale, Leg l = null)
        {
            if (l != null) l.OnGround = false;
            if (FlatFloor.HasValue && Carrier != null)
            {
                if (l != null) l.Src = 'F';
                Vector3 own = Carrier.InverseTransformPoint(p); own.y = FlatFloor.Value;
                return JustAbove(Carrier.TransformPoint(own), up, scale);
            }
            if (GroundRay && !TerrainFeel)
            {
                // the long ray: the foot comes down onto the ground however high the body is carried
                RaycastHit gh;
                if (LongRay(p, up, scale, out gh)) { if (l != null) l.OnGround = true; return JustAbove(gh.point, up, scale); }
                return JustAbove(p, up, scale);
            }
            if (!TerrainFeel) return JustAbove(p, up, scale);
            // each leg feels for the ground on its own: walls in the way, low roofs, drops (LegGround)
            if (l != null && l.Coxa != null)
            {
                Vector3 g = LegGround.Plant(l.Coxa.position, p, up, scale, model.position, false); l.OnGround = LegGround.LastOnGround; l.Src = 'P';
                if (!l.OnGround && GroundRay)
                {
                    // the foot's own look-down only reaches a step above and below its spot: with the body carried high the ground is further
                    // down (Militus, 13 Dec: "the feet need to come down until they touch the ground no matter how high the body lifts up").
                    // The long ray from above the spot, down as far as the leg could ever reach, finds it.
                    RaycastHit gh;
                    if (LongRay(p, up, scale, out gh) && Vector3.Dot(gh.normal, up) >= LegGround.BankWalkable) { l.OnGround = true; l.Src = 'L'; return JustAbove(gh.point, up, scale); }
                }
                // A foot placed by the look-down above can be UNDER a surface when the body has sunk below it (the ramp's slab, a deck): its ray
                // starts under the slab and finds the floor beneath. The test log of 13 Dec showed all eight feet level at 0.4 to 0.9 m below the ground
                // under the body, and the body following them down (tarmove14, [TAIDIP]). So with the ray from above the ground under the body: if
                // that finds higher ground at this spot than the foot has, the foot goes there.
                if (GroundRay && BodyGround.HasValue)
                {
                    RaycastHit th = default(RaycastHit);
                    int tm = RoomMask() & ~LegGround.TreeLayerMask;
                    float top = Mathf.Max(p.y + 0.45f * scale, BodyGround.Value + 0.9f * scale), bottom = p.y - 1.2f * scale;
                    bool tHit = top > bottom && Physics.Raycast(new Vector3(p.x, top, p.z), -up, out th, top - bottom, tm, QueryTriggerInteraction.Ignore);
                    if (StepLog && Time.time >= underLogAt && BodyGround.Value - g.y > 0.15f * scale)
                    {
                        underLogAt = Time.time + 0.5f;
                        Plugin.Log.LogInfo("[TAIUNDER] foot placed by " + l.Src + " at y " + g.y.ToString("0.00") + " body ground " + BodyGround.Value.ToString("0.00") + "; ray from above: top " + top.ToString("0.00") + " bottom " + bottom.ToString("0.00") + " hit " + tHit + (tHit ? " at y " + th.point.y.ToString("0.00") + " normal.y " + th.normal.y.ToString("0.00") + " on " + th.collider.name + " layer " + th.collider.gameObject.layer : "") + "; needs rise > " + (0.15f * scale).ToString("0.00"));
                    }
                    if (tHit
                        && Vector3.Dot(th.normal, up) >= LegGround.BankWalkable && th.point.y > g.y + 0.15f * scale) { l.OnGround = true; l.Src = 'T'; return JustAbove(th.point, up, scale); }
                }
                return g;
            }
            RaycastHit h;
            if (Physics.Raycast(p + up * (1.1f * scale), -up, out h, 2.6f * scale, RoomMask(), QueryTriggerInteraction.Ignore)) return JustAbove(h.point, up, scale);
            return p;
        }

        // Every frame, after the body has been put where it belongs.
        internal void Tick()
        {
            if (model == null || legs.Count == 0) return;
            float dt = Time.deltaTime; if (dt <= 0f) return;
            if (Carrier != null) RideCarrier();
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
            bool moving = effort > MoveAt; speedNow = vel.magnitude;
            if (!moving) foreach (Leg q in legs) q.Seq = 0;      // standing: the wave starts afresh when it sets off
            float swing = moving ? Mathf.Clamp(Stride / effort, Mathf.Min(SwingMin, StepTime), StepTime) : StepTime;

            bool walking = vel.magnitude / scale > MoveAt;              // turning on the spot is not patrolling
            probeW = Mathf.MoveTowards(probeW, walking ? 1f : 0f, 2.5f * dt);
            if (walking) probeClock += dt / ProbeWalk;
            bool busy0 = false, busy1 = false;
            foreach (Leg l in legs) if (l.T >= 0f) { if (l.Set == 0) busy0 = true; else busy1 = true; }
            { int air = 0; foreach (Leg l in legs) if (l.T >= 0f) air++; if (air > Stat.MaxAir) Stat.MaxAir = air; }

            Leg worst = AimFeet(pos, vel, turn, moving, jumped, swing, up, scale);
            // the set that holds the furthest-behind foot steps next, as a set, unless the other set is still in the air
            // (a foot left more than twice as far behind steps whatever happens, so no leg is ever stretched out)
            if (moving)
            {
                if (GaitWave && !jumped)
                {
                    if (GaitNeighbour) StepNeighbours(pos, vel, turn, up, scale, swing);
                    else StepWave(up, scale, swing);
                }
                else if (!GaitWave && !busy0 && !busy1 && !jumped) StepNextSet(up, scale, swing);
            }
            else if (worst != null && !(worst.Set == 0 ? busy1 : busy0)) StepStanding(worst.Set, up, scale, swing);
            StepEmergencies(up, scale, swing);

            if (Greeting > 0.6f && !moving && Time.time >= nextFidget) Fidget(up, scale);
            foreach (Leg l in legs)
            {
                // a waving front leg is off the ground: keep its planted spot under it for when it comes down
                if (Probing(l)) { l.Posed = false; Probe(l, up, scale, vel, dt); Bend(l); continue; }
                if (HeldByPose(l)) FollowPose(l, up, scale, dt);
                else l.Posed = false;
                if (l.T >= 0f) AdvanceStep(l, up, scale, dt);
                Bend(l);
            }
        }

        private static Vector3 Level(Vector3 v) { v.y = 0f; return v; }   // the part of it along the ground

        // What it rides on has moved since the last frame (the ship): take the feet along.
        private void RideCarrier()
        {
            if (riding)
            {
                Matrix4x4 moved = Carrier.localToWorldMatrix * carried.inverse;
                lastPos = moved.MultiplyPoint3x4(lastPos);
                foreach (Leg l in legs) { l.Foot = moved.MultiplyPoint3x4(l.Foot); l.From = moved.MultiplyPoint3x4(l.From); l.To = moved.MultiplyPoint3x4(l.To); }
            }
            carried = Carrier.localToWorldMatrix; riding = true;
        }

        // Works out where each foot would like to be now, and returns the planted one furthest past StepAt from there (null if none is).
        private Leg AimFeet(Vector3 pos, Vector3 vel, float turn, bool moving, bool jumped, float swing, Vector3 up, float scale)
        {
            // where each foot would like to be now (not yet on the ground), a little ahead of the movement and the turn
            Leg worst = null; float worstBy = 0f;
            foreach (Leg l in legs)
            {
                Vector3 toeAt = l.Toe; toeAt.x *= (1f + BraceWiden * Brace) * Mathf.Min(StanceWidth, Stance);      // braced: the stance is wider, so the feet carry a turn's push
                Vector3 rest = model.TransformPoint(toeAt - Vector3.up * StandHigh);
                Vector3 arm = rest - pos;
                // in the air: where its resting spot will be when it lands, and half a stance further; planted: judged from a little ahead
                float ahead;
                if (!moving) ahead = StepTime * Lead;
                else if (l.T >= 0f) ahead = ((1f - Mathf.Clamp01(l.T)) * l.Dur + 0.5f * l.Dur) * StrideReach;
                else ahead = 1.5f * swing * StrideReach;
                Vector3 home = pos + Quaternion.AngleAxis(Mathf.Clamp(turn * ahead, -25f, 25f), up) * arm + vel * ahead;
                // Follow the leader (Militus, 13 Dec: "if each foot moves to where the one before it was, i think that would fix the walking gait
                // appearance"): walking straight, a foot aims for where the leg in front of it on its side stood before that leg's latest step,
                // as real spiders do. Blended (TrackBlend) and only when that spot is within TrackMax of where the foot would go anyway.
                if (moving && TrackBlend > 0f && Mathf.Abs(turn) < TrackTurnMax && l.N > 1)
                {
                    Leg lead = SideLeg(l.Left, l.N - 1);
                    if (lead != null && lead.Stepped)
                    {
                        Vector3 gap = Level(lead.From - home);
                        if (gap.magnitude < TrackMax * scale) home = Vector3.Lerp(home, new Vector3(lead.From.x, home.y, lead.From.z), TrackBlend);
                    }
                }
                l.LastHome = home; l.Here = rest;
                if (jumped || !l.Has) { l.Foot = OnGround(rest, up, scale, l); l.T = -1f; l.Has = true; l.Eased = false; l.Posed = false; continue; }
                if (l.T >= 0f || Probing(l)) continue;
                Vector3 off = Level(rest - l.Foot);
                float by = off.magnitude / (StepAt * scale);
                if (by > worstBy && by > 1f) { worstBy = by; worst = l; }
            }
            return worst;
        }

        private void StepNeighbours(Vector3 pos, Vector3 vel, float turn, Vector3 up, float scale, float swing)
        {
            // the legs that want a step, the one furthest behind first (the other project's queue modes go in the order the need arose; a
            // fixed front-to-back order would let the front legs take every free moment and starve the rear ones)
            var want = new List<Leg>();
            foreach (Leg l in legs)
            {
                if (l.T >= 0f || Time.time < l.NextTry || Probing(l)) continue;
                Vector3 off = Level(l.LastHome - l.Foot);
                // the other projects' trigger: the leg can no longer reach (IK error over a tolerance): here, the foot is further than
                // ReachStep of the leg's reach from its hip
                float reachNow = (l.L1 + l.L2) * model.lossyScale.x, used = ReachStep > 0f ? (model.TransformPoint(l.Hip) - l.Foot).magnitude / (reachNow * ReachStep) : 0f;
                float prio = Mathf.Max(off.magnitude / (MinStep * scale), used);
                if (StepBehind > 0f)
                {
                    // behind: how far the foot trails its resting spot along the way that spot is moving (walking and turning
                    // together); or it has got too far off in any direction
                    Vector3 way = Level(vel + Vector3.Cross(up * (turn * Mathf.Deg2Rad), l.Here - pos));
                    Vector3 gap = Level(l.Here - l.Foot);
                    float behind = way.sqrMagnitude > 0.0001f ? Vector3.Dot(gap, way.normalized) : 0f;
                    prio = Mathf.Max(Mathf.Max(behind / (StepBehind * scale), gap.magnitude / (StepBehind * 1.8f * scale)), used);
                }
                if (prio > 1f) { l.WantLag = prio; want.Add(l); }
            }
            want.Sort((x, y) => y.WantLag.CompareTo(x.WantLag));
            foreach (Leg l in want) { if (!NeighbourReady(l)) { Stat.Gated++; continue; } Begin(l, up, scale, swing); }
        }

        private void StepWave(Vector3 up, float scale, float swing)
        {
            foreach (Leg l in legs)
            {
                if (l.T >= 0f || Time.time < l.NextTry || Probing(l)) continue;
                Vector3 off = Level(l.LastHome - l.Foot);
                if (off.magnitude <= MinStep * scale) continue;
                if (!WaveReady(l)) { Stat.Gated++; continue; }
                Begin(l, up, scale, swing);
            }
        }

        // walking, the old two sets
        private void StepNextSet(Vector3 up, float scale, float swing)
        {
            lastSet ^= 1;
            foreach (Leg l in legs)
            {
                if (l.Set != lastSet || Probing(l)) continue;
                Vector3 off = Level(l.LastHome - l.Foot);
                if (off.magnitude > MinStep * scale) Begin(l, up, scale, swing);
            }
        }

        // standing: the whole set of the foot furthest behind
        private void StepStanding(int set, Vector3 up, float scale, float swing)
        {
            lastSet = set;
            foreach (Leg l in legs)
            {
                if (l.Set != set || l.T >= 0f || Probing(l)) continue;
                Vector3 off = Level(l.LastHome - l.Foot);
                if (off.magnitude > StepAt * scale * 0.45f) Begin(l, up, scale, swing);
            }
        }

        private void StepEmergencies(Vector3 up, float scale, float swing)
        {
            foreach (Leg l in legs)
            {
                if (l.T >= 0f || Probing(l)) continue;
                Vector3 off = Level(l.Here - l.Foot);
                { float lag = off.magnitude; if (lag > Stat.Lag) { Stat.Lag = lag; Stat.LagLeg = l.Label; } }
                if (off.magnitude > StepAt * scale * EmergencyAt) { Stat.Emerg++; Begin(l, up, scale, swing); }
            }
        }

        // greeting: a leg picked at random shifts its foot a little
        private void Fidget(Vector3 up, float scale)
        {
            float live = Mathf.Clamp(SpiderLife.Liveliness, 0.1f, 2f);
            nextFidget = Time.time + UnityEngine.Random.Range(0.28f, 0.7f) / live;
            Leg f = legs[UnityEngine.Random.Range(0, legs.Count)];
            if (!Waving(f) && !Probing(f) && f.T < 0f)
            {
                Vector3 off = model.rotation * new Vector3(UnityEngine.Random.Range(-0.1f, 0.1f), 0f, UnityEngine.Random.Range(-0.1f, 0.1f)) * scale;
                f.LastHome = f.Here + off; Begin(f, up, scale, 0.17f);
            }
        }

        // something other than walking has hold of this leg
        private bool HeldByPose(Leg l)
        {
            if (Waving(l) && Wave > 0.05f) return true;
            if (l.Front && (DrumW > 0.05f || FlickW > 0.05f || TellW > 0.05f || StrikeW > 0.05f || ShadeW > 0.05f || (NipW > 0.05f && l.Left == NipLeft) || (l.Left ? FeelL : FeelR) > 0.05f)) return true;
            if (Rear2(l) || (l.N == 4 && KickW > 0.05f)) return true;
            if (AirW > 0.05f || LatchW > 0.05f || FollowW > 0.05f || PerchW > 0.05f) return true;
            return DanceW > 0.05f && (l.Front || (DanceKind == SpiderDancing.Jam && l.N == 3));
        }

        // A posed leg's resting spot is followed at once (no lag walking); only how far off that it was as the pose took over is eased
        // away, so a raised feeler does not jump to the floor in one frame.
        private void FollowPose(Leg l, Vector3 up, float scale, float dt)
        {
            Vector3 at = OnGround(l.Here, up, scale);
            if (!l.Posed) { l.Posed = true; l.PoseOff = l.Foot - at; l.PoseT = 0f; }
            l.PoseT = Mathf.Min(1f, l.PoseT + dt / Mathf.Max(PoseEase, 0.01f));
            l.Foot = at + l.PoseOff * (1f - Mathf.SmoothStep(0f, 1f, l.PoseT)); l.T = -1f;
        }

        private void AdvanceStep(Leg l, Vector3 up, float scale, float dt)
        {
            l.T += dt / l.Dur;
            float k = Mathf.Clamp01(l.T);
            if (!l.Held) l.To = new Vector3(l.LastHome.x, l.To.y, l.LastHome.z);     // keep aiming at where it will be needed
            l.Foot = Vector3.Lerp(l.From, l.To, SoftEase ? k * k * k * (k * (6f * k - 15f) + 10f) : k * k * (3f - 2f * k)) + up * (Mathf.Sin(k * Mathf.PI) * (StepHigh * scale + l.Over));
            if (l.T >= 1f) { l.Foot = l.To; l.T = -1f; if (Planted != null && (l.To - l.From).magnitude > 0.25f * scale) Planted(); }   // (a small shuffle makes no sound)
        }

        private Leg SideLeg(bool left, int n) { foreach (Leg q in legs) if (q.Left == left && q.N == n) return q; return null; }
        private static bool Adjacent(Leg a, Leg b) { return a.Left == b.Left && Mathf.Abs(a.N - b.N) == 1; }   // next to each other on one side
        private static bool Opposite(Leg a, Leg b) { return a.N == b.N && a.Left != b.Left; }              // across from each other

        // The wave: a leg may start a step only when the leg in front of it on its side has begun one more step than it has (so it does not
        // leave its spot before that leg has moved); the front leg may go once the rear leg has caught up with it; and the leg across from it
        // is not in the air at the same time. (Militus, 13 Dec 2026.) Leg numbers 1..4 run front to back (assumed from the names).
        // Neighbour mode (gaitneighbour 1, an alternative to the wave; from the way PhilS94's Unity-Procedural-IK-Wall-Walking-Spider describes it: a leg
        // "desires" a step by distance, and a manager lets it go if the legs NEXT to it are not stepping: no fixed order). A foot past its threshold
        // may step when the legs next to it on its side and the one across are not in the air, and no neighbour lifted off in the last StepDelay.
        internal static bool ReachPull;              // test toggle: a foot held beyond its leg's reach is pulled in to a spot inside it instead of staying stretched
        internal static bool HeldLog;                // test: log why a step is refused ([TAIHELD], once a second per leg)
        internal static float MinStep = 0.07f;       // walking: a foot must be at least this far (model units, x scale = metres) from where it should be before it may step, and a step shorter than 0.85 of it is not taken (Militus 13 Dec: "a minimum distance the foot needs to travel before its allowed to move"). This was a fixed 0.07 / 0.06 before. Standing: StepAt (0.24) as before
        internal static float ReachStep = 0f;      // neighbour gait: a foot also asks to step once it is this share of the leg's reach from its hip (0 = off); the one asking most goes first
        internal static bool GaitNeighbour = true; internal static float StepDelay = 0.05f;
        private bool NeighbourReady(Leg l)
        {
            foreach (Leg q in legs)
            {
                if (!Adjacent(q, l) && !Opposite(q, l)) continue;
                if (q.T >= 0f || Time.time - q.BeganAt < StepDelay) return false;
            }
            return true;
        }

        private bool WaveReady(Leg l)
        {
            if (l.N > 1) { Leg lead = SideLeg(l.Left, l.N - 1); if (lead != null && lead.Seq <= l.Seq) return false; }
            else { Leg rear = SideLeg(l.Left, 4); if (rear != null && l.Seq > rear.Seq) return false; }
            Leg across = SideLeg(!l.Left, l.N);
            return across == null || across.T < 0f;
        }

        private void Begin(Leg l, Vector3 up, float scale, float swing)
        {
            if (Time.time < l.NextTry || l.Posed) return;
            Vector3 aim = l.LastHome;
            Vector3 to = OnGround(aim, up, scale, l);
            Stat.Tried++; if (LegGround.LastBraced) Stat.Braced++;
            // nowhere new to go (the terrain holds the foot where it already is): it stays planted instead of lifting and coming down on the same spot
            // held out of reach (the aim has no ground, so the draw-in still lands past the leg's reach): the spot is brought in towards the hip.
            // Sideways reach is what is left after the height: the hip stands well above the ground.
            if (ReachPull)
            {
                Vector3 hip0 = l.Coxa != null ? l.Coxa.position : model.TransformPoint(l.Hip); float reach0 = (l.L1 + l.L2) * model.lossyScale.x;
                Vector3 off = to - hip0; float high = Vector3.Dot(off, up); off -= up * high;
                if (Vector3.Distance(hip0, to) > reach0 * 0.97f && off.magnitude > 0.01f)
                {
                    float side = Mathf.Sqrt(Mathf.Max(0f, reach0 * reach0 * 0.85f - high * high));
                    Vector3 to2 = OnGround(hip0 + up * high + off.normalized * side, up, scale, l);
                    if (Vector3.Distance(hip0, to2) <= reach0 * 0.97f) { to = to2; Stat.Pulled++; }
                }
            }
            if ((to - l.Foot).magnitude < MinStep * 0.85f * scale)
            {
                if (HeldLog && Time.time >= l.HeldLogAt)
                {
                    // test: why a step is refused. The aim (where the foot should go), where the ground rules put it ('to'), and where the foot is.
                    l.HeldLogAt = Time.time + 1f;
                    Vector3 hip = l.Coxa != null ? l.Coxa.position : model.TransformPoint(l.Hip); float reach = (l.L1 + l.L2) * model.lossyScale.x;
                    RaycastHit ah; bool aimHit = Physics.Raycast(aim + up * (0.3f * scale), -up, out ah, 1.0f * scale, RoomMask(), QueryTriggerInteraction.Ignore);
                    Plugin.Log.LogInfo("[TAIAIM] " + l.Label + " ray down at the aim (0.3 m up, 1.0 m down): " + (aimHit ? "ground at y " + ah.point.y.ToString("0.00") + " normal.up " + Vector3.Dot(ah.normal, up).ToString("0.00") + " " + ah.collider.name : "NO GROUND") + "; foot y " + l.Foot.y.ToString("0.00"));
                    Plugin.Log.LogInfo("[TAIHELD] " + l.Label + " refused: foot " + l.Foot.ToString("F2") + " aim " + aim.ToString("F2") + " (" + Vector3.Distance(aim, l.Foot).ToString("0.00") + " m from the foot) rest " + l.Here.ToString("F2") + " to " + to.ToString("F2") + " (" + (to - l.Foot).magnitude.ToString("0.00") + " m from the foot); rule " + l.Src + " onGround=" + l.OnGround + " braced=" + LegGround.LastBraced + " hip " + hip.ToString("F2") + ", hip to aim " + Vector3.Distance(hip, aim).ToString("0.00") + " m, hip to foot " + Vector3.Distance(hip, l.Foot).ToString("0.00") + " m, leg reach " + reach.ToString("0.00") + " m, T " + l.T.ToString("0.00") + " held=" + l.Held);
                }
                l.Held = true; Stat.Held++; l.NextTry = Time.time + 0.3f; l.Seq++; return;
            }
            l.Dur = swing; l.From = l.Foot; l.To = to; l.T = 0f; l.Stepped = true; l.Seq++; Stat.Steps++;
            foreach (Leg q in legs)
            {
                if (q == l || Time.time - q.BeganAt > SimWindow) continue;
                if (Adjacent(q, l)) { Stat.SimAdj++; Stat.SimLast = "adjacent " + q.Label + "+" + l.Label; }
                else if (Opposite(q, l)) { Stat.SimOpp++; Stat.SimLast = "opposite " + q.Label + "+" + l.Label; }
                else Stat.SimOther++;
            }
            if (l.BeganAt > 0f && Time.time - l.BeganAt < 2f && speedNow > 0.5f)
            {
                Vector3 mv = Level(l.To - l.From);
                Stat.TravelSum += mv.magnitude; Stat.CycleSum += Time.time - l.BeganAt; Stat.SwingSum += l.Dur; Stat.SpeedSum += speedNow; Stat.CycleN++;
            }
            l.BeganAt = Time.time;
            Stat.High = Mathf.Max(Stat.High, Vector3.Dot(to - model.position, up));
            Vector3 moved = l.To - aim; moved -= up * Vector3.Dot(moved, up); l.Held = moved.magnitude > 0.05f * scale;
            l.Over = !TerrainFeel || (FlatFloor.HasValue && Carrier != null) ? 0f : LegGround.Over(l.From, l.To, up, scale, StepHigh * scale, false);   // lifted over any rise on the way
            if (StepLog) Plugin.Log.LogInfo("[TAILEGS] step leg " + l.Label + " aimed " + Vector3.Dot(aim - model.position, up).ToString("0.00") + " landed " + Vector3.Dot(to - model.position, up).ToString("0.00") + " m above base, moved aside " + moved.magnitude.ToString("0.00") + " m, onGround=" + l.OnGround + " wall=" + LegGround.LastBraced + " over=" + l.Over.ToString("0.00") + " travel=" + (l.To - l.From).magnitude.ToString("0.00") + " t=" + Time.time.ToString("0.00") + " speed=" + speedNow.ToString("0.00") + " footFromRest=" + Vector3.ProjectOnPlane(l.Here - l.From, up).magnitude.ToString("0.00"));
        }

        private float RearEase() { return RearUp * RearUp * (3f - 2f * RearUp); }

        // one value for each pair of legs, front to back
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

        // in the air: front legs reaching ahead to grab, the middle pairs out to the sides, the back pair trailing from the push
        private Vector3 AirHold(Leg l)
        {
            float x = ByPair(l.N, 0.60f, 1.02f, 1.06f, 0.52f);
            float y = ByPair(l.N, 0.78f, 0.58f, 0.52f, 0.34f);
            float z = ByPair(l.N, 1.50f, 0.72f, -0.48f, -1.22f);
            // sideways (JumpingSpiderSideways.cs): the legs on the side it goes reach out that way to grab, the others push in under it,
            // fanned front to back as when it stands
            float across = Mathf.Abs(AirDir.x);
            if (across > 0.05f)
            {
                bool lead = Mathf.Sign(l.Toe.x) == Mathf.Sign(AirDir.x);
                float sx = lead ? 1.30f : 0.50f, sy = lead ? 0.66f : 0.36f;
                float sz = ByPair(l.N, 0.95f, 0.38f, -0.30f, -0.85f);
                x = Mathf.Lerp(x, sx, across); y = Mathf.Lerp(y, sy, across); z = Mathf.Lerp(z, sz, across);
            }
            return new Vector3(Mathf.Sign(l.Toe.x) * x, y, z);
        }

        // riding: hugging, feet down on the shoulders and upper back, fanned out front to back as when it stands
        private Vector3 LatchHold(Leg l)
        {
            if (LatchGrip) return model.InverseTransformPoint(LatchFeet[l.Index]);   // on the player's own body
            float x = ByPair(l.N, 0.56f, 0.62f, 0.60f, 0.42f);
            float y = ByPair(l.N, -0.18f, -0.24f, -0.20f, -0.12f);
            float z = ByPair(l.N, 0.62f, 0.36f, -0.12f, -0.46f);
            return new Vector3(Mathf.Sign(l.Toe.x) * x, y, z);
        }

        private Vector3 PerchGrip(Leg l)
        {
            if (TrunkRadius > 5f)
            {
                // flat on a wall or ceiling: splayed wide and low, the front pair reaching ahead and the back pair behind, as a
                // jumping spider sits on a window
                float reachOut = ByPair(l.N, 1.05f, 1.15f, 1.15f, 1.08f);
                float ahead = ByPair(l.N, 0.12f, 0.04f, -0.03f, -0.1f);
                return new Vector3(l.Toe.x * reachOut, WallFootY, l.Toe.z * 1.05f + ahead);
            }
            // on a trunk: each foot on the bark, following the trunk round (not found by a ray: the collider is not where the bark is drawn)
            float r = Mathf.Max(0.3f, TrunkRadius / Mathf.Max(0.01f, model.lossyScale.x));
            float x = l.Toe.x * 0.9f, side = Mathf.Min(Mathf.Abs(x), r * 0.94f);
            float drop = r - Mathf.Sqrt(r * r - side * side);
            return new Vector3(x, 0.02f - Mathf.Min(drop, 0.6f), l.Toe.z * 0.95f);
        }

        private void Bend(Leg l)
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
            Vector3 danceHold; float danceUp = DanceRaise(l, out danceHold);
            if (danceUp > 0f) foot = Vector3.Lerp(foot, danceHold, danceUp);
            else if (DanceW > 0f) foot.y += 0.13f * Room * DanceW * Mathf.Max(0f, Mathf.Sin(Mathf.PI * 4f * DanceT + l.Set * Mathf.PI));   // the others tap in time
            if (l.Front && DrumW > 0f)
            {
                // half a beat apart: one foot is up while the other is on the ground; a tap sounds each time a foot comes down
                float beat = DrumT * DrumRate + (l.Left ? 0f : 0.5f);
                foot.y += DrumHigh * Mathf.Max(0f, Mathf.Sin(beat * Mathf.PI * 2f)) * DrumW;
                int taps = Mathf.FloorToInt(beat + 0.5f);
                if (taps != l.Taps) { if (taps > 0 && DrumW > 0.5f && Planted != null) Planted(); l.Taps = taps; }
            }
            if (l.N == 4 && KickW > 0f)
            {
                // up over the back of the abdomen and scraping down it, fast, the two legs in turn
                float rub = Mathf.Sin(KickT * 38f + (l.Left ? 0f : Mathf.PI));
                foot = Vector3.Lerp(foot, new Vector3(Mathf.Sign(l.Toe.x) * 0.28f, 0.72f + 0.10f * rub, -0.80f + 0.22f * rub), KickW);
            }
            if (l.Front && TellW > 0f)
            {
                // rearing up: both front legs thrown up and apart, quivering
                // (RearUp, against a jumping spider: higher and wider still, quivering harder)
                float q = 1f + 0.5f * RearUp;   // (was 1 + 2 x RearUp: Militus, 18 Dec 2026, "legs are a bit too shakey")
                // (against a jumping spider, RearUp: higher still, straight up in the leg's own line from its hip, with no twist at any
                // joint. Militus, 7 Dec 2026)
                float e = RearEase();
                Vector3 high = new Vector3(Mathf.Sign(l.Toe.x) * (Mathf.Lerp(0.70f, 0.73f, e) + 0.02f * q * Mathf.Sin(Time.time * 43f + l.Toe.x * 9f)), Mathf.Lerp(FrontY0, FrontY1, e) + 0.03f * q * Mathf.Sin(Time.time * 51f), Mathf.Lerp(0.92f, 1.03f, e));
                foot = Vector3.Lerp(foot, high, TellW);
            }
            if (Rear2(l))
            {
                // (15 Dec 2026, Militus: threat pose legs too high, brought down ~20%: front Y 1.62/1.78 -> 1.30/1.42, second pair Y 1.55 -> 1.25) reared right up at a jumping spider: the second pair comes up as well, wider than the first, quivering with it
                float e = RearEase();
                Vector3 high = new Vector3(Mathf.Sign(l.Toe.x) * (Rear2X + 0.02f * Mathf.Sin(Time.time * 41f + l.Toe.x * 7f)), Rear2Y + 0.03f * Mathf.Sin(Time.time * 49f + 1.3f), Rear2Z);
                foot = Vector3.Lerp(foot, high, TellW * e);
            }
            if (AirW > 0f) foot = Vector3.Lerp(foot, AirHold(l), AirW);
            float flickCurl = 0f;
            if (l.Front && FlickW > 0f)
            {
                // the flick (Militus, 14 Dec 2026): level in front of it, the tips curled under toward its fangs with the knees up, then both
                // lashed forward and out. (Knees turned out and flung wide "looks like its about to go swimming".)
                float sx = Mathf.Sign(l.Toe.x);
                float curl = Mathf.SmoothStep(0f, 1f, (FlickT - TarantulaAI.FlickRaise) / TarantulaAI.FlickCurl);
                float away = Mathf.Clamp01((FlickT - TarantulaAI.FlickTell) / TarantulaAI.FlickSnap);
                Vector3 aim = Vector3.Lerp(new Vector3(sx * 0.25f, 0.48f, 2.10f), new Vector3(sx * 0.22f, 0.16f, 0.82f), curl);      // tucked in under, toward its fangs
                foot = Vector3.Lerp(foot, Vector3.Lerp(aim, new Vector3(sx * 0.95f, 0.62f, 2.05f), away), FlickW);      // lashed forward and out
                flickCurl = curl * (1f - away);
            }
            if (l.Front && StrikeW > 0f)
            {
                // the strike: both front legs up over its head as it comes, then struck down in front of it
                float sx = Mathf.Sign(l.Toe.x);
                foot = Vector3.Lerp(foot, Vector3.Lerp(new Vector3(sx * 0.62f, 1.85f, 1.00f), new Vector3(sx * 0.48f, 0.02f, 1.62f), StrikeK), StrikeW);
            }
            if (SadW > 0f && l.Front) foot = Vector3.Lerp(foot, new Vector3(l.Toe.x * 0.45f, foot.y, l.Toe.z * 0.6f), SadW);
            if (LatchW > 0f) foot = Vector3.Lerp(foot, LatchHold(l), LatchW);
            if (FollowW > 0f) foot = Vector3.Lerp(foot, model.InverseTransformPoint(FollowFeet[l.Index]), FollowW);
            if (PerchW > 0f) foot = Vector3.Lerp(foot, PerchGrip(l), PerchW);
            float feeler = l.Front ? (l.Left ? FeelL : FeelR) : 0f;
            // it has met something: the leg comes up high and out ahead, off it (the reference clip)
            if (feeler > 0f) foot = Vector3.Lerp(foot, new Vector3(Mathf.Sign(l.Toe.x) * 0.90f, 0.50f, 1.40f), feeler * feeler * (3f - 2f * feeler));
            // hip: swing sideways towards the foot
            Vector3 a = Level(l.Toe - l.Hip), b = Level(foot - l.Hip);
            float swing = l.Front ? Mathf.Lerp(MaxYaw, 75f, FlickW) : MaxYaw;      // (the flick brings the front hips right in)
            float yaw = Mathf.Clamp(Vector3.SignedAngle(a, b, Vector3.up), -swing, swing);
            // test read-out: how far and how fast each hip swings ([TAILEGS])
            if (l.YawHi >= l.YawLo && Time.deltaTime > 0f) Stat.YawRate = Mathf.Max(Stat.YawRate, Mathf.Abs(yaw - l.YawLast) / Time.deltaTime);
            l.YawLast = yaw; l.YawLo = Mathf.Min(l.YawLo, yaw); l.YawHi = Mathf.Max(l.YawHi, yaw);
            Quaternion hip = Quaternion.AngleAxis(yaw, Vector3.up);
            Vector3 s = model.InverseTransformPoint(l.Coxa.position) + hip * (l.Knee0 - l.Hip);
            // The foot piece, where the model has one: it comes down on its spot from above and a little from the inside, as a spider's
            // does, so the leg arches up and over to its foot. The two pieces above it then reach for its top end (the ankle). Where
            // the ankle would be out of their reach the foot piece is straightened towards the line of the leg until it is not; a leg
            // held up (waving, rearing, in the air) is straight to its tip.
            Vector3 tip = foot; bool three = l.Tarsus != null; float fdUp = 0f;
            // eyes covered (TarantulaAI.Shade.cs): each front foot laid across its own side of the face
            float shaded = l.Front ? ShadeW : 0f, shadeSide = Mathf.Sign(l.Toe.x);
            if (shaded > 0f) foot = Vector3.Lerp(foot, new Vector3(shadeSide * ShadeTip.x, ShadeTip.y, ShadeTip.z), shaded);
            float yanked = l.Front && l.Left == NipLeft ? NipW : 0f;
            if (yanked > 0f) foot = Vector3.Lerp(foot, new Vector3(shadeSide * 0.75f, 1.0f, 0.95f), yanked);
            if (three)
            {
                Vector3 line = foot - s; float ld = line.magnitude; if (ld < 0.001f) return; line /= ld;
                Vector3 flat = new Vector3(line.x, 0f, line.z); if (flat.sqrMagnitude < 0.0001f) flat = new Vector3(Mathf.Sign(l.Toe.x), 0f, 0f); flat.Normalize();
                Vector3 fd = (Vector3.down + flat * FootOut).normalized;
                float rearing = 0f;
                if (l.Front) rearing = TellW;
                else if (Rear2(l)) rearing = TellW * RearUp;
                float held = Mathf.Max(Mathf.Max(danceUp, Mathf.Max(LatchW, feeler)), Mathf.Max(Waving(l) ? Wave : 0f, Mathf.Max(AirW, rearing)));
                if (l.Front) held = Mathf.Max(held, FlickW);
                fd = Vector3.Slerp(fd, line, Mathf.Clamp01(held * 1.6f));
                if (flickCurl > 0f) fd = Vector3.Slerp(fd, new Vector3(-Mathf.Sign(l.Toe.x) * 0.2f, -0.55f, -0.8f).normalized, flickCurl * 0.8f);      // the tip hooks back in
                if (shaded > 0f) fd = Vector3.Slerp(fd, new Vector3(shadeSide * ShadeLay.x, ShadeLay.y, ShadeLay.z).normalized, shaded);
                if (yanked > 0f) fd = Vector3.Slerp(fd, line, yanked);
                // Straightened only as far as it takes, found by halving: in fixed steps of 0.4 the foot piece and the shin jumped
                // 50 degrees in one frame each time the ankle crossed the limit (Militus, 14 Dec 2026: "they are still snapping").
                float most = l.L1 + l.L2 - 0.002f;
                if ((foot - fd * l.L3 - s).magnitude > most)
                {
                    float lo = 0f, hi = 1f;
                    for (int i = 0; i < 12; i++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        if ((foot - Vector3.Slerp(fd, line, mid) * l.L3 - s).magnitude > most) lo = mid; else hi = mid;
                    }
                    fd = Vector3.Slerp(fd, line, hi);
                }
                fdUp = fd.y; foot = foot - fd * l.L3;
            }
            // knee: two pieces from there to the foot, bent upwards
            Vector3 to = foot - s;
            // The ankle is kept a little out from the hip on the leg's own side: right over or under it, the line to it swings right
            // round for a hair's movement and the knee flips (14 Dec 2026 log: 93 and 180 degrees in one frame).
            Vector3 out1 = Level(hip * (l.Toe - l.Hip)); out1.Normalize();
            float along = Vector3.Dot(to, out1), least = 0.3f * (l.L1 + l.L2);
            if (along < least) to += out1 * (least * Mathf.Exp(along / least - 1f) - along);
            float d = to.magnitude; if (d < 0.001f) return;
            Vector3 dir = to / d;
            float reach = l.L1 + l.L2 - 0.002f;
            Stat.LegFrames++;
            if (d > reach) { Stat.Over++; float by = (d - reach) * model.lossyScale.x; if (by > Stat.OverMax) { Stat.OverMax = by; Stat.OverLeg = l.Label; } }   // (the foot is out of the leg's reach: the leg is straightened and its tip stays short of the planted foot)
            // eased into full stretch: near straight, the knee angle changes very fast for a small change in distance
            float soft = 0.93f * reach;
            if (d > soft) d = soft + (reach - soft) * (1f - Mathf.Exp(-(d - soft) / (reach - soft)));
            d = Mathf.Max(d, Mathf.Abs(l.L1 - l.L2) + 0.002f);
            // law of cosines: the angle at the first joint between the line to the foot and the first piece (pieces L1 and L2, distance d;
            // d was kept between |L1 - L2| and L1 + L2 above, so the triangle always exists)
            float cos = Mathf.Clamp((l.L1 * l.L1 + d * d - l.L2 * l.L2) / (2f * l.L1 * d), -1f, 1f);
            // A knee bends upwards. A raised, waving front leg points up itself, so 'upwards' no longer says which way the knee goes and it
            // went in through the head: while waving, the knee is bent out to the leg's own side instead.
            Vector3 pole = Vector3.up;
            float raised = Mathf.Max(Mathf.Max(danceUp, feeler), Mathf.Max(Waving(l) ? Wave : 0f, l.Front ? Mathf.Max(TellW * (1f - RearUp), Mathf.Max(AirW, StrikeW * (1f - StrikeK))) : 0f));   // (RearUp: the knee stays in the leg's own upright plane, no twist)
            if (raised > 0f) pole = Vector3.Slerp(Vector3.up, new Vector3(Mathf.Sign(l.Toe.x), 0.05f, l.N == 3 ? -0.35f : 0.35f).normalized, Mathf.Clamp01(raised * 1.6f));
            if (shaded > 0f) pole = Vector3.Slerp(pole, new Vector3(shadeSide, 0.6f, -0.2f).normalized, shaded);
            if (yanked > 0f) pole = Vector3.Slerp(pole, new Vector3(shadeSide, 0.3f, 0.35f).normalized, yanked);
            if (LatchW > 0f) pole = Vector3.Slerp(pole, new Vector3(Mathf.Sign(l.Toe.x), 1f, 0f).normalized, 0.5f * LatchW);   // riding: knees arched up and out round the head
            Vector3 axis = Vector3.Cross(dir, pole); if (axis.sqrMagnitude < 0.0001f) axis = Vector3.Cross(dir, Vector3.forward);
            axis.Normalize();
            // Walking and standing, the knee stays on the same side however steeply the leg points: the plane of the leg's own side
            // takes over as the line to the foot nears straight up or down, where "bent upwards" flips from one side to the other.
            if (raised <= 0.001f && LatchW <= 0.001f)
            {
                Vector3 own = Vector3.Cross(out1, Vector3.up);
                float sure = Mathf.Clamp01(Vector3.Dot(Vector3.Cross(dir, Vector3.up), own) / 0.6f);
                axis = Vector3.Slerp(own, axis, sure);
                axis = Vector3.ProjectOnPlane(axis, dir).normalized;
            }
            Vector3 d1 = Quaternion.AngleAxis(Mathf.Acos(cos) * Mathf.Rad2Deg, axis) * dir;
            Vector3 knee = s + d1 * l.L1;
            Vector3 d2 = (s + dir * d - knee).normalized;
            Quaternion world = model.rotation;
            l.Coxa.rotation = world * hip;
            l.Femur.rotation = world * (Quaternion.LookRotation(d1, axis) * l.Basis1);
            l.Shin.rotation = world * (Quaternion.LookRotation(d2, axis) * l.Basis2);
            if (three) { Vector3 d3 = tip - (s + dir * d); if (d3.sqrMagnitude > 0.000001f) l.Tarsus.rotation = world * (Quaternion.LookRotation(d3.normalized, axis) * l.Basis3); }
            l.DbgYaw = yaw; l.DbgSide = new Vector2(b.x, b.z).magnitude; l.DbgUp = dir.y; l.DbgD = d / reach; l.DbgFoot = fdUp;
            Ease(l);
        }

        // Each joint turns towards the pose just worked out no faster than JointSpeed. The four targets are read first (each against
        // its parent's target), so a parent held back does not make its child chase the difference.
        private void Ease(Leg l)
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            Quaternion hip = l.Coxa.localRotation, femur = l.Femur.localRotation, shin = l.Shin.localRotation;
            Quaternion foot = l.Tarsus != null ? l.Tarsus.localRotation : Quaternion.identity;
            float max = l.Eased && JointSpeed > 0f && !Quick ? JointSpeed * dt : 360f;
            l.Coxa.localRotation = Turned(l, 0, hip, max, dt);
            l.Femur.localRotation = Turned(l, 1, femur, max, dt);
            l.Shin.localRotation = Turned(l, 2, shin, max, dt);
            if (l.Tarsus != null) l.Tarsus.localRotation = Turned(l, 3, foot, max, dt);
            l.Eased = true;
        }

        private Quaternion Turned(Leg l, int i, Quaternion to, float max, float dt)
        {
            if (!l.Eased) { l.Was[i] = to; l.Asked[i] = to; return to; }
            float jump = Quaternion.Angle(l.Asked[i], to); l.Asked[i] = to;
            if (StepLog && jump > 30f) Plugin.Log.LogInfo("[TAIFLIP] leg " + l.Label + " joint " + i + " asked to turn " + jump.ToString("0") + " deg in one frame: hip yaw " + l.DbgYaw.ToString("0") + " foot sideways from hip " + l.DbgSide.ToString("0.00") + " line up/down " + l.DbgUp.ToString("0.00") + " reach used " + l.DbgD.ToString("0.00") + " foot piece up " + l.DbgFoot.ToString("0.00") + " stepping T " + l.T.ToString("0.00") + " frame " + dt.ToString("0.000"));
            // eased towards the pose as well as capped, so a joint starts and stops softly
            Quaternion aim = JointEase > 0f && max < 360f ? Quaternion.Slerp(l.Was[i], to, 1f - Mathf.Exp(-JointEase * dt)) : to;
            Quaternion now = Quaternion.RotateTowards(l.Was[i], aim, max);
            Stat.JointRate = Mathf.Max(Stat.JointRate, Quaternion.Angle(l.Was[i], now) / dt);
            Stat.JointLag = Mathf.Max(Stat.JointLag, Quaternion.Angle(now, to));
            l.Was[i] = now; return now;
        }

        // In its burrow: foot i (left legs I-IV, then right) drawn in round the body, at the body's own ground level (model space).
        internal Vector3 Tucked(int i)
        {
            foreach (Leg l in legs) if (l.Index == i) return new Vector3(l.Toe.x * 0.55f, l.Toe.y + 0.15f, l.Toe.z * 0.6f);
            return Vector3.zero;
        }

        // Where a foot is held when the legs are drawn in (TarantulaAI, dying): its usual spot pulled in sideways and lengthways (1 = not at all) and raised.
        internal Vector3 Curled(int i, float side, float along, float up)
        {
            foreach (Leg l in legs) if (l.Index == i) return new Vector3(l.Toe.x * side, l.Toe.y + up, l.Toe.z * along);
            return Vector3.zero;
        }

        // Dead (or switched off): the legs as modelled.
        internal void Rest()
        {
            foreach (Leg l in legs) { l.Coxa.localRotation = Quaternion.identity; l.Femur.localRotation = Quaternion.identity; l.Shin.localRotation = Quaternion.identity; if (l.Tarsus != null) l.Tarsus.localRotation = Quaternion.identity; l.Has = false; l.Eased = false; }
            started = false;
        }
    }
}
