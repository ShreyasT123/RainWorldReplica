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
        private float SpeciesVisualScale => VisualScale * lizard.SpeciesLengthScale;
        private float VisTorsoLength => TorsoLength * SpeciesVisualScale;
        private float VisHeadLength => HeadLength * SpeciesVisualScale;
        private float VisTailLength => TailLength * SpeciesVisualScale;
        private float TailTipLength => 3.2f * SpeciesVisualScale;

        // Head (4:1 Upper/Lower, flush jaw alignment)
        private float HeadHeight => BaseHeadHeight * SpeciesVisualScale;
        private float UpperHeadHeight => HeadHeight * (4f / 5f);
        private float LowerHeadHeight => HeadHeight * (1f / 5f);
        private const float HeadRearOverhang = 0.08f;
        private const float JawHingeFraction = 0.10f;
        private const float RearAnchor = HeadRearOverhang + JawHingeFraction;

        private float FrontTopRadius => 3.4f * SpeciesVisualScale;
        private float MouthCornerRadius => 0.5f * SpeciesVisualScale;
        private float FrontBottomRadius => LowerHeadHeight * 0.12f;
        private float RearTopRadius => 2.6f * SpeciesVisualScale;
        private float RearUpperJawRadius => 4.2f * SpeciesVisualScale;
        private float RearBottomRadius => LowerHeadHeight * 0.48f;
        private float RearLowerMouthCorner => LowerHeadHeight * 0.32f;
        private float FrontLowerMouthCorner => 0.2f * SpeciesVisualScale;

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
        private const int CyanLeafScaleColumns = 4;
        private const int CyanLeafScalesPerCol = 6;
        private const int CyanLeafScaleCount = CyanLeafScaleColumns * CyanLeafScalesPerCol;
        private const float CyanTailScaleSize = 1.40f;
        private const int AntennaCount = 2;
        private const int JetParticlePoolSize = 24;

        private struct JetParticle
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector2 pos;
            public Vector2 lastPos;
            public Vector2 vel;
            public float life;
            public float maxLife;
            public float startSize;
            public float endSize;
        }

        // 90% limb bone lengths
        private float UpperLegLength => 12.87f * SpeciesVisualScale;
        private float LowerLegLength => 12.42f * SpeciesVisualScale;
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

        private class CachedSpeciesSprites
        {
            public Sprite upperHead, lowerJaw, eye, nostril, pill, halo;
            public Sprite topHead, topHeadFin, topYellowCone;
            public Sprite upperLeg, lowerLeg, paw, tongueTip;
            public Sprite antenna, cyanRing, dorsal, cyanLeaf, tailTip;
            public Sprite[] tailFins;
            public readonly List<Object> assets = new List<Object>();
        }

        private static readonly Dictionary<LizardSpecies, CachedSpeciesSprites> speciesSpriteCache =
            new Dictionary<LizardSpecies, CachedSpeciesSprites>();

        private Lizard lizard;
        private RWLifeBar lifeBar;
        private LizardVisualConfig cfg;
        private LizardSpecies builtSpecies;

        private TailSegment[] tail;
        private readonly float[] tailSegLengths = new float[TailCount];
        private readonly float[] tailStiffness = new float[TailCount];

        private readonly Vector2[] torsoBones = new Vector2[TorsoBoneCount];
        private readonly Vector2[] lastTorsoBones = new Vector2[TorsoBoneCount];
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
        private Transform[] tailFinLeftTrs = System.Array.Empty<Transform>();
        private SpriteRenderer[] tailFinLeftSRs = System.Array.Empty<SpriteRenderer>();
        private Transform[] tailFinRightTrs = System.Array.Empty<Transform>();
        private SpriteRenderer[] tailFinRightSRs = System.Array.Empty<SpriteRenderer>();
        private Transform tailTipTr;
        private SpriteRenderer tailTipSR;

        private readonly Transform[] cyanRingTrs = new Transform[CyanRingCount];
        private readonly SpriteRenderer[] cyanRingSRs = new SpriteRenderer[CyanRingCount];
        private readonly Transform[] cyanLeafTrs = new Transform[CyanLeafScaleCount];
        private readonly SpriteRenderer[] cyanLeafSRs = new SpriteRenderer[CyanLeafScaleCount];
        private readonly Transform[] antennaTrs = new Transform[AntennaCount];
        private readonly SpriteRenderer[] antennaSRs = new SpriteRenderer[AntennaCount];
        private JetParticle[] jetParticles;
        private int jetParticleCursor;

        private LimbPair[] legPairs;
        private readonly List<Object> owned = new List<Object>();
        private readonly List<GameObject> spawnedObjects = new List<GameObject>();

        private float breathPhase;
        private float glowPhase, lastGlowPhase, glowFront, glowBeat;
        private float jawNow, jawLast;
        private float currentDorsalView;
        private Transform topHeadTr, topEyeLTr, topEyeRTr, topNostrilLTr, topNostrilRTr;
        private SpriteRenderer topHeadSR, topEyeLSR, topEyeRSR, topNostrilLSR, topNostrilRSR;
        private GlowStrip topGlow;
        private readonly Transform[] topHeadFinTrs = new Transform[4];
        private readonly SpriteRenderer[] topHeadFinSRs = new SpriteRenderer[4];
        private readonly Transform[] topYellowConeTrs = new Transform[2];
        private readonly SpriteRenderer[] topYellowConeSRs = new SpriteRenderer[2];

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
                tail[i] = new TailSegment(p, cfg.tailRadii[i] * SpeciesVisualScale, tailSegLengths[i]);
                tail[i].airFriction = 0.88f;
            }

            ConfigureTailStiffness();

            for (int i = 0; i < TorsoBoneCount; i++)
            {
                torsoBones[i] = Vector2.Lerp(lizard.Head.pos, lizard.Hips.pos, i / (TorsoBoneCount - 1f));
                lastTorsoBones[i] = torsoBones[i];
            }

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
            jetParticles = null;
            jetParticleCursor = 0;
        }

        private void OnDestroy() => ClearVisualAssets();

        public static void ReleaseSharedSprites()
        {
            foreach (KeyValuePair<LizardSpecies, CachedSpeciesSprites> kv in speciesSpriteCache)
            {
                List<Object> assets = kv.Value.assets;
                for (int i = 0; i < assets.Count; i++)
                    if (assets[i] != null) Destroy(assets[i]);
            }
            speciesSpriteCache.Clear();
        }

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
            jetParticleCursor = 0;
            if (jetParticles != null)
            {
                for (int i = 0; i < jetParticles.Length; i++)
                {
                    jetParticles[i].life = 0f;
                    if (jetParticles[i].sr != null) jetParticles[i].sr.enabled = false;
                }
            }

            for (int i = 0; i < TorsoBoneCount; i++)
            {
                torsoBones[i] = Vector2.Lerp(lizard.Head.pos, lizard.Hips.pos, i / (TorsoBoneCount - 1f));
                lastTorsoBones[i] = torsoBones[i];
            }

            Vector2 p = lizard.Hips.pos;
            for (int i = 0; i < tail.Length; i++)
            {
                p.x += tailSegLengths[i];
                tail[i].Reset(p);
            }
        }

        // ==================== SIMULATION TICK (40 Hz) ====================

        public void UpdateTick()
        {
            if (lizard.consumed) return;

            bool dead = !lizard.alive;
            if (!dead)
            {
                breathPhase += 0.06f;
                lastGlowPhase = glowPhase;
                float glowRate = Mathf.Lerp(CalmGlowRate, AlertGlowRate, lizard.excitement);
                glowPhase += glowRate;
                if (glowPhase >= 1f) { glowPhase -= 1f; lastGlowPhase -= 1f; }
            }
            else
            {
                lastGlowPhase = glowPhase = 0f;
            }

            jawLast = jawNow;
            jawNow = dead ? 0.12f : lizard.jawOpen;

            Vector2 headVis, bodyVis, hipsVis;
            StretchChain(lizard.Head.pos, lizard.Body.pos, lizard.Hips.pos, out headVis, out bodyVis, out hipsVis);

            // Smooth torso bones in fixed 40Hz tick space (eliminates render-FPS dependence)
            Vector2 midSmooth = Vector2.Lerp(bodyVis, Vector2.Lerp(headVis, hipsVis, 0.40f), 0.35f);
            for (int i = 0; i < TorsoBoneCount; i++)
            {
                lastTorsoBones[i] = torsoBones[i];
                float t = i / (TorsoBoneCount - 1f);
                Vector2 a = Vector2.Lerp(headVis, midSmooth, t);
                Vector2 b = Vector2.Lerp(midSmooth, hipsVis, t);
                Vector2 target = Vector2.Lerp(a, b, t);
                torsoBones[i] = (i == 0) ? headVis : (i == TorsoBoneCount - 1 ? hipsVis : Vector2.Lerp(torsoBones[i], target, 0.52f));
            }

            if (lizard.aiState == LizardAIState.JetCharge && !dead)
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
                UpdateJetParticles(tail[TailCount - 1].pos, lizard.jetDir);
                return;
            }

            Vector2 rawTailDir = (lizard.Hips.pos - lizard.Body.pos).normalized;
            Vector2 backDir = new Vector2(-lizard.flipDirection, 0f);
            if (rawTailDir.sqrMagnitude < 0.01f) rawTailDir = backDir;

            bool limp = dead || lizard.stunTimer > 0;
            bool airborne = lizard.isAirborne;
            Vector2 tailDir = Vector2.Lerp(rawTailDir, backDir, (limp || airborne) ? 0f : 0.35f).normalized;
            float speedFactor = Mathf.Clamp01(lizard.Body.vel.magnitude / 4.5f);
            Vector2 tailPerp = new Vector2(-tailDir.y, tailDir.x);

            // Dead/stunned tails have zero muscle tone; airborne tails trail passively from inertia & drag
            float pushStrength = limp ? 0f : (airborne ? 0.04f : 0.40f);
            RWRoom room = lizard.room;

            for (int i = 0; i < tail.Length; i++)
            {
                Vector2 push = Vector2.zero;
                if (pushStrength > 0f)
                {
                    float wave = Mathf.Sin(lizard.walkCycle - i * 0.55f) * (0.12f + speedFactor * 0.32f);
                    float idleSway = airborne ? 0f : Mathf.Sin(breathPhase * 0.7f - i * 0.45f) * 0.07f;
                    float droop = -0.045f * i;
                    push = (tailDir * (0.42f + speedFactor * 0.30f) + tailPerp * (wave + idleSway) + Vector2.up * (0.06f + droop))
                         * (pushStrength * (1f - i * 0.055f));
                }

                bool segInWater = room != null && room.hasWater && tail[i].pos.y < room.waterLevel &&
                    !(room.theme == RoomTheme.ConnectedWorld && tail[i].pos.y < 66f * RWRoom.TileSize);
                float segGrav = segInWater ? -room.gravity * 0.15f : room.gravity;
                float segDrag = segInWater ? 0.85f : 1.0f;

                Vector2 parent = (i == 0) ? hipsVis : tail[i - 1].pos;
                tail[i].Update(parent, push, segGrav, room, ignorePlatforms: false, dragMultiplier: segDrag);
            }

            UpdateTailSegmentConstraints(hipsVis, rawTailDir, limp, airborne);

            // Re-resolve tail terrain after bend clamping so segments never clip into floors or walls
            for (int i = 0; i < tail.Length; i++)
                tail[i].ResolveTerrain(room, ignorePlatforms: false);

            UpdateJetParticles(tail[TailCount - 1].pos, lizard.jetDir);
        }

        private void UpdateTailSegmentConstraints(Vector2 hipsAnchor, Vector2 baseTailDir, bool limp, bool airborne)
        {
            float maxBend = limp ? 45f : cfg.tailMaxBendDeg;
            float stiffScale = limp ? 0f : (airborne ? 0.15f : 0.5f);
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

                    if (stiffScale > 0f)
                    {
                        Vector2 straight = parentPos + prevDir * tailSegLengths[i];
                        tail[i].pos = Vector2.Lerp(tail[i].pos, straight, tailStiffness[i] * stiffScale);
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

        private void StretchChain(Vector2 head, Vector2 body, Vector2 hips, out Vector2 headVis, out Vector2 bodyVis, out Vector2 hipsVis)
        {
            // Keep visual torso centered on Body with bounded stretch so rear paws stay locked on physical footholds
            float chain = Vector2.Distance(head, body) + Vector2.Distance(body, hips);
            float k = chain > 1f ? Mathf.Clamp(VisTorsoLength / chain, 0.85f, 1.25f) : 1f;
            bodyVis = body;
            headVis = body + (head - body) * k;
            hipsVis = body + (hips - body) * k;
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

            bool dead = !lizard.alive;
            Vector2 headPos = Vector2.Lerp(lizard.Head.lastPos, lizard.Head.pos, timeStacker);
            Vector2 bodyPos = Vector2.Lerp(lizard.Body.lastPos, lizard.Body.pos, timeStacker);
            Vector2 hipsPos = Vector2.Lerp(lizard.Hips.lastPos, lizard.Hips.pos, timeStacker);

            float speedNorm = dead ? 0f : Mathf.Clamp01(lizard.Body.vel.magnitude / 4.5f);
            bool charging = !dead && lizard.aiState == LizardAIState.JetCharge;
            bool groundedBounce = !dead && !charging && !lizard.isAirborne;
            float strideBob = groundedBounce ? Mathf.Sin(lizard.walkCycle * 2f) * (0.45f * SpeciesVisualScale) * speedNorm : 0f;
            float breath = (dead || charging) ? 0f : Mathf.Sin(breathPhase) * 0.12f;

            Vector2 drawHead = headPos + new Vector2(0f, breath * 0.2f);
            Vector2 drawBody = bodyPos + new Vector2(0f, strideBob);
            Vector2 drawHips = hipsPos + new Vector2(0f, -strideBob * 0.5f);

            if (dead)
            {
                glowFront = 0f;
                glowBeat = 0f;
            }
            else
            {
                EvaluateGlow(Mathf.Repeat(Mathf.Lerp(lastGlowPhase, glowPhase, timeStacker), 1f));
            }

            Color activeCol;
            float bodyAlpha;
            lizard.GetActiveVisualState(cfg.primaryColor, out activeCol, out bodyAlpha);
            if (!dead && lizard.armorFlashTimer > 0) glowFront = FullFront;

            Vector2 headVis, bodyVis, hipsVis;
            StretchChain(drawHead, drawBody, drawHips, out headVis, out bodyVis, out hipsVis);
            BuildSpine(timeStacker, charging ? 0f : speedNorm);
            RebuildBodyTailMesh(bodyAlpha, activeCol);

            Vector2 neckVec = headVis - bodyVis;
            float neckAng = Mathf.Atan2(neckVec.y, neckVec.x) * Mathf.Rad2Deg;
            float headAng = Mathf.LerpAngle(neckAng, Mathf.LerpAngle(lizard.lastHeadLookAngle, lizard.headLookAngle, timeStacker), 0.78f);
            currentDorsalView = Mathf.SmoothStep(0.15f, 0.88f, Mathf.Abs(Mathf.Sin(lizard.rollAngle)));
            float jawInterp = Mathf.Lerp(jawLast, jawNow, timeStacker);

            DrawHead(headVis, headAng, activeCol, jawInterp, bodyAlpha, dead);
            DrawTongue(activeCol, bodyAlpha);

            if (cfg.headAttachment == HeadAttachmentType.Antennae)
                DrawAntennae(headVis, headAng, jawInterp, activeCol, bodyAlpha);

            if (cfg.hasJumpRings || cfg.dorsalAttachment == DorsalAttachmentType.JumpRings)
                DrawCyanJumpRings(activeCol, bodyAlpha);
            if (cfg.dorsalAttachment != DorsalAttachmentType.None && cfg.dorsalAttachment != DorsalAttachmentType.JumpRings)
                DrawDorsalAttachments(activeCol, bodyAlpha);

            if (cfg.tailAttachment == TailAttachmentType.SymmetricLeafScales)
                DrawCyanTailLeafScales(activeCol, bodyAlpha);
            else if (cfg.tailAttachment != TailAttachmentType.None)
                DrawTailFins(activeCol, bodyAlpha);

            DrawCyanJetExhaust(activeCol, dead);
            DrawJetParticles(timeStacker, activeCol, bodyAlpha);
            DrawLegs(bodyVis, hipsVis, timeStacker, activeCol, bodyAlpha);
        }

        // ==================== FAKE 3D CYLINDER PROJECTION ====================

        public Vector2 ProjectPerimeter(Vector2 spinePos, Vector2 normal, float radius, float angleDeg, out float depth)
        {
            float totalAngle = (angleDeg * Mathf.Deg2Rad) + lizard.rollAngle;
            float lateral = Mathf.Cos(totalAngle) * radius;
            depth = Mathf.Sin(totalAngle) * radius;
            return spinePos + normal * lateral;
        }

        // ==================== MULTI-BONE SPINE ====================

        private void BuildSpine(float timeStacker, float speedNorm)
        {
            for (int i = 0; i < TorsoBoneCount; i++)
                spinePts[i] = Vector2.Lerp(lastTorsoBones[i], torsoBones[i], timeStacker);
            for (int i = 0; i < TailCount; i++)
                spinePts[TorsoBoneCount + i] = Vector2.Lerp(tail[i].lastPos, tail[i].pos, timeStacker);

            float thick = cfg.torsoThicknessScale * SpeciesVisualScale;
            Vector2 fallback = new Vector2(-lizard.flipDirection, 0f);

            // Only apply lateral S-wave when viewing the dorsal plane (climbing walls, ceilings, or vertical poles);
            // keep i=0 locked at 0 so the neck never detaches from the skull.
            bool applyLateralWave = (lizard.isClimbingWall || lizard.isClimbingCeiling || lizard.isClimbingVertPole) && speedNorm > 0.01f;
            if (applyLateralWave)
            {
                for (int i = 1; i < SpinePointCount; i++)
                {
                    Vector2 t = (i == SpinePointCount - 1) ? (spinePts[i] - spinePts[i - 1]) : (spinePts[i + 1] - spinePts[i - 1]);
                    Vector2 tan = t.sqrMagnitude > 0.0001f ? t.normalized : fallback;
                    float neckTaper = Mathf.Clamp01(i / 2f);
                    float wave = Mathf.Sin(lizard.walkCycle - i * 0.55f) * (1.8f * SpeciesVisualScale * speedNorm) * neckTaper;
                    spinePts[i] += Perp(tan) * wave;
                }
            }

            spineCum[0] = 0f;
            for (int i = 0; i < SpinePointCount; i++)
            {
                Vector2 t = (i == 0) ? (spinePts[1] - spinePts[0])
                          : (i == SpinePointCount - 1) ? (spinePts[i] - spinePts[i - 1])
                          : (spinePts[i + 1] - spinePts[i - 1]);
                spineTans[i] = t.sqrMagnitude > 0.0001f ? t.normalized : fallback;
                spineRads[i] = cfg.spineRadii[i] * thick;
                if (i > 0) spineCum[i] = spineCum[i - 1] + Vector2.Distance(spinePts[i], spinePts[i - 1]);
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

        private void RebuildBodyTailMesh(float bodyAlpha, Color activeCol)
        {
            Color c = Alpha(cfg.bodyDarkColor, bodyAlpha);
            for (int i = 0; i < SpinePointCount; i++)
            {
                Vector2 perp = Perp(spineTans[i]);
                meshVerts[i * 2] = spinePts[i] + perp * spineRads[i];
                meshVerts[i * 2 + 1] = spinePts[i] - perp * spineRads[i];
                Color pointColor = c;
                if (lizard.species == LizardSpecies.Cyan && i >= TorsoBoneCount - 1)
                {
                    float tailFraction = Mathf.InverseLerp(TorsoBoneCount - 1, SpinePointCount - 1, i);
                    float endGradient = Ease(Mathf.InverseLerp(0.05f, 1f, tailFraction));
                    Color gradientColor = Color.Lerp(c, Alpha(activeCol, bodyAlpha), endGradient * 0.82f);
                    pointColor = Color.Lerp(gradientColor, Alpha(Color.white, bodyAlpha),
                        endGradient * (0.12f + glowBeat * 0.20f));
                }
                meshColors[i * 2] = pointColor;
                meshColors[i * 2 + 1] = pointColor;
            }

            int last = SpinePointCount - 1;
            meshVerts[SpinePointCount * 2] = spinePts[last] + spineTans[last] * TailTipLength;
            meshColors[SpinePointCount * 2] = lizard.species == LizardSpecies.Cyan
                ? Color.Lerp(Alpha(activeCol, bodyAlpha), Alpha(Color.white, bodyAlpha), 0.25f + glowBeat * 0.20f)
                : c;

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

        private void SetTopHeadVisible(bool visible)
        {
            if (topHeadSR.enabled != visible)
            {
                topHeadSR.enabled = visible;
                topGlow.tr.gameObject.SetActive(visible);
                topEyeLSR.enabled = false;
                topEyeRSR.enabled = false;
                topNostrilLSR.enabled = visible;
                topNostrilRSR.enabled = visible;
            }
            if (cfg.headAttachment == HeadAttachmentType.Antennae)
            {
                for (int a = 0; a < 2; a++)
                    if (topYellowConeSRs[a] != null) topYellowConeSRs[a].enabled = visible;
            }
            else
            {
                int activeCount = cfg.headAttachment == HeadAttachmentType.PointedRods ? 2 : 4;
                for (int f = 0; f < 4; f++)
                    if (topHeadFinSRs[f] != null) topHeadFinSRs[f].enabled = visible && f < activeCount;
            }
        }

        private void SetSideHeadVisible(bool visible)
        {
            if (upperHeadSR.enabled != visible)
            {
                upperHeadSR.enabled = visible;
                lowerJawSR.enabled = visible;
                upperGlow.tr.gameObject.SetActive(visible);
                lowerGlow.tr.gameObject.SetActive(visible);
                eyeSR.enabled = visible;
                nostrilSR.enabled = visible;
            }
        }

        private void DrawHead(Vector2 neck, float headAng, Color lit, float jawOpen, float bodyAlpha, bool dead)
        {
            bool showTop = currentDorsalView >= 0.48f;
            SetSideHeadVisible(!showTop);
            SetTopHeadVisible(showTop);

            if (showTop)
            {
                float topSquash = Mathf.Clamp(Mathf.InverseLerp(0.40f, 0.85f, currentDorsalView), 0.55f, 1.0f);
                Vector2 fwd = Dir(headAng);
                Vector2 side = Perp(fwd);
                Vector2 hinge = neck + fwd * (JawHingeFraction * VisHeadLength);
                Vector3 topScale = new Vector3(1f, topSquash, 1f);

                Place(topHeadTr, hinge, -0.97f, headAng, topScale);
                Place(topGlow.tr, hinge, -0.971f, headAng, topScale);
                topHeadSR.color = Alpha(cfg.bodyDarkColor, bodyAlpha);

                if (dead)
                    PaintSolidGlow(topGlow, Color.clear);
                else if (cfg.syncHeadFlashWithCharge)
                {
                    Color mouthGlow = ScaleLuminance(lit, Mathf.Lerp(0.85f, 1.35f, lizard.JetChargeProgress));
                    mouthGlow.a *= bodyAlpha;
                    PaintSolidGlow(topGlow, mouthGlow);
                }
                else
                {
                    PaintGlow(topGlow, lit, bodyAlpha);
                }

                // No eyes in top view; place nostrils only
                float cheekW = HeadHeight * 0.42f * cfg.headThicknessScale * topSquash;
                float nosAhead = VisHeadLength * 0.72f;
                Color nosCol = (!dead && cfg.glowingEyes)
                    ? Alpha(ScaleLuminance(lit, 0.95f + 0.3f * lizard.JetChargeProgress), bodyAlpha)
                    : Alpha(BodyDark, bodyAlpha);

                Place(topNostrilLTr, hinge + fwd * nosAhead + side * (cheekW * 0.42f), -1.05f, headAng, Vector3.one);
                Place(topNostrilRTr, hinge + fwd * nosAhead - side * (cheekW * 0.42f), -1.05f, headAng, Vector3.one);
                topNostrilLSR.color = nosCol;
                topNostrilRSR.color = nosCol;

                float rearEdgeW = HeadHeight * 0.50f * cfg.headThicknessScale * topSquash;
                if (cfg.headAttachment == HeadAttachmentType.Antennae)
                {
                    float alphaMult = lizard.isPackAlpha ? 1.35f : 0.95f;
                    float alert = (lizard.alive && lizard.antennaeAlertTimer > 0) ? 1f : 0f;
                    for (int a = 0; a < 2; a++)
                    {
                        float sgn = a == 0 ? 1f : -1f;
                        float quiver = lizard.alive ? Mathf.Sin(breathPhase * (alert > 0.5f ? 14f : 2.5f) + a * 1.8f) * (alert > 0.5f ? 8f : 2f) : 0f;
                        Vector2 root = hinge - fwd * (0.04f * VisHeadLength) + side * (sgn * rearEdgeW * 0.72f);
                        float coneAng = headAng + 180f - sgn * 26f + quiver;
                        Place(topYellowConeTrs[a], root, -0.96f, coneAng - 90f, new Vector3(sgn, alphaMult, 1f));
                        topYellowConeSRs[a].color = Alpha(lit, bodyAlpha);
                    }
                }
                else
                {
                    int activeCount = cfg.headAttachment == HeadAttachmentType.PointedRods ? 2 : 4;
                    float flare = lizard.aggressionFlare * 8f;
                    for (int f = 0; f < activeCount; f++)
                    {
                        float sgn = (f % 2 == 0) ? 1f : -1f;
                        bool outer = f >= 2;
                        float spreadDeg = (activeCount == 2 ? 30f : (outer ? 44f : 22f)) + flare;
                        float backOff = outer ? 0.02f : 0.08f;
                        Vector2 root = hinge - fwd * (backOff * VisHeadLength) + side * (sgn * rearEdgeW * (outer ? 0.88f : 0.62f));
                        float finAng = headAng + 180f - sgn * spreadDeg;
                        float finScale = outer ? 1.05f : 0.88f;
                        Place(topHeadFinTrs[f], root, -0.96f, finAng - 90f, new Vector3(-sgn * finScale, finScale, 1f));
                        topHeadFinSRs[f].color = Alpha(lit, bodyAlpha);
                    }
                }
            }
            else
            {
                Vector2 forward = Dir(headAng);
                float sign = Mathf.Abs(forward.x) > 0.25f ? Mathf.Sign(forward.x) : (lizard.flipDirection >= 0 ? 1f : -1f);
                float open = Mathf.Clamp(jawOpen - 0.05f, 0f, 1.5f) * 38f;
                Vector2 up = Perp(forward) * sign;

                float jawCenterOffset = (UpperHeadHeight - LowerHeadHeight) * 0.38f * cfg.headThicknessScale;
                Vector2 hinge = neck - up * jawCenterOffset + forward * (JawHingeFraction * VisHeadLength);

                float upperAng = headAng + sign * open * 0.36f;
                float lowerAng = headAng - sign * open * 0.64f;
                float sideSquash = Mathf.Clamp(1f - currentDorsalView * 0.45f, 0.55f, 1f);
                Vector3 scale = new Vector3(1f, cfg.headThicknessScale * sign * sideSquash, 1f);

                Place(lowerJawTr, hinge, -0.96f, lowerAng, scale);
                Place(lowerGlow.tr, hinge, -0.961f, lowerAng, scale);
                Place(upperHeadTr, hinge, -0.97f, upperAng, scale);
                Place(upperGlow.tr, hinge, -0.971f, upperAng, scale);

                lowerJawSR.color = Alpha(cfg.bodyDarkColor, bodyAlpha);
                upperHeadSR.color = Alpha(cfg.bodyDarkColor, bodyAlpha);

                if (dead)
                {
                    PaintSolidGlow(lowerGlow, Color.clear);
                    PaintSolidGlow(upperGlow, Color.clear);
                }
                else if (cfg.syncHeadFlashWithCharge)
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
                Vector2 eyePos = hinge + fU * (VisHeadLength * 0.54f) + uU * (UpperHeadHeight * cfg.headThicknessScale * 0.40f * sideSquash);
                Place(eyeTr, eyePos, -1.05f, upperAng, Vector3.one);
                float eyeAlpha = bodyAlpha <= 0.01f ? 0f : Mathf.Max(bodyAlpha, 0.15f);
                eyeSR.color = (!dead && cfg.glowingEyes)
                    ? Alpha(ScaleLuminance(lit, 0.90f + 0.18f * Mathf.Sin(breathPhase * 2.1f) + 0.30f * lizard.JetChargeProgress), bodyAlpha)
                    : Alpha(BodyDark, eyeAlpha);

                Vector2 nostrilPos = hinge + fU * (VisHeadLength * 0.70f) + uU * (UpperHeadHeight * cfg.headThicknessScale * 0.22f * sideSquash);
                Place(nostrilTr, nostrilPos, -1.05f, upperAng, Vector3.one);
                nostrilSR.color = (!dead && cfg.glowingEyes) ? Alpha(ScaleLuminance(lit, 0.95f), bodyAlpha) : Alpha(BodyDark, bodyAlpha);
            }

            if (dead || bodyAlpha <= 0.01f) { haloSR.color = Color.clear; return; }

            Vector2 fH = Dir(headAng);
            float progress = cfg.syncHeadFlashWithCharge ? (0.35f + 0.65f * lizard.JetChargeProgress) : Mathf.Clamp01(glowFront / FullFront);
            float u = progress * 0.65f;
            Vector2 haloPos = neck + fH * ((1f - RearAnchor - u) * VisHeadLength);
            float halo = VisHeadLength * Mathf.Lerp(1.10f, 1.55f, progress);
            Place(haloTr, haloPos, -0.7f, 0f, new Vector3(halo, halo, 1f));
            haloSR.color = Alpha(lit, (cfg.syncHeadFlashWithCharge ? 0.14f : 0.24f) * progress * (1f + 0.5f * glowBeat) * bodyAlpha);
        }

        private void DrawAntennae(Vector2 neck, float headAng, float jawOpen, Color activeCol, float bodyAlpha)
        {
            Vector2 fHead = Dir(headAng);
            float sign = Mathf.Abs(fHead.x) > 0.25f ? Mathf.Sign(fHead.x) : (lizard.flipDirection >= 0 ? 1f : -1f);
            float open = Mathf.Clamp(jawOpen - 0.05f, 0f, 1.5f) * 38f;
            float upperAng = headAng + sign * open * 0.36f;

            Vector2 fU = Dir(upperAng);
            Vector2 uU = Perp(fU) * sign;
            float jawCenterOffset = (UpperHeadHeight - LowerHeadHeight) * 0.38f * cfg.headThicknessScale;
            Vector2 hinge = neck - uU * jawCenterOffset + fU * (JawHingeFraction * VisHeadLength);
            Vector2 baseRoot = hinge - fU * (0.04f * VisHeadLength) + uU * (UpperHeadHeight * cfg.headThicknessScale * 0.88f);

            float alert = (lizard.alive && lizard.antennaeAlertTimer > 0) ? 1f : 0f;
            float alphaMult = lizard.isPackAlpha ? 1.45f : 0.95f;

            for (int a = 0; a < AntennaCount; a++)
            {
                float quiver = lizard.alive
                    ? Mathf.Sin(breathPhase * (alert > 0.5f ? 14f : 2.5f) + a * 1.7f) * (alert > 0.5f ? 7.5f : 2.0f)
                    : 0f;
                float fan = (a == 0 ? 14f : 28f) * sign;
                float ang = upperAng + 180f - fan + quiver * sign;
                Vector2 offset = fU * (-a * 2.2f * SpeciesVisualScale);

                float lenScale = alphaMult * (a == 0 ? 1.0f : 0.85f);
                Place(antennaTrs[a], baseRoot + offset, -0.95f, ang - 90f, new Vector3(sign, lenScale, 1f));
                antennaSRs[a].color = Alpha(activeCol, bodyAlpha);
            }
        }

        private void DrawTongue(Color activeCol, float bodyAlpha)
        {
            if (!lizard.tongueActive || !lizard.alive)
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

            float lineThick = (lizard.tongueLatched ? 1.5f : 1.9f) * SpeciesVisualScale;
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

        private float GetSmoothRelativeRoll()
        {
            float baseRollDeg = lizard.flipDirection >= 0 ? 0f : 180f;
            float curRollDeg = lizard.rollAngle * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(baseRollDeg, curRollDeg) * Mathf.Deg2Rad;
        }

        private void DrawCyanJumpRings(Color activeCol, float bodyAlpha)
        {
            float charge = lizard.alive ? lizard.JetChargeProgress : 0f;
            float leapBoost = (lizard.alive && lizard.aiState == LizardAIState.JetLeaping) ? 0.35f : 0f;
            float relRoll = GetSmoothRelativeRoll();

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

                float lumaWave = lizard.alive ? (0.88f + 0.18f * Mathf.Sin(breathPhase * 2.3f + r * 1.15f)) : 0.40f;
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
            float charge = lizard.alive ? lizard.JetChargeProgress : 0f;
            float leapBoost = (lizard.alive && lizard.aiState == LizardAIState.JetLeaping) ? 0.30f : 0f;
            float relRoll = GetSmoothRelativeRoll();

            float tailStart = VisTorsoLength + VisTailLength * 0.20f;
            float tailEnd = VisTorsoLength + VisTailLength * 0.96f;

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
                Vector2 scaleRoot = pos + perp * (lateral * rad * 0.78f);

                // Lean scales slightly inward so they hug and taper along the tail.
                Vector2 dir = (tan - perp * (lateral * 0.18f)).normalized;

                float baseLuma = Mathf.Lerp(0.18f, lizard.alive ? 1.15f : 0.45f, Mathf.Pow(tipFrac, 1.35f));
                float fluct = lizard.alive ? Mathf.Sin(breathPhase * 3.2f - tipFrac * 6.0f + i * 1.3f) * (0.12f + 0.15f * tipFrac) : 0f;
                float luma = Mathf.Clamp(baseLuma + fluct + (charge * 0.45f + leapBoost) * (0.4f + 0.6f * tipFrac), 0.08f, 1.55f);

                const float sizeProfile = 1f; // Keep each cyan tail scale the same size from root to tip.
                float size = sizeProfile * (1f + charge * 0.18f) * 0.72f * CyanTailScaleSize;
                bool isNearSide = depth >= 0f;
                float z = isNearSide ? (-0.835f - depth * 0.001f) : (-0.805f - depth * 0.001f);
                cyanLeafSRs[i].sortingOrder = isNearSide ? 5 : 1;
                cyanLeafSRs[i].color = Alpha(ScaleLuminance(activeCol, luma), bodyAlpha);
                Place(cyanLeafTrs[i], scaleRoot, z, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f, new Vector3(size, size, 1f));
            }
        }

        private void DrawCyanJetExhaust(Color activeCol, bool dead)
        {
            float charge = dead ? 0f : lizard.JetChargeProgress;
            bool leaping = !dead && lizard.aiState == LizardAIState.JetLeaping;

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

        private void UpdateJetParticles(Vector2 tailTipPos, Vector2 jetDir)
        {
            if (jetParticles == null) return;

            for (int i = 0; i < jetParticles.Length; i++)
            {
                if (jetParticles[i].life <= 0f) continue;
                jetParticles[i].lastPos = jetParticles[i].pos;
                jetParticles[i].pos += jetParticles[i].vel;
                jetParticles[i].vel *= 0.89f;
                jetParticles[i].vel.y += 0.03f;
                jetParticles[i].life -= 1f;
            }

            if (!lizard.alive) return;
            if (lizard.aiState == LizardAIState.JetCharge && lizard.JetChargeProgress > 0.35f && lizard.SimTickCount % 2 == 0)
            {
                SpawnJetParticle(tailTipPos, -jetDir * Random.Range(1.2f, 2.8f) + Perp(jetDir) * Random.Range(-1.0f, 1.0f),
                    10f, 5.5f * SpeciesVisualScale, 1.5f * SpeciesVisualScale);
            }
            else if (lizard.aiState == LizardAIState.JetLeaping)
            {
                for (int p = 0; p < 2; p++)
                {
                    Vector2 spread = Perp(jetDir) * Random.Range(-1.8f, 1.8f);
                    Vector2 pVel = -jetDir * Random.Range(2.5f, 6.2f) + spread;
                    SpawnJetParticle(tailTipPos + spread * 0.5f, pVel,
                        Random.Range(12f, 19f), Random.Range(9f, 14f) * SpeciesVisualScale, 2.0f * SpeciesVisualScale);
                }
            }
        }

        private void SpawnJetParticle(Vector2 pos, Vector2 vel, float maxLife, float startSize, float endSize)
        {
            ref JetParticle pt = ref jetParticles[jetParticleCursor];
            jetParticleCursor = (jetParticleCursor + 1) % jetParticles.Length;
            pt.pos = pos;
            pt.lastPos = pos;
            pt.vel = vel;
            pt.life = maxLife;
            pt.maxLife = maxLife;
            pt.startSize = startSize;
            pt.endSize = endSize;
        }

        private void DrawJetParticles(float timeStacker, Color activeCol, float bodyAlpha)
        {
            if (jetParticles == null) return;
            for (int i = 0; i < jetParticles.Length; i++)
            {
                JetParticle pt = jetParticles[i];
                if (pt.life <= 0f)
                {
                    if (pt.sr.enabled) pt.sr.enabled = false;
                    continue;
                }
                if (!pt.sr.enabled) pt.sr.enabled = true;

                float t = 1f - Mathf.Clamp01(pt.life / pt.maxLife);
                Vector2 p = Vector2.Lerp(pt.lastPos, pt.pos, timeStacker);
                float sz = Mathf.Lerp(pt.startSize, pt.endSize, t);
                Place(pt.tr, p, -0.78f, 0f, new Vector3(sz, sz, 1f));
                Color col = Color.Lerp(Color.white, activeCol, Mathf.Clamp01(t * 1.4f));
                pt.sr.color = Alpha(col, (1f - t) * (1f - t) * 0.78f * bodyAlpha);
            }
        }

        private void DrawDorsalAttachments(Color col, float bodyAlpha)
        {
            float relRoll = GetSmoothRelativeRoll();
            bool topMode = currentDorsalView >= 0.35f;

            for (int s = 0; s < dorsalTrs.Length; s++)
            {
                int row = s % cfg.dorsalRows;
                float frac = (s / cfg.dorsalRows + 0.5f * row) / cfg.dorsalPerRow;
                float d = Mathf.Lerp(VisTorsoLength * 0.14f, VisTorsoLength * 0.94f, frac);

                Vector2 pos, tan;
                float rad;
                SampleSpine(d, out pos, out tan, out rad);

                Vector2 perp = Perp(tan);
                Vector2 dorsalBase = Dorsal(tan);
                float rowSide = row == 0 ? 1f : -1f;

                Vector2 sideRoot = pos + dorsalBase * (Mathf.Cos((row == 0 ? 0f : 32f) * Mathf.Deg2Rad + relRoll) * rad * 0.76f);
                Vector2 sideDir = (dorsalBase * (Mathf.Cos(relRoll) >= 0f ? 1f : -1f) * 0.72f + tan * 0.69f).normalized;

                Vector2 topRoot = pos + perp * (rowSide * rad * 0.52f);
                Vector2 topDir = (tan * 0.76f + perp * (rowSide * 0.65f)).normalized;

                float topBlend = topMode ? Mathf.InverseLerp(0.35f, 0.85f, currentDorsalView) : 0f;
                Vector2 root = Vector2.Lerp(sideRoot, topRoot, topBlend);
                Vector2 dir = Vector2.Lerp(sideDir, topDir, topBlend).normalized;
                float size = (row == 0 || topMode) ? Mathf.Lerp(1.25f, 0.68f, frac) : Mathf.Lerp(0.92f, 0.48f, frac);

                Place(dorsalTrs[s], root, -0.84f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f,
                    new Vector3((topMode ? -rowSide : -lizard.flipDirection) * size, size, 1f));
                dorsalSRs[s].sortingOrder = 4;
                dorsalSRs[s].color = Alpha(row == 0 || topMode ? col : Tint(col, 0.82f), bodyAlpha);
            }
        }

        private void DrawTailFins(Color col, float bodyAlpha)
        {
            float dStart = VisTorsoLength + VisTailLength * 0.70f;
            float dEnd = VisTorsoLength + VisTailLength * 0.90f;
            float topBlend = Mathf.InverseLerp(0.30f, 0.85f, currentDorsalView);

            for (int k = 0; k < tailFinLeftTrs.Length; k++)
            {
                Vector2 pos, tan;
                float rad;
                float frac = tailFinLeftTrs.Length <= 1 ? 0.5f : k / (tailFinLeftTrs.Length - 1f);
                SampleSpine(Mathf.Lerp(dStart, dEnd, frac), out pos, out tan, out rad);

                Vector2 dorsal = Dorsal(tan);
                Vector2 perp = Perp(tan);
                float lean = cfg.tailFinLeansDeg[k] * Mathf.Deg2Rad;

                Vector2 sideDir = (dorsal * Mathf.Cos(lean) + tan * Mathf.Sin(lean)).normalized;
                Vector2 sideRoot = pos + dorsal * (rad * 0.56f);

                // Fan left & right tail-fin rows symmetrically on both sides of the tail in top view
                for (int side = 0; side < 2; side++)
                {
                    float sgn = side == 0 ? 1f : -1f;
                    Transform tr = side == 0 ? tailFinLeftTrs[k] : tailFinRightTrs[k];
                    SpriteRenderer sr = side == 0 ? tailFinLeftSRs[k] : tailFinRightSRs[k];

                    Vector2 topRoot = pos + perp * (sgn * rad * 0.54f);
                    Vector2 topDir = (tan * Mathf.Sin(lean) + perp * (sgn * Mathf.Cos(lean))).normalized;

                    Vector2 root = Vector2.Lerp(sideRoot, topRoot, topBlend);
                    Vector2 dir = Vector2.Lerp(sideDir, topDir, topBlend).normalized;
                    float scaleX = side == 0 ? -1f : 1f;

                    Place(tr, root, side == 0 ? -0.83f : -0.835f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f,
                        new Vector3(topBlend > 0.4f ? scaleX : -lizard.flipDirection, 1f, 1f));
                    sr.color = Alpha(side == 0 || topBlend > 0.4f ? col : Tint(col, 0.78f), bodyAlpha);
                }
            }

            if (tailTipTr != null)
            {
                int last = SpinePointCount - 1;
                Vector2 tipTan = spineTans[last];
                Vector2 tipDir = (tipTan + Dorsal(tipTan) * (0.14f * (1f - topBlend))).normalized;
                Vector2 tipRoot = spinePts[last] - tipTan * (1.2f * SpeciesVisualScale);
                Place(tailTipTr, tipRoot, -0.83f, Mathf.Atan2(tipDir.y, tipDir.x) * Mathf.Rad2Deg - 90f,
                    new Vector3(-lizard.flipDirection, 1f, 1f));
                tailTipSR.color = Alpha(col, bodyAlpha);
            }
        }

        // ==================== LIMB IK & POLE CLIMBING ====================

        private void DrawLegs(Vector2 bodyVis, Vector2 hipsVis, float timeStacker, Color col, float bodyAlpha)
        {
            float legThickness = (lizard.species == LizardSpecies.Green ? 9.6f : 8.4f) * SpeciesVisualScale;
            bool climbingVert = lizard.isClimbingVertPole || lizard.isClimbingWall;
            bool trueTopTurn = lizard.jackknifing && currentDorsalView >= 0.65f;
            bool inAirOrStun = !lizard.alive || lizard.aiState == LizardAIState.Stunned || lizard.aiState == LizardAIState.JetLeaping || lizard.isAirborne;

            for (int i = 0; i < 4; i++)
            {
                LizardLimb limb = lizard.limbs[i];
                Vector2 visBase = limb.isFront ? bodyVis : hipsVis;
                Vector2 tan = limb.isFront ? spineTans[2] : spineTans[5];
                Vector2 spinePerp = Perp(tan);

                float depth;
                float angle = limb.sideBias * 85f;
                Vector2 root = ProjectPerimeter(visBase, spinePerp, 3.0f * SpeciesVisualScale, angle, out depth);
                if (!climbingVert && !lizard.isClimbingCeiling)
                    root += Dorsal(tan) * (2.2f * SpeciesVisualScale);

                Vector2 foot = Vector2.Lerp(limb.lastPos, limb.pos, timeStacker);

                if (!climbingVert && !lizard.isClimbingCeiling && !inAirOrStun && limb.mode != LimbMode.Dangle && !trueTopTurn)
                    foot.y = Mathf.Min(foot.y, root.y - 1.5f * SpeciesVisualScale);

                // Compute anatomically correct outward elbow/knee bend direction
                Vector2 diff = foot - root;
                Vector2 dir = diff.sqrMagnitude > 0.0001f ? diff.normalized : Vector2.down;
                float bendSign;
                if (lizard.isClimbingWall)
                {
                    // Bend knees/elbows outward into open air (away from the wall), never into solid rock
                    Vector2 wallOut = new Vector2(lizard.Body.contactPoint.x != 0 ? -lizard.Body.contactPoint.x : (lizard.Head.contactPoint.x != 0 ? -lizard.Head.contactPoint.x : -lizard.flipDirection), 0f);
                    bendSign = Vector2.Dot(Perp(dir), wallOut) >= 0f ? 1f : -1f;
                }
                else if (lizard.isClimbingVertPole || trueTopTurn)
                {
                    // Bend outward away from the spine/pole centerline regardless of whether foot is above or below root
                    Vector2 outSide = spinePerp * limb.sideBias;
                    bendSign = Vector2.Dot(Perp(dir), outSide) >= 0f ? 1f : -1f;
                }
                else
                {
                    // Ground & ceiling: front elbows bend backward, rear knees bend forward
                    bendSign = (limb.isFront ? -1f : 1f) * lizard.flipDirection;
                }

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
                    // Orient claws smoothly along the climb surface toward the grip point
                    float clawAng = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                    Place(leg.foot, end, zPos - 0.01f, clawAng, new Vector3(1f, limb.sideBias, 1f));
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

        // ==================== CACHED PROCEDURAL SPRITE BAKING ====================

        private CachedSpeciesSprites GetOrBuildSpeciesSprites()
        {
            if (speciesSpriteCache.TryGetValue(lizard.species, out CachedSpeciesSprites cached) && cached != null && cached.upperHead != null)
                return cached;

            cached = new CachedSpeciesSprites();
            List<Object> cacheAssets = cached.assets;

            cached.upperHead = CreateHeadHalfSprite(true, cacheAssets);
            cached.lowerJaw = CreateHeadHalfSprite(false, cacheAssets);
            cached.topHead = CreateTopViewHeadSprite(cacheAssets);
            if (cfg.headAttachment == HeadAttachmentType.PointedRods)
                cached.topHeadFin = CreatePointedRodSprite(13.5f * SpeciesVisualScale, 2.4f * SpeciesVisualScale, shadedRoot: true, cacheAssets);
            else if (cfg.headAttachment == HeadAttachmentType.SCurvePointed)
                cached.topHeadFin = CreateSCurvePointedSprite(15.5f * SpeciesVisualScale, 4.0f * SpeciesVisualScale, 4.6f * SpeciesVisualScale, shadedRoot: true, cacheAssets);
            else
                cached.topHeadFin = CreateTeardropSprite(13.5f * SpeciesVisualScale, 4.2f * SpeciesVisualScale, 3.8f * SpeciesVisualScale, shadedRoot: true, cacheAssets);
            cached.topYellowCone = CreateIsoscelesTriangleSprite(28.0f * SpeciesVisualScale, 3.2f * SpeciesVisualScale, cacheAssets);

            float eyeR = 3.4f * cfg.eyeRadiusScale * SpeciesVisualScale;
            cached.eye = CreateSizedSprite(eyeR * 2.2f, eyeR * 2.0f, new Vector2(0.5f, 0.5f),
                (x, y) => Mathf.Sqrt(x * x + y * y) - eyeR, cacheAssets);
            cached.nostril = CreateSizedSprite(1.6f * SpeciesVisualScale, 1.6f * SpeciesVisualScale, new Vector2(0.5f, 0.5f),
                (x, y) => Mathf.Sqrt(x * x + y * y) - (cfg.glowingEyes ? 0.70f : 0.45f) * SpeciesVisualScale, cacheAssets);
            cached.pill = CreateUnitSprite(48, (x, y) => (Mathf.Sqrt((x / 0.5f) * (x / 0.5f) + (y / 0.5f) * (y / 0.5f)) - 1f) * 0.5f, cacheAssets);

            cached.halo = BakeSprite(64, 64, 64f, new Vector2(0.5f, 0.5f), (x, y) => -1f, (wx, wy, d) =>
            {
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(wx * wx + wy * wy) * 2f);
                return new Color(1f, 1f, 1f, a * a);
            }, cacheAssets);

            cached.upperLeg = CreatePaddedLegSpriteShaded(
                1.2f, 2.0f, 48,
                (x, y) => SdTaperedCapsule(new Vector2(x, y), new Vector2(0f, -0.50f), new Vector2(0f, 0.50f), 0.36f, 0.28f),
                (wx, wy, dist) => cfg.limbsMatchBodyDark ? cfg.bodyDarkColor : Color.Lerp(cfg.bodyDarkColor, Color.white, Ease((wy + 0.08f) / 0.58f)),
                cacheAssets);

            cached.lowerLeg = CreatePaddedLegSprite(
                1.2f, 2.0f, 48,
                (x, y) => SdTaperedCapsule(new Vector2(x, y), new Vector2(0f, -0.50f), new Vector2(0f, 0.50f), 0.30f, 0.24f),
                cacheAssets);

            float pawScale = SpeciesVisualScale * 1.075f;
            Vector2 pawWorldPivot = new Vector2(-1.6f * pawScale, 0.0f);
            cached.paw = BakeSpriteWithWorldBounds(
                -5.0f * pawScale, 9.5f * pawScale,
                -5.2f * pawScale, 6.6f * pawScale,
                TexelsPerUnit, pawWorldPivot,
                (x, y) =>
                {
                    Vector2 p = new Vector2(x, y) / pawScale;
                    // Broad, chunky reptilian palm widening toward the knuckles
                    float dPalm = SdTaperedCapsule(p, new Vector2(-2.2f, 0.0f), new Vector2(1.8f, 0.0f), 2.05f, 2.45f);
                    // Bold, thick toes smoothly blended out of the palm
                    float dThumb = SdTaperedCapsule(p, new Vector2(-0.2f, 1.30f), new Vector2(3.4f, 4.20f), 1.55f, 0.85f);
                    float dFinger1 = SdTaperedCapsule(p, new Vector2(1.4f, 0.50f), new Vector2(7.0f, 1.00f), 1.65f, 0.88f);
                    float dFinger2 = SdTaperedCapsule(p, new Vector2(1.2f, -0.90f), new Vector2(6.2f, -2.80f), 1.58f, 0.85f);
                    float dDigits = Mathf.Min(dThumb, Mathf.Min(dFinger1, dFinger2));
                    return Smin(dPalm, dDigits, 0.45f) * pawScale;
                },
                (_, __, ___) => Color.white, cacheAssets);

            cached.tongueTip = CreateSizedSprite(4.2f * SpeciesVisualScale, 4.2f * SpeciesVisualScale, new Vector2(0.5f, 0.5f),
                (x, y) => Mathf.Sqrt(x * x + y * y) - 1.6f * SpeciesVisualScale, cacheAssets);

            if (cfg.headAttachment == HeadAttachmentType.Antennae)
            {
                float antLen = 13.0f * 4f * SpeciesVisualScale;
                cached.antenna = CreateIsoscelesTriangleSprite(antLen, 2.2f * SpeciesVisualScale, cacheAssets);
            }

            if (cfg.hasJumpRings || cfg.dorsalAttachment == DorsalAttachmentType.JumpRings)
            {
                float ringRad = 4.3f * SpeciesVisualScale;
                float ringThick = 1.15f * SpeciesVisualScale;
                cached.cyanRing = BakeSpriteWithWorldBounds(
                    -ringRad - ringThick - 1f, ringRad + ringThick + 1f,
                    -ringRad - ringThick - 1f, ringRad + ringThick + 1f,
                    TexelsPerUnit, Vector2.zero,
                    (x, y) => Mathf.Abs(Mathf.Sqrt(x * x + y * y) - ringRad) - ringThick * 0.5f,
                    (_, __, ___) => Color.white, cacheAssets);
            }
            if (cfg.dorsalAttachment != DorsalAttachmentType.None && cfg.dorsalAttachment != DorsalAttachmentType.JumpRings)
            {
                float dorsalLen = cfg.dorsalBaseLen * SpeciesVisualScale;
                if (cfg.dorsalAttachment == DorsalAttachmentType.ShortSpikes)
                    cached.dorsal = CreateSpikeSprite(dorsalLen, dorsalLen * cfg.dorsalWidthRatio, cacheAssets);
                else if (cfg.dorsalAttachment == DorsalAttachmentType.PointedRods)
                    cached.dorsal = CreatePointedRodSprite(dorsalLen, dorsalLen * cfg.dorsalWidthRatio, shadedRoot: true, cacheAssets);
                else if (cfg.dorsalAttachment == DorsalAttachmentType.SCurvePointed)
                    cached.dorsal = CreateSCurvePointedSprite(dorsalLen, dorsalLen * cfg.dorsalWidthRatio, dorsalLen * cfg.dorsalCurveRatio, shadedRoot: true, cacheAssets);
                else
                    cached.dorsal = CreateTeardropSprite(dorsalLen, dorsalLen * cfg.dorsalWidthRatio, dorsalLen * cfg.dorsalCurveRatio, shadedRoot: true, cacheAssets);
            }

            if (cfg.tailAttachment == TailAttachmentType.SymmetricLeafScales)
            {
                float leafLen = 17.0f * SpeciesVisualScale;
                float leafWid = 6.0f * SpeciesVisualScale;
                cached.cyanLeaf = BakeSpriteWithWorldBounds(
                    -leafWid * 0.65f - 1.5f, leafWid * 0.65f + 1.5f,
                    -1.4f, leafLen + 1.5f,
                    TexelsPerUnit, Vector2.zero,
                    (x, y) => SdSymmetricLeaf(x, y, leafLen, leafWid),
                    (_, __, d) =>
                    {
                        float edge = Mathf.Clamp01(-d / (0.9f * SpeciesVisualScale));
                        float rim = Mathf.Lerp(0.72f, 1.0f, edge);
                        return new Color(rim, rim, rim, 1f);
                    }, cacheAssets);
            }
            else if (cfg.tailAttachment != TailAttachmentType.None)
            {
                int tCount = cfg.tailFinLengths.Length;
                cached.tailFins = new Sprite[tCount];
                for (int k = 0; k < tCount; k++)
                {
                    float len = cfg.tailFinLengths[k] * SpeciesVisualScale;
                    float widRatio = cfg.tailAttachment == TailAttachmentType.SmallFeathers ? 0.24f : 0.30f;
                    cached.tailFins[k] = cfg.tailAttachment == TailAttachmentType.SCurvePointed
                        ? CreateSCurvePointedSprite(len, len * widRatio, cfg.tailFinCurvatures[k] * len, shadedRoot: true, cacheAssets)
                        : CreateTeardropSprite(len, len * widRatio, cfg.tailFinCurvatures[k] * len, shadedRoot: true, cacheAssets);
                }

                if (cfg.hasTailTipFin)
                {
                    float tipLen = cfg.tailTipFinLength * SpeciesVisualScale;
                    cached.tailTip = cfg.tailAttachment == TailAttachmentType.SCurvePointed
                        ? CreateSCurvePointedSprite(tipLen, tipLen * 0.28f, tipLen * 0.32f, shadedRoot: true, cacheAssets)
                        : CreateTeardropSprite(tipLen, tipLen * 0.30f, tipLen * 0.34f, shadedRoot: true, cacheAssets);
                }
            }

            speciesSpriteCache[lizard.species] = cached;
            return cached;
        }

        private void CreateLizardParts()
        {
            CachedSpeciesSprites sp = GetOrBuildSpeciesSprites();

            haloTr = MakePart("LizHalo", sp.halo, cfg.primaryColor, 1, out haloSR);
            jetHaloTr = MakePart("LizJetHalo", sp.halo, cfg.primaryColor, 1, out jetHaloSR);
            jetHaloSR.enabled = false;

            lowerJawTr = MakePart("LizLowerJaw", sp.lowerJaw, cfg.bodyDarkColor, 10, out lowerJawSR);
            lowerGlow = CreateGlowStrip("LizLowerGlow", sp.lowerJaw, 11);
            upperHeadTr = MakePart("LizUpperHead", sp.upperHead, cfg.bodyDarkColor, 13, out upperHeadSR);
            upperGlow = CreateGlowStrip("LizUpperGlow", sp.upperHead, 14);
            eyeTr = MakePart("LizEye", sp.eye, BodyDark, 16, out eyeSR);
            nostrilTr = MakePart("LizNostril", sp.nostril, BodyDark, 16, out nostrilSR);

            topHeadTr = MakePart("LizTopHead", sp.topHead, cfg.bodyDarkColor, 13, out topHeadSR);
            topGlow = CreateGlowStrip("LizTopGlow", sp.topHead, 14);
            topEyeLTr = MakePart("LizTopEyeL", sp.eye, BodyDark, 16, out topEyeLSR);
            topEyeRTr = MakePart("LizTopEyeR", sp.eye, BodyDark, 16, out topEyeRSR);
            topNostrilLTr = MakePart("LizTopNostrilL", sp.nostril, BodyDark, 16, out topNostrilLSR);
            topNostrilRTr = MakePart("LizTopNostrilR", sp.nostril, BodyDark, 16, out topNostrilRSR);
            if (cfg.headAttachment == HeadAttachmentType.Antennae)
            {
                for (int a = 0; a < 2; a++)
                    topYellowConeTrs[a] = MakePart("TopYellowCone_" + a, sp.topYellowCone, cfg.primaryColor, 15, out topYellowConeSRs[a]);
            }
            else
            {
                for (int f = 0; f < 4; f++)
                    topHeadFinTrs[f] = MakePart("TopHeadFin_" + f, sp.topHeadFin, cfg.primaryColor, 15, out topHeadFinSRs[f]);
            }

            tongueTr = MakePart("LizTongue", sp.pill, cfg.primaryColor, 5, out tongueSR);
            tongueSR.enabled = false;
            tongueTipTr = MakePart("LizTongueTip", sp.tongueTip, cfg.primaryColor, 6, out tongueTipSR);
            tongueTipSR.enabled = false;

            if (cfg.headAttachment == HeadAttachmentType.Antennae)
            {
                for (int a = 0; a < AntennaCount; a++)
                    antennaTrs[a] = MakePart("YellowAntenna_" + a, sp.antenna, cfg.primaryColor, 15, out antennaSRs[a]);
            }

            if (cfg.hasJumpRings || cfg.dorsalAttachment == DorsalAttachmentType.JumpRings)
            {
                for (int r = 0; r < CyanRingCount; r++)
                    cyanRingTrs[r] = MakePart("CyanRing_" + r, sp.cyanRing, cfg.primaryColor, 5, out cyanRingSRs[r]);
            }
            if (cfg.dorsalAttachment != DorsalAttachmentType.None && cfg.dorsalAttachment != DorsalAttachmentType.JumpRings)
            {
                int count = cfg.dorsalRows * cfg.dorsalPerRow;
                dorsalTrs = new Transform[count];
                dorsalSRs = new SpriteRenderer[count];
                for (int s = 0; s < count; s++)
                    dorsalTrs[s] = MakePart("DorsalFin_" + s, sp.dorsal, cfg.primaryColor, 4, out dorsalSRs[s]);
            }

            if (lizard.species == LizardSpecies.Cyan)
            {
                jetParticles = new JetParticle[JetParticlePoolSize];
                for (int p = 0; p < JetParticlePoolSize; p++)
                {
                    Transform pTr = MakePart("CyanJetParticle_" + p, sp.halo, cfg.primaryColor, 2, out SpriteRenderer pSr);
                    pSr.enabled = false;
                    jetParticles[p] = new JetParticle { tr = pTr, sr = pSr };
                }
            }

            if (cfg.tailAttachment == TailAttachmentType.SymmetricLeafScales)
            {
                for (int i = 0; i < CyanLeafScaleCount; i++)
                    cyanLeafTrs[i] = MakePart("CyanLeafScale_" + i, sp.cyanLeaf, cfg.primaryColor, 4, out cyanLeafSRs[i]);
            }
            else if (cfg.tailAttachment != TailAttachmentType.None)
            {
                int tCount = cfg.tailFinLengths.Length;
                tailFinLeftTrs = new Transform[tCount];
                tailFinLeftSRs = new SpriteRenderer[tCount];
                tailFinRightTrs = new Transform[tCount];
                tailFinRightSRs = new SpriteRenderer[tCount];
                for (int k = 0; k < tCount; k++)
                {
                    tailFinLeftTrs[k] = MakePart("TailFinL_" + k, sp.tailFins[k], cfg.primaryColor, 3, out tailFinLeftSRs[k]);
                    tailFinRightTrs[k] = MakePart("TailFinR_" + k, sp.tailFins[k], cfg.primaryColor, 3, out tailFinRightSRs[k]);
                }

                if (cfg.hasTailTipFin)
                    tailTipTr = MakePart("TailTipFin", sp.tailTip, cfg.primaryColor, 3, out tailTipSR);
            }

            legPairs = new LimbPair[4];
            for (int i = 0; i < 4; i++)
            {
                LimbPair leg = new LimbPair();
                leg.upper = MakePart("LizLegU" + i, sp.upperLeg, cfg.primaryColor, 0, out leg.upperSR);
                leg.lower = MakePart("LizLegL" + i, sp.lowerLeg, cfg.primaryColor, 0, out leg.lowerSR);
                leg.foot = MakePart("LizPaw" + i, sp.paw, cfg.primaryColor, 0, out leg.footSR);
                legPairs[i] = leg;
            }
        }

        private Sprite CreateTopViewHeadSprite(List<Object> assetBucket)
        {
            float w = VisHeadLength;
            float hw = w * 0.5f;
            float rearHalfW = HeadHeight * 0.62f * cfg.headThicknessScale;
            float noseHalfW = HeadHeight * 0.28f * cfg.headThicknessScale;
            Vector2 worldPivot = new Vector2(-hw + RearAnchor * w, 0f);

            return BakeSpriteWithWorldBounds(
                -hw - 2f * SpeciesVisualScale, hw + 2f * SpeciesVisualScale,
                -rearHalfW - 2f * SpeciesVisualScale, rearHalfW + 2f * SpeciesVisualScale,
                TexelsPerUnit, worldPivot,
                (x, y) =>
                {
                    float u = Mathf.Clamp01((x + hw) / w);
                    // Crisp trapezium with halved cheek & snout curvature
                    float curve = Mathf.Sin(u * Mathf.PI) * (0.5f * SpeciesVisualScale);
                    float halfW = Mathf.Lerp(rearHalfW, noseHalfW, Mathf.Pow(u, 0.92f)) + curve;
                    if (u > 0.90f)
                    {
                        float noseT = (u - 0.90f) / 0.10f;
                        halfW *= Mathf.Sqrt(Mathf.Max(0f, 1f - noseT * noseT * 0.45f));
                    }

                    float dy = Mathf.Abs(y) - halfW;
                    float dxRear = -hw - x;
                    float dxFront = x - hw;
                    if (x < -hw) return Mathf.Sqrt(dxRear * dxRear + Mathf.Max(0f, dy) * Mathf.Max(0f, dy));
                    if (x > hw) return Mathf.Sqrt(dxFront * dxFront + Mathf.Max(0f, dy) * Mathf.Max(0f, dy));
                    return Mathf.Max(dy, Mathf.Max(dxRear, dxFront));
                },
                (_, __, ___) => Color.white, assetBucket);
        }

        private Sprite CreateHeadHalfSprite(bool upper, List<Object> assetBucket)
        {
            float w = VisHeadLength;
            float h = upper ? UpperHeadHeight : LowerHeadHeight;
            float hw = w * 0.5f, hh = h * 0.5f;

            float rTR = upper ? FrontTopRadius : FrontLowerMouthCorner;
            float rBR = upper ? MouthCornerRadius : FrontBottomRadius;
            float rTL = upper ? RearTopRadius : RearLowerMouthCorner;
            float rBL = upper ? RearUpperJawRadius : RearBottomRadius;

            Vector2 worldPivot = new Vector2(-hw + RearAnchor * w, upper ? -hh : hh);
            bool hasHeadFins = upper && (
                cfg.headAttachment == HeadAttachmentType.CurvedMane ||
                cfg.headAttachment == HeadAttachmentType.SleekFrills ||
                cfg.headAttachment == HeadAttachmentType.PointedRods ||
                cfg.headAttachment == HeadAttachmentType.SCurvePointed);

            float minX = hasHeadFins ? (-hw - (cfg.headFinMaxLen + 5f) * SpeciesVisualScale) : (-hw - 1.5f * SpeciesVisualScale);
            float maxX = hw + 1.5f * SpeciesVisualScale;
            float minY = hasHeadFins ? (-hh - 10.0f * SpeciesVisualScale) : (-hh - 1.5f * SpeciesVisualScale);
            float maxY = hasHeadFins ? (hh + 12.0f * SpeciesVisualScale) : (hh + 1.5f * SpeciesVisualScale);

            return BakeSpriteWithWorldBounds(minX, maxX, minY, maxY, TexelsPerUnit, worldPivot,
                (x, y) =>
                {
                    float dBox = SdRoundedBox(x, y, hw, hh, rTR, rBR, rTL, rBL);
                    if (upper && x > -hw * 0.78f)
                    {
                        float slopeY = hh - (x + hw * 0.78f) * 0.13f;
                        dBox = Smax(dBox, y - slopeY, 1.5f * SpeciesVisualScale);
                    }

                    if (!hasHeadFins) return dBox;

                    float dMin = dBox;
                    Vector2 p = new Vector2(x, y);
                    int finCount = cfg.headFinCount;
                    for (int r = 0; r < finCount; r++)
                    {
                        float t = finCount <= 1 ? 1f : r / (finCount - 1f);
                        Vector2 root = new Vector2(
                            -hw + Mathf.Lerp(6.0f, 8.8f, t) * SpeciesVisualScale,
                            Mathf.Lerp(-hh * 0.60f, hh * 0.74f, t));

                        float angRad = Mathf.Lerp(cfg.headFinStartDeg, cfg.headFinEndDeg, t) * Mathf.Deg2Rad;
                        Vector2 dir = new Vector2(Mathf.Cos(angRad), Mathf.Sin(angRad));
                        Vector2 side = new Vector2(-dir.y, dir.x);

                        float finLen = Mathf.Lerp(cfg.headFinMinLen, cfg.headFinMaxLen, t) * SpeciesVisualScale;
                        float finWidth = finLen * cfg.headFinWidthRatio;
                        float finCurve = Mathf.Lerp(0.18f, 0.42f, t) * finLen;

                        Vector2 local = new Vector2(Vector2.Dot(p - root, side), Vector2.Dot(p - root, dir));
                        float dFin;
                        if (cfg.headAttachment == HeadAttachmentType.PointedRods)
                            dFin = SdPointedRod(local.x, local.y, finLen, finWidth);
                        else if (cfg.headAttachment == HeadAttachmentType.SCurvePointed)
                            dFin = SdSCurvedPointed(local.x, local.y, finLen, finWidth, finCurve);
                        else
                            dFin = SdCurvedTeardrop(local.x, local.y, finLen, finWidth, finCurve);
                        dMin = Smin(dMin, dFin, 1.1f * SpeciesVisualScale);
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
                            float toothDepth = (0.40f + Mathf.Pow(tri, 0.85f) * 2.50f * env) * SpeciesVisualScale;
                            if (mouthDist < toothDepth) return Color.white;
                        }
                        else if (!upper && relX > 0.18f && relX < 0.90f)
                        {
                            float env = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.26f, relX))
                                      * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.82f, 0.90f, relX));
                            float toothU = Mathf.Clamp01((relX - 0.18f) / 0.69f) * 6.5f + 0.5f;
                            float tri = 1f - Mathf.Abs(Mathf.Repeat(toothU, 1f) * 2f - 1f);
                            float mouthDist = hh - wy;
                            float toothDepth = (0.30f + tri * 1.10f * env) * SpeciesVisualScale;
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
                        float toothDepth = (0.45f + Mathf.Pow(tri, 0.85f) * 2.85f * env) * SpeciesVisualScale;
                        if (mouthDist < toothDepth) return BodyDark;
                    }
                    else if (!upper && relX > 0.18f && relX < 0.90f)
                    {
                        float env = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.26f, relX))
                                  * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.82f, 0.90f, relX));
                        float toothU = Mathf.Clamp01((relX - 0.18f) / 0.69f) * 6.5f + 0.5f;
                        float tri = 1f - Mathf.Abs(Mathf.Repeat(toothU, 1f) * 2f - 1f);
                        float mouthDist = hh - wy;
                        float toothDepth = (0.35f + tri * 1.15f * env) * SpeciesVisualScale;
                        if (mouthDist < toothDepth) return BodyDark;
                    }
                    return Color.white;
                }, assetBucket);
        }

        private Sprite CreateSpikeSprite(float length, float width, List<Object> assetBucket)
        {
            float rMax = width * 0.5f;
            return BakeSpriteWithWorldBounds(
                -rMax - 1f * SpeciesVisualScale, rMax + 1f * SpeciesVisualScale,
                -0.8f * SpeciesVisualScale, length + 1.0f * SpeciesVisualScale,
                TexelsPerUnit, Vector2.zero,
                (x, y) => SdTaperedCapsule(new Vector2(x, y), Vector2.zero, new Vector2(width * 0.25f, length), rMax, 0.15f * SpeciesVisualScale),
                (wx, wy, dist) =>
                {
                    float t = Mathf.Clamp01(wy / length);
                    return Color.Lerp(cfg.bodyDarkColor, Color.white, Ease((t - 0.05f) / 0.25f));
                }, assetBucket);
        }

        private Sprite CreateIsoscelesTriangleSprite(float length, float width, List<Object> assetBucket)
        {
            float halfWidth = width * 0.5f;
            return BakeSpriteWithWorldBounds(
                -halfWidth - 1f, halfWidth + 1f,
                -1f, length + 1f,
                TexelsPerUnit, Vector2.zero,
                (x, y) => SdIsoscelesTriangle(new Vector2(x, y), length, width),
                (_, __, ___) => Color.white, assetBucket);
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
            float rMax = width * 0.5f;
            if (y < 0f)
            {
                float cx = Mathf.Max(0f, Mathf.Abs(x) - 0.18f * rMax);
                return Mathf.Sqrt(cx * cx + y * y);
            }
            if (y > length)
                return new Vector2(x, y - length).magnitude;

            float v = Mathf.Clamp01(y / length);
            const float bellyV = 0.28f;

            float halfW;
            if (v < bellyV)
            {
                float u = v / bellyV;
                halfW = rMax * Mathf.Lerp(0.18f, 1.0f, Mathf.Sin(u * Mathf.PI * 0.5f));
            }
            else
            {
                float u = (v - bellyV) / (1f - bellyV);
                halfW = rMax * Mathf.Pow(Mathf.Cos(u * Mathf.PI * 0.5f), 1.35f);
            }

            return Mathf.Abs(x) - halfW;
        }

        private Sprite CreateTeardropSprite(float length, float width, float curve, bool shadedRoot, List<Object> assetBucket)
        {
            float rMax = width * 0.5f;
            Vector2 endPt = TeardropPoint(1f, length, curve);
            Vector2 midPt = TeardropPoint(0.5f, length, curve);

            float minX = Mathf.Min(0f, Mathf.Min(midPt.x, endPt.x)) - rMax - 1.5f * SpeciesVisualScale;
            float maxX = Mathf.Max(0f, Mathf.Max(midPt.x, endPt.x)) + rMax + 1.5f * SpeciesVisualScale;
            float minY = -rMax * 0.15f - 1.0f * SpeciesVisualScale;
            float maxY = Mathf.Max(length, endPt.y) + rMax + 1.5f * SpeciesVisualScale;

            SignedDistance sd = (x, y) => SdCurvedTeardrop(x, y, length, width, curve);

            if (!shadedRoot)
                return BakeSpriteWithWorldBounds(minX, maxX, minY, maxY, TexelsPerUnit, Vector2.zero, sd, (_, __, ___) => Color.white, assetBucket);

            return BakeSpriteWithWorldBounds(minX, maxX, minY, maxY, TexelsPerUnit, Vector2.zero, sd, (wx, wy, dist) =>
            {
                float t = Mathf.Clamp01(new Vector2(wx, wy).magnitude / length);
                return Color.Lerp(cfg.bodyDarkColor, Color.white, Ease((t - 0.03f) / 0.18f));
            }, assetBucket);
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

        private Sprite CreatePointedRodSprite(float length, float width, bool shadedRoot, List<Object> assetBucket)
        {
            float rMax = width * 0.5f;
            SignedDistance sd = (x, y) => SdPointedRod(x, y, length, width);
            return BakeSpriteWithWorldBounds(
                -rMax - 1.5f * SpeciesVisualScale, rMax + 1.5f * SpeciesVisualScale,
                -1.0f * SpeciesVisualScale, length + 1.5f * SpeciesVisualScale,
                TexelsPerUnit, Vector2.zero, sd,
                (wx, wy, d) =>
                {
                    if (!shadedRoot) return Color.white;
                    float t = Mathf.Clamp01(wy / length);
                    return Color.Lerp(cfg.bodyDarkColor, Color.white, Ease((t - 0.04f) / 0.18f));
                }, assetBucket);
        }

        private static float SdPointedRod(float x, float y, float length, float width)
        {
            float rMax = width * 0.5f;
            Vector2 pt = new Vector2(x, y);
            Vector2 p0 = Vector2.zero;
            Vector2 pMid = new Vector2(0f, length * 0.72f);
            Vector2 pTip = new Vector2(0f, length);
            float dShaft = SdTaperedCapsule(pt, p0, pMid, rMax, rMax * 0.85f);
            float dTip = SdTaperedCapsule(pt, pMid, pTip, rMax * 0.85f, rMax * 0.05f);
            return Mathf.Min(dShaft, dTip);
        }

        private Sprite CreateSCurvePointedSprite(float length, float width, float curve, bool shadedRoot, List<Object> assetBucket)
        {
            float rMax = width * 0.5f;
            float maxOffset = Mathf.Abs(curve) * 0.85f + rMax + 2.0f * SpeciesVisualScale;
            SignedDistance sd = (x, y) => SdSCurvedPointed(x, y, length, width, curve);

            return BakeSpriteWithWorldBounds(
                -maxOffset, maxOffset,
                -1.0f * SpeciesVisualScale, length + 1.5f * SpeciesVisualScale,
                TexelsPerUnit, Vector2.zero, sd,
                (wx, wy, d) =>
                {
                    if (!shadedRoot) return Color.white;
                    float t = Mathf.Clamp01(new Vector2(wx, wy).magnitude / length);
                    return Color.Lerp(cfg.bodyDarkColor, Color.white, Ease((t - 0.04f) / 0.18f));
                }, assetBucket);
        }

        private static float SdSCurvedPointed(float x, float y, float length, float width, float curve)
        {
            float best = 999f;
            const int segs = 20;
            float rMax = width * 0.5f;
            Vector2 pt = new Vector2(x, y);

            for (int i = 0; i < segs; i++)
            {
                float v0 = i / (float)segs;
                float v1 = (i + 1) / (float)segs;
                Vector2 p0 = SCurvePoint(v0, length, curve);
                Vector2 p1 = SCurvePoint(v1, length, curve);
                float r0 = SCurvePointedProfile(v0, rMax);
                float r1 = SCurvePointedProfile(v1, rMax);
                best = Mathf.Min(best, SdTaperedCapsule(pt, p0, p1, r0, r1));
            }
            return best;
        }

        private static Vector2 SCurvePoint(float v, float length, float curve)
        {
            float x = curve * (0.65f * Mathf.Sin(v * Mathf.PI * 1.65f) - 0.18f * v);
            return new Vector2(x, v * length);
        }

        private static float SCurvePointedProfile(float v, float rMax)
        {
            if (v < 0.16f)
                return rMax * Mathf.Lerp(0.55f, 1.0f, v / 0.16f);
            float u = (v - 0.16f) / 0.84f;
            return rMax * (0.04f + 0.96f * Mathf.Pow(Mathf.Max(0f, 1f - u), 1.18f));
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

        private Sprite CreatePaddedLegSprite(float worldW, float worldH, int resPerUnit, SignedDistance sd, List<Object> assetBucket)
        {
            return CreatePaddedLegSpriteShaded(worldW, worldH, resPerUnit, sd, (_, __, ___) => Color.white, assetBucket);
        }

        private Sprite CreatePaddedLegSpriteShaded(float worldW, float worldH, int resPerUnit, SignedDistance sd, PixelShader shader, List<Object> assetBucket)
        {
            int w = Mathf.CeilToInt(worldW * resPerUnit);
            int h = Mathf.CeilToInt(worldH * resPerUnit);
            return BakeSprite(w, h, resPerUnit, new Vector2(0.5f, 0.5f), sd, shader, assetBucket);
        }

        private Sprite CreateSizedSprite(float shapeW, float shapeH, Vector2 pivotFraction, SignedDistance sd, List<Object> assetBucket)
        {
            return CreateSizedSpriteShaded(shapeW, shapeH, pivotFraction, sd, (_, __, ___) => Color.white, assetBucket);
        }

        private Sprite CreateSizedSpriteShaded(float shapeW, float shapeH, Vector2 pivotFraction, SignedDistance sd, PixelShader shader, List<Object> assetBucket)
        {
            float shapePxW = shapeW * TexelsPerUnit;
            float shapePxH = shapeH * TexelsPerUnit;
            int w = Mathf.CeilToInt(shapePxW) + 4;
            int h = Mathf.CeilToInt(shapePxH) + 4;
            Vector2 pivot = new Vector2(
                ((w - shapePxW) * 0.5f + pivotFraction.x * shapePxW) / w,
                ((h - shapePxH) * 0.5f + pivotFraction.y * shapePxH) / h);
            return BakeSprite(w, h, TexelsPerUnit, pivot, sd, shader, assetBucket);
        }

        private Sprite CreateUnitSprite(int res, SignedDistance sd, List<Object> assetBucket)
        {
            return BakeSprite(res, res, res, new Vector2(0.5f, 0.5f), sd, (_, __, ___) => Color.white, assetBucket);
        }

        private Sprite BakeSpriteWithWorldBounds(float minX, float maxX, float minY, float maxY, float pixelsPerUnit, Vector2 worldPivot, SignedDistance sd, PixelShader shader, List<Object> assetBucket)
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
                (wx, wy, d) => shader(wx + cx, wy + cy, d), assetBucket);
        }

        private static Sprite BakeSprite(int w, int h, float pixelsPerUnit, Vector2 pivot, SignedDistance sd, PixelShader shader, List<Object> assetBucket)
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
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f),
                        (byte)Mathf.RoundToInt(alpha * Mathf.Clamp01(c.a) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(false);

            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, pixelsPerUnit);
            assetBucket.Add(sprite);
            assetBucket.Add(tex);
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
