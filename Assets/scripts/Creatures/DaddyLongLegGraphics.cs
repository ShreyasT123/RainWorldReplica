using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public class DaddyLongLegsGraphics : MonoBehaviour
    {
        private DaddyLongLegs dll;
        private RWLifeBar lifeBar;

        private Transform[] coreTrs;
        private Transform[] subCystTrs;
        private Transform[] crossA;
        private Transform[] crossB;
        private SpriteRenderer[] crossASR;
        private SpriteRenderer[] crossBSR;

        private Mesh[] tentacleMeshes;
        private Vector3[][] tentVerts;
        private Color[][] tentColors;
        private Vector2[][] tentTangents;
        private Vector2[][] tentNormals;
        private float[][] nodeWidthJitter;
        private Material tentacleMat;

        // Double-circle leg pustules: outer dark ring + inner lighter glowing core
        private struct CystBump
        {
            public Transform outerTr;
            public SpriteRenderer outerSR;
            public Transform innerTr;
            public SpriteRenderer innerSR;
            public int nodeIdx;
            public float size;
            public float phase;
            public Vector2 offset;
            public bool bright;
        }
        private CystBump[,] tentCysts;
        private const int CystsPerTentacle = 18;

        private struct SoundParticle
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector2 pos, lastPos, vel;
            public float life, maxLife;
        }
        private SoundParticle[] particles;
        private int particleCursor;

        private readonly List<Texture2D> createdTextures = new List<Texture2D>();
        private readonly List<Sprite> createdSprites = new List<Sprite>();

        private readonly Color coreBlack = new Color(0.015f, 0.018f, 0.032f, 1f);
        private readonly Color tentDark = new Color(0.02f, 0.024f, 0.065f, 1f);
        private readonly Color rotDarkBlue = new Color(0.04f, 0.12f, 0.58f, 1f);
        private readonly Color rotBlue = new Color(0.08f, 0.28f, 1.0f, 1f);
        private readonly Color rotBrightBlue = new Color(0.22f, 0.55f, 1.0f, 1f);

        private float pulsePhase;
        private Vector2[] subCystLocalOffsets;
        private float[] subCystSizes;
        private float[] subCystAspects;
        private float[] subCystPhases;
        private float[] subCystSpeeds;

        public void Init(DaddyLongLegs dll)
        {
            this.dll = dll;
            lifeBar = gameObject.AddComponent<RWLifeBar>();
            lifeBar.Init(dll);
            CreateGraphics();
        }

        private void OnDestroy()
        {
            if (tentacleMat != null) Destroy(tentacleMat);
            if (tentacleMeshes != null)
                for (int i = 0; i < tentacleMeshes.Length; i++)
                    if (tentacleMeshes[i] != null) Destroy(tentacleMeshes[i]);
            foreach (Sprite s in createdSprites) if (s != null) Destroy(s);
            foreach (Texture2D t in createdTextures) if (t != null) Destroy(t);
        }

        public void Reset()
        {
            pulsePhase = 0f;
            if (particles != null)
                for (int i = 0; i < particles.Length; i++) particles[i].life = 0f;
        }

        public void UpdateTick()
        {
            pulsePhase += 0.12f;

            if (dll.soundParticleTrigger)
            {
                dll.soundParticleTrigger = false;
                for (int i = 0; i < 10; i++)
                {
                    float spread = Random.Range(-0.6f, 0.6f);
                    float ang = Mathf.Atan2(dll.soundParticleDir.y, dll.soundParticleDir.x) + spread;
                    float spd = Random.Range(2.8f, 6.2f);
                    Vector2 origin = dll.MainCore.pos + new Vector2(Random.Range(-12f, 12f), Random.Range(-12f, 12f));
                    SpawnSoundParticle(origin, new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * spd);
                }
            }

            for (int i = 0; i < particles.Length; i++)
            {
                if (particles[i].life > 0f)
                {
                    particles[i].lastPos = particles[i].pos;
                    particles[i].pos += particles[i].vel;
                    particles[i].vel *= 0.90f;
                    particles[i].life -= 1f;
                }
            }
        }

        public void DrawSprites(float timeStacker)
        {
            if (lifeBar != null) lifeBar.DrawBar();
            bool deaf = dll.deafTimer > 0;
            float alertGlow = dll.alertFlare;
            Color xCol = deaf
                ? new Color(0.04f, 0.08f, 0.25f, 1f)
                : Color.Lerp(rotBlue, rotBrightBlue, alertGlow * 0.7f + Mathf.Sin(pulsePhase) * 0.15f);

            // Dynamically sized core nodes (3 to 8)
            for (int i = 0; i < dll.cores.Length; i++)
            {
                BodyChunk c = dll.cores[i];
                Vector2 p = Vector2.Lerp(c.lastPos, c.pos, timeStacker);
                float breath = Mathf.Sin(pulsePhase + i * 1.3f) * (1.1f * dll.sizeScale);
                float d = c.rad * 2.15f + breath;

                coreTrs[i].position = new Vector3(p.x, p.y, -0.88f - i * 0.01f);
                coreTrs[i].localScale = new Vector3(d, d, 1f);

                float xSize = c.rad * (deaf ? 0.55f : (1.28f + alertGlow * 0.22f));
                float xThick = deaf ? 0.8f : (i == 0 ? 2.4f : 1.7f);
                float xAngle = i * 27f + Mathf.Sin(pulsePhase * 0.25f + i) * 6f;

                crossA[i].position = new Vector3(p.x, p.y, -0.96f);
                crossA[i].rotation = Quaternion.Euler(0f, 0f, xAngle + 45f);
                crossA[i].localScale = new Vector3(xThick, xSize, 1f);
                crossASR[i].color = xCol;

                crossB[i].position = new Vector3(p.x, p.y, -0.96f);
                crossB[i].rotation = Quaternion.Euler(0f, 0f, xAngle - 45f);
                crossB[i].localScale = new Vector3(xThick, xSize, 1f);
                crossBSR[i].color = xCol;
                crossBSR[i].enabled = !deaf;
            }

            // Organic wobbly sub-cysts clustered across the irregular torso
            for (int k = 0; k < subCystTrs.Length; k++)
            {
                int cIdx = k % dll.cores.Length;
                Vector2 p = Vector2.Lerp(dll.cores[cIdx].lastPos, dll.cores[cIdx].pos, timeStacker) + subCystLocalOffsets[k];
                float deformPulse = 1f + Mathf.Sin(pulsePhase * subCystSpeeds[k] + subCystPhases[k]) * 0.16f;
                float s = subCystSizes[k] * deformPulse;
                subCystTrs[k].position = new Vector3(p.x, p.y, -0.87f);
                subCystTrs[k].localScale = new Vector3(s, s * subCystAspects[k], 1f);
            }

            // Thinner tentacles with elastic stretch-thinning and end-flaring profile
            for (int t = 0; t < dll.tentacles.Length; t++)
            {
                DLLTentacle tent = dll.tentacles[t];
                int nCount = tent.nodes.Length;
                if (nCount < 2) continue;

                bool stunned = tent.stunTimer > 0;
                bool grabbing = tent.mode == TentacleMode.PullPrey || tent.mode == TentacleMode.ReachPrey;
                Color tipCol = stunned ? new Color(0.04f, 0.06f, 0.16f, 1f) : (grabbing ? rotBrightBlue : rotBlue);

                float stretchThin = Mathf.Sqrt(tent.baseSegLen / Mathf.Max(0.1f, tent.currentSegLen));
                float legWidthScale = tent.thicknessScale * Mathf.Clamp(stretchThin, 0.58f, 1.20f) * dll.sizeScale;

                Vector2[] tangents = tentTangents[t];
                Vector2[] normals = tentNormals[t];
                float[] wJitter = nodeWidthJitter[t];

                for (int n = 0; n < nCount; n++)
                {
                    Vector2 np = Vector2.Lerp(tent.nodes[n].lastPos, tent.nodes[n].pos, timeStacker);
                    Vector2 tang = (n == 0)
                        ? (tent.nodes[1].pos - tent.nodes[0].pos)
                        : (n == nCount - 1 ? (tent.nodes[n].pos - tent.nodes[n - 1].pos) : (tent.nodes[n + 1].pos - tent.nodes[n - 1].pos));
                    if (tang.sqrMagnitude < 0.0001f) tang = Vector2.right;
                    tang.Normalize();
                    Vector2 perp = new Vector2(-tang.y, tang.x);

                    tangents[n] = tang;
                    normals[n] = perp;

                    // Slender middle section (5.0 -> 1.75) flaring out slightly at the tip (up to 2.4) to anchor the cyst cluster
                    float frac = (float)n / (nCount - 1);
                    float baseHW = frac < 0.82f
                        ? Mathf.Lerp(5.0f, 1.75f, frac / 0.82f)
                        : Mathf.Lerp(1.75f, 2.45f, (frac - 0.82f) / 0.18f);

                    float halfWidth = baseHW * legWidthScale * wJitter[n];
                    tentVerts[t][n * 2] = np + perp * halfWidth;
                    tentVerts[t][n * 2 + 1] = np - perp * halfWidth;

                    Color segCol = Color.Lerp(tentDark, tipCol, Mathf.Pow(frac, 2.6f) * 0.72f);
                    tentColors[t][n * 2] = segCol;
                    tentColors[t][n * 2 + 1] = segCol;
                }

                tentacleMeshes[t].vertices = tentVerts[t];
                tentacleMeshes[t].colors = tentColors[t];
                tentacleMeshes[t].RecalculateBounds();

                // Double-circle leg pustules: outer dark ring + inner lighter glowing core, heavily clustered near the tips
                for (int b = 0; b < CystsPerTentacle; b++)
                {
                    CystBump cb = tentCysts[t, b];
                    int nIdx = Mathf.Clamp(cb.nodeIdx, 0, nCount - 1);
                    Vector2 nodeP = Vector2.Lerp(tent.nodes[nIdx].lastPos, tent.nodes[nIdx].pos, timeStacker);
                    Vector2 bp = nodeP + tangents[nIdx] * cb.offset.x + normals[nIdx] * cb.offset.y;

                    float glowPulse = 1f + Mathf.Sin(pulsePhase * 1.4f + cb.phase) * 0.18f;
                    cb.outerTr.position = new Vector3(bp.x, bp.y, -0.84f);
                    cb.outerTr.localScale = new Vector3(cb.size * glowPulse, cb.size * glowPulse * 0.94f, 1f);

                    Color outerCol = stunned ? new Color(0.04f, 0.06f, 0.16f, 1f) : rotDarkBlue;
                    Color innerCol = stunned ? new Color(0.06f, 0.09f, 0.24f, 1f)
                                             : (cb.bright ? (grabbing ? Color.white : rotBrightBlue) : rotBlue);

                    cb.outerSR.color = outerCol;
                    cb.innerSR.color = innerCol;
                }
            }

            for (int i = 0; i < particles.Length; i++)
            {
                if (particles[i].life > 0f)
                {
                    float frac = particles[i].life / particles[i].maxLife;
                    Vector2 pp = Vector2.Lerp(particles[i].lastPos, particles[i].pos, timeStacker);
                    particles[i].tr.gameObject.SetActive(true);
                    particles[i].tr.position = new Vector3(pp.x, pp.y, -1.1f);
                    float s = Mathf.Lerp(1.8f, 6.2f, frac);
                    particles[i].tr.localScale = new Vector3(s, s, 1f);
                    particles[i].sr.color = new Color(0.22f, 0.58f, 1.0f, frac);
                }
                else
                {
                    particles[i].tr.gameObject.SetActive(false);
                }
            }
        }

        private void SpawnSoundParticle(Vector2 pos, Vector2 vel)
        {
            particles[particleCursor].pos = pos;
            particles[particleCursor].lastPos = pos;
            particles[particleCursor].vel = vel;
            particles[particleCursor].life = particles[particleCursor].maxLife;
            particleCursor = (particleCursor + 1) % particles.Length;
        }

        private void CreateGraphics()
        {
            // Organic multi-harmonic wobbly circle sprites (no perfect circles anywhere)
            Sprite coreIrreg = CreateIrregularBlobSprite(48, 1, 0.11f);
            Sprite cystOuterIrreg = CreateIrregularBlobSprite(32, 7, 0.12f);
            Sprite cystInnerIrreg = CreateIrregularBlobSprite(24, 13, 0.09f);
            Sprite blade = CreateBladeSprite(32);

            int cCount = dll.cores.Length;
            coreTrs = new Transform[cCount];
            crossA = new Transform[cCount];
            crossB = new Transform[cCount];
            crossASR = new SpriteRenderer[cCount];
            crossBSR = new SpriteRenderer[cCount];

            for (int i = 0; i < cCount; i++)
            {
                coreTrs[i] = MakePart("DLLCore" + i, coreIrreg, coreBlack, 2, out _);
                crossA[i] = MakePart("DLLCrossA" + i, blade, rotBlue, 3, out crossASR[i]);
                crossB[i] = MakePart("DLLCrossB" + i, blade, rotBlue, 3, out crossBSR[i]);
            }

            // Torso sub-cysts scale with core count and creature size
            int subCount = Mathf.Clamp(Mathf.RoundToInt(cCount * 2.8f), 8, 22);
            subCystTrs = new Transform[subCount];
            subCystLocalOffsets = new Vector2[subCount];
            subCystSizes = new float[subCount];
            subCystAspects = new float[subCount];
            subCystPhases = new float[subCount];
            subCystSpeeds = new float[subCount];
            for (int k = 0; k < subCount; k++)
            {
                subCystTrs[k] = MakePart("DLLSubCyst" + k, coreIrreg, coreBlack, 2, out _);
                subCystLocalOffsets[k] = new Vector2(Random.Range(-20f, 20f), Random.Range(-20f, 20f)) * dll.sizeScale;
                subCystSizes[k] = Random.Range(10f, 26f) * dll.sizeScale;
                subCystAspects[k] = Random.Range(0.82f, 1.18f);
                subCystPhases[k] = Random.Range(0f, Mathf.PI * 2f);
                subCystSpeeds[k] = Random.Range(1.1f, 2.0f);
            }

            tentacleMat = new Material(Shader.Find("Sprites/Default"));
            tentacleMat.color = Color.white;

            int tCount = dll.tentacles.Length;
            tentacleMeshes = new Mesh[tCount];
            tentVerts = new Vector3[tCount][];
            tentColors = new Color[tCount][];
            tentTangents = new Vector2[tCount][];
            tentNormals = new Vector2[tCount][];
            nodeWidthJitter = new float[tCount][];
            tentCysts = new CystBump[tCount, CystsPerTentacle];

            for (int t = 0; t < tCount; t++)
            {
                int nCount = dll.tentacles[t].nodes.Length;
                tentTangents[t] = new Vector2[nCount];
                tentNormals[t] = new Vector2[nCount];
                nodeWidthJitter[t] = new float[nCount];
                for (int n = 0; n < nCount; n++)
                    nodeWidthJitter[t][n] = Random.Range(0.80f, 1.22f);

                GameObject go = new GameObject("DLLTentacle" + t);
                go.transform.SetParent(transform);
                go.transform.position = new Vector3(0f, 0f, -0.82f);

                MeshFilter mf = go.AddComponent<MeshFilter>();
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = tentacleMat;
                mr.sortingOrder = 0;

                Mesh m = new Mesh();
                m.MarkDynamic();
                tentVerts[t] = new Vector3[nCount * 2];
                tentColors[t] = new Color[nCount * 2];
                int[] tris = new int[(nCount - 1) * 6];
                int idx = 0;
                for (int n = 0; n < nCount - 1; n++)
                {
                    int b = n * 2;
                    tris[idx++] = b; tris[idx++] = b + 2; tris[idx++] = b + 1;
                    tris[idx++] = b + 1; tris[idx++] = b + 2; tris[idx++] = b + 3;
                }
                m.vertices = tentVerts[t];
                m.colors = tentColors[t];
                m.triangles = tris;
                mf.sharedMesh = m;
                tentacleMeshes[t] = m;

                float tScale = dll.tentacles[t].thicknessScale;

                // Create double-circle cysts, heavily clustered at the outer ends
                for (int b = 0; b < CystsPerTentacle; b++)
                {
                    // ~80% clustered on the outer 32% of the leg, 20% scattered along mid-body
                    bool isTipCluster = Random.value < 0.80f;
                    int nodeIdx;
                    if (isTipCluster)
                        nodeIdx = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(nCount * 0.68f, nCount - 1f, Mathf.Pow(Random.value, 0.75f))), 0, nCount - 1);
                    else
                        nodeIdx = Mathf.Clamp(Mathf.RoundToInt(Random.Range(nCount * 0.18f, nCount * 0.68f)), 0, nCount - 1);

                    // Tip clusters are much larger swollen nodules
                    float unevenSize = (isTipCluster ? Random.Range(8.5f, 16.5f) : Random.Range(3.2f, 6.5f)) * dll.sizeScale;
                    Vector2 off = new Vector2(Random.Range(-4.5f, 4.5f), Random.Range(-3.8f, 3.8f) * tScale) * dll.sizeScale;

                    // Outer darker circle
                    Transform outerTr = MakePart($"DLLCyst_O_{t}_{b}", cystOuterIrreg, rotDarkBlue, 1, out SpriteRenderer outerSR);

                    // Inner lighter circle (child of outer, automatically scales and tracks)
                    GameObject inGo = new GameObject($"DLLCyst_I_{t}_{b}");
                    inGo.transform.SetParent(outerTr);
                    inGo.transform.localPosition = new Vector3(0f, 0f, -0.01f);
                    inGo.transform.localScale = Vector3.one * Random.Range(0.48f, 0.58f);
                    SpriteRenderer inSR = inGo.AddComponent<SpriteRenderer>();
                    inSR.sprite = cystInnerIrreg;
                    inSR.color = rotBrightBlue;
                    inSR.sortingOrder = 2;

                    tentCysts[t, b] = new CystBump
                    {
                        outerTr = outerTr,
                        outerSR = outerSR,
                        innerTr = inGo.transform,
                        innerSR = inSR,
                        nodeIdx = nodeIdx,
                        size = unevenSize,
                        phase = Random.Range(0f, Mathf.PI * 2f),
                        offset = off,
                        bright = Random.value > 0.35f
                    };
                }
            }

            particles = new SoundParticle[36];
            for (int i = 0; i < particles.Length; i++)
            {
                Transform tr = MakePart("DLLSoundP" + i, coreIrreg, rotBrightBlue, 4, out SpriteRenderer sr);
                particles[i] = new SoundParticle { tr = tr, sr = sr, life = 0f, maxLife = 18f };
                tr.gameObject.SetActive(false);
            }
        }

        private Transform MakePart(string n, Sprite s, Color c, int sortOrder, out SpriteRenderer sr)
        {
            GameObject go = new GameObject(n);
            go.transform.SetParent(transform);
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.color = c;
            sr.sortingOrder = sortOrder;
            return go.transform;
        }

        private Sprite RegisterSprite(Texture2D tex)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply();
            createdTextures.Add(tex);
            Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
            createdSprites.Add(s);
            return s;
        }

        // Procedural multi-harmonic irregular blob (guarantees zero perfect circles)
        private Sprite CreateIrregularBlobSprite(int size, int seed, float wobbleStrength = 0.10f)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.44f;
            float c = size * 0.5f;
            float aa = 1.35f;

            for (int y = 0; y < size; y++)
            {
                float dy = y + 0.5f - c;
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float ang = Mathf.Atan2(dy, dx);
                    float wobble = Mathf.Sin(ang * 3f + seed) * 0.07f
                                 + Mathf.Cos(ang * 5f - seed * 1.4f) * 0.05f
                                 + Mathf.Sin(ang * 7f + seed * 2.1f) * 0.03f;

                    float edge = r * (1f + wobble * (wobbleStrength / 0.10f));
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((edge - d) / aa);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
            }
            return RegisterSprite(tex);
        }

        private Sprite CreateBladeSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float aa = 1.5f / size;
            for (int y = 0; y < size; y++)
            {
                float ny = Mathf.Abs((y + 0.5f) / size - 0.5f) * 2f;
                float halfW = Mathf.Lerp(0.45f, 0.08f, ny);
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((x + 0.5f) / size - 0.5f);
                    float d = Mathf.Max(nx - halfW, ny - 1f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(0.5f - d / aa)));
                }
            }
            return RegisterSprite(tex);
        }
    }
}
