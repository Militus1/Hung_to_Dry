// The web parachute. When the jumping spider has to get off a player high up (riding someone on a jetpack), it does not drop like a
// stone: it pushes off, weaves a little silk canopy over itself and drifts down on it, swaying, and lets it go on landing. The flight is
// an ordinary hop (Mood.Hop) whose arc is negative: that marks it as a parachute on every game, so nothing new is sent. The canopy is
// the bunker spider's own web material on a small dome, with silk lines down to the jumper; each game draws its own.
using UnityEngine;

namespace SpiderCocoon
{
    public partial class JumpingSpiderAI
    {
        // tuning, live with the kit: 'set JumpingSpiderAI.ChuteSink 3'
        internal static float ChuteMinDrop = 6f;     // a drop at least this far gets the parachute (metres)
        internal static float ChuteSink = 4f;        // how fast it comes down under it (metres a second)
        internal static float ChuteOut = 0.6f;       // the push off before the canopy opens (seconds)
        internal static float ChuteSize = 1.2f;      // canopy radius (metres)
        internal static float ChuteHigh = 1.5f;      // canopy top above the body (metres)
        internal static float ChuteTile = 1f;        // how many times the web picture repeats across it

        private GameObject chute; private LineRenderer[] chuteLines; private float chuteOpen;

        private bool Chuting { get { return mood == Mood.Hop && leapArc < 0f; } }   // a hop with a negative arc is a parachute (see the top of this file)

        // host, from StartExit: a long way down becomes a parachute ride
        private bool MaybeChute(Vector3 from, Vector3 to)
        {
            float drop = from.y - to.y;
            if (drop < ChuteMinDrop) return false;
            float flat = Vector3.Distance(new Vector3(from.x, 0f, from.z), new Vector3(to.x, 0f, to.z));
            float dur = ChuteOut + Mathf.Max(drop / ChuteSink, flat / 5f);
            ignored = victim; ignoreSince = Time.time; watching = null;
            leapFrom = from; leapTo = to; leapArc = -1f; hopping = true;
            leapDur = Mathf.Min(dur, 40f) * (JumpSpeed > 0f ? JumpSpeed : 1f);   // (SetMood speeds every flight up by JumpSpeed: not this one)
            SetMood(Mood.Hop);
            Plugin.Dbg("Jumping Spider: weaves a web parachute and floats down " + drop.ToString("0") + " m.");
            return true;
        }

        // where it is, t (0-1) of the way: a short push off away from the player, then a steady drift down with a sway
        private Vector3 ChuteAt(float t)
        {
            float total = Mathf.Max(leapDur, 0.1f), outT = Mathf.Min(ChuteOut / total, 0.5f);
            Vector3 away = leapTo - leapFrom; away.y = 0f; away = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
            Vector3 open = leapFrom + away * 1.5f + Vector3.up * 0.3f;
            if (t < outT) { float u = t / outT; return Vector3.Lerp(leapFrom, open, u) + Vector3.up * Mathf.Sin(Mathf.PI * u) * 0.6f; }
            float k = (t - outT) / (1f - outT), secs = (t - outT) * total;
            Vector3 p = new Vector3(Mathf.Lerp(open.x, leapTo.x, Mathf.SmoothStep(0f, 1f, k)), Mathf.Lerp(open.y, leapTo.y, k), Mathf.Lerp(open.z, leapTo.z, Mathf.SmoothStep(0f, 1f, k)));
            Vector3 side = Vector3.Cross(Vector3.up, away);
            float calm = Mathf.Clamp01((1f - k) * 6f);      // the sway settles just before it touches down
            return p + side * (Mathf.Sin(secs * 1.7f) * 0.35f * calm) + away * (Mathf.Sin(secs * 1.1f + 1f) * 0.15f * calm);
        }

        // every game, from LateUpdate: the canopy over it while it floats
        private void ChuteDraw()
        {
            bool two = RescueChuting;                                          // carrying a rescued player down (JumpingSpiderRescue.cs)
            bool on = !isEnemyDead && (two || (Chuting && Time.time - moodAt > ChuteOut * 0.8f));
            chuteOpen = Mathf.MoveTowards(chuteOpen, on ? 1f : 0f, Time.deltaTime * (on ? 3f : 6f));
            if (chuteOpen <= 0f) { if (chute != null) chute.SetActive(false); return; }
            if (chute == null && !MakeChute()) return;
            chute.SetActive(true);
            float secs = Time.time - moodAt;
            float big = two ? RescueCanopy : 1f;
            Vector3 body = transform.position + Vector3.up * 0.35f;
            Vector3 top = body + Vector3.up * (0.4f + ChuteHigh * big * chuteOpen);
            Vector3 tilt = new Vector3(Mathf.Sin(secs * 1.7f) * 8f, 0f, Mathf.Sin(secs * 1.1f + 1f) * 5f);   // swings a little with the sway
            chute.transform.SetPositionAndRotation(top, Quaternion.Euler(tilt) * Quaternion.Euler(0f, secs * 20f, 0f));
            float s = ChuteSize * big * Mathf.Lerp(0.15f, 1f, chuteOpen);
            chute.transform.localScale = new Vector3(s, s * Mathf.Lerp(0.4f, 1f, chuteOpen), s);
            for (int i = 0; i < chuteLines.Length; i++)
            {
                float a = i * Mathf.PI * 2f / chuteLines.Length;
                chuteLines[i].SetPosition(0, chute.transform.TransformPoint(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a))));
                chuteLines[i].SetPosition(1, body);
            }
        }

        private void ChuteGone() { if (chute != null) Destroy(chute); chute = null; chuteLines = null; }

        private static Material webMat, silkMat; private static bool webLooked; private static Mesh dome;

        private bool MakeChute()
        {
            if (!webLooked)
            {
                webLooked = true;
                EnemyType bt = BunkerSpiderType.Get();
                foreach (EnemyType t in bt != null ? new[] { bt } : Resources.FindObjectsOfTypeAll<EnemyType>())
                {
                    SandSpiderAI sp = t != null && t.enemyPrefab != null ? t.enemyPrefab.GetComponentInChildren<SandSpiderAI>() : null;
                    if (sp == null) continue;
                    Renderer r = sp.webTrapPrefab != null ? sp.webTrapPrefab.GetComponentInChildren<Renderer>(true) : null;
                    if (r != null) webMat = r.sharedMaterial;
                    LineRenderer l = sp.hangBodyPhysicsPrefab != null ? sp.hangBodyPhysicsPrefab.GetComponentInChildren<LineRenderer>(true) : null;
                    if (l != null) silkMat = l.sharedMaterial;
                    break;
                }
                // The bunker spider's web picture is one small sparse web (it hardly shows on a canopy): the canopy keeps its material
                // (so it is drawn the same way, see-through between the threads) with an orb web of its own painted in.
                if (webMat != null)
                {
                    Material m = new Material(webMat) { name = "JumperChuteWeb" }; Texture2D t = OrbWeb();
                    foreach (string n in new[] { "_BaseColorMap", "_MainTex", "_UnlitColorMap", "_EmissiveColorMap" })
                        if (m.HasProperty(n) && m.GetTexture(n) != null) { m.SetTexture(n, t); m.SetTextureScale(n, Vector2.one); m.SetTextureOffset(n, Vector2.zero); }
                    webMat = m;
                }
                Plugin.Dbg("Jumping Spider: parachute web " + (webMat != null ? webMat.name + " (" + webMat.shader.name + ")" : "NOT found") + ", silk " + (silkMat != null ? silkMat.name : "NOT found") + ".");
            }
            if (dome == null) dome = Dome();
            chute = new GameObject("JumperWebChute");
            chute.AddComponent<MeshFilter>().sharedMesh = dome;
            MeshRenderer mr = chute.AddComponent<MeshRenderer>();
            GameObject inner = new GameObject("layer"); inner.transform.SetParent(chute.transform, false);
            inner.transform.localScale = Vector3.one * 0.93f; inner.transform.localRotation = Quaternion.Euler(0f, 37f, 0f); inner.transform.localPosition = Vector3.down * 0.03f;
            inner.AddComponent<MeshFilter>().sharedMesh = dome;
            MeshRenderer mr2 = inner.AddComponent<MeshRenderer>(); mr2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (webMat != null) { mr.sharedMaterial = webMat; mr2.sharedMaterial = webMat; }
            else { Shader sh = Shader.Find("HDRP/Unlit"); if (sh == null) sh = Shader.Find("Sprites/Default"); mr.material = new Material(sh); mr.material.color = new Color(0.9f, 0.9f, 0.9f, 0.5f); mr2.sharedMaterial = mr.sharedMaterial; }
            chuteLines = new LineRenderer[8];
            for (int i = 0; i < chuteLines.Length; i++)
            {
                GameObject g = new GameObject("silk"); g.transform.SetParent(chute.transform, false);
                LineRenderer lr = g.AddComponent<LineRenderer>();
                lr.useWorldSpace = true; lr.positionCount = 2; lr.startWidth = 0.03f; lr.endWidth = 0.015f;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (silkMat != null) { lr.sharedMaterial = silkMat; WebSilk.Dress(lr, 0.05f, 0.03f); } else lr.material = mr.sharedMaterial;
                chuteLines[i] = lr;
            }
            return true;
        }

        // an orb web: spokes out from the middle, a spiral of threads sagging a little between them, a heavier rim; see-through between
        private static Texture2D OrbWeb()
        {
            const int N = 256; const int spokes = 16;
            Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "JumperOrbWeb", wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N - 0.5f, dy = (y + 0.5f) / N - 0.5f, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                    float seg = Mathf.PI * 2f / spokes, off = Mathf.Repeat(a, seg) - seg * 0.5f;          // angle from the middle of the gap
                    float spoke = Mathf.Abs(Mathf.Abs(off) - seg * 0.5f) * r * N;                       // pixels to the nearest spoke
                    float sag = 1f - 0.05f * Mathf.Cos(off / (seg * 0.5f) * Mathf.PI * 0.5f);            // rings dip between spokes
                    float rr = r / sag, ring = 99f;
                    if (rr > 0.06f && rr < 0.47f) { float k = (rr - 0.06f) / 0.034f; ring = Mathf.Abs(k - Mathf.Round(k)) * 0.034f * N; }
                    float rim = Mathf.Abs(rr - 0.48f) * N;
                    bool on = r < 0.5f && (spoke < 1.1f || ring < 0.8f || rim < 1.6f || r < 0.025f);
                    px[y * N + x] = on ? new Color32(236, 236, 228, 255) : new Color32(236, 236, 228, 0);
                }
            t.SetPixels32(px); t.Apply(true);
            return t;
        }

        // a shallow dome, radius 1, 0.45 high, seen from both sides, the web texture laid on it from above
        private static Mesh Dome()
        {
            const int seg = 16, rings = 4;
            var v = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var tri = new System.Collections.Generic.List<int>();
            v.Add(new Vector3(0f, 0.45f, 0f)); uv.Add(new Vector2(0.5f, 0.5f));
            for (int r = 1; r <= rings; r++)
            {
                float rr = (float)r / rings;
                for (int s = 0; s < seg; s++)
                {
                    float a = s * Mathf.PI * 2f / seg;
                    float wob = 1f - 0.06f * (r == rings ? Mathf.Abs(Mathf.Sin(a * seg / 2f)) : 0f);   // scalloped rim between the lines
                    Vector3 p = new Vector3(Mathf.Cos(a) * rr * wob, 0.45f * (1f - rr * rr), Mathf.Sin(a) * rr * wob);
                    v.Add(p); uv.Add(new Vector2(0.5f + p.x * 0.5f * ChuteTile, 0.5f + p.z * 0.5f * ChuteTile));
                }
            }
            for (int s = 0; s < seg; s++) { int a = 1 + s, b = 1 + (s + 1) % seg; tri.AddRange(new[] { 0, b, a }); }
            for (int r = 1; r < rings; r++)
                for (int s = 0; s < seg; s++)
                {
                    int a = 1 + (r - 1) * seg + s, b = 1 + (r - 1) * seg + (s + 1) % seg, c = a + seg, d = b + seg;
                    tri.AddRange(new[] { a, b, d, a, d, c });
                }
            int n = tri.Count; for (int i = 0; i < n; i += 3) tri.AddRange(new[] { tri[i], tri[i + 2], tri[i + 1] });   // the underside too
            Mesh m = new Mesh { name = "JumperWebChute" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
