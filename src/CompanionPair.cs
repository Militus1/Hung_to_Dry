// How she comes into his life. Naming him does not make her appear: he dances his court dance for a wild jumper on a moon and that
// one goes home with him (JumpingSpiderDance.cs). If he has had no one for a few moons, a wild one walks up to him outdoors, so
// they still meet and dance first. The host keeps it and the save remembers it. Log tag: [COMPANION].
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static partial class CompanionJumper
    {
        internal static int MoonsAlone = 3;                            // moons with nobody before one comes to him
        private const float SendFrom = 14f, SendTo = 40f;              // how far from him a wild one may turn up, never where a player is looking
        private const float Meet = 4f, CourtAgain = 20f, MetShown = 3f;

        private static bool paired;                                    // host: she is his
        private static int alone;                                      // host: moons begun with him named and nobody
        private static int mateLook = -1;                              // her colouring (SpiderLook); -1: the tan one (grey if he is tan)
        private static Vector3 metAt;                                  // where they danced: she starts from there
        private static float metUntil;
        private static NetworkObject leaving;                          // host: the wild creature she was, to be taken away
        private static JumpingSpiderAI comer;                          // host: the wild one on her way to him
        private static bool sent;                                      // host: one has been brought in this moon
        private static float nextSeek, courtAt;

        // he has just been named, or is gone: nobody yet
        internal static void NewName() { paired = false; alone = 0; mateLook = -1; metUntil = 0f; comer = null; }

        // 'had' false: a save from before courtship, where he was already named and she already came with him: she stays
        internal static void FromSave(bool had, string saved)
        {
            NewName();
            if (!had) { paired = true; return; }
            string[] p = (saved ?? "").Split('|');
            int v;
            paired = p[0] == "1";
            if (p.Length > 1 && int.TryParse(p[1], out v)) alone = v;
            if (p.Length > 2 && int.TryParse(p[2], out v)) mateLook = v;
        }

        internal static string Blob() { return (paired ? "1" : "0") + "|" + alone + "|" + mateLook; }

        // host: a court dance between two jumpers was danced to the end
        internal static void Courted(JumpingSpiderAI a, JumpingSpiderAI b)
        {
            if (!Net.IsHost || !On.Value || paired || killed || !SpiderPet.Named || a == null || b == null) return;
            JumpingSpiderAI him = SpiderPet.Is(a) ? a : SpiderPet.Is(b) ? b : null;
            if (him == null) return;
            JumpingSpiderAI her = him == a ? b : a;
            if (!her.FreeToPair) return;
            paired = true; alone = 0; comer = null;
            mateLook = SpiderLook.Rolled(her);                         // the same colours, so it is plainly the one he danced for
            metAt = her.transform.position; metUntil = Time.time + MetShown; nextSend = 0f;
            leaving = her.NetworkObject;                               // taken away next tick: 'her' may be the one running this
            Net.Chat(SpiderPet.Name + " has made a friend.");
            Plugin.Dbg("[COMPANION] paired: the wild jumper at " + metAt.ToString("F1") + " goes with " + SpiderPet.Name + ".");
        }

        // host, every tick
        private static void PairTick(StartOfRound s)
        {
            if (leaving != null)
            {
                if (leaving.IsSpawned && RoundManager.Instance != null) RoundManager.Instance.DespawnEnemyOnServer(leaving);
                leaving = null;
            }
            if (Time.time < nextSeek) return;
            nextSeek = Time.time + 1f;
            if (paired || killed || !On.Value || !SpiderPet.Named || alone <= MoonsAlone || !s.shipHasLanded || s.shipIsLeaving) { comer = null; return; }
            JumpingSpiderAI him = JumpingSpiderAI.Find(SpiderPet.PetId);
            if (him == null || !him.isOutside || !him.FreeToPair) return;
            if (comer == null || comer.isEnemyDead || !comer.isOutside || !Walkable(comer.transform.position, him.transform.position)) { comer = Nearest(him) ?? Send(him); return; }
            if (Vector3.Distance(comer.transform.position, him.transform.position) > Meet) { comer.ComeTo(him.transform.position); return; }
            if (Time.time < courtAt || !comer.FreeToPair) return;
            courtAt = Time.time + CourtAgain;                          // (a dance broken off is tried again)
            him.CourtNow(comer);
        }

        // a wild one already on this moon
        private static JumpingSpiderAI Nearest(JumpingSpiderAI him)
        {
            JumpingSpiderAI best = null; float bd = float.PositiveInfinity;
            foreach (JumpingSpiderAI o in JumpingSpiderAI.All.Values)
            {
                if (o == null || o == him || !o.isOutside || !o.FreeToPair || SpiderPet.Is(o)) continue;
                float d = Vector3.Distance(o.transform.position, him.transform.position);
                if (d < bd && Walkable(o.transform.position, him.transform.position)) { bd = d; best = o; }
            }
            return best;
        }

        // none about: one turns up out of everyone's sight and walks over
        private static JumpingSpiderAI Send(JumpingSpiderAI him)
        {
            GameObject[] nodes = RoundManager.Instance != null ? RoundManager.Instance.outsideAINodes : null;
            if (sent || nodes == null) return null;
            Vector3 from = him.transform.position, best = Vector3.zero; float bd = float.PositiveInfinity;
            foreach (GameObject n in nodes)
            {
                if (n == null) continue;
                Vector3 at = n.transform.position;
                float d = Vector3.Distance(at, from);
                if (d < SendFrom || d > SendTo || d >= bd || Seen(at) || !Walkable(at, from)) continue;
                bd = d; best = at;
            }
            if (bd > SendTo) return null;                              // nowhere out of sight yet: looked for again
            JumpingSpiderAI her = JumpingSpiderEntity.SpawnArrival(best, 0f);
            if (her == null) return null;
            sent = true;
            Plugin.Dbg("[COMPANION] nobody for " + alone + " moons: a wild jumper comes to him from " + bd.ToString("0") + " m.");
            return her;
        }

        private static bool Walkable(Vector3 from, Vector3 to)
        {
            NavMeshPath path = new NavMeshPath();
            return NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        // some living player is close by, or could be looking at it
        private static bool Seen(Vector3 at)
        {
            foreach (var p in StartOfRound.Instance.allPlayerScripts)
            {
                if (!Present(p) || p.gameplayCamera == null) continue;
                if (Vector3.Distance(p.transform.position, at) < SendFrom) return true;
                Vector3 eye = p.gameplayCamera.transform.position, to = at + Vector3.up * 0.3f - eye;
                if (Vector3.Angle(p.gameplayCamera.transform.forward, to) < 70f && !Blocked(eye, eye + to)) return true;
            }
            return false;
        }
    }

    public partial class JumpingSpiderAI
    {
        // about, and doing nothing it could not break off for a dance
        internal bool FreeToPair
        {
            get { return !isEnemyDead && !stowed && (mood == Mood.Calm || mood == Mood.Greet || mood == Mood.Court); }
        }

        // the wild one on her way to him (CompanionPair.cs): her own wandering waits
        internal void ComeTo(Vector3 at)
        {
            if (!IsOwner || mood != Mood.Calm || agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            nextMove = Time.time + 3f;
            agent.speed = WalkSpeed;
            SetDestinationToPosition(at, true);
        }

        private void StandStill(float seconds)
        {
            nextMove = Time.time + seconds;
            moveTowardsDestination = false; movingTowardsTargetPlayer = false;
            if (agent != null && agent.enabled && agent.isOnNavMesh) { agent.speed = 0f; agent.velocity = Vector3.zero; agent.ResetPath(); }
        }

        // he turns to her and dances
        internal void CourtNow(JumpingSpiderAI o)
        {
            if (!IsOwner || o == null || mood == Mood.Court) return;
            Vector3 to = o.transform.position - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to);
            suitor = o; victim = null; watching = null; courtReadyAt = Time.time + CourtCooldown;
            StartDance(Mood.Court);
            o.StandStill(CourtSeconds + 1f);
            Plugin.Dbg("Jumping Spider: courts another jumping spider (the one who came to him).");
        }
    }
}
