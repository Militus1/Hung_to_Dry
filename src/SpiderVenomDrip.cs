// The sign a player can read (venom build-up): a full spider's fangs drip, a spent one's are dry. Two small drops at the
// spider's mouth point, which every skin keeps (the game holds bodies there). Each game draws its own.
using UnityEngine;

namespace SpiderCocoon
{
    internal sealed class SpiderVenomDrip : MonoBehaviour
    {
        private const float SeeMeters = 25f, DropSize = 0.045f, FangGap = 0.09f, FallMeters = 0.7f;
        // ForwardMeters: out from the mouth, the way the spider faces, so its own body does not hide the drops. Glow: share of
        // the venom's colour that shines on its own, so the drops are not black in the dark.
        private const float ForwardMeters = 0.2f, Glow = 0.25f;
        private const float SwellSeconds = 0.9f, FallSeconds = 0.38f, Cycle = SwellSeconds + FallSeconds;

        internal SandSpiderAI Spider;
        private static Material venom;
        private Transform[] drops;
        private bool wanted;
        private float nextCheck;

        internal bool Dripping => drops != null && drops[0].gameObject.activeSelf;

        private void Update()
        {
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + 0.25f;
                wanted = Wanted();
                if (drops == null) { if (wanted) Make(); }
                else if (Dripping != wanted)
                    foreach (Transform d in drops) d.gameObject.SetActive(wanted);
            }
            if (!wanted || drops == null || Spider.mouthTarget == null) return;
            Vector3 face = Spider.meshContainer != null ? Spider.meshContainer.forward : Spider.transform.forward;
            Vector3 mouth = Spider.mouthTarget.position + face * (ForwardMeters * Spider.transform.localScale.x);
            Vector3 side = Spider.meshContainer != null ? Spider.meshContainer.right : Spider.transform.right;
            for (int i = 0; i < drops.Length; i++)
            {
                float t = (Time.time + i * Cycle * 0.5f) % Cycle;   // the two fangs take turns
                float fall = Mathf.Clamp01((t - SwellSeconds) / FallSeconds);
                drops[i].position = mouth + side * (i == 0 ? -FangGap : FangGap) + Vector3.down * (FallMeters * fall * fall);
                float size = DropSize * Mathf.Lerp(0.3f, 1f, t / SwellSeconds);
                drops[i].localScale = new Vector3(size, size * (fall > 0f ? 1.8f : 1.3f), size);
            }
        }

        private bool Wanted()
        {
            if (!SpiderVenomStore.BuildsUp || Spider == null || Spider.isEnemyDead || Spider.mouthTarget == null) return false;
            var me = GameNetworkManager.Instance != null ? GameNetworkManager.Instance.localPlayerController : null;
            if (me == null || me.gameplayCamera == null) return false;
            Camera spectating = me.isPlayerDead ? StartOfRound.Instance.spectateCamera : null;
            Camera eye = spectating != null ? spectating : me.gameplayCamera;
            if ((eye.transform.position - Spider.mouthTarget.position).sqrMagnitude > SeeMeters * SeeMeters) return false;
            // a waiting spider that has faded out must not be given away by its drops
            return SpiderVenomStore.Applies(Spider) && !SpiderVenomStore.Spent(Spider) && SpiderFadePatch.OpacityOf(Spider) > 0.6f;
        }

        private void Make()
        {
            if (venom == null)
            {
                Shader lit = Shader.Find("HDRP/Lit");
                if (lit == null) return;
                venom = new Material(lit) { name = "HungToDry_Venom" };
                Color c = new Color(0.55f, 0.75f, 0.12f, 1f);
                venom.SetColor("_BaseColor", c); venom.SetColor("_UnlitColor", c);
                venom.SetFloat("_Smoothness", 0.9f);
                // exposure weight 0: the same faint brightness on screen in a dark room as in daylight
                venom.SetColor("_EmissiveColor", c * Glow);
                venom.SetFloat("_EmissiveExposureWeight", 0f);
            }
            drops = new Transform[2];
            for (int i = 0; i < drops.Length; i++)
            {
                GameObject g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                g.name = "HungToDry_VenomDrop";
                Destroy(g.GetComponent<Collider>());
                g.GetComponent<Renderer>().sharedMaterial = venom;
                g.transform.SetParent(transform, true);
                drops[i] = g.transform;
            }
        }
    }
}
