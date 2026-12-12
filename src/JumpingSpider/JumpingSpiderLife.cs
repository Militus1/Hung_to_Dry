// What the jumping spider does while it is not walking anywhere: it breathes, its pedipalps drift and now and then drum quickly, its fangs
// work a little; and when a player stands in front of it, it tips back to look up at them and waves one front leg. Every game works this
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
        internal static float GreetRange = 6f;       // metres
        internal static float GreetAngle = 45f;      // how far off straight ahead the player may be
        internal static float RearUp = 32f;          // degrees the body tips back while it rears up before a leap
        internal static float Lean = 8f;             // degrees the body leans away from the waving leg (before Liveliness)
        internal static float Liveliness = 0.45f;
        internal static float StudyTilt = 24f;        // studying the crew: how far it tips its head to one side (degrees)
        internal static float StudyUp = 9f;           // ...and up, to look at them
        internal static float StudyHold = 1.6f;       // seconds it holds a tilt before it tips the other way (give or take)    // how much of the greeting's leaning, swaying, bouncing and fidgeting there is (1 = all of it)
        private const float WaveFor = 3.2f;                   // one wave per meeting

        private readonly Transform model, body, abdomen, palpL, palpR, fangL, fangR;
        private readonly Vector3 bodyRest;
        private readonly SpiderLegs legs;
        private readonly float offset;               // so two spiders do not move in step
        private float greetAt, pitch, wave, still, nextDrum, drumEnd;
        private bool greeting;
        // set by the spider every frame (JumpingSpiderAttack.cs)
        internal bool Greet;                                   // the host says so (it keeps the greeting cooldown)
        internal bool NoWave;                                  // greeting someone for the first time: it looks up but does not wave (the host says so)
        internal bool Calm = true, Telling, Air, Aiming; internal float AirT, LandedFor = -1f;
        internal Vector2 AirDir = new Vector2(0f, 1f);         // the way a leap goes in the body's terms (x right, y ahead): sideways and backwards leaps (JumpingSpiderSideways.cs)
        internal static float AirRoll = 18f;                   // degrees a sideways leap leans the body (the side it left up, then down)
        private float airRoll;
        private float tellW, airW, aimW, holdW;
        // the threat display (JumpingSpiderThreat.cs): reared up further than before a leap and held, body raised on its legs, front legs
        // high and wide, pedipalps up and apart, fangs spread, swaying from side to side (from the user's photo of a real one)
        internal bool Threat;
        internal static float ThreatUp = 42f, ThreatRise = 0.09f, ThreatFang = 22f, ThreatPalpUp = 42f, ThreatPalpApart = 26f, ThreatSway = 7f, ThreatBeat = 4.2f;
        private float threatW;
        internal static float PalpApart = 38f;       // degrees each pedipalp swings out of the way of a snake in the mouth
        internal bool Latched;                                 // riding on a player: legs round their head, pedipalps up out of their view
        internal static float PalpUp = 30f, PalpTuck = 0.45f;    // and drawn in to this size while riding, so they do not hang over the face
        internal static float LatchTailDown = 90f;             // riding: the abdomen tipped down this far (degrees), resting against the player's back
        private float latchW, perchW;
        internal bool Perched; internal float TrunkRadius;     // on a trunk: pressed to it, legs wrapped round it
        internal static float PerchDown = 0.42f;
        internal static float WallDown = 0.3f;                 // on a flat wall: the body lower to it, not pressed in as round a trunk               // how much closer to the bark the body goes (model units)
        internal bool Holding;                                 // a snake in its mouth: fangs shut on it, pedipalps still
        internal bool Study;                                   // watching a crewmate carry scrap, learning: head tilted (JumpingSpiderFetch.cs)
        internal bool Loaf;                                    // loafing in the hammock: legs folded in against it, body still (JumpingSpiderHammock.cs)
        internal static float LoafLow = 0.16f;                 // how much lower it sits (model units)
        private float loafW;
        internal bool Sad;                                     // missing its favourite crewmate: low, nose down, tail down, pedipalps and front legs tucked (JumpingSpiderFavourite.cs)
        internal static float SadDroop = 14f, SadLow = 0.12f, SadTail = 18f;   // degrees nose down, how much lower (model units), degrees tail down
        private float sadW;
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
            this.model = model; this.legs = legs; offset = (id % 97) * 0.731f;   // from the network id: the same on every game, different per spider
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
            float thE = threatW * threatW * (3f - 2f * threatW), thBeat = Mathf.Sin(Time.time * ThreatBeat);
            float aim = Telling ? RearUp : Threat && !Air ? ThreatUp : Air ? Mathf.Lerp(24f, -22f, AirT) * AirDir.y : greeting ? LookUp : 0f;      // (scaled by how much of the leap is ahead: sideways, less; backwards, the other way)
            pitch = Mathf.MoveTowards(pitch, aim, (Telling || Air || tellW > 0f || airW > 0f || threatW > 0f ? 220f : 75f) * dt);
            tellW = Mathf.MoveTowards(tellW, Telling ? 1f : 0f, (Air ? 12f : 5f) * dt);
            airW = Mathf.MoveTowards(airW, Air ? 1f : 0f, (Air ? 14f : 9f) * dt);
            airRoll = Mathf.MoveTowards(airRoll, Air ? Mathf.Lerp(AirRoll, -AirRoll * 0.8f, AirT) * -AirDir.x : 0f, 220f * dt);   // a sideways leap: the side it left up, then down
            float dip = LandedFor >= 0f ? Mathf.Sin(Mathf.Clamp01(LandedFor / 0.35f) * Mathf.PI) * 0.16f : 0f;
            aimW = Mathf.MoveTowards(aimW, Aiming ? 1f : 0f, (Air ? 12f : 4f) * dt);      // crouching before a hop
            float tremble = Telling ? 0.012f * Mathf.Sin(Time.time * 55f) : 0.006f * Mathf.Sin(Time.time * 47f) * thE;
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
                else
                {
                    // to music: tail up and wagging with the third legs waving, then a bouncing shuffle with the front legs
                    float u = Shuffle(danceT), wag = Mathf.Sin(two * 3f * danceT);
                    dShift = new Vector3(Mathf.Lerp(0.05f * s, 0.24f * Mathf.Sin(two * 1.25f * danceT), u), Mathf.Lerp(0.03f, 0.14f, u) * Mathf.Abs(Mathf.Sin(two * 2f * danceT)) - 0.04f, 0f);
                    dBody = new Vector3(Mathf.Lerp(-6f, 10f, u), Mathf.Lerp(8f * s, 22f * Mathf.Sin(two * 0.625f * danceT), u), Mathf.Lerp(3f * wag, -9f * Mathf.Sin(two * 1.25f * danceT), u));
                    dTail = new Vector3(Mathf.Lerp(48f, 26f, u), Mathf.Lerp(26f, 14f, u) * wag, Mathf.Lerp(10f, 4f, u) * wag);
                }
                float k = danceW * danceW * (3f - 2f * danceW) * Mathf.Clamp01(Room);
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
            float sW = studyW * studyW * (3f - 2f * studyW);
            sadW = Mathf.MoveTowards(sadW, Sad && !Air ? 1f : 0f, 1.2f * dt);         // it sinks slowly
            float sadE = sadW * sadW * (3f - 2f * sadW);
            if (sadW > 0f) drum *= 1f - sadW;
            eatW = Mathf.MoveTowards(eatW, Eating ? 1f : 0f, 3f * dt);
            joyW = Mathf.MoveTowards(joyW, Joy ? 1f : 0f, 2f * dt);
            float eatE = eatW * eatW * (3f - 2f * eatW), joyE = joyW * joyW * (3f - 2f * joyW);
            float joyPhase = Time.time * Mathf.PI * 2f * JoyBeat;                    // up and down on the beat, side to side at half of it
            if (eatW > 0f || joyW > 0f) drum *= 1f - Mathf.Max(eatW, joyW);
            Vector3 joyShift = new Vector3(JoySide * Mathf.Sin(joyPhase * 0.5f), JoyUp * Mathf.Sin(joyPhase), 0f) * joyE;
            body.localPosition = bodyRest + joyShift + Vector3.down * (SpiderLegs.Crouch - bob + dip + 0.07f * tellW - ThreatRise * thE + 0.15f * aimW + (TrunkRadius > 5f ? WallDown : PerchDown) * perchW + Duck + SadLow * sadE) + shift + dShift + Vector3.right * (tremble + 0.05f * thBeat * thE);
            body.localRotation = Quaternion.Euler(-pitch + 2.2f * beat * wave * live - dBody.x - StudyUp * sW + SadDroop * sadE + 5f * eatE, yaw + dBody.y, roll + dBody.z + studyRoll * sW + JoyRoll * Mathf.Sin(joyPhase * 0.5f) * joyE);
            loafW = Mathf.MoveTowards(loafW, Loaf && !Air ? 1f : 0f, 1.5f * dt);
            float loafE = loafW * loafW * (3f - 2f * loafW);
            if (loafE > 0f)
            {
                body.localPosition = Vector3.Lerp(body.localPosition, bodyRest + Vector3.down * (SpiderLegs.Crouch + Duck + LoafLow), loafE);
                body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.identity, loafE);
            }
            if (abdomen != null) abdomen.localRotation = Quaternion.Euler(pitch * 0.65f + 3f * Mathf.Sin(t * 2.1f + 0.9f) + dBody.x * 0.65f + dTail.x - LatchTailDown * latchW * (1f - thE) - SadTail * sadE, 2f * Mathf.Sin(t * 0.7f) - 7f * Mathf.Sin(t * 3f - 0.8f) * g * live + dTail.y, -roll * 0.5f + dTail.z);
            if (legs != null) { legs.DanceW = danceW * danceW * (3f - 2f * danceW); legs.DanceKind = danceKind; legs.DanceT = danceT; legs.Room = Mathf.Clamp01(Room); }
            holdW = Mathf.MoveTowards(holdW, Holding ? 1f : 0f, 5f * dt);
            latchW = Mathf.MoveTowards(latchW, Latched ? 1f : 0f, 6f * dt);
            // eating: the pedipalps close in on the food and work at it turn about
            float palpWork = 9f * Mathf.Sin(Time.time * 9f);
            Palp(palpL, t, 0f, drum, walking, -PalpApart * holdW - ThreatPalpApart * thE + 9f * eatE, PalpUp * latchW + ThreatPalpUp * thE + (16f + palpWork) * eatE);
            Palp(palpR, t, Mathf.PI, drum, walking, PalpApart * holdW + ThreatPalpApart * thE - 9f * eatE, PalpUp * latchW + ThreatPalpUp * thE + (16f - palpWork) * eatE);
            Vector3 tuck = Vector3.one * Mathf.Lerp(1f, PalpTuck, Mathf.Max(latchW, sadE));
            if (palpL != null) palpL.localScale = tuck;
            if (palpR != null) palpR.localScale = tuck;
            float gape = Holding ? -4f + 3f * Mathf.Max(0f, Mathf.Sin(t * 7f)) : drum * 5f + 2f * Mathf.Max(0f, Mathf.Sin(t * 0.9f));
            gape = Mathf.Lerp(gape, ThreatFang + 4f * Mathf.Sin(Time.time * 9f), thE);       // the threat display: fangs spread and shown
            gape = Mathf.Lerp(gape, -3f + 8f * Mathf.Abs(Mathf.Sin(Time.time * 6f)), eatE);     // chewing
            if (fangL != null) fangL.localRotation = Quaternion.Euler(-12f * thE, 0f, -gape);
            if (fangR != null) fangR.localRotation = Quaternion.Euler(-12f * thE, 0f, gape);

            if (legs != null) { legs.Wave = wave * wave * (3f - 2f * wave); legs.WaveClock = t; legs.Greeting = g; legs.TellW = tellW; legs.ThreatW = thE; legs.ThreatBeat = thBeat; legs.AirW = airW; legs.AirDir = AirDir; legs.LatchW = latchW; legs.SadW = sadE; legs.EatW = eatE; legs.LoafW = loafE; }
        }

        // 0 = the tail-up part of the music dance, 1 = the shuffle: changing over every couple of seconds
        internal static float Shuffle(float t) { return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(0.5f - 2.2f * Mathf.Sin(t * Mathf.PI * 2f / 5f))); }

        private static void Palp(Transform p, float t, float side, float drum, bool walking, float apart, float lift)
        {
            if (p == null) return;
            float swing = walking ? 5f * Mathf.Sin(t * 11f + side) : 3.5f * Mathf.Sin(t * 1.3f + side * 0.6f) + drum * 15f * Mathf.Sin(t * 24f + side);
            p.localRotation = Quaternion.Euler(-Mathf.Abs(drum) * 8f - swing - lift, apart, 0f);       // negative swings them forward and up
        }

        internal void Rest()
        {
            greeting = false; Study = false; Sad = false; Eating = Joy = false; eatW = joyW = 0f; sadW = 0f; Loaf = false; loafW = 0f; studyW = studyRoll = studyTo = 0f; pitch = wave = tellW = threatW = airW = airRoll = aimW = latchW = perchW = danceW = 0f; started = false;
            if (body != null) { body.localPosition = bodyRest; body.localRotation = Quaternion.identity; }
            foreach (Transform x in new[] { abdomen, palpL, palpR, fangL, fangR }) if (x != null) x.localRotation = Quaternion.identity;
            if (palpL != null) palpL.localScale = Vector3.one;
            if (palpR != null) palpR.localScale = Vector3.one;
            if (legs != null) { legs.Wave = 0f; legs.Greeting = 0f; legs.TellW = 0f; legs.ThreatW = 0f; legs.AirW = 0f; legs.LatchW = 0f; legs.PerchW = 0f; legs.DanceW = 0f; legs.SadW = 0f; legs.EatW = 0f; legs.LoafW = 0f; }
        }

    }
}
