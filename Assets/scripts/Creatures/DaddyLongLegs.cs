using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public enum DLLAIState { Idle, Roam, Investigate, Hunt, Eating, Deafened }
    public enum TentacleMode { Search, Grip, ReachPrey, PullPrey }

    public class DLLTentacleNode
    {
        public Vector2 pos;
        public Vector2 lastPos;
        public Vector2 vel;
    }

    public class DLLTentacle
    {
        public int index;
        public int coreIndex;
        public float baseAngle;
        public float health = 2.6f;
        public float maxHealth = 2.6f;
        public int stunTimer;
        public int gripTimer;

        public float baseSegLen;
        public float currentSegLen;
        public float maxStretchFactor;
        public float thicknessScale;
        public float waveSpeed;
        public float wavePhase;
        public float waveAmp;
        public float[] nodeSegFactors;

        public TentacleMode mode = TentacleMode.Search;
        public Vector2 gripPos;
        public Vector2 idealDir;
        public BodyChunk grabbedChunk;
        public Lizard grabbedLizard;
        public Vulture grabbedVulture;
        public DLLTentacleNode[] nodes;

        public float TotalReach
        {
            get
            {
                float reach = 0f;
                for (int i = 0; i < nodeSegFactors.Length; i++)
                    reach += nodeSegFactors[i] * currentSegLen;
                return reach;
            }
        }

        public DLLTentacle(int index, int coreIndex, float baseAngle, float maxReach, int nodeCount, Vector2 startPos)
        {
            this.index = index;
            this.coreIndex = coreIndex;
            this.baseAngle = baseAngle;
            this.maxStretchFactor = Random.Range(2.20f, 2.85f);
            this.thicknessScale = Random.Range(0.60f, 0.88f);
            this.waveSpeed = Random.Range(0.85f, 1.48f);
            this.wavePhase = Random.Range(0f, Mathf.PI * 2f);
            this.waveAmp = Random.Range(0.26f, 0.56f);

            nodes = new DLLTentacleNode[nodeCount];
            nodeSegFactors = new float[nodeCount - 1];
            float combinedSegmentFactor = 0f;
            for (int i = 0; i < nodeSegFactors.Length; i++)
            {
                nodeSegFactors[i] = Random.Range(0.74f, 1.32f);
                combinedSegmentFactor += nodeSegFactors[i];
            }
            this.baseSegLen = maxReach / Mathf.Max(0.01f, maxStretchFactor * combinedSegmentFactor);
            this.currentSegLen = this.baseSegLen;

            Vector2 dir = new Vector2(Mathf.Cos(baseAngle), Mathf.Sin(baseAngle));
            for (int i = 0; i < nodeCount; i++)
            {
                float jitter = Random.Range(0.75f, 1.25f);
                Vector2 p = startPos + dir * (i * baseSegLen * 0.55f * jitter);
                nodes[i] = new DLLTentacleNode { pos = p, lastPos = p, vel = Vector2.zero };
            }
            idealDir = dir;
        }

        public void Reset(Vector2 startPos)
        {
            health = maxHealth;
            stunTimer = 0;
            gripTimer = 0;
            currentSegLen = baseSegLen;
            mode = TentacleMode.Search;
            grabbedChunk = null;
            grabbedLizard = null;
            grabbedVulture = null;
            Vector2 dir = new Vector2(Mathf.Cos(baseAngle), Mathf.Sin(baseAngle));
            idealDir = dir;
            for (int i = 0; i < nodes.Length; i++)
            {
                float jitter = Random.Range(0.75f, 1.25f);
                Vector2 p = startPos + dir * (i * baseSegLen * 0.55f * jitter);
                nodes[i].pos = p;
                nodes[i].lastPos = p;
                nodes[i].vel = Vector2.zero;
            }
        }
    }

    public class DaddyLongLegs : RWCreature
    {
        private static readonly Vector2[] AnchorProbeOffsets =
        {
            Vector2.zero,
            new Vector2(10f, 0f),
            new Vector2(-10f, 0f),
            new Vector2(0f, 10f),
            new Vector2(0f, -10f),
            new Vector2(8f, 8f),
            new Vector2(-8f, -8f)
        };

        private static readonly Vector2Int[] BfsDirs =
        {
            Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down,
            new Vector2Int(-1, 1), new Vector2Int(1, 1), new Vector2Int(-1, -1), new Vector2Int(1, -1)
        };

        public float sizeScale = 1.0f;
        public int coreCount;

        public BodyChunk[] cores;
        public BodyChunkConnection[] coreConns;
        public DLLTentacle[] tentacles;
        private Vector2[] initialCoreOffsets;

        public DLLAIState aiState = DLLAIState.Roam;
        public Vector2 targetPos;
        public int investigateTimer;
        public int eatTimer;
        public float alertFlare;
        public bool holdingPlayer;
        public bool consumedPlayer;

        public bool soundParticleTrigger;
        public Vector2 soundParticleDir;

        private Vector2 roamGoal;
        private int roamTimer;
        private float cyclePhase;
        private Lizard eatingLizard;
        private int digestCooldown;
        private int simTickCount;

        private Vector2 nextWaypoint;
        private Vector2 smoothWaypoint;
        private int pathRecalcTimer;
        private int stuckTimer;
        private Vector2 lastStuckPos;

        private int[,] bfsVisited;
        private int[,] bfsDist;
        private Vector2Int[,] bfsNext;
        private Vector2Int[] bfsQueue;
        private int bfsSearchId;

        private int[,] sectorLastVisit;
        private int sectorW, sectorH;
        private const int SectorSizeTiles = 4;

        public BodyChunk MainCore => cores[0];

        public override BodyChunk MainChunk => MainCore;
        public override BodyChunk HeadChunk => MainCore;
        public override float FoodChainTier => RWFoodChain.TierDaddyLongLegs;
        public override Color LifeBarColor => new Color(0.17f, 0.36f, 0.95f, 1f);
        public override Vector2 LifeBarOffset => new Vector2(0f, MainCore.rad + 20f);

        public DaddyLongLegs(RWRoom room, Vector2 spawnPos, float size = 1.0f)
            : base(room)
        {
            this.sizeScale = Mathf.Clamp(size, 0.45f, 2.2f);

            // Torso node count scales with size, with minimum 3 and maximum 8 across all cases
            int minNodes = Mathf.Clamp(Mathf.RoundToInt(3 * Mathf.Min(1.0f, sizeScale)), 3, 5);
            int maxNodes = Mathf.Clamp(Mathf.RoundToInt(8 * Mathf.Min(1.4f, Mathf.Max(0.8f, sizeScale))), 4, 8);
            if (maxNodes < minNodes) maxNodes = minNodes;
            this.coreCount = Mathf.Clamp(Random.Range(minNodes, maxNodes + 1), 3, 8);

            cores = new BodyChunk[coreCount];
            initialCoreOffsets = new Vector2[coreCount];

            // Nucleus: large dominant core chunk
            float nucleusRad = RWCreatureMeasurements.ToWorldUnits(
                RWCreatureMeasurements.DaddyLongLegsCoreDiameterMeters * 0.5f) * sizeScale;
            cores[0] = new BodyChunk(spawnPos, nucleusRad, (3.0f + coreCount * 0.2f) * sizeScale);
            initialCoreOffsets[0] = Vector2.zero;

            // Satellites: dramatic size variation from tiny nodules (8-12) to medium-large lobes (15-22)
            for (int i = 1; i < coreCount; i++)
            {
                float ang = ((float)(i - 1) / (coreCount - 1)) * Mathf.PI * 2f + Random.Range(-0.35f, 0.35f);
                float dist = Random.Range(16f, 25f) * sizeScale;
                Vector2 off = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
                initialCoreOffsets[i] = off;

                float r = (i % 2 == 0 ? Random.Range(8.5f, 12.5f) : Random.Range(15.5f, 22.5f)) * sizeScale;
                float mass = Mathf.Lerp(1.1f, 2.2f, r / (22.5f * sizeScale)) * sizeScale;
                cores[i] = new BodyChunk(spawnPos + off, r, mass);
            }

            for (int i = 0; i < cores.Length; i++)
            {
                cores[i].airFriction = 0.91f;
                cores[i].terrainFriction = 0.95f;
            }

            // Dynamic connection lattice linking nucleus to all satellites and encircling the perimeter
            List<BodyChunkConnection> connsList = new List<BodyChunkConnection>();
            for (int i = 1; i < coreCount; i++)
            {
                float restD = Vector2.Distance(cores[0].pos, cores[i].pos);
                connsList.Add(new BodyChunkConnection(cores[0], cores[i], restD, ConnectionType.PullAndPush, 0.78f, 0.5f));
            }
            for (int i = 1; i < coreCount; i++)
            {
                int next = i == coreCount - 1 ? 1 : i + 1;
                float restD = Vector2.Distance(cores[i].pos, cores[next].pos);
                connsList.Add(new BodyChunkConnection(cores[i], cores[next], restD, ConnectionType.PullAndPush, 0.48f, 0.5f));
            }
            if (coreCount >= 5)
            {
                for (int i = 1; i <= coreCount / 2; i++)
                {
                    int opp = (i + (coreCount - 1) / 2);
                    if (opp < coreCount)
                    {
                        float restD = Vector2.Distance(cores[i].pos, cores[opp].pos);
                        connsList.Add(new BodyChunkConnection(cores[i], cores[opp], restD, ConnectionType.Push, 0.42f, 0.5f));
                    }
                }
            }
            coreConns = connsList.ToArray();
            bodyChunks = cores;
            connections = coreConns;
            maxHealth = health = 18f * sizeScale;
            armorResistance = 0.35f;

            // Tentacles distributed across the core nodes
            tentacles = new DLLTentacle[10];
            for (int i = 0; i < 10; i++)
            {
                float ang = (i / 10f) * Mathf.PI * 2f + Random.Range(-0.42f, 0.42f);
                int cIdx = coreCount == 1 ? 0 : (i % (coreCount - 1) + 1);
                int nodeCount = Random.Range(12, 19);
                float requestedReach = RWCreatureMeasurements.ToWorldUnits(
                    RWCreatureMeasurements.DaddyLongLegsLongestTentacleMeters) * sizeScale;
                if (i < 9) requestedReach *= Random.Range(0.68f, 0.95f);
                tentacles[i] = new DLLTentacle(i, cIdx, ang, requestedReach, nodeCount, cores[cIdx].pos);
            }

            bfsVisited = new int[room.width, room.height];
            bfsDist = new int[room.width, room.height];
            bfsNext = new Vector2Int[room.width, room.height];
            bfsQueue = new Vector2Int[room.width * room.height];

            sectorW = Mathf.Max(1, Mathf.CeilToInt((float)room.width / SectorSizeTiles));
            sectorH = Mathf.Max(1, Mathf.CeilToInt((float)room.height / SectorSizeTiles));
            sectorLastVisit = new int[sectorW, sectorH];

            roamGoal = spawnPos;
            targetPos = roamGoal;
            nextWaypoint = roamGoal;
            smoothWaypoint = roamGoal;
            lastStuckPos = spawnPos;
        }

        public void Reset(Vector2 spawnPos)
        {
            ResetBase(spawnPos);
            for (int i = 0; i < cores.Length; i++)
                cores[i].Reset(spawnPos + initialCoreOffsets[i]);

            for (int i = 0; i < tentacles.Length; i++)
                tentacles[i].Reset(cores[tentacles[i].coreIndex].pos);

            aiState = DLLAIState.Roam;
            roamGoal = spawnPos;
            targetPos = spawnPos;
            nextWaypoint = spawnPos;
            smoothWaypoint = spawnPos;
            lastStuckPos = spawnPos;
            investigateTimer = 0;
            deafTimer = 0;
            eatTimer = 0;
            alertFlare = 0f;
            holdingPlayer = false;
            consumedPlayer = false;
            eatingLizard = null;
            digestCooldown = 0;
            soundParticleTrigger = false;
            roamTimer = 0;
            pathRecalcTimer = 0;
            stuckTimer = 0;
            simTickCount = 0;
            cyclePhase = 0f;
            System.Array.Clear(sectorLastVisit, 0, sectorLastVisit.Length);
        }

        public void HearSound(Vector2 soundPos, float loudness)
        {
            if (deafTimer > 0 || consumedPlayer) return;

            float maxHearingDist = 760f * Mathf.Clamp(loudness, 0.35f, 1.75f);
            float dist = Vector2.Distance(MainCore.pos, soundPos);
            if (dist > maxHearingDist) return;

            targetPos = soundPos;
            investigateTimer = Mathf.Max(investigateTimer, Mathf.RoundToInt(480 * loudness));
            aiState = dist < 280f ? DLLAIState.Hunt : DLLAIState.Investigate;
            alertFlare = 1.0f;
            pathRecalcTimer = 0;

            soundParticleTrigger = true;
            Vector2 dir = (soundPos - MainCore.pos).normalized;
            soundParticleDir = dir.sqrMagnitude > 0.01f ? dir : Vector2.up;
        }

        public bool HitByRock(RWRock rock)
        {
            if (!alive || rock == null) return false;
            for (int c = 0; c < cores.Length; c++)
            {
                if (Vector2.Distance(rock.chunk.pos, cores[c].pos) < cores[c].rad + rock.chunk.rad + 2f)
                {
                    float hitDir = Mathf.Sign(rock.chunk.vel.x);
                    if (hitDir == 0f) hitDir = 1f;
                    rock.chunk.vel = new Vector2(-hitDir * 4.5f, 4.5f);
                    cores[c].vel += new Vector2(hitDir * 2.5f, 1.5f);
                    TakeDamage(new CreatureDamageInfo { damage = 0.45f, stunTicks = 24, impulse = Vector2.zero, hitPos = cores[c].pos, isBlunt = true });
                    if (!alive) return true;
                    deafTimer = Mathf.Max(deafTimer, 42);
                    aiState = DLLAIState.Deafened;
                    ReleaseAllPrey();
                    return true;
                }
            }

            for (int t = 0; t < tentacles.Length; t++)
            {
                DLLTentacle tent = tentacles[t];
                for (int n = 1; n < tent.nodes.Length; n++)
                {
                    if (Vector2.Distance(rock.chunk.pos, tent.nodes[n].pos) < rock.chunk.rad + 8.5f)
                    {
                        StunTentacle(tent, 1.3f, rock.chunk.vel * 0.4f, n);
                        rock.chunk.vel = new Vector2(-rock.chunk.vel.x * 0.35f, 3.8f);
                        HearSound(rock.chunk.pos, 1.1f);
                        return true;
                    }
                }
            }
            return false;
        }

        public void HitByLizardBite(Vector2 bitePos, float dmg, Vector2 impulse, RWCreature attacker = null)
        {
            if (!alive) return;
            for (int c = 0; c < cores.Length; c++)
            {
                if (Vector2.Distance(bitePos, cores[c].pos) < cores[c].rad + 14f)
                {
                    cores[c].vel += impulse * 0.5f;
                    TakeDamage(new CreatureDamageInfo { damage = dmg, stunTicks = 30, impulse = Vector2.zero, hitPos = cores[c].pos, isBite = true, attacker = attacker });
                    if (!alive) return;
                    deafTimer = Mathf.Max(deafTimer, 24);
                    aiState = DLLAIState.Deafened;
                    ReleaseAllPrey();
                    return;
                }
            }

            for (int t = 0; t < tentacles.Length; t++)
            {
                DLLTentacle tent = tentacles[t];
                for (int n = 2; n < tent.nodes.Length; n++)
                {
                    if (Vector2.Distance(bitePos, tent.nodes[n].pos) < 18f)
                    {
                        StunTentacle(tent, dmg, impulse, n);
                        HearSound(bitePos, 1.1f);
                        return;
                    }
                }
            }
        }

        private void StunTentacle(DLLTentacle tent, float dmg, Vector2 impulse, int nodeIndex)
        {
            tent.health = Mathf.Max(0f, tent.health - dmg);
            tent.stunTimer = tent.health <= 0.1f ? 130 : 75;
            tent.mode = TentacleMode.Search;
            tent.grabbedChunk = null;
            tent.grabbedLizard = null;
            tent.grabbedVulture = null;
            tent.nodes[nodeIndex].vel += impulse;
        }

        public void ReleaseAllPrey()
        {
            holdingPlayer = false;
            eatingLizard = null;
            eatTimer = 0;
            for (int i = 0; i < tentacles.Length; i++)
            {
                tentacles[i].grabbedChunk = null;
                tentacles[i].grabbedLizard = null;
                tentacles[i].grabbedVulture = null;
                tentacles[i].mode = TentacleMode.Search;
            }
        }

        public override void ReleaseAllGrabs() => ReleaseAllPrey();

        protected override void OnDeath(RWCreature killer)
        {
            aiState = DLLAIState.Idle;
            alertFlare = 0f;
            ReleaseAllPrey();
            for (int i = 0; i < tentacles.Length; i++)
                tentacles[i].mode = TentacleMode.Search;
        }

        public bool IsGrabbingLizard(Lizard liz)
        {
            for (int i = 0; i < tentacles.Length; i++)
                if (tentacles[i].grabbedLizard == liz) return true;
            return false;
        }

        public void UpdateTick(SlugcatPlayer player, List<Lizard> lizards, Vulture vulture = null)
        {
            TickBaseTimers();
            if (consumed) return;
            if (!alive)
            {
                IntegrateBodyChunks(room.gravity, 0.95f);
                SolveBodyTerrainAndConnections(ignorePlatforms: true);
                return;
            }
            simTickCount++;
            cyclePhase += 0.11f;
            alertFlare = Mathf.Max(0f, alertFlare - 0.02f);
            if (digestCooldown > 0) digestCooldown--;
            if (investigateTimer > 0) investigateTimer--;
            if (pathRecalcTimer > 0) pathRecalcTimer--;

            Vector2Int ct = room.WorldToTile(MainCore.pos);
            int sx = Mathf.Clamp(ct.x / SectorSizeTiles, 0, sectorW - 1);
            int sy = Mathf.Clamp(ct.y / SectorSizeTiles, 0, sectorH - 1);
            sectorLastVisit[sx, sy] = simTickCount;

            if (consumedPlayer)
            {
                player.grabbedByDLL = true;
                player.Head.pos = Vector2.Lerp(player.Head.pos, MainCore.pos, 0.5f);
                player.Hips.pos = Vector2.Lerp(player.Hips.pos, MainCore.pos, 0.5f);
                player.Head.vel = Vector2.zero;
                player.Hips.vel = Vector2.zero;
            }

            SenseNearbyPrey(player, lizards, vulture);
            UpdateAIState(player);

            if (pathRecalcTimer <= 0)
            {
                pathRecalcTimer = aiState == DLLAIState.Hunt ? 5 : 10;
                nextWaypoint = ComputeNextWaypoint(MainCore.pos, targetPos);
            }
            smoothWaypoint = Vector2.Lerp(smoothWaypoint, nextWaypoint, 0.30f);

            int gripCount = 0;
            for (int i = 0; i < tentacles.Length; i++)
                if (tentacles[i].stunTimer == 0 && tentacles[i].mode == TentacleMode.Grip) gripCount++;

            float coreGrav = (gripCount >= 1 && deafTimer == 0) ? room.gravity * 0.02f : room.gravity * 0.25f;
            float coreDrag = (gripCount >= 1) ? 0.92f : 0.98f;
            IntegrateBodyChunks(coreGrav, coreDrag);

            UpdateTentacles(player, lizards, vulture, gripCount);
            DriveCoreCluster(gripCount);

            bool grabbingPlayerNow = false;
            Lizard grabbingLiz = null;
            Vulture grabbingVult = null;
            float closestLizDist = float.MaxValue;

            for (int i = 0; i < tentacles.Length; i++)
            {
                BodyChunk gc = tentacles[i].grabbedChunk;
                if (gc == null) continue;
                if (gc == player.Head || gc == player.Hips)
                {
                    grabbingPlayerNow = true;
                }
                else if (tentacles[i].grabbedVulture != null)
                {
                    grabbingVult = tentacles[i].grabbedVulture;
                }
                else if (tentacles[i].grabbedLizard != null && !tentacles[i].grabbedLizard.consumed)
                {
                    float d = Vector2.Distance(MainCore.pos, tentacles[i].grabbedLizard.Body.pos);
                    if (d < closestLizDist)
                    {
                        closestLizDist = d;
                        grabbingLiz = tentacles[i].grabbedLizard;
                    }
                }
            }

            holdingPlayer = grabbingPlayerNow;
            player.grabbedByDLL = grabbingPlayerNow || consumedPlayer;

            if (holdingPlayer && !consumedPlayer)
            {
                float playerCloseDist = Mathf.Min(Vector2.Distance(player.Head.pos, MainCore.pos), Vector2.Distance(player.Hips.pos, MainCore.pos));
                if (playerCloseDist < MainCore.rad + 18f)
                {
                    eatTimer++;
                    aiState = DLLAIState.Eating;
                    player.Head.pos = Vector2.Lerp(player.Head.pos, MainCore.pos, 0.40f);
                    player.Hips.pos = Vector2.Lerp(player.Hips.pos, MainCore.pos + Vector2.down * 6f, 0.30f);
                    if (player.wantToJump > 0) eatTimer = Mathf.Max(0, eatTimer - 3);
                    if (eatTimer >= 55)
                    {
                        consumedPlayer = true;
                        player.consumedByHazard = true;
                        ReleaseAllPrey();
                    }
                }
            }
            else if (grabbingVult != null)
            {
                if (Vector2.Distance(grabbingVult.Body.pos, MainCore.pos) < MainCore.rad + 32f)
                {
                    grabbingVult.HitByBite((grabbingVult.Body.pos - MainCore.pos).normalized * 12f + Vector2.up * 8f, this);
                    grabbingVult.aiState = VultureAIState.RetreatToSky;
                    ReleaseAllPrey();
                }
            }
            else if (grabbingLiz != null)
            {
                eatingLizard = grabbingLiz;
                if (Vector2.Distance(grabbingLiz.Body.pos, MainCore.pos) < MainCore.rad + 20f)
                {
                    eatTimer++;
                    aiState = DLLAIState.Eating;
                    grabbingLiz.Body.pos = Vector2.Lerp(grabbingLiz.Body.pos, MainCore.pos, 0.40f);
                    if (eatTimer >= 55)
                    {
                        EmitAudio(CreatureAudioType.BiteSnap, MainCore.pos, 0.8f, 0.8f, 320f, 0.65f);
                        grabbingLiz.Unregister();
                        digestCooldown = 35;
                        ReleaseAllPrey();
                    }
                }
            }
            else
            {
                eatingLizard = null;
                eatTimer = 0;
            }

            SolveBodyTerrainAndConnections(ignorePlatforms: true);
        }

        private void SenseNearbyPrey(SlugcatPlayer player, List<Lizard> lizards, Vulture vulture)
        {
            if (deafTimer > 0 || holdingPlayer || eatingLizard != null) return;

            float bestScore = 0f;
            Vector2 bestPos = Vector2.zero;

            if (!consumedPlayer && CanAttackTarget(player) && !player.consumedByHazard)
            {
                float d = Vector2.Distance(MainCore.pos, player.Head.pos);
                float pSpeed = player.Head.vel.magnitude;
                if (d < 155f || (d < 460f && pSpeed > 1.6f))
                {
                    float score = ScoreTarget(player, d) * ((1f - d / 500f) + pSpeed * 0.15f);
                    if (score > bestScore) { bestScore = score; bestPos = player.Head.pos; }
                }
            }

            if (lizards != null && digestCooldown == 0)
            {
                for (int i = 0; i < lizards.Count; i++)
                {
                    Lizard liz = lizards[i];
                    if (liz.consumed || !CanAttackTarget(liz)) continue;
                    float d = Vector2.Distance(MainCore.pos, liz.Body.pos);
                    float lSpeed = liz.Body.vel.magnitude;
                    if (liz.noiseTrigger || d < 185f || (d < 480f && lSpeed > 1.3f))
                    {
                        float score = ScoreTarget(liz, d) * ((1f - d / 520f) * 0.9f + (liz.noiseTrigger ? 0.5f : lSpeed * 0.12f));
                        if (score > bestScore) { bestScore = score; bestPos = liz.Body.pos; }
                    }
                }
            }

            if (vulture != null && CanAttackTarget(vulture) && vulture.aiState != VultureAIState.SkyPatrol)
            {
                float d = Vector2.Distance(MainCore.pos, vulture.Body.pos);
                if (d < 520f)
                {
                    float score = ScoreTarget(vulture, d) * (1f - d / 560f) * 0.85f;
                    if (score > bestScore) { bestScore = score; bestPos = vulture.Body.pos; }
                }
            }

            if (bestScore > 0.15f)
            {
                targetPos = bestPos;
                investigateTimer = Mathf.Max(investigateTimer, 220);
                alertFlare = Mathf.Max(alertFlare, 0.75f);
            }
        }

        private void UpdateAIState(SlugcatPlayer player)
        {
            if (deafTimer > 0)
            {
                aiState = DLLAIState.Deafened;
                return;
            }

            if (holdingPlayer || eatingLizard != null)
            {
                aiState = DLLAIState.Hunt;
                targetPos = holdingPlayer ? player.Head.pos : eatingLizard.Body.pos;
                investigateTimer = 320;
                return;
            }

            if (investigateTimer > 0)
            {
                aiState = Vector2.Distance(MainCore.pos, targetPos) < 280f ? DLLAIState.Hunt : DLLAIState.Investigate;
                if (Vector2.Distance(MainCore.pos, targetPos) < 32f && investigateTimer > 70)
                    investigateTimer = 70;
            }
            else
            {
                aiState = DLLAIState.Roam;
                roamTimer--;
                if (roamTimer <= 0 || Vector2.Distance(MainCore.pos, roamGoal) < 58f)
                {
                    roamTimer = Random.Range(65, 115);
                    roamGoal = PickExplorationWaypoint();
                    pathRecalcTimer = 0;
                }
                targetPos = roamGoal;
            }
        }

        private Vector2 PickExplorationWaypoint()
        {
            int waterTileY = room.hasWater ? Mathf.CeilToInt(room.waterLevel / RWRoom.TileSize) + 2 : 3;
            int minY = Mathf.Clamp(waterTileY, 3, room.height - 4);
            int maxY = room.height - 3;

            Vector2 bestPos = MainCore.pos;
            float bestScore = -999999f;

            for (int tries = 0; tries < 28; tries++)
            {
                int tx = Random.Range(3, room.width - 3);
                int ty = Random.Range(minY, maxY);
                if (room.IsSolidLike(tx, ty)) continue;

                Vector2 cand = room.TileToWorldCenter(tx, ty);
                float dist = Vector2.Distance(MainCore.pos, cand);
                if (dist < 110f) continue;

                int sx = Mathf.Clamp(tx / SectorSizeTiles, 0, sectorW - 1);
                int sy = Mathf.Clamp(ty / SectorSizeTiles, 0, sectorH - 1);
                float unvisitedAge = simTickCount - sectorLastVisit[sx, sy];

                bool nearGrip = room.IsSolidLike(tx - 1, ty) || room.IsSolidLike(tx + 1, ty) ||
                                room.IsSolidLike(tx, ty - 1) || room.IsSolidLike(tx, ty + 1) ||
                                room.GetTile(tx, ty).verticalPole || room.GetTile(tx, ty).horizontalPole;

                float score = unvisitedAge * 1.6f + (nearGrip ? 160f : 0f) - dist * 0.22f + Random.Range(0f, 95f);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestPos = cand;
                }
            }
            return bestPos;
        }

        private void DriveCoreCluster(int gripCount)
        {
            if (deafTimer > 0 || holdingPlayer || eatingLizard != null) return;

            if (Vector2.Distance(MainCore.pos, lastStuckPos) < 2.2f)
            {
                stuckTimer++;
                if (stuckTimer > 28)
                {
                    stuckTimer = 0;
                    if (aiState == DLLAIState.Roam)
                    {
                        roamGoal = PickExplorationWaypoint();
                        targetPos = roamGoal;
                    }
                    pathRecalcTimer = 0;
                    MainCore.vel += (smoothWaypoint - MainCore.pos).normalized * 4.5f + Vector2.up * 2.5f;
                }
            }
            else
            {
                stuckTimer = 0;
                lastStuckPos = MainCore.pos;
            }

            Vector2 toTarget = smoothWaypoint - MainCore.pos;
            float dist = toTarget.magnitude;
            if (dist < 6f) return;

            Vector2 dir = toTarget / dist;
            float baseSpeed = (aiState == DLLAIState.Hunt) ? 7.2f
                            : (aiState == DLLAIState.Investigate ? 6.2f : 4.6f);
            float gripFactor = Mathf.Clamp(0.65f + gripCount * 0.20f, 0.65f, 1.60f);
            float heave = 1f + Mathf.Sin(cyclePhase * 1.6f) * 0.26f;

            Vector2 desiredVel = dir * (baseSpeed * gripFactor * heave);

            if (MainCore.contactPoint.x != 0 && Mathf.Abs(dir.y) < 0.65f)
                desiredVel.y += (dir.y >= 0f ? 1f : -1f) * baseSpeed * 0.85f;
            if (MainCore.contactPoint.y != 0 && Mathf.Abs(dir.x) < 0.65f)
                desiredVel.x += (dir.x >= 0f ? 1f : -1f) * baseSpeed * 0.85f;

            MainCore.vel = Vector2.Lerp(MainCore.vel, desiredVel, 0.30f);
            for (int i = 1; i < cores.Length; i++)
                cores[i].vel = Vector2.Lerp(cores[i].vel, desiredVel * 0.95f, 0.22f);
        }

        private void UpdateTentacles(SlugcatPlayer player, List<Lizard> lizards, Vulture vulture, int gripCount)
        {
            Vector2 moveDir = (smoothWaypoint - MainCore.pos).normalized;
            if (moveDir.sqrMagnitude < 0.01f) moveDir = Vector2.right;

            float distToTarget = Vector2.Distance(MainCore.pos, targetPos);
            int preyTentacleCount = 0;

            for (int t = 0; t < tentacles.Length; t++)
            {
                DLLTentacle tent = tentacles[t];
                BodyChunk anchor = cores[tent.coreIndex];

                if (tent.health < tent.maxHealth)
                    tent.health = Mathf.Min(tent.maxHealth, tent.health + 0.0008f);

                if (tent.stunTimer > 0)
                {
                    tent.stunTimer--;
                    tent.mode = TentacleMode.Search;
                    tent.grabbedChunk = null;
                    tent.grabbedLizard = null;
                    tent.grabbedVulture = null;
                }

                if (tent.grabbedLizard != null && tent.grabbedLizard.consumed)
                {
                    tent.grabbedChunk = null;
                    tent.grabbedLizard = null;
                    tent.mode = TentacleMode.Search;
                }

                float targetStretch = 1.15f;
                if (tent.mode == TentacleMode.ReachPrey) targetStretch = tent.maxStretchFactor;
                else if (tent.mode == TentacleMode.PullPrey) targetStretch = 0.58f;
                else if (tent.mode == TentacleMode.Grip) targetStretch = 1.65f;
                else if (tent.mode == TentacleMode.Search) targetStretch = distToTarget > tent.baseSegLen * 9f ? 1.65f : 1.35f;

                float stretchLerp = tent.mode == TentacleMode.ReachPrey ? 0.24f : 0.16f;
                tent.currentSegLen = Mathf.Lerp(tent.currentSegLen, tent.baseSegLen * targetStretch, stretchLerp);

                for (int n = 1; n < tent.nodes.Length; n++)
                {
                    DLLTentacleNode node = tent.nodes[n];
                    node.lastPos = node.pos;
                    node.vel *= 0.87f;
                    node.vel.y -= room.gravity * (tent.stunTimer > 0 ? 0.45f : 0.03f);

                    if (tent.stunTimer == 0)
                    {
                        float curl = Mathf.Sin(cyclePhase * tent.waveSpeed + tent.wavePhase - n * 0.48f) * tent.waveAmp;
                        float secondary = Mathf.Cos(cyclePhase * 1.9f + t * 2.3f + n * 1.15f) * 0.14f;
                        Vector2 perp = new Vector2(-tent.idealDir.y, tent.idealDir.x);
                        node.vel += perp * (curl + secondary);
                    }
                    node.pos += node.vel;
                }

                if (tent.stunTimer == 0)
                {
                    bool wantPreyReach = (aiState == DLLAIState.Hunt || aiState == DLLAIState.Investigate) &&
                                         distToTarget < tent.TotalReach * 1.65f &&
                                         preyTentacleCount < 6 &&
                                         Vector2.Dot(new Vector2(Mathf.Cos(tent.baseAngle), Mathf.Sin(tent.baseAngle)), moveDir) > -0.40f;

                    if ((tent.mode == TentacleMode.Search || tent.mode == TentacleMode.ReachPrey) && tent.grabbedChunk == null)
                    {
                        if (wantPreyReach)
                        {
                            tent.mode = TentacleMode.ReachPrey;
                            preyTentacleCount++;
                        }
                        else
                        {
                            tent.mode = TentacleMode.Search;
                        }
                    }

                    DLLTentacleNode tip = tent.nodes[tent.nodes.Length - 1];

                    if (tent.mode == TentacleMode.Grip)
                    {
                        tent.gripTimer++;
                        tip.pos = tent.gripPos;
                        tip.vel = Vector2.zero;

                        float reachDist = Vector2.Distance(anchor.pos, tent.gripPos);
                        Vector2 pullDir = (tent.gripPos - anchor.pos).normalized;
                        if (Vector2.Dot(pullDir, moveDir) > -0.15f && reachDist > tent.TotalReach * 0.32f)
                            anchor.vel += pullDir * 0.72f;

                        bool behindMove = Vector2.Dot(pullDir, moveDir) < -0.35f && reachDist > tent.TotalReach * 0.44f;
                        if (reachDist > tent.TotalReach * 1.10f || tent.gripTimer > 62 || (behindMove && gripCount >= 2))
                        {
                            tent.mode = TentacleMode.Search;
                            tent.gripTimer = 0;
                        }
                    }
                    else if (tent.mode == TentacleMode.ReachPrey)
                    {
                        Vector2 toPrey = (targetPos - tip.pos).normalized;
                        tent.idealDir = toPrey;
                        tip.vel += toPrey * 4.8f;
                    }
                    else if (tent.mode == TentacleMode.PullPrey && tent.grabbedChunk != null)
                    {
                        tip.pos = tent.grabbedChunk.pos;
                        tip.vel = Vector2.zero;

                        Vector2 toCore = MainCore.pos - tent.grabbedChunk.pos;
                        float d = toCore.magnitude;
                        if (d > 1f)
                        {
                            Vector2 reel = toCore / d;
                            bool struggle = (tent.grabbedChunk == player.Head || tent.grabbedChunk == player.Hips) && player.wantToJump > 0;
                            float pullPow = struggle ? 1.85f : 3.4f;
                            tent.grabbedChunk.vel = Vector2.Lerp(tent.grabbedChunk.vel, reel * 9.5f, 0.34f) + reel * pullPow;
                            anchor.vel -= reel * 0.25f;
                        }

                        if (d > tent.TotalReach * 1.35f || deafTimer > 0)
                        {
                            tent.grabbedChunk = null;
                            tent.grabbedLizard = null;
                            tent.grabbedVulture = null;
                            tent.mode = TentacleMode.Search;
                        }
                    }
                    else
                    {
                        Vector2 radial = new Vector2(Mathf.Cos(tent.baseAngle + Mathf.Sin(cyclePhase * 0.4f + t) * 0.35f),
                                                     Mathf.Sin(tent.baseAngle + Mathf.Sin(cyclePhase * 0.4f + t) * 0.35f));
                        tent.idealDir = (radial * 0.60f + moveDir * 0.80f).normalized;
                        tip.vel += tent.idealDir * 2.65f;

                        float anchorDist = Vector2.Distance(anchor.pos, tip.pos);
                        if (anchorDist > 36f && anchorDist < tent.TotalReach * 0.94f && TryFindAnchor(tip.pos, out Vector2 anchorPt))
                        {
                            tent.mode = TentacleMode.Grip;
                            tent.gripPos = anchorPt;
                            tent.gripTimer = 0;
                            tip.pos = anchorPt;
                        }
                    }

                    if (tent.grabbedChunk == null && !consumedPlayer && deafTimer == 0 && digestCooldown == 0)
                    {
                        for (int n = 3; n < tent.nodes.Length; n++)
                        {
                            Vector2 np = tent.nodes[n].pos;
                            BodyChunk hitChunk = null;
                            Lizard hitLiz = null;
                            Vulture hitVult = null;

                            if (CanAttackTarget(player) && Vector2.Distance(np, player.Head.pos) < player.Head.rad + 8.5f) hitChunk = player.Head;
                            else if (Vector2.Distance(np, player.Hips.pos) < player.Hips.rad + 8.5f) hitChunk = player.Hips;
                            else if (vulture != null && CanAttackTarget(vulture) && vulture.aiState != VultureAIState.SkyPatrol && Vector2.Distance(np, vulture.Body.pos) < vulture.Body.rad + 11f)
                            {
                                hitChunk = vulture.Body;
                                hitVult = vulture;
                            }
                            else if (lizards != null)
                            {
                                for (int l = 0; l < lizards.Count; l++)
                                {
                                    Lizard liz = lizards[l];
                                    if (liz.consumed || !CanAttackTarget(liz)) continue;
                                    for (int c = 0; c < 3; c++)
                                    {
                                        if (Vector2.Distance(np, liz.bodyChunks[c].pos) < liz.bodyChunks[c].rad + 8f)
                                        {
                                            hitChunk = liz.bodyChunks[c];
                                            hitLiz = liz;
                                            break;
                                        }
                                    }
                                    if (hitChunk != null) break;
                                }
                            }

                            if (hitChunk != null)
                            {
                                targetPos = hitChunk.pos;
                                investigateTimer = 420;
                                alertFlare = 1.0f;
                                tent.grabbedChunk = hitChunk;
                                tent.grabbedLizard = hitLiz;
                                tent.grabbedVulture = hitVult;
                                tent.mode = TentacleMode.PullPrey;
                                EmitAudio(CreatureAudioType.BiteHit, hitChunk.pos, 0.55f, 0.82f, 200f, 0.45f);
                                if (hitLiz != null) hitLiz.ReleaseGrab();
                                else if (hitVult == null) holdingPlayer = true;
                                break;
                            }
                        }
                    }
                }

                tent.nodes[0].pos = anchor.pos;
                tent.nodes[0].lastPos = anchor.lastPos;
                for (int iter = 0; iter < 4; iter++)
                {
                    tent.nodes[0].pos = anchor.pos;
                    if (tent.mode == TentacleMode.Grip && tent.stunTimer == 0)
                        tent.nodes[tent.nodes.Length - 1].pos = tent.gripPos;
                    else if (tent.mode == TentacleMode.PullPrey && tent.grabbedChunk != null)
                        tent.nodes[tent.nodes.Length - 1].pos = tent.grabbedChunk.pos;

                    for (int n = 0; n < tent.nodes.Length - 1; n++)
                    {
                        DLLTentacleNode a = tent.nodes[n];
                        DLLTentacleNode b = tent.nodes[n + 1];
                        float targetSegDist = tent.currentSegLen * tent.nodeSegFactors[n];
                        Vector2 delta = b.pos - a.pos;
                        float dist = delta.magnitude;
                        if (dist > targetSegDist && dist > 0.0001f)
                        {
                            Vector2 corr = (delta / dist) * (dist - targetSegDist);
                            if (n == 0) b.pos -= corr;
                            else { a.pos += corr * 0.5f; b.pos -= corr * 0.5f; }
                        }

                        bool isTipGripping = (n == tent.nodes.Length - 2) && (tent.mode == TentacleMode.Grip || tent.mode == TentacleMode.PullPrey);
                        if (n > 0 && !isTipGripping && room.IsPointSolid(b.pos))
                        {
                            Vector2Int tc = room.WorldToTile(b.pos);
                            Vector2 center = room.TileToWorldCenter(tc.x, tc.y);
                            Vector2 outDir = (b.pos - center).normalized;
                            if (outDir.sqrMagnitude < 0.01f) outDir = Vector2.up;
                            b.pos += outDir * 3.0f;
                        }
                    }
                }
            }
        }

        private Vector2 ComputeNextWaypoint(Vector2 startWorld, Vector2 goalWorld)
        {
            Vector2Int start = room.WorldToTile(startWorld);
            Vector2Int goal = room.WorldToTile(goalWorld);

            start.x = Mathf.Clamp(start.x, 1, room.width - 2);
            start.y = Mathf.Clamp(start.y, 1, room.height - 2);
            goal.x = Mathf.Clamp(goal.x, 1, room.width - 2);
            goal.y = Mathf.Clamp(goal.y, 1, room.height - 2);

            if (start == goal || room.HasLineOfSight(startWorld, goalWorld))
                return goalWorld;

            if (room.IsSolidLike(goal.x, goal.y))
            {
                for (int i = 0; i < BfsDirs.Length; i++)
                {
                    Vector2Int nb = goal + BfsDirs[i];
                    if (room.InBounds(nb.x, nb.y) && !room.IsSolidLike(nb.x, nb.y)) { goal = nb; break; }
                }
            }

            bfsSearchId++;
            if (bfsSearchId >= int.MaxValue - 1)
            {
                System.Array.Clear(bfsVisited, 0, bfsVisited.Length);
                bfsSearchId = 1;
            }

            int head = 0, tail = 0;
            bfsVisited[goal.x, goal.y] = bfsSearchId;
            bfsDist[goal.x, goal.y] = 0;
            bfsNext[goal.x, goal.y] = goal;
            bfsQueue[tail++] = goal;

            while (head < tail)
            {
                int bestIdx = head;
                int bestD = bfsDist[bfsQueue[head].x, bfsQueue[head].y];
                for (int q = head + 1; q < tail; q++)
                {
                    int d = bfsDist[bfsQueue[q].x, bfsQueue[q].y];
                    if (d < bestD) { bestD = d; bestIdx = q; }
                }
                Vector2Int cur = bfsQueue[bestIdx];
                bfsQueue[bestIdx] = bfsQueue[head++];

                if (cur == start) break;
                int curD = bfsDist[cur.x, cur.y];

                for (int i = 0; i < BfsDirs.Length; i++)
                {
                    Vector2Int nb = cur + BfsDirs[i];
                    if (!room.InBounds(nb.x, nb.y) || room.IsSolidLike(nb.x, nb.y)) continue;

                    bool hasAnchorNearby = room.IsSolidLike(nb.x - 1, nb.y) || room.IsSolidLike(nb.x + 1, nb.y) ||
                                           room.IsSolidLike(nb.x, nb.y - 1) || room.IsSolidLike(nb.x, nb.y + 1) ||
                                           room.GetTile(nb.x, nb.y).verticalPole || room.GetTile(nb.x, nb.y).horizontalPole;
                    int stepCost = hasAnchorNearby ? 1 : 2;
                    int nextD = curD + stepCost;

                    if (bfsVisited[nb.x, nb.y] != bfsSearchId)
                    {
                        bfsVisited[nb.x, nb.y] = bfsSearchId;
                        bfsDist[nb.x, nb.y] = nextD;
                        bfsNext[nb.x, nb.y] = cur;
                        bfsQueue[tail++] = nb;
                    }
                    else if (nextD < bfsDist[nb.x, nb.y])
                    {
                        bfsDist[nb.x, nb.y] = nextD;
                        bfsNext[nb.x, nb.y] = cur;
                    }
                }
            }

            if (bfsVisited[start.x, start.y] == bfsSearchId)
            {
                Vector2Int stepTile = bfsNext[start.x, start.y];
                if (bfsVisited[stepTile.x, stepTile.y] == bfsSearchId)
                    stepTile = bfsNext[stepTile.x, stepTile.y];
                return room.TileToWorldCenter(stepTile.x, stepTile.y);
            }

            return goalWorld;
        }

        private bool TryFindAnchor(Vector2 p, out Vector2 anchor)
        {
            for (int i = 0; i < AnchorProbeOffsets.Length; i++)
            {
                Vector2 probe = p + AnchorProbeOffsets[i];
                if (room.IsPointSolid(probe))
                {
                    anchor = probe;
                    return true;
                }
                Vector2Int tc = room.WorldToTile(probe);
                Tile tile = room.GetTile(tc.x, tc.y);
                if (tile.verticalPole)
                {
                    anchor = new Vector2((tc.x + 0.5f) * RWRoom.TileSize, probe.y);
                    return true;
                }
                if (tile.horizontalPole)
                {
                    anchor = new Vector2(probe.x, (tc.y + 0.5f) * RWRoom.TileSize);
                    return true;
                }
                if (tile.type == TileType.Platform)
                {
                    float topY = (tc.y + 1) * RWRoom.TileSize;
                    if (Mathf.Abs(probe.y - topY) < 8f)
                    {
                        anchor = new Vector2(probe.x, topY - 2f);
                        return true;
                    }
                }
            }
            anchor = p;
            return false;
        }
    }
}
