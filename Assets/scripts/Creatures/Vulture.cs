using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public enum VultureAIState { SkyPatrol, FlyHunt, WingWalk, BiteWindup, Lunge, CarryToSky, RetreatToSky }

    public class VultureMaskItem
    {
        public BodyChunk chunk;
        public bool carried;
        public bool activeInWorld;
        public Transform tr;
        public SpriteRenderer sr;

        public VultureMaskItem(Vector2 pos)
        {
            chunk = new BodyChunk(pos, 21.0f, 0.5f);
            chunk.terrainFriction = 0.72f;
        }
    }

    public class Vulture : RWCreature
    {
        private static readonly float MeasuredBodyRadius = RWCreatureMeasurements.ToWorldUnits(0.66f) * 0.5f;
        private const float MeasuredHeadRadius = 12.85f;
        public BodyChunk Body;
        public BodyChunk Head;
        public BodyChunkConnection neckConn;

        public VultureAIState aiState = VultureAIState.SkyPatrol;
        public bool hasMask = true;
        public int maskHits;
        public int damageHits;
        public VultureMaskItem droppedMask;

        public float wingPhase;
        public int flipDirection = 1;
        public float jawOpen;
        public float tuskExtend;
        public bool walkingMode;
        public float tightSpaceAmount;
        public int biteTimer;
        public int biteCooldown;
        public int stateTimer;
        public int smokeCooldown;

        // Periodic (~15s = 600 ticks) & crawl-transition smoke control
        private bool prevWalkingMode;
        private int periodicSmokeTimer;
        private int smokeBurstTicksLeft;

        // Wing-drag crawling state (read by VultureGraphics)
        public readonly Vector2[] wingCrawlTarget = new Vector2[2];
        public readonly bool[] wingGripping = new bool[2];
        private int activeCrawlWing = 0;
        private int wingStepTimer = 0;
        private int wingAudioTimer;

        public BodyChunk grabbedChunk;
        public Lizard grabbedLizard;
        public bool consumedPlayer;

        public bool gasBurstTrigger;
        public Vector2 gasBurstPos;
        public Vector2 lookTarget;
        public Vector2 shadowPos;
        public float shadowAlpha;

        private BodyChunk activeTarget;
        private Lizard activeTargetLiz;
        private int stuckTimer;
        private Vector2 lastStuckPos;
        private float skyHeight => room.height * RWRoom.TileSize + 120f;

        public bool holdingPlayer => grabbedChunk != null && cachedPlayer != null && (grabbedChunk == cachedPlayer.Head || grabbedChunk == cachedPlayer.Hips);
        private SlugcatPlayer cachedPlayer;

        public Vulture(RWRoom room, Vector2 skySpawn)
            : base(room)
        {
            // 3x larger physical chunks
            Body = new BodyChunk(skySpawn, MeasuredBodyRadius, 13.5f);
            Head = new BodyChunk(skySpawn + new Vector2(66f, -72f), MeasuredHeadRadius, 3.6f);
            neckConn = new BodyChunkConnection(Body, Head, 192.0f, ConnectionType.PullAndPush, 0.85f, 0.35f);
            bodyChunks = new[] { Head, Body };
            connections = new[] { neckConn };
            maxHealth = health = 5f;
            Body.airFriction = 0.94f;
            Head.airFriction = 0.94f;
            lookTarget = Head.pos + Vector2.down * 180f;
            lastStuckPos = skySpawn;
            wingCrawlTarget[0] = skySpawn + new Vector2(-72f, -60f);
            wingCrawlTarget[1] = skySpawn + new Vector2(72f, -60f);
        }

        public void Reset(Vector2 skySpawn)
        {
            ResetBase(skySpawn);
            Body.Reset(skySpawn);
            Body.rad = MeasuredBodyRadius;
            Head.Reset(skySpawn + new Vector2(66f, -72f));
            Head.rad = MeasuredHeadRadius;
            neckConn.distance = 192.0f;
            aiState = VultureAIState.SkyPatrol;
            hasMask = true;
            maskHits = 0;
            damageHits = 0;
            wingAudioTimer = 0;
            if (droppedMask != null) droppedMask.activeInWorld = false;
            grabbedChunk = null;
            grabbedLizard = null;
            consumedPlayer = false;
            stunTimer = 0;
            biteTimer = 0;
            biteCooldown = 0;
            stateTimer = 0;
            walkingMode = false;
            prevWalkingMode = false;
            periodicSmokeTimer = 0;
            smokeBurstTicksLeft = 0;
            tightSpaceAmount = 0f;
            wingGripping[0] = wingGripping[1] = false;
            wingCrawlTarget[0] = skySpawn + new Vector2(-72f, -60f);
            wingCrawlTarget[1] = skySpawn + new Vector2(72f, -60f);
            gasBurstTrigger = false;
            shadowAlpha = 0f;
            stuckTimer = 0;
            lastStuckPos = skySpawn;
            activeTarget = null;
            activeTargetLiz = null;
        }

        public bool HitByRock(RWRock rock)
        {
            if (!alive || rock == null || aiState == VultureAIState.SkyPatrol) return false;

            bool hitHead = Vector2.Distance(rock.chunk.pos, Head.pos) < Head.rad + rock.chunk.rad + 8f;
            bool hitBody = Vector2.Distance(rock.chunk.pos, Body.pos) < Body.rad + rock.chunk.rad + 6f;
            if (!hitHead && !hitBody) return false;

            float hitDir = Mathf.Sign(rock.chunk.vel.x);
            if (hitDir == 0f) hitDir = -flipDirection;

            if (hitHead)
            {
                TakeDamage(new CreatureDamageInfo { damage = 0.35f, stunTicks = 18, impulse = Vector2.zero, hitPos = Head.pos, isBlunt = true });
                maskHits++;
                damageHits += 2;
                Head.vel += new Vector2(hitDir * 5.0f, 3.0f);
                stunTimer = Mathf.Max(stunTimer, 18);
                if (hasMask)
                {
                    hasMask = false;
                    if (droppedMask == null) droppedMask = new VultureMaskItem(Head.pos);
                    droppedMask.activeInWorld = true;
                    droppedMask.carried = false;
                    droppedMask.chunk.Reset(Head.pos);
                    droppedMask.chunk.vel = new Vector2(-hitDir * 4.5f, 6.5f);
                }
            }
            else
            {
                TakeDamage(new CreatureDamageInfo { damage = 0.5f, stunTicks = 12, impulse = Vector2.zero, hitPos = Body.pos, isBlunt = true });
                damageHits++;
                Body.vel += new Vector2(hitDir * 3.5f, 2.5f);
                stunTimer = Mathf.Max(stunTimer, 12);
            }

            rock.chunk.vel = new Vector2(-hitDir * 4.5f, 4.5f);
            grabbedChunk = null;
            grabbedLizard = null;
            if (cachedPlayer != null) cachedPlayer.grabbedByVulture = false;

            if (!alive)
            {
                aiState = VultureAIState.WingWalk;
                return true;
            }

            if (hasMask && damageHits >= 4)
                aiState = VultureAIState.RetreatToSky;
            if (!hasMask) aiState = VultureAIState.FlyHunt;
            else if (health < maxHealth) aiState = VultureAIState.RetreatToSky;
            if (hitHead && !hasMask)
                EmitAudio(CreatureAudioType.AlertCry, Head.pos, 0.75f, 0.8f, 350f, 0.72f);
            return true;
        }

        public void HitByBite(Vector2 impulse, RWCreature attacker = null)
        {
            if (!alive) return;
            TakeDamage(new CreatureDamageInfo { damage = 0.8f, stunTicks = 14, impulse = impulse * Body.mass, hitPos = Body.pos, isBite = true, attacker = attacker });
            if (!alive) return;
            damageHits++;
            stunTimer = Mathf.Max(stunTimer, 14);
            grabbedChunk = null;
            grabbedLizard = null;
            if (cachedPlayer != null) cachedPlayer.grabbedByVulture = false;
            if (hasMask && health < maxHealth) aiState = VultureAIState.RetreatToSky;
        }

        public void UpdateTick(SlugcatPlayer player, List<Lizard> lizards, Leviathan leviathan = null, DaddyLongLegs dll = null)
        {
            cachedPlayer = player;
            TickBaseTimers();
            gasBurstTrigger = false;
            if (consumed) return;
            if (!alive)
            {
                IntegrateBodyChunks(room.gravity * 0.6f, 0.95f);
                ResolveBody();
                return;
            }
            if (biteCooldown > 0) biteCooldown--;
            if (smokeCooldown > 0) smokeCooldown--;
            if (!walkingMode && ++wingAudioTimer >= 28)
            {
                wingAudioTimer = 0;
                EmitAudio(CreatureAudioType.WingFlap, Body.pos, 0.42f, 0.9f, 180f, 0.25f);
            }

            if (stunTimer > 0)
            {
                if (grabbedChunk == null) player.grabbedByVulture = false;
                IntegrateBodyChunks(room.gravity * 0.6f, 0.95f);
                ResolveBody();
                return;
            }

            float grav = (walkingMode || tightSpaceAmount > 0.35f) ? room.gravity * 0.36f : room.gravity * 0.05f;
            IntegrateBodyChunks(grav, 0.955f);

            UpdateAI(player, lizards, leviathan, dll);
            UpdateSmokeEvents();

            if (grabbedChunk != null)
            {
                Vector2 beakPos = Head.pos + new Vector2(flipDirection * 42f, -12f);
                grabbedChunk.pos = Vector2.Lerp(grabbedChunk.pos, beakPos, 0.72f);
                grabbedChunk.vel = Head.vel;

                if (grabbedLizard != null)
                    grabbedLizard.stunTimer = Mathf.Max(grabbedLizard.stunTimer, 10);

                if (holdingPlayer)
                {
                    player.grabbedByVulture = true;
                    if (Body.pos.y > skyHeight - 60f)
                    {
                        consumedPlayer = true;
                        player.consumedByHazard = true;
                        grabbedChunk = null;
                        aiState = VultureAIState.SkyPatrol;
                        stateTimer = 180;
                    }
                }
                else
                {
                    player.grabbedByVulture = false;
                    if (grabbedLizard != null && Body.pos.y > skyHeight - 60f)
                    {
                        grabbedLizard.Unregister();
                        grabbedLizard = null;
                        grabbedChunk = null;
                        aiState = VultureAIState.SkyPatrol;
                        stateTimer = 180;
                    }
                }
            }
            else
            {
                player.grabbedByVulture = false;
            }

            ResolveBody();
        }

        public override float FoodChainTier => RWFoodChain.TierVulture;
        public override Color LifeBarColor => new Color(0.68f, 0.52f, 0.30f, 1f);
        public override Vector2 LifeBarOffset => new Vector2(0f, Head.rad + 20f);

        public override void ReleaseAllGrabs()
        {
            grabbedChunk = null;
            grabbedLizard = null;
            if (cachedPlayer != null) cachedPlayer.grabbedByVulture = false;
        }

        protected override void OnDeath(RWCreature killer)
        {
            aiState = VultureAIState.WingWalk;
            walkingMode = false;
            ReleaseAllGrabs();
        }

        protected override void OnDamaged(CreatureDamageInfo info)
        {
            if (hasMask && health < maxHealth) aiState = VultureAIState.RetreatToSky;
            if (!hasMask) aiState = VultureAIState.FlyHunt;
        }

        private void UpdateSmokeEvents()
        {
            periodicSmokeTimer++;

            bool enteredCrawlMode = walkingMode && !prevWalkingMode;
            prevWalkingMode = walkingMode;

            if (enteredCrawlMode || periodicSmokeTimer >= 600)
            {
                periodicSmokeTimer = 0;
                smokeBurstTicksLeft = 14;
            }

            if (smokeBurstTicksLeft > 0)
            {
                smokeBurstTicksLeft--;
                if (smokeCooldown == 0)
                {
                    smokeCooldown = 2;
                    gasBurstTrigger = true;
                    float sideX = (smokeBurstTicksLeft % 4 < 2) ? -36f : 36f;
                    gasBurstPos = Body.pos + new Vector2(sideX, 33f);
                    EmitAudio(CreatureAudioType.ThrusterBurst, gasBurstPos, 0.55f, 1f, 280f, 0.48f);
                }
            }
        }

        private void ResolveBody()
        {
            SolveBodyTerrainAndConnections(ignorePlatforms: true);
        }

        public bool HasOpenSkyAbove(float worldX, float worldY)
        {
            int tx = Mathf.Clamp(Mathf.FloorToInt(worldX / RWRoom.TileSize), 2, room.width - 3);
            int startY = Mathf.Clamp(Mathf.FloorToInt(worldY / RWRoom.TileSize), 2, room.height - 2);
            for (int y = room.height - 2; y >= startY; y--)
                if (room.IsSolidLike(tx, y)) return false;
            return true;
        }

        private float FindNearestOpenSkyX(float fromX, float fromY)
        {
            int cx = Mathf.Clamp(Mathf.FloorToInt(fromX / RWRoom.TileSize), 2, room.width - 3);
            for (int offset = 1; offset < 40; offset++)
            {
                if (cx + offset < room.width - 3 && HasOpenSkyAbove((cx + offset) * RWRoom.TileSize, fromY))
                    return (cx + offset + 0.5f) * RWRoom.TileSize;
                if (cx - offset > 2 && HasOpenSkyAbove((cx - offset) * RWRoom.TileSize, fromY))
                    return (cx - offset + 0.5f) * RWRoom.TileSize;
            }
            return fromX;
        }

        private void ScanSurroundings(out bool nearFloor, out float vertClearance, out float horizClearance)
        {
            // Clearance rays scaled 3x so the large vulture senses headroom properly
            float upDist = RayTileClearance(Body.pos, Vector2.up, 300f);
            float downDist = RayTileClearance(Body.pos, Vector2.down, 300f);
            float leftDist = RayTileClearance(Body.pos, Vector2.left, 300f);
            float rightDist = RayTileClearance(Body.pos, Vector2.right, 300f);

            vertClearance = upDist + downDist;
            horizClearance = leftDist + rightDist;
            nearFloor = downDist < 140f || Body.contactPoint.y == -1;

            float headUp = RayTileClearance(Head.pos, Vector2.up, 200f);
            float headDown = RayTileClearance(Head.pos, Vector2.down, 200f);
            float minGap = Mathf.Min(vertClearance, Mathf.Min(horizClearance, headUp + headDown));

            float targetTight = Mathf.Clamp01(1f - Mathf.InverseLerp(120f, 280f, minGap));
            if (Body.pos.y > room.height * RWRoom.TileSize) targetTight = 0f;
            tightSpaceAmount = Mathf.Lerp(tightSpaceAmount, targetTight, 0.22f);

            Body.rad = Mathf.Lerp(MeasuredBodyRadius, MeasuredBodyRadius * 0.5345f, tightSpaceAmount);
            neckConn.distance = Mathf.Lerp(192.0f, 102.0f, tightSpaceAmount);
        }

        private float RayTileClearance(Vector2 origin, Vector2 dir, float maxDist)
        {
            const float step = 14f;
            for (float d = step; d <= maxDist; d += step)
            {
                Vector2 p = origin + dir * d;
                Vector2Int tc = room.WorldToTile(p);
                if (!room.InBounds(tc.x, tc.y) || room.IsSolidLike(tc.x, tc.y))
                    return d - step;
            }
            return maxDist;
        }

        private void UpdateWingDragCrawling(Vector2 crawlDir)
        {
            wingStepTimer++;
            if (wingStepTimer >= 11)
            {
                wingStepTimer = 0;
                activeCrawlWing = 1 - activeCrawlWing;
            }

            Vector2 totalDragPull = Vector2.zero;

            for (int w = 0; w < 2; w++)
            {
                float side = w == 0 ? -1f : 1f;
                Vector2 shoulder = Body.pos + new Vector2(side * 48f, 18f);

                bool shouldReachNew = (w == activeCrawlWing && wingStepTimer <= 3) ||
                                      !wingGripping[w] ||
                                      Vector2.Distance(shoulder, wingCrawlTarget[w]) > 145f;

                if (shouldReachNew)
                {
                    if (TryFindWingAnchor(shoulder, crawlDir, side, out Vector2 anchor))
                    {
                        wingCrawlTarget[w] = anchor;
                        wingGripping[w] = true;
                    }
                    else
                    {
                        wingCrawlTarget[w] = shoulder + (crawlDir * 70f + Vector2.down * 45f);
                        wingGripping[w] = false;
                    }
                }

                if (wingGripping[w])
                {
                    Vector2 toGrip = wingCrawlTarget[w] - shoulder;
                    float d = toGrip.magnitude;
                    if (d > 16f)
                    {
                        Vector2 pull = (toGrip / d * 0.55f + crawlDir * 0.65f).normalized;
                        totalDragPull += pull * 2.8f;
                    }
                }
            }

            Body.vel = Vector2.Lerp(Body.vel, totalDragPull + crawlDir * 1.8f, 0.24f);
            Head.vel = Vector2.Lerp(Head.vel, crawlDir * 5.2f, 0.28f);
        }

        private bool TryFindWingAnchor(Vector2 shoulder, Vector2 crawlDir, float side, out Vector2 anchor)
        {
            Vector2[] probeDirs =
            {
                (crawlDir * 0.85f + Vector2.down * 0.65f).normalized,
                (crawlDir * 0.85f + new Vector2(side * 0.45f, -0.35f)).normalized,
                (crawlDir * 0.70f + Vector2.up * 0.55f).normalized,
                Vector2.down,
                new Vector2(side, -0.3f).normalized
            };

            for (int i = 0; i < probeDirs.Length; i++)
            {
                for (float d = 35f; d <= 160f; d += 25f)
                {
                    Vector2 p = shoulder + probeDirs[i] * d;
                    Vector2Int tc = room.WorldToTile(p);
                    if (room.InBounds(tc.x, tc.y) && room.IsSolidLike(tc.x, tc.y))
                    {
                        anchor = p;
                        return true;
                    }
                }
            }
            anchor = Vector2.zero;
            return false;
        }

        private Vector2 ComputeCorridorAvoidanceDir(Vector2 origin, Vector2 desiredDir)
        {
            if (RayTileClearance(origin, desiredDir, 90f) >= 70f)
                return desiredDir;

            float baseAng = Mathf.Atan2(desiredDir.y, desiredDir.x);
            float bestScore = -1f;
            Vector2 bestDir = desiredDir;

            for (int i = -4; i <= 4; i++)
            {
                float ang = baseAng + i * 25f * Mathf.Deg2Rad;
                Vector2 cand = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                float clear = RayTileClearance(origin, cand, 140f);
                float align = Vector2.Dot(cand, desiredDir);
                float score = clear + align * 40f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestDir = cand;
                }
            }
            return bestDir;
        }

        private void UpdateAI(SlugcatPlayer player, List<Lizard> lizards, Leviathan leviathan, DaddyLongLegs dll)
        {
            ScanSurroundings(out bool nearFloor, out float vertClearance, out float horizClearance);

            if (Body.pos.y > room.height * RWRoom.TileSize - 60f)
            {
                shadowPos = new Vector2(Body.pos.x, Mathf.Lerp(Body.pos.y - 260f, room.height * RWRoom.TileSize * 0.45f, 0.5f));
                shadowAlpha = Mathf.Clamp01(1f - (Body.pos.y - room.height * RWRoom.TileSize) / 140f) * 0.55f;
            }
            else
            {
                shadowAlpha = Mathf.Lerp(shadowAlpha, 0f, 0.2f);
            }

            if (aiState == VultureAIState.SkyPatrol)
            {
                walkingMode = false;
                stuckTimer = 0;
                wingPhase += 0.14f;
                stateTimer++;
                float patrolProgress = Mathf.PingPong(stateTimer * 0.0022f, 1f);
                float patrolX = Mathf.Lerp(320f, (room.width - 14) * RWRoom.TileSize, patrolProgress);
                Vector2 desired = new Vector2(patrolX, skyHeight);
                Body.vel = Vector2.Lerp(Body.vel, (desired - Body.pos) * 0.15f, 0.25f);
                Head.vel = Vector2.Lerp(Head.vel, Body.vel + new Vector2(Mathf.Sign(Body.vel.x) * 2f, -1.5f), 0.2f);
                if (Mathf.Abs(Body.vel.x) > 0.3f) flipDirection = Body.vel.x >= 0 ? 1 : -1;

                if (stateTimer > 110 && FindPrey(player, lizards, dll, out activeTarget, out activeTargetLiz))
                {
                    if (HasOpenSkyAbove(activeTarget.pos.x, activeTarget.pos.y))
                    {
                        aiState = VultureAIState.FlyHunt;
                        stateTimer = 0;
                    }
                }
                return;
            }

            if (aiState == VultureAIState.RetreatToSky || aiState == VultureAIState.CarryToSky)
            {
                walkingMode = tightSpaceAmount > 0.45f;
                wingPhase += walkingMode ? 0.12f : 0.23f;

                float targetX = HasOpenSkyAbove(Body.pos.x, Body.pos.y + 10f) ? Body.pos.x : FindNearestOpenSkyX(Body.pos.x, Body.pos.y);
                Vector2 exitPos = new Vector2(targetX, skyHeight + 35f);
                Vector2 dir = ComputeCorridorAvoidanceDir(Body.pos, (exitPos - Body.pos).normalized);

                if (walkingMode)
                {
                    UpdateWingDragCrawling(dir);
                }
                else
                {
                    Body.vel = Vector2.Lerp(Body.vel, dir * 7.2f, 0.22f);
                    Head.vel = Vector2.Lerp(Head.vel, Body.vel, 0.2f);
                }

                if (Body.pos.y >= skyHeight - 10f)
                {
                    aiState = VultureAIState.SkyPatrol;
                    stateTimer = 0;
                    damageHits = 0;
                    activeTarget = null;
                    grabbedChunk = null;
                    grabbedLizard = null;
                }
                return;
            }

            if (activeTarget == null || (activeTargetLiz != null && activeTargetLiz.consumed))
            {
                if (!FindPrey(player, lizards, dll, out activeTarget, out activeTargetLiz))
                {
                    aiState = VultureAIState.RetreatToSky;
                    return;
                }
            }

            if (Vector2.Distance(Body.pos, lastStuckPos) < 2.0f)
            {
                stuckTimer++;
                int stuckCap = walkingMode ? 75 : 48;
                if (stuckTimer > stuckCap)
                {
                    stuckTimer = 0;
                    activeTarget = null;
                    activeTargetLiz = null;
                    aiState = VultureAIState.RetreatToSky;
                    return;
                }
            }
            else
            {
                stuckTimer = 0;
                lastStuckPos = Body.pos;
            }

            Vector2 toPrey = activeTarget.pos - Head.pos;
            float dist = toPrey.magnitude;
            lookTarget = activeTarget.pos;
            if (Mathf.Abs(toPrey.x) > 4f) flipDirection = toPrey.x >= 0 ? 1 : -1;

            walkingMode = (nearFloor && dist < 320f) || tightSpaceAmount > 0.35f;

            if (aiState == VultureAIState.BiteWindup)
            {
                wingPhase += 0.16f;
                biteTimer--;
                jawOpen = Mathf.Lerp(jawOpen, 1f, 0.5f);
                tuskExtend = Mathf.Lerp(tuskExtend, 1f, 0.5f);
                Head.vel = Vector2.Lerp(Head.vel, -toPrey.normalized * 2.5f, 0.3f);
                if (biteTimer <= 0)
                {
                    aiState = VultureAIState.Lunge;
                    biteTimer = 10;
                    Head.vel = toPrey.normalized * 18.0f;
                    Body.vel = Vector2.Lerp(Body.vel, toPrey.normalized * 10.0f, 0.5f);
                }
                return;
            }

            if (aiState == VultureAIState.Lunge)
            {
                wingPhase += 0.20f;
                biteTimer--;
                jawOpen = Mathf.Lerp(jawOpen, 0.1f, 0.4f);
                if (Vector2.Distance(Head.pos, activeTarget.pos) < activeTarget.rad + Head.rad + 28f)
                {
                    if (dll != null && activeTarget == dll.MainCore)
                    {
                        dll.HitByLizardBite(Head.pos, 1.5f, toPrey.normalized * 6f, this);
                        biteCooldown = 36;
                        aiState = VultureAIState.RetreatToSky;
                        return;
                    }

                    if (activeTargetLiz != null)
                        activeTargetLiz.HitByBite(this, toPrey.normalized * 5f + Vector2.up * 2f, 18, 0.55f);
                    grabbedChunk = activeTarget;
                    grabbedLizard = activeTargetLiz;
                    EmitAudio(CreatureAudioType.BiteHit, activeTarget.pos, 0.8f, 0.9f, 250f, 0.5f);
                    if (activeTargetLiz != null) activeTargetLiz.ReleaseGrab();
                    aiState = VultureAIState.CarryToSky;
                    biteCooldown = 40;
                    return;
                }
                if (biteTimer <= 0)
                {
                    biteCooldown = 22;
                    aiState = VultureAIState.FlyHunt;
                    tuskExtend = 0f;
                    activeTarget = null;
                }
                return;
            }

            jawOpen = Mathf.Lerp(jawOpen, dist < 260f ? 0.45f : 0.1f, 0.2f);
            tuskExtend = Mathf.Lerp(tuskExtend, dist < 240f ? 0.6f : 0f, 0.2f);

            if (walkingMode)
            {
                wingPhase += 0.11f;
                Vector2 desiredCrawlDir = ComputeCorridorAvoidanceDir(Body.pos, (activeTarget.pos - Body.pos).normalized);
                UpdateWingDragCrawling(desiredCrawlDir);
            }
            else
            {
                wingPhase += 0.22f;
                Vector2 hoverGoal = activeTarget.pos + new Vector2(-flipDirection * 45f, 75f);
                Vector2 dir = ComputeCorridorAvoidanceDir(Body.pos, (hoverGoal - Body.pos).normalized);

                Body.vel = Vector2.Lerp(Body.vel, dir * 7.5f, 0.20f);
                Head.vel = Vector2.Lerp(Head.vel, (activeTarget.pos - Head.pos).normalized * 7.0f, 0.25f);
            }

            // Initiate strike when within reach
            if (dist < 220f && biteCooldown == 0 && room.HasLineOfSight(Head.pos, activeTarget.pos))
            {
                aiState = VultureAIState.BiteWindup;
                EmitAudio(CreatureAudioType.BiteWindup, Head.pos, 0.6f, 0.85f, 250f, 0.45f);
                biteTimer = 7;
            }
        }

        private bool FindPrey(SlugcatPlayer player, List<Lizard> lizards, DaddyLongLegs dll, out BodyChunk target, out Lizard targetLiz)
        {
            target = null;
            targetLiz = null;
            float bestScore = 0f;

            if (!consumedPlayer && CanAttackTarget(player) && !player.consumedByHazard)
            {
                float d = Vector2.Distance(Body.pos, player.Head.pos);
                if (d < 1600f)
                {
                    bool inOpen = HasOpenSkyAbove(player.Head.pos.x, player.Head.pos.y + 15f) || room.HasLineOfSight(Head.pos, player.Head.pos);
                    if (inOpen)
                    {
                        float score = ScoreTarget(player, d);
                        if (!hasMask) score *= 1.35f;
                        if (score > bestScore) { bestScore = score; target = player.Head; }
                    }
                }
            }

            if (lizards != null)
            {
                for (int i = 0; i < lizards.Count; i++)
                {
                    Lizard liz = lizards[i];
                    if (liz.consumed || !CanAttackTarget(liz) || liz.stunTimer > 100) continue;

                    float d = Vector2.Distance(Body.pos, liz.Body.pos);
                    if (d < 1600f)
                    {
                        bool inOpen = HasOpenSkyAbove(liz.Body.pos.x, liz.Body.pos.y + 15f) || room.HasLineOfSight(Head.pos, liz.Body.pos);
                        if (inOpen)
                        {
                            float score = ScoreTarget(liz, d) * 1.25f;
                            if (score > bestScore) { bestScore = score; target = liz.Body; targetLiz = liz; }
                        }
                    }
                }
            }

            if (dll != null && CanAttackTarget(dll) && dll.deafTimer == 0)
            {
                float d = Vector2.Distance(Body.pos, dll.MainCore.pos);
                if (d < 1100f && room.HasLineOfSight(Head.pos, dll.MainCore.pos))
                {
                    float score = ScoreTarget(dll, d) * 0.85f;
                    if (score > bestScore) { bestScore = score; target = dll.MainCore; targetLiz = null; }
                }
            }

            return target != null;
        }
    }
}
