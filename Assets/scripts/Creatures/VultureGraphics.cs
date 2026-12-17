using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public class VultureGraphics : MonoBehaviour
    {
        // Scale the 138-unit torso envelope to the measured 66 cm body height.
        private static readonly float OverallVisualScale =
            RWCreatureMeasurements.ToWorldUnits(RWCreatureMeasurements.VultureBodyHeightMeters) / 138f;
        private const float ThinFeatureScale = 0.55f;
        private Vulture v;
        private RWLifeBar lifeBar;

        // Five rounded, symmetric torso lobes create a starfish silhouette without a noisy edge.
        private Transform[] bodyLobes = new Transform[5];
        private Vector2[] lobeOffsets =
        {
            new Vector2(0f, 0f),
            new Vector2(-39f, 6f),
            new Vector2(39f, 6f),
            new Vector2(0f, -36f),
            new Vector2(0f, 33f)
        };
        private Vector2[] lobeScales =
        {
            new Vector2(120f, 114f),
            new Vector2(84f, 78f),
            new Vector2(84f, 78f),
            new Vector2(90f, 72f),
            new Vector2(33f, 66f)
        };

        private Transform headTr, maskTr, eyeTr, jawTr, tuskTopTr, tuskBotTr, shadowTr;
        private SpriteRenderer maskSR, shadowSR;
        private Transform jetLTr, jetRTr;

        // 3x larger, long 9-segment seamless pitch-black neck chain
        private const int NeckSegs = 9;
        private TailSegment[] neckChain = new TailSegment[NeckSegs];
        private Mesh neckMesh;
        private Vector3[] neckVerts;
        private Color[] neckCols;
        private Material ribbonMat;

        // Compensates for the overall visual scale to make the visible wingspan 1.5x wider.
        private const int WingSegs = 8;
        private const float WingSegLen = 26.25f * 2.4f;
        private TailSegment[][] wingChains = new TailSegment[2][];
        private Mesh[] wingMeshes = new Mesh[2];
        private Vector3[][] wingVerts = new Vector3[2][];
        private Color[][] wingCols = new Color[2][];

        // 10 distinct, 3.5x larger ribbon feathers per wing (5-node flexible strips)
        private const int FeathersPerWing = 10;
        private const int FeatherNodes = 5;
        private const float FeatherLengthMultiplier = 1.5f;
        private const float FeatherWidthMultiplier = 1.20f;
        // Includes the longest feather beyond the wing spine for the measured 2.8 m shoulder-to-tip length.
        private static float WingLengthMeasurementScale =>
            RWCreatureMeasurements.ToWorldUnits(RWCreatureMeasurements.VultureWingLengthMeters) /
            ((WingSegs * WingSegLen + 165f * FeatherLengthMultiplier) * OverallVisualScale);
        private struct FeatherRibbon
        {
            public Vector2[] pos;
            public Vector2[] lastPos;
            public Vector2[] vel;
            public float length;
            public float baseHalfWidth;
            public float sparFrac;
        }
        private FeatherRibbon[,] ribbons = new FeatherRibbon[2, FeathersPerWing];
        private Mesh[] wingFeatherMeshes = new Mesh[2];
        private Vector3[][] featherVerts = new Vector3[2][];
        private Color[][] featherCols = new Color[2][];

        // 3x larger dangling lower appendages
        private static readonly int[] AppendageSegCounts = { 4, 6 };
        private const float AppendageSegLen = 20.4f;
        private TailSegment[][] appChains = new TailSegment[2][];
        private Mesh[] appMeshes = new Mesh[2];
        private Vector3[][] appVerts = new Vector3[2][];
        private Color[][] appCols = new Color[2][];

        // Smoke pool
        private struct GasPuff
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector2 pos, lastPos, vel;
            public float life, maxLife, rot, startScale, endScale;
        }
        private GasPuff[] gasPool;
        private int gasCursor;

        private readonly List<Texture2D> textures = new List<Texture2D>();
        private readonly List<Sprite> sprites = new List<Sprite>();
        private Vector2 lastBodyAnchor;
        private float breathPhase;

        // Dark authentic palette
        private readonly Color bodyCol = new Color(0.022f, 0.014f, 0.028f, 1f);
        private readonly Color cowlDarkGreen = new Color(0.20f, 0.24f, 0.12f, 1f);
        private readonly Color plumePurple = new Color(0.30f, 0.05f, 0.36f, 1f);
        private readonly Color featherGreen = new Color(0.18f, 0.27f, 0.11f, 1f);
        private readonly Color appMidDark = new Color(0.24f, 0.14f, 0.22f, 1f);
        private readonly Color appBeige = new Color(0.76f, 0.64f, 0.56f, 1f);
        private readonly Color maskBone = new Color(0.92f, 0.87f, 0.84f, 1f);
        private readonly Color eyeGreen = new Color(0.16f, 0.62f, 0.12f, 1f);

        private readonly Color smokeWhite = new Color(0.97f, 0.94f, 0.95f, 1f);
        private readonly Color smokePurple = new Color(0.56f, 0.16f, 0.44f, 1f);
        private readonly Color smokeDark = new Color(0.09f, 0.03f, 0.08f, 1f);

        public void Init(Vulture vulture)
        {
            this.v = vulture;
            lifeBar = gameObject.AddComponent<RWLifeBar>();
            lifeBar.Init(vulture);
            CreateVisuals();
            ReanchorAllChains();
        }

        private void ReanchorAllChains()
        {
            Vector2 bPos = v.Body.pos;
            Vector2 hPos = v.Head.pos;
            lastBodyAnchor = bPos;

            for (int s = 0; s < NeckSegs; s++)
                neckChain[s].Reset(Vector2.Lerp(bPos, hPos, (float)(s + 1) / NeckSegs));

            for (int w = 0; w < 2; w++)
            {
                float side = w == 0 ? -1f : 1f;
                Vector2 sh = bPos + new Vector2(side * 48f, 18f);
                for (int s = 0; s < WingSegs; s++)
                    wingChains[w][s].Reset(sh + new Vector2(side * (s + 1) * WingSegLen * WingLengthMeasurementScale,
                        24f * WingLengthMeasurementScale));

                for (int f = 0; f < FeathersPerWing; f++)
                {
                    ref FeatherRibbon r = ref ribbons[w, f];
                    Vector2 root = GetWingPoint(w, r.sparFrac, 1f);
                    Vector2 dir = new Vector2(side * 0.35f, -0.94f).normalized;
                    for (int n = 0; n < FeatherNodes; n++)
                    {
                        Vector2 p = root + dir * (r.length * n / (FeatherNodes - 1f));
                        r.pos[n] = p;
                        r.lastPos[n] = p;
                        r.vel[n] = Vector2.zero;
                    }
                }

                Vector2 appRoot = bPos + new Vector2(side * 30f, -42f);
                for (int s = 0; s < appChains[w].Length; s++)
                    appChains[w][s].Reset(appRoot + new Vector2(side * 6f, -(s + 1) * AppendageSegLen));
            }
        }

        private void OnDestroy()
        {
            if (neckMesh != null) Destroy(neckMesh);
            if (ribbonMat != null) Destroy(ribbonMat);
            for (int i = 0; i < 2; i++)
            {
                if (wingMeshes[i] != null) Destroy(wingMeshes[i]);
                if (wingFeatherMeshes[i] != null) Destroy(wingFeatherMeshes[i]);
                if (appMeshes[i] != null) Destroy(appMeshes[i]);
            }
            foreach (Sprite s in sprites) if (s != null) Destroy(s);
            foreach (Texture2D t in textures) if (t != null) Destroy(t);
        }

        public void UpdateTick()
        {
            breathPhase += 0.09f;
            Vector2 bPos = v.Body.pos;
            Vector2 hPos = v.Head.pos;

            Vector2 bodyDelta = bPos - lastBodyAnchor;
            if (bodyDelta.sqrMagnitude > 4000f)
            {
                ReanchorAllChains();
                bodyDelta = Vector2.zero;
            }
            lastBodyAnchor = bPos;

            float tight = v.tightSpaceAmount;
            float segLenScale = Mathf.Lerp(1.0f, 0.62f, tight);
            float activeWingSegLen = WingSegLen * segLenScale * WingLengthMeasurementScale;

            // 1. Long, thin 9-segment neck chain (scaled 3x)
            Vector2 neckChord = hPos - bPos;
            Vector2 neckPerp = neckChord.sqrMagnitude > 0.01f ? new Vector2(-neckChord.y, neckChord.x).normalized : Vector2.right;
            for (int s = 0; s < NeckSegs; s++)
            {
                float t = (float)(s + 1) / NeckSegs;
                Vector2 target = Vector2.Lerp(bPos, hPos, t) + neckPerp * (Mathf.Sin(t * Mathf.PI * 1.4f) * 21f * v.flipDirection * (1f - tight * 0.5f));
                Vector2 parent = (s == 0) ? bPos : neckChain[s - 1].pos;
                Vector2 pull = (target - neckChain[s].pos) * 0.44f;
                neckChain[s].Update(parent, pull, v.room.gravity * 0.06f, v.room);
            }
            EnforceChainLengths(bPos, neckChain, Mathf.Max(12.5f, neckChord.magnitude / NeckSegs), pinEnd: true, endTarget: hPos);

            // 2. 1.75x wingspan spines + feathers gradually increasing from torso to wingtip
            float flapVel = Mathf.Cos(v.wingPhase);
            for (int w = 0; w < 2; w++)
            {
                float side = w == 0 ? -1f : 1f;
                Vector2 shoulder = bPos + new Vector2(side * Mathf.Lerp(48f, 26f, tight), 18f);

                Vector2 prevPos = shoulder;
                for (int s = 0; s < WingSegs; s++)
                {
                    float sFrac = (float)(s + 1) / WingSegs;
                    Vector2 targetP;

                    if (v.walkingMode || tight > 0.25f)
                    {
                        Vector2 crawlTip = v.wingCrawlTarget[w];
                        float arch = Mathf.Sin(sFrac * Mathf.PI) * Mathf.Lerp(38f, 14f, tight);
                        Vector2 archDir = Vector2.up * (1f - tight * 0.5f);
                        targetP = Vector2.Lerp(shoulder, crawlTip, sFrac) + archDir * arch;
                    }
                    else
                    {
                        float localPhase = v.wingPhase - sFrac * 1.35f;
                        float localFlap = Mathf.Sin(localPhase);
                        float elevDeg = Mathf.Lerp(-55f, 72f, (localFlap + 1f) * 0.5f);
                        elevDeg += Mathf.Sin(sFrac * Mathf.PI) * 14f;

                        float worldDeg = (side > 0f) ? elevDeg : (180f - elevDeg);
                        float rad = worldDeg * Mathf.Deg2Rad;
                        Vector2 segDir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                        targetP = prevPos + segDir * activeWingSegLen;
                    }

                    Vector2 parent = (s == 0) ? shoulder : wingChains[w][s - 1].pos;
                    Vector2 steer = (targetP - wingChains[w][s].pos) * Mathf.Lerp(0.68f, 0.38f, sFrac);
                    wingChains[w][s].Update(parent, steer, v.room.gravity * 0.08f, v.room);
                    prevPos = wingChains[w][s].pos;
                }
                EnforceChainLengths(shoulder, wingChains[w], activeWingSegLen, pinEnd: false, endTarget: Vector2.zero);

                // Separated ribbon feathers (length gradually increases towards the wingtip)
                float featherLenScale = v.walkingMode ? Mathf.Lerp(0.68f, 0.34f, tight) : Mathf.Lerp(1.0f, 0.34f, tight);
                for (int f = 0; f < FeathersPerWing; f++)
                {
                    ref FeatherRibbon r = ref ribbons[w, f];
                    for (int n = 0; n < FeatherNodes; n++)
                        r.lastPos[n] = r.pos[n];

                    float t = (float)f / (FeathersPerWing - 1);
                    Vector2 root = GetWingPoint(w, r.sparFrac, 1f);
                    Vector2 sparTan = GetWingTangent(w, r.sparFrac);
                    r.pos[0] = root;

                    Vector2 trailPerp = new Vector2(sparTan.y * side, -sparTan.x * side);

                    Vector2 idealDir;
                    if (v.walkingMode || tight > 0.25f)
                    {
                        Vector2 inwardBody = (bPos - root).normalized;
                        idealDir = Vector2.Lerp(-sparTan, inwardBody, 0.35f + 0.35f * tight).normalized;
                    }
                    else if (t < 0.65f)
                    {
                        idealDir = Vector2.Lerp(trailPerp, sparTan, t * 0.25f).normalized;
                    }
                    else
                    {
                        float fanT = (t - 0.65f) / 0.35f;
                        idealDir = Vector2.Lerp(trailPerp, sparTan, Mathf.Lerp(0.16f, 0.92f, fanT)).normalized;
                    }

                    float activeLen = r.length * featherLenScale;
                    float segLen = activeLen / (FeatherNodes - 1);
                    Vector2 curvePerp = new Vector2(-idealDir.y, idealDir.x) * side;

                    for (int n = 1; n < FeatherNodes; n++)
                    {
                        float nf = (float)n / (FeatherNodes - 1);
                        r.pos[n] += bodyDelta * 0.55f;

                        float curlFactor = (v.walkingMode || tight > 0.25f)
                            ? Mathf.Lerp(8.0f, 22.0f, tight) * nf * nf
                            : (-flapVel * 6.5f + Mathf.Sin(v.wingPhase - t * 2f - nf * 1.4f) * 4.5f) * nf;
                        Vector2 idealNode = root + idealDir * (segLen * n) + curvePerp * curlFactor;

                        r.vel[n] = Vector2.Lerp(r.vel[n], (idealNode - r.pos[n]) * Mathf.Lerp(0.55f, 0.32f, nf), 0.40f);
                        r.vel[n].y -= v.room.gravity * 0.03f;
                        r.pos[n] += r.vel[n];

                        Vector2 d = r.pos[n] - r.pos[n - 1];
                        if (d.sqrMagnitude > 0.0001f)
                            r.pos[n] = r.pos[n - 1] + d.normalized * segLen;
                    }
                }

                // 2 dangling bottom appendages
                Vector2 appRoot = bPos + new Vector2(side * 30f, -42f);
                int segCount = appChains[w].Length;
                for (int s = 0; s < segCount; s++)
                {
                    Vector2 parent = (s == 0) ? appRoot : appChains[w][s - 1].pos;
                    float sway = Mathf.Sin(v.wingPhase * 0.7f + w * 2.1f - s * 0.6f) * 1.25f;
                    Vector2 push = tight > 0.25f
                        ? new Vector2(-v.flipDirection * 0.85f, -0.35f)
                        : new Vector2(side * 0.18f + sway, -0.88f);
                    appChains[w][s].Update(parent, push, v.room.gravity * 0.42f, v.room);
                }
                EnforceChainLengths(appRoot, appChains[w], AppendageSegLen * Mathf.Lerp(1f, 0.7f, tight), pinEnd: false, endTarget: Vector2.zero);
            }

            // Smoke particle simulation
            if (v.gasBurstTrigger)
            {
                for (int i = 0; i < 2; i++)
                {
                    Vector2 sp = v.gasBurstPos + new Vector2(Random.Range(-15f, 15f), Random.Range(-9f, 9f));
                    gasPool[gasCursor].pos = sp;
                    gasPool[gasCursor].lastPos = sp;
                    gasPool[gasCursor].vel = new Vector2(Random.Range(-3.5f, 3.5f), Random.Range(-9.5f, -4.5f));
                    gasPool[gasCursor].life = gasPool[gasCursor].maxLife;
                    gasPool[gasCursor].rot = Random.Range(0f, 360f);
                    gasPool[gasCursor].startScale = Random.Range(20f, 32f);
                    gasPool[gasCursor].endScale = Random.Range(65f, 95f);
                    gasCursor = (gasCursor + 1) % gasPool.Length;
                }
            }

            for (int i = 0; i < gasPool.Length; i++)
            {
                if (gasPool[i].life > 0f)
                {
                    gasPool[i].lastPos = gasPool[i].pos;
                    gasPool[i].pos += gasPool[i].vel;
                    gasPool[i].vel *= 0.93f;
                    gasPool[i].vel += new Vector2(Random.Range(-0.2f, 0.2f), -0.1f);
                    gasPool[i].life -= 1f;
                }
            }
        }

        private static void EnforceChainLengths(Vector2 root, TailSegment[] chain, float segLen, bool pinEnd, Vector2 endTarget)
        {
            for (int iter = 0; iter < 3; iter++)
            {
                if (pinEnd) chain[chain.Length - 1].pos = endTarget;
                Vector2 prev = root;
                for (int i = 0; i < chain.Length; i++)
                {
                    Vector2 d = chain[i].pos - prev;
                    float dist = d.magnitude;
                    if (dist > 0.0001f)
                        chain[i].pos = prev + (d / dist) * segLen;
                    prev = chain[i].pos;
                }
                if (pinEnd)
                {
                    chain[chain.Length - 1].pos = endTarget;
                    for (int i = chain.Length - 2; i >= 0; i--)
                    {
                        Vector2 d = chain[i].pos - chain[i + 1].pos;
                        float dist = d.magnitude;
                        if (dist > 0.0001f)
                            chain[i].pos = chain[i + 1].pos + (d / dist) * segLen;
                    }
                }
            }
        }

        public void DrawSprites(float timeStacker)
        {
            if (lifeBar != null) lifeBar.DrawBar();
            Vector2 bPos = Vector2.Lerp(v.Body.lastPos, v.Body.pos, timeStacker);
            Vector2 hPos = Vector2.Lerp(v.Head.lastPos, v.Head.pos, timeStacker);

            shadowTr.gameObject.SetActive(v.shadowAlpha > 0.02f);
            if (shadowTr.gameObject.activeSelf)
            {
                Vector2 shadowPos = ScaleVisualPoint(v.shadowPos, bPos);
                shadowTr.position = new Vector3(shadowPos.x, shadowPos.y, 4.2f);
                shadowSR.color = new Color(0.02f, 0.02f, 0.04f, v.shadowAlpha);
            }

            Vector2 neckDir = (hPos - bPos).normalized;
            if (neckDir.sqrMagnitude < 0.01f) neckDir = Vector2.down;
            float bodyTilt = Mathf.Atan2(neckDir.y, neckDir.x) * Mathf.Rad2Deg * 0.14f;
            Quaternion bRot = Quaternion.Euler(0f, 0f, bodyTilt);
            float breath = Mathf.Sin(breathPhase) * 2.7f;
            float bodySquish = Mathf.Lerp(1.0f, 0.72f, v.tightSpaceAmount);

            // Preserve the original five-lobe arrangement but use smooth circles for a clean contour.
            for (int i = 0; i < bodyLobes.Length; i++)
            {
                Vector2 off = bRot * (lobeOffsets[i] * bodySquish);
                float zLobe = i == 4 ? -0.805f : (-0.78f - i * 0.004f);
                Vector2 lobePos = ScaleVisualPoint(bPos + off, bPos);
                bodyLobes[i].position = new Vector3(lobePos.x, lobePos.y, zLobe);
                bodyLobes[i].rotation = bRot;
                bodyLobes[i].localScale = new Vector3(
                    (lobeScales[i].x + (i == 4 ? 0f : breath)) * bodySquish * OverallVisualScale,
                    (lobeScales[i].y - breath * 0.4f) * bodySquish * OverallVisualScale, 1f);
            }

            // Shoulder cowls
            Vector2 jetLOff = bRot * (new Vector2(-36f, 27f) * bodySquish);
            Vector2 jetROff = bRot * (new Vector2(36f, 27f) * bodySquish);
            Vector2 jetLPos = ScaleVisualPoint(bPos + jetLOff, bPos);
            Vector2 jetRPos = ScaleVisualPoint(bPos + jetROff, bPos);
            jetLTr.position = new Vector3(jetLPos.x, jetLPos.y, -0.798f);
            jetLTr.rotation = Quaternion.Euler(0f, 0f, bodyTilt + 5f);
            jetLTr.localScale = new Vector3(-78f * bodySquish * OverallVisualScale, 78f * bodySquish * OverallVisualScale, 1f);
            jetRTr.position = new Vector3(jetRPos.x, jetRPos.y, -0.798f);
            jetRTr.rotation = Quaternion.Euler(0f, 0f, bodyTilt - 5f);
            jetRTr.localScale = new Vector3(78f * bodySquish * OverallVisualScale, 78f * bodySquish * OverallVisualScale, 1f);

            // Seamless pitch-black neck ribbon
            Vector2 neckOrigin = bPos + neckDir * 16f;
            RebuildChainRibbon(neckOrigin, neckChain, neckMesh, neckVerts, neckCols,
                18.0f * bodySquish * ThinFeatureScale, 9.5f * ThinFeatureScale, bodyCol, bodyCol, timeStacker, bPos);

            // Head, mask, jaws, tusks, and eyes
            Vector2 aimDir = (v.lookTarget - hPos).normalized;
            if (aimDir.sqrMagnitude < 0.01f) aimDir = new Vector2(v.flipDirection, 0f);
            float hAng = Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg;
            float sign = v.flipDirection >= 0 ? 1f : -1f;
            Vector2 up = new Vector2(-aimDir.y, aimDir.x) * sign;

            Vector2 drawHeadPos = ScaleVisualPoint(hPos, bPos);
            headTr.position = new Vector3(drawHeadPos.x, drawHeadPos.y, -0.88f);
            headTr.rotation = Quaternion.Euler(0f, 0f, hAng);

            maskSR.gameObject.SetActive(v.hasMask);
            if (v.hasMask)
            {
                Vector2 maskPos = ScaleVisualPoint(hPos + aimDir * 13.5f, bPos);
                maskTr.position = new Vector3(maskPos.x, maskPos.y, -0.92f);
                maskTr.rotation = Quaternion.Euler(0f, 0f, hAng);
                maskSR.flipY = sign < 0;
            }

            Vector2 eyePos = ScaleVisualPoint(hPos + aimDir * 9.0f + up * 6.6f, bPos);
            Vector2 jawPos = ScaleVisualPoint(hPos + aimDir * 10.5f - up * 10.5f, bPos);
            eyeTr.position = new Vector3(eyePos.x, eyePos.y, -0.95f);
            jawTr.position = new Vector3(jawPos.x, jawPos.y, -0.89f);
            jawTr.rotation = Quaternion.Euler(0f, 0f, hAng - sign * v.jawOpen * 36f);

            float tuskDist = 12f + v.tuskExtend * 18f;
            Vector2 topTuskPos = ScaleVisualPoint(hPos + aimDir * tuskDist + up * 12.6f, bPos);
            Vector2 bottomTuskPos = ScaleVisualPoint(hPos + aimDir * tuskDist - up * 12.6f, bPos);
            tuskTopTr.position = new Vector3(topTuskPos.x, topTuskPos.y, -0.91f);
            tuskTopTr.rotation = Quaternion.Euler(0f, 0f, hAng - 90f + sign * 25f);
            tuskBotTr.position = new Vector3(bottomTuskPos.x, bottomTuskPos.y, -0.91f);
            tuskBotTr.rotation = Quaternion.Euler(0f, 0f, hAng - 90f - sign * 25f);

            // Expanded wings with thinner spines and feathers
            for (int w = 0; w < 2; w++)
            {
                float side = w == 0 ? -1f : 1f;
                Vector2 shoulder = bPos + new Vector2(side * Mathf.Lerp(48f, 26f, v.tightSpaceAmount), 18f);

                RebuildWingSmoothRibbon(shoulder, wingChains[w], wingMeshes[w], wingVerts[w], wingCols[w],
                    bodyCol, bodySquish * ThinFeatureScale, timeStacker, bPos);
                RebuildWingFeatherRibbons(w, timeStacker, bPos);

                Vector2 appRoot = bPos + new Vector2(side * 30f, -42f);
                RebuildAppendageRibbon(appRoot, appChains[w], appMeshes[w], appVerts[w], appCols[w],
                    w == 1, timeStacker, bPos);
            }

            // Smoke puffs
            for (int i = 0; i < gasPool.Length; i++)
            {
                if (gasPool[i].life > 0f)
                {
                    float age = 1f - (gasPool[i].life / gasPool[i].maxLife);
                    Vector2 gp = Vector2.Lerp(gasPool[i].lastPos, gasPool[i].pos, timeStacker);
                    gasPool[i].tr.gameObject.SetActive(true);
                    Vector2 drawPuffPos = ScaleVisualPoint(gp, bPos);
                    gasPool[i].tr.position = new Vector3(drawPuffPos.x, drawPuffPos.y, -0.70f);
                    gasPool[i].tr.rotation = Quaternion.Euler(0f, 0f, gasPool[i].rot + age * 35f);

                    float s = Mathf.Lerp(gasPool[i].startScale, gasPool[i].endScale, Mathf.Sqrt(age));
                    gasPool[i].tr.localScale = new Vector3(s * OverallVisualScale, s * OverallVisualScale, 1f);

                    Color puffCol;
                    if (age < 0.28f)
                        puffCol = Color.Lerp(smokeWhite, smokePurple, age / 0.28f);
                    else if (age < 0.65f)
                        puffCol = Color.Lerp(smokePurple, smokeDark, (age - 0.28f) / 0.37f);
                    else
                        puffCol = smokeDark;

                    puffCol.a = Mathf.Clamp01(1f - Mathf.Pow(age, 1.8f)) * 0.88f;
                    gasPool[i].sr.color = puffCol;
                }
                else
                {
                    gasPool[i].tr.gameObject.SetActive(false);
                }
            }

            if (v.droppedMask != null && v.droppedMask.activeInWorld)
            {
                if (v.droppedMask.tr == null)
                    v.droppedMask.tr = MakePart("DroppedVultureMask", maskSR.sprite, maskBone, new Vector3(66f, 57f, 1f), 11, out v.droppedMask.sr);

                bool isCarried = v.droppedMask.carried;
                v.droppedMask.tr.gameObject.SetActive(!isCarried);
                if (!isCarried)
                {
                    Vector2 mp = Vector2.Lerp(v.droppedMask.chunk.lastPos, v.droppedMask.chunk.pos, timeStacker);
                    v.droppedMask.tr.position = new Vector3(mp.x, mp.y, -1.35f);
                }
            }
            else if (v.droppedMask != null && v.droppedMask.tr != null)
            {
                v.droppedMask.tr.gameObject.SetActive(false);
            }
        }

        private void RebuildWingFeatherRibbons(int w, float timeStacker, Vector2 visualAnchor)
        {
            Vector3[] verts = featherVerts[w];
            Color[] cols = featherCols[w];
            float tight = v.tightSpaceAmount;
            float widthMult = ThinFeatureScale * (v.walkingMode ? 0.78f : 1.0f) * Mathf.Lerp(1.0f, 0.60f, tight);

            for (int f = 0; f < FeathersPerWing; f++)
            {
                ref FeatherRibbon r = ref ribbons[w, f];
                int baseV = f * FeatherNodes * 2;
                Vector2 root = GetWingPoint(w, r.sparFrac, timeStacker);

                for (int n = 0; n < FeatherNodes; n++)
                {
                    Vector2 p = n == 0 ? root : Vector2.Lerp(r.lastPos[n], r.pos[n], timeStacker);
                    Vector2 tan;
                    if (n == 0)
                        tan = Vector2.Lerp(r.lastPos[1], r.pos[1], timeStacker) - p;
                    else if (n == FeatherNodes - 1)
                        tan = p - Vector2.Lerp(r.lastPos[n - 1], r.pos[n - 1], timeStacker);
                    else
                        tan = Vector2.Lerp(r.lastPos[n + 1], r.pos[n + 1], timeStacker) - Vector2.Lerp(r.lastPos[n - 1], r.pos[n - 1], timeStacker);

                    Vector2 perp = tan.sqrMagnitude > 0.0001f ? new Vector2(-tan.y, tan.x).normalized : Vector2.right;
                    float vFrac = (float)n / (FeatherNodes - 1);

                    float widthCurve = Mathf.Lerp(0.82f, 1.12f, Mathf.Pow(vFrac, 1.8f));
                    float hw = r.baseHalfWidth * widthMult * widthCurve;

                    // Black -> Purple -> Dark Green tips
                    Color col;
                    if (vFrac < 0.48f)
                        col = bodyCol;
                    else if (vFrac < 0.82f)
                        col = Color.Lerp(bodyCol, plumePurple, Smooth((vFrac - 0.48f) / 0.34f));
                    else
                        col = Color.Lerp(plumePurple, featherGreen, Smooth((vFrac - 0.82f) / 0.18f));

                    int idx = baseV + n * 2;
                    verts[idx] = p + perp * hw;
                    verts[idx + 1] = p - perp * hw;
                    cols[idx] = col;
                    cols[idx + 1] = col;
                }
            }

            ScaleVisualVertices(verts, visualAnchor);
            wingFeatherMeshes[w].vertices = verts;
            wingFeatherMeshes[w].colors = cols;
            wingFeatherMeshes[w].RecalculateBounds();
        }

        private void RebuildAppendageRibbon(Vector2 root, TailSegment[] chain, Mesh mesh, Vector3[] verts, Color[] cols,
            bool isLongRight, float timeStacker, Vector2 visualAnchor)
        {
            int segCount = chain.Length;
            Vector2 prev = root;

            Vector2 firstCur = Vector2.Lerp(chain[0].lastPos, chain[0].pos, timeStacker);
            Vector2 rootDir = firstCur - root;
            if (rootDir.sqrMagnitude < 0.0001f) rootDir = Vector2.down;
            float startHW = (isLongRight ? 12.5f : 10.8f) * ThinFeatureScale;
            Vector2 rootPerp = new Vector2(-rootDir.y, rootDir.x).normalized * startHW;
            verts[0] = root + rootPerp;
            verts[1] = root - rootPerp;
            cols[0] = bodyCol;
            cols[1] = bodyCol;

            for (int i = 0; i < segCount; i++)
            {
                Vector2 cur = Vector2.Lerp(chain[i].lastPos, chain[i].pos, timeStacker);
                Vector2 d = cur - prev;
                if (d.sqrMagnitude < 0.0001f) d = Vector2.down;
                Vector2 perp = new Vector2(-d.y, d.x).normalized;

                float t = (float)(i + 1) / segCount;
                float hw = (isLongRight
                    ? (t < 0.72f ? Mathf.Lerp(12.5f, 6.2f, t / 0.72f) : (t < 0.86f ? 10.5f : Mathf.Lerp(10.5f, 1.4f, (t - 0.86f) / 0.14f)))
                    : Mathf.Lerp(10.8f, 2.0f, Mathf.Pow(t, 1.3f))) * ThinFeatureScale;

                Color col = t < 0.45f
                    ? Color.Lerp(bodyCol, appMidDark, Smooth(t / 0.45f))
                    : Color.Lerp(appMidDark, appBeige, Smooth((t - 0.45f) / 0.55f));

                int vIdx = (i + 1) * 2;
                verts[vIdx] = cur + perp * hw;
                verts[vIdx + 1] = cur - perp * hw;
                cols[vIdx] = col;
                cols[vIdx + 1] = col;
                prev = cur;
            }

            ScaleVisualVertices(verts, visualAnchor);
            mesh.vertices = verts;
            mesh.colors = cols;
            mesh.RecalculateBounds();
        }

        private static void RebuildWingSmoothRibbon(Vector2 root, TailSegment[] chain, Mesh mesh, Vector3[] verts, Color[] cols,
            Color sparCol, float widthScale, float timeStacker, Vector2 visualAnchor)
        {
            int segCount = chain.Length;
            Vector2 prev = root;

            Vector2 firstCur = Vector2.Lerp(chain[0].lastPos, chain[0].pos, timeStacker);
            Vector2 rootDir = firstCur - root;
            if (rootDir.sqrMagnitude < 0.0001f) rootDir = Vector2.right;
            Vector2 rootPerp = new Vector2(-rootDir.y, rootDir.x).normalized * (11.0f * widthScale);
            verts[0] = root + rootPerp;
            verts[1] = root - rootPerp;
            cols[0] = sparCol;
            cols[1] = sparCol;

            for (int i = 0; i < segCount; i++)
            {
                Vector2 cur = Vector2.Lerp(chain[i].lastPos, chain[i].pos, timeStacker);
                Vector2 d = cur - prev;
                if (d.sqrMagnitude < 0.0001f) d = Vector2.right;
                Vector2 perp = new Vector2(-d.y, d.x).normalized;

                float t = (float)(i + 1) / segCount;
                float hw = ((t < 0.45f)
                    ? Mathf.Lerp(11.0f, 14.5f, Smooth(t / 0.45f))
                    : Mathf.Lerp(14.5f, 6.5f, Smooth((t - 0.45f) / 0.55f))) * widthScale;

                int vIdx = (i + 1) * 2;
                verts[vIdx] = cur + perp * hw;
                verts[vIdx + 1] = cur - perp * hw;
                cols[vIdx] = sparCol;
                cols[vIdx + 1] = sparCol;
                prev = cur;
            }

            ScaleVisualVertices(verts, visualAnchor);
            mesh.vertices = verts;
            mesh.colors = cols;
            mesh.RecalculateBounds();
        }

        private static void RebuildChainRibbon(Vector2 root, TailSegment[] chain, Mesh mesh, Vector3[] verts, Color[] cols,
            float startHalfW, float endHalfW, Color startCol, Color endCol, float timeStacker, Vector2 visualAnchor)
        {
            int segCount = chain.Length;
            Vector2 prev = root;

            Vector2 firstCur = Vector2.Lerp(chain[0].lastPos, chain[0].pos, timeStacker);
            Vector2 rootDir = firstCur - root;
            if (rootDir.sqrMagnitude < 0.0001f) rootDir = Vector2.down;
            Vector2 rootPerp = new Vector2(-rootDir.y, rootDir.x).normalized * startHalfW;
            verts[0] = root + rootPerp;
            verts[1] = root - rootPerp;
            cols[0] = startCol;
            cols[1] = startCol;

            for (int i = 0; i < segCount; i++)
            {
                Vector2 cur = Vector2.Lerp(chain[i].lastPos, chain[i].pos, timeStacker);
                Vector2 d = cur - prev;
                if (d.sqrMagnitude < 0.0001f) d = Vector2.down;
                Vector2 perp = new Vector2(-d.y, d.x).normalized;

                float t = (float)(i + 1) / segCount;
                float hw = Mathf.Lerp(startHalfW, endHalfW, t);
                Color col = Color.Lerp(startCol, endCol, t);

                int vIdx = (i + 1) * 2;
                verts[vIdx] = cur + perp * hw;
                verts[vIdx + 1] = cur - perp * hw;
                cols[vIdx] = col;
                cols[vIdx + 1] = col;
                prev = cur;
            }

            ScaleVisualVertices(verts, visualAnchor);
            mesh.vertices = verts;
            mesh.colors = cols;
            mesh.RecalculateBounds();
        }

        private Vector2 GetWingPoint(int w, float t, float timeStacker)
        {
            Vector2 shoulder = Vector2.Lerp(v.Body.lastPos, v.Body.pos, timeStacker) + new Vector2((w == 0 ? -1f : 1f) * Mathf.Lerp(48f, 26f, v.tightSpaceAmount), 18f);
            float total = t * WingSegs;
            int idx = Mathf.Clamp(Mathf.FloorToInt(total), 0, WingSegs - 1);
            float frac = total - idx;

            Vector2 p0 = (idx == 0) ? shoulder : Vector2.Lerp(wingChains[w][idx - 1].lastPos, wingChains[w][idx - 1].pos, timeStacker);
            Vector2 p1 = Vector2.Lerp(wingChains[w][idx].lastPos, wingChains[w][idx].pos, timeStacker);
            return Vector2.Lerp(p0, p1, frac);
        }

        private Vector2 GetWingTangent(int w, float t)
        {
            Vector2 shoulder = v.Body.pos + new Vector2((w == 0 ? -1f : 1f) * Mathf.Lerp(48f, 26f, v.tightSpaceAmount), 18f);
            float total = t * WingSegs;
            int idx = Mathf.Clamp(Mathf.FloorToInt(total), 0, WingSegs - 1);

            Vector2 p0 = (idx == 0) ? shoulder : wingChains[w][idx - 1].pos;
            Vector2 p1 = wingChains[w][idx].pos;
            Vector2 d = p1 - p0;
            return d.sqrMagnitude > 0.0001f ? d.normalized : (w == 0 ? Vector2.left : Vector2.right);
        }

        private void CreateVisuals()
        {
            ribbonMat = new Material(Shader.Find("Sprites/Default"));
            ribbonMat.color = Color.white;

            Sprite organicBodySp = CreateOrganicLumpSprite(64, 1);
            Sprite organicHeadSp = CreateOrganicLumpSprite(48, 7);
            Sprite cowlSp = CreateShoulderCowlSprite(64);
            Sprite maskSp = CreateOrganicSkullMaskSprite(64);
            Sprite smokeSp = CreateSmokePuffSprite(48);
            Sprite circ = CreateCircleSprite(32);
            Sprite tuskSp = CreateOrganicTuskSprite(32);

            shadowTr = MakePart("VultureShadow", organicBodySp, new Color(0, 0, 0, 0.4f), new Vector3(390f, 180f, 1f), -70, out shadowSR);

            for (int i = 0; i < bodyLobes.Length; i++)
                bodyLobes[i] = MakePart("VultureLobe" + i, CreateCircleSprite(96), bodyCol, Vector3.one, i == 4 ? 5 : 2, out _);

            headTr = MakePart("VultureHead", organicHeadSp, bodyCol, new Vector3(51f, 45f, 1f), 4, out _);
            maskTr = MakePart("VultureMask", maskSp, maskBone, new Vector3(72f, 60f, 1f), 6, out maskSR);
            jawTr = MakePart("VultureJaw", CreateOrganicLumpSprite(32, 11), bodyCol, new Vector3(42f, 18f, 1f), 3, out _);
            eyeTr = MakePart("VultureEye", circ, eyeGreen, new Vector3(10.2f, 10.2f, 1f), 7, out _);
            tuskTopTr = MakePart("VultureTuskT", tuskSp, maskBone, new Vector3(9f, 27f, 1f), 5, out _);
            tuskBotTr = MakePart("VultureTuskB", tuskSp, maskBone, new Vector3(9f, 27f, 1f), 5, out _);

            jetLTr = MakePart("VultureCowlL", cowlSp, cowlDarkGreen, new Vector3(-78f, 78f, 1f), 4, out _);
            jetRTr = MakePart("VultureCowlR", cowlSp, cowlDarkGreen, new Vector3(78f, 78f, 1f), 4, out _);

            for (int s = 0; s < NeckSegs; s++)
                neckChain[s] = new TailSegment(v.Body.pos, 10.5f, 21.6f) { airFriction = 0.82f };
            neckMesh = CreateRibbonMesh("VultureNeckMesh", -0.82f, 3, NeckSegs + 1, out neckVerts, out neckCols);

            for (int w = 0; w < 2; w++)
            {
                wingChains[w] = new TailSegment[WingSegs];
                for (int s = 0; s < WingSegs; s++)
                    wingChains[w][s] = new TailSegment(v.Body.pos, 9f,
                        WingSegLen * WingLengthMeasurementScale) { airFriction = 0.84f };
                wingMeshes[w] = CreateRibbonMesh("VultureWingMesh" + w, w == 0 ? -0.72f : -0.84f, 1, WingSegs + 1, out wingVerts[w], out wingCols[w]);

                for (int f = 0; f < FeathersPerWing; f++)
                {
                    float t = (float)f / (FeathersPerWing - 1);
                    // 3.5x scale: gradually increases from 55f near torso up to 165f at the wingtip
                    float fLen = Mathf.Lerp(55f, 165f, Mathf.Pow(t, 0.85f)) * FeatherLengthMultiplier * WingLengthMeasurementScale;
                    ribbons[w, f] = new FeatherRibbon
                    {
                        pos = new Vector2[FeatherNodes],
                        lastPos = new Vector2[FeatherNodes],
                        vel = new Vector2[FeatherNodes],
                        length = fLen,
                        baseHalfWidth = Mathf.Lerp(6.5f, 9.2f, t) * FeatherWidthMultiplier,
                        sparFrac = Mathf.Lerp(0.12f, 0.99f, t)
                    };
                }
                wingFeatherMeshes[w] = CreateFeatherRibbonBatchMesh("VultureFeathersMesh" + w, w == 0 ? -0.73f : -0.85f, 0, out featherVerts[w], out featherCols[w]);

                int segCount = AppendageSegCounts[w];
                appChains[w] = new TailSegment[segCount];
                for (int s = 0; s < segCount; s++)
                    appChains[w][s] = new TailSegment(v.Body.pos, 7.5f, AppendageSegLen) { airFriction = 0.86f };
                appMeshes[w] = CreateRibbonMesh("VultureAppendageMesh" + w, w == 0 ? -0.76f : -0.79f, 2, segCount + 1, out appVerts[w], out appCols[w]);
            }

            gasPool = new GasPuff[36];
            for (int i = 0; i < gasPool.Length; i++)
            {
                Transform tr = MakePart("VultureSmoke" + i, smokeSp, Color.white, Vector3.one, -4, out SpriteRenderer sr);
                gasPool[i] = new GasPuff { tr = tr, sr = sr, life = 0f, maxLife = 24f };
                tr.gameObject.SetActive(false);
            }
        }

        private Mesh CreateFeatherRibbonBatchMesh(string meshName, float zPos, int sortOrder, out Vector3[] verts, out Color[] cols)
        {
            GameObject go = new GameObject(meshName);
            go.transform.SetParent(transform);
            go.transform.position = new Vector3(0f, 0f, zPos);

            Mesh m = new Mesh();
            m.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ribbonMat;
            mr.sortingOrder = sortOrder;

            verts = new Vector3[FeathersPerWing * FeatherNodes * 2];
            cols = new Color[verts.Length];
            int[] tris = new int[FeathersPerWing * (FeatherNodes - 1) * 6];
            int k = 0;
            for (int f = 0; f < FeathersPerWing; f++)
            {
                int baseV = f * FeatherNodes * 2;
                for (int n = 0; n < FeatherNodes - 1; n++)
                {
                    int b = baseV + n * 2;
                    tris[k++] = b; tris[k++] = b + 2; tris[k++] = b + 1;
                    tris[k++] = b + 1; tris[k++] = b + 2; tris[k++] = b + 3;
                }
            }
            m.vertices = verts;
            m.colors = cols;
            m.triangles = tris;
            return m;
        }

        private Mesh CreateRibbonMesh(string meshName, float zPos, int sortOrder, int pointCount, out Vector3[] verts, out Color[] cols)
        {
            GameObject go = new GameObject(meshName);
            go.transform.SetParent(transform);
            go.transform.position = new Vector3(0f, 0f, zPos);

            Mesh m = new Mesh();
            m.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = m;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ribbonMat;
            mr.sortingOrder = sortOrder;

            verts = new Vector3[pointCount * 2];
            cols = new Color[pointCount * 2];
            int[] tris = new int[(pointCount - 1) * 6];
            int k = 0;
            for (int i = 0; i < pointCount - 1; i++)
            {
                int b = i * 2;
                tris[k++] = b; tris[k++] = b + 2; tris[k++] = b + 1;
                tris[k++] = b + 1; tris[k++] = b + 2; tris[k++] = b + 3;
            }
            m.vertices = verts;
            m.colors = cols;
            m.triangles = tris;
            return m;
        }

        private Transform MakePart(string n, Sprite s, Color c, Vector3 scale, int sortOrder, out SpriteRenderer sr)
        {
            GameObject go = new GameObject(n);
            go.transform.SetParent(transform);
            go.transform.localScale = new Vector3(scale.x * OverallVisualScale, scale.y * OverallVisualScale, scale.z);
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.color = c;
            sr.sortingOrder = sortOrder;
            return go.transform;
        }

        private Sprite RegisterSprite(Texture2D tex, Vector2 pivot)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            textures.Add(tex);
            Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, tex.width);
            sprites.Add(s);
            return s;
        }

        private static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        private static Vector2 ScaleVisualPoint(Vector2 point, Vector2 anchor) =>
            anchor + (point - anchor) * OverallVisualScale;

        private static void ScaleVisualVertices(Vector3[] vertices, Vector2 anchor)
        {
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i].x = anchor.x + (vertices[i].x - anchor.x) * OverallVisualScale;
                vertices[i].y = anchor.y + (vertices[i].y - anchor.y) * OverallVisualScale;
            }
        }

        private Sprite CreateOrganicLumpSprite(int size, int seed)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.44f;
            float cx = size * 0.5f;
            float cy = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - cx;
                    float dy = y + 0.5f - cy;
                    float ang = Mathf.Atan2(dy, dx);
                    float ruff = Mathf.Sin(ang * 5f + seed) * 0.08f + Mathf.Cos(ang * 9f - seed * 1.7f) * 0.06f
                               + (Mathf.PerlinNoise(Mathf.Cos(ang) * 2.5f + seed, Mathf.Sin(ang) * 2.5f + seed) - 0.5f) * 0.18f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = r * (1f + ruff);
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((edge - d) * 1.4f)));
                }
            return RegisterSprite(tex, new Vector2(0.5f, 0.5f));
        }

        private Sprite CreateSmokePuffSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.38f;
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c;
                    float dy = y + 0.5f - c;
                    float n = Mathf.PerlinNoise(x * 0.22f + 1.3f, y * 0.22f + 4.7f);
                    float n2 = Mathf.PerlinNoise(x * 0.48f + 9.1f, y * 0.48f + 2.4f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = r * (0.72f + n * 0.48f + (n2 - 0.5f) * 0.28f);
                    float alpha = Mathf.Clamp01((edge - d) * 0.9f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, alpha * alpha));
                }
            return RegisterSprite(tex, new Vector2(0.5f, 0.5f));
        }

        private Sprite CreateShoulderCowlSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float aa = 1.5f / size;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    float ny = (y + 0.5f) / size;
                    float leftX = Mathf.Lerp(0.14f, 0.10f, ny);
                    float step = Smooth((0.68f - ny) / 0.24f);
                    float rightX = Mathf.Lerp(0.32f, 0.88f, step) - Mathf.Max(0f, 0.34f - ny) * 0.25f;
                    float topY = Mathf.Lerp(0.92f, 0.58f, Mathf.Clamp01((nx - 0.14f) / 0.70f));
                    float botY = 0.22f + Mathf.Sin(nx * 14f) * 0.03f + Mathf.Abs(nx - 0.52f) * 0.14f;

                    float dLeft = leftX - nx;
                    float dRight = nx - rightX;
                    float dTop = ny - topY;
                    float dBot = botY - ny;
                    float d = Mathf.Max(Mathf.Max(dLeft, dRight), Mathf.Max(dTop, dBot));
                    float a = Mathf.Clamp01(0.5f - d / aa);

                    float shade = Mathf.Lerp(0.86f, 1.06f, ny) * Mathf.Lerp(0.90f, 1.02f, nx);
                    tex.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            return RegisterSprite(tex, new Vector2(0.25f, 0.45f));
        }

        private Sprite CreateOrganicSkullMaskSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float aa = 1.35f / size;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    float ny = (y + 0.5f) / size;
                    float d = 1f;

                    float cragNoise = (Mathf.PerlinNoise(nx * 10f, ny * 10f) - 0.5f) * 0.06f;
                    float domeDist = Vector2.Distance(new Vector2(nx, ny), new Vector2(0.32f, 0.54f)) - (0.27f + cragNoise);
                    d = Mathf.Min(d, Mathf.Max(domeDist, 0.06f - nx));

                    if (nx >= 0.32f && nx <= 0.96f)
                    {
                        float t = Mathf.Clamp01((nx - 0.36f) / 0.59f);
                        float hookDrop = Mathf.Pow(t, 2.2f) * 0.24f;
                        float upper = Mathf.Lerp(0.76f, 0.46f, Mathf.Pow(t, 1.15f)) - hookDrop;
                        float lower = Mathf.Lerp(0.30f, 0.40f, t) - hookDrop * 0.9f;
                        float dBeak = Mathf.Max(Mathf.Max(ny - upper, lower - ny), Mathf.Max(0.36f - nx, nx - 0.95f));
                        d = Mathf.Min(d, dBeak);

                        if (t > 0.30f && t < 0.85f)
                        {
                            float slit = 0.018f - Mathf.Abs(ny - (lower + 0.04f));
                            d = Mathf.Max(d, slit);
                        }
                    }

                    float eyeCut = 0.085f - Vector2.Distance(new Vector2(nx, ny), new Vector2(0.42f, 0.56f));
                    d = Mathf.Max(d, eyeCut);

                    float a = Mathf.Clamp01(0.5f - d / aa);
                    float shade = Mathf.Lerp(0.78f, 1.0f, ny) * (nx < 0.22f ? 0.85f : 1.0f);
                    tex.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            return RegisterSprite(tex, new Vector2(0.42f, 0.52f));
        }

        private Sprite CreateOrganicTuskSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float aa = 1.4f / size;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float ny = (y + 0.5f) / size;
                    float curve = Mathf.Sin(ny * Mathf.PI) * 0.12f;
                    float halfW = (1f - ny) * 0.24f;
                    float nx = Mathf.Abs((x + 0.5f) / size - (0.5f + curve));
                    float d = Mathf.Max(nx - halfW, Mathf.Max(-ny, ny - 1f));
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(0.5f - d / aa)));
                }
            return RegisterSprite(tex, new Vector2(0.5f, 0.1f));
        }

        private Sprite CreateCircleSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((r - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r))) * 0.9f)));
            return RegisterSprite(tex, new Vector2(0.5f, 0.5f));
        }
    }
}
