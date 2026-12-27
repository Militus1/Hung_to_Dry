// Bunker spiders inside the facility catch small creatures that walk into their webs: a loot bug that is not looking where it is
// going (walking backwards while it stares at somebody: a bug that only turns sharply does not count), a snare flea that has dropped from its ceiling and missed, and a tulip
// snake flying low (only indoors if another mod spawns them there).
// The web holds what walked into it to a crawl while the spider comes for it. The spider leaves its post, runs over, bites, stays over its meal for a moment and goes home, so players get a gap.
// Runs on the spider's owner only; movement and the kill are the game's own, so every other game sees them.
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace SpiderCocoon
{
    internal static class SmallPrey
    {
        internal static float BackwardsAngle = 100f;   // moving this far off where it faces (degrees): it does not see the web
        internal static float MovingSpeed = 0.5f;      // slower than this it is not walking anywhere
        internal static float WebTouch = 0.35f;        // this close to a web's trigger counts as walking into it
        internal static float LowFlight = 1.2f;        // a tulip snake higher than this above the floor is flying over
        internal static float BiteReach = 2.5f;        // how close the spider must be (the two keep each other about 2 m apart)
        internal static float BodyReach = 1.5f;        // its drawn body trails behind that: close enough to look like a bite
        internal static float BodySettled = 0.5f;      // ...or the body has caught up with where the spider is
        internal static float BodyHurry = 1.6f;        // how much faster the drawn body moves while it lags behind
        internal static float EatSeconds = 5f;
        internal static float RescueAfter = 2f;        // a body with no route to its spider for this long is moved onto it
        internal static float EatDistance = 1.2f;      // the drawn body slides to this far from its meal, so the head is on it
        internal static float HeldSpeed = 0.5f;        // how fast prey can still move while the web holds it
        internal static float GiveUpSeconds = 12f;
        internal static float LongestHunt = 30f;       // ...but no hunt goes on longer than this, however long the route
        internal static float RouteSpeed = 3f;         // metres of route allowed per second (the spider does 4.25, less round corners)
        private const float LookEvery = 0.1f;

        internal sealed class Hunt
        {
            internal EnemyAI Prey;
            internal float Since, Allowed, EatUntil, NextLook, RouteLost;
        }

        private sealed class Track { internal Vector3 At; internal float Time; internal bool Blind; }

        private static readonly ConditionalWeakTable<SandSpiderAI, Hunt> Hunts = new ConditionalWeakTable<SandSpiderAI, Hunt>();
        // where each loot bug was at the last look, to tell which way it is moving (works whoever owns the bug)
        private static readonly ConditionalWeakTable<EnemyAI, Track> Tracks = new ConditionalWeakTable<EnemyAI, Track>();
        // snare fleas that have dropped and not yet got back up to a ceiling
        private static readonly ConditionalWeakTable<CentipedeAI, object> Dropped = new ConditionalWeakTable<CentipedeAI, object>();

        // prey a spider is coming for: where the web has it, held until a time that every frame of the hunt renews
        private sealed class Grip { internal float Until; internal Vector3 At; }
        private static NavMeshPath bodyRoute;
        private static readonly ConditionalWeakTable<EnemyAI, Grip> Held = new ConditionalWeakTable<EnemyAI, Grip>();

        internal static bool IsHeld(EnemyAI e) { Grip g; return Held.TryGetValue(e, out g) && Time.time <= g.Until; }

        // after the creature's own Update, which sets its walking speed: on the game that moves it
        internal static void Slow(EnemyAI e)
        {
            Grip g;
            if (!Held.TryGetValue(e, out g) || Time.time > g.Until || !e.IsOwner || e.isEnemyDead || !e.agent.enabled) return;
            e.agent.speed = Mathf.Min(e.agent.speed, HeldSpeed);
            e.agent.velocity = Vector3.ClampMagnitude(e.agent.velocity, HeldSpeed);
            // a speed limit does not stop the spider shoving it along as it arrives: put it back where the web has it
            g.At = Vector3.MoveTowards(g.At, e.transform.position, HeldSpeed * Time.deltaTime);
            if (e.transform.position != g.At) { e.agent.nextPosition = g.At; e.transform.position = g.At; }
        }

        internal static Hunt Of(SandSpiderAI s) { Hunt h; return Hunts.TryGetValue(s, out h) && h.Prey != null ? h : null; }

        private static string Name(EnemyAI e)
        {
            if (e is CentipedeAI) return "snare flea";
            if (e is FlowerSnakeEnemy) return "tulip snake";
            return "loot bug";
        }

        // Not somewhere a web cannot get it: a flea up on a ceiling or on a head, a tulip snake on a player or up high.
        private static bool Within(EnemyAI e)
        {
            CentipedeAI flea = e as CentipedeAI;
            if (flea != null) return !flea.clingingToCeiling && flea.clingingToPlayer == null;
            FlowerSnakeEnemy snake = e as FlowerSnakeEnemy;
            if (snake == null) return true;
            if (snake.clingingToPlayer != null) return false;
            return Physics.Raycast(snake.transform.position + Vector3.up * 0.1f, Vector3.down, LowFlight,
                StartOfRound.Instance.collidersAndRoomMaskAndDefault, QueryTriggerInteraction.Ignore);
        }

        // A spider that is free to answer its web: indoors, ours, alive, at home or laying webs, with nothing in its legs.
        private static bool Free(SandSpiderAI s)
        {
            return Plugin.BunkerSpiderSmallPrey.Value && s.IsOwner && !s.isEnemyDead && !s.isOutside && s.webTraps != null
                && s.currentBehaviourStateIndex != 2 && s.currentlyHeldBody == null && !s.spoolingPlayerBody && s.stunNormalizedTimer <= 0f
                && !Spiderling.Is(s) && !PlainSpider.Is(s) && !Ceiling.Ambushing(s) && !SpiderWeb.IsActive(s);
        }

        // Walking into a web without seeing it? Inside or out is not asked here: only a web indoors is checked against, so
        // whatever touches it is indoors (a creature a mod has moved indoors may still be marked as an outdoor one).
        private static bool Blundering(EnemyAI e)
        {
            if (e == null || e.isEnemyDead) return false;
            CentipedeAI flea = e as CentipedeAI;
            if (flea != null)
            {
                if (!Within(flea)) { Dropped.Remove(flea); return false; }
                object mark;
                bool dropped = Dropped.TryGetValue(flea, out mark);
                if (!dropped && flea.currentBehaviourStateIndex == 2) { Dropped.Add(flea, flea); dropped = true; }
                return dropped;
            }
            if (e is FlowerSnakeEnemy) return Within(e);
            HoarderBugAI bug = e as HoarderBugAI;
            if (bug == null) return false;
            // one sample per bug every tenth of a second, shared by every spider looking at it
            Track t = Tracks.GetOrCreateValue(e);
            float dt = Time.time - t.Time;
            if (dt < LookEvery) return t.Blind;
            Vector3 move = e.transform.position - t.At; move.y = 0f;
            Vector3 facing = e.transform.forward; facing.y = 0f;
            t.At = e.transform.position; t.Time = Time.time;
            // Only while it watches somebody: then the game turns its body to them and stops turning it with its path. Without that,
            // a loot bug that changes direction is far off its facing for half a second and would count as backing.
            t.Blind = bug.watchingPlayer != null && dt < 0.5f && move.magnitude / dt > MovingSpeed && Vector3.Angle(facing, move) > BackwardsAngle;
            return t.Blind;
        }

        private static bool Touches(SandSpiderAI s, Vector3 feet)
        {
            foreach (SandSpiderWebTrap web in s.webTraps)
            {
                if (web == null) continue;
                Collider area = web.GetComponent<Collider>();
                if (area == null) continue;
                for (float up = 0.2f; up < 0.9f; up += 0.3f)
                {
                    Vector3 p = feet + Vector3.up * up;
                    if ((area.ClosestPoint(p) - p).sqrMagnitude < WebTouch * WebTouch) return true;
                }
            }
            return false;
        }

        // every frame, after the game's own Update
        internal static void Frame(SandSpiderAI s)
        {
            Hunt h = Of(s);
            if (h == null) Look(s);
            else Chase(s, h);
        }

        private static void Look(SandSpiderAI s)
        {
            if (!Free(s) || s.webTraps.Count == 0 || RoundManager.Instance == null) return;
            Hunt h = Hunts.GetOrCreateValue(s);
            if (Time.time < h.NextLook) return;
            h.NextLook = Time.time + LookEvery;
            foreach (EnemyAI e in RoundManager.Instance.SpawnedEnemies)
            {
                if (!Blundering(e) || !Touches(s, e.transform.position)) continue;
                if (!s.SetDestinationToPosition(e.transform.position, true)) continue;   // no way to it
                h.Prey = e; h.Since = Time.time; h.EatUntil = 0f;
                h.Allowed = TimeFor(s, e.transform.position);
                h.RouteLost = 0f;
                // the game that moves a creature is the one that can hold it: move that to the spider's game
                if (!e.IsOwner) e.ChangeOwnershipOfEnemy(GameNetworkManager.Instance.localPlayerController.actualClientId);
                s.SwitchToBehaviourState(0);
                Plugin.Log.LogInfo("SmallPrey: a " + Name(e) + " walked into a web; the spider goes after it.");
                return;
            }
        }

        private static void Chase(SandSpiderAI s, Hunt h)
        {
            // A player always comes first: the game has the spider chasing somebody, or somebody's body ended up in its legs.
            if (!Plugin.BunkerSpiderSmallPrey.Value || !s.IsOwner || s.isEnemyDead || s.currentBehaviourStateIndex == 2 || s.currentlyHeldBody != null)
            {
                h.Prey = null;
                return;
            }
            if (h.EatUntil > 0f)   // eating
            {
                Hold(s);
                s.agent.speed = 0f; s.spiderSpeed = 0f;
                if (h.Prey != null) Lunge(s, h.Prey.transform.position);
                if (Time.time >= h.EatUntil) GoHome(s, h);
                return;
            }
            string lost = WhyGiveUp(h);
            if (lost != null)
            {
                Plugin.Log.LogInfo("SmallPrey: the spider gives up (" + lost + ")" + (h.Prey == null ? "." : ", " + Vector3.Distance(s.transform.position, h.Prey.transform.position).ToString("0.0") + " m short."));
                GoHome(s, h);
                return;
            }
            Hold(s);
            Grip g = Held.GetOrCreateValue(h.Prey);
            if (Time.time > g.Until) g.At = h.Prey.transform.position;
            g.Until = Time.time + 0.3f;
            if (Arrived(s, h.Prey.transform.position))
            {
                s.agent.ResetPath(); s.agent.velocity = Vector3.zero; s.moveTowardsDestination = false;
            }
            Hurry(s, h.Prey.transform.position);
            Rescue(s, h);
            if (s.stunNormalizedTimer > 0f || !CanBite(s, h.Prey.transform.position)) return;
            h.EatUntil = Time.time + EatSeconds;
            TellEating(s, h.Prey);
            s.agent.ResetPath(); s.moveTowardsDestination = false;
            s.creatureSFX.PlayOneShot(s.attackSFX);
            h.Prey.HitEnemyOnLocalClient(10, Vector3.zero, null, true);
            if (!h.Prey.isEnemyDead) h.Prey.KillEnemyOnOwnerClient();
            Plugin.Log.LogInfo("SmallPrey: the spider caught the " + Name(h.Prey) + ".");
        }

        // The drawn body walks its own way at the spider's own pace, so it can not make up lost ground by itself. The game
        // sets the pace again every Update and moves the body in LateUpdate, so this only reaches the body.
        private static void Hurry(SandSpiderAI s, Vector3 prey)
        {
            if (Vector3.Distance(s.meshContainer.position, prey) > Vector3.Distance(s.transform.position, prey) + 0.5f) s.spiderSpeed *= BodyHurry;
        }

        // The bite can land while the spider is still a couple of metres off: slide the drawn body onto the prey as it eats,
        // staying on the floor the body can walk on (off it, the game can leave a body stuck).
        private static void Lunge(SandSpiderAI s, Vector3 prey)
        {
            Vector3 body = s.meshContainer.position;
            Vector3 away = body - prey; away.y = 0f;
            s.SetSpiderLookAtPosition(prey);
            s.meshContainerTarget = body;
            if (away.magnitude <= EatDistance) return;
            Vector3 spot = prey + away.normalized * EatDistance; spot.y = body.y;
            NavMeshHit hit;
            if (!NavMesh.SamplePosition(spot, out hit, 0.3f, s.agent.areaMask)) return;
            s.meshContainerTarget = hit.position;
            s.spiderSpeed = 4.25f;
        }

        // How long the spider gets to reach its prey: a route round corners and through doorways can be far longer than
        // the straight line, so it goes by the length of the route.
        private static float TimeFor(SandSpiderAI s, Vector3 prey)
        {
            var route = new NavMeshPath();
            if (!NavMesh.CalculatePath(s.transform.position, prey, s.agent.areaMask, route)) return GiveUpSeconds;
            Vector3[] corners = route.corners;
            float length = 0f;
            for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
            return Mathf.Clamp(length / RouteSpeed + 4f, GiveUpSeconds, LongestHunt);
        }

        // Rarely the drawn body is somewhere no route starts from, and stands there while the spider goes on without it.
        // (On a wall it has no route either, but the game is bringing it down.)
        private static void Rescue(SandSpiderAI s, Hunt h)
        {
            if (bodyRoute == null) bodyRoute = new NavMeshPath();
            Vector3 body = s.meshContainer.position, spider = s.transform.position;
            if (s.onWall || Vector3.Distance(body, spider) < 1f || NavMesh.CalculatePath(body, spider, s.agent.areaMask, bodyRoute))
            {
                h.RouteLost = 0f;
                return;
            }
            if (h.RouteLost == 0f) h.RouteLost = Time.time;
            if (Time.time - h.RouteLost < RescueAfter) return;
            h.RouteLost = 0f;
            Plugin.Log.LogInfo("[SPRESCUE] the spider's body had no way to it from " + body.ToString("F1") + "; moved it " + Vector3.Distance(body, spider).ToString("0.0") + " m onto the spider.");
            s.meshContainerPosition = spider;
            s.meshContainer.position = spider;
            s.meshContainerTarget = spider;
        }

        // At its prey, with no wall between: it stands. Still walking it jitters round the prey, and the drawn body, which
        // heads a couple of metres past wherever the spider is going, can dither at a corner and never catch up.
        private static bool Arrived(SandSpiderAI s, Vector3 prey)
        {
            NavMeshHit wall;
            return Vector3.Distance(s.transform.position, prey) <= BiteReach && !NavMesh.Raycast(s.transform.position, prey, out wall, s.agent.areaMask);
        }

        // Every game draws its own waiting fade, so all of them are told when a spider starts on a meal: from the game
        // that runs the spider to the host, and from the host to everybody.
        internal const string EatingName = "HungToDry.SmallPreyEating";
        private static readonly ConditionalWeakTable<SandSpiderAI, StrongBox<float>> Meals = new ConditionalWeakTable<SandSpiderAI, StrongBox<float>>();

        internal static bool Eating(SandSpiderAI s)
        {
            StrongBox<float> until;
            return Meals.TryGetValue(s, out until) && Time.time < until.Value;
        }

        private static void TellEating(SandSpiderAI s, EnemyAI prey)
        {
            Meals.GetOrCreateValue(s).Value = Time.time + EatSeconds;
            // the spot is picked here and sent along: each game's own copy of the prey can be metres away from where it died
            Vector3 spot = SmallBundle.FloorUnder(prey.transform.position);
            float yaw = prey.transform.eulerAngles.y;
            SmallBundle.Begin(s, prey, spot, yaw);
            try { Send(s.NetworkObjectId, prey.NetworkObjectId, spot, yaw); }
            catch (System.Exception e) { Plugin.Log.LogWarning("SmallPrey: the meal was not announced: " + e.Message); }
        }

        private static void Send(ulong spider, ulong prey, Vector3 spot, float yaw)
        {
            NetworkManager nm = NetworkManager.Singleton;
            using (var w = new FastBufferWriter(32, Unity.Collections.Allocator.Temp))
            {
                w.WriteValueSafe(spider);
                w.WriteValueSafe(prey);
                w.WriteValueSafe(spot);
                w.WriteValueSafe(yaw);
                if (nm.IsServer) nm.CustomMessagingManager.SendNamedMessageToAll(EatingName, w);
                else nm.CustomMessagingManager.SendNamedMessage(EatingName, NetworkManager.ServerClientId, w);
            }
        }

        internal static void OnEating(ulong sender, FastBufferReader reader)
        {
            try
            {
                ulong id; reader.ReadValueSafe(out id);
                ulong prey; reader.ReadValueSafe(out prey);
                Vector3 spot; reader.ReadValueSafe(out spot);
                float yaw; reader.ReadValueSafe(out yaw);
                SandSpiderAI s = Net.Find<SandSpiderAI>(id);
                if (s != null)
                {
                    Meals.GetOrCreateValue(s).Value = Time.time + EatSeconds;
                    SmallBundle.Begin(s, Net.Find<EnemyAI>(prey), spot, yaw);
                }
                if (Net.IsHost && sender != NetworkManager.ServerClientId) Send(id, prey, spot, yaw);
            }
            catch (System.Exception e) { Plugin.Log.LogWarning("SmallPrey message failed: " + e.Message); }
        }

        // Why the spider should stop chasing, or null while the hunt is still on.
        private static string WhyGiveUp(Hunt h)
        {
            if (h.Prey == null || h.Prey.isEnemyDead) return "it is gone";
            if (!Within(h.Prey)) return "out of reach";
            if (Time.time - h.Since > h.Allowed) return "took too long";
            return null;
        }

        // Close enough to be seen biting it, not only close by the path finding's reckoning.
        private static bool CanBite(SandSpiderAI s, Vector3 prey)
        {
            Vector3 body = s.meshContainer.position;
            if (Vector3.Distance(body, prey) <= BodyReach) return true;
            return Vector3.Distance(s.transform.position, prey) <= BiteReach && Vector3.Distance(body, s.transform.position) <= BodySettled;
        }

        // keep the game from laying webs on the way (with its webs all laid it would also turn for home every few seconds)
        private static void Hold(SandSpiderAI s)
        {
            if (s.currentBehaviourStateIndex != 0) s.SwitchToBehaviourState(0);
            s.timeSincePlacingWebTrap = 0f;
        }

        private static void GoHome(SandSpiderAI s, Hunt h)
        {
            h.Prey = null; h.NextLook = Time.time + 3f;
            s.moveTowardsDestination = false;
            s.SwitchToBehaviourState(1);
        }

        // The game's patrol would pull the spider elsewhere: while it hunts, it walks to the prey instead. True = dealt with.
        internal static bool Interval(SandSpiderAI s)
        {
            Hunt h = Of(s);
            if (h == null || s.isEnemyDead || s.currentBehaviourStateIndex != 0) return false;
            if (s.patrolHomeBase.inProgress) s.StopSearch(s.patrolHomeBase);
            if (s.navigateMeshTowardsPosition) s.CalculateSpiderPathToPosition();
            if (h.EatUntil <= 0f && h.Prey != null && !Arrived(s, h.Prey.transform.position)) s.SetDestinationToPosition(h.Prey.transform.position);
            if (s.moveTowardsDestination && s.agent.isOnNavMesh && s.agent.SetDestination(s.destination)) s.prevDestination = s.destination;
            s.SyncPositionToClients();
            return true;
        }
    }

    // guardcheck: ok - SmallPrey only starts a hunt from Free(), which guards with PlainSpider.Is
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.Update))]
    internal static class SmallPreyUpdatePatch
    {
        private static bool told;

        private static void Postfix(SandSpiderAI __instance)
        {
            try { SmallPrey.Frame(__instance); }
            catch (System.Exception e)
            {
                if (!told) { told = true; Plugin.Log.LogError("[HTD-E080] SmallPrey: " + e); }
            }
        }
    }

    // The web's grip on each kind of prey.
    [HarmonyPatch(typeof(HoarderBugAI), nameof(HoarderBugAI.Update))]
    internal static class SmallPreyHeldBugPatch
    {
        private static void Postfix(HoarderBugAI __instance) { SmallPrey.Slow(__instance); }
    }

    [HarmonyPatch(typeof(CentipedeAI), nameof(CentipedeAI.Update))]
    internal static class SmallPreyHeldFleaPatch
    {
        private static void Postfix(CentipedeAI __instance) { SmallPrey.Slow(__instance); }
    }

    [HarmonyPatch(typeof(FlowerSnakeEnemy), nameof(FlowerSnakeEnemy.Update))]
    internal static class SmallPreyHeldSnakePatch
    {
        private static void Postfix(FlowerSnakeEnemy __instance) { SmallPrey.Slow(__instance); }
    }

    // guardcheck: ok - SmallPrey.Interval does nothing without a hunt, and hunts only start from Free()
    [HarmonyPatch(typeof(SandSpiderAI), nameof(SandSpiderAI.DoAIInterval))]
    internal static class SmallPreyIntervalPatch
    {
        private static bool Prefix(SandSpiderAI __instance)
        {
            try { return !SmallPrey.Interval(__instance); }
            catch (System.Exception e)
            {
                Plugin.Log.LogError("[HTD-E081] SmallPrey: " + e);
                return true;
            }
        }
    }
}
