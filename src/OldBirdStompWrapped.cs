// The Old Bird's stomp (RadMechAI.Stomp, run on every game) hurts this game's own player by their distance from the foot: 70 within
// 17.5% of the radius, 30 within half of it. A wrapped player's real body is not where their cocoon is: it stays where they were
// caught while the spider carries them, is then moved to the AI node nearest the cocoon (on the floor, often several metres away and
// well below a cocoon hung up high), and only follows a stolen cocoon once it has moved 6 m. A stomp there killed a player whose
// cocoon was nowhere near it. Matthew (6 Dec): a stomp may hurt a wrapped player, but only by where the cocoon is. So while this
// game's player is wrapped, the stomp is measured from the cocoon (the stand-in body the spider carries and hangs, bodyParts[6])
// and does not push the hidden body. Everything else about the stomp (dust, sound, camera shake) is as the game does it.
using System;
using GameNetcodeStuff;
using HarmonyLib;
using UnityEngine;

namespace SpiderCocoon
{
    [HarmonyPatch(typeof(RadMechAI), nameof(RadMechAI.Stomp))]
    internal static class OldBirdStompWrappedPatch
    {
        // false = skip the game's own stomp (this one is done here instead)
        private static bool Prefix(RadMechAI __instance, Transform stompTransform, ParticleSystem particle, ParticleSystem particle2, float radius, bool __runOriginal)
        {
            if (!__runOriginal) return true;
            try
            {
                PlayerControllerB me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
                if (me == null || !Cocoon.IsCocooned(me)) return true;
                if (particle != null) particle.Play();
                if (particle2 != null) particle2.Play();
                RoundManager.PlayRandomClip(__instance.creatureSFX, __instance.enemyType.audioClips, randomize: true, 1f, 1115, 4);
                Transform part = me.deadBody != null && me.deadBody.bodyParts != null && me.deadBody.bodyParts.Length > 6 ? me.deadBody.bodyParts[6].transform : null;
                if (part == null) return false;   // no cocoon to measure from: nothing to hit
                float d = Vector3.Distance(part.position, stompTransform.position);
                if (d < 12f) HUDManager.Instance.ShakeCamera(ScreenShakeType.Big);
                else if (d < 24f) HUDManager.Instance.ShakeCamera(ScreenShakeType.Small);
                if (d < radius * 0.175f)
                {
                    Plugin.Log.LogInfo("Old Bird stomp " + d.ToString("0.0") + " m from player " + me.playerClientId + "'s cocoon: 70 damage.");
                    me.DamagePlayer(70, hasDamageSFX: true, callRPC: true, CauseOfDeath.Crushing, 0, fallDamage: false, Vector3.down * 40f);
                }
                else if (d < radius * 0.5f)
                {
                    Plugin.Log.LogInfo("Old Bird stomp " + d.ToString("0.0") + " m from player " + me.playerClientId + "'s cocoon: 30 damage.");
                    me.DamagePlayer(30, hasDamageSFX: true, callRPC: true, CauseOfDeath.Crushing, 0, fallDamage: false, Vector3.down * 40f);
                }
                else if (Vector3.Distance(me.transform.position, stompTransform.position) < radius)
                    Plugin.Dbg("Old Bird stomp near player " + me.playerClientId + "'s hidden body but " + d.ToString("0.0") + " m from their cocoon: no damage.");
                return false;
            }
            catch (Exception e)
            {
                Plugin.Dbg("Old Bird stomp patch failed, the game's own stomp runs: " + e.Message);
                return true;
            }
        }
    }
}
