using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public class LizardGraphics : MonoBehaviour
    {
        // ------------------------------------------------------------------ Proportions
        public const float TorsoLength = 50f;
        public const float HeadLength = TorsoLength * 0.76f;
        public const float TailLength = TorsoLength * 1.67f;
        public const float BaseHeadHeight = 20.0f;

        public const float VisualScale = 1.25f;
        private const float VisTorsoLength = TorsoLength * VisualScale;
        private const float VisHeadLength = HeadLength * VisualScale;
        private const float VisTailLength = TailLength * VisualScale;
        private const float TailTipLength = 3.2f * VisualScale;

        // Head (4:1 Upper/Lower, flush jaw alignment)
        private const float HeadHeight = BaseHeadHeight * VisualScale;
        private const float UpperHeadHeight = HeadHeight * (4f / 5f);
        private const float LowerHeadHeight = HeadHeight * (1f / 5f);
        private const float HeadRearOverhang = 0.08f;
        private const float JawHingeFraction = 0.10f;
        private const float RearAnchor = HeadRearOverhang + JawHingeFraction;

        private const float FrontTopRadius = 6.8f * VisualScale;
        private const float MouthCornerRadius = 1.0f * VisualScale;
        private const float FrontBottomRadius = LowerHeadHeight * 0.25f;
        private const float RearTopRadius = 2.6f * VisualScale;
        private const float RearUpperJawRadius = 4.2f * VisualScale;
        private const float RearBottomRadius = LowerHeadHeight * 0.48f;
        private const float RearLowerMouthCorner = LowerHeadHeight * 0.32f;
        private const float FrontLowerMouthCorner = 0.4f * VisualScale;

        // Head firefly glow wave
        private const float CalmGlowRate = 1f / 275f;
        private const float AlertGlowRate = 1f / 120f;
        private const float GlowSoftness = 1.25f;
        private const float FullFront = 1f + GlowSoftness;
        private const int GlowColumns = 40;

        // Multi-bone procedural spine (6 torso + 10 tail)
        private const int TorsoBoneCount = 6;
        private const int TailCount = 10;
        private const int SpinePointCount = TorsoBoneCount + TailCount;
        private static readonly float[] TailLengthWeights = { 12.0f, 11.5f, 11.0f, 10.5f, 10.0f, 9.5f, 9.0f, 8.5f, 8.0f, 7.5f };

        // Cyan Lizard cosmetics: torso jump rings and 360-degree interlocking leaf tail scales
        private const int CyanRingCount = 4;
        private const int CyanLeafScaleColumns = 6;
        private const int CyanLeafScalesPerCol = 6;
        private const int CyanLeafScaleCount = CyanLeafScaleColumns * CyanLeafScalesPerCol;
        private const int AntennaCount = 2;

        // 90% limb bone lengths
        private const float UpperLegLength = 12.87f * VisualScale;
        private const float LowerLegLength = 12.42f * VisualScale;
        private const float FootLength = 14.5f * VisualScale;
        private const float FootHeight = 11.5f * VisualScale;
        private const float TexelsPerUnit = 8.0f;

        private static readonly Color BodyDark = new Color(0.005f, 0.005f, 0.005f, 1f);

        private delegate float SignedDistance(float x, float y);
        private delegate Color PixelShader(float wx, float wy, float dist);

        private struct LimbPair
        {
            public Transform upper, lower, foot;
            public SpriteRenderer upperSR, lowerSR, footSR;
        }

        private class GlowStrip
        {
            public Transform tr;
            public Mesh mesh;
            public Color[] colors;
            public float[] u;
        }

        private Lizard lizard;
        private RWLifeBar lifeBar;
        private LizardVisualConfig cfg;
        private LizardSpecies builtSpecies;

        private TailSegment[] tail;
        private readonly float[] tailSegLengths = new float[TailCount];
        private readonly float[] tailStiffness = new float[TailCount];

        private readonly Vector2[] torsoBones = new Vector2[TorsoBoneCount];
        private readonly Vector2[] spinePts = new Vector2[SpinePointCount];
        private readonly Vector2[] spineTans = new Vector2[SpinePointCount];
        private readonly float[] spineRads = new float[SpinePointCount];
        private readonly float[] spineCum = new float[SpinePointCount];

        private Mesh bodyTailMesh;
        private Vector3[] meshVerts;
        private Color[] meshColors;

        private Transform upperHeadTr, lowerJawTr, eyeTr, nostrilTr, tongueTr, tongueTipTr, haloTr, jetHaloTr;
        private SpriteRenderer upperHeadSR, lowerJawSR, eyeSR, nostrilSR, tongueSR, tongueTipSR, haloSR, jetHaloSR;
        private GlowStrip upperGlow, lowerGlow;

        private Transform[] dorsalTrs = System.Array.Empty<Transform>();
        private SpriteRenderer[] dorsalSRs = System.Array.Empty<SpriteRenderer>();

        private Transform[] tailFinTrs = System.Array.Empty<Transform>();
        private SpriteRenderer[] tailFinSRs = System.Array.Empty<SpriteRenderer>();
        private Transform tailTipTr;
        private SpriteRenderer tailTipSR;

        private readonly Transform[] cyanRingTrs = new Transform[CyanRingCount];
        private readonly SpriteRenderer[] cyanRingSRs = new SpriteRenderer[CyanRingCount];
        private readonly Transform[] cyanLeafTrs = new Transform[CyanLeafScaleCount];
        private readonly SpriteRenderer[] cyanLeafSRs = new SpriteRenderer[CyanLeafScaleCount];
        private readonly Transform[] antennaTrs = new Transform[AntennaCount];
        private readonly SpriteRenderer[] antennaSRs = new SpriteRenderer[AntennaCount];

        private LimbPair[] legPairs;
        private readonly List<Object> owned = new List<Object>();
        private readonly List<GameObject> spawnedObjects = new List<GameObject>();

        private float breathPhase;
        private float glowPhase, lastGlowPhase, glowFront, glowBeat;
        private float jawNow, jawLast;

        // ==================== LIFECYCLE ====================

        public void Init(Lizard lizard)
        {
            this.lizard = lizard;
            if (lifeBar == null) lifeBar = gameObject.AddComponent<RWLifeBar>();
            lifeBar.Init(lizard);
            cfg = lizard.CreateVisualConfig();
            builtSpecies = lizard.species;
            glowPhase = lastGlowPhase = Mathf.Repeat(lizard.lizardID * 0.37f, 1f);

            float weightSum = 0f;
            for (int i = 0; i < TailCount; i++) weightSum += TailLengthWeights[i];
            float fit = (VisTailLength - TailTipLength) / weightSum;

            tail = new TailSegment[TailCount];
            Vector2 p = lizard.Hips.pos;
            for (int i = 0; i < TailCount; i++)
            {
                tailSegLengths[i] = TailLengthWeights[i] * fit;
                p.x += tailSegLengths[i];
                tail[i] = new TailSegment(p, cfg.tailRadii[i] * VisualScale, tailSegLengths[i]);
                tail[i].airFriction = 0.88f;
            }

            ConfigureTailStiffness();

            for (int i = 0; i < TorsoBoneCount; i++)
                torsoBones[i] = Vector2.Lerp(lizard.Head.pos, lizard.Hips.pos, i / (TorsoBoneCount - 1f));

            CreateBodyTailMesh();
            CreateLizardParts();
        }

        private void ConfigureTailStiffness()
        {
            for (int i = 0; i < TailCount; i++)
                tailStiffness[i] = Mathf.Lerp(cfg.tailBaseStiffness, cfg.tailTipStiffness, i / (TailCount - 1f));
        }

        private void ClearVisualAssets()
        {
            for (int i = 0; i < spawnedObjects.Count; i++)
                if (spawnedObjects[i] != null) Destroy(spawnedObjects[i]);
            spawnedObjects.Clear();

            for (int i = 0; i < owned.Count; i++)
                if (owned[i] != null) Destroy(owned[i]);
            owned.Clear();
        }

        private void OnDestroy() => ClearVisualAssets();

        public static void ReleaseSharedSprites() { }

        public void Reset(Vector2 spawnPos)
        {
            gameObject.SetActive(true);
            if (builtSpecies != lizard.species)
            {
                ClearVisualAssets();
                Init(lizard);
                return;
            }

            cfg = lizard.CreateVisualConfig();
            ConfigureTailStiffness();
            breathPhase = 0f;
            jawNow = jawLast = 0f;

            for (int i = 0; i < TorsoBoneCount; i++)
                torsoBones[i] = spawnPos + new Vector2(Mathf.Lerp(-20f, 20f, i / (TorsoBoneCount - 1f)) * VisualScale, 0f);

            Vector2 p = spawnPos + new Vector2(20f * VisualScale, 0f);
            for (int i = 0; i < tail.Length; i++)
            {
                p.x += tailSegLengths[i];
                tail[i].Reset(p);
            }
        }

        // ==================== SIMULATION TICK ====================

        public void UpdateTick()
        {
            if (lizard.consumed) return;

            breathPhase += 0.06f;
            jawLast = jawNow;
            jawNow = lizard.jawOpen;

            lastGlowPhase = glowPhase;
            float glowRate = Mathf.Lerp(CalmGlowRate, AlertGlowRate, lizard.excitement);
            glowPhase += glowRate;
            if (glowPhase >= 1f) { glowPhase -= 1f; lastGlowPhase -= 1f; }

            Vector2 bodyVis, hipsVis;
            StretchChain(lizard.Head.pos, lizard.Body.pos, lizard.Hips.pos, out bodyVis, out hipsVis);

            if (lizard.aiState == LizardAIState.JetCharge)
            {
                Vector2 backAxis = -lizard.jetDir;
                Vector2 vibPerp = Perp(backAxis);
                float charge = lizard.JetChargeProgress;
                Vector2 cur = hipsVis;

                for (int i = 0; i < tail.Length; i++)
                {
                    tail[i].lastPos = tail[i].pos;
                    float vib = Mathf.Sin(breathPhase * 22f + i * 0.9f) * (0.45f + 0.75f * charge);
                    cur += backAxis * tailSegLengths[i];
                    tail[i].pos = Vector2.Lerp(tail[i].pos, cur + vibPerp * vib, 0.72f);
                    tail[i].vel = Vector2.zero;
                }
                return;
            }

            Vector2 rawTailDir = (lizard.Hips.pos - lizard.Body.pos).normalized;
            Vector2 backDir = new Vector2(-lizard.flipDirection, 0f);
            if (rawTailDir.sqrMagnitude < 0.01f) rawTailDir = backDir;

            bool limp = lizard.stunTimer > 0;
            Vector2 tailDir = Vector2.Lerp(rawTailDir, backDir, limp ? 0f : 0.40f).normalized;
            float speedFactor = Mathf.Clamp01(lizard.Body.vel.magnitude / 4.5f);
            Vector2 tailPerp = new Vector2(-tailDir.y, tailDir.x);

            float pushStrength = limp ? 0.05f : 0.42f;
            for (int i = 0; i < tail.Length; i++)
            {
                float wave = Mathf.Sin(lizard.walkCycle - i * 0.55f) * (0.12f + speedFactor * 0.34f);
                float idleSway = Mathf.Sin(breathPhase * 0.7f - i * 0.45f) * 0.07f;
                float droop = -0.04f * i;
                Vector2 push = (tailDir * (0.45f + speedFactor * 0.30f) + tailPerp * (wave + idleSway) + Vector2.up * (0.08f + droop)) * pushStrength;
                Vector2 parent = (i == 0) ? hipsVis : tail[i - 1].pos;
                tail[i].Update(parent, push * (1f - i * 0.055f), lizard.room.gravity, lizard.room);
            }

            UpdateTailSegmentConstraints(hipsVis, rawTailDir, limp);
        }

        private void UpdateTailSegmentConstraints(Vector2 hipsAnchor, Vector2 baseTailDir, bool limp)
        {
            float maxBend = cfg.tailMaxBendDeg;
            Vector2 fallback = baseTailDir.sqrMagnitude > 0.001f ? baseTailDir : new Vector2(-lizard.flipDirection, 0f);

            for (int iter = 0; iter < 2; iter++)
            {
                Vector2 prevDir = fallback;
                for (int i = 0; i < tail.Length; i++)
                {
                    Vector2 parentPos = (i == 0) ? hipsAnchor : tail[i - 1].pos;
                    Vector2 seg = tail[i].pos - parentPos;
                    float len = seg.magnitude;
                    Vector2 dir = len > 0.0001f ? seg / len : prevDir;

                    tail[i].pos = parentPos + dir * tailSegLengths[i];

                    float a0 = Mathf.Atan2(prevDir.y, prevDir.x) * Mathf.Rad2Deg;
                    float a1 = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                    float delta = Mathf.DeltaAngle(a0, a1);
                    if (Mathf.Abs(delta) > maxBend)
                    {
                        dir = Dir(a0 + Mathf.Clamp(delta, -maxBend, maxBend));
                        tail[i].pos = parentPos + dir * tailSegLengths[i];
                    }

                    if (!limp)
                    {
                        Vector2 straight = parentPos + prevDir * tailSegLengths[i];
                        tail[i].pos = Vector2.Lerp(tail[i].pos, straight, tailStiffness[i] * 0.5f);
                        Vector2 dAfter = tail[i].pos - parentPos;
                        if (dAfter.sqrMagnitude > 0.0001f)
                        {
                            dir = dAfter.normalized;
                            tail[i].pos = parentPos + dir * tailSegLengths[i];
                        }
                    }

                    prevDir = dir;
                }
            }
        }

        private static void StretchChain(Vector2 head, Vector2 body, Vector2 hips, out Vector2 bodyVis, out Vector2 hipsVis)
        {
            float chain = Vector2.Distance(head, body) + Vector2.Distance(body, hips);
            float k = chain > 1f ? VisTorsoLength / chain : 1f;
            bodyVis = head + (body - head) * k;
            hipsVis = head + (hips - head) * k;
        }

        private void EvaluateGlow(float p)
        {
            if (p < 0.05f) glowFront = 0f;
            else if (p < 0.60f) glowFront = FullFront * Ease((p - 0.05f) / 0.55f);
            else if (p < 0.78f) glowFront = FullFront;
            else glowFront = FullFront * (1f - Ease((p - 0.78f) / 0.22f));

            float rawBeat = Pulse(p, 0.64f) + 0.6f * Pulse(p, 0.72f);
            float exp = Mathf.Lerp(1.0f, 1.8f, lizard.excitement);
            glowBeat = Mathf.Pow(Mathf.Clamp01(rawBeat), exp);
        }

        private static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        private static float Pulse(float p, float at) { float d = (p - at) / 0.025f; return Mathf.Exp(-d * d); }
        private float Fill(float u) => Ease((glowFront - u) / GlowSoftness);

        // ==================== PROCEDURAL DRAWING ====================

        public void DrawSprites(float timeStacker)
        {
            if (lifeBar != null) lifeBar.DrawBar();
            if (lizard.consumed)
            {
                if (gameObject.activeSelf) gameObject.SetActive(false);
                return;
            }
            if (!gameObject.activeSelf) gameObject.SetActive(true);

            Vector2 headPos = Vector2.Lerp(lizard.Head.lastPos, lizard.Head.pos, timeStacker);
            Vector2 bodyPos = Vector2.Lerp(lizard.Body.lastPos, lizard.Body.pos, timeStacker);
            Vector2 hipsPos = Vector2.Lerp(lizard.Hips.lastPos, lizard.Hips.pos, timeStacker);

            float speedNorm = Mathf.Clamp01(lizard.Body.vel.magnitude / 4.5f);
            bool charging = lizard.aiState == LizardAIState.JetCharge;
            float strideBob = charging ? 0f : Mathf.Sin(lizard.walkCycle * 2f) * 0.45f * speedNorm;
            float breath = charging ? 0f : Mathf.Sin(breathPhase) * 0.12f;

            Vector2 drawHead = headPos + new Vector2(0f, breath * 0.2f);
            Vector2 drawBody = bodyPos + new Vector2(0f, strideBob);
            Vector2 drawHips = hipsPos + new Vector2(0f, -strideBob * 0.5f);

            EvaluateGlow(Mathf.Repeat(Mathf.Lerp(lastGlowPhase, glowPhase, timeStacker), 1f));

            Color activeCol;
            float bodyAlpha;
            lizard.GetActiveVisualState(cfg.primaryColor, out activeCol, out bodyAlpha);
            if (lizard.armorFlashTimer > 0) glowFront = FullFront;

            Color lit = cfg.primaryColor;

            Vector2 bodyVis, hipsVis;
            StretchChain(drawHead, drawBody, drawHips, out bodyVis, out hipsVis);
            BuildSpine(drawHead, bodyVis, hipsVis, timeStacker, charging ? 0f : speedNorm);
            RebuildBodyTailMesh(bodyAlpha);

            Vector2 neckVec = drawHead - bodyVis;
            float headAng = Mathf.Atan2(neckVec.y, neckVec.x) * Mathf.Rad2Deg;

            DrawHead(drawHead, headAng, lit, Mathf.Lerp(jawLast, jawNow, timeStacker), bodyAlpha);
            DrawTongue(activeCol, bodyAlpha);

            if (cfg.headAttachment == HeadAttachmentType.Antennae)
                DrawAntennae(drawHead, headAng, Mathf.Lerp(jawLast, jawNow, timeStacker), bodyAlpha);

            if (cfg.dorsalAttachment == DorsalAttachmentType.JumpRings)
                DrawCyanJumpRings(activeCol, bodyAlpha);
            else if (cfg.dorsalAttachment != DorsalAttachmentType.None)
                DrawDorsalAttachments(activeCol, bodyAlpha);

            if (cfg.tailAttachment == TailAttachmentType.SymmetricLeafScales)
                DrawCyanTailLeafScales(activeCol, bodyAlpha);
            else if (cfg.tailAttachment != TailAttachmentType.None)
                DrawTailFins(activeCol, bodyAlpha);

            DrawCyanJetExhaust(activeCol);
            DrawLegs(drawBody, drawHips, bodyVis, hipsVis, timeStacker, activeCol, bodyAlpha);
        }

        // ==================== FAKE 3D CYLINDER PROJECTION ====================

        public Vector2 ProjectPerimeter(Vector2 spinePos, Vector2 normal, float radius, float angleDeg, out float depth)
        {
            float totalAngle = (angleDeg * Mathf.Deg2Rad) + lizard.rollAngle;
            float lateral = Mathf.Cos(totalAngle) * radius;
            depth = Mathf.Sin(totalAngle) * radius;
            return spinePos + normal * lateral;
        }

        // ==================== MULTI-BONE SPINE WITH S-WAVE ====================

        private void BuildSpine(Vector2 neck, Vector2 bodyVis, Vector2 hipsVis, float timeStacker, float speedNorm)
        {
            Vector2 p0 = neck;
            Vector2 p5 = hipsVis;
            Vector2 midSmooth = Vector2.Lerp(bodyVis, Vector2.Lerp(p0, p5, 0.40f), 0.35f);

            for (int i = 0; i < TorsoBoneCount; i++)
            {
                float t = i / (TorsoBoneCount - 1f);
                Vector2 a = Vector2.Lerp(p0, midSmooth, t);
                Vector2 b = Vector2.Lerp(midSmooth, p5, t);
                Vector2 target = Vector2.Lerp(a, b, t);
                torsoBones[i] = (i == 0) ? p0 : (i == TorsoBoneCount - 1 ? p5 : Vector2.Lerp(torsoBones[i], target, 0.48f));
            }

            for (int i = 0; i < TorsoBoneCount; i++)
                spinePts[i] = torsoBones[i];
            for (int i = 0; i < TailCount; i++)
                spinePts[TorsoBoneCount + i] = Vector2.Lerp(tail[i].lastPos, tail[i].pos, timeStacker);

            float thick = cfg.torsoThicknessScale * VisualScale;
            Vector2 fallback = new Vector2(-lizard.flipDirection, 0f);

            spineCum[0] = 0f;
            for (int i = 0; i < SpinePointCount; i++)
            {
                Vector2 t = (i == 0) ? (spinePts[1] - spinePts[0])
                          : (i == SpinePointCount - 1) ? (spinePts[i] - spinePts[i - 1])
                          : (spinePts[i + 1] - spinePts[i - 1]);
                spineTans[i] = t.sqrMagnitude > 0.0001f ? t.normalized : fallback;
                spineRads[i] = cfg.spineRadii[i] * thick;
                if (i > 0) spineCum[i] = spineCum[i - 1] + Vector2.Distance(spinePts[i], spinePts[i - 1]);

                Vector2 normal = Perp(spineTans[i]);
                float wave = Mathf.Sin(lizard.walkCycle - i * 0.55f) * (1.8f * VisualScale * speedNorm);
                spinePts[i] += normal * wave;
            }
        }

        private void SampleSpine(float d, out Vector2 pos, out Vector2 tan, out float rad)
        {
            d = Mathf.Clamp(d, 0f, spineCum[SpinePointCount - 1]);
            int i = 0;
            while (i < SpinePointCount - 2 && d > spineCum[i + 1]) i++;

            float seg = spineCum[i + 1] - spineCum[i];
            float u = seg > 0.0001f ? (d - spineCum[i]) / seg : 0f;

            pos = Vector2.Lerp(spinePts[i], spinePts[i + 1], u);
            tan = Vector2.Lerp(spineTans[i], spineTans[i + 1], u);
            tan = tan.sqrMagnitude > 0.0001f ? tan.normalized : new Vector2(-lizard.flipDirection, 0f);
            rad = Mathf.Lerp(spineRads[i], spineRads[i + 1], u);
        }

        private void RebuildBodyTailMesh(float bodyAlpha)
        {
            Color c = Alpha(cfg.bodyDarkColor, bodyAlpha);
            for (int i = 0; i < SpinePointCount; i++)
            {
                Vector2 perp = Perp(spineTans[i]);
                meshVerts[i * 2] = spinePts[i] + perp * spineRads[i];
                meshVerts[i * 2 + 1] = spinePts[i] - perp * spineRads[i];
                meshColors[i * 2] = c;
                meshColors[i * 2 + 1] = c;
            }

            int last = SpinePointCount - 1;
            meshVerts[SpinePointCount * 2] = spinePts[last] + spineTans[last] * TailTipLength;
            meshColors[SpinePointCount * 2] = c;

            bodyTailMesh.vertices = meshVerts;
            bodyTailMesh.colors = meshColors;
            bodyTailMesh.RecalculateBounds();
        }

        private void CreateBodyTailMesh()
        {
            GameObject go = new GameObject("LizardContinuousTubeMesh");
            go.transform.SetParent(transform);
            go.transform.position = new Vector3(0f, 0f, -0.82f);
            spawnedObjects.Add(go);

            MeshFilter mf = go.AddComponent<MeshFilter>();
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            Material mat = new Material(Shader.Find("Sprites/Default"));
            mat.mainTexture = Texture2D.whiteTexture;
            mat.color = Color.white;
            mr.sharedMaterial = mat;
            mr.sortingOrder = 2;

            bodyTailMesh = new Mesh();
            bodyTailMesh.MarkDynamic();
            owned.Add(mat);
            owned.Add(bodyTailMesh);

            meshVerts = new Vector3[SpinePointCount * 2 + 1];
            meshColors = new Color[SpinePointCount * 2 + 1];
            Vector2[] uvs = new Vector2[SpinePointCount * 2 + 1];
            for (int i = 0; i < meshColors.Length; i++)
            {
                meshColors[i] = cfg.bodyDarkColor;
                uvs[i] = new Vector2(0.5f, 0.5f);
            }

            int[] tris = new int[(SpinePointCount - 1) * 6 + 3];
            int idx = 0;
            for (int i = 0; i < SpinePointCount - 1; i++)
            {
                int b = i * 2;
                tris[idx++] = b; tris[idx++] = b + 2; tris[idx++] = b + 1;
                tris[idx++] = b + 1; tris[idx++] = b + 2; tris[idx++] = b + 3;
            }
            int lastPair = (SpinePointCount - 1) * 2;
            tris[idx++] = lastPair; tris[idx++] = SpinePointCount * 2; tris[idx++] = lastPair + 1;

            bodyTailMesh.vertices = meshVerts;
            bodyTailMesh.uv = uvs;
            bodyTailMesh.colors = meshColors;
            bodyTailMesh.triangles = tris;
            mf.sharedMesh = bodyTailMesh;
        }

        // ==================== HEAD, ANTENNAE, TONGUE & GLOW ====================

        private void DrawHead(Vector2 neck, float headAng, Color lit, float jawOpen, float bodyAlpha)
        {
            float sign = lizard.flipDirection >= 0 ? 1f : -1f;
            float open = Mathf.Clamp(jawOpen - 0.05f, 0f, 1.5f) * 38f;

            Vector2 forward = Dir(headAng);
            Vector2 up = Perp(forward) * sign;

            float jawCenterOffset = (UpperHeadHeight - LowerHeadHeight) * 0.38f * cfg.headThicknessScale;
            Vector2 hinge = neck - up * jawCenterOffset + forward * (JawHingeFraction * VisHeadLength);

            float upperAng = headAng + sign * open * 0.36f;
            float lowerAng = headAng - sign * open * 0.64f;
            Vector3 scale = new Vector3(1f, cfg.headThicknessScale * sign, 1f);

            Place(lowerJawTr, hinge, -0.96f, lowerAng, scale);
            Place(lowerGlow.tr, hinge, -0.961f, lowerAng, scale);
            Place(upperHeadTr, hinge, -0.97f, upperAng, scale);
            Place(upperGlow.tr, hinge, -0.971f, upperAng, scale);

            lowerJawSR.color = Alpha(cfg.bodyDarkColor, bodyAlpha);
            upperHeadSR.color = Alpha(cfg.bodyDarkColor, bodyAlpha);

            if (cfg.syncHeadFlashWithCharge)
            {
                float charge = lizard.JetChargeProgress;
                float pulse = 0.72f + 0.28f * Mathf.Sin(breathPhase * 2.4f);
                Color mouthGlow = ScaleLuminance(lit, Mathf.Lerp(pulse, 1.35f, charge));
                mouthGlow.a *= bodyAlpha;
                PaintSolidGlow(lowerGlow, mouthGlow);
                PaintSolidGlow(upperGlow, mouthGlow);
            }
            else
            {
                PaintGlow(lowerGlow, lit, bodyAlpha);
                PaintGlow(upperGlow, lit, bodyAlpha);
            }

            Vector2 fU = Dir(upperAng);
            Vector2 uU = Perp(fU) * sign;

            Vector2 eyePos = hinge + fU * (VisHeadLength * 0.54f) + uU * (UpperHeadHeight * cfg.headThicknessScale * 0.40f);
            Place(eyeTr, eyePos, -1.05f, upperAng, Vector3.one);
            if (cfg.glowingEyes)
            {
                float eyeLuma = 0.90f + 0.18f * Mathf.Sin(breathPhase * 2.1f) + 0.30f * lizard.JetChargeProgress;
                eyeSR.color = Alpha(ScaleLuminance(lit, eyeLuma), bodyAlpha);
            }
            else
            {
                eyeSR.color = Alpha(BodyDark, Mathf.Max(bodyAlpha, 0.15f));
            }

            Vector2 nostrilPos = hinge + fU * (VisHeadLength * 0.70f) + uU * (UpperHeadHeight * cfg.headThicknessScale * 0.22f);
            Place(nostrilTr, nostrilPos, -1.05f, upperAng, Vector3.one);
            nostrilSR.color = cfg.glowingEyes ? Alpha(ScaleLuminance(lit, 0.95f), bodyAlpha) : Alpha(BodyDark, bodyAlpha);

            float progress = cfg.syncHeadFlashWithCharge ? (0.35f + 0.65f * lizard.JetChargeProgress) : Mathf.Clamp01(glowFront / FullFront);
            float u = progress * 0.65f;
            Vector2 haloPos = hinge + fU * ((1f - RearAnchor - u) * VisHeadLength) + uU * (UpperHeadHeight * 0.3f);
            float halo = VisHeadLength * Mathf.Lerp(1.10f, 1.55f, progress);
            Place(haloTr, haloPos, -0.7f, 0f, new Vector3(halo, halo, 1f));
            haloSR.color = Alpha(lit, (cfg.syncHeadFlashWithCharge ? 0.14f : 0.24f) * progress * (1f + 0.5f * glowBeat) * bodyAlpha);
        }

        private void DrawAntennae(Vector2 neck, float headAng, float jawOpen, float bodyAlpha)
        {
            float sign = lizard.flipDirection >= 0 ? 1f : -1f;
            float open = Mathf.Clamp(jawOpen - 0.05f, 0f, 1.5f) * 38f;
            float upperAng = headAng + sign * open * 0.36f;

            Vector2 fU = Dir(upperAng);
            Vector2 uU = Perp(fU) * sign;
            float jawCenterOffset = (UpperHeadHeight - LowerHeadHeight) * 0.38f * cfg.headThicknessScale;
            Vector2 hinge = neck - uU * jawCenterOffset + fU * (JawHingeFraction * VisHeadLength);
            Vector2 baseRoot = hinge - fU * (0.04f * VisHeadLength) + uU * (UpperHeadHeight * cfg.headThicknessScale * 0.88f);

            float alert = lizard.antennaeAlertTimer > 0 ? 1f : 0f;
            float alphaMult = lizard.isPackAlpha ? 1.45f : 0.95f;

            for (int a = 0; a < AntennaCount; a++)
            {
                float quiver = Mathf.Sin(breathPhase * (alert > 0.5f ? 14f : 2.5f) + a * 1.7f) * (alert > 0.5f ? 7.5f : 2.0f);
                float fan = (a == 0 ? 14f : 28f) * sign;
                float ang = upperAng + 180f - fan + quiver * sign;
                Vector2 offset = fU * (-a * 2.2f * VisualScale);

                float lenScale = alphaMult * (a == 0 ? 1.0f : 0.85f);
                Place(antennaTrs[a], baseRoot + offset, -0.95f, ang - 90f, new Vector3(sign, lenScale, 1f));

                antennaSRs[a].color = Alpha(cfg.primaryColor, bodyAlpha);
            }
        }

        private void DrawTongue(Color activeCol, float bodyAlpha)
        {
            if (!lizard.tongueActive)
            {
                if (tongueSR.enabled) tongueSR.enabled = false;
                if (tongueTipSR.enabled) tongueTipSR.enabled = false;
                return;
            }
            if (!tongueSR.enabled) tongueSR.enabled = true;
            if (!tongueTipSR.enabled) tongueTipSR.enabled = true;

            Vector2 mouth = lizard.GetMouthPosition();
            Vector2 d = lizard.tonguePos - mouth;
            float len = Mathf.Max(2f, d.magnitude);
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

            float lineThick = (lizard.tongueLatched ? 1.5f : 1.9f) * VisualScale;
            Place(tongueTr, (mouth + lizard.tonguePos) * 0.5f, -0.95f, ang, new Vector3(len, lineThick, 1f));
            Color lineCol = ScaleLuminance(activeCol, lizard.tongueLatched ? 1.25f : 0.95f);
            tongueSR.color = Alpha(lineCol, bodyAlpha);

            Place(tongueTipTr, lizard.tonguePos, -0.955f, ang, Vector3.one * (lizard.tongueLatched ? 1.25f : 1.0f));
            tongueTipSR.color = Alpha(Color.Lerp(lineCol, Color.white, 0.4f), bodyAlpha);
        }

        private void PaintGlow(GlowStrip g, Color lit, float bodyAlpha)
        {
            for (int i = 0; i < g.u.Length; i++)
            {
                Color c = Alpha(lit, Fill(g.u[i]) * bodyAlpha);
                g.colors[i * 2] = c;
                g.colors[i * 2 + 1] = c;
            }
            g.mesh.colors = g.colors;
        }

        private static void PaintSolidGlow(GlowStrip g, Color lit)
        {
            for (int i = 0; i < g.colors.Length; i++)
                g.colors[i] = lit;
            g.mesh.colors = g.colors;
        }

        // ==================== SPECIES COSMETICS ====================

        private void DrawCyanJumpRings(Color activeCol, float bodyAlpha)
        {
            float charge = lizard.JetChargeProgress;
            float leapBoost = lizard.aiState == LizardAIState.JetLeaping ? 0.35f : 0f;
            float baseRoll = lizard.flipDirection >= 0 ? 0f : Mathf.PI;
            float relRoll = lizard.rollAngle - baseRoll;

            for (int r = 0; r < CyanRingCount; r++)
            {
                bool isRear = r >= 2;
                bool isNearSide = (r % 2) == 0;
                float d = isRear ? (VisTorsoLength * 0.66f) : (VisTorsoLength * 0.34f);

                Vector2 pos, tan;
                float rad;
                SampleSpine(d, out pos, out tan, out rad);

                Vector2 perp = Perp(tan);
                float sideDeg = isNearSide ? 35f : -145f;
                float angleRad = sideDeg * Mathf.Deg2Rad + relRoll;

                float lateral = Mathf.Cos(angleRad) * (rad * 0.42f);
                float depth = Mathf.Sin(angleRad) * rad;
                Vector2 ringPos = pos + perp * lateral;

                float lumaWave = 0.88f + 0.18f * Mathf.Sin(breathPhase * 2.3f + r * 1.15f);
                float luma = Mathf.Clamp(lumaWave + charge * 0.55f + leapBoost, 0.35f, 1.45f);
                if (depth < 0f) luma *= 0.65f;

                float ringScale = (isRear ? 0.96f : 1.04f) * (1.0f + charge * 0.36f);
                float squash = Mathf.Lerp(0.75f, 1.0f, Mathf.Abs(Mathf.Sin(angleRad)));
                float ang = Mathf.Atan2(tan.y, tan.x) * Mathf.Rad2Deg;

                float z = depth >= 0f ? -0.845f : -0.805f;
                cyanRingSRs[r].sortingOrder = depth >= 0f ? 5 : 1;
                cyanRingSRs[r].color = Alpha(ScaleLuminance(activeCol, luma), bodyAlpha);
                Place(cyanRingTrs[r], ringPos, z, ang, new Vector3(ringScale, ringScale * squash, 1f));
            }
        }

        private void DrawCyanTailLeafScales(Color activeCol, float bodyAlpha)
        {
            float charge = lizard.JetChargeProgress;
            float leapBoost = lizard.aiState == LizardAIState.JetLeaping ? 0.30f : 0f;
            float baseRoll = lizard.flipDirection >= 0 ? 0f : Mathf.PI;
            float relRoll = lizard.rollAngle - baseRoll;

            float tailStart = VisTorsoLength + VisTailLength * 0.22f;
            float tailEnd = VisTorsoLength + VisTailLength * 0.98f;

            for (int i = 0; i < CyanLeafScaleCount; i++)
            {
                int ring = i / CyanLeafScaleColumns;
                int col = i % CyanLeafScaleColumns;

                float tipFrac = Mathf.Clamp01((float)ring / (CyanLeafScalesPerCol - 1));
                float d = Mathf.Lerp(tailStart, tailEnd, tipFrac);

                Vector2 pos, tan;
                float rad;
                SampleSpine(d, out pos, out tan, out rad);

                Vector2 perp = Perp(tan);

                float colStepDeg = 360f / CyanLeafScaleColumns;
                float ringStagger = (ring % 2 == 0) ? 0f : (colStepDeg * 0.5f);
                float angleDeg = col * colStepDeg + ringStagger;
                float angleRad = (angleDeg * Mathf.Deg2Rad) + relRoll;

                float lateral = Mathf.Cos(angleRad);
                float depth = Mathf.Sin(angleRad) * rad;
                Vector2 outwardDir2D = (perp * lateral).normalized;
                Vector2 scaleRoot = pos + perp * (lateral * rad * 0.95f);

                Vector2 dir = (tan * 0.82f + outwardDir2D * 0.45f).normalized;

                float baseLuma = Mathf.Lerp(0.18f, 1.15f, Mathf.Pow(tipFrac, 1.35f));
                float fluct = Mathf.Sin(breathPhase * 3.2f - tipFrac * 6.0f + i * 1.3f) * (0.12f + 0.15f * tipFrac);
                float luma = Mathf.Clamp(baseLuma + fluct + (charge * 0.45f + leapBoost) * (0.4f + 0.6f * tipFrac), 0.08f, 1.55f);

                float size = Mathf.Lerp(0.85f, 1.45f, Mathf.Sin(tipFrac * Mathf.PI * 0.75f + 0.25f))
                    * (1f + charge * 0.20f) * 0.6f;
                bool isNearSide = depth >= 0f;
                float z = isNearSide ? (-0.835f - depth * 0.001f) : (-0.805f - depth * 0.001f);
                cyanLeafSRs[i].sortingOrder = isNearSide ? 5 : 1;
                cyanLeafSRs[i].color = Alpha(ScaleLuminance(activeCol, luma), bodyAlpha);
                Place(cyanLeafTrs[i], scaleRoot, z, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f, new Vector3(size, size, 1f));
            }
        }

        private void DrawCyanJetExhaust(Color activeCol)
        {
            float charge = lizard.JetChargeProgress;
            bool leaping = lizard.aiState == LizardAIState.JetLeaping;

            if (charge <= 0.05f && !leaping)
            {
                if (jetHaloSR.enabled) jetHaloSR.enabled = false;
                return;
            }
            if (!jetHaloSR.enabled) jetHaloSR.enabled = true;

            int last = SpinePointCount - 1;
            Vector2 tipPos = spinePts[last] + spineTans[last] * TailTipLength;
            float size = VisHeadLength * (leaping ? 1.45f : Mathf.Lerp(0.45f, 1.25f, charge));
            float alpha = leaping ? 0.55f : (0.18f + 0.45f * charge);
            Place(jetHaloTr, tipPos, -0.79f, 0f, new Vector3(size, size, 1f));
            jetHaloSR.color = Alpha(Color.Lerp(activeCol, Color.white, leaping ? 0.6f : charge * 0.4f), alpha);
        }

        private void DrawDorsalAttachments(Color col, float bodyAlpha)
        {
            float baseRoll = lizard.flipDirection >= 0 ? 0f : Mathf.PI;
            float relRoll = lizard.rollAngle - baseRoll;

            for (int s = 0; s < dorsalTrs.Length; s++)
            {
                int row = s % cfg.dorsalRows;
                float frac = (s / cfg.dorsalRows + 0.5f * row) / cfg.dorsalPerRow;
                float d = Mathf.Lerp(VisTorsoLength * 0.14f, VisTorsoLength * 0.94f, frac);

                Vector2 pos, tan;
                float rad;
                SampleSpine(d, out pos, out tan, out rad);

                Vector2 dorsal = Dorsal(tan);
                float angleRad = (row == 0 ? 0f : 32f) * Mathf.Deg2Rad + relRoll;
                float lateral = Mathf.Cos(angleRad) * (rad * 0.76f);
                float depth = Mathf.Sin(angleRad) * rad;
                Vector2 root = pos + dorsal * lateral;

                Vector2 dir = (dorsal * 0.72f + tan * 0.69f).normalized;
                float size = row == 0 ? Mathf.Lerp(1.30f, 0.68f, frac) : Mathf.Lerp(0.92f, 0.48f, frac);

                float z = depth >= 0f ? -0.84f : -0.81f;
                int sort = depth >= 0f ? 4 : 1;
                Place(dorsalTrs[s], root, z, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f,
                    new Vector3(-lizard.flipDirection * size, size, 1f));
                dorsalSRs[s].sortingOrder = sort;
                dorsalSRs[s].color = Alpha(row == 0 ? col : Tint(col, 0.78f), bodyAlpha);
            }
        }

        private void DrawTailFins(Color col, float bodyAlpha)
        {
            float dStart = VisTorsoLength + VisTailLength * 0.72f;
            float dEnd = VisTorsoLength + VisTailLength * 0.90f;

            for (int k = 0; k < tailFinTrs.Length; k++)
            {
                Vector2 pos, tan;
                float rad;
                float frac = tailFinTrs.Length <= 1 ? 0.5f : k / (tailFinTrs.Length - 1f);
                SampleSpine(Mathf.Lerp(dStart, dEnd, frac), out pos, out tan, out rad);

                Vector2 dorsal = Dorsal(tan);
                float lean = cfg.tailFinLeansDeg[k] * Mathf.Deg2Rad;
                Vector2 dir = (dorsal * Mathf.Cos(lean) + tan * Mathf.Sin(lean)).normalized;
                Vector2 root = pos + dorsal * (rad * 0.56f);

                Place(tailFinTrs[k], root, -0.83f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f,
                    new Vector3(-lizard.flipDirection, 1f, 1f));
                tailFinSRs[k].color = Alpha(col, bodyAlpha);
            }

            if (tailTipTr != null)
            {
                int last = SpinePointCount - 1;
                Vector2 tipTan = spineTans[last];
                Vector2 tipDir = (tipTan + Dorsal(tipTan) * 0.14f).normalized;
                Vector2 tipRoot = spinePts[last] - tipTan * (1.2f * VisualScale);
                Place(tailTipTr, tipRoot, -0.83f, Mathf.Atan2(tipDir.y, tipDir.x) * Mathf.Rad2Deg - 90f,
                    new Vector3(-lizard.flipDirection, 1f, 1f));
                tailTipSR.color = Alpha(col, bodyAlpha);
            }
        }

        // ==================== LIMB IK & POLE CLIMBING ====================

        private void DrawLegs(Vector2 drawBody, Vector2 drawHips, Vector2 bodyVis, Vector2 hipsVis, float timeStacker, Color col, float bodyAlpha)
        {
            float legThickness = (lizard.species == LizardSpecies.Green ? 9.6f : 8.4f) * VisualScale;
            bool climbingVert = lizard.isClimbingVertPole || lizard.isClimbingWall;
            bool inAirOrStun = lizard.aiState == LizardAIState.Stunned || lizard.aiState == LizardAIState.JetLeaping;

            for (int i = 0; i < 4; i++)
            {
                LizardLimb limb = lizard.limbs[i];
                Vector2 rawBase = limb.isFront ? drawBody : drawHips;
                Vector2 visBase = limb.isFront ? bodyVis : hipsVis;
                Vector2 tan = limb.isFront ? spineTans[2] : spineTans[5];
                Vector2 spinePerp = Perp(tan);

                float depth;
                float angle = limb.sideBias * 85f;
                Vector2 root = ProjectPerimeter(visBase, spinePerp, 3.0f * VisualScale, angle, out depth);
                if (!climbingVert && !lizard.isClimbingCeiling)
                    root += Dorsal(tan) * (2.4f * VisualScale);

                Vector2 foot = Vector2.Lerp(limb.lastPos, limb.pos, timeStacker) + (visBase - rawBase);

                if (!climbingVert && !lizard.isClimbingCeiling && !inAirOrStun && limb.mode != LimbMode.Dangle)
                    foot.y = Mathf.Min(foot.y, root.y - 3.0f);

                float bendSign = climbingVert
                    ? -limb.sideBias
                    : (limb.isFront ? -1f : 1f) * lizard.flipDirection;

                bool isFar = depth < 0f && !climbingVert;
                float shade = isFar ? 0.45f : 1.0f;
                float zPos = isFar ? -0.72f : -0.86f;
                int order = isFar ? 0 : 22;

                LimbPair leg = legPairs[i];
                Color limbCol = cfg.limbsMatchBodyDark ? cfg.bodyDarkColor : col;
                leg.upperSR.color = Alpha(cfg.limbsMatchBodyDark ? Color.white : Tint(limbCol, shade), bodyAlpha);
                leg.lowerSR.color = Alpha(cfg.limbsMatchBodyDark ? Tint(limbCol, isFar ? 0.7f : 1f) : Tint(limbCol, shade), bodyAlpha);
                leg.footSR.color = Alpha(cfg.limbsMatchBodyDark ? Tint(limbCol, isFar ? 0.7f : 1f) : Tint(limbCol, shade), bodyAlpha);
                leg.upperSR.sortingOrder = order;
                leg.lowerSR.sortingOrder = order;
                leg.footSR.sortingOrder = order + 1;

                Vector2 joint;
                Vector2 end = Apply2BoneIK(leg, root, foot, UpperLegLength, LowerLegLength, legThickness, bendSign, zPos, out joint);

                Vector2 lowerDir = end - joint;
                float lowerAng = Mathf.Atan2(lowerDir.y, lowerDir.x) * Mathf.Rad2Deg;

                if (climbingVert)
                {
                    float poleGripAng = 90f - limb.sideBias * 16f;
                    Place(leg.foot, end, zPos - 0.01f, poleGripAng, new Vector3(-limb.sideBias, 1f, 1f));
                }
                else
                {
                    float footAng = Mathf.Clamp(Mathf.DeltaAngle(-90f, lowerAng) * 0.22f, -15f, 15f);
                    Place(leg.foot, end, zPos - 0.01f, footAng, new Vector3(lizard.flipDirection, 1f, 1f));
                }
            }
        }

        private static Vector2 Apply2BoneIK(LimbPair limb, Vector2 root, Vector2 target, float len1, float len2, float thickness, float bendSign, float zPos, out Vector2 joint)
        {
            Vector2 diff = target - root;
            float rawDist = diff.magnitude;
            float maxReach = len1 + len2 - 0.1f;
            float clampedDist = Mathf.Min(rawDist, maxReach);
            float ikDist = Mathf.Clamp(rawDist, 2.0f, maxReach);
            Vector2 dir = rawDist > 0.0001f ? diff / rawDist : Vector2.down;

            float cosA = Mathf.Clamp((len1 * len1 + ikDist * ikDist - len2 * len2) / (2f * len1 * ikDist), -1f, 1f);
            float baseAngle = Mathf.Atan2(dir.y, dir.x);
            float jointAngle = baseAngle + bendSign * Mathf.Acos(cosA);

            joint = root + new Vector2(Mathf.Cos(jointAngle), Mathf.Sin(jointAngle)) * len1;
            Vector2 end = root + dir * clampedDist;

            PositionSeg(limb.upper, root, joint, thickness * 1.10f, zPos);
            PositionSeg(limb.lower, joint, end, thickness, zPos);
            return end;
        }

        private static void PositionSeg(Transform seg, Vector2 a, Vector2 b, float thickness, float zPos)
        {
            Vector2 d = b - a;
            float len = Mathf.Max(1f, d.magnitude);
            Place(seg, (a + b) * 0.5f, zPos, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f, new Vector3(thickness, len, 1f));
        }

        private static void Place(Transform t, Vector2 p, float z, float angle, Vector3 scale)
        {
            t.position = new Vector3(p.x, p.y, z);
            t.rotation = Quaternion.Euler(0f, 0f, angle);
            t.localScale = scale;
        }

        // ==================== PROCEDURAL SPRITE BAKING ====================

        private void CreateLizardParts()
        {
            Sprite upperHeadSprite = CreateHeadHalfSprite(true);
            Sprite lowerJawSprite = CreateHeadHalfSprite(false);

            float eyeR = 3.4f * cfg.eyeRadiusScale * VisualScale;
            Sprite eyeSprite = CreateSizedSprite(eyeR * 2.2f, eyeR * 2.0f, new Vector2(0.5f, 0.5f),
                (x, y) => Mathf.Sqrt(x * x + y * y) - eyeR);
            Sprite nostrilSprite = CreateSizedSprite(1.6f * VisualScale, 1.6f * VisualScale, new Vector2(0.5f, 0.5f),
                (x, y) => Mathf.Sqrt(x * x + y * y) - (cfg.glowingEyes ? 0.70f : 0.45f) * VisualScale);
            Sprite pillSprite = CreateUnitSprite(48, (x, y) => (Mathf.Sqrt((x / 0.5f) * (x / 0.5f) + (y / 0.5f) * (y / 0.5f)) - 1f) * 0.5f);

            Sprite haloSprite = BakeSprite(64, 64, 64f, new Vector2(0.5f, 0.5f), (x, y) => -1f, (wx, wy, d) =>
            {
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(wx * wx + wy * wy) * 2f);
                return new Color(1f, 1f, 1f, a * a);
            });

            Sprite upperLegSprite = CreatePaddedLegSpriteShaded(
                1.2f, 2.0f, 48,
                (x, y) => SdTaperedCapsule(new Vector2(x, y), new Vector2(0f, -0.50f), new Vector2(0f, 0.50f), 0.36f, 0.28f),
                (wx, wy, dist) => cfg.limbsMatchBodyDark ? cfg.bodyDarkColor : Color.Lerp(cfg.bodyDarkColor, Color.white, Ease((wy + 0.08f) / 0.58f)));

            Sprite lowerLegSprite = CreatePaddedLegSprite(
                1.2f, 2.0f, 48,
                (x, y) => SdTaperedCapsule(new Vector2(x, y), new Vector2(0f, -0.50f), new Vector2(0f, 0.50f), 0.30f, 0.24f));

            float pawScale = VisualScale * 1.45f;
            Vector2 pawWorldPivot = new Vector2(-1.4f * pawScale, 0.0f);
            Sprite pawSprite = BakeSpriteWithWorldBounds(
                -3.8f * pawScale, 8.2f * pawScale,
                -3.8f * pawScale, 4.8f * pawScale,
                TexelsPerUnit, pawWorldPivot,
                (x, y) =>
                {
                    Vector2 p = new Vector2(x, y) / pawScale;
                    float dPalm = SdTaperedCapsule(p, new Vector2(-1.8f, 0.0f), new Vector2(1.0f, 0.0f), 1.45f, 1.15f);
                    // Chunky, thick reptilian digits (doubled thickness, clean separation)
                    float dThumb = SdTaperedCapsule(p, new Vector2(-0.1f, 0.70f), new Vector2(2.8f, 3.50f), 0.85f, 0.46f);
                    float dFinger1 = SdTaperedCapsule(p, new Vector2(0.8f, 0.30f), new Vector2(6.6f, 0.80f), 0.92f, 0.48f);
                    float dFinger2 = SdTaperedCapsule(p, new Vector2(0.7f, -0.60f), new Vector2(6.0f, -2.40f), 0.88f, 0.46f);
                    float dDigits = Mathf.Min(dThumb, Mathf.Min(dFinger1, dFinger2));
                    return Mathf.Min(dPalm, dDigits) * pawScale;
                },
                (_, __, ___) => Color.white);

            haloTr = MakePart("LizHalo", haloSprite, cfg.primaryColor, 1, out haloSR);
            jetHaloTr = MakePart("LizJetHalo", haloSprite, cfg.primaryColor, 1, out jetHaloSR);
            jetHaloSR.enabled = false;

            lowerJawTr = MakePart("LizLowerJaw", lowerJawSprite, cfg.bodyDarkColor, 10, out lowerJawSR);
            lowerGlow = CreateGlowStrip("LizLowerGlow", lowerJawSprite, 11);
            upperHeadTr = MakePart("LizUpperHead", upperHeadSprite, cfg.bodyDarkColor, 13, out upperHeadSR);
            upperGlow = CreateGlowStrip("LizUpperGlow", upperHeadSprite, 14);
            eyeTr = MakePart("LizEye", eyeSprite, BodyDark, 16, out eyeSR);
            nostrilTr = MakePart("LizNostril", nostrilSprite, BodyDark, 16, out nostrilSR);

            tongueTr = MakePart("LizTongue", pillSprite, cfg.primaryColor, 5, out tongueSR);
            tongueSR.enabled = false;
            Sprite tongueTipSprite = CreateSizedSprite(4.2f * VisualScale, 4.2f * VisualScale, new Vector2(0.5f, 0.5f),
                (x, y) => Mathf.Sqrt(x * x + y * y) - 1.6f * VisualScale);
            tongueTipTr = MakePart("LizTongueTip", tongueTipSprite, cfg.primaryColor, 6, out tongueTipSR);
            tongueTipSR.enabled = false;

            // Yellow Antennae
            if (cfg.headAttachment == HeadAttachmentType.Antennae)
            {
                float antLen = 13.0f * 4f * VisualScale;
                Sprite antSprite = CreateIsoscelesTriangleSprite(antLen, 2.2f * VisualScale);
                for (int a = 0; a < AntennaCount; a++)
                    antennaTrs[a] = MakePart("YellowAntenna_" + a, antSprite, cfg.primaryColor, 15, out antennaSRs[a]);
            }

            // Dorsal attachments
            if (cfg.dorsalAttachment == DorsalAttachmentType.JumpRings)
            {
                float ringRad = 4.3f * VisualScale;
                float ringThick = 1.15f * VisualScale;
                Sprite cyanRingSprite = BakeSpriteWithWorldBounds(
                    -ringRad - ringThick - 1f, ringRad + ringThick + 1f,
                    -ringRad - ringThick - 1f, ringRad + ringThick + 1f,
                    TexelsPerUnit, Vector2.zero,
                    (x, y) => Mathf.Abs(Mathf.Sqrt(x * x + y * y) - ringRad) - ringThick * 0.5f,
                    (_, __, ___) => Color.white);
                for (int r = 0; r < CyanRingCount; r++)
                    cyanRingTrs[r] = MakePart("CyanRing_" + r, cyanRingSprite, cfg.primaryColor, 5, out cyanRingSRs[r]);
            }
            else if (cfg.dorsalAttachment != DorsalAttachmentType.None)
            {
                int count = cfg.dorsalRows * cfg.dorsalPerRow;
                dorsalTrs = new Transform[count];
                dorsalSRs = new SpriteRenderer[count];
                float dorsalLen = cfg.dorsalBaseLen * VisualScale;
                Sprite dorsalSprite = cfg.dorsalAttachment == DorsalAttachmentType.ShortSpikes
                    ? CreateSpikeSprite(dorsalLen, dorsalLen * cfg.dorsalWidthRatio)
                    : CreateTeardropSprite(dorsalLen, dorsalLen * cfg.dorsalWidthRatio, dorsalLen * cfg.dorsalCurveRatio, shadedRoot: true);
                for (int s = 0; s < count; s++)
                    dorsalTrs[s] = MakePart("DorsalFin_" + s, dorsalSprite, cfg.primaryColor, 4, out dorsalSRs[s]);
            }

            // Tail attachments
            if (cfg.tailAttachment == TailAttachmentType.SymmetricLeafScales)
            {
                float leafLen = 14.5f * VisualScale;
                float leafWid = 8.2f * VisualScale;
                Sprite cyanLeafSprite = BakeSpriteWithWorldBounds(
                    -leafWid * 0.65f - 1.5f, leafWid * 0.65f + 1.5f,
                    -1.2f, leafLen + 1.5f,
                    TexelsPerUnit, Vector2.zero,
                    (x, y) => SdSymmetricLeaf(x, y, leafLen, leafWid),
                    (_, __, d) =>
                    {
                        float edge = Mathf.Clamp01(-d / (0.9f * VisualScale));
                        float rim = Mathf.Lerp(0.68f, 1.0f, edge);
                        return new Color(rim, rim, rim, 1f);
                    });
                for (int i = 0; i < CyanLeafScaleCount; i++)
                    cyanLeafTrs[i] = MakePart("CyanLeafScale_" + i, cyanLeafSprite, cfg.primaryColor, 4, out cyanLeafSRs[i]);
            }
            else if (cfg.tailAttachment != TailAttachmentType.None)
            {
                int tCount = cfg.tailFinLengths.Length;
                tailFinTrs = new Transform[tCount];
                tailFinSRs = new SpriteRenderer[tCount];
                for (int k = 0; k < tCount; k++)
                {
                    float len = cfg.tailFinLengths[k] * VisualScale;
                    float widRatio = cfg.tailAttachment == TailAttachmentType.SmallFeathers ? 0.24f : 0.32f;
                    Sprite fin = CreateTeardropSprite(len, len * widRatio, cfg.tailFinCurvatures[k] * len, shadedRoot: true);
                    tailFinTrs[k] = MakePart("TailFin_" + k, fin, cfg.primaryColor, 3, out tailFinSRs[k]);
                }

                if (cfg.hasTailTipFin)
                {
                    float tipLen = cfg.tailTipFinLength * VisualScale;
                    Sprite tip = CreateTeardropSprite(tipLen, tipLen * 0.30f, tipLen * 0.34f, shadedRoot: true);
                    tailTipTr = MakePart("TailTipFin", tip, cfg.primaryColor, 3, out tailTipSR);
                }
            }

            legPairs = new LimbPair[4];
            for (int i = 0; i < 4; i++)
            {
                LimbPair leg = new LimbPair();
                leg.upper = MakePart("LizLegU" + i, upperLegSprite, cfg.primaryColor, 0, out leg.upperSR);
                leg.lower = MakePart("LizLegL" + i, lowerLegSprite, cfg.primaryColor, 0, out leg.lowerSR);
                leg.foot = MakePart("LizPaw" + i, pawSprite, cfg.primaryColor, 0, out leg.footSR);
                legPairs[i] = leg;
            }
        }

        private Sprite CreateHeadHalfSprite(bool upper)
        {
            float w = VisHeadLength;
            float h = upper ? UpperHeadHeight : LowerHeadHeight;
            float hw = w * 0.5f, hh = h * 0.5f;

            float rTR = upper ? FrontTopRadius : FrontLowerMouthCorner;
            float rBR = upper ? MouthCornerRadius : FrontBottomRadius;
            float rTL = upper ? RearTopRadius : RearLowerMouthCorner;
            float rBL = upper ? RearUpperJawRadius : RearBottomRadius;

            Vector2 worldPivot = new Vector2(-hw + RearAnchor * w, upper ? -hh : hh);
            bool hasHeadFins = upper && (cfg.headAttachment == HeadAttachmentType.CurvedMane || cfg.headAttachment == HeadAttachmentType.SleekFrills);

            float minX = hasHeadFins ? (-hw - (cfg.headFinMaxLen + 5f) * VisualScale) : (-hw - 1.5f * VisualScale);
            float maxX = hw + 1.5f * VisualScale;
            float minY = hasHeadFins ? (-hh - 10.0f * VisualScale) : (-hh - 1.5f * VisualScale);
            float maxY = hasHeadFins ? (hh + 12.0f * VisualScale) : (hh + 1.5f * VisualScale);

            return BakeSpriteWithWorldBounds(minX, maxX, minY, maxY, TexelsPerUnit, worldPivot,
                (x, y) =>
                {
                    float dBox = SdRoundedBox(x, y, hw, hh, rTR, rBR, rTL, rBL);
                    if (upper && x > -hw * 0.78f)
                    {
                        float slopeY = hh - (x + hw * 0.78f) * 0.13f;
                        dBox = Smax(dBox, y - slopeY, 1.5f * VisualScale);
                    }

                    if (!hasHeadFins) return dBox;

                    float dMin = dBox;
                    Vector2 p = new Vector2(x, y);
                    int finCount = cfg.headFinCount;
                    for (int r = 0; r < finCount; r++)
                    {
                        float t = finCount <= 1 ? 1f : r / (finCount - 1f);
                        Vector2 root = new Vector2(
                            -hw + Mathf.Lerp(6.0f, 8.8f, t) * VisualScale,
                            Mathf.Lerp(-hh * 0.60f, hh * 0.74f, t));

                        float angRad = Mathf.Lerp(cfg.headFinStartDeg, cfg.headFinEndDeg, t) * Mathf.Deg2Rad;
                        Vector2 dir = new Vector2(Mathf.Cos(angRad), Mathf.Sin(angRad));
                        Vector2 side = new Vector2(-dir.y, dir.x);

                        float finLen = Mathf.Lerp(cfg.headFinMinLen, cfg.headFinMaxLen, t) * VisualScale;
                        float finWidth = finLen * cfg.headFinWidthRatio;
                        float finCurve = Mathf.Lerp(0.18f, 0.42f, t) * finLen;

                        Vector2 local = new Vector2(Vector2.Dot(p - root, side), Vector2.Dot(p - root, dir));
                        float dFin = SdCurvedTeardrop(local.x, local.y, finLen, finWidth, finCurve);
                        dMin = Smin(dMin, dFin, 1.1f * VisualScale);
                    }
                    return dMin;
                },
                (wx, wy, dist) =>
                {
                    float relX = (wx + hw) / w;
                    if (cfg.glowingTeeth)
                    {
                        if (upper && relX > 0.16f && relX < 0.91f)
                        {
                            float env = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.16f, 0.24f, relX))
                                      * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.83f, 0.91f, relX));
                            float toothU = Mathf.Clamp01((relX - 0.18f) / 0.69f) * 6.5f;
                            float tri = 1f - Mathf.Abs(Mathf.Repeat(toothU, 1f) * 2f - 1f);
                            float mouthDist = wy + hh;
                            float toothDepth = (0.40f + Mathf.Pow(tri, 0.85f) * 2.50f * env) * VisualScale;
                            if (mouthDist < toothDepth) return Color.white;
                        }
                        else if (!upper && relX > 0.18f && relX < 0.90f)
                        {
                            float env = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.26f, relX))
                                      * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.82f, 0.90f, relX));
                            float toothU = Mathf.Clamp01((relX - 0.18f) / 0.69f) * 6.5f + 0.5f;
                            float tri = 1f - Mathf.Abs(Mathf.Repeat(toothU, 1f) * 2f - 1f);
                            float mouthDist = hh - wy;
                            float toothDepth = (0.30f + tri * 1.10f * env) * VisualScale;
                            if (mouthDist < toothDepth) return Color.white;
                        }
                        return cfg.bodyDarkColor;
                    }

                    if (upper && relX > 0.16f && relX < 0.91f)
                    {
                        float env = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.16f, 0.24f, relX))
                                  * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.83f, 0.91f, relX));
                        float toothU = Mathf.Clamp01((relX - 0.18f) / 0.69f) * 6.5f;
                        float tri = 1f - Mathf.Abs(Mathf.Repeat(toothU, 1f) * 2f - 1f);
                        float mouthDist = wy + hh;
                        float toothDepth = (0.45f + Mathf.Pow(tri, 0.85f) * 2.85f * env) * VisualScale;
                        if (mouthDist < toothDepth) return BodyDark;
                    }
                    else if (!upper && relX > 0.18f && relX < 0.90f)
                    {
                        float env = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.26f, relX))
                                  * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.82f, 0.90f, relX));
                        float toothU = Mathf.Clamp01((relX - 0.18f) / 0.69f) * 6.5f + 0.5f;
                        float tri = 1f - Mathf.Abs(Mathf.Repeat(toothU, 1f) * 2f - 1f);
                        float mouthDist = hh - wy;
                        float toothDepth = (0.35f + tri * 1.15f * env) * VisualScale;
                        if (mouthDist < toothDepth) return BodyDark;
                    }
                    return Color.white;
                });
        }

        private Sprite CreateSpikeSprite(float length, float width)
        {
            float rMax = width * 0.5f;
            return BakeSpriteWithWorldBounds(
                -rMax - 1f * VisualScale, rMax + 1f * VisualScale,
                -0.8f * VisualScale, length + 1.0f * VisualScale,
                TexelsPerUnit, Vector2.zero,
                (x, y) => SdTaperedCapsule(new Vector2(x, y), Vector2.zero, new Vector2(width * 0.25f, length), rMax, 0.15f * VisualScale),
                (wx, wy, dist) =>
                {
                    float t = Mathf.Clamp01(wy / length);
                    return Color.Lerp(cfg.bodyDarkColor, Color.white, Ease((t - 0.05f) / 0.25f));
                });
        }

        private Sprite CreateIsoscelesTriangleSprite(float length, float width)
        {
            float halfWidth = width * 0.5f;
            return BakeSpriteWithWorldBounds(
                -halfWidth - 1f, halfWidth + 1f,
                -1f, length + 1f,
                TexelsPerUnit, Vector2.zero,
                (x, y) => SdIsoscelesTriangle(new Vector2(x, y), length, width),
                (_, __, ___) => Color.white);
        }

        private static float SdIsoscelesTriangle(Vector2 p, float length, float width)
        {
            Vector2 leftBase = new Vector2(-width * 0.5f, 0f);
            Vector2 rightBase = new Vector2(width * 0.5f, 0f);
            Vector2 tip = new Vector2(0f, length);
            float distance = Mathf.Min(
                DistanceToSegment(p, leftBase, rightBase),
                Mathf.Min(DistanceToSegment(p, rightBase, tip), DistanceToSegment(p, tip, leftBase)));

            float halfWidthAtY = width * 0.5f * (1f - Mathf.Clamp01(p.y / length));
            bool inside = p.y >= 0f && p.y <= length && Mathf.Abs(p.x) <= halfWidthAtY;
            return inside ? -distance : distance;
        }

        private static float DistanceToSegment(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 segment = end - start;
            float t = Mathf.Clamp01(Vector2.Dot(point - start, segment) / segment.sqrMagnitude);
            return Vector2.Distance(point, start + segment * t);
        }

        private static float SdSymmetricLeaf(float x, float y, float length, float width)
        {
            if (y < 0f) return new Vector2(x, -y).magnitude;
            if (y > length) return new Vector2(x, y - length).magnitude;

            float v = Mathf.Clamp01(y / length);
            float rMax = width * 0.5f;

            float halfW;
            if (v < 0.38f)
            {
                float u = v / 0.38f;
                halfW = rMax * Mathf.Lerp(0.22f, 1.0f, Mathf.Sqrt(u));
            }
            else
            {
                float u = (v - 0.38f) / 0.62f;
                halfW = rMax * Mathf.Pow(Mathf.Max(0f, 1f - u), 1.25f);
            }

            return Mathf.Abs(x) - halfW;
        }

        private Sprite CreateTeardropSprite(float length, float width, float curve, bool shadedRoot)
        {
            float rMax = width * 0.5f;
            Vector2 endPt = TeardropPoint(1f, length, curve);
            Vector2 midPt = TeardropPoint(0.5f, length, curve);

            float minX = Mathf.Min(0f, Mathf.Min(midPt.x, endPt.x)) - rMax - 1.5f * VisualScale;
            float maxX = Mathf.Max(0f, Mathf.Max(midPt.x, endPt.x)) + rMax + 1.5f * VisualScale;
            float minY = -rMax * 0.15f - 1.0f * VisualScale;
            float maxY = Mathf.Max(length, endPt.y) + rMax + 1.5f * VisualScale;

            SignedDistance sd = (x, y) => SdCurvedTeardrop(x, y, length, width, curve);

            if (!shadedRoot)
                return BakeSpriteWithWorldBounds(minX, maxX, minY, maxY, TexelsPerUnit, Vector2.zero, sd, (_, __, ___) => Color.white);

            return BakeSpriteWithWorldBounds(minX, maxX, minY, maxY, TexelsPerUnit, Vector2.zero, sd, (wx, wy, dist) =>
            {
                float t = Mathf.Clamp01(new Vector2(wx, wy).magnitude / length);
                return Color.Lerp(cfg.bodyDarkColor, Color.white, Ease((t - 0.03f) / 0.18f));
            });
        }

        private static float SdCurvedTeardrop(float x, float y, float length, float width, float curve)
        {
            float best = 999f;
            const int segs = 22;
            float rMax = width * 0.5f;
            Vector2 pt = new Vector2(x, y);

            for (int i = 0; i < segs; i++)
            {
                float v0 = i / (float)segs;
                float v1 = (i + 1) / (float)segs;

                Vector2 p0 = TeardropPoint(v0, length, curve);
                Vector2 p1 = TeardropPoint(v1, length, curve);
                float r0 = TeardropProfile(v0, rMax);
                float r1 = TeardropProfile(v1, rMax);

                best = Mathf.Min(best, SdTaperedCapsule(pt, p0, p1, r0, r1));
            }
            return best;
        }

        private static Vector2 TeardropPoint(float v, float length, float curve)
        {
            float bendAngle = Mathf.Clamp((curve / Mathf.Max(0.001f, length)) * 2.0f, -1.25f, 1.25f);
            if (Mathf.Abs(bendAngle) < 0.001f)
                return new Vector2(0f, v * length);

            float radius = length / bendAngle;
            float theta = v * bendAngle;
            return new Vector2(radius * (1f - Mathf.Cos(theta)), radius * Mathf.Sin(theta));
        }

        private static float TeardropProfile(float v, float rMax)
        {
            const float vBulb = 0.78f;
            if (v <= vBulb)
            {
                float s = (vBulb - v) / vBulb;
                float taper = Mathf.Pow(Mathf.Max(0f, 1f - s), 1.8f);
                return rMax * (0.06f + 0.94f * taper);
            }
            float tCap = (v - vBulb) / (1.0f - vBulb);
            return rMax * Mathf.Sqrt(Mathf.Max(0f, 1f - tCap * tCap));
        }

        private GlowStrip CreateGlowStrip(string n, Sprite sprite, int sortOrder)
        {
            float ppu = sprite.pixelsPerUnit;
            float xMin = -sprite.pivot.x / ppu, xMax = (sprite.rect.width - sprite.pivot.x) / ppu;
            float yMin = -sprite.pivot.y / ppu, yMax = (sprite.rect.height - sprite.pivot.y) / ppu;
            float rearX = -RearAnchor * VisHeadLength, noseX = rearX + VisHeadLength;

            int cols = GlowColumns + 1;
            Vector3[] verts = new Vector3[cols * 2];
            Vector2[] uv = new Vector2[cols * 2];
            int[] tris = new int[GlowColumns * 6];
            GlowStrip g = new GlowStrip { colors = new Color[cols * 2], u = new float[cols] };

            for (int i = 0; i < cols; i++)
            {
                float f = i / (float)GlowColumns;
                float x = Mathf.Lerp(xMin, xMax, f);
                verts[i * 2] = new Vector3(x, yMin, 0f);
                verts[i * 2 + 1] = new Vector3(x, yMax, 0f);
                uv[i * 2] = new Vector2(f, 0f);
                uv[i * 2 + 1] = new Vector2(f, 1f);

                if (x >= rearX)
                    g.u[i] = Mathf.Max(0f, (x - noseX) / (rearX - noseX));
                else
                    g.u[i] = 1.0f + ((rearX - x) / VisHeadLength) * 0.45f;
            }
            for (int i = 0; i < GlowColumns; i++)
            {
                int b = i * 2, t = i * 6;
                tris[t] = b; tris[t + 1] = b + 1; tris[t + 2] = b + 2;
                tris[t + 3] = b + 2; tris[t + 4] = b + 1; tris[t + 5] = b + 3;
            }

            GameObject go = new GameObject(n);
            go.transform.SetParent(transform);
            spawnedObjects.Add(go);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            Material mat = new Material(Shader.Find("Sprites/Default"));
            mat.mainTexture = sprite.texture;
            mr.sharedMaterial = mat;
            mr.sortingOrder = sortOrder;

            g.mesh = new Mesh();
            g.mesh.MarkDynamic();
            g.mesh.vertices = verts;
            g.mesh.uv = uv;
            g.mesh.colors = g.colors;
            g.mesh.triangles = tris;
            mf.sharedMesh = g.mesh;
            g.tr = go.transform;
            owned.Add(mat);
            owned.Add(g.mesh);
            return g;
        }

        private Transform MakePart(string n, Sprite s, Color c, int sortOrder, out SpriteRenderer sr)
        {
            GameObject go = new GameObject(n);
            go.transform.SetParent(transform);
            spawnedObjects.Add(go);
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.color = c;
            sr.sortingOrder = sortOrder;
            return go.transform;
        }

        // ==================== PROCEDURAL MATH HELPERS ====================

        private static float Smax(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (a - b) / k);
            return Mathf.Lerp(b, a, h) + k * h * (1f - h);
        }

        private static float Smin(float a, float b, float k)
        {
            float h = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
            return Mathf.Lerp(b, a, h) - k * h * (1f - h);
        }

        private static float SdTaperedCapsule(Vector2 p, Vector2 a, Vector2 b, float r1, float r2)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
            return (pa - ba * h).magnitude - Mathf.Lerp(r1, r2, h);
        }

        private static float SdRoundedBox(float x, float y, float hw, float hh, float rTR, float rBR, float rTL, float rBL)
        {
            float r = x > 0f ? (y > 0f ? rTR : rBR) : (y > 0f ? rTL : rBL);
            float qx = Mathf.Abs(x) - hw + r;
            float qy = Mathf.Abs(y) - hh + r;
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            return Mathf.Min(Mathf.Max(qx, qy), 0f) + outside - r;
        }

        private Sprite CreatePaddedLegSprite(float worldW, float worldH, int resPerUnit, SignedDistance sd)
        {
            return CreatePaddedLegSpriteShaded(worldW, worldH, resPerUnit, sd, (_, __, ___) => Color.white);
        }

        private Sprite CreatePaddedLegSpriteShaded(float worldW, float worldH, int resPerUnit, SignedDistance sd, PixelShader shader)
        {
            int w = Mathf.CeilToInt(worldW * resPerUnit);
            int h = Mathf.CeilToInt(worldH * resPerUnit);
            return BakeSprite(w, h, resPerUnit, new Vector2(0.5f, 0.5f), sd, shader);
        }

        private Sprite CreateSizedSprite(float shapeW, float shapeH, Vector2 pivotFraction, SignedDistance sd)
        {
            return CreateSizedSpriteShaded(shapeW, shapeH, pivotFraction, sd, (_, __, ___) => Color.white);
        }

        private Sprite CreateSizedSpriteShaded(float shapeW, float shapeH, Vector2 pivotFraction, SignedDistance sd, PixelShader shader)
        {
            float shapePxW = shapeW * TexelsPerUnit;
            float shapePxH = shapeH * TexelsPerUnit;
            int w = Mathf.CeilToInt(shapePxW) + 4;
            int h = Mathf.CeilToInt(shapePxH) + 4;
            Vector2 pivot = new Vector2(
                ((w - shapePxW) * 0.5f + pivotFraction.x * shapePxW) / w,
                ((h - shapePxH) * 0.5f + pivotFraction.y * shapePxH) / h);
            return BakeSprite(w, h, TexelsPerUnit, pivot, sd, shader);
        }

        private Sprite CreateUnitSprite(int res, SignedDistance sd)
        {
            return BakeSprite(res, res, res, new Vector2(0.5f, 0.5f), sd, (_, __, ___) => Color.white);
        }

        private Sprite BakeSpriteWithWorldBounds(float minX, float maxX, float minY, float maxY, float pixelsPerUnit, Vector2 worldPivot, SignedDistance sd, PixelShader shader)
        {
            int w = Mathf.CeilToInt((maxX - minX) * pixelsPerUnit) + 4;
            int h = Mathf.CeilToInt((maxY - minY) * pixelsPerUnit) + 4;
            float cx = (minX + maxX) * 0.5f;
            float cy = (minY + maxY) * 0.5f;

            Vector2 pivot = new Vector2(
                0.5f + (worldPivot.x - cx) * pixelsPerUnit / w,
                0.5f + (worldPivot.y - cy) * pixelsPerUnit / h);

            return BakeSprite(w, h, pixelsPerUnit, pivot,
                (x, y) => sd(x + cx, y + cy),
                (wx, wy, d) => shader(wx + cx, wy + cy, d));
        }

        private Sprite BakeSprite(int w, int h, float pixelsPerUnit, Vector2 pivot, SignedDistance sd, PixelShader shader)
        {
            float aa = 1.25f / pixelsPerUnit;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float wy = (y + 0.5f - h * 0.5f) / pixelsPerUnit;
                for (int x = 0; x < w; x++)
                {
                    float wx = (x + 0.5f - w * 0.5f) / pixelsPerUnit;
                    float d = sd(wx, wy);
                    float alpha = Mathf.Clamp01(0.5f - d / aa);
                    Color c = shader(wx, wy, d);
                    px[y * w + x] = new Color32(
                        (byte)Mathf.RoundToInt(c.r * 255f),
                        (byte)Mathf.RoundToInt(c.g * 255f),
                        (byte)Mathf.RoundToInt(c.b * 255f),
                        (byte)Mathf.RoundToInt(alpha * c.a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(false);

            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, pixelsPerUnit);
            owned.Add(sprite);
            owned.Add(tex);
            return sprite;
        }

        private static Vector2 Dir(float degrees) =>
            new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        private static Vector2 Perp(Vector2 v) => new Vector2(-v.y, v.x);

        private Vector2 Dorsal(Vector2 tailwardTangent) =>
            new Vector2(tailwardTangent.y, -tailwardTangent.x) * (lizard.flipDirection >= 0 ? 1f : -1f);

        private static Color ScaleLuminance(Color baseHue, float luma)
        {
            if (luma <= 1f)
                return new Color(baseHue.r * luma, baseHue.g * luma, baseHue.b * luma, 1f);
            float t = Mathf.Clamp01((luma - 1f) * 0.85f);
            return Color.Lerp(baseHue, Color.white, t);
        }

        private static Color Tint(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
        private static Color Alpha(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }
}
