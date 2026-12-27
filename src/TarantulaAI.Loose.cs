using UnityEngine;

namespace SpiderCocoon
{
    // Each hit while it carries someone loosens its hold where the crew can see it: the victim slides further out of its mouth
    // (Militus, 25 Dec 2026: teach through the spiders). Three hits still free them: only the look changes. HitEnemy runs on
    // every game, so each counts for itself and nothing is sent. Log tag [TAILOOSE].
    public partial class TarantulaAI
    {
        internal static Vector3 LooseStep = new Vector3(0f, -0.03f, 0.14f);   // model units further out for each hit
        internal static int LooseMost = 2;                                   // (the third hit lets go)
        private const float LooseSpeed = 1.2f;                               // hits' worth of slide a second
        private int looseHits;
        private float looseW;

        private void LooseHit()
        {
            if (carriedId == Nobody || looseHits >= LooseMost) return;
            looseHits++;
            Plugin.Log.LogInfo("[TAILOOSE] hit " + looseHits + " while carrying player " + carriedId + ": they slide out.");
        }

        // Every game, after CarryBody has put the mouth point in its place for this frame.
        private void LooseSlide(float dt)
        {
            if (carriedId == Nobody || isEnemyDead || mouth == null) { looseHits = 0; looseW = 0f; return; }
            looseW = Mathf.MoveTowards(looseW, looseHits, LooseSpeed * dt);
            mouth.localPosition += LooseStep * (looseW * (1f - guideW));   // (not as their head goes into its mouth)
        }
    }
}
