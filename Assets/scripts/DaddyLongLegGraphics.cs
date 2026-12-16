using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public class DaddyLongLegsGraphics : MonoBehaviour
    {
        private DaddyLongLegs dll;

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

        private struct CystBump
        {
            public Transform tr;
            public SpriteRenderer sr;
            public int nodeIdx;
            public float size;
            public float phase;
            public Vector2 offset;
            public bool bright;
        }
        private CystBump[,] tentCysts;
        private const int CystsPerTentacle = 14;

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
            bool deaf = dll.deafTimer > 0;
            float alertGlow = dll.alertFlare;
            Color xCol = deaf
                ? new Color(0.04f, 0.08f, 0.25f, 1f)
                : Color.Lerp(rotBlue, rotBrightBlue, alertGlow * 0.7f + Mathf.Sin(pulsePhase) * 0.15f);

            // Asymmetric, unevenly sized main cores
            for (int i = 0; i < dll.cores.Length; i++)
            {
                BodyChunk c = dll.cores[i];
                Vector2 p = Vector2.Lerp(c.lastPos, c.pos, timeStacker);
                float breath = Mathf.Sin(pulsePhase + i * 1.3f) * 1.1f;
                float d = c.rad * 2.15f + breath;

                coreTrs[i].position = new Vector3(p.x, p.y, -0.88f - i * 0.01f);
                coreTrs[i].localScale = new Vector3(d, d, 1f);

                float xSize = c.rad * (deaf ? 0.55f : (1.28f + alertGlow * 0.22f));
                float xThick = deaf ? 0.8f : (i == 0 ? 2.3f : 1.7f);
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

            // Smoothly pulsing organic sub-cysts across the core mass (no per-frame random jitter)
            for (int k = 0; k < subCystTrs.Length; k++)
            {
                int cIdx = k % dll.cores.Length;
                Vector2 p = Vector2.Lerp(dll.cores[cIdx].lastPos, dll.cores[cIdx].pos, timeStacker) + subCystLocalOffsets[k];
                float deformPulse = 1f + Mathf.Sin(pulsePhase * subCystSpeeds[k] + subCystPhases[k]) * 0.16f;
                float s = subCystSizes[k] * deformPulse;
                subCystTrs[k].position = new Vector3(p.x, p.y, -0.87f);
                subCystTrs[k].localScale = new Vector3(s, s * subCystAspects[k], 1f);
            }

            // Thinner, stretch-reactive tentacles with per-node organic thickness randomness
            for (int t = 0; t < dll.tentacles.Length; t++)
            {
                DLLTentacle tent = dll.tentacles[t];
                int nCount = tent.nodes.Length;
                if (nCount < 2) continue;

                bool stunned = tent.stunTimer > 0;
                bool grabbing = tent.mode == TentacleMode.PullPrey || tent.mode == TentacleMode.ReachPrey;
                Color tipCol = stunned ? new Color(0.04f, 0.06f, 0.16f, 1f) : (grabbing ? rotBrightBlue : rotBlue);

                // Rubber-like elastic thinning as the leg stretches outward
                float stretchThin = Mathf.Sqrt(tent.baseSegLen / Mathf.Max(0.1f, tent.currentSegLen));
                float legWidthScale = tent.thicknessScale * Mathf.Clamp(stretchThin, 0.58f, 1.20f);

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

                    // Thinner tapered profile (5.0 -> 1.75 base * per-tentacle & per-node randomness)
                    float frac = (float)n / (nCount - 1);
                    float halfWidth = Mathf.Lerp(5.0f, 1.75f, frac) * legWidthScale * wJitter[n];
                    tentVerts[t][n * 2] = np + perp * halfWidth;
                    tentVerts[t][n * 2 + 1] = np - perp * halfWidth;

                    Color segCol = Color.Lerp(tentDark, tipCol, Mathf.Pow(frac, 2.6f) * 0.72f);
                    tentColors[t][n * 2] = segCol;
                    tentColors[t][n * 2 + 1] = segCol;
                }

                tentacleMeshes[t].vertices = tentVerts[t];
                tentacleMeshes[t].colors = tentColors[t];
                tentacleMeshes[t].RecalculateBounds();

                // Asynchronous randomized cyst bumps clustered along the tentacles
                for (int b = 0; b < CystsPerTentacle; b++)
                {
                    CystBump cb = tentCysts[t, b];
                    int nIdx = Mathf.Clamp(cb.nodeIdx, 0, nCount - 1);
                    Vector2 nodeP = Vector2.Lerp(tent.nodes[nIdx].lastPos, tent.nodes[nIdx].pos, timeStacker);
                    Vector2 bp = nodeP + tangents[nIdx] * cb.offset.x + normals[nIdx] * cb.offset.y;

                    float glowPulse = 1f + Mathf.Sin(pulsePhase * 1.4f + cb.phase) * 0.18f;
                    cb.tr.position = new Vector3(bp.x, bp.y, -0.84f);
                    cb.tr.localScale = new Vector3(cb.size * glowPulse, cb.size * glowPulse * 0.92f, 1f);
                    cb.sr.color = stunned
                        ? new Color(0.05f, 0.08f, 0.22f, 1f)
                        : (cb.bright ? (grabbing ? rotBrightBlue : rotBlue) : rotDarkBlue);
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
            Sprite circle = CreateCircleSprite(48);
            Sprite blade = CreateBladeSprite(32);

            coreTrs = new Transform[dll.cores.Length];
            crossA = new Transform[dll.cores.Length];
            crossB = new Transform[dll.cores.Length];
            crossASR = new SpriteRenderer[dll.cores.Length];
            crossBSR = new SpriteRenderer[dll.cores.Length];

            for (int i = 0; i < dll.cores.Length; i++)
            {
                coreTrs[i] = MakePart("DLLCore" + i, circle, coreBlack, 2, out _);
                crossA[i] = MakePart("DLLCrossA" + i, blade, rotBlue, 3, out crossASR[i]);
                crossB[i] = MakePart("DLLCrossB" + i, blade, rotBlue, 3, out crossBSR[i]);
            }

            int subCount = 12;
            subCystTrs = new Transform[subCount];
            subCystLocalOffsets = new Vector2[subCount];
            subCystSizes = new float[subCount];
            subCystAspects = new float[subCount];
            subCystPhases = new float[subCount];
            subCystSpeeds = new float[subCount];
            for (int k = 0; k < subCount; k++)
            {
                subCystTrs[k] = MakePart("DLLSubCyst" + k, circle, coreBlack, 2, out _);
                subCystLocalOffsets[k] = new Vector2(Random.Range(-18f, 18f), Random.Range(-18f, 18f));
                subCystSizes[k] = Random.Range(12f, 25f);
                subCystAspects[k] = Random.Range(0.84f, 1.16f);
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
                    nodeWidthJitter[t][n] = Random.Range(0.78f, 1.24f);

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
                for (int b = 0; b < CystsPerTentacle; b++)
                {
                    Transform tr = MakePart($"DLLCyst_{t}_{b}", circle, rotBlue, 1, out SpriteRenderer sr);
                    Vector2 off = new Vector2(Random.Range(-4.2f, 4.2f), Random.Range(-3.6f, 3.6f) * tScale);
                    int nodeIdx = Mathf.Clamp(Mathf.RoundToInt(Random.Range(1.5f, nCount - 1f)), 0, nCount - 1);
                    float unevenSize = Random.Range(2.8f, 8.2f) * Mathf.Lerp(0.85f, 1.15f, tScale);
                    tentCysts[t, b] = new CystBump
                    {
                        tr = tr,
                        sr = sr,
                        nodeIdx = nodeIdx,
                        size = unevenSize,
                        phase = Random.Range(0f, Mathf.PI * 2f),
                        offset = off,
                        bright = Random.value > 0.38f
                    };
                }
            }

            particles = new SoundParticle[36];
            for (int i = 0; i < particles.Length; i++)
            {
                Transform tr = MakePart("DLLSoundP" + i, circle, rotBrightBlue, 4, out SpriteRenderer sr);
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
            tex.Apply();
            createdTextures.Add(tex);
            Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
            createdSprites.Add(s);
            return s;
        }

        private Sprite CreateCircleSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((r - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r))) * 0.9f)));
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