using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public class SlugcatGraphics : MonoBehaviour
    {
        public Color bodyColor = new Color(1f, 1f, 1f, 1f);
        public Color eyeColor = new Color(0.07f, 0.07f, 0.09f, 1f);

        private SlugcatPlayer player;
        private RWLifeBar lifeBar;
        private TailSegment[] tail;
        private readonly Vector2[] bodyPoints = new Vector2[8];
        private readonly float[] bodyRadii = new float[8];

        private Mesh slugBodyMesh;
        private Material slugMat;
        private Vector3[] slugVerts;
        private Color[] slugCols;
        private int[] slugTris;

        private Transform headTr, noseTr, earLTr, earRTr, eyeLTr, eyeRTr;
        private Transform glowTr;
        private SpriteRenderer glowSR;
        private LimbPair legL, legR, armL, armR;

        private readonly List<Texture2D> createdTextures = new List<Texture2D>();
        private readonly List<Sprite> createdSprites = new List<Sprite>();

        private struct DustPuff
        {
            public Transform tr;
            public SpriteRenderer sr;
            public Vector2 pos, lastPos, vel;
            public float life, maxLife;
        }
        private DustPuff[] dustPool;
        private int dustCursor;

        private float smoothFlip = 1f;
        private float smoothHeadTilt;
        private Vector2 smoothLookDir = Vector2.right;
        private Vector2 headSpringOffset;
        private float blinkTimer = 120f;
        private float earBounce;
        private float breathPhase;
        private float flailPhase;

        private struct LimbPair { public Transform upper, lower; public SpriteRenderer upperSR, lowerSR; }

        public void Init(SlugcatPlayer player)
        {
            this.player = player;
            lifeBar = gameObject.AddComponent<RWLifeBar>();
            lifeBar.Init(player);

            tail = new TailSegment[5];
            float[] radii = { 5.2f, 4.2f, 3.2f, 2.2f, 1.0f };
            float[] lengths = { 7.5f, 7.0f, 6.5f, 6.0f, 5.5f };
            Vector2 start = player.Hips.pos;
            for (int i = 0; i < 5; i++)
            {
                start.x -= 7f;
                tail[i] = new TailSegment(start, radii[i], lengths[i]);
            }

            CreateSlugBodyMesh();
            CreateBodyPartRenderers();
            CreateDustPool();
        }

        private void OnDestroy()
        {
            if (slugBodyMesh != null) Destroy(slugBodyMesh);
            if (slugMat != null) Destroy(slugMat);
            foreach (Sprite s in createdSprites) if (s != null) Destroy(s);
            foreach (Texture2D t in createdTextures) if (t != null) Destroy(t);
        }

        public void Reset(Vector2 spawnPos)
        {
            gameObject.SetActive(true);
            if (lifeBar != null) lifeBar.Init(player);
            smoothFlip = 1f;
            smoothHeadTilt = 0f;
            smoothLookDir = Vector2.right;
            headSpringOffset = Vector2.zero;
            earBounce = 0f;
            breathPhase = 0f;
            flailPhase = 0f;
            Vector2 p = spawnPos;
            for (int i = 0; i < tail.Length; i++)
            {
                p.x -= 7f;
                tail[i].Reset(p);
            }
            for (int i = 0; i < dustPool.Length; i++)
                dustPool[i].life = 0f;
        }

        public void UpdateTick()
        {
            bool deadOrStunned = !player.alive || player.stunTimer > 0;
            smoothFlip = Mathf.Lerp(smoothFlip, player.flipDirection, 0.32f);

            if (!deadOrStunned)
            {
                breathPhase += 0.08f;
                flailPhase += 0.70f;
                Vector2 targetHeadLag = new Vector2(-player.Head.vel.x * 0.22f, -player.Head.vel.y * 0.14f);
                headSpringOffset = Vector2.Lerp(headSpringOffset, targetHeadLag, 0.28f);
                float stepBounce = Mathf.Sin(player.runCycle * 2f) * Mathf.Clamp01(Mathf.Abs(player.Hips.vel.x) / 3.5f) * 0.14f;
                earBounce = Mathf.Lerp(earBounce, Mathf.Clamp(-player.Head.vel.y * 0.04f + stepBounce, -0.4f, 0.4f), 0.28f);

                Vector2 targetLook = new Vector2(smoothFlip, player.input.y * 0.45f);
                if (player.Hips.vel.sqrMagnitude > 2f)
                    targetLook = Vector2.Lerp(targetLook, player.Hips.vel.normalized, 0.35f);
                smoothLookDir = Vector2.Lerp(smoothLookDir, targetLook.normalized, 0.30f);

                blinkTimer--;
                if (blinkTimer < -5f) blinkTimer = Random.Range(90f, 220f);
            }
            else
            {
                headSpringOffset = Vector2.Lerp(headSpringOffset, Vector2.zero, 0.20f);
                earBounce = Mathf.Lerp(earBounce, 0f, 0.20f);
            }

            float runFactor = deadOrStunned ? 0f : Mathf.Clamp01(Mathf.Abs(player.Hips.vel.x) / 3.5f);
            float idleSway = deadOrStunned ? 0f : Mathf.Sin(breathPhase * 0.7f) * 0.12f;
            Vector2 tailAnchor = player.Hips.pos + new Vector2(-smoothFlip * 2.2f, -2.0f);
            bool ignorePlatforms = player.dropPlatformTimer > 0;
            RWRoom room = player.room;

            for (int i = 0; i < tail.Length; i++)
            {
                Vector2 segBias = Vector2.zero;
                if (!deadOrStunned)
                {
                    float wave = Mathf.Sin(player.runCycle - i * 0.85f) * 0.25f * runFactor;
                    segBias = new Vector2(-smoothFlip * (0.55f + runFactor * 0.35f), 0.22f + idleSway + wave) * (1f - i * 0.15f);
                }

                bool segInWater = room != null && room.hasWater && tail[i].pos.y < room.waterLevel &&
                    !(room.theme == RoomTheme.ConnectedWorld && tail[i].pos.y < 66f * RWRoom.TileSize);
                float segGrav = segInWater ? -room.gravity * 0.15f : room.gravity;
                float segDrag = segInWater ? 0.85f : 1.0f;

                Vector2 parent = (i == 0) ? tailAnchor : tail[i - 1].pos;
                tail[i].Update(parent, segBias, segGrav, room, ignorePlatforms, segDrag);
            }

            if (player.dustEventTrigger)
            {
                SpawnDust(player.dustEventPos, player.dustEventVel + new Vector2(-0.8f, 0.4f));
                SpawnDust(player.dustEventPos, player.dustEventVel + new Vector2(0.8f, 0.4f));
            }

            for (int i = 0; i < dustPool.Length; i++)
            {
                if (dustPool[i].life > 0f)
                {
                    dustPool[i].lastPos = dustPool[i].pos;
                    dustPool[i].pos += dustPool[i].vel;
                    dustPool[i].vel *= 0.88f;
                    dustPool[i].life -= 1f;
                }
            }
        }

        private void SpawnDust(Vector2 pos, Vector2 vel)
        {
            dustPool[dustCursor].pos = pos;
            dustPool[dustCursor].lastPos = pos;
            dustPool[dustCursor].vel = vel;
            dustPool[dustCursor].life = dustPool[dustCursor].maxLife;
            dustCursor = (dustCursor + 1) % dustPool.Length;
        }

        public void SpawnExternalDust(Vector2 pos, Vector2 vel) => SpawnDust(pos, vel);

        public void DrawSprites(float timeStacker)
        {
            if (lifeBar != null) lifeBar.DrawBar();
            if (player.consumedByHazard)
            {
                if (gameObject.activeSelf) gameObject.SetActive(false);
                return;
            }
            if (!gameObject.activeSelf) gameObject.SetActive(true);

            bool deadOrStunned = !player.alive || player.stunTimer > 0;
            Vector2 headPos = Vector2.Lerp(player.Head.lastPos, player.Head.pos, timeStacker);
            Vector2 hipsPos = Vector2.Lerp(player.Hips.lastPos, player.Hips.pos, timeStacker);

            float speedNorm = deadOrStunned ? 0f : Mathf.Clamp01(Mathf.Abs(player.Hips.vel.x) / 3.8f);
            float breath = deadOrStunned ? 0f : Mathf.Sin(breathPhase) * 0.30f;
            float strideBob = deadOrStunned ? 0f : Mathf.Abs(Mathf.Sin(player.runCycle)) * 1.0f * speedNorm;
            float squish = deadOrStunned ? 1f : (1f + player.superLaunchJump * 0.010f + player.landingSquash * 0.12f);

            Vector2 drawHead = headPos + headSpringOffset + new Vector2(0f, breath + strideBob);

            glowTr.gameObject.SetActive(player.hasNeuronGlow && player.alive);
            if (glowTr.gameObject.activeSelf)
                glowTr.position = new Vector3(drawHead.x, drawHead.y, -0.4f);

            Vector2 spine = drawHead - hipsPos;
            float spineDist = Mathf.Max(0.01f, spine.magnitude);
            Vector2 upDir = spine / spineDist;
            float bodyAngle = Mathf.Atan2(upDir.y, upDir.x) * Mathf.Rad2Deg - 90f;

            // Continuous angle wrapping prevents 180-degree head snaps during backflips & rolls
            bool fullSpin = player.animation == AnimationIndex.Flip || player.animation == AnimationIndex.Roll || deadOrStunned;
            float targetHeadTilt = fullSpin
                ? bodyAngle
                : (Mathf.DeltaAngle(0f, bodyAngle) * 0.50f - player.Hips.vel.x * 1.1f);
            smoothHeadTilt = Mathf.LerpAngle(smoothHeadTilt, targetHeadTilt, 0.45f);
            Quaternion hRot = Quaternion.Euler(0f, 0f, smoothHeadTilt);

            // 1. Organic pear/bean shaped head
            headTr.position = new Vector3(drawHead.x, drawHead.y, -1.2f);
            headTr.rotation = hRot;
            headTr.localScale = new Vector3(14.8f, 12.2f, 1f);

            // 2. Perky ears
            float backX = -smoothFlip * 2.8f;
            float alertPin = deadOrStunned ? 14f : (player.threatAlert * 8f);
            Vector2 earLOff = hRot * new Vector2(backX - 3.4f, 5.2f);
            Vector2 earROff = hRot * new Vector2(backX + 3.4f, 5.2f);
            earLTr.position = new Vector3(drawHead.x + earLOff.x, drawHead.y + earLOff.y, -1.1f);
            earRTr.position = new Vector3(drawHead.x + earROff.x, drawHead.y + earROff.y, -1.1f);

            float earBaseAngle = smoothFlip * (22f + speedNorm * 8f + alertPin);
            earLTr.rotation = Quaternion.Euler(0f, 0f, smoothHeadTilt + earBaseAngle + 8f + earBounce * 32f);
            earRTr.rotation = Quaternion.Euler(0f, 0f, smoothHeadTilt + earBaseAngle - 8f - earBounce * 32f);

            // 3. Eyes & nose
            Vector2 eyeLocal = new Vector2(smoothLookDir.x * 3.6f, smoothLookDir.y * 1.6f - 0.2f);
            Vector2 eyeCenter = drawHead + (Vector2)(hRot * eyeLocal);

            bool isAnyGrabbed = player.grabbedByLizard || player.grabbedByDLL || player.grabbedByVulture || player.grabbedByPolePlant;
            float eyeSquint = (deadOrStunned || blinkTimer < 0f || player.superLaunchJump > 8 || isAnyGrabbed)
                ? 0.18f
                : (1f + player.threatAlert * 0.18f);
            float eyeSep = 2.8f * (1f - Mathf.Abs(smoothLookDir.x) * 0.28f);
            Vector2 sepPerp = hRot * new Vector2(eyeSep, 0f);

            eyeLTr.position = new Vector3(eyeCenter.x - sepPerp.x, eyeCenter.y - sepPerp.y, -1.5f);
            eyeRTr.position = new Vector3(eyeCenter.x + sepPerp.x, eyeCenter.y + sepPerp.y, -1.5f);
            eyeLTr.rotation = hRot;
            eyeRTr.rotation = hRot;
            eyeLTr.localScale = new Vector3(2.0f, 2.9f * eyeSquint, 1f);
            eyeRTr.localScale = new Vector3(2.0f, 2.9f * eyeSquint, 1f);

            Vector2 noseOff = hRot * new Vector2(0f, -1.2f);
            noseTr.position = new Vector3(eyeCenter.x + noseOff.x, eyeCenter.y + noseOff.y, -1.5f);
            noseTr.rotation = hRot;

            // 4. Continuous slug body + tail mesh
            RebuildSlugBodyMesh(drawHead, hipsPos, timeStacker, squish, breath);

            // 5. Limbs
            UpdateIKLimbs(drawHead, hipsPos, upDir, speedNorm, timeStacker, deadOrStunned);

            // 6. Dust
            for (int i = 0; i < dustPool.Length; i++)
            {
                if (dustPool[i].life > 0f)
                {
                    float t = dustPool[i].life / dustPool[i].maxLife;
                    Vector2 dp = Vector2.Lerp(dustPool[i].lastPos, dustPool[i].pos, timeStacker);
                    dustPool[i].tr.gameObject.SetActive(true);
                    dustPool[i].tr.position = new Vector3(dp.x, dp.y, -0.5f);
                    float s = Mathf.Lerp(9f, 3f, t);
                    dustPool[i].tr.localScale = new Vector3(s, s, 1f);
                    dustPool[i].sr.color = new Color(0.92f, 0.92f, 0.95f, t * 0.6f);
                }
                else
                {
                    dustPool[i].tr.gameObject.SetActive(false);
                }
            }
        }

        private void RebuildSlugBodyMesh(Vector2 headPos, Vector2 hipsPos, float timeStacker, float squish, float breath)
        {
            const int totalPts = 8;
            Vector2[] pts = bodyPoints;
            float[] rads = bodyRadii;

            pts[0] = Vector2.Lerp(headPos, hipsPos, 0.35f);
            pts[1] = Vector2.Lerp(headPos, hipsPos, 0.70f);
            pts[2] = hipsPos + new Vector2(-smoothFlip * 1.2f, -1.0f);

            rads[0] = (5.4f + breath * 0.25f) * squish;
            rads[1] = 6.0f * squish;
            rads[2] = 6.3f * squish;

            for (int i = 0; i < tail.Length; i++)
            {
                pts[3 + i] = Vector2.Lerp(tail[i].lastPos, tail[i].pos, timeStacker);
                rads[3 + i] = tail[i].rad;
            }

            for (int i = 0; i < totalPts; i++)
            {
                Vector2 tangent = (i == 0) ? (pts[1] - pts[0]) : ((i == totalPts - 1) ? (pts[i] - pts[i - 1]) : (pts[i + 1] - pts[i - 1]));
                if (tangent.sqrMagnitude < 0.0001f) tangent = Vector2.left;
                tangent.Normalize();
                Vector2 perp = new Vector2(-tangent.y, tangent.x);

                slugVerts[i * 2] = pts[i] + perp * rads[i];
                slugVerts[i * 2 + 1] = pts[i] - perp * rads[i];
                slugCols[i * 2] = bodyColor;
                slugCols[i * 2 + 1] = bodyColor;
            }

            Vector2 tipDir = (pts[totalPts - 1] - pts[totalPts - 2]).normalized;
            slugVerts[totalPts * 2] = pts[totalPts - 1] + tipDir * 2.0f;
            slugCols[totalPts * 2] = bodyColor;

            slugBodyMesh.vertices = slugVerts;
            slugBodyMesh.colors = slugCols;
            slugBodyMesh.RecalculateBounds();
        }

        private void UpdateIKLimbs(Vector2 headPos, Vector2 hipsPos, Vector2 upDir, float speedNorm, float timeStacker, bool deadOrStunned)
        {
            Vector2 side = new Vector2(upDir.y, -upDir.x);
            float cycle = player.runCycle;
            float kneeBend = (smoothFlip >= 0) ? 1f : -1f;
            float elbowBend = -kneeBend;

            Vector2 hipRootL = hipsPos + new Vector2(-2.2f, -1.0f);
            Vector2 hipRootR = hipsPos + new Vector2(2.2f, -1.0f);
            Vector2 shoulder = Vector2.Lerp(hipsPos, headPos, 0.62f);
            Vector2 shRootL = shoulder - side * 3.5f;
            Vector2 shRootR = shoulder + side * 3.5f;

            Vector2 footTargetL, footTargetR, handTargetL, handTargetR;
            bool isAnyGrabbed = player.grabbedByLizard || player.grabbedByDLL || player.grabbedByVulture || player.grabbedByPolePlant;

            bool walkingUpright = !deadOrStunned && player.standing && player.bodyMode == BodyModeIndex.Stand &&
                                  player.heldRock == null && player.heldMask == null && !isAnyGrabbed &&
                                  player.animation == AnimationIndex.None;

            armL.upperSR.enabled = !walkingUpright;
            armL.lowerSR.enabled = !walkingUpright;
            armR.upperSR.enabled = !walkingUpright;
            armR.lowerSR.enabled = !walkingUpright;

            bool idleSitting = walkingUpright && speedNorm < 0.1f && player.Hips.contactPoint.y == -1;
            legL.upperSR.enabled = !idleSitting;
            legL.lowerSR.enabled = !idleSitting;
            legR.upperSR.enabled = !idleSitting;
            legR.lowerSR.enabled = !idleSitting;

            if (deadOrStunned)
            {
                footTargetL = hipsPos + new Vector2(-3.5f, -9.5f);
                footTargetR = hipsPos + new Vector2(3.5f, -9.5f);
                handTargetL = shoulder + new Vector2(-4.5f, -9.5f);
                handTargetR = shoulder + new Vector2(4.5f, -9.5f);
            }
            else if (isAnyGrabbed)
            {
                float flail = Mathf.Sin(flailPhase) * 7.5f;
                footTargetL = hipsPos + new Vector2(-smoothFlip * 6f + flail, -8f);
                footTargetR = hipsPos + new Vector2(-smoothFlip * 4f - flail, -9f);
                handTargetL = shoulder + new Vector2(smoothFlip * 9f, -4f - flail * 0.8f);
                handTargetR = shoulder + new Vector2(smoothFlip * 9f, -4f + flail * 0.8f);
            }
            else if (player.bodyMode == BodyModeIndex.ClimbingOnBeam)
            {
                float c1 = Mathf.Sin(cycle);
                float c2 = Mathf.Sin(cycle + Mathf.PI);
                footTargetL = hipsPos + new Vector2(-1f, -8f + c1 * 6.5f);
                footTargetR = hipsPos + new Vector2(1f, -8f + c2 * 6.5f);
                handTargetL = headPos + new Vector2(-1.2f, 4.5f + c2 * 8.5f);
                handTargetR = headPos + new Vector2(1.2f, 4.5f + c1 * 8.5f);
            }
            else if (player.bodyMode == BodyModeIndex.WallClimb)
            {
                float wallDir = player.Head.contactPoint.x != 0 ? player.Head.contactPoint.x
                              : (player.Hips.contactPoint.x != 0 ? player.Hips.contactPoint.x : -smoothFlip);
                footTargetL = hipsPos + new Vector2(wallDir * 8f, -6f);
                footTargetR = hipsPos + new Vector2(wallDir * 7.5f, -9.5f);
                handTargetL = headPos + new Vector2(wallDir * 13.5f, 6.5f);
                handTargetR = headPos + new Vector2(wallDir * 13.0f, -2.0f);
            }
            else if (player.animation == AnimationIndex.Flip || player.animation == AnimationIndex.Roll)
            {
                footTargetL = hipsPos + upDir * 3.5f - side * 3.5f;
                footTargetR = hipsPos + upDir * 3.5f + side * 3.5f;
                handTargetL = headPos - upDir * 7.5f - side * 4.5f;
                handTargetR = headPos - upDir * 7.5f + side * 4.5f;
            }
            else if (!player.standing)
            {
                float stride = Mathf.Sin(cycle) * 7.0f;
                float liftL = Mathf.Max(0f, Mathf.Cos(cycle)) * 3.8f;
                float liftR = Mathf.Max(0f, -Mathf.Cos(cycle)) * 3.8f;
                footTargetL = hipsPos + new Vector2(stride - smoothFlip * 2.5f, -8.5f + liftL);
                footTargetR = hipsPos + new Vector2(-stride - smoothFlip * 2.5f, -8.5f + liftR);
                handTargetL = headPos + new Vector2(smoothFlip * 10.5f - stride * 0.9f, -8.5f + liftR * 0.9f);
                handTargetR = headPos + new Vector2(smoothFlip * 10.5f + stride * 0.9f, -8.5f + liftL * 0.9f);
            }
            else
            {
                bool grounded = player.Hips.contactPoint.y == -1;
                if (grounded)
                {
                    float phaseDir = smoothFlip >= 0f ? 1f : -1f;
                    float s = Mathf.Sin(cycle * phaseDir);
                    float c = Mathf.Cos(cycle * phaseDir);
                    float liftL = (c > 0f) ? Mathf.Pow(c, 0.7f) * 5.5f * speedNorm : 0f;
                    float liftR = (-c > 0f) ? Mathf.Pow(-c, 0.7f) * 5.5f * speedNorm : 0f;

                    Vector2 slopeTan = (player.Hips.onSlope && player.Hips.terrainNormal.sqrMagnitude > 0.1f)
                        ? new Vector2(player.Hips.terrainNormal.y, -player.Hips.terrainNormal.x)
                        : Vector2.right;
                    Vector2 slopeUp = (player.Hips.onSlope && player.Hips.terrainNormal.sqrMagnitude > 0.1f)
                        ? player.Hips.terrainNormal
                        : Vector2.up;

                    footTargetL = hipsPos + slopeTan * (-2.2f + s * 7.5f * speedNorm) + slopeUp * (-8.5f + liftL);
                    footTargetR = hipsPos + slopeTan * (2.2f - s * 7.5f * speedNorm) + slopeUp * (-8.5f + liftR);

                    float idleArmX = smoothFlip * 3.2f;
                    handTargetL = shoulder + new Vector2(idleArmX - 1.8f, -7.5f);
                    handTargetR = shoulder + new Vector2(idleArmX + 1.8f, -7.5f);
                }
                else
                {
                    float vy = Mathf.Clamp(player.Hips.vel.y, -8f, 8f);
                    footTargetL = hipsPos + new Vector2(-smoothFlip * 3.5f, -8.5f - vy * 0.18f);
                    footTargetR = hipsPos + new Vector2(smoothFlip * 2.5f, -6.5f - vy * 0.18f);
                    float armLift = (player.Head.vel.y > 0f) ? 9.5f : 4.5f;
                    handTargetL = shoulder + new Vector2(-smoothFlip * 7.5f, armLift);
                    handTargetR = shoulder + new Vector2(smoothFlip * 10.5f, armLift * 0.85f);
                }
            }

            if (player.heldRock != null)
            {
                Vector2 rockPos = Vector2.Lerp(player.heldRock.chunk.lastPos, player.heldRock.chunk.pos, timeStacker);
                if (smoothFlip >= 0f) handTargetR = rockPos;
                else handTargetL = rockPos;
            }
            else if (player.heldMask != null)
            {
                Vector2 maskPos = Vector2.Lerp(player.heldMask.chunk.lastPos, player.heldMask.chunk.pos, timeStacker);
                if (smoothFlip >= 0f) handTargetR = maskPos;
                else handTargetL = maskPos;
            }

            float farZ = smoothFlip >= 0f ? -0.82f : -1.08f;
            float nearZ = smoothFlip >= 0f ? -1.08f : -0.82f;
            float farArmZ = smoothFlip >= 0f ? -0.85f : -1.32f;
            float nearArmZ = smoothFlip >= 0f ? -1.32f : -0.85f;

            Apply2BoneIK(legL, hipRootL, footTargetL, 7.2f, 7.2f, 3.0f, kneeBend, farZ);
            Apply2BoneIK(legR, hipRootR, footTargetR, 7.2f, 7.2f, 3.0f, kneeBend, nearZ);
            Apply2BoneIK(armL, shRootL, handTargetL, 8.8f, 8.8f, 2.2f, elbowBend, farArmZ);
            Apply2BoneIK(armR, shRootR, handTargetR, 8.8f, 8.8f, 2.2f, elbowBend, nearArmZ);
        }

        private static void Apply2BoneIK(LimbPair limb, Vector2 root, Vector2 target, float len1, float len2, float thickness, float bendSign, float zPos)
        {
            Vector2 diff = target - root;
            float rawDist = diff.magnitude;
            float dist = Mathf.Clamp(rawDist, 0.5f, len1 + len2 - 0.05f);
            Vector2 dir = rawDist > 0.0001f ? diff / rawDist : Vector2.down;

            float cosA = Mathf.Clamp((len1 * len1 + dist * dist - len2 * len2) / (2f * len1 * dist), -1f, 1f);
            float baseAngle = Mathf.Atan2(dir.y, dir.x);
            float jointAngle = baseAngle + bendSign * Mathf.Acos(cosA);

            Vector2 joint = root + new Vector2(Mathf.Cos(jointAngle), Mathf.Sin(jointAngle)) * len1;
            Vector2 end = root + dir * dist;

            PositionSegment(limb.upper, root, joint, thickness, zPos);
            PositionSegment(limb.lower, joint, end, thickness * 0.85f, zPos);
        }

        private static void PositionSegment(Transform seg, Vector2 a, Vector2 b, float thickness, float zPos)
        {
            Vector2 mid = (a + b) * 0.5f;
            Vector2 d = b - a;
            float len = Mathf.Max(0.5f, d.magnitude);
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f;

            seg.position = new Vector3(mid.x, mid.y, zPos);
            seg.rotation = Quaternion.Euler(0f, 0f, ang);
            seg.localScale = new Vector3(thickness, len + thickness * 0.5f, 1f);
        }

        private void CreateSlugBodyMesh()
        {
            GameObject go = new GameObject("SlugcatContinuousBodyMesh");
            go.transform.SetParent(transform);
            go.transform.position = new Vector3(0f, 0f, -1.02f);

            MeshFilter mf = go.AddComponent<MeshFilter>();
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sortingOrder = 5;
            slugMat = new Material(Shader.Find("Sprites/Default"));
            slugMat.mainTexture = Texture2D.whiteTexture;
            slugMat.color = Color.white;
            mr.sharedMaterial = slugMat;

            slugBodyMesh = new Mesh();
            slugBodyMesh.MarkDynamic();

            int totalPts = 8;
            slugVerts = new Vector3[totalPts * 2 + 1];
            slugCols = new Color[totalPts * 2 + 1];
            Vector2[] slugUvs = new Vector2[totalPts * 2 + 1];
            for (int i = 0; i < slugUvs.Length; i++) slugUvs[i] = new Vector2(0.5f, 0.5f);
            slugTris = new int[(totalPts - 1) * 6 + 3];

            int idx = 0;
            for (int i = 0; i < totalPts - 1; i++)
            {
                int b = i * 2;
                slugTris[idx++] = b; slugTris[idx++] = b + 2; slugTris[idx++] = b + 1;
                slugTris[idx++] = b + 1; slugTris[idx++] = b + 2; slugTris[idx++] = b + 3;
            }
            int last = (totalPts - 1) * 2;
            slugTris[idx++] = last; slugTris[idx++] = totalPts * 2; slugTris[idx++] = last + 1;

            slugBodyMesh.vertices = slugVerts;
            slugBodyMesh.uv = slugUvs;
            slugBodyMesh.colors = slugCols;
            slugBodyMesh.triangles = slugTris;
            mf.sharedMesh = slugBodyMesh;
        }

        private void CreateBodyPartRenderers()
        {
            Sprite headSprite = CreateSlugcatHeadSprite(48);
            Sprite earSprite = CreateEarNubSprite(32);
            Sprite eyeSprite = CreateDiamondEyeSprite(32);
            Sprite glowSprite = CreateRadialGlowSprite(64);
            Sprite pillSprite = CreatePillSprite(32);
            Sprite dotSprite = CreateCircleSprite(16);

            headTr = MakePart("Head", headSprite, bodyColor, new Vector3(14.8f, 12.2f, 1f), 8, out _);
            glowTr = MakePart("NeuronGlow", glowSprite, new Color(0.75f, 0.95f, 1f, 0.28f), new Vector3(88f, 88f, 1f), 14, out glowSR);

            earLTr = MakePart("EarL", earSprite, bodyColor, new Vector3(3.8f, 5.8f, 1f), 7, out _);
            earRTr = MakePart("EarR", earSprite, bodyColor, new Vector3(3.8f, 5.8f, 1f), 7, out _);

            eyeLTr = MakePart("EyeL", eyeSprite, eyeColor, new Vector3(2.0f, 2.9f, 1f), 9, out _);
            eyeRTr = MakePart("EyeR", eyeSprite, eyeColor, new Vector3(2.0f, 2.9f, 1f), 9, out _);
            noseTr = MakePart("Nose", dotSprite, eyeColor, new Vector3(1.2f, 1.2f, 1f), 9, out _);

            legL = new LimbPair { upper = MakePart("LegLU", pillSprite, bodyColor, Vector3.one, 4, out var lu), lower = MakePart("LegLL", pillSprite, bodyColor, Vector3.one, 4, out var ll), upperSR = lu, lowerSR = ll };
            legR = new LimbPair { upper = MakePart("LegRU", pillSprite, bodyColor, Vector3.one, 7, out var ru), lower = MakePart("LegRL", pillSprite, bodyColor, Vector3.one, 7, out var rl), upperSR = ru, lowerSR = rl };
            armL = new LimbPair { upper = MakePart("ArmLU", pillSprite, bodyColor, Vector3.one, 4, out var au), lower = MakePart("ArmLL", pillSprite, bodyColor, Vector3.one, 4, out var al), upperSR = au, lowerSR = al };
            armR = new LimbPair { upper = MakePart("ArmRU", pillSprite, bodyColor, Vector3.one, 10, out var aru), lower = MakePart("ArmRL", pillSprite, bodyColor, Vector3.one, 10, out var arl), upperSR = aru, lowerSR = arl };
        }

        private void CreateDustPool()
        {
            Sprite circleSprite = CreateCircleSprite(32);
            dustPool = new DustPuff[16];
            for (int i = 0; i < dustPool.Length; i++)
            {
                Transform tr = MakePart("Dust" + i, circleSprite, Color.white, Vector3.one, 12, out SpriteRenderer sr);
                dustPool[i] = new DustPuff { tr = tr, sr = sr, life = 0f, maxLife = 14f };
                tr.gameObject.SetActive(false);
            }
        }

        private Transform MakePart(string partName, Sprite sprite, Color col, Vector3 scale, int sortOrder, out SpriteRenderer sr)
        {
            GameObject go = new GameObject(partName);
            go.transform.SetParent(transform);
            go.transform.localScale = scale;
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = col;
            sr.sortingOrder = sortOrder;
            return go.transform;
        }

        private Sprite RegisterSprite(Texture2D tex, Vector2 pivot)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Point;
            tex.Apply();
            createdTextures.Add(tex);
            Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, tex.width);
            createdSprites.Add(s);
            return s;
        }

        private Sprite CreateSlugcatHeadSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                float ny = (float)y / size;
                float cheekSwell = Mathf.Sin(ny * Mathf.PI * 0.82f + 0.18f);
                float halfW = Mathf.Lerp(0.32f, 0.48f, cheekSwell);

                if (ny > 0.68f)
                {
                    float domeT = (ny - 0.68f) / 0.32f;
                    halfW *= Mathf.Sqrt(Mathf.Max(0f, 1f - domeT * domeT));
                }
                else if (ny < 0.20f)
                {
                    float chinT = (0.20f - ny) / 0.20f;
                    halfW *= Mathf.Sqrt(Mathf.Max(0f, 1f - chinT * chinT * 0.55f));
                }

                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((float)x / size - 0.5f);
                    tex.SetPixel(x, y, nx <= halfW ? Color.white : Color.clear);
                }
            }
            return RegisterSprite(tex, new Vector2(0.5f, 0.45f));
        }

        private Sprite CreateCircleSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.48f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f)) <= r ? Color.white : Color.clear);
            return RegisterSprite(tex, new Vector2(0.5f, 0.5f));
        }

        private Sprite CreateEarNubSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                float ny = (float)y / size;
                float halfW = (1f - ny * 0.75f) * 0.45f;
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((float)x / size - 0.5f);
                    tex.SetPixel(x, y, nx <= halfW ? Color.white : Color.clear);
                }
            }
            return RegisterSprite(tex, new Vector2(0.5f, 0.1f));
        }

        private Sprite CreateDiamondEyeSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                float dy = Mathf.Abs((y + 0.5f) / size - 0.5f) * 2f;
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) / size - 0.5f) * 2f;
                    tex.SetPixel(x, y, (dx + dy <= 1.05f) ? Color.white : Color.clear);
                }
            }
            return RegisterSprite(tex, new Vector2(0.5f, 0.5f));
        }

        private Sprite CreateRadialGlowSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r);
                    float a = Mathf.Pow(1f - d, 2.2f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            return RegisterSprite(tex, new Vector2(0.5f, 0.5f));
        }

        private Sprite CreatePillSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float rx = size * 0.45f, ry = size * 0.48f, cx = size * 0.5f, cy = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt(Mathf.Pow((x + 0.5f - cx) / rx, 2) + Mathf.Pow((y + 0.5f - cy) / ry, 2));
                    tex.SetPixel(x, y, d <= 1f ? Color.white : Color.clear);
                }
            return RegisterSprite(tex, new Vector2(0.5f, 0.5f));
        }
    }
}
