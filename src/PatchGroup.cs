using System;

namespace SpiderCocoon
{
    // Features made of several patches that only work together. Each patch method checks its group's flag, which is set only once
    // every patch of the group is in, so a group that fails part way does nothing at all. Nothing is unpatched.
    internal static class PatchGroup
    {
        internal static bool Landmines, Turrets, Monsters, ProximityMines, ButlerKnife, NestBodies, DroneZap, ShipGun;

        internal static void Need(object target, string name)
        {
            if (target == null) throw new MissingMethodException(name + " was not found");
        }

        // runs the group's patching; returns what stopped it, or null when the group is now on
        internal static Exception Try(ref bool on, Action apply)
        {
            on = false;
            try { apply(); }
            catch (Exception e) { return e; }
            on = true;
            return null;
        }
    }
}
