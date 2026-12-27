// What the jumping spider does while it is not walking anywhere: it breathes, its pedipalps drift and now and then drum quickly, its fangs
// work a little; now and then it touches the tips of its pedipalps together; and when a player stands in front of it, it tips back to look up at them and waves one front leg. Every game works this
// out for itself from where the spider and the players are (nothing is sent). The legs are in JumpingSpiderLegs.cs.
// The pose numbers in this file (angles, lengths, timings) are hand-set to look right in game; they are not taken from the game.
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal sealed class SpiderLife
    {
        // tuning, live with the kit: 'set SpiderLife.LookUp 24'
        internal static float LookUp = 20f;          // degrees the body tips back while greeting
        internal static float RearUp = 32f;          // degrees the body tips back while it rears up before a leap
        internal static float Lean = 8f;             // degrees the body leans away from the waving leg (before Liveliness)
        internal static float Liveliness = 0.45f;    // how much of the greeting's leaning, swaying, bouncing and fidgeting there is (1 = all of it)
        internal static float StudyTilt = 24f;        // studying the crew: how far it tips its head to one side (degrees)
        internal static float StudyUp = 9f;           // ...and up, to look at them
        internal static float StudyHold = 1.6f;       // seconds it holds a tilt before it tips the other way (give or take)
        private const float WaveFor = 3.2f;                   // one wave per meeting

        private readonly Transform model, body, abdomen, palpL, palpR, fangL, fangR;
        private readonly Vector3 bodyRest;
        internal Transform Body { get { return body; } }        // placed afresh by every Tick
        private readonly SpiderLegs legs;
        private readonly float offset;               // so two spiders do not move in step
        private float greetAt, pitch, wave, still, nextDrum, drumEnd;
        private bool greeting;
        // set by the spider every frame (JumpingSpiderAttack.cs)
        internal bool Greet;                                   // the host says so (it keeps the greeting cooldown)
        internal float DigUntil; private bool pawing, restLeft;  // pawing at the ground with its front legs in turn (JumpingSpiderDig.cs)
        internal bool NoWave;                                  // greeting someone for the first time: it looks up but does not wave (the host says so)
        internal const float DipTime = 0.35f;                  // how long the body dips as a leap lands
        internal bool Calm = true, Telling, Air, Aiming, Reach; internal float AirT, LandedFor = -1f;   // Reach: rearing to reach a fingertip (JumpingSpiderTouch.cs): no tremble
        internal Vector2 AirDir = new Vector2(0f, 1f);         // the way a leap goes in the body's terms (x right, y ahead): sideways and backwards leaps (JumpingSpiderSideways.cs)
        internal static float AirRoll = 18f;                   // degrees a sideways leap leans the body (the side it left up, then down)
        private float airRoll;
        private float tellW, airW, aimW, holdW, stretchW;
        internal static float ReachUp = 50f, ReachRise = 0.45f;   // a pointing hand is high: degrees it tips back and how much taller it stands (model units)
        // the threat display (JumpingSpiderThreat.cs): reared up further than before a leap and held, body raised on its legs, front legs
        // high and wide, pedipalps up and apart, fangs spread, swaying from side to side (from the user's photo of a real one)
        internal bool Threat;
        internal static float ThreatUp = 42f, ThreatRise = 0.09f, ThreatFang = 22f, ThreatPalpUp = 42f, ThreatPalpApart = 26f, ThreatSway = 7f, ThreatBeat = 4.2f;
        private float threatW;
        internal static float PalpApart = 38f;       // degrees each pedipalp swings out of the way of a snake in the mouth
        internal bool Latched;                                 // riding on a player: legs round their head, pedipalps lifted
        internal PlayerControllerB On;                         // who it rides (while Latched)
        internal static float PalpUp = 30f, PalpTuck = 0.45f;    // drawn in to this size while sad
        internal static float LatchTailDown = 90f;             // riding: the abdomen tipped down this far (degrees), resting against the player's back
        private float latchW, perchW, tailW;
        internal bool OnBack;                                  // riding a crawling player's back: the abdomen stays as it normally is
        internal bool Perched; internal float TrunkRadius;     // on a trunk: pressed to it, legs wrapped round it
        internal static float PerchDown = 0.42f;               // how much closer to the bark the body goes (model units)
        internal static float WallDown = 0.3f;                 // on a flat wall: the body lower to it, not pressed in as round a trunk
        internal bool Holding;                                 // a snake in its mouth: fangs shut on it, pedipalps still
        internal bool Study;                                   // watching a crewmate carry scrap, learning: head tilted (JumpingSpiderFetch.cs)
        internal Transform Tend;                               // first aid: the part of the patient he is on (head to it, front legs working)
        internal bool Curl;                                    // just hit, or stunned: legs drawn in
        internal static float CurlRear = 9f;                   // degrees the body jerks back when hit
        private float tendW, curlW; private bool tended;
        internal bool Loaf;                                    // loafing in the hammock: legs folded in against it, body still (JumpingSpiderHammock.cs)
        internal bool Asleep, Stretch, Low;                         // napping (slow breathing) and the stretch on waking (JumpingSpiderNaps.cs)
        internal static float BreathSeconds = 4f, BreathRise = 0.025f, BreathSwell = 3f, StretchBow = 10f, LowBow = 3f;
        private float sleepW, wakeW;
        internal bool Tuck;                                         // napping: legs tucked in (SpiderLegs.TuckW)
        private float tuckW;
        internal static float LoafLow = 0.16f;                 // how much lower it sits (model units)
        private float loafW;
        // the palp touch (Militus, 16 Dec 2026: "bob will occasionally touch the tips of his palps together"): while it sits idle, now and
        // then the two pedipalps swing in until their tips meet, part a little twice and meet again. It is timed from the server's clock and
        // the network id, so every game sees the same touch at the same moment. One in each TouchEvery seconds, 0.5 to 1.5 of that apart.
        internal static float TouchEvery = 30f, TouchFor = 1.8f;
        internal static float TouchX = 0.185f, TouchY = -0.357f, TouchZ = 0.36f;     // where each tip goes, from its joint (model units): inward, up, ahead
        private readonly ulong id;
        private float touchW; private long touched = -1;
        internal bool Sad;                                     // missing its favourite crewmate: low, nose down, tail down, pedipalps and front legs tucked (JumpingSpiderFavourite.cs)
        internal static float SadDroop = 14f, SadLow = 0.12f, SadTail = 18f;   // degrees nose down, how much lower (model units), degrees tail down
        private float sadW;
        // idle glances (Militus, 17 Dec 2026, from a real jumping spider video: it looks about at random, the body twisting to face what it looks at, little
        // pedipalp twitches). While it sits idle, every GlanceEvery seconds it picks something to look at: a crewmate close by, a direction off to one side,
        // or straight ahead (or it keeps its last look); the body twists over its planted feet (the hips swing) and the tail counter-turns. The pick comes from the server's clock, the
        // network id and the crew list, so every game sees the same glance (nothing is sent). Twitches work the same way.
        internal static float GlanceEvery = 2.2f, GlanceMax = 36f, GlanceTurn = 190f, GlanceRange = 14f, GlanceRoll = 0.12f, TwitchEvery = 0.8f, TwitchFor = 0.22f, TwitchChance = 0.4f;
        private float glW, glYaw, glPitch, glTargetYaw, glTargetPitch, glRoll; private long glSlot = -1; private Transform glTarget; private float glAimHeight; private string glName;
        private readonly System.Collections.Generic.Dictionary<ulong, Vector3> seenAt = new System.Collections.Generic.Dictionary<ulong, Vector3>();
        private readonly System.Collections.Generic.Dictionary<ulong, float> pace = new System.Collections.Generic.Dictionary<ulong, float>();
        internal static float MovingSpeed = 1.2f;       // m/s: an enemy this quick counts as a moving thing worth a look
        private float twL, twR;
        private float studyW, studyRoll, studyTo, studyNext;
        private Vector3 lastPos; private bool started;
        internal Transform Carrier;                            // what it stands on, if that moves (the ship)
        internal float Duck;                                   // held this much lower (model units): tucked under something
        // given something to eat (JumpingSpiderGift.cs): front legs and pedipalps hold it, fangs chew; then a soft happy bob and sway
        internal bool Eating, Joy;
        internal static float JoyUp = 0.085f, JoySide = 0.045f, JoyRoll = 4f, JoyBeat = 1.5f;
        private float eatW, joyW;
        internal byte Dance; internal float DanceFor;          // which dance (SpiderDancing), and how long it has been going
        internal float Room = 1f;                              // how much space it has to dance in (less than 1: smaller moves)
        private float danceW, danceT; private byte danceKind;

        internal SpiderLife(Transform model, SpiderLegs legs, ulong id)
        {
            this.model = model; this.legs = legs; this.id = id; offset = (id % 97) * 0.731f;   // from the network id: the same on every game, different per spider
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "body") body = t; else if (t.name == "abdomen") abdomen = t;
                else if (t.name == "palp_L") palpL = t; else if (t.name == "palp_R") palpR = t;
                else if (t.name == "chelicera_L") fangL = t; else if (t.name == "chelicera_R") fangR = t;
            }
            if (body != null) bodyRest = body.localPosition;
            if (legs != null) legs.WaveLeft = id % 2 == 0;      // which front leg it waves with: the same on every game
            nextDrum = Time.time + 1f + (offset % 2f);
        }

        internal static float RunLow = 0.08f, RunNose = 7f;    // running (model units lower, degrees nose down)
        // Every frame, before the legs: it moves the body the legs hang from.
        internal void Tick()
        {
            if (model == null || body == null) return;
            float dt = Time.deltaTime; if (dt <= 0f) return;
            float t = Time.time + offset;
            Vector3 here = Carrier != null ? Carrier.InverseTransformPoint(model.position) : model.position;
            float speed = started ? (here - lastPos).magnitude / dt : 0f;
            lastPos = here; started = true;
            still = speed < 0.35f ? still + dt : 0f;

            // greeting: someone has stood in front for a moment; it ends a moment after they have gone
            bool now = Greet && still > 0.3f;
            if (!greeting && now) { greeting = true; greetAt = Time.time; }
            else if (greeting && !Greet) greeting = false;
            bool waving = greeting && !NoWave && Time.time - greetAt < WaveFor;
            // rearing up before a leap; in the air nose up on the way up and down on the way down
            threatW = Mathf.MoveTowards(threatW, Threat && !Air ? 1f : 0f, (Threat ? 5f : 3f) * dt);
            float thE = Ease(threatW), thBeat = Mathf.Sin(Time.time * ThreatBeat);
            float aim = Telling ? (Reach ? ReachUp : RearUp) : Threat && !Air ? ThreatUp : Air ? Mathf.Lerp(24f, -22f, AirT) * AirDir.y : greeting ? LookUp : 0f;      // (scaled by how much of the leap is ahead: sideways, less; backwards, the other way)
            pitch = Mathf.MoveTowards(pitch, aim, (Telling || Air || tellW > 0f || airW > 0f || threatW > 0f ? 220f : 75f) * dt);
            tellW = Mathf.MoveTowards(tellW, Telling ? 1f : 0f, (Air ? 12f : 5f) * dt);
            stretchW = Mathf.MoveTowards(stretchW, Reach && Telling ? 1f : 0f, 2.5f * dt);
            airW = Mathf.MoveTowards(airW, Air ? 1f : 0f, (Air ? 14f : 9f) * dt);
            airRoll = Mathf.MoveTowards(airRoll, Air ? Mathf.Lerp(AirRoll, -AirRoll * 0.8f, AirT) * -AirDir.x : 0f, 220f * dt);   // a sideways leap: the side it left up, then down
            float dip = LandedFor >= 0f ? Mathf.Sin(Mathf.Clamp01(LandedFor / DipTime) * Mathf.PI) * 0.16f : 0f;
            aimW = Mathf.MoveTowards(aimW, Aiming ? 1f : 0f, (Air ? 12f : 4f) * dt);      // crouching before a hop
            float tremble = Telling && !Reach ? 0.012f * Mathf.Sin(Time.time * 55f) : 0.006f * Mathf.Sin(Time.time * 47f) * thE;
            wave = Mathf.MoveTowards(wave, waving ? 1f : 0f, 3.2f * dt);

            // breathing, and the quick drumming of the pedipalps now and then
            if (Time.time >= nextDrum) { drumEnd = Time.time + Random.Range(0.35f, 0.9f); nextDrum = drumEnd + Random.Range(1.2f, 4f); }
            bool walking = still <= 0f;
            float drum = !walking && !Holding && Time.time < drumEnd ? 1f : 0f;
            float breath = Mathf.Sin(t * 2.1f);
            float bob = walking ? 0.012f * Mathf.Sin(t * 14f) : 0.012f * breath;
            // greeting: the body leans away from the raised leg and sways and bounces in time with the wave
            float g = LookUp > 0f && !Telling && !Air && tellW <= 0f && airW <= 0f && threatW <= 0f ? Mathf.Clamp01(pitch / LookUp) : 0f;
            if (thE > 0f) drum = 0f;
            float side = legs != null && legs.WaveLeft ? -1f : 1f;                 // the side of the waving leg (-1 = left)
            float live = Mathf.Clamp(Liveliness, 0f, 2f);
            float sway = Mathf.Sin(t * 3f), beat = Mathf.Sin(t * 8f);
            float roll = (side * (Lean * wave) + 2.5f * sway * g) * live + airRoll + ThreatSway * thBeat * thE;          // the waving side is lifted
            float yaw = (side * 3f * wave + 4.5f * sway * g) * live + 4f * thBeat * thE;
            Vector3 shift = new Vector3(0.05f * sway * g - side * 0.05f * wave, 0.035f * Mathf.Abs(beat) * wave, 0.03f * Mathf.Sin(t * 2.6f) * g) * live;
            perchW = Mathf.MoveTowards(perchW, Perched ? 1f : 0f, 5f * dt);
            if (legs != null) { legs.PerchW = perchW; legs.TrunkRadius = TrunkRadius; }
            // dancing: eased in and out; timed from the start of the dance, so every game is on the same step
            if (Dance != SpiderDancing.None) { danceKind = Dance; danceT = DanceFor; } else danceT += dt;
            danceW = Mathf.MoveTowards(danceW, Dance != SpiderDancing.None ? 1f : 0f, 3.5f * dt);
            Vector3 dShift = Vector3.zero, dBody = Vector3.zero, dTail = Vector3.zero;       // dBody, dTail: pitch (up), yaw, roll
            if (danceW > 0f)
            {
                float two = Mathf.PI * 2f, s = Mathf.Sin(two * danceT), hop = Mathf.Abs(s);
                if (danceKind == SpiderDancing.Partner)
                {
                    // side to side on the beat, front legs up turn about
                    dShift = new Vector3(0.17f * s, 0.13f * hop - 0.05f, 0f);
                    dBody = new Vector3(9f + 4f * hop, 13f * Mathf.Sin(Mathf.PI * danceT), -11f * s);
                    dTail = new Vector3(12f + 14f * hop, -20f * s, 6f * s);
                }
                else if (danceKind == SpiderDancing.Court)
                {
                    // courtship: a sideways zigzag (a triangle wave, quick turns at each end), body yawed into each run, tail high and wagging
                    float tri = 1f - 2f * Mathf.PingPong(danceT * 2.2f, 1f);               // 1..-1..1, 1.1 times a second
                    float wag = Mathf.Sin(two * 3.5f * danceT);
                    dShift = new Vector3(0.22f * tri, 0.03f * hop, 0f);
                    dBody = new Vector3(6f, 16f * tri, -8f * tri);
                    dTail = new Vector3(42f + 6f * hop, 12f * wag, 5f * wag);
                }
                else
                {
                    // to music: tail up and wagging with the third legs waving, then a bouncing shuffle with the front legs
                    float u = Shuffle(danceT), wag = Mathf.Sin(two * 3f * danceT);
                    dShift = new Vector3(Mathf.Lerp(0.05f * s, 0.24f * Mathf.Sin(two * 1.25f * danceT), u), Mathf.Lerp(0.03f, 0.14f, u) * Mathf.Abs(Mathf.Sin(two * 2f * danceT)) - 0.04f, 0f);
                    dBody = new Vector3(Mathf.Lerp(-6f, 10f, u), Mathf.Lerp(8f * s, 22f * Mathf.Sin(two * 0.625f * danceT), u), Mathf.Lerp(3f * wag, -9f * Mathf.Sin(two * 1.25f * danceT), u));
                    dTail = new Vector3(Mathf.Lerp(48f, 26f, u), Mathf.Lerp(26f, 14f, u) * wag, Mathf.Lerp(10f, 4f, u) * wag);
                }
                float k = Ease(danceW) * Mathf.Clamp01(Room);
                dShift *= k; dBody *= k; dTail *= k;
                if (Time.time >= drumEnd) drum = 1f;
            }
            // studying the crew: a curious head tilt, held a moment, then snapped over to the other side now and then
            studyW = Mathf.MoveTowards(studyW, Study && !Air && !Telling ? 1f : 0f, 3f * dt);
            if (studyW > 0f)
            {
                if (Time.time >= studyNext)
                {
                    studyTo = studyTo > 0f ? -StudyTilt : studyTo < 0f ? (Random.value < 0.35f ? StudyTilt * 0.4f : StudyTilt) : (offset % 2f < 1f ? StudyTilt : -StudyTilt);
                    studyNext = Time.time + StudyHold * Random.Range(0.6f, 1.5f);
                }
                studyRoll = Mathf.MoveTowards(studyRoll, studyTo, 160f * dt);      // jumping spiders tip their heads in quick little jerks
                drum = 0f;                                                          // pedipalps still while it concentrates
            }
            else { studyTo = 0f; studyRoll = 0f; studyNext = 0f; }
            float sW = Ease(studyW);
            sadW = Mathf.MoveTowards(sadW, Sad && !Air ? 1f : 0f, 1.2f * dt);         // it sinks slowly
            float sadE = Ease(sadW);
            if (sadW > 0f) drum *= 1f - sadW;
            sleepW = Mathf.MoveTowards(sleepW, Asleep && !Air ? 1f : 0f, 0.7f * dt);
            float sleepBreath = sleepW * Mathf.Sin(Time.time * Mathf.PI * 2f / BreathSeconds);
            if (sleepW > 0f) drum *= 1f - sleepW;                       // pedipalps still
            wakeW = Mathf.MoveTowards(wakeW, Stretch && !Air ? 1f : 0f, 2.5f * dt);
            float wakeE = Ease(wakeW);
            eatW = Mathf.MoveTowards(eatW, Eating ? 1f : 0f, 3f * dt);
            joyW = Mathf.MoveTowards(joyW, Joy ? 1f : 0f, 2f * dt);
            float eatE = Ease(eatW), joyE = Ease(joyW);
            float joyPhase = Time.time * Mathf.PI * 2f * JoyBeat;                    // up and down on the beat, side to side at half of it
            if (eatW > 0f || joyW > 0f) drum *= 1f - Mathf.Max(eatW, joyW);
            Vector3 joyShift = new Vector3(JoySide * Mathf.Sin(joyPhase * 0.5f), JoyUp * Mathf.Sin(joyPhase), 0f) * joyE;
            float runW = legs != null ? legs.RunW : 0f;              // running: low and nose down
            body.localPosition = bodyRest + joyShift + Vector3.down * (RunLow * runW + SpiderLegs.Crouch - bob + dip + 0.07f * tellW - ReachRise * stretchW - ThreatRise * thE + 0.15f * aimW + (TrunkRadius > 5f ? WallDown : PerchDown) * perchW + Duck + SadLow * sadE) + shift + dShift + Vector3.right * (tremble + 0.05f * thBeat * thE);
            bool unoccupied = !walking && Calm && !(Telling || Aiming || Air || Holding || Latched || Threat || Perched || Sad || Eating || Study || waving) && Dance == SpiderDancing.None;
            bool glIdle = unoccupied && still > 0.5f && !greeting && !Loaf;
            tendW = Mathf.MoveTowards(tendW, Tend != null && !Air ? 1f : 0f, 3f * dt);
            curlW = Mathf.MoveTowards(curlW, Curl && !Air && !Latched && !Perched ? 1f : 0f, (Curl ? 12f : 4f) * dt);   // in at once, out again slower
            float tendE = Ease(tendW), curlE = Ease(curlW);
            Glance(glIdle || Tend != null, dt);
            Twitch(glIdle);
            body.localRotation = Quaternion.Euler(RunNose * runW - pitch - glPitch + 2.2f * beat * wave * live - dBody.x - StudyUp * sW + SadDroop * sadE + 5f * eatE - CurlRear * curlE, yaw + dBody.y + glYaw, roll + dBody.z + glRoll + studyRoll * sW + JoyRoll * Mathf.Sin(joyPhase * 0.5f) * joyE);
            loafW = Mathf.MoveTowards(loafW, Loaf && !Air ? 1f : 0f, (Low ? 14f : 1.5f) * dt);      // (under a bunk or on a low hop: folded at once)
            float loafE = Ease(loafW);
            tuckW = Mathf.MoveTowards(tuckW, Tuck && !Air ? 1f : 0f, 1.5f * dt);      // (in step with the sinking down)
            if (loafE > 0f)
            {
                body.localPosition = Vector3.Lerp(body.localPosition, bodyRest + Vector3.down * (SpiderLegs.Crouch + Duck + LoafLow), loafE);
                body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.identity, loafE);
            }
            body.localPosition += Vector3.up * BreathRise * sleepBreath;
            if (wakeE > 0f) body.localRotation *= Quaternion.Euler((Low ? LowBow : StretchBow) * wakeE, 0f, 0f);     // a bow: front down, legs out ahead
            if (legs != null) legs.StretchW = wakeE;
            if (abdomen != null) abdomen.localRotation = Quaternion.Euler(BreathSwell * sleepBreath + pitch * 0.65f + 3f * Mathf.Sin(t * 2.1f + 0.9f) + dBody.x * 0.65f + dTail.x - LatchTailDown * tailW * (1f - thE) - SadTail * sadE, 2f * Mathf.Sin(t * 0.7f) - 7f * Mathf.Sin(t * 3f - 0.8f) * g * live + dTail.y - glYaw * 0.55f, -roll * 0.5f + dTail.z);
            if (legs != null) { legs.DanceW = Ease(danceW); legs.DanceKind = danceKind; legs.DanceT = danceT; legs.Room = Mathf.Clamp01(Room); }
            holdW = Mathf.MoveTowards(holdW, Holding ? 1f : 0f, 5f * dt);
            latchW = Mathf.MoveTowards(latchW, Latched ? 1f : 0f, 6f * dt);
            tailW = Mathf.MoveTowards(tailW, Latched && !OnBack ? 1f : 0f, 6f * dt);
            // eating: the pedipalps close in on the food and work at it turn about
            float palpWork = 9f * Mathf.Sin(Time.time * 9f);
            Palp(palpL, t, 0f, drum, walking, -PalpApart * holdW - ThreatPalpApart * thE + 9f * eatE, PalpUp * latchW + ThreatPalpUp * thE + (16f + palpWork) * eatE);
            Palp(palpR, t, Mathf.PI, drum, walking, PalpApart * holdW + ThreatPalpApart * thE - 9f * eatE, PalpUp * latchW + ThreatPalpUp * thE + (16f - palpWork) * eatE);
            if (twL > 0f && palpL != null) palpL.localRotation *= Quaternion.Euler(-14f * twL, 6f * twL, 0f);
            if (twR > 0f && palpR != null) palpR.localRotation *= Quaternion.Euler(-14f * twR, -6f * twR, 0f);
            PalpTouch(unoccupied && still > 1f, dt);
            // full size while riding, so they look right to everyone else; the rider's own game shrinks them to nothing, so they do not hang over the view
            bool onMe = Latched && On != null && On == GameNetworkManager.Instance?.localPlayerController && !On.isPlayerDead;
            Vector3 tuck = onMe ? Vector3.zero : Vector3.one * Mathf.Lerp(1f, PalpTuck, sadE);
            if (palpL != null) palpL.localScale = tuck;
            if (palpR != null) palpR.localScale = tuck;
            float gape = Holding ? -4f + 3f * Mathf.Max(0f, Mathf.Sin(t * 7f)) : drum * 5f + 2f * Mathf.Max(0f, Mathf.Sin(t * 0.9f));
            gape = Mathf.Lerp(gape, ThreatFang + 4f * Mathf.Sin(Time.time * 9f), thE);       // the threat display: fangs spread and shown
            gape = Mathf.Lerp(gape, -3f + 8f * Mathf.Abs(Mathf.Sin(Time.time * 6f)), eatE);     // chewing
            if (fangL != null) fangL.localRotation = Quaternion.Euler(-12f * thE, 0f, -gape);
            if (fangR != null) fangR.localRotation = Quaternion.Euler(-12f * thE, 0f, gape);

            if (legs != null)
            {
                legs.Wave = Ease(wave); legs.WaveClock = t; legs.Greeting = g;
                legs.TellW = tellW; legs.ThreatW = thE; legs.ThreatBeat = thBeat;
                legs.AirW = airW; legs.AirDir = AirDir; legs.LatchW = latchW;
                legs.SadW = sadE; legs.EatW = eatE; legs.LoafW = Mathf.Max(loafE, curlE); legs.TuckW = Ease(tuckW);
                legs.TendW = tendE; if (Tend != null) legs.TendAt = Tend.position;
            }
            if (legs != null && Time.time < DigUntil)
            {
                if (!pawing) { pawing = true; restLeft = legs.WaveLeft; }
                float paw = Mathf.Sin(Time.time * 14f); legs.WaveLeft = paw > 0f; legs.Wave = 0.5f * Mathf.Abs(paw);
            }
            else if (pawing) { pawing = false; legs.WaveLeft = restLeft; }
        }

        // a 0..1 weight, eased in and out
        private static float Ease(float w) { return w * w * (3f - 2f * w); }

        private static ulong Mix(ulong a, ulong b)
        {
            ulong x = a * 0x9E3779B97F4A7C15UL + b * 0xC2B2AE3D27D4EB4FUL; x ^= x >> 29; x *= 0xBF58476D1CE4E5B9UL; x ^= x >> 32; return x;
        }

        private static double Clock(ulong id)
        {
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            return (nm != null ? nm.ServerTime.Time : Time.time) + id % 97 * 1.9;
        }

        // Looks about while it sits idle: see the fields' note.
        private void Glance(bool idle, float dt)
        {
            glW = Mathf.MoveTowards(glW, idle ? 1f : 0f, 2.5f * dt);
            if (glW <= 0f) { glYaw = glPitch = glRoll = glTargetYaw = glTargetPitch = 0f; glSlot = -1; glTarget = null; return; }
            long slot = (long)(Clock(id) / GlanceEvery);
            if (slot != glSlot)
            {
                glSlot = slot; ulong h = Mix((ulong)slot, id);
                float pick = (h & 0xFF) / 255f;
                if (pick < 0.25f) { glTarget = null; glTargetYaw = glTargetPitch = 0f; }      // looks straight ahead a moment
                else if (pick >= 0.40f)
                {
                    glTarget = null;
                    var near = new System.Collections.Generic.List<Transform>(); var names = new System.Collections.Generic.List<string>(); var heights = new System.Collections.Generic.List<float>();
                    StartOfRound sor = StartOfRound.Instance;
                    float r2 = GlanceRange * GlanceRange;
                    if (sor != null)
                        foreach (PlayerControllerB p in sor.allPlayerScripts)
                        {
                            if (p == null || !p.isPlayerControlled || p.isPlayerDead || (p.transform.position - model.position).sqrMagnitude >= r2) continue;
                            near.Add(p.transform); names.Add(p.playerUsername); heights.Add(1.4f);
                            if (p.isSprinting) { near.Add(p.transform); names.Add(p.playerUsername + " (running)"); heights.Add(1.4f); }      // running is noisy: twice as likely
                        }
                    RoundManager rm = RoundManager.Instance;
                    if (rm != null)
                        foreach (EnemyAI e in rm.SpawnedEnemies)       // moving things: anything else that runs about close by
                        {
                            if (e == null || e.isEnemyDead || model.IsChildOf(e.transform) || (e.transform.position - model.position).sqrMagnitude >= r2 || !Moving(e)) continue;
                            near.Add(e.transform); names.Add(e.GetType().Name); heights.Add(0.6f);
                        }
                    int n = near.Count; int k = (int)((h >> 8) % (ulong)(n + 2));
                    if (k < n) { glTarget = near[k]; glName = names[k]; glAimHeight = heights[k]; }
                    else
                    {   // somewhere off to one side or the other, a little above or below
                        glTargetYaw = (((h >> 24) & 0xFF) / 255f * 2f - 1f) * GlanceMax; glTargetPitch = (((h >> 40) & 0xFF) / 255f * 2f - 1f) * 9f;
                    }
                    Plugin.Dbg("[IdleLook] Jumping Spider " + id + " glances at " + (glTarget != null ? glName : "a spot yaw " + glTargetYaw.ToString("0") + " pitch " + glTargetPitch.ToString("0")) + " (slot " + slot + ").");
                }
            }
            if (Tend != null) { glTarget = Tend; glAimHeight = 0f; tended = true; }
            else if (tended) { tended = false; glTarget = null; glSlot = -1; }
            if (glTarget != null)
            {
                Vector3 to = model.InverseTransformDirection((glTarget.position + Vector3.up * glAimHeight) - (model.position + model.up * 0.4f));
                glTargetYaw = Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -GlanceMax, GlanceMax);
                glTargetPitch = Mathf.Clamp(Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, Tend != null ? -25f : -6f, Tend != null ? 30f : 18f);
            }
            TrackEnemies(dt);
            float k2 = Ease(glW);
            glYaw = Mathf.MoveTowards(glYaw, glTargetYaw * k2, GlanceTurn * dt);
            glPitch = Mathf.MoveTowards(glPitch, glTargetPitch * k2, GlanceTurn * 0.5f * dt);
            glRoll = Mathf.MoveTowards(glRoll, -glYaw * GlanceRoll, 40f * dt);
        }

        // How fast each close-by enemy has been going lately (smoothed), from where it was a moment ago.
        private void TrackEnemies(float dt)
        {
            RoundManager rm = RoundManager.Instance; if (rm == null) return;
            foreach (EnemyAI e in rm.SpawnedEnemies)
            {
                if (e == null) continue;
                ulong eid = e.NetworkObjectId; Vector3 was; float v;
                if (!seenAt.TryGetValue(eid, out was)) { seenAt[eid] = e.transform.position; continue; }
                float speed = (e.transform.position - was).magnitude / dt; seenAt[eid] = e.transform.position;
                pace.TryGetValue(eid, out v); pace[eid] = Mathf.Lerp(v, Mathf.Min(speed, 12f), Mathf.Clamp01(3f * dt));
            }
        }

        private bool Moving(EnemyAI e) { float v; return pace.TryGetValue(e.NetworkObjectId, out v) && v > MovingSpeed; }

        // Little pedipalp twitches while it sits idle: one palp (or both) flicks up and back, from the same clock as the glances.
        private void Twitch(bool idle)
        {
            float l = 0f, r = 0f;
            if (idle)
            {
                double now = Clock(id) + 7.3; long slot = (long)(now / TwitchEvery); ulong h = Mix((ulong)slot, id ^ 0x5151UL);
                if ((h & 0xFF) / 255f < TwitchChance)
                {
                    float u = (float)((now - slot * (double)TwitchEvery) / TwitchFor);
                    if (u >= 0f && u < 1f)
                    {
                        float w = Mathf.Sin(u * Mathf.PI); int who = (int)((h >> 8) % 3UL);      // left, right or both
                        if (who != 1) l = w;
                        if (who != 0) r = w;
                    }
                }
            }
            twL = l; twR = r;
        }

        // 0 = the tail-up part of the music dance, 1 = the shuffle: changing over every couple of seconds
        internal static float Shuffle(float t) { return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(0.5f - 2.2f * Mathf.Sin(t * Mathf.PI * 2f / 5f))); }

        private static void Palp(Transform p, float t, float side, float drum, bool walking, float apart, float lift)
        {
            if (p == null) return;
            float swing = walking ? 5f * Mathf.Sin(t * 11f + side) : 3.5f * Mathf.Sin(t * 1.3f + side * 0.6f) + drum * 15f * Mathf.Sin(t * 24f + side);
            p.localRotation = Quaternion.Euler(-Mathf.Abs(drum) * 8f - swing - lift, apart, 0f);       // negative swings them forward and up
        }

        // Lays the palp touch over whatever the pedipalps were doing. Anything else they are needed for eases it out again.
        private void PalpTouch(bool idle, float dt)
        {
            touchW = Mathf.MoveTowards(touchW, idle ? 1f : 0f, 4f * dt);
            if (palpL == null || palpR == null || touchW <= 0f) return;
            Unity.Netcode.NetworkManager nm = Unity.Netcode.NetworkManager.Singleton;
            double now = (nm != null ? nm.ServerTime.Time : Time.time) + id % 97 * 3.7;       // (spiders do not touch in step)
            long slot = (long)(now / TouchEvery);
            float late = (((ulong)slot * 2654435761UL + id * 40503UL) >> 8) % 1000 / 1000f * TouchEvery * 0.5f;
            float u = ((float)(now - slot * (double)TouchEvery) - late) / TouchFor;           // 0..1 through this touch
            if (u <= 0f || u >= 1f) return;
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) / 0.25f);                 // in over the first quarter, out over the last
            if (u > 0.25f && u < 0.75f) w -= 0.22f * Mathf.Max(0f, Mathf.Sin((u - 0.25f) * Mathf.PI * 8f));   // two little partings
            w *= touchW;
            bool cross = slot % 2 != 0;                                        // (21 Dec) every other gesture the palps cross over instead of just meeting
            Touch(palpL, 1f, w, cross);
            Touch(palpR, -1f, w, cross);
            if (slot != touched && u >= 0.25f && touchW >= 1f)
            {
                touched = slot;
                Plugin.Dbg("Jumping Spider " + id + ": touches its palps together (slot " + slot + ", " + u.ToString("0.00") + " through, tips " + Vector3.Distance(TipOf(palpL, 1f), TipOf(palpR, -1f)).ToString("0.000") + " apart, clock " + System.DateTime.Now.ToString("HH:mm:ss.fff") + ").");
            }
        }

        // Where a palp's tip rests from its joint: the two jumper models differ (side +1 = the left palp, -1 = the right).
        private static Vector3 TipRest(float side)
        {
            return JumperModel.Classic ? new Vector3(side * 0.075f, -0.31f, 0.43f) : new Vector3(side * 0.065f, -0.37f, 0.52f);
        }

        internal static float CrossYaw = 44f, CrossLift = 16f;     // degrees: each palp swings in past the middle, the left one lifted over the right

        private static void Touch(Transform palp, float side, float w, bool cross)
        {
            if (cross)
            {
                float lift = side > 0f ? -CrossLift * w : 0f;               // only the left palp lifts, so it passes over the right
                palp.localRotation = Quaternion.Euler(lift, side * CrossYaw * w, 0f) * palp.localRotation;
                return;
            }
            Vector3 meet = new Vector3(side * TouchX, TouchY, TouchZ);      // a palp keeps its length, so it is the direction that counts
            palp.localRotation = Quaternion.Slerp(palp.localRotation, Quaternion.FromToRotation(TipRest(side), meet), w);
        }

        private Vector3 TipOf(Transform palp, float side) { return model.InverseTransformPoint(palp.TransformPoint(TipRest(side))); }

        internal void Rest()
        {
            greeting = false; Study = false; Sad = false;
            Asleep = Stretch = Low = Tuck = false; sleepW = wakeW = tuckW = 0f;
            Eating = Joy = false; eatW = joyW = 0f; sadW = 0f;
            Loaf = false; loafW = 0f;
            Tend = null; Curl = tended = false; tendW = curlW = 0f;
            studyW = studyRoll = studyTo = 0f;
            glW = glYaw = glPitch = glRoll = twL = twR = 0f; glSlot = -1; glTarget = null;
            pitch = wave = stretchW = touchW = tellW = threatW = airW = airRoll = aimW = latchW = tailW = perchW = danceW = 0f;
            started = false;
            if (body != null) { body.localPosition = bodyRest; body.localRotation = Quaternion.identity; }
            foreach (Transform x in new[] { abdomen, palpL, palpR, fangL, fangR }) if (x != null) x.localRotation = Quaternion.identity;
            if (palpL != null) palpL.localScale = Vector3.one;
            if (palpR != null) palpR.localScale = Vector3.one;
            if (legs != null)
            {
                legs.Wave = 0f; legs.Greeting = 0f; legs.TellW = 0f; legs.ThreatW = 0f; legs.AirW = 0f; legs.LatchW = 0f;
                legs.PerchW = 0f; legs.DanceW = 0f; legs.SadW = 0f; legs.EatW = 0f; legs.LoafW = 0f; legs.TuckW = 0f; legs.StretchW = 0f; legs.TendW = 0f;
            }
        }

    }
}
