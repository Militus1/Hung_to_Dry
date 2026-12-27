// She feels the cold as Bob does (Militus, 26 Dec 2026: "having the other jumping spider roaming around with bob not shivering kind of
// negates the whole situation"). Out in a snowy moon's weather she shivers when still; while he is too cold she shivers hard and stays
// by him instead of strolling; when he curls up she curls up beside him. She keeps no cold level of her own and raises no warning. Heat
// or a hairdryer on her stops it for a while: the host's word, sent with her state. Log tag: [COMPANION].
using UnityEngine;

namespace SpiderCocoon
{
    internal static partial class CompanionJumper
    {
        private const float WarmLasts = 6f;                  // seconds she stays comfortable after the heat or the hairdryer leaves her
        private const float FacilityBelow = -80f;            // the facility is built far under the moon
        private static bool warm, curledUp;                  // warm: the host's word
        private static float warmUntil, shiverW;             // warmUntil: host
        private static int coldLogged;                       // 0 fine, 1 cold, 2 too cold, 3 curled up

        private static void EndCold() { shiverW = 0f; curledUp = false; coldLogged = 0; }

        // host
        private static void ColdTick()
        {
            if (body != null && JumpingSpiderAI.IsNearHeat(body.transform.position)) warmUntil = Time.time + WarmLasts;
            bool now = Time.time < warmUntil;
            if (now == warm) return;
            warm = now; nextSend = 0f;
            if (body != null) Plugin.Dbg("[COMPANION] " + (now ? "something warm is on her." : "the warmth is gone."));
        }

        private static JumpingSpiderAI BobCreature()
        {
            JumpingSpiderAI a = SpiderPet.Named ? JumpingSpiderAI.Find(SpiderPet.PetId) : null;
            return a != null && !a.isEnemyDead ? a : null;
        }

        private static bool BobTooCold() { JumpingSpiderAI a = BobCreature(); return a != null && a.ColdTooCold; }

        private static bool FeelsCold(Transform on)
        {
            StartOfRound s = StartOfRound.Instance;
            if (on != null || body == null || warm || !Plugin.JumpingSpiderWeatherMoods.Value || !TarantulaModel.ColdMoon() || !s.shipHasLanded) return false;
            Vector3 p = body.transform.position;
            return p.y > FacilityBelow && !s.shipInnerRoomBounds.bounds.Contains(p);
        }

        // while he lies curled up, she comes right up to him (the usual follow stops a little short)
        private static void HuddleUp(Transform me, Transform on, Vector3 at)
        {
            JumpingSpiderAI a = BobCreature();
            curledUp = !walking && a != null && a.ColdCurled && FeelsCold(on);
            if (!curledUp) return;
            Vector3 away = me.localPosition - at; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) return;
            Vector3 beside = at + away.normalized * (GapToBob(on) + 0.02f);
            beside.y = me.localPosition.y;
            Vector3 there = InWorld(on, beside);
            if (Blocked(me.position + Vector3.up * 0.25f, there + Vector3.up * 0.25f) || !FloorBy(there)) return;
            me.localPosition = Vector3.MoveTowards(me.localPosition, beside, Stroll * Time.deltaTime);
        }

        // one line each time how cold she is changes
        private static void LogCold(bool cold, bool hard)
        {
            int level;
            string what;
            if (!cold) { level = 0; what = "she is comfortable."; }
            else if (curledUp) { level = 3; what = "she curls up beside him."; }
            else if (hard) { level = 2; what = "she is too cold, like him."; }
            else { level = 1; what = "she feels the cold."; }
            if (level == coldLogged) return;
            coldLogged = level;
            Plugin.Dbg("[COMPANION] " + what);
        }

        // from Animate, after her own movement has been written for this frame (it adds to that) and before her legs
        private static void ColdPose()
        {
            bool cold = !hopping && FeelsCold(frame), hard = cold && BobTooCold();
            bool still = !walking && !going;
            if (life != null) life.Loaf = life.Asleep = cold && curledUp;
            LogCold(cold, hard);
            Transform b = life != null ? life.Body : null;
            if (b == null) return;
            shiverW = Mathf.MoveTowards(shiverW, cold && still && !curledUp ? 1f : 0f, (cold ? 1.5f : 6f) * Time.deltaTime);
            if (shiverW > 0f)
            {
                b.localPosition += Vector3.down * (JumpingSpiderAI.HuddleLow * shiverW);
                if (legs != null) legs.LoafW = Mathf.Max(legs.LoafW, 0.7f * shiverW);
            }
            float shiver = hard ? JumpingSpiderAI.HardShiverDegrees : JumpingSpiderAI.ShiverDegrees * shiverW;
            float t = Time.time + 1.7f;                                                     // (out of step with him)
            if (shiver > 0f && (hard || Mathf.Repeat(t, 3.2f) < 2f))
                b.localRotation *= Quaternion.Euler(0f, shiver * 0.5f * Mathf.Sin(t * 57f), shiver * Mathf.Sin(t * 71f));
        }
    }
}
