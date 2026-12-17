using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public enum BodyModeIndex { Default, Stand, Crawl, CorridorClimb, WallClimb, ClimbingOnBeam }
    public enum AnimationIndex { None, CrawlTurn, LedgeGrab, BellySlide, Roll, Flip, RocketJump, HangFromBeam, ClimbOnBeam, StandOnBeam, CorridorTurn }

    public struct PlayerInputPackage
    {
        public int x;
        public int y;
        public bool jmp;
    }

    public class SlugcatPlayer : RWCreature
    {
        public BodyChunkConnection bodyConnection;

        public BodyModeIndex bodyMode = BodyModeIndex.Stand;
        public AnimationIndex animation = AnimationIndex.None;
        public bool standing = true;
        public bool grabbedByLizard;

        public int flipDirection = 1;
        public float runCycle;
        public int superLaunchJump;
        public float rollAngle;
        public float landingSquash;

        public PlayerInputPackage input;
        public PlayerInputPackage lastInput;

        public int canJump;
        public int wantToJump;
        public int jumpBoost;
        public int slideCounter;
        public int slideDir;
        public int crawlTurnDelay;
        public int animationFrame;
        public int noGrabCounter;
        public int dropPlatformTimer;
        public int corridorBoostCooldown;
        public int rollDir;
        public int bellyDir;

        public RWRock heldRock;
        public float threatAlert;
        public bool hasNeuronGlow;
        public VultureMaskItem heldMask;
        public bool grabbedByVulture;
        public bool grabbedByPolePlant;
        public bool consumedByHazard;

        public Vector2 dustEventVel;

        public bool grabbedByDLL;

        private IClimbableStructure activeClimbable;
        private float preResolveHeadVelX;
        private int wallImpactTimer;
        private float wallImpactSpeed;
        private int lastFootstepBeat;
        private int corridorTurnTimer;

        private const float StandChunkDist = 17f;
        private const float CrawlChunkDist = 13f;

        public BodyChunk Head => bodyChunks[0];
        public BodyChunk Hips => bodyChunks[1];

        public override float FoodChainTier => RWFoodChain.TierSlugcat;
        public override Color LifeBarColor => new Color(0.90f, 0.90f, 0.90f, 1f);
        public override BodyChunk MainChunk => Hips;
        public override Vector2 LifeBarOffset => new Vector2(0f, Head.rad + 10f);

        public SlugcatPlayer(RWRoom room, Vector2 spawnPos)
            : base(room)
        {
            bodyChunks = new BodyChunk[2];
            bodyChunks[0] = new BodyChunk(spawnPos + new Vector2(0f, StandChunkDist), 9f, 0.35f);
            bodyChunks[1] = new BodyChunk(spawnPos, 8f, 0.35f);
            bodyConnection = new BodyChunkConnection(bodyChunks[0], bodyChunks[1], StandChunkDist, ConnectionType.PullAndPush, 0.88f, 0.5f);
            connections = new[] { bodyConnection };
            maxHealth = health = 1f;
        }

        public void Reset(Vector2 spawnPos)
        {
            ResetBase(spawnPos);
            Head.Reset(spawnPos + new Vector2(0f, StandChunkDist));
            Hips.Reset(spawnPos);
            bodyConnection.distance = StandChunkDist;
            bodyConnection.type = ConnectionType.PullAndPush;
            bodyConnection.elasticity = 0.88f;

            bodyMode = BodyModeIndex.Stand;
            animation = AnimationIndex.None;
            standing = true;
            grabbedByLizard = false;
            flipDirection = 1;
            runCycle = 0f;
            lastFootstepBeat = 0;
            superLaunchJump = 0;
            rollAngle = 0f;
            landingSquash = 0f;
            threatAlert = 0f;
            heldMask = null;
            grabbedByVulture = false;
            grabbedByPolePlant = false;
            consumedByHazard = false;

            canJump = 0;
            wantToJump = 0;
            jumpBoost = 0;
            slideCounter = 0;
            crawlTurnDelay = 0;
            animationFrame = 0;
            noGrabCounter = 0;
            dropPlatformTimer = 0;
            corridorBoostCooldown = 0;
            corridorTurnTimer = 0;
            heldRock = null;
            dustEventTrigger = false;
            grabbedByDLL = false;
            activeClimbable = null;
            noiseTrigger = false;
            noiseStrength = 0f;
            wallImpactTimer = 0;
            wallImpactSpeed = 0f;
        }

        public void HandleGrabOrThrow(List<RWRock> rocks, VultureMaskItem mask = null)
        {
            if (consumedByHazard || !alive || stunTimer > 0) return;

            if (heldMask != null)
            {
                heldMask.carried = false;
                heldMask.chunk.pos = Head.pos + new Vector2(flipDirection * 5f, 0f);
                heldMask.chunk.lastPos = Head.pos;
                heldMask.chunk.vel = new Vector2(flipDirection * 12f, 4f);
                heldMask = null;
                return;
            }
            if (heldRock != null)
            {
                heldRock.carried = false;
                heldRock.throwCooldown = 10;
                heldRock.hitCooldown = 0;
                int throwDir = (input.x != 0) ? input.x : flipDirection;
                float throwVy = (input.y > 0) ? 4.8f : 2.2f;
                // Spawn inside head envelope so sub-stepping catches 1-tile walls cleanly
                heldRock.chunk.pos = Head.pos + new Vector2(throwDir * 4.5f, 0f);
                heldRock.chunk.lastPos = Head.pos;
                heldRock.chunk.vel = new Vector2(throwDir * 19.0f, throwVy);
                heldRock = null;
                return;
            }

            bool isGrabbed = grabbedByLizard || grabbedByDLL || grabbedByVulture || grabbedByPolePlant;
            if (isGrabbed) return;

            if (mask != null && mask.activeInWorld && !mask.carried && Vector2.Distance(Head.pos, mask.chunk.pos) < 30f)
            {
                heldMask = mask;
                mask.carried = true;
                return;
            }

            for (int i = 0; i < rocks.Count; i++)
            {
                if (!rocks[i].carried && Vector2.Distance(Head.pos, rocks[i].chunk.pos) < 30f)
                {
                    heldRock = rocks[i];
                    heldRock.carried = true;
                    break;
                }
            }
        }

        private void EmitNoise(Vector2 pos, float strength)
        {
            EmitAudio(CreatureAudioType.AlertCry, pos, Mathf.Clamp01(strength * 0.45f), 1f, 300f, strength);
            if (!noiseTrigger || strength > noiseStrength)
            {
                noiseTrigger = true;
                noisePos = pos;
                noiseStrength = strength;
            }
        }

        private void EmitDust(Vector2 pos, Vector2 vel)
        {
            dustEventTrigger = true;
            dustEventPos = pos;
            dustEventVel = vel;
            EmitNoise(pos, 0.85f);
        }

        public void UpdateTick(PlayerInputPackage currentInput, bool jumpPressedThisFrame)
        {
            TickBaseTimers();
            if (consumed || !alive)
            {
                if (!consumed)
                {
                    SetCorpseLimps(true);
                    IntegrateBodyChunks(room.gravity, 0.98f);
                    SolveBodyTerrainAndConnections(ignorePlatforms: false);
                }
                return;
            }

            int previousFootstepBeat = Mathf.FloorToInt(runCycle / Mathf.PI);

            lastInput = input;
            input = currentInput;

            if (jumpPressedThisFrame) wantToJump = 6;
            else if (wantToJump > 0) wantToJump--;

            if (noGrabCounter > 0) noGrabCounter--;
            if (dropPlatformTimer > 0) dropPlatformTimer--;
            if (slideCounter > 0) slideCounter--;
            if (corridorBoostCooldown > 0) corridorBoostCooldown--;
            if (corridorTurnTimer > 0) corridorTurnTimer--;
            if (landingSquash > 0f) landingSquash = Mathf.Max(0f, landingSquash - 0.14f);
            if (wallImpactTimer > 0) wallImpactTimer--;

            bool inBeamOrCorridor = bodyMode == BodyModeIndex.ClimbingOnBeam || bodyMode == BodyModeIndex.CorridorClimb;
            float airDrag = inBeamOrCorridor ? 0.72f : 1f;
            float grav = inBeamOrCorridor ? 0f : room.gravity;

            IntegrateBodyChunks(grav, airDrag);
            preResolveHeadVelX = Head.vel.x;

            bool isGrabbed = grabbedByLizard || grabbedByDLL || grabbedByVulture || grabbedByPolePlant || consumedByHazard;
            bool stunned = stunTimer > 0;

            if (!isGrabbed && !stunned)
            {
                bodyConnection.elasticity = 0.88f;
                MovementUpdate();
            }
            else
            {
                if (!consumedByHazard && !stunned && input.x != 0) flipDirection = input.x;
                bodyMode = BodyModeIndex.Default;
                animation = AnimationIndex.None;
                activeClimbable = null;
                superLaunchJump = 0;
                jumpBoost = 0;
                bodyConnection.elasticity = stunned ? 0.25f : 0.88f;
            }

            bodyConnection.type = (animation == AnimationIndex.CrawlTurn || animation == AnimationIndex.CorridorTurn)
                ? ConnectionType.Pull
                : ConnectionType.PullAndPush;

            // Crouching (Down alone) stays on platforms; dropping through requires Down + Jump (dropPlatformTimer) or climbing down a pole
            bool ignorePlatforms = dropPlatformTimer > 0 || (bodyMode == BodyModeIndex.ClimbingOnBeam && input.y < 0);
            SolveBodyTerrainAndConnections(ignorePlatforms);

            int footstepBeat = Mathf.FloorToInt(runCycle / Mathf.PI);
            if (footstepBeat > lastFootstepBeat && !stunned && !isGrabbed && Hips.vel.magnitude > 1.0f)
            {
                lastFootstepBeat = footstepBeat;
                EmitAudio(CreatureAudioType.Footstep, Hips.pos, 0.4f, 1f, 120f, 0.18f);
            }
            else if (previousFootstepBeat > lastFootstepBeat)
            {
                lastFootstepBeat = previousFootstepBeat;
            }

            if (Head.contactPoint.x != 0 && Head.lastContactPoint.x == 0 && Mathf.Abs(preResolveHeadVelX) > 4.5f)
            {
                wallImpactTimer = 5;
                wallImpactSpeed = Mathf.Abs(preResolveHeadVelX);
            }

            if (heldRock != null)
            {
                heldRock.chunk.lastPos = heldRock.chunk.pos;
                heldRock.chunk.pos = Head.pos + new Vector2(flipDirection * 8f, -5f);
                heldRock.chunk.vel = Head.vel;
            }
            if (heldMask != null)
            {
                heldMask.chunk.lastPos = heldMask.chunk.pos;
                heldMask.chunk.pos = Head.pos + new Vector2(flipDirection * 4f, 1f);
                heldMask.chunk.vel = Head.vel;
            }
        }

        private void MovementUpdate()
        {
            bool headOnFloor = Head.contactPoint.y == -1;
            bool hipsOnFloor = Hips.contactPoint.y == -1;
            bool grounded = hipsOnFloor || (!standing && headOnFloor);

            if (hipsOnFloor && Hips.lastContactPoint.y != -1)
            {
                float impact = Hips.lastPos.y - Hips.pos.y;
                if (impact > 2.2f)
                    landingSquash = Mathf.Clamp01(impact / 9f);
                if (impact > 4.5f)
                    EmitDust(Hips.pos - new Vector2(0f, 7f), new Vector2(0f, 1.2f));
            }

            bool inWater = IsChunkInWater(Hips);
            if (grounded) canJump = 6;
            else if (canJump > 0) canJump--;

            Vector2Int hipsTile = room.WorldToTile(Hips.pos);
            Vector2Int headTile = room.WorldToTile(Head.pos);

            bool tightHorizCorridor =
                (room.IsSolidLike(hipsTile.x, hipsTile.y + 1) && room.IsSolidLike(hipsTile.x, hipsTile.y - 1)) ||
                (room.IsSolidLike(headTile.x, headTile.y + 1) && room.IsSolidLike(headTile.x, headTile.y - 1));
            bool tightVertCorridor =
                (room.IsSolidLike(hipsTile.x - 1, hipsTile.y) && room.IsSolidLike(hipsTile.x + 1, hipsTile.y)) ||
                (room.IsSolidLike(headTile.x - 1, headTile.y) && room.IsSolidLike(headTile.x + 1, headTile.y));

            bool tightCeiling = room.IsSolidLike(hipsTile.x, hipsTile.y + 1);

            if (animation == AnimationIndex.CrawlTurn) { UpdateCrawlTurn(tightCeiling); return; }
            if (animation == AnimationIndex.BellySlide) { UpdateBellySlide(); return; }
            if (animation == AnimationIndex.Roll) { UpdateRoll(grounded); return; }
            if (animation == AnimationIndex.LedgeGrab) { UpdateLedgeGrab(); return; }

            bool wallBounceReady = (!grounded && !standing && bodyMode != BodyModeIndex.CorridorClimb && wantToJump > 0 &&
                Head.contactPoint.x != 0 && input.x == Head.contactPoint.x && (wallImpactTimer > 0 && wallImpactSpeed > 5.5f));

            if (wallBounceReady)
            {
                int wallNormalX = -Head.contactPoint.x;
                EmitDust(Head.pos + new Vector2(Head.contactPoint.x * 7f, 0f), new Vector2(wallNormalX * 2f, 1f));
                Vector2 bounceOffset = new Vector2(wallNormalX * 10f, 10f);
                if (!room.IsPointSolid(Head.pos + bounceOffset))
                {
                    Hips.pos = Head.pos + new Vector2(wallNormalX * 2f, -4f);
                    Head.pos += bounceOffset;
                }
                Head.vel = new Vector2(wallNormalX * 13.5f, 10f);
                Hips.vel = new Vector2(wallNormalX * 13.5f, 10f);
                flipDirection = wallNormalX;
                animation = AnimationIndex.RocketJump;
                bodyMode = BodyModeIndex.Stand;
                wantToJump = 0;
                canJump = 0;
                wallImpactTimer = 0;
                return;
            }

            TryGrabPole();
            if (bodyMode == BodyModeIndex.ClimbingOnBeam)
            {
                crawlTurnDelay = 0;
                UpdatePoleClimbing();
                return;
            }

            if (tightHorizCorridor || tightVertCorridor)
            {
                bodyMode = BodyModeIndex.CorridorClimb;
                standing = tightVertCorridor;
                crawlTurnDelay = 0;
                UpdateCorridorClimb(tightVertCorridor);
                return;
            }
            else if (bodyMode == BodyModeIndex.CorridorClimb)
            {
                if (animation == AnimationIndex.CorridorTurn) animation = AnimationIndex.None;
                if (wantToJump > 0)
                {
                    wantToJump = 0;
                    Head.vel = new Vector2(flipDirection * 7.5f, 6.2f);
                    Hips.vel = new Vector2(flipDirection * 7.5f, 5.7f);
                }
                bodyMode = standing ? BodyModeIndex.Stand : BodyModeIndex.Crawl;
            }

            // Platform drop-through check BEFORE Stand/Crawl consumes wantToJump
            if ((Hips.onPlatform || Head.onPlatform) && input.y < 0 && wantToJump > 0 && Mathf.Abs(Hips.vel.x) < 1.8f && !inWater)
            {
                dropPlatformTimer = 10;
                wantToJump = 0;
                canJump = 0;
                standing = false;
                Hips.pos.y -= 3f;
                Head.pos.y -= 3f;
                return;
            }

            if (inWater)
            {
                UpdateSwimming();
                return;
            }

            if (tightCeiling)
            {
                standing = false;
            }
            else if (grounded)
            {
                if (input.y < 0 && standing) standing = false;
                else if (input.y > 0 && !standing) standing = true;
            }
            else
            {
                if (input.y > 0 && animation != AnimationIndex.Flip) standing = true;
            }

            if (grounded && input.y < 0 && wantToJump > 0 && Mathf.Abs(Hips.vel.x) > 2.0f)
            {
                StartBellySlide();
                return;
            }

            if (grounded && Hips.lastContactPoint.y != -1 && input.y < 0 && input.x != 0 &&
                (Head.lastPos.y - Head.pos.y > 5.5f || animation == AnimationIndex.Flip || animation == AnimationIndex.RocketJump))
            {
                animation = AnimationIndex.Roll;
                animationFrame = 0;
                rollDir = input.x;
                flipDirection = rollDir;
                standing = false;
                return;
            }

            if (!grounded && input.x != 0 && Head.contactPoint.x == input.x)
            {
                int wallX = headTile.x + input.x;
                if (room.IsSolidLike(wallX, headTile.y - 1) && !room.IsSolidLike(wallX, headTile.y))
                {
                    float tileTop = headTile.y * RWRoom.TileSize;
                    if (Head.pos.y > tileTop - 6f && Hips.pos.y < tileTop)
                    {
                        animation = AnimationIndex.LedgeGrab;
                        animationFrame = 0;
                        flipDirection = input.x;
                        return;
                    }
                }
            }

            bool touchingWall = !grounded && Head.contactPoint.x != 0 && input.x != 0 && input.x == Head.contactPoint.x && Hips.vel.y < 1.5f;
            if (touchingWall)
            {
                bodyMode = BodyModeIndex.WallClimb;
                standing = true;
            }
            else if (bodyMode == BodyModeIndex.WallClimb)
            {
                bodyMode = BodyModeIndex.Stand;
            }

            if (bodyMode == BodyModeIndex.WallClimb)
            {
                crawlTurnDelay = 0;
                UpdateWallSlide();
            }
            else if (!standing)
            {
                bodyMode = BodyModeIndex.Crawl;
                crawlTurnDelay++;
                UpdateCrawl(grounded, tightCeiling);
            }
            else
            {
                bodyMode = BodyModeIndex.Stand;
                crawlTurnDelay = 0;
                UpdateStandAndAir(grounded);
            }

            if (jumpBoost > 0)
            {
                if (input.jmp)
                {
                    Head.vel.y += jumpBoost * 0.14f;
                    Hips.vel.y += jumpBoost * 0.14f;
                    jumpBoost--;
                }
                else
                {
                    jumpBoost = 0;
                }
            }
        }

        private void UpdateSwimming()
        {
            bodyMode = BodyModeIndex.Default;
            animation = AnimationIndex.None;
            bodyConnection.distance = CrawlChunkDist;
            if (input.x != 0) flipDirection = input.x;

            Vector2 swimDir = new Vector2(input.x, input.y);
            if (swimDir.sqrMagnitude > 0.01f)
            {
                swimDir.Normalize();
                float swimSpeed = 3.4f;
                Head.vel = Vector2.Lerp(Head.vel, swimDir * swimSpeed, 0.16f);
                Hips.vel = Vector2.Lerp(Hips.vel, swimDir * (swimSpeed * 0.85f), 0.12f);
                runCycle += 0.20f;
            }

            // Swim kick boost or breach jump when near the water surface
            if (wantToJump > 0)
            {
                wantToJump = 0;
                bool nearSurface = !IsChunkInWater(Head) || (room.waterLevel - Head.pos.y) < 16f;
                if (nearSurface && input.y >= 0)
                {
                    Head.vel = new Vector2(input.x * 4.5f, 7.6f);
                    Hips.vel = new Vector2(input.x * 4.5f, 7.0f);
                }
                else
                {
                    Vector2 kickDir = swimDir.sqrMagnitude > 0.01f ? swimDir : new Vector2(flipDirection, 0.25f).normalized;
                    Head.vel += kickDir * 4.2f;
                    Hips.vel += kickDir * 3.8f;
                }
            }
        }

        private void UpdateStandAndAir(bool grounded)
        {
            if (grounded && input.x != 0 && input.x != flipDirection)
            {
                if (Mathf.Abs(Hips.vel.x) > 2.3f)
                {
                    slideCounter = 12;
                    slideDir = flipDirection;
                    EmitDust(Hips.pos - new Vector2(0f, 7f), new Vector2(-input.x * 1.5f, 0.8f));
                }
                flipDirection = input.x;
            }
            else if (input.x != 0 && animation != AnimationIndex.Flip)
            {
                flipDirection = input.x;
            }

            if (grounded)
            {
                if (animation == AnimationIndex.Flip || animation == AnimationIndex.RocketJump)
                    animation = AnimationIndex.None;

                float speedNorm = Mathf.Clamp01(Mathf.Abs(Hips.vel.x) / 4.14f);
                float strideGive = Mathf.Abs(Mathf.Sin(runCycle)) * 1.6f * speedNorm;
                bodyConnection.distance = StandChunkDist - landingSquash * 4.5f - strideGive;

                Hips.terrainFriction = (input.x != 0) ? 0.985f : 0.72f;
                Head.terrainFriction = 0.985f;

                Head.vel.y += room.gravity;
                float lean = (slideCounter > 0) ? -flipDirection * 3.0f : Hips.vel.x * 0.95f;
                Vector2 desiredHeadPos = Hips.pos + new Vector2(lean, bodyConnection.distance);
                Head.vel += (desiredHeadPos - Head.pos) * 0.34f;

                if (Hips.onSlope && input.x != 0 && Hips.terrainNormal.sqrMagnitude > 0.1f)
                {
                    Vector2 slopeTangent = new Vector2(Hips.terrainNormal.y, -Hips.terrainNormal.x);
                    Vector2 targetSlopeVel = slopeTangent * (input.x * 4.14f);
                    Hips.vel = Vector2.Lerp(Hips.vel, targetSlopeVel, 0.35f);
                    Head.vel.x = Mathf.Lerp(Head.vel.x, Hips.vel.x, 0.45f);
                }
                else
                {
                    float targetSpeed = input.x * 4.14f;
                    float accel = (slideCounter > 0) ? 0.22f : (input.x != 0 ? 0.30f : 0.45f);
                    Hips.vel.x = Mathf.Lerp(Hips.vel.x, targetSpeed, accel);
                    Head.vel.x = Mathf.Lerp(Head.vel.x, Hips.vel.x, 0.42f);
                }

                if (Hips.onSlope && input.x == 0)
                {
                    Hips.vel *= 0.4f;
                    Head.vel.x *= 0.4f;
                }

                if (Mathf.Abs(Hips.vel.x) > 0.25f)
                    runCycle += Mathf.Abs(Hips.vel.x) * 0.145f;
                else
                    runCycle = Mathf.Lerp(runCycle, Mathf.Round(runCycle / Mathf.PI) * Mathf.PI, 0.22f);
            }
            else
            {
                Hips.terrainFriction = 0.85f;
                Head.terrainFriction = 0.85f;

                float airAccel = (animation == AnimationIndex.Flip) ? 0.24f : 0.38f;
                if (input.x != 0)
                {
                    float maxAirX = Mathf.Max(4.2f, Mathf.Abs(Hips.vel.x));
                    Hips.vel.x = Mathf.Clamp(Hips.vel.x + input.x * airAccel, -maxAirX, maxAirX);
                    Head.vel.x = Mathf.Clamp(Head.vel.x + input.x * airAccel, -maxAirX, maxAirX);
                }

                if (animation == AnimationIndex.Flip)
                {
                    bodyConnection.distance = 10f;
                    Vector2 rel = (Head.pos - Hips.pos).normalized;
                    if (rel.sqrMagnitude < 0.01f) rel = Vector2.up;
                    Vector2 spinDir = new Vector2(-rel.y, rel.x) * flipDirection;
                    Head.vel += spinDir * 2.1f;
                    Hips.vel -= spinDir * 2.1f;
                }
                else
                {
                    bodyConnection.distance = StandChunkDist;
                    float upBias = input.y > 0 ? 15f : 11f;
                    if (Head.pos.y < Hips.pos.y + upBias)
                        Head.vel.y += 0.45f;
                }
            }

            if (wantToJump > 0 && canJump > 0)
            {
                wantToJump = 0;
                canJump = 0;

                if (slideCounter > 0)
                {
                    animation = AnimationIndex.Flip;
                    standing = false;
                    flipDirection = slideDir;
                    slideCounter = 0;
                    EmitDust(Hips.pos - new Vector2(0f, 7f), new Vector2(flipDirection * 1.5f, 1f));
                    Head.vel = new Vector2(-flipDirection * 3.8f, 11.4f);
                    Hips.vel = new Vector2(-flipDirection * 3.6f, 10.2f);
                    jumpBoost = 6;
                }
                else
                {
                    animation = AnimationIndex.None;
                    float turnHop = (input.x != 0 && Mathf.Abs(Hips.vel.x) > 1.2f && Mathf.Sign(Hips.vel.x) != input.x) ? 0.6f : 0f;
                    EmitDust(Hips.pos - new Vector2(0f, 7f), Vector2.up * 0.6f);
                    Head.vel.y = 7.7f + turnHop;
                    Hips.vel.y = 7.2f + turnHop;
                    jumpBoost = 8;
                }
            }
        }

        private void UpdateCrawl(bool grounded, bool tightCeiling)
        {
            bodyConnection.distance = CrawlChunkDist;
            Hips.terrainFriction = (input.x != 0) ? 0.96f : 0.72f;
            Head.terrainFriction = (input.x != 0) ? 0.96f : 0.72f;

            bool headIsLeft = Head.pos.x < Hips.pos.x;
            bool wantsTurn = (input.x > 0 && headIsLeft) || (input.x < 0 && !headIsLeft);
            if (wantsTurn && !Hips.onSlope && !Head.onSlope && !tightCeiling && crawlTurnDelay > 5)
            {
                crawlTurnDelay = 0;
                flipDirection = input.x;
                animation = AnimationIndex.CrawlTurn;
                animationFrame = 0;
                return;
            }

            if (input.x != 0)
                flipDirection = input.x;

            Vector2 crawlTargetOffset;
            if (Hips.onSlope && Hips.terrainNormal.sqrMagnitude > 0.1f)
            {
                Vector2 slopeTangent = new Vector2(Hips.terrainNormal.y, -Hips.terrainNormal.x);
                crawlTargetOffset = slopeTangent * (flipDirection * CrawlChunkDist) + Hips.terrainNormal * 0.5f;
            }
            else
            {
                crawlTargetOffset = new Vector2(flipDirection * CrawlChunkDist, 0.5f);
            }

            Head.vel += ((Hips.pos + crawlTargetOffset) - Head.pos) * 0.25f;
            Head.vel.y += room.gravity * 0.4f;

            if (grounded)
            {
                if (input.jmp && Mathf.Abs(Hips.vel.x) < 1.8f && input.x == 0 && !tightCeiling)
                {
                    superLaunchJump = Mathf.Min(superLaunchJump + 1, 20);
                    bodyConnection.distance = Mathf.Lerp(CrawlChunkDist, 8f, superLaunchJump / 20f);
                }
                else if (superLaunchJump >= 15 && !input.jmp)
                {
                    float power = Mathf.Lerp(0.88f, 1.18f, (superLaunchJump - 15f) / 5f);
                    superLaunchJump = 0;
                    animation = AnimationIndex.RocketJump;
                    EmitDust(Hips.pos - new Vector2(0f, 6f), new Vector2(-flipDirection * 2f, 1f));
                    Head.pos.y += 5f;
                    Head.vel = new Vector2(flipDirection * 12.2f * power, 6.8f * power);
                    Hips.vel = new Vector2(flipDirection * 11.8f * power, 6.2f * power);
                    canJump = 0;
                    wantToJump = 0;
                    return;
                }
                else
                {
                    bool wasCharging = superLaunchJump > 0;
                    superLaunchJump = Mathf.Max(0, superLaunchJump - 2);

                    if (Hips.onSlope && input.x != 0 && Hips.terrainNormal.sqrMagnitude > 0.1f)
                    {
                        Vector2 slopeTangent = new Vector2(Hips.terrainNormal.y, -Hips.terrainNormal.x);
                        Hips.vel = Vector2.Lerp(Hips.vel, slopeTangent * (input.x * 2.85f), 0.42f);
                    }
                    else
                    {
                        float crawlSpeed = input.x * 2.85f;
                        Hips.vel.x = Mathf.Lerp(Hips.vel.x, crawlSpeed, 0.42f);
                    }
                    Head.vel.x = Mathf.Lerp(Head.vel.x, Hips.vel.x, 0.45f);

                    if (Hips.onSlope && input.x == 0)
                    {
                        Hips.vel *= 0.4f;
                        Head.vel.x *= 0.4f;
                    }

                    if (Mathf.Abs(Hips.vel.x) > 0.2f)
                        runCycle += Mathf.Abs(Hips.vel.x) * 0.16f;

                    bool releaseEarlyHop = !input.jmp && wasCharging && superLaunchJump < 14;
                    bool movingJump = wantToJump > 0 && input.x != 0;
                    if ((releaseEarlyHop || movingJump) && canJump > 0 && !tightCeiling)
                    {
                        wantToJump = 0;
                        canJump = 0;
                        superLaunchJump = 0;
                        standing = true;
                        bodyMode = BodyModeIndex.Stand;
                        Head.pos.y += 4f;
                        Head.vel.y = 7.4f;
                        Hips.vel.y = 6.9f;
                        jumpBoost = 7;
                    }
                }
            }
            else
            {
                superLaunchJump = 0;
            }
        }

        private void UpdateCrawlTurn(bool tightCeiling)
        {
            animationFrame++;
            bodyConnection.distance = CrawlChunkDist;
            bool blockedByWall = Head.contactPoint.x != 0 && Head.contactPoint.x == flipDirection;
            if (tightCeiling || blockedByWall || animationFrame > 22)
            {
                animation = AnimationIndex.None;
                return;
            }

            if (input.x != 0) flipDirection = input.x;

            bool firstHalf = (flipDirection > 0 && Head.pos.x < Hips.pos.x) ||
                             (flipDirection < 0 && Head.pos.x > Hips.pos.x);

            if (firstHalf && input.x == 0)
            {
                animation = AnimationIndex.None;
                return;
            }

            Head.vel.x += flipDirection * 1.35f;
            Hips.vel.x -= flipDirection * 1.15f;

            if (firstHalf)
            {
                Head.vel.y += room.gravity + 1.8f;
            }
            else
            {
                Head.vel.y -= 1.6f;
                if (Head.pos.y <= Hips.pos.y + 2f)
                    animation = AnimationIndex.None;
            }
        }

        private void UpdateCorridorClimb(bool isVertical)
        {
            if (isVertical)
            {
                bodyConnection.distance = StandChunkDist;
                Vector2Int hipsTile = room.WorldToTile(Hips.pos);
                float centerX = (hipsTile.x + 0.5f) * RWRoom.TileSize;
                Hips.vel.x += (centerX - Hips.pos.x) * 0.3f;
                Head.vel.x += (centerX - Head.pos.x) * 0.3f;

                // Preserve head-above vs head-below orientation in tight 1-tile chimneys instead of crushing through Hips
                float vertSign = (Head.pos.y >= Hips.pos.y - 2f) ? 1f : -1f;
                Head.vel.y += ((Hips.pos.y + StandChunkDist * vertSign) - Head.pos.y) * 0.25f;

                float boost = 0f;
                if (wantToJump > 0 && corridorBoostCooldown == 0 && input.y != 0)
                {
                    wantToJump = 0;
                    corridorBoostCooldown = 14;
                    boost = 4.2f;
                }

                float speedY = input.y * (2.9f + boost);
                Hips.vel.y = Mathf.Lerp(Hips.vel.y, speedY, 0.45f);
                Head.vel.y = Mathf.Lerp(Head.vel.y, Hips.vel.y, 0.45f);

                if (input.x != 0) flipDirection = input.x;
                if (Mathf.Abs(Hips.vel.y) > 0.2f) runCycle += Mathf.Abs(Hips.vel.y) * 0.18f;
            }
            else
            {
                bodyConnection.distance = CrawlChunkDist;
                bool headIsLeft = Head.pos.x < Hips.pos.x;
                bool wantsTurn = (input.x > 0 && headIsLeft) || (input.x < 0 && !headIsLeft);

                if (animation == AnimationIndex.CorridorTurn)
                {
                    Head.vel.x = flipDirection * 4.5f;
                    Hips.vel.x = -flipDirection * 4.5f;
                    bool finished = (flipDirection > 0 && Head.pos.x > Hips.pos.x + 2f) ||
                                    (flipDirection < 0 && Head.pos.x < Hips.pos.x - 2f);
                    if (finished || corridorTurnTimer <= 0)
                        animation = AnimationIndex.None;
                    return;
                }

                if (wantsTurn && wantToJump > 0)
                {
                    wantToJump = 0;
                    flipDirection = input.x;
                    animation = AnimationIndex.CorridorTurn;
                    corridorTurnTimer = 10;
                    Head.vel.x = flipDirection * 4.5f;
                    Hips.vel.x = -flipDirection * 4.5f;
                    return;
                }

                if (input.x != 0) flipDirection = input.x;

                Vector2Int hipsTile = room.WorldToTile(Hips.pos);
                float centerY = (hipsTile.y + 0.5f) * RWRoom.TileSize;
                Hips.vel.y += (centerY - Hips.pos.y) * 0.25f;
                Head.vel.y += (centerY - Head.pos.y) * 0.25f;

                float boost = 0f;
                if (wantToJump > 0 && corridorBoostCooldown == 0 && input.x != 0)
                {
                    wantToJump = 0;
                    corridorBoostCooldown = 14;
                    boost = 4.2f;
                }

                float speed = input.x * (2.9f + boost);
                Hips.vel.x = Mathf.Lerp(Hips.vel.x, speed, 0.45f);
                Head.vel.x = Mathf.Lerp(Head.vel.x, Hips.vel.x + flipDirection * 1.2f, 0.45f);

                if (Mathf.Abs(Hips.vel.x) > 0.2f) runCycle += Mathf.Abs(Hips.vel.x) * 0.18f;
            }
        }

        private void UpdateLedgeGrab()
        {
            animationFrame++;
            Head.vel = new Vector2(flipDirection * 4.0f, 3.6f);
            Hips.vel = new Vector2(flipDirection * 3.6f, 4.6f);

            if (animationFrame >= 8 || (animationFrame >= 3 && Hips.contactPoint.y == -1))
            {
                animation = AnimationIndex.None;
                standing = false;
                bodyMode = BodyModeIndex.Crawl;
            }
        }

        private void StartBellySlide()
        {
            animation = AnimationIndex.BellySlide;
            animationFrame = 0;
            bellyDir = input.x != 0 ? input.x : flipDirection;
            flipDirection = bellyDir;
            standing = false;
            wantToJump = 0;
            bodyConnection.distance = CrawlChunkDist;
            EmitDust(Hips.pos - new Vector2(0f, 6f), new Vector2(-bellyDir * 2f, 1.2f));
            Head.vel = new Vector2(bellyDir * 10.8f, -0.5f);
            Hips.vel = new Vector2(bellyDir * 10.8f, -0.5f);
        }

        private void UpdateBellySlide()
        {
            animationFrame++;
            bodyConnection.distance = CrawlChunkDist;
            Head.terrainFriction = 0.99f;
            Hips.terrainFriction = 0.99f;

            float speed = bellyDir * Mathf.Lerp(10.8f, 4.8f, animationFrame / 18f);
            Head.vel.x = speed;
            Hips.vel.x = speed;

            if (wantToJump > 0 && animationFrame > 3 && animationFrame < 16)
            {
                wantToJump = 0;
                canJump = 0;

                if (input.x == -bellyDir)
                {
                    animation = AnimationIndex.Flip;
                    flipDirection = -bellyDir;
                    Head.pos.y += 6f;
                    Head.vel = new Vector2(-bellyDir * 11.5f, 9.8f);
                    Hips.vel = new Vector2(-bellyDir * 11.2f, 9.2f);
                    jumpBoost = 6;
                }
                else
                {
                    animation = AnimationIndex.RocketJump;
                    Head.pos.y += 5f;
                    Head.vel = new Vector2(bellyDir * 13.8f, 7.6f);
                    Hips.vel = new Vector2(bellyDir * 13.4f, 7.0f);
                }
                return;
            }

            if (animationFrame >= 18 || Hips.contactPoint.x != 0)
            {
                animation = AnimationIndex.None;
                standing = input.y >= 0;
                bodyMode = standing ? BodyModeIndex.Stand : BodyModeIndex.Crawl;
            }
        }

        private void UpdateRoll(bool grounded)
        {
            animationFrame++;
            bodyConnection.distance = 8.5f;
            Head.terrainFriction = 0.99f;
            Hips.terrainFriction = 0.99f;

            Vector2 rel = (Head.pos - Hips.pos).normalized;
            if (rel.sqrMagnitude < 0.01f) rel = Vector2.up;
            Vector2 spinDir = new Vector2(rel.y, -rel.x) * rollDir;

            Head.vel = new Vector2(rollDir * 8.6f, 0f) + spinDir * 2.2f;
            Hips.vel = new Vector2(rollDir * 8.6f, 0f) - spinDir * 2.2f;

            if (wantToJump > 0 && grounded && animationFrame > 3)
            {
                wantToJump = 0;
                animation = AnimationIndex.RocketJump;
                float arcFactor = Mathf.Lerp(0.75f, 1.15f, animationFrame / 16f);
                Head.vel = new Vector2(rollDir * 12.6f, 8.0f * arcFactor);
                Hips.vel = new Vector2(rollDir * 12.2f, 7.5f * arcFactor);
                return;
            }

            if (animationFrame >= 18 || !grounded)
            {
                animation = AnimationIndex.None;
                standing = input.y >= 0;
                bodyMode = standing ? BodyModeIndex.Stand : BodyModeIndex.Crawl;
            }
        }

        private void UpdateWallSlide()
        {
            bodyConnection.distance = StandChunkDist;
            int wallSide = Head.contactPoint.x;
            flipDirection = -wallSide;

            Head.vel.y = Mathf.Max(Head.vel.y, -2.3f);
            Hips.vel.y = Mathf.Max(Hips.vel.y, -2.3f);
            Head.vel.x = wallSide * 0.6f;
            Hips.vel.x = wallSide * 0.6f;

            if (wantToJump > 0)
            {
                wantToJump = 0;
                bodyMode = BodyModeIndex.Stand;
                animation = AnimationIndex.None;
                flipDirection = -wallSide;
                EmitDust(Head.pos + new Vector2(wallSide * 7f, 0f), new Vector2(-wallSide * 1.5f, 0.8f));
                Head.vel = new Vector2(-wallSide * 6.8f, 8.8f);
                Hips.vel = new Vector2(-wallSide * 6.8f, 8.4f);
                jumpBoost = 7;
            }
        }

        private void TryGrabPole()
        {
            if (noGrabCounter > 0 || bodyMode == BodyModeIndex.ClimbingOnBeam) return;

            Vector2Int headTile = room.WorldToTile(Head.pos);
            Vector2Int hipsTile = room.WorldToTile(Hips.pos);
            Tile tHead = room.GetTile(headTile.x, headTile.y);
            Tile tHips = room.GetTile(hipsTile.x, hipsTile.y);

            bool grabVert = (tHead.verticalPole || tHips.verticalPole) && input.y > 0;
            bool grabHoriz = (tHead.horizontalPole || tHips.horizontalPole) && (input.y > 0 || (Head.vel.y < 0f && input.y >= 0));

            if (grabVert || grabHoriz)
            {
                activeClimbable = null;
                bodyMode = BodyModeIndex.ClimbingOnBeam;
                standing = true;
                animation = grabVert ? AnimationIndex.ClimbOnBeam : AnimationIndex.HangFromBeam;
                superLaunchJump = 0;
                return;
            }

            if ((input.y > 0 || (Head.vel.y <= 0f && input.y >= 0)) &&
                (room.TryFindClimbable(Head.pos, 20f, out IClimbableStructure climbable, out _, out _) ||
                 room.TryFindClimbable(Hips.pos, 20f, out climbable, out _, out _)))
            {
                activeClimbable = climbable;
                bodyMode = BodyModeIndex.ClimbingOnBeam;
                standing = true;
                animation = AnimationIndex.HangFromBeam;
                superLaunchJump = 0;
            }
        }

        private void UpdatePoleClimbing()
        {
            bodyConnection.distance = StandChunkDist;

            if (activeClimbable != null)
            {
                if (!activeClimbable.TryGetClosestPoint(Hips.pos, 28f, out Vector2 climbPt, out Vector2 tangent))
                {
                    activeClimbable = null;
                    bodyMode = BodyModeIndex.Stand;
                    animation = AnimationIndex.None;
                    return;
                }

                Vector2 moveInput = new Vector2(input.x, input.y);
                float along = Vector2.Dot(moveInput, tangent);
                Vector2 climbVel = tangent * (along * 3.2f);

                Hips.vel = Vector2.Lerp(Hips.vel, climbVel + (climbPt - Hips.pos) * 0.35f, 0.5f);
                Head.vel = Vector2.Lerp(Head.vel, climbVel + ((climbPt + Vector2.up * StandChunkDist) - Head.pos) * 0.35f, 0.5f);

                if (input.x != 0) flipDirection = input.x;
                if (moveInput.sqrMagnitude > 0.1f) runCycle += 0.22f;

                if (input.y < 0 && Mathf.Abs(tangent.y) < 0.45f)
                {
                    activeClimbable = null;
                    bodyMode = BodyModeIndex.Stand;
                    animation = AnimationIndex.None;
                    noGrabCounter = 12;
                    return;
                }

                if (wantToJump > 0)
                {
                    wantToJump = 0;
                    activeClimbable = null;
                    bodyMode = BodyModeIndex.Stand;
                    animation = AnimationIndex.None;
                    noGrabCounter = 10;
                    float jx = input.x * 5.8f;
                    float jy = (input.y < 0) ? 1.0f : 8.2f;
                    Head.vel = new Vector2(jx, jy);
                    Hips.vel = new Vector2(jx, jy);
                    jumpBoost = (input.y < 0) ? 0 : 7;
                }
                return;
            }

            Vector2Int headTile = room.WorldToTile(Head.pos);
            Vector2Int hipsTile = room.WorldToTile(Hips.pos);
            Tile tHead = room.GetTile(headTile.x, headTile.y);
            Tile tHips = room.GetTile(hipsTile.x, hipsTile.y);

            bool standingOnPoleTip = animation == AnimationIndex.StandOnBeam &&
                                     (room.GetTile(hipsTile.x, hipsTile.y - 1).verticalPole || tHips.verticalPole);
            bool onVertPole = tHead.verticalPole || tHips.verticalPole || standingOnPoleTip;
            bool onHorizPole = tHead.horizontalPole || tHips.horizontalPole;

            if (!onVertPole && !onHorizPole)
            {
                bodyMode = BodyModeIndex.Stand;
                animation = AnimationIndex.None;
                return;
            }

            if (onVertPole && (!onHorizPole || input.y != 0))
            {
                int poleCol = tHead.verticalPole ? headTile.x : hipsTile.x;
                int topPoleY = hipsTile.y;
                if (!room.GetTile(poleCol, topPoleY).verticalPole && room.GetTile(poleCol, topPoleY - 1).verticalPole)
                    topPoleY--;

                float poleCenterX = (poleCol + 0.5f) * RWRoom.TileSize;
                bool atPoleTop = !room.GetTile(poleCol, topPoleY + 1).verticalPole &&
                                 room.GetTile(poleCol, topPoleY).verticalPole &&
                                 Hips.pos.y >= topPoleY * RWRoom.TileSize + 10f;

                if (atPoleTop && input.y >= 0 && animation == AnimationIndex.StandOnBeam)
                {
                    float tipY = (topPoleY + 1) * RWRoom.TileSize;
                    if (input.x != 0)
                    {
                        // Allow walking smoothly off the tip of a vertical pole
                        flipDirection = input.x;
                        Hips.vel = new Vector2(input.x * 2.8f, ((tipY + 4f) - Hips.pos.y) * 0.35f);
                        Head.vel = new Vector2(input.x * 2.8f, ((tipY + 4f + StandChunkDist) - Head.pos.y) * 0.35f);
                        if (Mathf.Abs(Hips.pos.x - poleCenterX) > RWRoom.TileSize * 0.48f)
                        {
                            bodyMode = BodyModeIndex.Stand;
                            animation = AnimationIndex.None;
                            noGrabCounter = 8;
                            return;
                        }
                    }
                    else
                    {
                        Hips.pos = Vector2.Lerp(Hips.pos, new Vector2(poleCenterX, tipY + 4f), 0.35f);
                        Head.pos = Vector2.Lerp(Head.pos, new Vector2(poleCenterX, tipY + 4f + StandChunkDist), 0.35f);
                        Hips.vel *= 0.4f;
                        Head.vel *= 0.4f;
                    }
                }
                else
                {
                    animation = AnimationIndex.ClimbOnBeam;
                    float sideOffset = (input.x != 0) ? input.x * 5f : 0f;
                    if (input.x != 0) flipDirection = input.x;

                    Head.vel.x = ((poleCenterX + sideOffset) - Head.pos.x) * 0.32f;
                    Hips.vel.x = ((poleCenterX + sideOffset) - Hips.pos.x) * 0.32f;
                    Head.vel.y = input.y * 2.9f;
                    Hips.vel.y = input.y * 2.9f;
                    Head.vel.y += ((Hips.pos.y + StandChunkDist) - Head.pos.y) * 0.25f;

                    if (Mathf.Abs(input.y) > 0) runCycle += 0.22f;

                    if (input.y > 0 && !room.GetTile(poleCol, headTile.y + 1).verticalPole &&
                        Head.pos.y > (headTile.y + 1) * RWRoom.TileSize - 2f)
                    {
                        animation = AnimationIndex.StandOnBeam;
                    }

                    if (input.y < 0 && !room.GetTile(poleCol, hipsTile.y - 1).verticalPole && Hips.contactPoint.y == -1)
                    {
                        bodyMode = BodyModeIndex.Stand;
                        animation = AnimationIndex.None;
                        noGrabCounter = 8;
                        return;
                    }
                }
            }
            else if (onHorizPole)
            {
                int poleRow = tHead.horizontalPole ? headTile.y : hipsTile.y;
                float poleCenterY = (poleRow + 0.5f) * RWRoom.TileSize;

                if (animation == AnimationIndex.HangFromBeam && input.y > 0)
                    animation = AnimationIndex.StandOnBeam;
                else if (animation == AnimationIndex.StandOnBeam && input.y < 0)
                    animation = AnimationIndex.HangFromBeam;

                if (animation == AnimationIndex.StandOnBeam)
                {
                    Hips.vel.y = ((poleCenterY + 9f) - Hips.pos.y) * 0.35f;
                    Head.vel.y = ((poleCenterY + 9f + StandChunkDist) - Head.pos.y) * 0.35f;
                    Hips.vel.x = input.x * 3.2f;
                    Head.vel.x = input.x * 3.2f;
                }
                else
                {
                    animation = AnimationIndex.HangFromBeam;
                    Head.vel.y = ((poleCenterY - 4f) - Head.pos.y) * 0.35f;
                    Hips.vel.y = ((poleCenterY - 4f - StandChunkDist) - Hips.pos.y) * 0.35f;
                    Head.vel.x = input.x * 2.9f;
                    Hips.vel.x = input.x * 2.9f;

                    if (input.y < 0)
                    {
                        bodyMode = BodyModeIndex.Stand;
                        animation = AnimationIndex.None;
                        noGrabCounter = 12;
                        return;
                    }
                }

                if (input.x != 0)
                {
                    flipDirection = input.x;
                    runCycle += 0.22f;
                }
            }

            if (wantToJump > 0)
            {
                wantToJump = 0;

                if (onVertPole && input.x == 0 && input.y >= 0 && animation != AnimationIndex.StandOnBeam)
                {
                    Head.vel.y = 9.5f;
                    Hips.vel.y = 9.5f;
                    noGrabCounter = 7;
                    bodyMode = BodyModeIndex.Stand;
                    animation = AnimationIndex.None;
                }
                else
                {
                    bodyMode = BodyModeIndex.Stand;
                    animation = AnimationIndex.None;
                    noGrabCounter = 10;
                    float jx = input.x * 5.8f;
                    float jy = (input.y < 0) ? 1.0f : 7.8f;
                    Head.vel = new Vector2(jx, jy);
                    Hips.vel = new Vector2(jx, jy);
                    jumpBoost = (input.y < 0) ? 0 : 7;
                }
            }
        }
    }
}
