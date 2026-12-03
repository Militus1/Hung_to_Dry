// What the jumping spider does while it is not walking anywhere: it breathes, its pedipalps drift and now and then drum quickly, its fangs
// work a little; and when a player stands in front of it, it tips back to look up at them and waves one front leg. Every game works this
// out for itself from where the spider and the players are (nothing is sent). The legs are in JumpingSpiderLegs.cs.
using System.Collections.Generic;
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
        internal static float Liveliness = 0.45f;    // how much of the greeting's leaning, swaying, bouncing and fidgeting there is (1 = all of it)
        private const float WaveFor = 3.2f, WaveEvery = 5.5f;

        private readonly Transform model, body, abdomen, palpL, palpR, fangL, fangR;
        private readonly Vector3 bodyRest;
        private readonly SpiderLegs legs;
        private readonly float offset;               // so two spiders do not move in step
        private float greetAt, pitch, wave, still, nextDrum, drumEnd;
        private bool greeting;
        // set by the spider every frame (JumpingSpiderAttack.cs)
        internal bool Greet;                                   // the host says so (it keeps the greeting cooldown)
        internal bool Calm = true, Telling, Air, Aiming; internal float AirT, LandedFor = -1f;
        private float tellW, airW, aimW, holdW;
        internal static float PalpApart = 38f;       // degrees each pedipalp swings out of the way of a snake in the mouth
        internal bool Latched;                                 // riding on a player: legs round their head, pedipalps up out of their view
        internal static float PalpUp = 30f, PalpTuck = 0.45f;    // and drawn in to this size while riding, so they do not hang over the face
        private float latchW, perchW;
        internal bool Perched; internal float TrunkRadius;     // on a trunk: pressed to it, legs wrapped round it
        internal static float PerchDown = 0.42f;               // how much closer to the bark the body goes (model units)
        internal bool Holding;                                 // a snake in its mouth: fangs shut on it, pedipalps still
        private Vector3 lastPos; private bool started;

        internal SpiderLife(Transform model, SpiderLegs legs, ulong id)
        {
            this.model = model; this.legs = legs; offset = (id % 97) * 0.731f;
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

        private PlayerControllerB InFront()
        {
            if (StartOfRound.Instance == null) return null;
            Vector3 f = model.forward; f.y = 0f;
            PlayerControllerB best = null; float bd = GreetRange;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
            {
                if (p == null || !p.isPlayerControlled || p.isPlayerDead || p.isInsideFactory) continue;
                Vector3 to = p.transform.position - model.position;
                if (Mathf.Abs(to.y) > 3.5f) continue;
                to.y = 0f; float d = to.magnitude;
                if (d < bd && Vector3.Angle(f, to) < (greeting ? GreetAngle + 15f : GreetAngle)) { bd = d; best = p; }
            }
            return best;
        }

        // Every frame, before the legs: it moves the body the legs hang from.
        internal void Tick()
        {
            if (model == null || body == null) return;
            float dt = Time.deltaTime; if (dt <= 0f) return;
            float t = Time.time + offset;
            float speed = started ? (model.position - lastPos).magnitude / dt : 0f;
            lastPos = model.position; started = true;
            still = speed < 0.35f ? still + dt : 0f;

            // greeting: someone has stood in front for a moment; it ends a moment after they have gone
            bool now = Greet && still > 0.3f;
            if (!greeting && now) { greeting = true; greetAt = Time.time; }
            else if (greeting && !Greet) greeting = false;
            bool waving = greeting && (Time.time - greetAt) % WaveEvery < WaveFor;
            // rearing up before a leap; in the air nose up on the way up and down on the way down
            float aim = Telling ? RearUp : Air ? Mathf.Lerp(24f, -22f, AirT) : greeting ? LookUp : 0f;
            pitch = Mathf.MoveTowards(pitch, aim, (Telling || Air || tellW > 0f || airW > 0f ? 220f : 75f) * dt);
            tellW = Mathf.MoveTowards(tellW, Telling ? 1f : 0f, (Air ? 12f : 5f) * dt);
            airW = Mathf.MoveTowards(airW, Air ? 1f : 0f, (Air ? 14f : 9f) * dt);
            float dip = LandedFor >= 0f ? Mathf.Sin(Mathf.Clamp01(LandedFor / 0.35f) * Mathf.PI) * 0.16f : 0f;
            aimW = Mathf.MoveTowards(aimW, Aiming ? 1f : 0f, (Air ? 12f : 4f) * dt);      // crouching before a hop
            float tremble = Telling ? 0.012f * Mathf.Sin(Time.time * 55f) : 0f;
            wave = Mathf.MoveTowards(wave, waving ? 1f : 0f, 3.2f * dt);

            // breathing, and the quick drumming of the pedipalps now and then
            if (Time.time >= nextDrum) { drumEnd = Time.time + Random.Range(0.35f, 0.9f); nextDrum = drumEnd + Random.Range(1.2f, 4f); }
            bool walking = still <= 0f;
            float drum = !walking && !Holding && Time.time < drumEnd ? 1f : 0f;
            float breath = Mathf.Sin(t * 2.1f);
            float bob = walking ? 0.012f * Mathf.Sin(t * 14f) : 0.012f * breath;
            // greeting: the body leans away from the raised leg and sways and bounces in time with the wave
            float g = LookUp > 0f && !Telling && !Air && tellW <= 0f && airW <= 0f ? Mathf.Clamp01(pitch / LookUp) : 0f;
            float side = legs != null && legs.WaveLeft ? -1f : 1f;                 // the side of the waving leg (-1 = left)
            float live = Mathf.Clamp(Liveliness, 0f, 2f);
            float sway = Mathf.Sin(t * 3f), beat = Mathf.Sin(t * 8f);
            float roll = (side * (Lean * wave) + 2.5f * sway * g) * live;          // the waving side is lifted
            float yaw = (side * 3f * wave + 4.5f * sway * g) * live;
            Vector3 shift = new Vector3(0.05f * sway * g - side * 0.05f * wave, 0.035f * Mathf.Abs(beat) * wave, 0.03f * Mathf.Sin(t * 2.6f) * g) * live;
            perchW = Mathf.MoveTowards(perchW, Perched ? 1f : 0f, 5f * dt);
            if (legs != null) { legs.PerchW = perchW; legs.TrunkRadius = TrunkRadius; }
            body.localPosition = bodyRest + Vector3.down * (SpiderLegs.Crouch - bob + dip + 0.07f * tellW + 0.15f * aimW + PerchDown * perchW) + shift + Vector3.right * tremble;
            body.localRotation = Quaternion.Euler(-pitch + 2.2f * beat * wave * live, yaw, roll);
            if (abdomen != null) abdomen.localRotation = Quaternion.Euler(pitch * 0.65f + 3f * Mathf.Sin(t * 2.1f + 0.9f), 2f * Mathf.Sin(t * 0.7f) - 7f * Mathf.Sin(t * 3f - 0.8f) * g * live, -roll * 0.5f);
            holdW = Mathf.MoveTowards(holdW, Holding ? 1f : 0f, 5f * dt);
            latchW = Mathf.MoveTowards(latchW, Latched ? 1f : 0f, 6f * dt);
            Palp(palpL, t, 0f, drum, walking, -PalpApart * holdW, PalpUp * latchW);
            Palp(palpR, t, Mathf.PI, drum, walking, PalpApart * holdW, PalpUp * latchW);
            Vector3 tuck = Vector3.one * Mathf.Lerp(1f, PalpTuck, latchW);
            if (palpL != null) palpL.localScale = tuck;
            if (palpR != null) palpR.localScale = tuck;
            float gape = Holding ? -4f + 3f * Mathf.Max(0f, Mathf.Sin(t * 7f)) : drum * 5f + 2f * Mathf.Max(0f, Mathf.Sin(t * 0.9f));
            if (fangL != null) fangL.localRotation = Quaternion.Euler(0f, 0f, -gape);
            if (fangR != null) fangR.localRotation = Quaternion.Euler(0f, 0f, gape);

            if (legs != null) { legs.Wave = wave * wave * (3f - 2f * wave); legs.WaveClock = t; legs.Greeting = g; legs.TellW = tellW; legs.AirW = airW; legs.LatchW = latchW; }
        }

        private static void Palp(Transform p, float t, float side, float drum, bool walking, float apart, float lift)
        {
            if (p == null) return;
            float swing = walking ? 5f * Mathf.Sin(t * 11f + side) : 3.5f * Mathf.Sin(t * 1.3f + side * 0.6f) + drum * 15f * Mathf.Sin(t * 24f + side);
            p.localRotation = Quaternion.Euler(-Mathf.Abs(drum) * 8f - swing - lift, apart, 0f);       // negative swings them forward and up
        }

        internal void Rest()
        {
            greeting = false; pitch = wave = tellW = airW = aimW = latchW = perchW = 0f; started = false;
            if (body != null) { body.localPosition = bodyRest; body.localRotation = Quaternion.identity; }
            foreach (Transform x in new[] { abdomen, palpL, palpR, fangL, fangR }) if (x != null) x.localRotation = Quaternion.identity;
            if (palpL != null) palpL.localScale = Vector3.one;
            if (palpR != null) palpR.localScale = Vector3.one;
            if (legs != null) { legs.Wave = 0f; legs.Greeting = 0f; legs.TellW = 0f; legs.AirW = 0f; legs.LatchW = 0f; legs.PerchW = 0f; }
        }

    }
}
