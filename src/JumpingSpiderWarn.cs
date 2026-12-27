// The named jumping spider (Bob) warns of a feiopar (PumaAI) that is stalking his favourite, or whoever he is riding: he turns to it,
// stares and hisses. Outside he rears up; in the ship he points at it with a front leg, and only while a straight line from that leg
// reaches it. A warning only: the game counts players' eyes, never his, so it does not freeze the feiopar. The host decides; the other
// games get the feiopar with the mood message (on the ground and riding) or the stowaway message (aboard), and draw it themselves.
using GameNetcodeStuff;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class SpiderWarn
    {
        // tuning, live with the kit on the host: 'set SpiderCocoon.SpiderWarn.HideRange 15'
        internal static float Range = 45f;           // how far off he notices it
        internal static float HideRange = 10f;       // nearer than this it is coming for him: he hides as before
        internal static float Most = 12f, Rest = 6f; // one warning lasts this long at most, then a breather (so other jobs get a turn)
        internal static float AimWithin = 35f;       // the leg comes up once he faces this near to it (the hip only swings 40)

        // host: who this feiopar is after. It hands its ownership to the player it stalks, and only its owner keeps targetPlayer up to date.
        private static PlayerControllerB Prey(PumaAI puma)
        {
            if (puma.IsOwner) return puma.targetPlayer;
            foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
                if (p.isPlayerControlled && p.actualClientId == puma.OwnerClientId) return p;
            return null;
        }

        // host: alive, stalking or attacking (state 0 is moving about its trees), and after one of these two
        internal static bool Stalks(EnemyAI e, PlayerControllerB one, PlayerControllerB other)
        {
            PumaAI puma = e as PumaAI;
            if (puma == null || puma.isEnemyDead || puma.currentBehaviourStateIndex == 0) return false;
            PlayerControllerB p = Prey(puma);
            return p != null && !p.isPlayerDead && (p == one || p == other);
        }

        internal static Vector3 Look(EnemyAI e) { return e.eye != null ? e.eye.position : e.transform.position + Vector3.up; }

        // a straight line from here to it, through no wall, door or ground
        internal static bool Sees(Vector3 from, EnemyAI e)
        {
            return Vector3.Distance(from, e.transform.position) <= Range
                && !Physics.Linecast(from, Look(e), StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        // host: a stalking feiopar that can be seen from here, or null
        internal static PumaAI Find(Vector3 from, PlayerControllerB one, PlayerControllerB other)
        {
            if (RoundManager.Instance == null) return null;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
                if (Stalks(e, one, other) && Sees(from, e)) return (PumaAI)e;
            return null;
        }

        // host: is any feiopar stalking them at all, seen or not (cheap: asked before the search for a spot to see it from)
        internal static bool Any(PlayerControllerB one)
        {
            if (RoundManager.Instance == null) return false;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
                if (Stalks(e, one, null)) return true;
            return false;
        }

        // test aid, every game with DebugLogging on: who owns each feiopar and who it is after, a line whenever that changes
        private static readonly System.Collections.Generic.Dictionary<ulong, string> ownLogged = new System.Collections.Generic.Dictionary<ulong, string>();
        private static float nextOwnLog;
        internal static void LogOwners()
        {
            if (Plugin.DebugLogging == null || !Plugin.DebugLogging.Value || Time.time < nextOwnLog) return;
            nextOwnLog = Time.time + 0.5f;
            foreach (PumaAI puma in Object.FindObjectsOfType<PumaAI>())
            {
                PlayerControllerB t = puma.targetPlayer;
                string line = "owner " + puma.OwnerClientId + " (mine " + puma.IsOwner + "), targetPlayer "
                    + (t != null ? t.playerUsername + " client " + t.actualClientId : "none") + ", state " + puma.currentBehaviourStateIndex;
                string was;
                if (ownLogged.TryGetValue(puma.NetworkObjectId, out was) && was == line) continue;
                ownLogged[puma.NetworkObjectId] = line;
                Plugin.Dbg("[HTD-PUMAOWN] " + (Net.IsHost ? "host" : "joiner") + " feiopar " + puma.NetworkObjectId + ": " + line + ".");
            }
        }

        internal static bool InShip(Vector3 at)
        {
            StartOfRound s = StartOfRound.Instance;
            return s != null && s.shipInnerRoomBounds != null && s.shipInnerRoomBounds.bounds.Contains(at);
        }

        // every game: may the leg point at it from here? Faced near enough, and nothing between the leg and it.
        internal static bool CanPoint(SpiderLegs legs, Transform model, EnemyAI e, out bool left)
        {
            left = false;
            Vector3 to = model.InverseTransformPoint(Look(e));
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            Vector3 shoulder;
            // the front leg on its side of him
            left = legs.Shoulder(true, out shoulder) && model.InverseTransformPoint(shoulder).x * to.x > 0f;
            return Vector3.Angle(Vector3.forward, flat) <= AimWithin && legs.Shoulder(left, out shoulder) && Sees(shoulder, e);
        }
    }

    public partial class JumpingSpiderAI
    {
        private float nextWarnLook, warnRest, warnSeenAt;

        // host: is this a feiopar he would warn about rather than hide from?
        private bool Warnable(EnemyAI e)
        {
            return SpiderPet.Is(this) && SpiderWarn.Stalks(e, SpiderFavourite.Player, null)
                && Vector3.Distance(e.transform.position, transform.position) >= SpiderWarn.HideRange
                && SpiderWarn.Sees(HeadPoint(), e);
        }

        private Vector3 HeadPoint() { return transform.position + Vector3.up * 0.35f; }

        // host: stop warning (also from MedicNudge: somebody hurt comes first)
        private void EndWarn(string why)
        {
            warnRest = Time.time + SpiderWarn.Rest;
            stareAt = null; nextMove = 0f;
            SetMood(Mood.Calm);
            Plugin.Dbg("[HTD-WARN] Jumping Spider: " + why + ".");
        }

        // host, from AttackUpdate after the rescues and first aid. True = the warning has this frame.
        private bool WarnUpdate()
        {
            if (mood == Mood.Warn)
            {
                EnemyAI e = stareAt;
                bool stalking = e != null && SpiderWarn.Stalks(e, SpiderFavourite.Player, null);
                if (stalking && SpiderWarn.Sees(HeadPoint(), e)) warnSeenAt = Time.time;
                if (!stalking || Time.time - warnSeenAt > 2f || Time.time - moodAt > SpiderWarn.Most || stunNormalizedTimer > 0f || MedicUrgent()
                    || Vector3.Distance(e.transform.position, transform.position) < SpiderWarn.HideRange)
                {
                    EndWarn("done warning");
                    return false;
                }
                return true;
            }
            if (!(mood == Mood.Calm || mood == Mood.Greet || InDance) || Time.time < nextWarnLook) return false;
            nextWarnLook = Time.time + 0.5f;
            if (Time.time < warnRest || !SpiderPet.Is(this) || stunNormalizedTimer > 0f || agent == null || !agent.enabled || !agent.isOnNavMesh) return false;
            PumaAI puma = SpiderWarn.Find(HeadPoint(), SpiderFavourite.Player, null);
            if (puma == null || Vector3.Distance(puma.transform.position, transform.position) < SpiderWarn.HideRange) return false;
            stareAt = puma; stareUntil = 0f; warnSeenAt = Time.time;          // (stareUntil 0: a ride straight after drops it at once)
            watching = null; looking = null; hopping = false;
            moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            agent.speed = 0f; agent.velocity = Vector3.zero; if (agent.hasPath) agent.ResetPath();
            SetMood(Mood.Warn);
            Plugin.Dbg("[HTD-WARN] Jumping Spider: warns of a feiopar stalking " + SpiderFavourite.Player.playerUsername
                + ", " + Vector3.Distance(puma.transform.position, transform.position).ToString("0") + " m off.");
            return true;
        }

        // every game: the feiopar he is warning of right now (standing, or on a head), or null
        private PumaAI WarnedOf
        {
            get { return !isEnemyDead && (mood == Mood.Warn || mood == Mood.Latch) ? stareAt as PumaAI : null; }
        }

        // every game, from TouchDraw: in the ship, the front leg on its side points at it
        private bool PointDraw(out Vector3 at, out bool left)
        {
            at = Vector3.zero; left = false;
            PumaAI puma = WarnedOf;
            if (puma == null || model == null || !SpiderWarn.InShip(transform.position) || !SpiderWarn.CanPoint(legs, model.transform, puma, out left)) return false;
            at = SpiderWarn.Look(puma);
            return true;
        }
    }

    internal static partial class Stowaway
    {
        private const byte RoamWarn = 10;          // one more trip kind: to where he can see the feiopar (8 RoamFeast, 9 RoamDoorstep)
        private static ulong warnId;               // every game: the feiopar he warns of (network id; 0 none)
        private static ulong warnHissed;
        private static float nextWarnLook, warnRest, warnSeenAt, warnAt, warnW;
        private static Vector3 warnAim;
        private static AudioSource warnVoice;
        private static Transform wearing;           // the drawn model on the prop

        private static PumaAI Warned { get { return warnId != 0UL ? Net.Find<EnemyAI>(warnId, true) as PumaAI : null; } }

        private static bool StandingStill(int leg) { return leg < 0 || leg >= arcs.Length || arcs[leg] < 0f; }

        private static bool CanWarn
        {
            get { return SpiderPet.Named && prop != null && !hidden && (state == State.Aboard || state == State.Roam || state == State.ToDoor); }
        }

        // where it looks from, above a floor spot or the prop (world)
        private static Vector3 WarnEye(Vector3 at) { return at + Ship.up * 0.35f; }

        // host, every tick
        private static void WarnTick()
        {
            PlayerControllerB fav = SpiderFavourite.Player;
            if (warnId != 0UL) { WarnGoOn(fav); return; }
            if (Time.time < nextWarnLook) return;
            nextWarnLook = Time.time + 0.5f;
            if (Time.time < warnRest || !CanWarn || fav == null) return;
            PumaAI puma = SpiderWarn.Find(WarnEye(prop.transform.position), fav, null);
            Vector3 spot = Vector3.zero;
            if (puma == null && (state == State.Aboard || (state == State.Roam && roamKind == RoamRadar) || Hauling || Basks) && fetchDone == null && SpiderWarn.Any(fav))
                puma = GoToSeeWarned(fav, out spot);
            if (puma == null) return;
            warnId = puma.NetworkObjectId; warnAt = warnSeenAt = Time.time; dance = SpiderDancing.None; nextSend = 0f;
            Plugin.Dbg("[HTD-WARN] Jumping Spider: the stowaway warns of a feiopar stalking " + fav.playerUsername + (spot != Vector3.zero ? ", from a spot that sees it." : "."));
        }

        // host: a warning under way: kept up, or ended
        private static void WarnGoOn(PlayerControllerB fav)
        {
            PumaAI e = Warned;
            bool stalking = e != null && SpiderWarn.Stalks(e, fav, null);
            if (stalking && SpiderWarn.Sees(prop != null ? WarnEye(prop.transform.position) : Vector3.zero, e)) warnSeenAt = Time.time;
            bool walking = state == State.Roam && roamKind == RoamWarn && Time.time - since < UntilStand();
            if (stalking && CanWarn && Time.time - warnAt < SpiderWarn.Most && (walking || Time.time - warnSeenAt < 2f)) return;
            warnId = 0UL; warnRest = Time.time + SpiderWarn.Rest; nextSend = 0f;
            if (state == State.Roam && roamKind == RoamWarn && prop != null)
                SetPath(State.Roam, new[] { prop.transform.position, Ship.TransformPoint(Corner()) }, new[] { 0f });   // back to his corner
            Plugin.Dbg("[HTD-WARN] Jumping Spider: the stowaway is done warning.");
        }

        // host: nothing to be seen from his corner: a look for a spot aboard that has a clear line to it (the doorway, or anywhere open),
        // and off he goes there. null (and no spot) if there is none.
        private static PumaAI GoToSeeWarned(PlayerControllerB fav, out Vector3 spot)
        {
            spot = Vector3.zero;
            PumaAI puma = null;
            Vector3 corner = Ship.TransformPoint(Corner());
            Vector3 start = state == State.Aboard ? corner : prop.transform.position;   // (or from the radar screen, or off the apparatus)
            for (int k = 0; k < 7 && puma == null; k++)
            {
                Vector3 at = k == 0 ? DoorIn(DoorOutside()) : ShipWalk.Spot(corner, false, false, 1f);
                if (at == Vector3.zero) continue;
                puma = SpiderWarn.Find(WarnEye(at), fav, null);
                if (puma != null) spot = at;
            }
            if (puma != null)
            {
                roamKind = RoamWarn; roamWho = NoRider; greet = false; greetUntil = 0f;
                SetPath(State.Roam, new[] { start, spot, spot + Ship.up * 0.001f, corner }, new[] { 0f, -SpiderWarn.Most, 0f });
            }
            return puma;
        }

        // every game, from Draw, before the legs move: the hiss once, and the front leg pointing
        private static void WarnDraw(int leg)
        {
            PumaAI puma = CanWarn ? Warned : null;
            if (puma != null && warnHissed != warnId)
            {
                warnHissed = warnId;
                if (warnVoice == null || warnVoice.transform != prop.transform)
                {
                    warnVoice = prop.AddComponent<AudioSource>();
                    warnVoice.playOnAwake = false; warnVoice.spatialBlend = 1f; warnVoice.rolloffMode = AudioRolloffMode.Linear; warnVoice.minDistance = 2f; warnVoice.maxDistance = 20f;
                }
                SpiderHiss.Play(warnVoice);
            }
            if (warnId == 0UL) warnHissed = 0UL;
            if (legs == null) return;
            bool left = false;
            bool on = puma != null && StandingStill(leg) && SpiderWarn.CanPoint(legs, wearing, puma, out left);
            if (on)
            {
                Vector3 at = SpiderWarn.Look(puma);
                warnAim = warnW <= 0.01f ? at : Vector3.Lerp(warnAim, at, 1f - Mathf.Exp(-10f * Time.deltaTime));
                legs.TouchLeft = left;
            }
            warnW = Mathf.MoveTowards(warnW, on ? 1f : 0f, 2.5f * Time.deltaTime);
            legs.TouchTarget = warnAim;
            legs.TouchW = warnW * warnW * (3f - 2f * warnW);
        }
    }
}
