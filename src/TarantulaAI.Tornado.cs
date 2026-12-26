// A tornado from Tornado Watch is up (TornadoBridge.cs). Militus (20 Dec 2026): "have the tarantula retreat all the way down into
// its burrow", and "when it's already out, it needs something to tell it to return to its burrow". The owner checks first thing in
// DoAIInterval (over a fight with a jumper, a detour, its hunt): it drops what it is doing, runs home, and there sets Attack.Sink
// (the same sink as for a group at its burrow: every game lowers the body down the tunnel) and keeps it down until the tornado is
// gone; the sink goes deeper than a group's (TornadoDeeper). Only the body goes down: its entity stays at the mouth, so
// TornadoBridge leaves it out of the tornado's push from the moment it starts home. [TATORNADO] in the log.
using UnityEngine;

namespace SpiderCocoon
{
    public partial class TarantulaAI
    {
        internal static float TornadoDeeper = 1.6f;      // times SinkDepth while the tornado is up (tunnel depth not measured: eyeball in a test)
        private bool tornadoHiding;

        // Owner: on its way down, or down, with a tornado up. TornadoBridge leaves it out of the tornado's push (no push, stun or hit).
        internal bool TornadoSunk { get { return TornadoBridge.Active && (tornadoHiding || Phase == Attack.Sink); } }
        // Every game, for the depth of the sink.
        private float SunkDepth { get { return SinkDepth * (TornadoBridge.Active ? TornadoDeeper : 1f); } }

        // Owner, about five times a second, first thing in DoAIInterval. True: the tornado has this tick (it goes home, or is down).
        private bool TornadoHide()
        {
            if (!TornadoBridge.Active || den == null)
            {
                if (tornadoHiding)
                {
                    tornadoHiding = false;
                    if (Phase == Attack.Sink) SetPhase(Attack.None);
                    Plugin.Log.LogInfo("[TATORNADO] the tornado is gone: it comes back up.");
                }
                return false;
            }
            // somebody in its jaws, or mid-leap: it finishes (it takes them home anyway)
            if (prey != null || Phase == Attack.Pounce || Phase == Attack.Flick) return false;
            if (!tornadoHiding)
            {
                tornadoHiding = true;
                SpiderFight.Bout bout = SpiderFight.Of(this);
                if (bout != null) SpiderFight.End(bout, "a tornado");
                if (Phase == Attack.Tell || Phase == Attack.Threat || Phase == Attack.Drum) SetPhase(Attack.None);
                CancelFeel();
                Now = State.Lurk; target = null; targetPlayer = null; hasGoal = false; dayCharge = false;
                Plugin.Log.LogInfo("[TATORNADO] a tornado is up: it goes down into its burrow (" + Mathf.Sqrt(FlatSqrFromHome()).ToString("0") + " m from it, " + (bout != null ? "fight ended" : "no fight") + ").");
            }
            // (sunk, it may drift a little: it comes up to walk only when it is clear of the mouth)
            float within = Phase == Attack.Sink ? SitWithin : HomeWithin;
            if (FlatSqrFromHome() > within * within)
            {
                if (Phase == Attack.Sink) SetPhase(Attack.None);       // (it was down for a group: it must walk, so it comes up first)
                if (!hasGoal) GoTo(home, Gait.Run);
                else if (agent.enabled && agent.isOnNavMesh && !agent.hasPath && !agent.pathPending) agent.SetDestination(destination);   // (its route was wiped under it: [TAIPATHLOST], seen on the way home in the tornado test; Regain gives up after 5 tries)
                return true;
            }
            hasGoal = false;
            if (Phase != Attack.Sink) { alert = 0f; SetPhase(Attack.Sink); Plugin.Log.LogInfo("[TATORNADO] it is home and sinks down the tunnel."); }
            return true;
        }
    }
}
