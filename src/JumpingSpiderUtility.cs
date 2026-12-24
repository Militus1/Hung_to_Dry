// Bob's idle choice when a hop is due (host): which of the roaming moves it makes. The options and their order are the old chain
// of rolls in MaybeHop, and every score starts as that roll's chance. With JumpingIdleVariety off the odds are exactly the old ones;
// with it on (phase 2) the scores are adjusted to the situation first.
// One [HTD-UTIL] line goes in the log for every pick. Reactions to events (guard, rescue, fight, threat...) are not here: they keep
// their own priority and are decided before a hop is due. Picker logic and its notes: IdlePicker.cs.
using System.Text;
using UnityEngine;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        private static readonly string[] IdleNames = { "cruiser", "roof", "chain", "wall", "climb" };
        private readonly float[] idleScores = new float[IdleNames.Length];
        // Phase 2 (IdlePicker.Adjust): the last move made (-1 none), when, and the plain hops in a row since.
        private int idleLast = -1;
        private float idleLastAt;
        private int idlePlainRun;
        private readonly StringBuilder idleTrace = new StringBuilder();

        // Host, from MaybeHop once a hop spot is found. True: a move other than the plain hop is under way (the plain hop is what
        // MaybeHop does when this returns false).
        private bool PickIdleMove()
        {
            idleScores[0] = WallsOn ? CruiserChance : 0f;                       // JumpingSpiderCruiser.cs
            idleScores[1] = RoofReady() ? RoofChance : 0f;                      // JumpingSpiderRoof.cs
            idleScores[2] = ChainChance;                                        // JumpingSpiderChains.cs
            idleScores[3] = Plugin.JumpingSpiderWallChance.Value;               // JumpingSpiderWalls.cs (ceiling or wall)
            idleScores[4] = ClimbChance;                                        // JumpingSpiderTrees.cs
            if (Plugin.JumpingIdleVariety.Value)
            {
                if (idleScores[0] > 0f && !CruiserInReach()) idleScores[0] = 0f;     // no cruiser to leap on: do not burn the roll on it
                IdlePicker.Adjust(idleScores, idleLast, Time.time - idleLastAt, idlePlainRun);
            }
            idleTrace.Length = 0;
            int went = IdlePicker.Pick(IdleNames, idleScores, TryIdleMove, () => Random.value, idleTrace);
            string wentName = went < 0 ? "plain" : IdleNames[went];
            string lastName = idleLast < 0 ? "-" : IdleNames[idleLast];
            Plugin.Log.LogInfo("[HTD-UTIL] hop due: " + idleTrace + " (" + wentName + ") last=" + lastName + " plainRun=" + idlePlainRun);

            if (went < 0)
            {
                idlePlainRun++;
                return false;
            }
            idleLast = went;
            idleLastAt = Time.time;
            idlePlainRun = 0;
            return true;
        }

        // phase 2 input: is there a usable cruiser nobody drives within reach? (same test as TryCruiser; one scan per pick)
        private bool CruiserInReach()
        {
            foreach (VehicleController c in Object.FindObjectsByType<VehicleController>(FindObjectsSortMode.None))
                if (CarUsable(c) && c.currentDriver == null && !c.inDropshipAnimation && Vector3.Distance(c.transform.position, transform.position) < CruiserReach) return true;
            return false;
        }

        private bool TryIdleMove(int i)
        {
            switch (i)
            {
                case 0: return TryCruiser();
                case 1: return StartRoof();
                case 2: return TryRoamChain();
                case 3: return (Random.value < CeilingShare && TryWall(true, false)) || TryWall(false, false);
                default: return TryClimb();
            }
        }
    }
}
