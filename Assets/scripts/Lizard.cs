using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public enum LizardSpecies { Pink, Green, Blue, White, Yellow, Black, Salamander, Cyan, Red }
    public enum LizardAIState { Patrol, Wait, Investigate, Stalk, Hiss, Hunt, BiteWindup, Lunge, Frustrated, Stunned, Lurk, JetCharge, JetLeaping, PoppedBalloon, SpitWindup }
    public enum LimbMode { Grip, CatchingUp, Reaching, Dangle }

    public enum HeadAttachmentType { None, CurvedMane, SleekFrills, Antennae }
    public enum DorsalAttachmentType { None, CurvedTeardrops, ShortSpikes, JumpRings }
    public enum TailAttachmentType { None, CurvedTeardropFins, SmallFeathers, SymmetricLeafScales }
    public enum TongueStyle { None, Standard, FishingRod }

    public class LizardVisualConfig
    {
        public Color primaryColor = new Color(0.0549f, 0.9922f, 0.0078f, 1f);
        public Color bodyDarkColor = new Color(0.005f, 0.005f, 0.005f, 1f);
        public bool limbsMatchBodyDark = false;
        public bool glowingEyes = false;
        public bool glowingTeeth = false;
        public bool syncHeadFlashWithCharge = false;
        public float torsoThicknessScale = 0.96f;
        public float headThicknessScale = 0.92f;
        public float eyeRadiusScale = 1.0f;

        public float[] tailRadii = { 8.0f, 7.4f, 6.8f, 6.1f, 5.4f, 4.7f, 4.0f, 3.3f, 2.6f, 1.9f };
        public float[] spineRadii = {
            8.6f, 10.0f, 10.8f, 10.4f, 9.5f, 8.6f,
            8.0f, 7.4f, 6.8f, 6.1f, 5.4f, 4.7f, 4.0f, 3.3f, 2.6f, 1.9f
        };
        public float tailBaseStiffness = 0.18f;
        public float tailTipStiffness = 0.02f;
        public float tailMaxBendDeg = 24f;

        // Head attachments
        public HeadAttachmentType headAttachment = HeadAttachmentType.SleekFrills;
        public int headFinCount = 4;
        public float headFinMinLen = 8.5f;
        public float headFinMaxLen = 15.0f;
        public float headFinWidthRatio = 0.28f;
        public float headFinStartDeg = 212f;
        public float headFinEndDeg = 156f;

        // Dorsal attachments
        public DorsalAttachmentType dorsalAttachment = DorsalAttachmentType.CurvedTeardrops;
        public int dorsalRows = 2;
        public int dorsalPerRow = 6;
        public float dorsalBaseLen = 8.4f;
        public float dorsalWidthRatio = 0.34f;
        public float dorsalCurveRatio = 0.42f;

        // Tail attachments
        public TailAttachmentType tailAttachment = TailAttachmentType.CurvedTeardropFins;
        public float[] tailFinLengths = { 18.0f, 22.0f, 14.5f };
        public float[] tailFinLeansDeg = { 34f, 44f, 54f };
        public float[] tailFinCurvatures = { 0.38f, 0.44f, 0.36f };
        public bool hasTailTipFin = true;
        public float tailTipFinLength = 16.0f;

        public TongueStyle tongueStyle = TongueStyle.None;
    }

    public struct LizardPersonality
    {
        public float aggression;
        public float bravery;
        public float dominance;
        public float energy;
        public float nervous;
        public float sympathy;

        public static LizardPersonality Generate(int seed)
        {
            Random.State prev = Random.state;
            Random.InitState(seed * 7919 + 1013);
            float b = Random.value;
            float e = Random.value;
            float s = Random.value;
            float a = Mathf.Clamp01(Random.value * 0.7f + (1f - s) * 0.3f);
            float d = Mathf.Clamp01(Random.value * 0.4f + a * 0.4f + b * 0.2f);
            float n = Mathf.Clamp01(Random.value * 0.4f + e * 0.4f + (1f - b) * 0.2f);
            Random.state = prev;
            return new LizardPersonality { aggression = a, bravery = b, dominance = d, energy = e, nervous = n, sympathy = s };
        }
    }

    public struct RedSalivaSpit
    {
        public Vector2 pos;
        public Vector2 vel;
        public bool active;
        public int life;
    }

    public class LizardLimb
    {
        public int index;
        public bool isFront;
        public float sideBias;
        public LimbMode mode = LimbMode.Dangle;
        public Vector2 gripPos;
        public Vector2 stepStartPos;
        public Vector2 pos;
        public Vector2 lastPos;
        public Vector2 vel;
        public float reachLength;
        public int gripTime;
        public int outOfReachFrames;

        public LizardLimb(int index, bool isFront, float sideBias, float reachLength, Vector2 startPos)
        {
            this.index = index;
            this.isFront = isFront;
            this.sideBias = sideBias;
            this.reachLength = reachLength;
            this.pos = startPos;
            this.lastPos = startPos;
            this.gripPos = startPos;
            this.stepStartPos = startPos;
            this.vel = Vector2.zero;
        }
    }

    // ==================== EXTENSIBLE BASE LIZARD CLASS ====================

    public class Lizard : RWCreature
    {
        public LizardSpecies species;
        public LizardPersonality personality;
        public int lizardID;

        public BodyChunkConnection connHeadBody;
        public BodyChunkConnection connBodyHips;
        public BodyChunkConnection connHeadHips;
        public LizardLimb[] limbs;

        public LizardAIState aiState = LizardAIState.Patrol;
        public int flipDirection = -1;
        public float walkCycle;
        public int hissCooldown;
        public int stateTimer;
        public float jawOpen;
        public float aggressionFlare;
        public int biteTimer;
        public int biteCooldown;
        private int lastFootstepBeat;
        public int jumpCooldown;
        public int idleWaitTimer;
        public int escapeCooldown;
        public int grabHoldTimer;
        public int stuckTimer;
        public int framesInLegalTerrain;
        public Vector2 lastStuckCheckPos;
        public Vector2 lookTarget;

        // ---------- Physical Dynamics ----------
        public float rollAngle;
        public float targetRollAngle;
        public bool jackknifing;
        private int jackknifeTimer;
        private float jackknifeDirY = 1f;

        public bool isClimbingVertPole { get; private set; }
        public bool isClimbingWall { get; private set; }
        public bool isClimbingCeiling { get; private set; }

        public BodyChunk grabbedChunk;
        public Lizard grabbedLizard;
        protected SlugcatPlayer cachedPlayer;
        public bool holdingPlayer => grabbedChunk != null && cachedPlayer != null && (grabbedChunk == cachedPlayer.Head || grabbedChunk == cachedPlayer.Hips);

        // Species state fields
        public static readonly List<Lizard> AllYellowLizards = new List<Lizard>();
        public static Vector2 SharedYellowPackTarget = Vector2.zero;
        public static int SharedYellowPackAlertTimer = 0;
        public bool isPackAlpha;
        public int antennaeAlertTimer;

        public float camoAmount;
        public bool tongueActive;
        public bool tongueLatched;
        public Vector2 tonguePos;
        public Vector2 tongueVel;
        public int tongueTimer;
        public int tongueCooldown;
        public BodyChunk tongueTargetChunk;
        public int lurkTimer;

        public int whiskerFlashTimer;
        public int jetChargeTimer;
        public int jetLeapTimer;
        public int jetCooldown;
        public Vector2 jetDir;
        public int poppedBalloonTimer;
        public int spitCooldown;
        public readonly List<RedSalivaSpit> activeSpits = new List<RedSalivaSpit>();

        public float JetChargeProgress => aiState == LizardAIState.JetCharge ? Mathf.Clamp01(1f - jetChargeTimer / 16f) : 0f;

        public Vector2 targetGoal;
        public Vector2 investigatePos;
        public Vector2 denPos;
        public int investigateTimer;
        public int patrolIndex;
        protected Vector2[] patrolPoints;
        protected int pathRecalcTimer;
        protected Vector2 nextWaypoint;
        protected Vector2 smoothWaypoint;
        protected bool pathFound;
        protected int simTickCount;
        public int SimTickCount => simTickCount;

        protected BodyChunk activeTargetChunk;
        protected Lizard activeTargetLizard;
        protected Vulture activeTargetVulture;
        protected DaddyLongLegs activeTargetDLL;

        // Weighted BFS / Dijkstra scratch buffers (support overridable traversal penalties)
        private int[,] bfsVisited;
        private int[,] bfsDist;
        private Vector2Int[,] bfsNext;
        private Vector2Int[] bfsQueue;
        private int bfsSearchId;

        protected static readonly Vector2Int[] BfsDirs =
        {
            Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down,
            new Vector2Int(-1, 1), new Vector2Int(1, 1), new Vector2Int(-1, -1), new Vector2Int(1, -1)
        };

        public BodyChunk Head => bodyChunks[0];
        public BodyChunk Body => bodyChunks[1];
        public BodyChunk Hips => bodyChunks[2];

        public override float FoodChainTier
        {
            get
            {
                switch (species)
                {
                    case LizardSpecies.Green: return RWFoodChain.TierGreenLizard;
                    case LizardSpecies.Pink: return RWFoodChain.TierPinkLizard;
                    case LizardSpecies.Yellow: return RWFoodChain.TierYellowLizard;
                    case LizardSpecies.Cyan: return RWFoodChain.TierCyanLizard;
                    case LizardSpecies.White: return RWFoodChain.TierWhiteLizard;
                    case LizardSpecies.Red: return RWFoodChain.TierRedLizard;
                    default: return RWFoodChain.TierBlueLizard;
                }
            }
        }

        public override Color LifeBarColor
        {
            get
            {
                switch (species)
                {
                    case LizardSpecies.Green: return new Color(0.25f, 0.85f, 0.30f, 1f);
                    case LizardSpecies.Pink: return new Color(0.90f, 0.25f, 0.90f, 1f);
                    case LizardSpecies.Yellow: return new Color(1f, 0.72f, 0.12f, 1f);
                    case LizardSpecies.Cyan: return new Color(0.12f, 0.90f, 0.95f, 1f);
                    case LizardSpecies.White: return new Color(0.90f, 0.92f, 0.90f, 1f);
                    case LizardSpecies.Red: return new Color(0.92f, 0.20f, 0.18f, 1f);
                    default: return new Color(0.38f, 0.56f, 0.92f, 1f);
                }
            }
        }

        // ---------- Extensible Virtual Species Properties ----------
        public virtual float MaxHealth => 2.5f;
        public virtual float SpeciesMassScale => 1.0f;
        public virtual float BodyRadiusScale => 1.0f;
        public virtual float SpeciesBaseSpeed => 4.1f;
        public virtual float PatrolSpeed => Mathf.Clamp(SpeciesBaseSpeed * 0.92f, 2.8f, 5.4f);
        public virtual float HuntSpeed => Mathf.Clamp(SpeciesBaseSpeed * 1.42f, 4.4f, 7.6f);
        public virtual float PoleClimbFactor => 1.0f;

        public virtual bool CanClimbPoles => species != LizardSpecies.Green;
        public virtual bool CanClimbWalls => room.gravity < 0.135f;
        public virtual bool CanClimbCeilings => room.gravity < 0.135f;
        public virtual bool IsTerritorial => false;
        public virtual bool ImmuneToSmallBites => false;

        public virtual float VisualRadius => 900f;
        public virtual int BiteDelayTicks => 12;
        public virtual float AttemptBiteRadius => 80f;
        public virtual float BiteDamage => 1.0f;
        public virtual float BiteDamageChance => 1f / 3f;
        public virtual float TongueRange => 0f;

        public float LimbReach => 29.7f;
        public float GrabEscapeProgress => holdingPlayer ? Mathf.Clamp01(grabHoldTimer / (species == LizardSpecies.Red ? 140f : 65f)) : 0f;

        protected const float NormalSegmentDist = 20.0f;
        protected const float NormalHeadHipsPush = 36.5f;

        // Factory for derived species classes
        public static Lizard Create(RWRoom room, Vector2 spawnPos, LizardSpecies species, int patrolOffset = 0)
        {
            switch (species)
            {
                case LizardSpecies.Green: return new GreenLizard(room, spawnPos, patrolOffset);
                case LizardSpecies.Pink: return new PinkLizard(room, spawnPos, patrolOffset);
                case LizardSpecies.Yellow: return new YellowLizard(room, spawnPos, patrolOffset);
                case LizardSpecies.Cyan: return new CyanLizard(room, spawnPos, patrolOffset);
                case LizardSpecies.White: return new WhiteLizard(room, spawnPos, patrolOffset);
                default: return new Lizard(room, spawnPos, species, patrolOffset);
            }
        }

        public Lizard(RWRoom room, Vector2 spawnPos, LizardSpecies species, int patrolOffset = 0)
            : base(room, patrolOffset)
        {
            this.species = species;
            this.lizardID = patrolOffset;
            this.personality = LizardPersonality.Generate(patrolOffset);
            maxHealth = MaxHealth;
            health = maxHealth;

            bodyChunks = new BodyChunk[3];
            float rScale = BodyRadiusScale;
            float massScale = SpeciesMassScale;

            bodyChunks[0] = new BodyChunk(spawnPos + new Vector2(-NormalSegmentDist, 0f), 8.5f * rScale, 0.85f * massScale);
            bodyChunks[1] = new BodyChunk(spawnPos, 8.8f * rScale, 1.0f * massScale);
            bodyChunks[2] = new BodyChunk(spawnPos + new Vector2(NormalSegmentDist, 0f), 8.5f * rScale, 0.9f * massScale);

            connHeadBody = new BodyChunkConnection(Head, Body, NormalSegmentDist, ConnectionType.PullAndPush, 0.88f, 0.5f);
            connBodyHips = new BodyChunkConnection(Body, Hips, NormalSegmentDist, ConnectionType.PullAndPush, 0.88f, 0.5f);
            connHeadHips = new BodyChunkConnection(Head, Hips, NormalHeadHipsPush, ConnectionType.Push, 0.52f, 0.5f);
            connections = new[] { connHeadBody, connBodyHips, connHeadHips };

            limbs = new LizardLimb[4];
            limbs[0] = new LizardLimb(0, true, -1f, LimbReach, Body.pos + new Vector2(0, -10));
            limbs[1] = new LizardLimb(1, true, 1f, LimbReach, Body.pos + new Vector2(0, -10));
            limbs[2] = new LizardLimb(2, false, -1f, LimbReach, Hips.pos + new Vector2(0, -10));
            limbs[3] = new LizardLimb(3, false, 1f, LimbReach, Hips.pos + new Vector2(0, -10));

            bfsVisited = new int[room.width, room.height];
            bfsDist = new int[room.width, room.height];
            bfsNext = new Vector2Int[room.width, room.height];
            bfsQueue = new Vector2Int[room.width * room.height];

            GenerateLocalPatrolPoints(spawnPos);
            patrolIndex = patrolOffset % patrolPoints.Length;
            targetGoal = patrolPoints[patrolIndex];
            nextWaypoint = targetGoal;
            smoothWaypoint = targetGoal;
            lookTarget = Head.pos + Vector2.left * 40f;
            lastStuckCheckPos = Body.pos;
            pathRecalcTimer = patrolOffset * 2;
            investigatePos = spawnPos;

            rollAngle = 0f;
            targetRollAngle = 0f;
        }

        public virtual LizardVisualConfig CreateVisualConfig()
        {
            return new LizardVisualConfig();
        }

        public virtual void GetActiveVisualState(Color baseSpeciesColor, out Color activeColor, out float bodyAlpha)
        {
            activeColor = baseSpeciesColor;
            bodyAlpha = 1f;
            if (armorFlashTimer > 0)
                activeColor = Color.Lerp(activeColor, lastHitWasArmor ? Color.white : new Color(1f, 0.35f, 0.30f, 1f), armorFlashTimer / 8f);
        }

        public virtual void Reset(Vector2 spawnPos, LizardSpecies newSpecies, int patrolOffset = 0)
        {
            species = newSpecies;
            maxHealth = MaxHealth;
            ResetBase(spawnPos);
            lizardID = patrolOffset;
            creatureID = patrolOffset;
            personality = LizardPersonality.Generate(patrolOffset);
            consumed = false;
            health = MaxHealth;

            float rScale = BodyRadiusScale;
            float massScale = SpeciesMassScale;

            Head.rad = 8.5f * rScale; Body.rad = 8.8f * rScale; Hips.rad = 8.5f * rScale;
            Head.mass = 0.85f * massScale; Body.mass = 1.0f * massScale; Hips.mass = 0.9f * massScale;

            Head.Reset(spawnPos + new Vector2(-NormalSegmentDist, 0f));
            Body.Reset(spawnPos);
            Hips.Reset(spawnPos + new Vector2(NormalSegmentDist, 0f));
            connHeadBody.distance = NormalSegmentDist;
            connBodyHips.distance = NormalSegmentDist;
            connHeadHips.distance = NormalHeadHipsPush;
            connHeadHips.elasticity = 0.52f;
            maxHealth = MaxHealth;

            for (int i = 0; i < 4; i++)
            {
                limbs[i].reachLength = LimbReach;
                limbs[i].mode = LimbMode.Dangle;
                limbs[i].pos = (limbs[i].isFront ? Body.pos : Hips.pos) + new Vector2(0, -10);
                limbs[i].lastPos = limbs[i].pos;
                limbs[i].gripPos = limbs[i].pos;
                limbs[i].stepStartPos = limbs[i].pos;
                limbs[i].vel = Vector2.zero;
                limbs[i].gripTime = 0;
                limbs[i].outOfReachFrames = 0;
            }

            aiState = LizardAIState.Patrol;
            flipDirection = -1;
            walkCycle = 0f;
            lastFootstepBeat = 0;
            hissCooldown = 0;
            stateTimer = 0;
            stunTimer = 0;
            biteTimer = 0;
            biteCooldown = 0;
            jumpCooldown = 0;
            idleWaitTimer = 0;
            escapeCooldown = 0;
            grabHoldTimer = 0;
            stuckTimer = 0;
            framesInLegalTerrain = 0;
            armorFlashTimer = 0;
            lastHitWasArmor = false;
            dustEventTrigger = false;
            noiseTrigger = false;
            excitement = 0f;
            lastStuckCheckPos = Body.pos;
            jackknifing = false;
            jackknifeTimer = 0;
            rollAngle = 0f;
            targetRollAngle = 0f;
            isClimbingVertPole = false;
            isClimbingWall = false;
            isClimbingCeiling = false;
            ReleaseGrab();

            camoAmount = 0f;
            tongueActive = false;
            tongueLatched = false;
            tongueTimer = 0;
            tongueCooldown = 0;
            whiskerFlashTimer = 0;
            antennaeAlertTimer = 0;
            jetChargeTimer = 0;
            jetLeapTimer = 0;
            jetCooldown = 0;
            poppedBalloonTimer = 0;
            spitCooldown = 0;
            activeSpits.Clear();

            GenerateLocalPatrolPoints(spawnPos);
            patrolIndex = patrolOffset % patrolPoints.Length;
            targetGoal = patrolPoints[patrolIndex];
            nextWaypoint = targetGoal;
            smoothWaypoint = targetGoal;
            pathRecalcTimer = patrolOffset * 2;
            simTickCount = 0;
        }

        public Vector2 GetHeadForward()
        {
            Vector2 neckVec = Head.pos - Body.pos;
            if (neckVec.sqrMagnitude < 0.01f)
                return new Vector2(flipDirection, 0f);
            return neckVec.normalized;
        }

        public Vector2 GetMouthPosition()
        {
            float visHeadLen = LizardGraphics.HeadLength * LizardGraphics.VisualScale;
            float visHeadHeight = LizardGraphics.BaseHeadHeight * LizardGraphics.VisualScale;
            float jawCenterOffset = visHeadHeight * (3f / 5f) * 0.38f;

            Vector2 fwd = GetHeadForward();
            float sign = flipDirection >= 0 ? 1f : -1f;
            Vector2 up = new Vector2(-fwd.y, fwd.x) * sign;

            return Head.pos - up * jawCenterOffset + fwd * (visHeadLen * 0.58f);
        }

        protected bool TryMouthGrab(SlugcatPlayer player, DaddyLongLegs dll)
        {
            Vector2 mouthPos = GetMouthPosition();
            Vector2 headFwd = GetHeadForward();

            // Territorial / rival lizard bite
            if (activeTargetLizard != null && !activeTargetLizard.consumed)
            {
                float d = Vector2.Distance(activeTargetLizard.Body.pos, mouthPos);
                if (d <= activeTargetLizard.Body.rad + 18f)
                {
                    float dmg = Random.value < BiteDamageChance ? BiteDamage * Random.Range(0.8f, 1.2f) : 0.25f;
                    activeTargetLizard.HitByBite(this, headFwd * 6.5f + Vector2.up * 2.5f, 28, dmg);
                    EmitAudio(CreatureAudioType.BiteSnap, mouthPos, 0.8f, 1f, 260f, 0.55f);
                    return true;
                }
            }

            if (escapeCooldown > 0 || player.consumedByHazard || (dll != null && dll.consumedPlayer))
                return false;

            BodyChunk[] pChunks = { player.Head, player.Hips };
            for (int i = 0; i < pChunks.Length; i++)
            {
                BodyChunk c = pChunks[i];
                bool inFrontOfSkull = Vector2.Dot(c.pos - Head.pos, headFwd) > (LizardGraphics.HeadLength * 0.18f);
                if (inFrontOfSkull && Vector2.Distance(c.pos, mouthPos) <= c.rad + 14f)
                {
                    grabbedChunk = c;
                    grabbedChunk.pos = mouthPos;
                    grabbedChunk.lastPos = mouthPos;
                    grabHoldTimer = 0;
                    EmitAudio(CreatureAudioType.BiteHit, mouthPos, 0.65f, 0.95f, 190f, 0.4f);
                    return true;
                }
            }
            return false;
        }

        public virtual void AlertSound(Vector2 soundPos)
        {
            if (consumed || grabbedChunk != null) return;

            if (aiState == LizardAIState.Hunt || aiState == LizardAIState.Stalk ||
                aiState == LizardAIState.BiteWindup || aiState == LizardAIState.Lunge ||
                aiState == LizardAIState.Hiss || aiState == LizardAIState.JetCharge ||
                aiState == LizardAIState.JetLeaping || aiState == LizardAIState.Stunned)
                return;

            if (Vector2.Distance(Head.pos, soundPos) < 680f)
            {
                investigatePos = soundPos;
                investigateTimer = 280;
                idleWaitTimer = 0;
                aiState = LizardAIState.Investigate;
                lookTarget = soundPos;
                pathRecalcTimer = 0;
            }
        }

        public virtual void HitByRock(RWRock rock)
        {
            if (consumed || !alive || rock == null) return;
            float origVx = rock.chunk.vel.x;
            float hitDir = Mathf.Abs(origVx) > 0.1f ? Mathf.Sign(origVx) : Mathf.Sign(Body.pos.x - rock.chunk.pos.x);
            if (hitDir == 0f) hitDir = -flipDirection;

            float hitHeadDist = Vector2.Distance(rock.chunk.pos, Head.pos);
            float hitBodyDist = Vector2.Distance(rock.chunk.pos, Body.pos);

            if (hitHeadDist < hitBodyDist)
            {
                lastHitWasArmor = true;
                armorFlashTimer = 8;
                rock.chunk.vel = new Vector2(-hitDir * Mathf.Max(4.5f, Mathf.Abs(origVx) * 0.42f), 5.2f);
                Head.vel += new Vector2(hitDir * 5.2f, 2.8f);
                stunTimer = Mathf.Max(stunTimer, 22);
                float oldArmorResistance = armorResistance;
                armorResistance = Mathf.Max(armorResistance, 0.75f);
                TakeDamage(new CreatureDamageInfo { damage = 0.12f, stunTicks = 22, impulse = new Vector2(hitDir * 5.2f, 2.8f), hitPos = Head.pos, isBlunt = true });
                armorResistance = oldArmorResistance;
            }
            else
            {
                lastHitWasArmor = false;
                armorFlashTimer = 5;
                rock.chunk.vel = new Vector2(-hitDir * Mathf.Max(3.0f, Mathf.Abs(origVx) * 0.25f), 2.8f);
                Body.vel += new Vector2(hitDir * 4.8f, 2.5f);
                stunTimer = Mathf.Max(stunTimer, 46);
                TakeDamage(new CreatureDamageInfo { damage = 0.35f, stunTicks = 46, impulse = new Vector2(hitDir * 4.8f, 2.5f), hitPos = Body.pos, isBlunt = true });
            }

            connHeadHips.elasticity = 0.02f;
            ReleaseGrab();
            escapeCooldown = Mathf.Max(escapeCooldown, 24);
            aiState = LizardAIState.Stunned;
            framesInLegalTerrain = 0;
            for (int i = 0; i < 4; i++) limbs[i].mode = LimbMode.Dangle;
        }

        public virtual void HitByBite(RWCreature attacker, Vector2 impulse, int stunTicks, float damage = 1.0f)
        {
            if (consumed || !alive) return;
            Lizard attackerLizard = attacker as Lizard;
            if (ImmuneToSmallBites && attackerLizard != null && attackerLizard.Body.mass < Body.mass * 0.70f)
            {
                TakeDamage(new CreatureDamageInfo
                {
                    damage = 0f,
                    stunTicks = 0,
                    impulse = impulse * Body.mass * 0.25f,
                    hitPos = Body.pos,
                    isBite = true,
                    bypassArmor = true,
                    attacker = attacker
                });
                Head.vel += impulse * 0.2f;
                armorFlashTimer = 4;
                lastHitWasArmor = true;
                return;
            }

            TakeDamage(new CreatureDamageInfo
            {
                damage = damage,
                stunTicks = stunTicks,
                impulse = impulse * Body.mass,
                hitPos = Head.pos,
                isBite = true,
                attacker = attacker
            });
            Head.vel += impulse * 0.8f;
            ReleaseGrab();
            aiState = LizardAIState.Stunned;
            framesInLegalTerrain = 0;
            connHeadHips.elasticity = 0.02f;
            armorFlashTimer = 5;
            lastHitWasArmor = false;
            for (int i = 0; i < 4; i++) limbs[i].mode = LimbMode.Dangle;
        }

        // ==================== MAIN SIMULATION TICK (40 Hz) ====================

        public void UpdateTick(SlugcatPlayer player, List<Lizard> allLizards = null, DaddyLongLegs dll = null, Vulture vulture = null)
        {
            cachedPlayer = player;
            TickBaseTimers();
            simTickCount++;

            if (consumed) return;

            if (!alive)
            {
                SetCorpseLimps(true);
                IntegrateBodyChunks(room.gravity);
                SolveBodyTerrainAndConnections(ignorePlatforms: false);
                return;
            }

            if (biteCooldown > 0) biteCooldown--;
            if (jumpCooldown > 0) jumpCooldown--;
            if (escapeCooldown > 0) escapeCooldown--;
            if (investigateTimer > 0) investigateTimer--;
            if (hissCooldown > 0) hissCooldown--;
            if (stateTimer > 0) stateTimer--;
            if (whiskerFlashTimer > 0) whiskerFlashTimer--;
            if (antennaeAlertTimer > 0) antennaeAlertTimer--;
            if (spitCooldown > 0) spitCooldown--;
            if (tongueCooldown > 0) tongueCooldown--;
            if (jetCooldown > 0) jetCooldown--;

            OnUpdateSpecies(player, allLizards, dll);
            UpdateTonguePhysics(player, dll);

            bool onPole = IsOnClimbablePole(out bool onVertPole, out bool onHorizPole, out Vector2 poleAnchor);
            bool onWall = IsOnClimbableWall(out Vector2 wallNormal);
            bool onCeiling = IsOnClimbableCeiling();
            bool inTunnel = IsInTightCorridor();

            bool chargingOrLeaping = aiState == LizardAIState.JetCharge || aiState == LizardAIState.JetLeaping;
            isClimbingVertPole = onVertPole && framesInLegalTerrain > 0 && aiState != LizardAIState.Stunned && !chargingOrLeaping;
            isClimbingWall = onWall && framesInLegalTerrain > 0 && aiState != LizardAIState.Stunned && !chargingOrLeaping;
            isClimbingCeiling = onCeiling && framesInLegalTerrain > 0 && aiState != LizardAIState.Stunned && !chargingOrLeaping;

            bool anyGrounded = Body.contactPoint.y == -1 || Hips.contactPoint.y == -1 || Head.contactPoint.y == -1;
            bool inLegal = anyGrounded || onPole || onWall || onCeiling || inTunnel;

            if (inLegal && aiState != LizardAIState.Stunned && aiState != LizardAIState.Lunge && aiState != LizardAIState.JetLeaping)
                framesInLegalTerrain++;
            else
                framesInLegalTerrain = 0;

            bool climbingControl = (onPole || onWall || onCeiling || inTunnel) && framesInLegalTerrain > 0 && aiState != LizardAIState.Stunned && !chargingOrLeaping;
            float grav = (climbingControl || aiState == LizardAIState.JetCharge) ? 0f : room.gravity;
            float drag = (climbingControl || aiState == LizardAIState.JetCharge) ? 0.80f : (aiState == LizardAIState.JetLeaping ? 0.995f : 0.99f);

            Head.terrainFriction = 0.82f;
            Body.terrainFriction = 0.88f;
            Hips.terrainFriction = 0.95f;

            IntegrateBodyChunks(grav, drag);

            if (climbingControl && (onWall || onCeiling) && !onPole)
            {
                Vector2 pull = onCeiling ? Vector2.up * 0.35f : -wallNormal * 0.35f;
                Head.vel += pull;
                Body.vel += pull;
                Hips.vel += pull;
            }

            UpdateAI(player, allLizards, dll, vulture);

            smoothWaypoint = Vector2.Lerp(smoothWaypoint, nextWaypoint, 0.25f);

            int gripCount = UpdateAutonomousLimbs(onPole, onVertPole, onHorizPole, poleAnchor, onWall, wallNormal, onCeiling);

            if (aiState != LizardAIState.Stunned && aiState != LizardAIState.PoppedBalloon)
                ApplyChunkLocomotion(gripCount, climbingControl, onPole);

            ApplySpineConstraints(climbingControl);
            UpdateAxialRoll(onVertPole, onWall, wallNormal, onCeiling);

            if (Body.vel.magnitude > 0.35f && !chargingOrLeaping)
                walkCycle += Body.vel.magnitude * 0.28f;

            int footstepBeat = Mathf.FloorToInt(walkCycle / Mathf.PI);
            if (footstepBeat > lastFootstepBeat && Body.vel.magnitude > 0.6f)
            {
                lastFootstepBeat = footstepBeat;
                EmitAudio(CreatureAudioType.Footstep, Hips.pos, 0.35f, 1f, 110f, 0.16f);
            }

            float targetExcite = (aiState == LizardAIState.Hunt || aiState == LizardAIState.BiteWindup || aiState == LizardAIState.Lunge ||
                                  aiState == LizardAIState.Hiss || aiState == LizardAIState.JetCharge || aiState == LizardAIState.JetLeaping)
                ? 1f : (aiState == LizardAIState.Investigate ? 0.55f : 0.12f);
            excitement = Mathf.Lerp(excitement, targetExcite, 0.10f);

            if (grabbedChunk != null)
            {
                grabHoldTimer++;
                Vector2 mouthPos = GetMouthPosition();
                Vector2 headFwd = GetHeadForward();

                grabbedChunk.pos = mouthPos;
                grabbedChunk.lastPos = mouthPos;
                grabbedChunk.vel = Head.vel;

                if (holdingPlayer)
                {
                    BodyChunk otherChunk = (grabbedChunk == player.Head) ? player.Hips : player.Head;
                    Vector2 dangleTarget = mouthPos + headFwd * 10f - Vector2.up * 5f;
                    otherChunk.vel += (dangleTarget - otherChunk.pos) * 0.25f;

                    if (player.wantToJump > 0) grabHoldTimer += 10;
                    int escapeCap = species == LizardSpecies.Red ? 140 : 65;
                    if (grabHoldTimer >= escapeCap || stunTimer > 0)
                    {
                        ReleaseGrab();
                        escapeCooldown = 40;
                        player.Head.vel = new Vector2(flipDirection * 4.5f, 6.8f);
                        player.Hips.vel = new Vector2(flipDirection * 4.5f, 6.2f);
                    }
                }
            }
        }

        protected virtual void OnUpdateSpecies(SlugcatPlayer player, List<Lizard> allLizards, DaddyLongLegs dll) { }

        protected virtual bool TrySpeciesAttack(SlugcatPlayer player, Vector2 targetWorldPos, float distToTarget)
        {
            float tRange = TongueRange;
            if (tRange > 0f && !tongueActive && tongueCooldown == 0 && distToTarget > 48f && distToTarget < tRange &&
                biteCooldown == 0 && aiState == LizardAIState.Hunt)
            {
                tongueActive = true;
                EmitAudio(CreatureAudioType.TongueFire, GetMouthPosition(), 0.75f, 1f, 180f, 0.35f);
                tongueLatched = false;
                tongueTargetChunk = activeTargetChunk;
                tonguePos = GetMouthPosition();
                Vector2 aim = targetWorldPos + activeTargetChunk.vel * 2.0f;
                tongueVel = (aim - tonguePos).normalized * 20f;
                tongueTimer = 34;
                tongueCooldown = 48;
            }
            return false;
        }

        // ==================== LOCOMOTION & JACKKNIFE TURNING ====================

        private void ApplyChunkLocomotion(int gripCount, bool climbingControl, bool onPole)
        {
            if (aiState == LizardAIState.BiteWindup || aiState == LizardAIState.Lunge ||
                aiState == LizardAIState.Hiss || aiState == LizardAIState.JetCharge ||
                aiState == LizardAIState.JetLeaping || aiState == LizardAIState.Lurk)
                return;

            Vector2 toTarget = smoothWaypoint - Body.pos;
            float dist = toTarget.magnitude;
            if (dist < 4f) return;

            Vector2 dir = toTarget / dist;

            if (Mathf.Abs(toTarget.x) > 16f && grabbedChunk == null)
            {
                int desiredFlip = toTarget.x > 0f ? 1 : -1;
                if (desiredFlip != flipDirection && !jackknifing)
                {
                    jackknifing = true;
                    jackknifeTimer = species == LizardSpecies.Green ? 22 : 18;
                    Vector2Int headAbove = room.WorldToTile(Head.pos + Vector2.up * 20f);
                    jackknifeDirY = room.IsSolidLike(headAbove.x, headAbove.y) ? -1f : 1f;
                }
            }

            if (jackknifing)
            {
                jackknifeTimer--;
                int desiredFlip = toTarget.x > 0f ? 1 : -1;
                Vector2 curlDir = new Vector2(desiredFlip * 1.2f, jackknifeDirY * 0.8f).normalized;
                Head.vel += curlDir * (species == LizardSpecies.Green ? 2.2f : 2.8f);

                if ((Head.pos.x - Body.pos.x) * desiredFlip > 4f || jackknifeTimer <= 0)
                {
                    jackknifing = false;
                    flipDirection = desiredFlip;
                }
                return;
            }

            float gripFactor = Mathf.Clamp01(gripCount / 4f + (climbingControl ? 0.35f : 0.22f));
            float climbMult = onPole ? PoleClimbFactor : 1.0f;
            float speed = (aiState == LizardAIState.Hunt ? HuntSpeed : PatrolSpeed) * gripFactor * climbMult;

            Head.vel = Vector2.Lerp(Head.vel, dir * speed * 1.08f, 0.20f);
            Body.vel = Vector2.Lerp(Body.vel, dir * speed, 0.16f);

            bool needLedgeHop = smoothWaypoint.y > Body.pos.y + 18f;
            if (needLedgeHop && jumpCooldown == 0 && (Body.contactPoint.y == -1 || climbingControl))
            {
                jumpCooldown = 22;
                Head.vel.y = Mathf.Max(Head.vel.y, 5.8f);
                Body.vel.y = Mathf.Max(Body.vel.y, 4.5f);
            }
        }

        private void ApplySpineConstraints(bool climbingControl)
        {
            if (aiState == LizardAIState.JetCharge)
            {
                connHeadBody.distance = 22.0f;
                connBodyHips.distance = 22.0f;
                connHeadHips.distance = 44.0f;
                connHeadHips.elasticity = 0.92f;

                Vector2 headAim = Body.pos + jetDir * 22.0f;
                Vector2 hipsAim = Body.pos - jetDir * 22.0f;
                Head.vel += (headAim - Head.pos) * 0.45f;
                Hips.vel += (hipsAim - Hips.pos) * 0.45f;
            }
            else if (aiState == LizardAIState.JetLeaping)
            {
                connHeadBody.distance = 22.0f;
                connBodyHips.distance = 22.0f;
                connHeadHips.distance = 44.0f;
                connHeadHips.elasticity = 0.85f;
            }
            else if (aiState == LizardAIState.BiteWindup || aiState == LizardAIState.Hiss)
            {
                connHeadBody.distance = 11.5f;
                connBodyHips.distance = 14.5f;
                connHeadHips.distance = 18.5f;
                connHeadHips.elasticity = 0.75f;
            }
            else if (aiState == LizardAIState.Lunge)
            {
                connHeadBody.distance = 23.0f;
                connBodyHips.distance = 21.0f;
                connHeadHips.distance = 42.0f;
                connHeadHips.elasticity = 0.65f;
            }
            else if (jackknifing)
            {
                connHeadBody.distance = NormalSegmentDist;
                connBodyHips.distance = NormalSegmentDist;
                connHeadHips.distance = 16.0f;
                connHeadHips.elasticity = 0.30f;
            }
            else if (stunTimer > 0)
            {
                connHeadBody.distance = NormalSegmentDist;
                connBodyHips.distance = NormalSegmentDist;
                connHeadHips.distance = NormalHeadHipsPush;
                connHeadHips.elasticity = 0.02f;
            }
            else
            {
                connHeadBody.distance = NormalSegmentDist;
                connBodyHips.distance = NormalSegmentDist;
                connHeadHips.distance = NormalHeadHipsPush;
                connHeadHips.elasticity = 0.52f;
            }

            bool dropThrough = smoothWaypoint.y < Body.pos.y - 12f && grabbedChunk == null && !climbingControl;
            SolveBodyTerrainAndConnections(ignorePlatforms: dropThrough);
        }

        private void UpdateAxialRoll(bool onVertPole, bool onWall, Vector2 wallNormal, bool onCeiling)
        {
            if (onVertPole || onWall)
                targetRollAngle = Mathf.PI * 0.5f;
            else if (onCeiling)
                targetRollAngle = flipDirection >= 0 ? Mathf.PI : 0f;
            else if (jackknifing)
                targetRollAngle = (jackknifeDirY > 0 ? 1f : -1f) * Mathf.PI * 0.5f;
            else
                targetRollAngle = flipDirection >= 0 ? 0f : Mathf.PI;

            rollAngle = Mathf.LerpAngle(rollAngle * Mathf.Rad2Deg, targetRollAngle * Mathf.Rad2Deg, 0.16f) * Mathf.Deg2Rad;
        }

        // ==================== AUTONOMOUS LIMBS ====================

        private int UpdateAutonomousLimbs(bool onPole, bool onVertPole, bool onHorizPole, Vector2 poleAnchor, bool onWall, Vector2 wallNormal, bool onCeiling)
        {
            int gripCount = 0;
            bool grounded = Body.contactPoint.y == -1 || Hips.contactPoint.y == -1;
            bool airborne = (!grounded && !onPole && !onWall && !onCeiling) || aiState == LizardAIState.JetLeaping;
            bool stunned = aiState == LizardAIState.Stunned || aiState == LizardAIState.PoppedBalloon;

            float bodySpeed = Body.vel.magnitude;
            float moveX = Mathf.Abs(Body.vel.x) > 0.25f ? Mathf.Sign(Body.vel.x) : flipDirection;
            float moveY = Mathf.Abs(Body.vel.y) > 0.25f ? Mathf.Sign(Body.vel.y) : 1f;
            bool moving = bodySpeed > 0.28f && aiState != LizardAIState.JetCharge && aiState != LizardAIState.Lurk;

            bool allGripping = true;
            int maxGripTime = -1;
            for (int k = 0; k < 4; k++)
            {
                if (limbs[k].mode != LimbMode.Grip) { allGripping = false; break; }
                if (limbs[k].gripTime > maxGripTime) maxGripTime = limbs[k].gripTime;
            }

            float speedT = Mathf.InverseLerp(0.3f, 6.5f, bodySpeed);
            float reachAheadFar = Mathf.Lerp(8.5f, 19.8f, speedT);
            float reachAheadNear = Mathf.Lerp(4.0f, 10.0f, speedT);
            float limbStepSpeed = Mathf.Max(3.2f, bodySpeed * 1.55f);
            bool isGreen = species == LizardSpecies.Green;

            for (int i = 0; i < 4; i++)
            {
                LizardLimb limb = limbs[i];
                limb.lastPos = limb.pos;
                BodyChunk anchor = limb.isFront ? Body : Hips;
                Vector2 root = anchor.pos;

                if (stunned || airborne)
                {
                    limb.mode = LimbMode.Dangle;
                    limb.gripTime = 0;
                    limb.vel.y -= room.gravity * 0.60f;
                    limb.vel *= 0.86f;
                    Vector2 restOff = aiState == LizardAIState.JetLeaping
                        ? (-jetDir * 12f + new Vector2(0f, limb.sideBias * 4f))
                        : new Vector2(-moveX * 3f + limb.sideBias * 4f, -14f);
                    limb.vel += ((root + restOff) - limb.pos) * 0.16f;
                    limb.pos += limb.vel;

                    Vector2 d = limb.pos - root;
                    if (d.magnitude > limb.reachLength)
                        limb.pos = root + d.normalized * limb.reachLength;
                    continue;
                }

                int partnerIdx = i ^ 1;
                bool partnerGripping = limbs[partnerIdx].mode == LimbMode.Grip;

                if (limb.mode == LimbMode.Grip)
                {
                    limb.pos = limb.gripPos;
                    limb.vel = Vector2.zero;
                    limb.gripTime++;
                    gripCount++;

                    float dist = Vector2.Distance(root, limb.gripPos);
                    float passedBehind = onVertPole
                        ? (root.y - limb.gripPos.y) * moveY
                        : (root.x - limb.gripPos.x) * moveX;

                    float trailDist = isGreen ? limb.reachLength * 0.94f : limb.reachLength * 0.86f;
                    float trailAxis = isGreen ? 8.5f : 6.5f;

                    bool trailing = dist > trailDist || (moving && passedBehind > trailAxis);
                    bool longestGripper = allGripping && moving && limb.gripTime == maxGripTime && limb.gripTime >= (isGreen ? 9 : 4);
                    bool emergencyStretch = dist > limb.reachLength * 1.12f;

                    if (emergencyStretch || (moving && ((trailing && (partnerGripping || isGreen)) || longestGripper)))
                    {
                        limb.mode = LimbMode.CatchingUp;
                        limb.gripTime = 0;
                        limb.outOfReachFrames = 0;
                    }
                    else if (!moving && dist > limb.reachLength * 0.88f && partnerGripping)
                    {
                        limb.mode = LimbMode.CatchingUp;
                        limb.gripTime = 0;
                        limb.outOfReachFrames = 0;
                    }
                }
                else if (limb.mode == LimbMode.CatchingUp)
                {
                    Vector2 catchTarget = onVertPole
                        ? (root + new Vector2(limb.sideBias * 6.0f, moveY * 4.0f))
                        : onCeiling
                            ? (root + new Vector2(moveX * 3.0f + limb.sideBias * 1.5f, 7.0f))
                            : (root + new Vector2(moveX * 3.0f + limb.sideBias * 1.5f, -7.5f));

                    limb.pos = Vector2.MoveTowards(limb.pos, catchTarget, limbStepSpeed);
                    if (!onVertPole && !onWall && !onCeiling)
                        limb.pos.y = Mathf.Min(limb.pos.y, root.y - 3.5f);

                    bool aheadOfAnchor = onVertPole
                        ? (limb.pos.y - root.y) * moveY >= 0.5f
                        : (limb.pos.x - root.x) * moveX >= 0.5f;

                    if (aheadOfAnchor || Vector2.Distance(limb.pos, catchTarget) <= 2.4f)
                    {
                        float lead = moving ? reachAheadFar : (flipDirection * (limb.isFront ? 4.5f : -4.5f));
                        limb.gripPos = FindFootHold(root, lead, limb.sideBias, onPole, onVertPole, poleAnchor, onWall, wallNormal, onCeiling, strictlyInReach: false, limb.reachLength);
                        limb.mode = LimbMode.Reaching;
                        limb.outOfReachFrames = 0;
                    }
                }
                else if (limb.mode == LimbMode.Reaching)
                {
                    if (Vector2.Distance(limb.gripPos, root) > limb.reachLength)
                    {
                        limb.outOfReachFrames++;
                        if (limb.outOfReachFrames >= 15)
                        {
                            float lead = moving ? reachAheadNear : (flipDirection * (limb.isFront ? 3.0f : -3.0f));
                            limb.gripPos = FindFootHold(root, lead, limb.sideBias, onPole, onVertPole, poleAnchor, onWall, wallNormal, onCeiling, strictlyInReach: true, limb.reachLength);
                            limb.outOfReachFrames = 0;
                        }
                    }
                    else
                    {
                        limb.outOfReachFrames = 0;
                    }

                    limb.pos = Vector2.MoveTowards(limb.pos, limb.gripPos, limbStepSpeed * 1.15f);

                    if (!onVertPole && !onWall && !onCeiling)
                        limb.pos.y = Mathf.Min(limb.pos.y, root.y - 3.0f);

                    if (Vector2.Distance(limb.pos, limb.gripPos) <= limbStepSpeed * 1.25f)
                    {
                        limb.pos = limb.gripPos;
                        limb.mode = LimbMode.Grip;
                        limb.gripTime = 0;
                        gripCount++;
                    }
                }
                else
                {
                    float lead = flipDirection * (limb.isFront ? 5.0f : -5.0f) + ((i == 0 || i == 3) ? 3.0f : -3.0f);
                    Vector2 target = FindFootHold(root, lead, limb.sideBias, onPole, onVertPole, poleAnchor, onWall, wallNormal, onCeiling, strictlyInReach: true, limb.reachLength);
                    limb.pos = target;
                    limb.gripPos = target;
                    limb.mode = LimbMode.Grip;
                    limb.gripTime = (i == 0 || i == 3) ? 2 : 0;
                    gripCount++;
                }
            }

            return gripCount;
        }

        private Vector2 FindFootHold(Vector2 root, float strideLead, float sideBias, bool onPole, bool onVertPole, Vector2 poleAnchor, bool onWall, Vector2 wallNormal, bool onCeiling, bool strictlyInReach, float maxReach)
        {
            Vector2 candidate;
            if (onPole)
            {
                if (onVertPole)
                {
                    float dirY = Mathf.Abs(Body.vel.y) > 0.1f ? Mathf.Sign(Body.vel.y) : 1f;
                    candidate = new Vector2(poleAnchor.x + sideBias * 4.5f, root.y + dirY * Mathf.Clamp(Mathf.Abs(strideLead), 6f, 16f));
                }
                else
                {
                    candidate = new Vector2(root.x + strideLead, poleAnchor.y - 2.0f);
                }
            }
            else if (onCeiling)
            {
                float probeX = root.x + strideLead + sideBias * 2.0f;
                Vector2Int rt = room.WorldToTile(root);
                candidate = new Vector2(probeX, (rt.y + 1) * RWRoom.TileSize - 0.5f);
            }
            else if (onWall)
            {
                float dirY = Mathf.Abs(Body.vel.y) > 0.1f ? Mathf.Sign(Body.vel.y) : 1f;
                candidate = root + new Vector2(-wallNormal.x * 10f, dirY * Mathf.Abs(strideLead) + sideBias * 2f);
            }
            else
            {
                float probeX = root.x + strideLead + sideBias * 2.0f;
                Vector2Int rt = room.WorldToTile(root);
                int tx = room.WorldToTile(new Vector2(probeX, root.y)).x;

                if (TryFindSurfaceY(tx, rt.y, out float surfY))
                    candidate = new Vector2(probeX, surfY);
                else if (TryFindSurfaceY(rt.x, rt.y, out surfY))
                    candidate = new Vector2(root.x + sideBias * 2.0f, surfY);
                else
                    candidate = root + new Vector2(strideLead * 0.5f, -14.0f);
            }

            if (strictlyInReach)
            {
                Vector2 diff = candidate - root;
                if (diff.magnitude > maxReach * 0.90f)
                    candidate = root + diff.normalized * (maxReach * 0.90f);
            }
            return candidate;
        }

        private bool TryFindSurfaceY(int tx, int startTy, out float surfaceY)
        {
            for (int ty = startTy; ty >= startTy - 2; ty--)
            {
                if (!room.InBounds(tx, ty)) continue;
                bool walkableSurface = room.IsSolidLike(tx, ty) || room.GetTile(tx, ty).type == TileType.Platform;
                if (walkableSurface && !room.IsSolidLike(tx, ty + 1))
                {
                    surfaceY = (ty + 1) * RWRoom.TileSize + 0.5f;
                    return true;
                }
            }
            surfaceY = 0f;
            return false;
        }

        // ==================== AI BEHAVIOR LOGIC ====================

        protected virtual void UpdateAI(SlugcatPlayer player, List<Lizard> allLizards, DaddyLongLegs dll, Vulture vulture)
        {
            if (stunTimer > 0)
            {
                aiState = LizardAIState.Stunned;
                jawOpen = Mathf.Lerp(jawOpen, 0.25f, 0.2f);
                aggressionFlare = Mathf.Lerp(aggressionFlare, 0f, 0.2f);
                if (stunTimer == 0) aiState = LizardAIState.Patrol;
                return;
            }

            if (aiState == LizardAIState.PoppedBalloon) return;

            if (grabbedChunk != null)
            {
                aiState = LizardAIState.Patrol;
                jawOpen = Mathf.Lerp(jawOpen, 0.36f, 0.35f);
                aggressionFlare = Mathf.Lerp(aggressionFlare, 0.35f, 0.1f);
                targetGoal = denPos;
                lookTarget = Head.pos + new Vector2(flipDirection * 40f, 0f);
                pathRecalcTimer--;
                if (pathRecalcTimer <= 0)
                {
                    pathRecalcTimer = 5;
                    nextWaypoint = ComputeNextWaypoint(Body.pos, targetGoal, out pathFound);
                }
                return;
            }

            bool seesTarget = SelectBestVisibleTarget(player, allLizards, dll, vulture,
                out activeTargetChunk, out activeTargetLizard, out activeTargetVulture, out activeTargetDLL);

            Vector2 targetWorldPos = activeTargetChunk != null ? activeTargetChunk.pos : targetGoal;
            float distToTarget = seesTarget ? Vector2.Distance(GetMouthPosition(), targetWorldPos) : float.MaxValue;

            if (seesTarget)
            {
                investigatePos = targetWorldPos;
                investigateTimer = 360;
                lookTarget = targetWorldPos;
                targetGoal = targetWorldPos;

                if (TrySpeciesAttack(player, targetWorldPos, distToTarget))
                    return;

                if (aiState != LizardAIState.BiteWindup && aiState != LizardAIState.Lunge && aiState != LizardAIState.Hiss &&
                    aiState != LizardAIState.JetCharge && aiState != LizardAIState.JetLeaping && aiState != LizardAIState.SpitWindup)
                {
                    aiState = LizardAIState.Hunt;
                    float triggerRadius = Mathf.Min(AttemptBiteRadius, 85f);
                    if (distToTarget < triggerRadius && biteCooldown == 0)
                        StartBiteWindup();
                }
            }
            else
            {
                jawOpen = Mathf.Lerp(jawOpen, 0f, 0.18f);
                aggressionFlare = Mathf.Lerp(aggressionFlare, 0f, 0.1f);
                UpdateIdleBehavior();
            }

            if (UpdateSpecialAttackStates(player, dll, seesTarget, targetWorldPos))
                return;

            pathRecalcTimer--;
            if (pathRecalcTimer <= 0)
            {
                pathRecalcTimer = 5;
                nextWaypoint = ComputeNextWaypoint(Body.pos, targetGoal, out pathFound);
            }
        }

        protected virtual void StartBiteWindup()
        {
            aiState = LizardAIState.BiteWindup;
            biteTimer = Mathf.Max(2, BiteDelayTicks / 3);
            EmitAudio(CreatureAudioType.BiteWindup, Head.pos, 0.55f, 1f, 220f, 0.35f);
        }

        protected virtual void UpdateIdleBehavior()
        {
            if (aiState == LizardAIState.Investigate && investigateTimer <= 0)
                aiState = LizardAIState.Patrol;
            if (aiState == LizardAIState.Patrol && Vector2.Distance(Body.pos, targetGoal) < 28f && patrolPoints.Length > 1)
            {
                patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
                targetGoal = patrolPoints[patrolIndex];
            }
            lookTarget = smoothWaypoint;
        }

        protected virtual bool UpdateSpecialAttackStates(SlugcatPlayer player, DaddyLongLegs dll, bool seesTarget, Vector2 targetWorldPos)
        {
            if (aiState == LizardAIState.Hiss)
            {
                jawOpen = Mathf.Lerp(jawOpen, 0.95f, 0.35f);
                aggressionFlare = 1f;
                Vector2 dir = (targetWorldPos - Head.pos).normalized;
                Head.vel = Vector2.Lerp(Head.vel, -dir * 1.4f, 0.30f);
                if (stateTimer <= 0)
                {
                    aiState = LizardAIState.Lunge;
                    biteTimer = 12;
                    float chargePow = 15.0f;
                    Head.vel = dir * chargePow + Vector2.up * 1.2f;
                    Body.vel = dir * (chargePow * 0.85f) + Vector2.up * 0.8f;
                }
                return true;
            }

            if (aiState == LizardAIState.BiteWindup)
            {
                jawOpen = Mathf.Lerp(jawOpen, 1.15f, 0.65f);
                aggressionFlare = 1f;
                biteTimer--;
                Vector2 aimPos = activeTargetChunk != null ? (targetWorldPos + activeTargetChunk.vel * 2.0f) : targetWorldPos;
                Vector2 dir = (aimPos - Head.pos).normalized;
                Head.vel = Vector2.Lerp(Head.vel, -dir * 2.2f, 0.40f);

                if (biteTimer <= 0)
                {
                    aiState = LizardAIState.Lunge;
                    biteTimer = 9;
                    float lungePow = species == LizardSpecies.Red ? 16.5f : 13.5f;
                    Head.vel = dir * lungePow + Vector2.up * 1.6f;
                    Body.vel = dir * (lungePow * 0.70f) + Vector2.up * 1.0f;
                }
                return true;
            }

            if (aiState == LizardAIState.Lunge)
            {
                biteTimer--;
                jawOpen = Mathf.Lerp(jawOpen, 0.05f, 0.5f);
                if (TryMouthGrab(player, dll))
                {
                    biteCooldown = BiteDelayTicks;
                    aiState = LizardAIState.Patrol;
                    return true;
                }
                if (biteTimer <= 0)
                {
                    biteCooldown = Mathf.Max(4, BiteDelayTicks / 2);
                    aiState = seesTarget ? LizardAIState.Hunt : LizardAIState.Investigate;
                }
                return true;
            }

            return false;
        }

        private void UpdateTonguePhysics(SlugcatPlayer player, DaddyLongLegs dll)
        {
            if (!tongueActive) return;

            tongueTimer--;
            Vector2 mouth = GetMouthPosition();
            float maxLen = Mathf.Max(140f, TongueRange * 1.25f);

            if (stunTimer > 0 || grabbedChunk != null || tongueTargetChunk == null)
            {
                tongueLatched = false;
                tongueTimer = Mathf.Min(tongueTimer, 6);
            }

            if (!tongueLatched)
            {
                if (tongueTimer > 18 && tongueTargetChunk != null)
                {
                    tonguePos += tongueVel;
                    if (Vector2.Distance(tonguePos, tongueTargetChunk.pos) <= tongueTargetChunk.rad + 14f)
                    {
                        tongueLatched = true;
                        EmitAudio(CreatureAudioType.TongueLatch, tonguePos, 0.65f, 1f, 160f, 0.30f);
                        tonguePos = tongueTargetChunk.pos;
                        tongueTimer = 24;
                    }
                    else if (Vector2.Distance(mouth, tonguePos) > maxLen)
                    {
                        tongueTimer = 8;
                    }
                }
                else
                {
                    tonguePos = Vector2.Lerp(tonguePos, mouth, 0.45f);
                    if (tongueTimer <= 0 || Vector2.Distance(tonguePos, mouth) < 8f)
                    {
                        tongueActive = false;
                        tongueTargetChunk = null;
                    }
                }
            }
            else
            {
                tonguePos = tongueTargetChunk.pos;
                Vector2 line = mouth - tongueTargetChunk.pos;
                float dist = line.magnitude;

                if (dist > 0.01f)
                {
                    Vector2 pullDir = line / dist;
                    float reelStrength = Mathf.Clamp(dist * 0.08f, 1.4f, 4.8f);
                    tongueTargetChunk.vel += pullDir * reelStrength;
                    Head.vel -= pullDir * (reelStrength * 0.35f);
                    jawOpen = Mathf.Lerp(jawOpen, 0.85f, 0.4f);
                }

                if (dist < 26f && TryMouthGrab(player, dll))
                {
                    tongueActive = false;
                    tongueLatched = false;
                    tongueTargetChunk = null;
                    return;
                }

                if (tongueTimer <= 0 || dist > maxLen * 1.35f)
                {
                    tongueLatched = false;
                    tongueTimer = 6;
                }
            }
        }

        protected virtual bool SelectBestVisibleTarget(SlugcatPlayer player, List<Lizard> allLizards, DaddyLongLegs dll, Vulture vulture,
            out BodyChunk bestChunk, out Lizard bestLiz, out Vulture bestVult, out DaddyLongLegs bestDLL)
        {
            bestChunk = null; bestLiz = null; bestVult = null; bestDLL = null;
            float bestScore = -1f;
            Vector2 faceDir = GetHeadForward();

            if (escapeCooldown == 0 && CanAttackTarget(player) && !player.consumedByHazard && (dll == null || !dll.consumedPlayer))
            {
                Vector2 toP = player.Head.pos - Head.pos;
                float dist = toP.magnitude;
                float baseVis = VisualRadius;
                float range = player.standing ? baseVis * 0.72f : baseVis * 0.44f;
                bool inFront = Vector2.Dot(faceDir, toP.normalized) > -0.45f || dist < 170f;
                if (dist < range && inFront && room.HasLineOfSight(Head.pos, player.Head.pos))
                {
                    float score = ScoreTarget(player, dist);
                    if (score > bestScore) { bestScore = score; bestChunk = player.Head; }
                }
            }

            // Territorial lizards attack rival lizards inside their territory
            if (IsTerritorial && allLizards != null)
            {
                for (int i = 0; i < allLizards.Count; i++)
                {
                    Lizard other = allLizards[i];
                    if (other == null || other == this || other.consumed || !CanAttackTarget(other)) continue;
                    if (other.species == species && personality.dominance < 0.65f) continue;

                    Vector2 toO = other.Body.pos - Head.pos;
                    float dist = toO.magnitude;
                    if (dist < 340f && room.HasLineOfSight(Head.pos, other.Body.pos))
                    {
                        float score = ScoreTarget(other, dist);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestChunk = other.Body;
                            bestLiz = other;
                        }
                    }
                }
            }

            return bestChunk != null;
        }

        private bool IsOnClimbablePole(out bool onVert, out bool onHoriz, out Vector2 poleAnchor)
        {
            onVert = false; onHoriz = false; poleAnchor = Body.pos;
            if (!CanClimbPoles || jumpCooldown > 8) return false;

            Vector2Int tc = room.WorldToTile(Body.pos);
            Tile tile = room.GetTile(tc.x, tc.y);
            if (tile.verticalPole || tile.horizontalPole)
            {
                onVert = tile.verticalPole; onHoriz = tile.horizontalPole;
                poleAnchor = room.TileToWorldCenter(tc.x, tc.y);
                return true;
            }
            return false;
        }

        private bool IsOnClimbableWall(out Vector2 wallNormal)
        {
            wallNormal = Vector2.zero;
            if (!CanClimbWalls) return false;
            if (Body.contactPoint.x != 0)
            {
                wallNormal = new Vector2(-Body.contactPoint.x, 0f);
                return true;
            }
            return false;
        }

        private bool IsOnClimbableCeiling() => CanClimbCeilings && Body.contactPoint.y == 1;

        private bool IsInTightCorridor()
        {
            Vector2Int bt = room.WorldToTile(Body.pos);
            return room.IsSolidLike(bt.x, bt.y + 1) && room.IsSolidLike(bt.x, bt.y - 1);
        }

        protected bool IsWalkableTile(int x, int y)
        {
            if (!room.InBounds(x, y) || room.IsSolidLike(x, y)) return false;
            Tile t = room.GetTile(x, y);
            if (CanClimbPoles && (t.verticalPole || t.horizontalPole)) return true;
            if (CanClimbWalls && (room.IsSolidLike(x - 1, y) || room.IsSolidLike(x + 1, y))) return true;
            if (room.IsSolidLike(x, y - 1) || room.GetTile(x, y - 1).type == TileType.Platform) return true;
            return false;
        }

        protected void GenerateLocalPatrolPoints(Vector2 spawnPos)
        {
            Vector2Int origin = room.WorldToTile(spawnPos);
            origin.x = Mathf.Clamp(origin.x, 2, room.width - 3);
            origin.y = Mathf.Clamp(origin.y, 2, room.height - 3);

            int waterTileY = room.hasWater ? Mathf.CeilToInt(room.waterLevel / RWRoom.TileSize) + 1 : 2;
            while (origin.y > waterTileY && !IsWalkableTile(origin.x, origin.y)) origin.y--;

            List<Vector2Int> candidates = new List<Vector2Int>();
            NextBfsSearchId();

            int head = 0, tail = 0;
            bfsVisited[origin.x, origin.y] = bfsSearchId;
            bfsDist[origin.x, origin.y] = 0;
            bfsQueue[tail++] = origin;

            while (head < tail)
            {
                Vector2Int cur = bfsQueue[head++];
                int curDist = bfsDist[cur.x, cur.y];
                if (IsDryFloorTile(cur.x, cur.y, waterTileY)) candidates.Add(cur);
                if (curDist >= 26) continue;

                for (int i = 0; i < BfsDirs.Length; i++)
                {
                    Vector2Int nb = cur + BfsDirs[i];
                    if (!room.InBounds(nb.x, nb.y) || bfsVisited[nb.x, nb.y] == bfsSearchId) continue;
                    if (room.IsSolidLike(nb.x, nb.y)) continue;
                    if (room.hasWater && nb.y < waterTileY) continue;

                    bool nbWalkable = IsWalkableTile(nb.x, nb.y);
                    bool curWalkable = IsWalkableTile(cur.x, cur.y);
                    Tile nbTile = room.GetTile(nb.x, nb.y);
                    bool nbPole = CanClimbPoles && (nbTile.verticalPole || nbTile.horizontalPole);

                    bool canMove = nb.y > cur.y ? (nbPole || (nbWalkable && curWalkable)) : (nbWalkable || nbPole);
                    if (!canMove) continue;

                    bfsVisited[nb.x, nb.y] = bfsSearchId;
                    bfsDist[nb.x, nb.y] = curDist + 1;
                    bfsQueue[tail++] = nb;
                }
            }

            if (candidates.Count == 0)
            {
                patrolPoints = new[] { spawnPos };
                denPos = spawnPos;
                return;
            }

            candidates.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            int count = Mathf.Min(5, candidates.Count);
            patrolPoints = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                int idx = count == 1 ? 0 : Mathf.RoundToInt((float)i / (count - 1) * (candidates.Count - 1));
                patrolPoints[i] = room.TileToWorldCenter(candidates[idx].x, candidates[idx].y);
            }
            denPos = patrolPoints[0];
        }

        private void NextBfsSearchId()
        {
            bfsSearchId++;
            if (bfsSearchId >= int.MaxValue - 1)
            {
                System.Array.Clear(bfsVisited, 0, bfsVisited.Length);
                bfsSearchId = 1;
            }
        }

        private bool IsDryFloorTile(int x, int y, int waterTileY)
        {
            if (!room.InBounds(x, y) || room.IsSolidLike(x, y)) return false;
            if (room.hasWater && y < waterTileY) return false;
            return room.IsSolidLike(x, y - 1) || room.GetTile(x, y - 1).type == TileType.Platform;
        }

        public void ReleaseGrab()
        {
            grabbedChunk = null;
            grabbedLizard = null;
            grabHoldTimer = 0;
            tongueActive = false;
            tongueLatched = false;
            tongueTargetChunk = null;
        }

        public virtual void Unregister()
        {
            Consume();
        }

        public override void ReleaseAllGrabs() => ReleaseGrab();

        protected override void OnDeath(RWCreature killer)
        {
            aiState = LizardAIState.Stunned;
            excitement = 0f;
            ReleaseGrab();
            for (int i = 0; i < limbs.Length; i++) limbs[i].mode = LimbMode.Dangle;
        }

        // Overridable tile cost penalty for specialized pathfinding (e.g. Yellow pack flanking)
        protected virtual int GetTileTraversalPenalty(int tx, int ty) => 0;

        protected virtual Vector2 ComputeNextWaypoint(Vector2 startWorld, Vector2 goalWorld, out bool foundPath)
        {
            Vector2Int start = room.WorldToTile(startWorld);
            Vector2Int goal = room.WorldToTile(goalWorld);

            start.x = Mathf.Clamp(start.x, 1, room.width - 2);
            start.y = Mathf.Clamp(start.y, 1, room.height - 2);
            goal.x = Mathf.Clamp(goal.x, 1, room.width - 2);
            goal.y = Mathf.Clamp(goal.y, 1, room.height - 2);

            if (start == goal) { foundPath = true; return goalWorld; }

            NextBfsSearchId();
            int head = 0, tail = 0;
            bfsVisited[goal.x, goal.y] = bfsSearchId;
            bfsDist[goal.x, goal.y] = 0;
            bfsNext[goal.x, goal.y] = goal;
            bfsQueue[tail++] = goal;

            while (head < tail)
            {
                // Pop lowest-cost node when penalties are active (small queue scan stays fast for room grids)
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
                    if (!room.InBounds(nb.x, nb.y)) continue;
                    if (room.IsSolidLike(nb.x, nb.y)) continue;

                    bool nbWalkable = IsWalkableTile(nb.x, nb.y);
                    bool curWalkable = IsWalkableTile(cur.x, cur.y);
                    Tile nbTile = room.GetTile(nb.x, nb.y);
                    bool nbPole = CanClimbPoles && (nbTile.verticalPole || nbTile.horizontalPole);

                    if (cur.y > nb.y && !(nbPole || (nbWalkable && curWalkable))) continue;
                    if (cur.y == nb.y && !(nbWalkable || curWalkable || nbPole)) continue;

                    int stepCost = 1 + GetTileTraversalPenalty(nb.x, nb.y);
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
                foundPath = true;
                Vector2Int stepTile = bfsNext[start.x, start.y];
                return room.TileToWorldCenter(stepTile.x, stepTile.y);
            }

            foundPath = false;
            return goalWorld;
        }
    }

    // ==================== DERIVED SPECIES SUBCLASSES ====================

    /// <summary>
    /// Green Lizard: Heavy, slow, hard to kill, bite-resistant, territorial, cannot climb, hiss-charge lunge.
    /// </summary>
    public class GreenLizard : Lizard
    {
        public GreenLizard(RWRoom room, Vector2 spawnPos, int patrolOffset = 0)
            : base(room, spawnPos, LizardSpecies.Green, patrolOffset) { }

        public override float MaxHealth => 6.5f;
        public override float SpeciesMassScale => 7.5f / 2.1f;
        public override float BodyRadiusScale => 1.15f;
        public override float SpeciesBaseSpeed => 3.5f;
        public override float PatrolSpeed => 3.1f;
        public override float HuntSpeed => 4.8f;

        public override bool CanClimbPoles => false;
        public override bool CanClimbWalls => false;
        public override bool CanClimbCeilings => false;
        public override bool IsTerritorial => true;
        public override bool ImmuneToSmallBites => true;

        public override float VisualRadius => 850f;
        public override int BiteDelayTicks => 20;
        public override float AttemptBiteRadius => 100f;
        public override float BiteDamage => 2.0f;
        public override float BiteDamageChance => 0.50f;

        public override void HitByRock(RWRock rock)
        {
            base.HitByRock(rock);
            stunTimer = Mathf.Min(stunTimer, lastHitWasArmor ? 14 : 34);
        }

        protected override void StartBiteWindup()
        {
            if (hissCooldown == 0)
            {
                aiState = LizardAIState.Hiss;
                EmitAudio(CreatureAudioType.Hiss, Head.pos, 0.7f, 0.9f, 300f, 0.65f);
                stateTimer = 14;
                hissCooldown = 50;
            }
            else
            {
                base.StartBiteWindup();
            }
        }

        public override LizardVisualConfig CreateVisualConfig()
        {
            return new LizardVisualConfig
            {
                primaryColor = new Color(0.0549f, 0.9922f, 0.0078f, 1f),
                bodyDarkColor = new Color(0.005f, 0.005f, 0.005f, 1f),
                torsoThicknessScale = 1.08f,
                headThicknessScale = 1.0f,
                tailBaseStiffness = 0.36f,
                tailTipStiffness = 0.06f,
                tailMaxBendDeg = 17f,
                headAttachment = HeadAttachmentType.CurvedMane,
                headFinCount = 5,
                headFinMinLen = 11.5f,
                headFinMaxLen = 21.6f,
                headFinWidthRatio = 0.30f,
                headFinStartDeg = 218f,
                headFinEndDeg = 156f,
                dorsalAttachment = DorsalAttachmentType.CurvedTeardrops,
                tailAttachment = TailAttachmentType.CurvedTeardropFins,
                hasTailTipFin = true
            };
        }
    }

    /// <summary>
    /// Purple / Pink Lizard: Agile pole climber, highest aggression, strong close-quarters hunter.
    /// </summary>
    public class PinkLizard : Lizard
    {
        public PinkLizard(RWRoom room, Vector2 spawnPos, int patrolOffset = 0)
            : base(room, spawnPos, LizardSpecies.Pink, patrolOffset) { }

        public override float MaxHealth => 3.2f;
        public override float SpeciesMassScale => 1.15f;
        public override float SpeciesBaseSpeed => 4.6f;
        public override float PatrolSpeed => 4.4f;
        public override float HuntSpeed => 6.6f;
        public override float PoleClimbFactor => 1.25f;

        public override bool CanClimbPoles => true;
        public override float VisualRadius => 950f;
        public override int BiteDelayTicks => 10;
        public override float AttemptBiteRadius => 88f;
        public override float BiteDamage => 1.4f;
        public override float BiteDamageChance => 0.45f;

        public override LizardVisualConfig CreateVisualConfig()
        {
            return new LizardVisualConfig
            {
                primaryColor = new Color(0.84f, 0.16f, 0.92f, 1f),
                bodyDarkColor = new Color(0.010f, 0.006f, 0.014f, 1f),
                torsoThicknessScale = 0.96f,
                headThicknessScale = 0.94f,
                headAttachment = HeadAttachmentType.SleekFrills,
                headFinCount = 4,
                headFinMinLen = 9.0f,
                headFinMaxLen = 16.5f,
                headFinWidthRatio = 0.26f,
                headFinStartDeg = 204f,
                headFinEndDeg = 152f,
                dorsalAttachment = DorsalAttachmentType.CurvedTeardrops,
                dorsalBaseLen = 7.4f,
                dorsalWidthRatio = 0.30f,
                tailAttachment = TailAttachmentType.CurvedTeardropFins,
                tailFinLengths = new[] { 15.0f, 18.5f, 12.0f },
                hasTailTipFin = true,
                tailTipFinLength = 14.0f
            };
        }
    }

    /// <summary>
    /// Yellow Lizard: Pack hunter with 1 Alpha (highest dominance). Telepathically coordinates pack
    /// and overrides pathfinding so followers flank/surround prey instead of crowding the Alpha.
    /// </summary>
    public class YellowLizard : Lizard
    {
        public YellowLizard(RWRoom room, Vector2 spawnPos, int patrolOffset = 0)
            : base(room, spawnPos, LizardSpecies.Yellow, patrolOffset)
        {
            AllYellowLizards.Add(this);
            UpdateYellowPackAlpha();
        }

        public override float MaxHealth => 1.8f;
        public override float SpeciesMassScale => 1.7f / 2.1f;
        public override float SpeciesBaseSpeed => 4.1f;
        public override float PatrolSpeed => 3.9f;
        public override float HuntSpeed => 5.8f;
        public override bool CanClimbPoles => true;
        public override float VisualRadius => 900f;
        public override int BiteDelayTicks => 18;
        public override float AttemptBiteRadius => 65f;
        public override float BiteDamage => 0.85f;
        public override float BiteDamageChance => 0.25f;

        public override void Reset(Vector2 spawnPos, LizardSpecies newSpecies, int patrolOffset = 0)
        {
            AllYellowLizards.Remove(this);
            base.Reset(spawnPos, newSpecies, patrolOffset);
            if (newSpecies == LizardSpecies.Yellow)
            {
                AllYellowLizards.Add(this);
                UpdateYellowPackAlpha();
            }
        }

        public override void Unregister()
        {
            AllYellowLizards.Remove(this);
            base.Unregister();
            UpdateYellowPackAlpha();
        }

        protected override void OnDeath(RWCreature killer)
        {
            base.OnDeath(killer);
            AllYellowLizards.Remove(this);
            UpdateYellowPackAlpha();
        }

        public override void HitByBite(RWCreature attacker, Vector2 impulse, int stunTicks, float damage = 1.0f)
        {
            base.HitByBite(attacker, impulse, stunTicks, damage);
        }

        public static void UpdateYellowPackAlpha()
        {
            Lizard bestAlpha = null;
            float bestDom = -1f;
            for (int i = 0; i < AllYellowLizards.Count; i++)
            {
                Lizard y = AllYellowLizards[i];
                if (y == null || y.consumed) continue;
                y.isPackAlpha = false;
                if (y.personality.dominance > bestDom)
                {
                    bestDom = y.personality.dominance;
                    bestAlpha = y;
                }
            }
            if (bestAlpha != null) bestAlpha.isPackAlpha = true;
        }

        public static bool HasLivingAlpha()
        {
            for (int i = 0; i < AllYellowLizards.Count; i++)
            {
                Lizard y = AllYellowLizards[i];
                if (y != null && !y.consumed && y.isPackAlpha) return true;
            }
            return false;
        }

        protected override void OnUpdateSpecies(SlugcatPlayer player, List<Lizard> allLizards, DaddyLongLegs dll)
        {
            if (isPackAlpha && SharedYellowPackAlertTimer > 0)
                SharedYellowPackAlertTimer--;
        }

        protected override bool SelectBestVisibleTarget(SlugcatPlayer player, List<Lizard> allLizards, DaddyLongLegs dll, Vulture vulture,
            out BodyChunk bestChunk, out Lizard bestLiz, out Vulture bestVult, out DaddyLongLegs bestDLL)
        {
            bool directSight = base.SelectBestVisibleTarget(player, allLizards, dll, vulture,
                out bestChunk, out bestLiz, out bestVult, out bestDLL);

            bool alphaAlive = HasLivingAlpha();
            if (directSight && bestChunk != null)
            {
                if (alphaAlive)
                {
                    SharedYellowPackTarget = bestChunk.pos;
                    SharedYellowPackAlertTimer = 180;
                    for (int i = 0; i < AllYellowLizards.Count; i++)
                    {
                        Lizard mate = AllYellowLizards[i];
                        if (mate != null && !mate.consumed)
                            mate.antennaeAlertTimer = 28;
                    }
                }
                return true;
            }

            // Telepathic pack alert (only active while Alpha is alive)
            if (alphaAlive && SharedYellowPackAlertTimer > 0 && escapeCooldown == 0 && !player.consumedByHazard)
            {
                bestChunk = player.Head;
                antennaeAlertTimer = Mathf.Max(antennaeAlertTimer, 10);
                return true;
            }

            return false;
        }

        // Pack flanking penalty: followers avoid tiles occupied by other packmates to surround prey
        protected override int GetTileTraversalPenalty(int tx, int ty)
        {
            if (isPackAlpha) return 0;
            int penalty = 0;
            Vector2 tilePos = room.TileToWorldCenter(tx, ty);
            for (int i = 0; i < AllYellowLizards.Count; i++)
            {
                Lizard mate = AllYellowLizards[i];
                if (mate == null || mate == this || mate.consumed) continue;
                float dSq = (mate.Body.pos - tilePos).sqrMagnitude;
                if (dSq < 60f * 60f)
                    penalty += 10;
            }
            return penalty;
        }

        protected override Vector2 ComputeNextWaypoint(Vector2 startWorld, Vector2 goalWorld, out bool foundPath)
        {
            if (!isPackAlpha && HasLivingAlpha() && (aiState == LizardAIState.Hunt || aiState == LizardAIState.Investigate))
            {
                // Offset non-alpha target slightly left/right of prey to pinch escape routes
                int slot = 0;
                for (int i = 0; i < AllYellowLizards.Count; i++)
                {
                    if (AllYellowLizards[i] == this) break;
                    if (AllYellowLizards[i] != null && !AllYellowLizards[i].isPackAlpha) slot++;
                }
                float flankOffset = ((slot % 2 == 0) ? 1f : -1f) * (36f + (slot / 2) * 20f);
                Vector2 flankGoal = goalWorld + new Vector2(flankOffset, 0f);
                Vector2Int ft = room.WorldToTile(flankGoal);
                if (room.InBounds(ft.x, ft.y) && !room.IsSolidLike(ft.x, ft.y))
                    goalWorld = flankGoal;
            }
            return base.ComputeNextWaypoint(startWorld, goalWorld, out foundPath);
        }

        public override LizardVisualConfig CreateVisualConfig()
        {
            return new LizardVisualConfig
            {
                primaryColor = new Color(1.00f, 0.72f, 0.04f, 1f),
                bodyDarkColor = new Color(0.012f, 0.010f, 0.005f, 1f),
                headAttachment = HeadAttachmentType.Antennae,
                dorsalAttachment = DorsalAttachmentType.ShortSpikes,
                dorsalRows = 1,
                dorsalPerRow = 6,
                dorsalBaseLen = 5.5f,
                dorsalWidthRatio = 0.26f,
                tailAttachment = TailAttachmentType.SmallFeathers,
                tailFinLengths = new[] { 10.5f, 12.0f, 9.0f },
                tailFinLeansDeg = new[] { 38f, 48f, 58f },
                tailFinCurvatures = new[] { 0.25f, 0.28f, 0.22f },
                hasTailTipFin = true,
                tailTipFinLength = 10.5f
            };
        }
    }

    /// <summary>
    /// Cyan Lizard: Agile wall/ceiling/pole climber, fishing-rod tongue, body-straightening rocket leap.
    /// </summary>
    public class CyanLizard : Lizard
    {
        public CyanLizard(RWRoom room, Vector2 spawnPos, int patrolOffset = 0)
            : base(room, spawnPos, LizardSpecies.Cyan, patrolOffset) { }

        public override float MaxHealth => 2.1f;
        public override float SpeciesBaseSpeed => 4.85f;
        public override float PatrolSpeed => 4.5f;
        public override float HuntSpeed => 7.0f;

        public override bool CanClimbPoles => true;
        public override bool CanClimbWalls => true;
        public override bool CanClimbCeilings => true;

        public override float VisualRadius => 990f;
        public override int BiteDelayTicks => 12;
        public override float AttemptBiteRadius => 90f;
        public override float BiteDamage => 1.0f;
        public override float BiteDamageChance => 1f / 3f;
        public override float TongueRange => 180f;

        protected override bool TrySpeciesAttack(SlugcatPlayer player, Vector2 targetWorldPos, float distToTarget)
        {
            base.TrySpeciesAttack(player, targetWorldPos, distToTarget);

            if (jetCooldown == 0 && aiState == LizardAIState.Hunt &&
                distToTarget > 95f && distToTarget < 460f && !tongueLatched && framesInLegalTerrain > 3)
            {
                Vector2 aim = targetWorldPos + activeTargetChunk.vel * 5.0f;
                Vector2 rawDir = aim - Body.pos;
                if (rawDir.sqrMagnitude > 1f)
                {
                    rawDir.Normalize();
                    jetDir = (rawDir + Vector2.up * 0.22f).normalized;
                    flipDirection = jetDir.x >= 0 ? 1 : -1;
                    aiState = LizardAIState.JetCharge;
                    EmitAudio(CreatureAudioType.JetCharge, Body.pos, 0.9f, 1f, 420f, 0.8f);
                    jetChargeTimer = 16;
                    jackknifing = false;
                    return true;
                }
            }
            return false;
        }

        protected override bool UpdateSpecialAttackStates(SlugcatPlayer player, DaddyLongLegs dll, bool seesTarget, Vector2 targetWorldPos)
        {
            if (aiState == LizardAIState.JetCharge)
            {
                jetChargeTimer--;
                jawOpen = Mathf.Lerp(jawOpen, 0.45f, 0.25f);
                aggressionFlare = 1f;

                if (seesTarget && jetChargeTimer > 6)
                {
                    Vector2 aim = targetWorldPos + activeTargetChunk.vel * 4.0f;
                    Vector2 d = (aim - Body.pos).normalized;
                    jetDir = Vector2.Lerp(jetDir, (d + Vector2.up * 0.22f).normalized, 0.25f).normalized;
                    flipDirection = jetDir.x >= 0 ? 1 : -1;
                }

                if (jetChargeTimer <= 0)
                {
                    aiState = LizardAIState.JetLeaping;
                    EmitAudio(CreatureAudioType.JetLaunch, Body.pos, 1f, 1.1f, 520f, 1f);
                    jetLeapTimer = 22;
                    jetCooldown = 38;
                    float launchSpeed = 17.5f;
                    Head.vel = jetDir * launchSpeed;
                    Body.vel = jetDir * launchSpeed;
                    Hips.vel = jetDir * launchSpeed;

                    dustEventTrigger = true;
                    dustEventPos = Hips.pos - jetDir * 35f;
                    noiseTrigger = true;
                    noisePos = dustEventPos;
                    noiseStrength = 0.85f;
                }
                return true;
            }

            if (aiState == LizardAIState.JetLeaping)
            {
                jetLeapTimer--;
                jawOpen = Mathf.Lerp(jawOpen, 0.65f, 0.3f);
                if (TryMouthGrab(player, dll))
                {
                    biteCooldown = BiteDelayTicks;
                    aiState = LizardAIState.Patrol;
                    return true;
                }

                bool touchedTerrain = Head.contactPoint != Vector2Int.zero || Body.contactPoint != Vector2Int.zero || Hips.contactPoint != Vector2Int.zero;
                if (jetLeapTimer <= 0 || (jetLeapTimer < 16 && touchedTerrain))
                    aiState = seesTarget ? LizardAIState.Hunt : LizardAIState.Patrol;
                return true;
            }

            return base.UpdateSpecialAttackStates(player, dll, seesTarget, targetWorldPos);
        }

        public override LizardVisualConfig CreateVisualConfig()
        {
            return new LizardVisualConfig
            {
                primaryColor = new Color(0.04f, 0.94f, 0.96f, 1f),
                bodyDarkColor = new Color(0.036f, 0.022f, 0.072f, 1f),
                limbsMatchBodyDark = true,
                glowingEyes = true,
                glowingTeeth = true,
                syncHeadFlashWithCharge = true,
                eyeRadiusScale = 0.72f,
                tailRadii = new[] { 7.4f, 6.3f, 5.8f, 6.3f, 7.1f, 7.8f, 7.6f, 6.4f, 4.5f, 2.2f },
                spineRadii = new[] {
                    8.4f, 9.8f, 10.5f, 10.2f, 9.2f, 8.0f,
                    7.4f, 6.3f, 5.8f, 6.3f, 7.1f, 7.8f, 7.6f, 6.4f, 4.5f, 2.2f
                },
                headAttachment = HeadAttachmentType.SleekFrills,
                headFinCount = 3,
                headFinMinLen = 7.5f,
                headFinMaxLen = 11.5f,
                headFinWidthRatio = 0.24f,
                headFinStartDeg = 185f,
                headFinEndDeg = 152f,
                dorsalAttachment = DorsalAttachmentType.JumpRings,
                tailAttachment = TailAttachmentType.SymmetricLeafScales,
                hasTailTipFin = false,
                tongueStyle = TongueStyle.FishingRod
            };
        }
    }

    /// <summary>
    /// White Lizard: Ambush predator with wall/ceiling climbing, 440-range tongue, 95% transparent
    /// camouflage when camping, and violent Yellow/Red/White color switching when actively attacking.
    /// </summary>
    public class WhiteLizard : Lizard
    {
        private static readonly Color StrobeYellow = new Color(1.00f, 0.90f, 0.06f, 1f);
        private static readonly Color StrobeRed = new Color(1.00f, 0.08f, 0.08f, 1f);
        private static readonly Color StrobeWhite = new Color(0.98f, 0.98f, 0.98f, 1f);

        private int campCycleTimer;

        public WhiteLizard(RWRoom room, Vector2 spawnPos, int patrolOffset = 0)
            : base(room, spawnPos, LizardSpecies.White, patrolOffset) { }

        public override float MaxHealth => 2.6f;
        public override float SpeciesBaseSpeed => 3.8f;
        public override float PatrolSpeed => 3.6f;
        public override float HuntSpeed => 5.6f;

        public override bool CanClimbPoles => true;
        public override bool CanClimbWalls => true;
        public override bool CanClimbCeilings => true;

        public override float VisualRadius => 1200f;
        public override int BiteDelayTicks => 15;
        public override float AttemptBiteRadius => 85f;
        public override float BiteDamage => 1.0f;
        public override float BiteDamageChance => 2f / 7f;
        public override float TongueRange => 440f;

        public bool IsViolentlyFlashing =>
            aiState == LizardAIState.Hunt ||
            aiState == LizardAIState.BiteWindup ||
            aiState == LizardAIState.Lunge ||
            tongueActive ||
            stunTimer > 0;

        protected override void OnUpdateSpecies(SlugcatPlayer player, List<Lizard> allLizards, DaddyLongLegs dll)
        {
            if (IsViolentlyFlashing)
            {
                camoAmount = Mathf.Lerp(camoAmount, 0f, 0.45f);
                return;
            }

            if (aiState == LizardAIState.Patrol)
            {
                campCycleTimer++;
                if (campCycleTimer > 120 && framesInLegalTerrain > 10)
                {
                    aiState = LizardAIState.Lurk;
                    lurkTimer = 180;
                    campCycleTimer = 0;
                }
            }
            else if (aiState == LizardAIState.Lurk)
            {
                lurkTimer--;
                Body.vel *= 0.72f;
                Head.vel *= 0.72f;
                if (lurkTimer <= 0)
                    aiState = LizardAIState.Patrol;
            }

            bool campingStill = (aiState == LizardAIState.Lurk || aiState == LizardAIState.Wait) || Body.vel.sqrMagnitude < 0.25f;
            camoAmount = Mathf.Lerp(camoAmount, campingStill ? 1.0f : 0f, 0.08f);
        }

        protected override void OnDamaged(CreatureDamageInfo info)
        {
            base.OnDamaged(info);
            camoAmount = 0f;
        }

        protected override void OnDeath(RWCreature killer)
        {
            base.OnDeath(killer);
            camoAmount = 0f;
        }

        public override void GetActiveVisualState(Color baseSpeciesColor, out Color activeColor, out float bodyAlpha)
        {
            if (IsViolentlyFlashing)
            {
                int step = (simTickCount / 2) % 3;
                activeColor = step == 0 ? StrobeYellow : (step == 1 ? StrobeRed : StrobeWhite);
                bodyAlpha = 1f;
                return;
            }

            activeColor = baseSpeciesColor;
            // 95% transparent (alpha = 0.05) when fully camping
            bodyAlpha = Mathf.Lerp(1.0f, 0.05f, Mathf.Clamp01(camoAmount));
        }

        public override LizardVisualConfig CreateVisualConfig()
        {
            return new LizardVisualConfig
            {
                primaryColor = new Color(0.92f, 0.94f, 0.92f, 1f),
                bodyDarkColor = new Color(0.08f, 0.08f, 0.09f, 1f),
                headAttachment = HeadAttachmentType.None,
                dorsalAttachment = DorsalAttachmentType.ShortSpikes,
                dorsalRows = 1,
                dorsalPerRow = 5,
                dorsalBaseLen = 4.8f,
                dorsalWidthRatio = 0.24f,
                tailAttachment = TailAttachmentType.None,
                hasTailTipFin = false,
                tongueStyle = TongueStyle.FishingRod
            };
        }
    }
}
