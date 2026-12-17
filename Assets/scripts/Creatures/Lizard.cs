using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public enum LizardSpecies { Pink, Green, Blue, White, Yellow, Black, Salamander, Cyan, Red }
    public enum LizardAIState { Patrol, Wait, Investigate, Stalk, Hiss, Hunt, BiteWindup, Lunge, Frustrated, Stunned, Lurk, JetCharge, JetLeaping, PoppedBalloon, SpitWindup }
    public enum LimbMode { Grip, CatchingUp, Reaching, Dangle }

    public enum HeadAttachmentType { None, CurvedMane, SleekFrills, Antennae, PointedRods, SCurvePointed }
    public enum DorsalAttachmentType { None, CurvedTeardrops, ShortSpikes, JumpRings, PointedRods, SCurvePointed }
    public enum TailAttachmentType { None, CurvedTeardropFins, SmallFeathers, SymmetricLeafScales, SCurvePointed }
    public enum TongueStyle { None, Standard, FishingRod }

    public class LizardVisualConfig
    {
        public Color primaryColor = new Color(0.0549f, 0.9922f, 0.0078f, 1f);
        public Color bodyDarkColor = new Color(0.005f, 0.005f, 0.005f, 1f);
        public bool limbsMatchBodyDark = false;
        public bool glowingEyes = false;
        public bool glowingTeeth = false;
        public bool syncHeadFlashWithCharge = false;
        public bool hasJumpRings = false;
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
        public float swingProgress;
        public float landingSquash;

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
        public float headLookAngle;
        public float lastHeadLookAngle;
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
        private int landingCompressionTimer;
        private int stepImpulseCooldown;

        public bool isClimbingVertPole { get; private set; }
        public bool isClimbingWall { get; private set; }
        public bool isClimbingCeiling { get; private set; }
        public bool isAirborne { get; private set; }

        public BodyChunk grabbedChunk;
        public Lizard grabbedLizard;
        protected RWCreature grabbedCreature;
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

        public const int CyanJetChargeTicks = 28;
        public float JetChargeProgress => aiState == LizardAIState.JetCharge ? Mathf.Clamp01(1f - jetChargeTimer / (float)CyanJetChargeTicks) : 0f;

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
        protected bool fleeingThreat;

        // Weighted Dijkstra scratch buffers with binary min-heap
        protected int[,] bfsVisited;
        protected int[,] bfsDist;
        protected Vector2Int[,] bfsNext;
        private Vector2Int[] bfsHeap;
        private int[,] bfsHeapIndex;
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

        /// <summary>Uniform model and collision scale derived from the requested total species length.</summary>
        public float SpeciesLengthScale
        {
            get
            {
                float targetLengthMeters;
                switch (species)
                {
                    case LizardSpecies.Green: targetLengthMeters = RWCreatureMeasurements.GreenLizardLengthMeters; break;
                    case LizardSpecies.Blue: targetLengthMeters = RWCreatureMeasurements.BlueLizardLengthMeters; break;
                    case LizardSpecies.White: targetLengthMeters = RWCreatureMeasurements.WhiteLizardLengthMeters; break;
                    case LizardSpecies.Yellow: targetLengthMeters = RWCreatureMeasurements.YellowLizardLengthMeters; break;
                    case LizardSpecies.Pink: targetLengthMeters = RWCreatureMeasurements.PinkLizardLengthMeters; break;
                    case LizardSpecies.Red: targetLengthMeters = RWCreatureMeasurements.RedLizardLengthMeters; break;
                    case LizardSpecies.Cyan: targetLengthMeters = RWCreatureMeasurements.CyanLizardLengthMeters; break;
                    default: targetLengthMeters = RWCreatureMeasurements.PinkLizardLengthMeters; break;
                }

                // The unscaled procedural lizard spans 174.7 model units at a 1.25 visual scale.
                const float ReferenceLizardLength = 174.7f * LizardGraphics.VisualScale;
                return RWCreatureMeasurements.ToWorldUnits(targetLengthMeters) / ReferenceLizardLength;
            }
        }

        public virtual bool CanClimbPoles => species != LizardSpecies.Green;
        public virtual bool CanClimbWalls => room.gravity < 0.135f;
        public virtual bool CanClimbCeilings => room.gravity < 0.135f;
        public virtual bool IsTerritorial => false;
        public virtual bool ImmuneToSmallBites => false;

        public override float VisualRadius => 900f;
        public virtual int BiteDelayTicks => 12;
        public virtual float AttemptBiteRadius => 80f;
        public virtual float BiteDamage => 1.0f;
        public virtual float BiteDamageChance => 1f / 3f;
        public virtual float PlayerBiteDamage
        {
            get
            {
                switch (species)
                {
                    case LizardSpecies.White: return 0.20f;
                    case LizardSpecies.Cyan: return 0.24f;
                    case LizardSpecies.Yellow: return 0.28f;
                    case LizardSpecies.Pink: return 0.34f;
                    case LizardSpecies.Green: return 0.40f;
                    default: return 0.25f;
                }
            }
        }
        public virtual float TongueRange => 0f;

        public float LimbReach => 29.7f * SpeciesLengthScale;
        public float GrabEscapeProgress => holdingPlayer ? Mathf.Clamp01(grabHoldTimer / (species == LizardSpecies.Red ? 140f : 65f)) : 0f;

        protected const float NormalSegmentDist = 20.0f;
        protected const float NormalHeadHipsPush = 36.5f;
        protected float SpeciesSegmentDistance => NormalSegmentDist * SpeciesLengthScale;
        protected float SpeciesHeadHipsPush => NormalHeadHipsPush * SpeciesLengthScale;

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
            headLookAngle = lastHeadLookAngle = 180f;
            this.lizardID = patrolOffset;
            this.personality = LizardPersonality.Generate(patrolOffset);
            SyncPersonalityToBase();

            maxHealth = MaxHealth;
            health = maxHealth;

            bodyChunks = new BodyChunk[3];
            float rScale = BodyRadiusScale * SpeciesLengthScale;
            float massScale = SpeciesMassScale;

            bodyChunks[0] = new BodyChunk(spawnPos + new Vector2(-SpeciesSegmentDistance, 0f), 8.5f * rScale, 0.85f * massScale);
            bodyChunks[1] = new BodyChunk(spawnPos, 8.8f * rScale, 1.0f * massScale);
            bodyChunks[2] = new BodyChunk(spawnPos + new Vector2(SpeciesSegmentDistance, 0f), 8.5f * rScale, 0.9f * massScale);

            connHeadBody = new BodyChunkConnection(Head, Body, SpeciesSegmentDistance, ConnectionType.PullAndPush, 0.88f, 0.5f);
            connBodyHips = new BodyChunkConnection(Body, Hips, SpeciesSegmentDistance, ConnectionType.PullAndPush, 0.88f, 0.5f);
            connHeadHips = new BodyChunkConnection(Head, Hips, SpeciesHeadHipsPush, ConnectionType.Push, 0.52f, 0.5f);
            connections = new[] { connHeadBody, connBodyHips, connHeadHips };

            limbs = new LizardLimb[4];
            Vector2 initDrop = new Vector2(0f, -6f * SpeciesLengthScale);
            limbs[0] = new LizardLimb(0, true, -1f, LimbReach, Body.pos + initDrop);
            limbs[1] = new LizardLimb(1, true, 1f, LimbReach, Body.pos + initDrop);
            limbs[2] = new LizardLimb(2, false, -1f, LimbReach, Hips.pos + initDrop);
            limbs[3] = new LizardLimb(3, false, 1f, LimbReach, Hips.pos + initDrop);

            bfsVisited = new int[room.width, room.height];
            bfsDist = new int[room.width, room.height];
            bfsNext = new Vector2Int[room.width, room.height];
            bfsHeap = new Vector2Int[room.width * room.height];
            bfsHeapIndex = new int[room.width, room.height];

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

        private void SyncPersonalityToBase()
        {
            aggression = personality.aggression;
            bravery = personality.bravery;
            dominance = personality.dominance;
        }

        public virtual LizardVisualConfig CreateVisualConfig() => new LizardVisualConfig();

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
            headLookAngle = lastHeadLookAngle = 180f;
            maxHealth = MaxHealth;
            ResetBase(spawnPos);
            lizardID = patrolOffset;
            creatureID = patrolOffset;
            personality = LizardPersonality.Generate(patrolOffset);
            SyncPersonalityToBase();

            consumed = false;
            health = MaxHealth;

            float rScale = BodyRadiusScale * SpeciesLengthScale;
            float massScale = SpeciesMassScale;

            Head.rad = 8.5f * rScale; Body.rad = 8.8f * rScale; Hips.rad = 8.5f * rScale;
            Head.mass = 0.85f * massScale; Body.mass = 1.0f * massScale; Hips.mass = 0.9f * massScale;

            Head.Reset(spawnPos + new Vector2(-SpeciesSegmentDistance, 0f));
            Body.Reset(spawnPos);
            Hips.Reset(spawnPos + new Vector2(SpeciesSegmentDistance, 0f));
            connHeadBody.distance = SpeciesSegmentDistance;
            connBodyHips.distance = SpeciesSegmentDistance;
            connHeadHips.distance = SpeciesHeadHipsPush;
            connHeadHips.elasticity = 0.52f;

            Vector2 initDrop = new Vector2(0f, -6f * SpeciesLengthScale);
            for (int i = 0; i < 4; i++)
            {
                limbs[i].reachLength = LimbReach;
                limbs[i].mode = LimbMode.Dangle;
                limbs[i].pos = (limbs[i].isFront ? Body.pos : Hips.pos) + initDrop;
                limbs[i].lastPos = limbs[i].pos;
                limbs[i].gripPos = limbs[i].pos;
                limbs[i].stepStartPos = limbs[i].pos;
                limbs[i].vel = Vector2.zero;
                limbs[i].gripTime = 0;
                limbs[i].outOfReachFrames = 0;
                limbs[i].swingProgress = 0f;
                limbs[i].landingSquash = 0f;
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
            landingCompressionTimer = 0;
            stepImpulseCooldown = 0;
            rollAngle = 0f;
            targetRollAngle = 0f;
            isClimbingVertPole = false;
            isClimbingWall = false;
            isClimbingCeiling = false;
            isAirborne = false;
            fleeingThreat = false;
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
            float visHeadLen = LizardGraphics.HeadLength * LizardGraphics.VisualScale * SpeciesLengthScale;
            float visHeadHeight = LizardGraphics.BaseHeadHeight * LizardGraphics.VisualScale * SpeciesLengthScale;
            float jawCenterOffset = visHeadHeight * (3f / 5f) * 0.38f;

            Vector2 fwd = GetHeadForward();
            float sign = flipDirection >= 0 ? 1f : -1f;
            Vector2 up = new Vector2(-fwd.y, fwd.x) * sign;

            return Head.pos - up * jawCenterOffset + fwd * (visHeadLen * 0.58f);
        }

        protected virtual void OnSuccessfulBite(RWCreature target) { }

        protected bool TryMouthGrab(SlugcatPlayer player, DaddyLongLegs dll)
        {
            Vector2 mouthPos = GetMouthPosition();
            Vector2 headFwd = GetHeadForward();
            float scale = SpeciesLengthScale;

            // Territorial / rival lizard bite (only alive targets)
            if (activeTargetLizard != null && activeTargetLizard.alive && !activeTargetLizard.consumed)
            {
                float d = Vector2.Distance(activeTargetLizard.Body.pos, mouthPos);
                bool inFront = Vector2.Dot(activeTargetLizard.Body.pos - Head.pos, headFwd) > 0f;
                if (inFront && d <= activeTargetLizard.Body.rad + Mathf.Max(10f, 18f * scale))
                {
                    float dmg = Random.value < BiteDamageChance ? BiteDamage * Random.Range(0.8f, 1.2f) : 0.25f;
                    activeTargetLizard.HitByBite(this, headFwd * 6.5f + Vector2.up * 2.5f, 28, dmg);
                    EmitAudio(CreatureAudioType.BiteSnap, mouthPos, 0.8f, 1f, 260f, 0.55f);
                    OnSuccessfulBite(activeTargetLizard);
                    return true;
                }
            }

            if (player == null || !player.alive || escapeCooldown > 0 || player.consumedByHazard || (dll != null && dll.consumedPlayer))
                return false;

            float skullCheck = LizardGraphics.HeadLength * LizardGraphics.VisualScale * scale * 0.18f;
            float grabTol = Mathf.Max(9f, 14f * scale);
            BodyChunk[] pChunks = { player.Head, player.Hips };
            for (int i = 0; i < pChunks.Length; i++)
            {
                BodyChunk c = pChunks[i];
                bool inFrontOfSkull = Vector2.Dot(c.pos - Head.pos, headFwd) > skullCheck;
                if (inFrontOfSkull && Vector2.Distance(c.pos, mouthPos) <= c.rad + grabTol)
                {
                    grabbedChunk = c;
                    grabbedCreature = player;
                    player.grabbedBy = this;
                    grabbedChunk.pos = mouthPos;
                    grabbedChunk.lastPos = mouthPos;
                    grabHoldTimer = 0;

                    player.TakeDamage(new CreatureDamageInfo
                    {
                        damage = PlayerBiteDamage,
                        stunTicks = 12,
                        impulse = headFwd * 2.5f + Vector2.up * 1.2f,
                        hitPos = mouthPos,
                        isBite = true,
                        attacker = this
                    });
                    EmitAudio(CreatureAudioType.BiteHit, mouthPos, 0.65f, 0.95f, 190f, 0.4f);
                    OnSuccessfulBite(player);
                    return true;
                }
            }
            return false;
        }

        public virtual void AlertSound(Vector2 soundPos)
        {
            if (!alive || consumed || grabbedChunk != null) return;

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
                targetGoal = soundPos;
                lookTarget = soundPos;
                pathRecalcTimer = 0;
            }
        }

        public virtual void HitByRock(RWRock rock)
        {
            TryHitByRock(rock, 0.35f, 22, 46, null);
        }

        public override bool TryHitByRock(RWRock rock, float baseDamage = 0.35f, int headStun = 22, int bodyStun = 42, RWCreature thrower = null)
        {
            if (consumed || !alive || rock == null || rock.chunk == null || rock.carried || rock.hitCooldown > 0)
                return false;
            if (rock.chunk.vel.sqrMagnitude < 16f)
                return false;

            int hitChunkIdx = -1;
            Vector2 hitClosest = rock.chunk.pos;
            for (int i = 0; i < bodyChunks.Length; i++)
            {
                BodyChunk c = bodyChunks[i];
                Vector2 closest = ClosestPointOnSegment(rock.chunk.lastPos, rock.chunk.pos, c.pos);
                float rSum = c.rad + rock.chunk.rad + 1.5f;
                if ((closest - c.pos).sqrMagnitude <= rSum * rSum)
                {
                    hitChunkIdx = i;
                    hitClosest = closest;
                    break;
                }
            }
            if (hitChunkIdx < 0) return false;

            Vector2 rockVel = rock.chunk.vel;
            float origVx = rockVel.x;
            float hitDir = Mathf.Abs(origVx) > 0.1f ? Mathf.Sign(origVx) : Mathf.Sign(Body.pos.x - hitClosest.x);
            if (hitDir == 0f) hitDir = -flipDirection;

            // Armored skull only deflects hits arriving against the forward-facing skull cone
            Vector2 headFwd = GetHeadForward();
            bool frontalSkullHit = hitChunkIdx == 0 &&
                (rockVel.sqrMagnitude < 0.01f || Vector2.Dot(rockVel.normalized, headFwd) < -0.15f);

            rock.chunk.pos = hitClosest;
            if (frontalSkullHit)
            {
                lastHitWasArmor = true;
                armorFlashTimer = 8;
                rock.chunk.vel = new Vector2(-hitDir * Mathf.Max(4.5f, Mathf.Abs(origVx) * 0.45f), 5.2f);

                float oldArmor = armorResistance;
                armorResistance = Mathf.Max(armorResistance, 0.78f);
                TakeDamage(new CreatureDamageInfo
                {
                    damage = 0.12f,
                    stunTicks = 22,
                    impulse = new Vector2(hitDir * 5.0f * Head.mass, 2.6f * Head.mass),
                    hitPos = Head.pos,
                    isBlunt = true,
                    attacker = thrower
                });
                armorResistance = oldArmor;
                stunTimer = Mathf.Max(stunTimer, 22);
            }
            else
            {
                lastHitWasArmor = false;
                armorFlashTimer = 5;
                rock.chunk.vel = new Vector2(-hitDir * Mathf.Max(3.0f, Mathf.Abs(origVx) * 0.25f), 2.8f);

                TakeDamage(new CreatureDamageInfo
                {
                    damage = baseDamage,
                    stunTicks = bodyStun,
                    impulse = new Vector2(hitDir * 4.8f * Body.mass, 2.5f * Body.mass),
                    hitPos = hitClosest,
                    isBlunt = true,
                    attacker = thrower
                });
                stunTimer = Mathf.Max(stunTimer, bodyStun);
            }

            connHeadHips.elasticity = 0.06f;
            ReleaseGrab();
            escapeCooldown = Mathf.Max(escapeCooldown, 24);
            aiState = LizardAIState.Stunned;
            framesInLegalTerrain = 0;
            for (int i = 0; i < 4; i++) limbs[i].mode = LimbMode.Dangle;
            return true;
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
            ReleaseGrab();
            aiState = LizardAIState.Stunned;
            framesInLegalTerrain = 0;
            connHeadHips.elasticity = 0.06f;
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
                UpdateDanglingLimbsOnly();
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
            if (landingCompressionTimer > 0) landingCompressionTimer--;
            if (stepImpulseCooldown > 0) stepImpulseCooldown--;

            // Detect hard landings for natural torso squash & leg recovery
            float maxLandImpact = Mathf.Max(
                Body.contactPoint.y == -1 ? Body.lastImpactSpeed : 0f,
                Hips.contactPoint.y == -1 ? Hips.lastImpactSpeed : 0f);
            if (isAirborne && maxLandImpact > 4.8f)
                landingCompressionTimer = Mathf.Clamp(Mathf.RoundToInt(maxLandImpact * 1.1f), 6, 14);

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
            isAirborne = !inLegal;

            if (inLegal && aiState != LizardAIState.Stunned && aiState != LizardAIState.Lunge && aiState != LizardAIState.JetLeaping)
                framesInLegalTerrain++;
            else
                framesInLegalTerrain = 0;

            bool climbingControl = (onPole || onWall || onCeiling || inTunnel) && framesInLegalTerrain > 0 && aiState != LizardAIState.Stunned && !chargingOrLeaping;
            float grav = (climbingControl || aiState == LizardAIState.JetCharge) ? 0f : room.gravity;
            float drag = (climbingControl || aiState == LizardAIState.JetCharge) ? 0.80f : (aiState == LizardAIState.JetLeaping ? 0.995f : 0.99f);

            Head.terrainFriction = 0.84f;
            Body.terrainFriction = 0.88f;
            Hips.terrainFriction = 0.92f;

            IntegrateBodyChunks(grav, drag);

            // Subtle ledge-tipping pitch when Head steps off an edge while Hips are still supported
            if (!anyGrounded && !climbingControl && Hips.contactPoint.y == -1 && Head.contactPoint.y == 0)
                Head.vel.y -= room.gravity * 0.25f;

            // Gentle wall/ceiling/pole centering forces so climbing creatures hug geometry naturally
            if (climbingControl && (onWall || onCeiling) && !onPole)
            {
                Vector2 pull = onCeiling ? Vector2.up * 0.38f : -wallNormal * 0.38f;
                Head.vel += pull;
                Body.vel += pull;
                Hips.vel += pull;
            }
            else if (climbingControl && onPole)
            {
                if (onVertPole)
                {
                    float dx = poleAnchor.x - Body.pos.x;
                    Body.vel.x += Mathf.Clamp(dx * 0.12f, -1.2f, 1.2f);
                }
                else if (onHorizPole)
                {
                    float dy = poleAnchor.y - Body.pos.y;
                    Body.vel.y += Mathf.Clamp(dy * 0.12f, -1.2f, 1.2f);
                }
            }

            UpdateAI(player, allLizards, dll, vulture);
            smoothWaypoint = Vector2.Lerp(smoothWaypoint, nextWaypoint, 0.28f);

            int gripCount = UpdateAutonomousLimbs(onPole, onVertPole, onHorizPole, poleAnchor, onWall, wallNormal, onCeiling);

            if (aiState != LizardAIState.Stunned && aiState != LizardAIState.PoppedBalloon)
                ApplyChunkLocomotion(gripCount, climbingControl, onPole, onWall, onCeiling, inTunnel);

            ApplyCatSelfRighting(anyGrounded, climbingControl);
            ApplySpineConstraints(climbingControl, anyGrounded);
            UpdateAxialRoll(onVertPole, onWall, wallNormal, onCeiling);
            UpdateHeadLookFreedom(climbingControl);

            // Advance gait cycle only when actively crawling/climbing (not airborne or stunned)
            if (aiState != LizardAIState.Stunned && !chargingOrLeaping && !isAirborne && Body.vel.magnitude > 0.25f)
            {
                walkCycle += Body.vel.magnitude * (0.28f + personality.energy * 0.06f);
                int footstepBeat = Mathf.FloorToInt(walkCycle / Mathf.PI);
                if (footstepBeat > lastFootstepBeat && Body.vel.magnitude > 0.6f)
                {
                    lastFootstepBeat = footstepBeat;
                    EmitAudio(CreatureAudioType.Footstep, Hips.pos, 0.35f, 1f, 110f, 0.16f);
                }
            }

            float targetExcite = (aiState == LizardAIState.Hunt || aiState == LizardAIState.BiteWindup || aiState == LizardAIState.Lunge ||
                                  aiState == LizardAIState.Hiss || aiState == LizardAIState.JetCharge || aiState == LizardAIState.JetLeaping)
                ? 1f : (aiState == LizardAIState.Investigate ? 0.55f : 0.12f);
            excitement = Mathf.Lerp(excitement, targetExcite, 0.10f);

            // Carried prey hold + physical weight drag on lizard head
            if (grabbedChunk != null)
            {
                grabHoldTimer++;
                Vector2 mouthPos = GetMouthPosition();
                Vector2 headFwd = GetHeadForward();

                grabbedChunk.pos = mouthPos;
                grabbedChunk.lastPos = mouthPos;
                grabbedChunk.vel = Head.vel;

                // Apply realistic prey weight drag onto Head
                float preyDrag = Mathf.Clamp(grabbedChunk.mass / Mathf.Max(0.2f, Head.mass), 0.1f, 1.0f);
                Head.vel.y -= room.gravity * preyDrag * 0.22f;

                if (holdingPlayer)
                {
                    BodyChunk otherChunk = (grabbedChunk == player.Head) ? player.Hips : player.Head;
                    Vector2 dangleTarget = mouthPos + headFwd * (10f * SpeciesLengthScale) - Vector2.up * (5f * SpeciesLengthScale);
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

        private void UpdateDanglingLimbsOnly()
        {
            for (int i = 0; i < 4; i++)
            {
                LizardLimb limb = limbs[i];
                limb.lastPos = limb.pos;
                limb.mode = LimbMode.Dangle;
                BodyChunk anchor = limb.isFront ? Body : Hips;
                Vector2 root = anchor.pos;

                limb.vel *= 0.84f;
                limb.vel.y -= room.gravity * 0.55f;
                limb.pos += limb.vel;

                Vector2 d = limb.pos - root;
                if (d.magnitude > limb.reachLength)
                {
                    Vector2 clamped = root + d.normalized * limb.reachLength;
                    limb.vel += (clamped - limb.pos) * 0.4f;
                    limb.pos = clamped;
                }
                ResolveLimbTerrainCollision(limb);
            }
        }

        protected virtual void OnUpdateSpecies(SlugcatPlayer player, List<Lizard> allLizards, DaddyLongLegs dll) { }

        protected virtual bool TrySpeciesAttack(SlugcatPlayer player, Vector2 targetWorldPos, float distToTarget)
        {
            float tRange = TongueRange;
            if (tRange > 0f && !tongueActive && tongueCooldown == 0 && distToTarget > 48f && distToTarget < tRange &&
                biteCooldown == 0 && aiState == LizardAIState.Hunt && room.HasLineOfSight(GetMouthPosition(), targetWorldPos))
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
                return true;
            }
            return false;
        }

        // ==================== LEG-DRIVEN LOCOMOTION & HEAD-LED TURNING ====================

        private void ApplyChunkLocomotion(int gripCount, bool climbingControl, bool onPole, bool onWall, bool onCeiling, bool inTunnel)
        {
            if (aiState == LizardAIState.BiteWindup || aiState == LizardAIState.Lunge ||
                aiState == LizardAIState.Hiss || aiState == LizardAIState.JetCharge ||
                aiState == LizardAIState.JetLeaping || aiState == LizardAIState.Lurk)
                return;

            float scale = SpeciesLengthScale;
            Vector2 toTarget = smoothWaypoint - Body.pos;
            float dist = toTarget.magnitude;
            if (dist < 3.5f) return;

            Vector2 dir = toTarget / dist;

            // 1) Body suspension from gripping legs (inverted-pendulum vaulting & weight support)
            if (!climbingControl && !isAirborne && gripCount > 0)
            {
                float squashMult = landingCompressionTimer > 0 ? 0.42f : 1.0f;
                float strideVault = Mathf.Sin(walkCycle * 2f) * (1.25f * scale);
                float desiredClearance = (Body.rad + 3.2f * scale) * squashMult + strideVault;

                ApplyLimbSuspension(Body, limbs[0], limbs[1], desiredClearance);
                ApplyLimbSuspension(Hips, limbs[2], limbs[3], desiredClearance * 0.92f);
            }

            // 2) Head-led turning (suppressed on vertical climbs and inside tight 1-tile tunnels)
            bool canTurnAround = !onPole && !onWall && !inTunnel;
            if (canTurnAround && Mathf.Abs(toTarget.x) > 15f && grabbedChunk == null)
            {
                int desiredFlip = toTarget.x > 0f ? 1 : -1;
                if (desiredFlip != flipDirection && !jackknifing)
                {
                    jackknifing = true;
                    jackknifeTimer = species == LizardSpecies.Green ? 22 : 17;
                    Vector2Int headAbove = room.WorldToTile(Head.pos + Vector2.up * 20f);
                    jackknifeDirY = room.IsSolidLike(headAbove.x, headAbove.y) ? -1f : 1f;
                }
            }

            if (jackknifing)
            {
                jackknifeTimer--;
                int desiredFlip = toTarget.x > 0f ? 1 : -1;
                Vector2 curlDir = new Vector2(desiredFlip * 1.15f, jackknifeDirY * 0.85f).normalized;
                Head.vel += curlDir * (species == LizardSpecies.Green ? 2.1f : 2.7f);
                Hips.vel -= new Vector2(desiredFlip * 0.35f, 0f);

                if ((Head.pos.x - Body.pos.x) * desiredFlip > 4f * scale)
                {
                    jackknifing = false;
                    flipDirection = desiredFlip;
                }
                else if (jackknifeTimer <= 0)
                {
                    jackknifing = false;
                    // Only commit flip if head actually swung forward; otherwise reverse naturally in tight spaces
                    if ((Head.pos.x - Body.pos.x) * desiredFlip >= 0f)
                        flipDirection = desiredFlip;
                }
                return;
            }

            // 3) Grip-driven propulsion (no mid-air steering when all limbs are dangling)
            if (gripCount == 0 && !climbingControl && !inTunnel)
                return;

            float gripFactor = climbingControl
                ? Mathf.Clamp01(0.45f + gripCount * 0.16f)
                : Mathf.Clamp01(gripCount / 4f + (inTunnel ? 0.45f : 0.10f));

            float climbMult = onPole ? PoleClimbFactor : 1.0f;
            float baseSpeed = (aiState == LizardAIState.Hunt || fleeingThreat ? HuntSpeed : PatrolSpeed) * climbMult;
            // Subtle organic stride surges rather than flat hovercraft gliding
            float strideSurge = climbingControl ? 1.0f : (0.76f + 0.42f * Mathf.Abs(Mathf.Sin(walkCycle)));
            float targetSpeed = baseSpeed * gripFactor * strideSurge;

            float accelRate = climbingControl ? 0.24f : (0.14f + 0.04f * gripCount);
            Head.vel = Vector2.Lerp(Head.vel, dir * (targetSpeed * 1.06f), accelRate);
            Body.vel = Vector2.Lerp(Body.vel, dir * targetSpeed, accelRate * 0.85f);

            // Ledge / step hop when path climbs upward
            bool needLedgeHop = smoothWaypoint.y > Body.pos.y + 18f;
            if (needLedgeHop && jumpCooldown == 0 && (Body.contactPoint.y == -1 || climbingControl))
            {
                jumpCooldown = 22;
                Head.vel.y = Mathf.Max(Head.vel.y, 5.8f);
                Body.vel.y = Mathf.Max(Body.vel.y, 4.5f);
            }
        }

        private void ApplyLimbSuspension(BodyChunk chunk, LizardLimb leftLimb, LizardLimb rightLimb, float desiredClearance)
        {
            float supportY = 0f;
            int activeGrips = 0;
            if (leftLimb.mode == LimbMode.Grip) { supportY += leftLimb.gripPos.y; activeGrips++; }
            if (rightLimb.mode == LimbMode.Grip) { supportY += rightLimb.gripPos.y; activeGrips++; }
            if (activeGrips == 0) return;

            supportY /= activeGrips;
            float targetY = supportY + desiredClearance;
            float err = targetY - chunk.pos.y;
            float springForce = Mathf.Clamp(err * 0.22f - chunk.vel.y * 0.14f, -0.6f, 1.8f);
            chunk.vel.y += springForce * (activeGrips * 0.5f);
        }

        private void ApplySpineConstraints(bool climbingControl, bool anyGrounded)
        {
            float s = SpeciesLengthScale;

            Vector2 bodyToHead = Head.pos - Body.pos;
            Vector2 hipsToBody = Body.pos - Hips.pos;
            bool spineKinked = bodyToHead.sqrMagnitude > 0.5f && hipsToBody.sqrMagnitude > 0.5f &&
                               Vector2.Dot(bodyToHead.normalized, hipsToBody.normalized) < 0.20f;

            if (aiState == LizardAIState.JetCharge)
            {
                connHeadBody.distance = 22.0f * s;
                connBodyHips.distance = 22.0f * s;
                connHeadHips.distance = 44.0f * s;
                connHeadHips.elasticity = 0.92f;

                Vector2 headAim = Body.pos + jetDir * (22.0f * s);
                Vector2 hipsAim = Body.pos - jetDir * (22.0f * s);
                Head.vel += (headAim - Head.pos) * 0.45f;
                Hips.vel += (hipsAim - Hips.pos) * 0.45f;
            }
            else if (aiState == LizardAIState.JetLeaping)
            {
                connHeadBody.distance = 22.0f * s;
                connBodyHips.distance = 22.0f * s;
                connHeadHips.distance = 44.0f * s;
                connHeadHips.elasticity = 0.85f;
            }
            else if (aiState == LizardAIState.BiteWindup || aiState == LizardAIState.Hiss)
            {
                connHeadBody.distance = 11.5f * s;
                connBodyHips.distance = 14.5f * s;
                connHeadHips.distance = 18.5f * s;
                connHeadHips.elasticity = 0.65f;
            }
            else if (aiState == LizardAIState.Lunge)
            {
                connHeadBody.distance = 23.0f * s;
                connBodyHips.distance = 21.0f * s;
                connHeadHips.distance = 42.0f * s;
                connHeadHips.elasticity = 0.55f;
            }
            else if (jackknifing)
            {
                connHeadBody.distance = SpeciesSegmentDistance;
                connBodyHips.distance = SpeciesSegmentDistance;
                connHeadHips.distance = 16.0f * s;
                connHeadHips.elasticity = 0.18f;
            }
            else if (stunTimer > 0)
            {
                connHeadBody.distance = SpeciesSegmentDistance;
                connBodyHips.distance = SpeciesSegmentDistance;
                connHeadHips.distance = SpeciesHeadHipsPush;
                connHeadHips.elasticity = 0.04f;
            }
            else if (spineKinked)
            {
                // Self-righting extension when spine folded during ragdoll fall
                connHeadBody.distance = SpeciesSegmentDistance;
                connBodyHips.distance = SpeciesSegmentDistance;
                connHeadHips.distance = SpeciesHeadHipsPush;
                connHeadHips.elasticity = 0.62f;
            }
            else if (isAirborne && !climbingControl)
            {
                connHeadBody.distance = SpeciesSegmentDistance;
                connBodyHips.distance = SpeciesSegmentDistance;
                connHeadHips.distance = SpeciesHeadHipsPush;
                connHeadHips.elasticity = 0.14f;
            }
            else if (landingCompressionTimer > 0)
            {
                connHeadBody.distance = SpeciesSegmentDistance;
                connBodyHips.distance = SpeciesSegmentDistance;
                connHeadHips.distance = SpeciesHeadHipsPush * 0.82f;
                connHeadHips.elasticity = 0.18f;
            }
            else
            {
                // Flexible resting spine (0.28) lets the head pitch and look freely
                connHeadBody.distance = SpeciesSegmentDistance;
                connBodyHips.distance = SpeciesSegmentDistance;
                connHeadHips.distance = SpeciesHeadHipsPush;
                connHeadHips.elasticity = anyGrounded ? 0.28f : 0.22f;
            }

            bool dropThrough = smoothWaypoint.y < Body.pos.y - 12f && grabbedChunk == null && !climbingControl;
            SolveBodyTerrainAndConnections(ignorePlatforms: dropThrough);
        }

        private void ApplyCatSelfRighting(bool anyGrounded, bool climbingControl)
        {
            if (!alive || stunTimer > 0 || aiState == LizardAIState.JetCharge || aiState == LizardAIState.JetLeaping)
                return;

            float scale = SpeciesLengthScale;
            Vector2 bodyToHead = Head.pos - Body.pos;
            Vector2 hipsToBody = Body.pos - Hips.pos;
            float headLen = bodyToHead.magnitude;
            float hipsLen = hipsToBody.magnitude;

            // 1) Spine unfold reflex: if ragdoll physics folded Head onto Hips, extend smoothly like a cat
            if (headLen > 0.5f && hipsLen > 0.5f)
            {
                float spineAlign = Vector2.Dot(bodyToHead / headLen, hipsToBody / hipsLen);
                if (spineAlign < 0.20f && !jackknifing)
                {
                    Vector2 unfoldDir = new Vector2(flipDirection, 0.25f).normalized;
                    Head.vel += unfoldDir * (1.35f * scale);
                    Hips.vel -= unfoldDir * (1.10f * scale);
                    if (anyGrounded)
                        Body.vel.y += 0.55f * scale;
                }
            }

            // 2) Self-righting when airborne or upside-down on landing: adopt physical facing or twist upright
            if (!climbingControl && !jackknifing)
            {
                float dx = Head.pos.x - Hips.pos.x;
                // If landed cleanly facing the opposite direction and not actively turning, match physical body
                if (anyGrounded && Mathf.Abs(dx) > 10f * scale && Mathf.Sign(dx) != flipDirection && Body.vel.sqrMagnitude < 2.0f)
                    flipDirection = dx >= 0f ? 1 : -1;

                // Subtle airborne cat-twist: keep Head slightly pitched forward/upright and Hips ready to land belly-down
                if (isAirborne && Body.vel.y < -1.5f)
                {
                    float desiredHeadY = Body.pos.y + 2.0f * scale;
                    Head.vel.y += Mathf.Clamp((desiredHeadY - Head.pos.y) * 0.04f, -0.35f, 0.45f);
                }
            }
        }

        private void UpdateHeadLookFreedom(bool climbingControl)
        {
            lastHeadLookAngle = headLookAngle;
            Vector2 neckVec = Head.pos - Body.pos;
            float baseAng = neckVec.sqrMagnitude > 0.01f
                ? Mathf.Atan2(neckVec.y, neckVec.x) * Mathf.Rad2Deg
                : (flipDirection >= 0 ? 0f : 180f);

            if (!alive || stunTimer > 0)
            {
                headLookAngle = Mathf.LerpAngle(headLookAngle, baseAng, 0.25f);
                return;
            }

            // Add subtle ambient head scanning when patrolling so the head feels alive & curious
            Vector2 lookPos = lookTarget;
            if (aiState == LizardAIState.Patrol || aiState == LizardAIState.Wait || aiState == LizardAIState.Lurk)
            {
                float scanY = Mathf.Sin(simTickCount * 0.055f + lizardID * 1.3f) * (24f * SpeciesLengthScale);
                float scanX = flipDirection * (36f * SpeciesLengthScale);
                lookPos = Vector2.Lerp(lookPos, Head.pos + new Vector2(scanX, scanY), 0.55f);
            }

            Vector2 toLook = lookPos - Head.pos;
            if (toLook.sqrMagnitude > 4f && aiState != LizardAIState.JetCharge)
            {
                float desiredAng = Mathf.Atan2(toLook.y, toLook.x) * Mathf.Rad2Deg;
                float delta = Mathf.DeltaAngle(baseAng, desiredAng);
                // Wide neck rotation freedom (±115° side/vertical, full range in turns & climbs)
                float maxFlex = (jackknifing || climbingControl) ? 145f : 115f;
                float targetAng = baseAng + Mathf.Clamp(delta, -maxFlex, maxFlex);
                headLookAngle = Mathf.LerpAngle(headLookAngle, targetAng, 0.36f);

                if (!jackknifing && (Body.contactPoint != Vector2Int.zero || climbingControl))
                {
                    Vector2 aimDir = DirDeg(targetAng);
                    Vector2 curDir = neckVec.sqrMagnitude > 0.01f ? neckVec.normalized : aimDir;
                    Head.vel += (aimDir - curDir) * (0.85f * SpeciesLengthScale);
                }
            }
            else
            {
                headLookAngle = Mathf.LerpAngle(headLookAngle, baseAng, 0.30f);
            }
        }

        private void UpdateAxialRoll(bool onVertPole, bool onWall, Vector2 wallNormal, bool onCeiling)
        {
            float speed = Body.vel.magnitude;
            float strideRoll = (!isAirborne && aiState != LizardAIState.Stunned && speed > 0.4f)
                ? Mathf.Sin(walkCycle) * 0.16f
                : 0f;

            if (onVertPole || onWall)
            {
                targetRollAngle = (wallNormal.x < 0f ? -1f : 1f) * Mathf.PI * 0.5f;
            }
            else if (onCeiling)
            {
                targetRollAngle = (flipDirection >= 0 ? Mathf.PI : 0f) + strideRoll;
            }
            else if (jackknifing)
            {
                targetRollAngle = (jackknifeDirY >= 0f ? 1f : -1f) * Mathf.PI * 0.5f;
            }
            else
            {
                // Keep side profile clean on flat ground while showing slight stride bank; reserve full top view for turns/climbs
                float bank = (!isAirborne && speed > 1.0f && aiState != LizardAIState.Stunned)
                    ? Mathf.InverseLerp(1.0f, 5.5f, speed) * 0.42f
                    : 0f;
                float baseSide = flipDirection >= 0 ? 0f : Mathf.PI;
                targetRollAngle = baseSide + (flipDirection >= 0 ? bank : -bank) + strideRoll;
            }

            rollAngle = Mathf.LerpAngle(rollAngle * Mathf.Rad2Deg, targetRollAngle * Mathf.Rad2Deg, 0.18f) * Mathf.Deg2Rad;
        }

        private static Vector2 DirDeg(float deg) =>
            new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

        // ==================== AUTONOMOUS DIAGONAL-GAIT LIMBS ====================

        private int UpdateAutonomousLimbs(bool onPole, bool onVertPole, bool onHorizPole, Vector2 poleAnchor, bool onWall, Vector2 wallNormal, bool onCeiling)
        {
            int gripCount = 0;
            float scale = SpeciesLengthScale;
            bool grounded = Body.contactPoint.y == -1 || Hips.contactPoint.y == -1 || Head.contactPoint.y == -1;
            bool airborne = (!grounded && !onPole && !onWall && !onCeiling) || aiState == LizardAIState.JetLeaping;
            bool stunned = aiState == LizardAIState.Stunned || aiState == LizardAIState.PoppedBalloon;

            float bodySpeed = Body.vel.magnitude;
            float moveX = Mathf.Abs(Body.vel.x) > 0.25f ? Mathf.Sign(Body.vel.x) : flipDirection;
            float moveY = Mathf.Abs(Body.vel.y) > 0.25f ? Mathf.Sign(Body.vel.y) : 1f;
            bool moving = bodySpeed > 0.24f && aiState != LizardAIState.JetCharge && aiState != LizardAIState.Lurk;

            bool allGripping = true;
            int maxGripTime = -1;
            for (int k = 0; k < 4; k++)
            {
                if (limbs[k].mode != LimbMode.Grip) { allGripping = false; break; }
                if (limbs[k].gripTime > maxGripTime) maxGripTime = limbs[k].gripTime;
            }

            float speedT = Mathf.InverseLerp(0.3f, 6.5f, bodySpeed);
            float reachAheadFar = Mathf.Lerp(7.5f, 16.5f, speedT) * scale;
            float reachAheadNear = Mathf.Lerp(3.5f, 8.5f, speedT) * scale;
            float limbStepSpeed = Mathf.Max(3.2f * scale, bodySpeed * 1.75f);
            bool isGreen = species == LizardSpecies.Green;

            Vector2 swingLiftNormal = onCeiling ? Vector2.down : (onWall ? wallNormal : (onVertPole ? new Vector2(-flipDirection, 0f) : Vector2.up));

            for (int i = 0; i < 4; i++)
            {
                LizardLimb limb = limbs[i];
                limb.lastPos = limb.pos;
                limb.landingSquash *= 0.65f;
                BodyChunk anchor = limb.isFront ? Body : Hips;
                Vector2 root = anchor.pos;

                if (stunned || airborne)
                {
                    limb.mode = LimbMode.Dangle;
                    limb.gripTime = 0;
                    limb.vel.y -= room.gravity * 0.58f;
                    limb.vel *= 0.85f;

                    float flail = (!stunned && Body.vel.y < -2.5f)
                        ? Mathf.Sin(simTickCount * 0.42f + i * 1.65f) * (1.2f * scale)
                        : 0f;
                    Vector2 restOff = aiState == LizardAIState.JetLeaping
                        ? (-jetDir * (12f * scale) + new Vector2(0f, limb.sideBias * 4f * scale))
                        : new Vector2((-moveX * 2.5f + limb.sideBias * 3.5f) * scale + flail, -8.5f * scale);

                    limb.vel += ((root + restOff) - limb.pos) * 0.055f;
                    limb.pos += limb.vel;

                    Vector2 d = limb.pos - root;
                    if (d.magnitude > limb.reachLength)
                    {
                        Vector2 clamped = root + d.normalized * limb.reachLength;
                        limb.vel += (clamped - limb.pos) * 0.35f;
                        limb.pos = clamped;
                    }
                    ResolveLimbTerrainCollision(limb);
                    continue;
                }

                int sidePartnerIdx = i ^ 1;
                int frontBackPartnerIdx = i ^ 2;
                bool sidePartnerGripping = limbs[sidePartnerIdx].mode == LimbMode.Grip;
                bool sameSideGripping = limbs[frontBackPartnerIdx].mode == LimbMode.Grip;

                if (limb.mode == LimbMode.Grip)
                {
                    limb.pos = limb.gripPos - swingLiftNormal * (limb.landingSquash * 1.2f * scale);
                    limb.vel = Vector2.zero;
                    limb.gripTime++;
                    gripCount++;

                    float dist = Vector2.Distance(root, limb.gripPos);
                    float passedBehind = (onVertPole || onWall)
                        ? (root.y - limb.gripPos.y) * moveY
                        : (root.x - limb.gripPos.x) * moveX;

                    float trailDist = (isGreen ? 0.90f : 0.82f) * limb.reachLength;
                    float trailAxis = (isGreen ? 8.0f : 6.0f) * scale;

                    bool trailing = dist > trailDist || (moving && passedBehind > trailAxis);
                    bool longestGripper = allGripping && moving && limb.gripTime == maxGripTime && limb.gripTime >= (isGreen ? 9 : 4);
                    bool emergencyStretch = dist > limb.reachLength * 1.04f;
                    bool gaitReady = sidePartnerGripping && (sameSideGripping || speedT > 0.45f);

                    if (emergencyStretch || (moving && gaitReady && (trailing || longestGripper)) ||
                        (!moving && dist > limb.reachLength * 0.84f && sidePartnerGripping))
                    {
                        float lead = moving ? reachAheadFar : (flipDirection * (limb.isFront ? 4.5f : -4.5f) * scale);
                        limb.stepStartPos = limb.pos;
                        limb.gripPos = FindFootHold(root, lead, limb.sideBias, onPole, onVertPole, poleAnchor, onWall, wallNormal, onCeiling, strictlyInReach: true, limb.reachLength);
                        limb.swingProgress = 0f;
                        limb.mode = LimbMode.Reaching;
                        limb.gripTime = 0;
                        limb.outOfReachFrames = 0;
                    }
                }
                else if (limb.mode == LimbMode.Reaching || limb.mode == LimbMode.CatchingUp)
                {
                    if (Vector2.Distance(limb.gripPos, root) > limb.reachLength)
                    {
                        limb.outOfReachFrames++;
                        if (limb.outOfReachFrames >= 8)
                        {
                            float lead = moving ? reachAheadNear : (flipDirection * (limb.isFront ? 3.0f : -3.0f) * scale);
                            limb.gripPos = FindFootHold(root, lead, limb.sideBias, onPole, onVertPole, poleAnchor, onWall, wallNormal, onCeiling, strictlyInReach: true, limb.reachLength);
                            limb.outOfReachFrames = 0;
                        }
                    }
                    else
                    {
                        limb.outOfReachFrames = 0;
                    }

                    // Single fluid parabolic arc from old foothold directly to new foothold
                    float totalStepDist = Mathf.Max(2.5f * scale, Vector2.Distance(limb.stepStartPos, limb.gripPos));
                    float stepAdvance = limbStepSpeed / totalStepDist;
                    limb.swingProgress = Mathf.Clamp01(limb.swingProgress + stepAdvance);

                    float eased = limb.swingProgress * limb.swingProgress * (3f - 2f * limb.swingProgress);
                    float arcHeight = Mathf.Sin(limb.swingProgress * Mathf.PI) * Mathf.Clamp(totalStepDist * 0.34f, 2.0f * scale, 7.0f * scale);
                    Vector2 arcPos = Vector2.Lerp(limb.stepStartPos, limb.gripPos, eased) + swingLiftNormal * arcHeight;

                    if (!onVertPole && !onWall && !onCeiling)
                        arcPos.y = Mathf.Min(arcPos.y, root.y - 1.5f * scale);

                    limb.pos = arcPos;

                    if (limb.swingProgress >= 1f || Vector2.Distance(limb.pos, limb.gripPos) <= limbStepSpeed * 0.6f)
                    {
                        limb.pos = limb.gripPos;
                        limb.mode = LimbMode.Grip;
                        limb.gripTime = 0;
                        limb.landingSquash = 1.0f;
                        gripCount++;

                        if (moving && stepImpulseCooldown == 0)
                        {
                            stepImpulseCooldown = 2;
                            anchor.vel += swingLiftNormal * (0.22f * scale) + new Vector2(moveX * 0.18f * scale, 0f);
                        }
                    }
                }
                else
                {
                    float lead = (flipDirection * (limb.isFront ? 5.0f : -5.0f) + ((i == 0 || i == 3) ? 3.0f : -3.0f)) * scale;
                    Vector2 target = FindFootHold(root, lead, limb.sideBias, onPole, onVertPole, poleAnchor, onWall, wallNormal, onCeiling, strictlyInReach: true, limb.reachLength);
                    limb.pos = target;
                    limb.gripPos = target;
                    limb.stepStartPos = target;
                    limb.mode = LimbMode.Grip;
                    limb.gripTime = (i == 0 || i == 3) ? 2 : 0;
                    gripCount++;
                }
            }

            return gripCount;
        }

        private void ResolveLimbTerrainCollision(LizardLimb limb)
        {
            if (limb == null || room == null) return;
            Vector2Int tilePos = room.WorldToTile(limb.pos);
            if (!room.InBounds(tilePos.x, tilePos.y)) return;

            Tile tile = room.GetTile(tilePos.x, tilePos.y);
            float tileSize = RWRoom.TileSize;
            float x0 = tilePos.x * tileSize;
            float y0 = tilePos.y * tileSize;
            float x1 = x0 + tileSize;
            float y1 = y0 + tileSize;

            if (tile.type == TileType.Solid)
            {
                float left = limb.pos.x - x0;
                float right = x1 - limb.pos.x;
                float bottom = limb.pos.y - y0;
                float top = y1 - limb.pos.y;
                float nearest = Mathf.Min(left, Mathf.Min(right, Mathf.Min(bottom, top)));
                if (nearest == left) { limb.pos.x = x0 - 0.5f; if (limb.vel.x > 0f) limb.vel.x = 0f; }
                else if (nearest == right) { limb.pos.x = x1 + 0.5f; if (limb.vel.x < 0f) limb.vel.x = 0f; }
                else if (nearest == bottom) { limb.pos.y = y0 - 0.5f; if (limb.vel.y > 0f) limb.vel.y = 0f; }
                else { limb.pos.y = y1 + 0.5f; if (limb.vel.y < 0f) limb.vel.y = 0f; }
            }
            else if (tile.type == TileType.SlopeUpRight || tile.type == TileType.SlopeUpLeft)
            {
                float surfaceY = tile.type == TileType.SlopeUpRight
                    ? y0 + (limb.pos.x - x0)
                    : y0 + (x1 - limb.pos.x);
                if (limb.pos.y < surfaceY)
                {
                    limb.pos.y = surfaceY + 0.5f;
                    if (limb.vel.y < 0f) limb.vel.y = 0f;
                }
            }
        }

        private Vector2 FindFootHold(Vector2 root, float strideLead, float sideBias, bool onPole, bool onVertPole, Vector2 poleAnchor, bool onWall, Vector2 wallNormal, bool onCeiling, bool strictlyInReach, float maxReach)
        {
            float scale = SpeciesLengthScale;
            Vector2 candidate;

            if (onPole)
            {
                if (onVertPole)
                {
                    float dirY = Mathf.Abs(Body.vel.y) > 0.1f ? Mathf.Sign(Body.vel.y) : 1f;
                    candidate = new Vector2(poleAnchor.x + sideBias * 2.2f * scale, root.y + dirY * Mathf.Clamp(Mathf.Abs(strideLead), 5f * scale, 13f * scale));
                }
                else
                {
                    candidate = new Vector2(root.x + strideLead, poleAnchor.y - 1.5f * scale);
                }
            }
            else if (onCeiling)
            {
                float probeX = root.x + strideLead + sideBias * 2.0f * scale;
                Vector2Int rt = room.WorldToTile(root);
                int tx = room.WorldToTile(new Vector2(probeX, root.y)).x;
                if (room.IsSolidLike(tx, rt.y + 1))
                    candidate = new Vector2(probeX, (rt.y + 1) * RWRoom.TileSize - 0.5f);
                else if (room.IsSolidLike(rt.x, rt.y + 1))
                    candidate = new Vector2(root.x + sideBias * 2.0f * scale, (rt.y + 1) * RWRoom.TileSize - 0.5f);
                else
                    candidate = root + new Vector2(strideLead * 0.4f, 6.0f * scale);
            }
            else if (onWall)
            {
                float dirY = Mathf.Abs(Body.vel.y) > 0.1f ? Mathf.Sign(Body.vel.y) : 1f;
                float probeY = root.y + dirY * Mathf.Abs(strideLead) + sideBias * 2.0f * scale;
                Vector2Int rt = room.WorldToTile(root);
                int ty = room.WorldToTile(new Vector2(root.x, probeY)).y;
                int wallStep = wallNormal.x > 0f ? -1 : 1;
                int wallTileX = rt.x + wallStep;

                if (room.IsSolidLike(wallTileX, ty))
                {
                    float wallFaceX = wallStep > 0 ? wallTileX * RWRoom.TileSize - 0.5f : (wallTileX + 1) * RWRoom.TileSize + 0.5f;
                    candidate = new Vector2(wallFaceX, probeY);
                }
                else if (room.IsSolidLike(wallTileX, rt.y))
                {
                    float wallFaceX = wallStep > 0 ? wallTileX * RWRoom.TileSize - 0.5f : (wallTileX + 1) * RWRoom.TileSize + 0.5f;
                    candidate = new Vector2(wallFaceX, root.y + sideBias * 2.0f * scale);
                }
                else
                {
                    candidate = root + new Vector2(-wallNormal.x * 8f * scale, dirY * Mathf.Abs(strideLead));
                }
            }
            else
            {
                float probeX = root.x + strideLead + sideBias * 2.0f * scale;
                Vector2Int rt = room.WorldToTile(root);
                int tx = room.WorldToTile(new Vector2(probeX, root.y)).x;

                if (TryFindSurfaceY(tx, rt.y, probeX, out float surfY))
                    candidate = new Vector2(probeX, surfY);
                else if (TryFindSurfaceY(rt.x, rt.y, root.x + sideBias * 2.0f * scale, out surfY))
                    candidate = new Vector2(root.x + sideBias * 2.0f * scale, surfY);
                else
                    candidate = root + new Vector2(strideLead * 0.5f, -9.0f * scale);
            }

            if (strictlyInReach)
            {
                Vector2 diff = candidate - root;
                if (diff.magnitude > maxReach * 0.90f)
                    candidate = root + diff.normalized * (maxReach * 0.90f);
            }
            return candidate;
        }

        private bool TryFindSurfaceY(int tx, int startTy, float worldX, out float surfaceY)
        {
            for (int ty = startTy; ty >= startTy - 2; ty--)
            {
                if (!room.InBounds(tx, ty)) continue;
                Tile t = room.GetTile(tx, ty);
                bool walkableSurface = room.IsSolidLike(tx, ty) || t.type == TileType.Platform;
                if (!walkableSurface || room.IsSolidLike(tx, ty + 1)) continue;

                float x0 = tx * RWRoom.TileSize;
                float y0 = ty * RWRoom.TileSize;
                float localX = Mathf.Clamp(worldX - x0, 0f, RWRoom.TileSize);

                if (t.type == TileType.SlopeUpRight)
                    surfaceY = y0 + localX + 0.5f;
                else if (t.type == TileType.SlopeUpLeft)
                    surfaceY = y0 + (RWRoom.TileSize - localX) + 0.5f;
                else
                    surfaceY = (ty + 1) * RWRoom.TileSize + 0.5f;

                return true;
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
                return;
            }
            if (aiState == LizardAIState.Stunned)
                aiState = LizardAIState.Patrol;

            if (aiState == LizardAIState.PoppedBalloon)
            {
                if (poppedBalloonTimer > 0) poppedBalloonTimer--;
                else aiState = LizardAIState.Patrol;
                return;
            }

            if (grabbedChunk != null)
            {
                aiState = LizardAIState.Patrol;
                fleeingThreat = false;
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

            // Fear / threat check (Vultures, DLLs, or critical injury with low bravery)
            fleeingThreat = CheckThreatRetreat(vulture, dll, out Vector2 retreatFrom);
            if (fleeingThreat)
            {
                aiState = LizardAIState.Patrol;
                targetGoal = denPos;
                lookTarget = retreatFrom;
                jawOpen = Mathf.Lerp(jawOpen, 0.45f, 0.2f);
                aggressionFlare = Mathf.Lerp(aggressionFlare, 0.6f, 0.1f);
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
                    if (distToTarget < triggerRadius && biteCooldown == 0 && room.HasLineOfSight(Head.pos, targetWorldPos))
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

        private bool CheckThreatRetreat(Vulture vulture, DaddyLongLegs dll, out Vector2 threatPos)
        {
            threatPos = Body.pos;
            float fleeThreshold = 0.35f + (1f - personality.bravery) * 0.45f;

            if (vulture != null && vulture.alive && !vulture.consumed && vulture.MainChunk != null)
            {
                float d = Vector2.Distance(Head.pos, vulture.MainChunk.pos);
                if (d < 420f && personality.bravery < 0.85f && room.HasLineOfSight(Head.pos, vulture.MainChunk.pos))
                {
                    threatPos = vulture.MainChunk.pos;
                    return true;
                }
            }

            if (dll != null && dll.alive && !dll.consumed && dll.MainCore != null)
            {
                float d = Vector2.Distance(Head.pos, dll.MainCore.pos);
                if (d < 340f && HealthFraction < fleeThreshold && room.HasLineOfSight(Head.pos, dll.MainCore.pos))
                {
                    threatPos = dll.MainCore.pos;
                    return true;
                }
            }

            if (HealthFraction < 0.25f && personality.bravery < 0.65f && lastAttacker != null && retaliationTimer > 0 && lastAttacker.MainChunk != null)
            {
                threatPos = lastAttacker.MainChunk.pos;
                return true;
            }
            return false;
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
                    // Sub-step tongue against solid tiles so tongues cannot pierce walls
                    Vector2 prev = tonguePos;
                    Vector2 next = prev + tongueVel;
                    bool hitWall = !room.HasLineOfSight(prev, next);
                    if (hitWall)
                    {
                        tongueTimer = 6;
                    }
                    else
                    {
                        tonguePos = next;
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
                if (!room.HasLineOfSight(mouth, tongueTargetChunk.pos))
                {
                    tongueLatched = false;
                    tongueTimer = 6;
                    return;
                }

                tonguePos = tongueTargetChunk.pos;
                Vector2 line = mouth - tongueTargetChunk.pos;
                float dist = line.magnitude;

                if (dist > 0.01f)
                {
                    Vector2 pullDir = line / dist;
                    float force = Mathf.Clamp(dist * 0.08f, 1.4f, 4.8f);
                    float invTargetMass = 1f / Mathf.Max(0.25f, tongueTargetChunk.mass);
                    float invHeadMass = 1f / Mathf.Max(0.25f, Head.mass);
                    float norm = invTargetMass + invHeadMass;

                    tongueTargetChunk.vel += pullDir * (force * (invTargetMass / norm) * 1.45f);
                    Head.vel -= pullDir * (force * (invHeadMass / norm) * 0.85f);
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

            if (player != null && player.alive && escapeCooldown == 0 && CanAttackTarget(player) && !player.consumedByHazard && (dll == null || !dll.consumedPlayer))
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

            if (IsTerritorial && allLizards != null)
            {
                for (int i = 0; i < allLizards.Count; i++)
                {
                    Lizard other = allLizards[i];
                    if (other == null || other == this || !other.alive || other.consumed || !CanAttackTarget(other)) continue;
                    if (other.species == species && personality.dominance < 0.65f) continue;

                    Vector2 toO = other.Body.pos - Head.pos;
                    float dist = toO.magnitude;
                    float stealthRange = 340f * (1f - other.camoAmount * 0.82f);
                    if (dist < stealthRange && room.HasLineOfSight(Head.pos, other.Body.pos))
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
            int cx = Body.contactPoint.x != 0 ? Body.contactPoint.x
                   : (Head.contactPoint.x != 0 ? Head.contactPoint.x : Hips.contactPoint.x);
            if (cx != 0)
            {
                wallNormal = new Vector2(-cx, 0f);
                return true;
            }
            return false;
        }

        private bool IsOnClimbableCeiling()
        {
            return CanClimbCeilings && (Body.contactPoint.y == 1 || Head.contactPoint.y == 1 || Hips.contactPoint.y == 1);
        }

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
            if (CanClimbCeilings && room.IsSolidLike(x, y + 1)) return true;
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
            bfsHeap[tail++] = origin;

            while (head < tail)
            {
                Vector2Int cur = bfsHeap[head++];
                int curDist = bfsDist[cur.x, cur.y];
                if (IsDryFloorTile(cur.x, cur.y, waterTileY)) candidates.Add(cur);
                if (curDist >= 26) continue;

                for (int i = 0; i < BfsDirs.Length; i++)
                {
                    Vector2Int d = BfsDirs[i];
                    Vector2Int nb = cur + d;
                    if (!room.InBounds(nb.x, nb.y) || bfsVisited[nb.x, nb.y] == bfsSearchId) continue;
                    if (room.IsSolidLike(nb.x, nb.y)) continue;
                    if (d.x != 0 && d.y != 0 && (room.IsSolidLike(cur.x + d.x, cur.y) || room.IsSolidLike(cur.x, cur.y + d.y))) continue;
                    if (room.hasWater && nb.y < waterTileY) continue;

                    bool nbWalkable = IsWalkableTile(nb.x, nb.y);
                    bool curWalkable = IsWalkableTile(cur.x, cur.y);
                    Tile nbTile = room.GetTile(nb.x, nb.y);
                    bool nbPole = CanClimbPoles && (nbTile.verticalPole || nbTile.horizontalPole);

                    bool canMove = nb.y > cur.y ? (nbPole || (nbWalkable && curWalkable)) : (nbWalkable || nbPole);
                    if (!canMove) continue;

                    bfsVisited[nb.x, nb.y] = bfsSearchId;
                    bfsDist[nb.x, nb.y] = curDist + 1;
                    bfsHeap[tail++] = nb;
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

        protected void NextBfsSearchId()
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
            if (grabbedCreature != null && grabbedCreature.grabbedBy == this)
                grabbedCreature.grabbedBy = null;
            grabbedCreature = null;
            grabbedChunk = null;
            grabbedLizard = null;
            grabHoldTimer = 0;
            tongueActive = false;
            tongueLatched = false;
            tongueTargetChunk = null;
        }

        public virtual void Unregister() => Consume();

        public override void ReleaseAllGrabs() => ReleaseGrab();

        protected override void OnDeath(RWCreature killer)
        {
            aiState = LizardAIState.Stunned;
            excitement = 0f;
            ReleaseGrab();
            for (int i = 0; i < limbs.Length; i++) limbs[i].mode = LimbMode.Dangle;
        }

        protected virtual int GetTileTraversalPenalty(int tx, int ty) => 0;

        // ==================== O(V log V) DIJKSTRA PATHFINDING ====================

        private void HeapPush(Vector2Int node, ref int heapCount)
        {
            int idx = heapCount++;
            bfsHeap[idx] = node;
            bfsHeapIndex[node.x, node.y] = idx;
            HeapSiftUp(idx);
        }

        private Vector2Int HeapPop(ref int heapCount)
        {
            Vector2Int top = bfsHeap[0];
            bfsHeapIndex[top.x, top.y] = -1;
            heapCount--;
            if (heapCount > 0)
            {
                Vector2Int last = bfsHeap[heapCount];
                bfsHeap[0] = last;
                bfsHeapIndex[last.x, last.y] = 0;
                HeapSiftDown(0, heapCount);
            }
            return top;
        }

        private void HeapSiftUp(int idx)
        {
            Vector2Int node = bfsHeap[idx];
            int dist = bfsDist[node.x, node.y];
            while (idx > 0)
            {
                int parent = (idx - 1) >> 1;
                Vector2Int pNode = bfsHeap[parent];
                if (dist >= bfsDist[pNode.x, pNode.y]) break;
                bfsHeap[idx] = pNode;
                bfsHeapIndex[pNode.x, pNode.y] = idx;
                idx = parent;
            }
            bfsHeap[idx] = node;
            bfsHeapIndex[node.x, node.y] = idx;
        }

        private void HeapSiftDown(int idx, int heapCount)
        {
            Vector2Int node = bfsHeap[idx];
            int dist = bfsDist[node.x, node.y];
            while (true)
            {
                int left = (idx << 1) + 1;
                if (left >= heapCount) break;
                int right = left + 1;
                int smallest = left;
                if (right < heapCount && bfsDist[bfsHeap[right].x, bfsHeap[right].y] < bfsDist[bfsHeap[left].x, bfsHeap[left].y])
                    smallest = right;

                Vector2Int sNode = bfsHeap[smallest];
                if (dist <= bfsDist[sNode.x, sNode.y]) break;

                bfsHeap[idx] = sNode;
                bfsHeapIndex[sNode.x, sNode.y] = idx;
                idx = smallest;
            }
            bfsHeap[idx] = node;
            bfsHeapIndex[node.x, node.y] = idx;
        }

        protected bool RunDijkstra(
            Vector2Int start,
            Vector2Int goal,
            int[,] extraPenalty,
            int[,] extraPenaltyStamp,
            int extraPenaltyId,
            out Vector2Int firstStep,
            out int startCost)
        {
            firstStep = goal;
            startCost = int.MaxValue;

            if (start == goal)
            {
                startCost = 0;
                return true;
            }

            NextBfsSearchId();
            int heapCount = 0;
            bfsVisited[goal.x, goal.y] = bfsSearchId;
            bfsDist[goal.x, goal.y] = 0;
            bfsNext[goal.x, goal.y] = goal;
            HeapPush(goal, ref heapCount);

            int waterTileY = room.hasWater ? Mathf.FloorToInt(room.waterLevel / RWRoom.TileSize) : -1;

            while (heapCount > 0)
            {
                Vector2Int cur = HeapPop(ref heapCount);
                if (cur == start) break;

                int curD = bfsDist[cur.x, cur.y];
                bool curWalkable = IsWalkableTile(cur.x, cur.y);
                Tile curTile = room.GetTile(cur.x, cur.y);
                bool curPole = CanClimbPoles && (curTile.verticalPole || curTile.horizontalPole);

                for (int i = 0; i < BfsDirs.Length; i++)
                {
                    Vector2Int d = BfsDirs[i];
                    Vector2Int nb = cur + d;
                    if (!room.InBounds(nb.x, nb.y)) continue;
                    if (room.IsSolidLike(nb.x, nb.y)) continue;

                    if (d.x != 0 && d.y != 0)
                    {
                        if (room.IsSolidLike(cur.x + d.x, cur.y) || room.IsSolidLike(cur.x, cur.y + d.y))
                            continue;
                    }

                    bool nbWalkable = IsWalkableTile(nb.x, nb.y);
                    Tile nbTile = room.GetTile(nb.x, nb.y);
                    bool nbPole = CanClimbPoles && (nbTile.verticalPole || nbTile.horizontalPole);

                    if (cur.y > nb.y)
                    {
                        bool climbUpAllowed = (nbPole && (curPole || curWalkable)) || (nbWalkable && curWalkable);
                        if (!climbUpAllowed) continue;
                    }
                    else if (cur.y == nb.y)
                    {
                        if (!(nbWalkable || curWalkable || nbPole)) continue;
                    }
                    else
                    {
                        if (d.x != 0 && !(nbWalkable && (curWalkable || curPole))) continue;
                        if (d.x == 0 && !(nbWalkable || curWalkable || nbPole))
                        {
                            if (!room.IsSolidLike(cur.x, cur.y - 1) && !room.IsSolidLike(cur.x, cur.y - 2) &&
                                !room.IsSolidLike(cur.x, cur.y - 3) && !curPole)
                                continue;
                        }
                    }

                    int moveCost = (d.x != 0 && d.y != 0) ? 14 : 10;
                    int waterCost = (room.hasWater && nb.y <= waterTileY &&
                                     !(room.theme == RoomTheme.ConnectedWorld && nb.y < 66)) ? 35 : 0;
                    int routeExtra = (extraPenalty != null && extraPenaltyStamp[nb.x, nb.y] == extraPenaltyId)
                        ? extraPenalty[nb.x, nb.y]
                        : 0;
                    int nextD = curD + moveCost + waterCost + routeExtra + GetTileTraversalPenalty(nb.x, nb.y) * 10;

                    if (bfsVisited[nb.x, nb.y] != bfsSearchId)
                    {
                        bfsVisited[nb.x, nb.y] = bfsSearchId;
                        bfsDist[nb.x, nb.y] = nextD;
                        bfsNext[nb.x, nb.y] = cur;
                        HeapPush(nb, ref heapCount);
                    }
                    else if (nextD < bfsDist[nb.x, nb.y])
                    {
                        bfsDist[nb.x, nb.y] = nextD;
                        bfsNext[nb.x, nb.y] = cur;
                        int existingIdx = bfsHeapIndex[nb.x, nb.y];
                        if (existingIdx >= 0 && existingIdx < heapCount)
                            HeapSiftUp(existingIdx);
                    }
                }
            }

            if (bfsVisited[start.x, start.y] == bfsSearchId)
            {
                firstStep = bfsNext[start.x, start.y];
                startCost = bfsDist[start.x, start.y];
                return true;
            }

            return false;
        }

        protected virtual Vector2 ComputeNextWaypoint(Vector2 startWorld, Vector2 goalWorld, out bool foundPath)
        {
            Vector2Int start = room.WorldToTile(startWorld);
            Vector2Int goal = room.WorldToTile(goalWorld);

            start.x = Mathf.Clamp(start.x, 1, room.width - 2);
            start.y = Mathf.Clamp(start.y, 1, room.height - 2);
            goal.x = Mathf.Clamp(goal.x, 1, room.width - 2);
            goal.y = Mathf.Clamp(goal.y, 1, room.height - 2);

            if (start == goal) { foundPath = true; return goalWorld; }

            if (RunDijkstra(start, goal, null, null, 0, out Vector2Int stepTile, out _))
            {
                foundPath = true;
                return room.TileToWorldCenter(stepTile.x, stepTile.y);
            }

            foundPath = false;
            return goalWorld;
        }

    }

    // ==================== DERIVED SPECIES SUBCLASSES ====================

    public class GreenLizard : Lizard
    {
        public GreenLizard(RWRoom room, Vector2 spawnPos, int patrolOffset = 0)
            : base(room, spawnPos, LizardSpecies.Green, patrolOffset) { }

        public override float MaxHealth => 6.5f;
        public override float SpeciesMassScale => 7.5f / 2.1f;
        public override float BodyRadiusScale => 1.24f;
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

        public override bool TryHitByRock(RWRock rock, float baseDamage = 0.35f, int headStun = 22, int bodyStun = 42, RWCreature thrower = null)
        {
            bool hit = base.TryHitByRock(rock, baseDamage, headStun, bodyStun, thrower);
            if (hit) stunTimer = Mathf.Min(stunTimer, lastHitWasArmor ? 14 : 34);
            return hit;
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
                headAttachment = HeadAttachmentType.SCurvePointed,
                headFinCount = 4,
                headFinMinLen = 11.0f,
                headFinMaxLen = 19.0f,
                headFinWidthRatio = 0.24f,
                headFinStartDeg = 206f,
                headFinEndDeg = 152f,
                dorsalAttachment = DorsalAttachmentType.SCurvePointed,
                dorsalRows = 2,
                dorsalPerRow = 6,
                dorsalBaseLen = 9.2f,
                dorsalWidthRatio = 0.26f,
                dorsalCurveRatio = 0.36f,
                tailAttachment = TailAttachmentType.SCurvePointed,
                tailFinLengths = new[] { 15.0f, 18.5f, 12.0f },
                tailFinCurvatures = new[] { 0.34f, 0.38f, 0.32f },
                hasTailTipFin = true,
                tailTipFinLength = 14.0f
            };
        }
    }

    public class YellowLizard : Lizard
    {
        private const int MaxAlternativePaths = 12;

        private int[,] routePenalty;
        private int[,] routePenaltyStamp;
        private int routePenaltyId;
        private Vector2Int[] tracePathBuffer;

        private readonly Vector2Int[] altFirstSteps = new Vector2Int[MaxAlternativePaths];
        private readonly Vector2Int[] altAnchors = new Vector2Int[MaxAlternativePaths];
        private readonly int[] altCosts = new int[MaxAlternativePaths];
        private readonly float[] altWeights = new float[MaxAlternativePaths];

        public Vector2Int committedAnchorTile;
        public bool hasCommittedAnchor;
        private int routeCommitTimer;
        private Vector2Int lastRoutedGoalTile;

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
            hasCommittedAnchor = false;
            routeCommitTimer = 0;
            lastRoutedGoalTile = Vector2Int.zero;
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

        public static void UpdateYellowPackAlpha()
        {
            Lizard bestAlpha = null;
            float bestDom = -1f;
            for (int i = AllYellowLizards.Count - 1; i >= 0; i--)
            {
                Lizard y = AllYellowLizards[i];
                if (y == null || y.consumed || !y.alive)
                {
                    AllYellowLizards.RemoveAt(i);
                    continue;
                }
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
                if (y != null && y.alive && !y.consumed && y.isPackAlpha) return true;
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
                        if (mate != null && mate.alive && !mate.consumed && mate.room == room)
                            mate.antennaeAlertTimer = 28;
                    }
                }
                return true;
            }

            if (alphaAlive && SharedYellowPackAlertTimer > 0 && escapeCooldown == 0)
            {
                if (player != null && player.alive && !player.consumedByHazard &&
                    Vector2.Distance(player.Head.pos, SharedYellowPackTarget) < 180f)
                {
                    bestChunk = player.Head;
                }
                else
                {
                    investigatePos = SharedYellowPackTarget;
                    investigateTimer = Mathf.Max(investigateTimer, 120);
                    aiState = LizardAIState.Investigate;
                    targetGoal = SharedYellowPackTarget;
                }
                antennaeAlertTimer = Mathf.Max(antennaeAlertTimer, 14);
                return bestChunk != null;
            }

            return false;
        }

        protected override int GetTileTraversalPenalty(int tx, int ty)
        {
            if (isPackAlpha) return 0;
            int penalty = 0;
            Vector2 tilePos = room.TileToWorldCenter(tx, ty);
            for (int i = 0; i < AllYellowLizards.Count; i++)
            {
                Lizard mate = AllYellowLizards[i];
                if (mate == null || mate == this || !mate.alive || mate.consumed || mate.room != room) continue;
                float dSq = (mate.Body.pos - tilePos).sqrMagnitude;
                if (dSq < 60f * 60f)
                    penalty += 10;
            }
            return penalty;
        }

        private void EnsureRouteScratch()
        {
            if (routePenalty != null && routePenalty.GetLength(0) == room.width && routePenalty.GetLength(1) == room.height)
                return;

            routePenalty = new int[room.width, room.height];
            routePenaltyStamp = new int[room.width, room.height];
            tracePathBuffer = new Vector2Int[room.width * room.height];
        }

        private void AddPenaltyTile(int tx, int ty, int amount)
        {
            if (!room.InBounds(tx, ty)) return;
            if (routePenaltyStamp[tx, ty] != routePenaltyId)
            {
                routePenaltyStamp[tx, ty] = routePenaltyId;
                routePenalty[tx, ty] = amount;
            }
            else
            {
                routePenalty[tx, ty] += amount;
            }
        }

        private int CountActivePackInRoom()
        {
            int count = 0;
            for (int i = 0; i < AllYellowLizards.Count; i++)
            {
                Lizard mate = AllYellowLizards[i];
                if (mate != null && mate.alive && !mate.consumed && mate.room == room)
                    count++;
            }
            return Mathf.Max(1, count);
        }

        protected override Vector2 ComputeNextWaypoint(Vector2 startWorld, Vector2 goalWorld, out bool foundPath)
        {
            bool packCombatRouting = (aiState == LizardAIState.Hunt || aiState == LizardAIState.Investigate);
            if (!packCombatRouting)
            {
                hasCommittedAnchor = false;
                return base.ComputeNextWaypoint(startWorld, goalWorld, out foundPath);
            }

            Vector2Int start = room.WorldToTile(startWorld);
            Vector2Int goal = room.WorldToTile(goalWorld);
            start.x = Mathf.Clamp(start.x, 1, room.width - 2);
            start.y = Mathf.Clamp(start.y, 1, room.height - 2);
            goal.x = Mathf.Clamp(goal.x, 1, room.width - 2);
            goal.y = Mathf.Clamp(goal.y, 1, room.height - 2);

            int tileDistToGoal = Mathf.Abs(goal.x - start.x) + Mathf.Abs(goal.y - start.y);
            if (tileDistToGoal <= 4)
            {
                hasCommittedAnchor = false;
                return base.ComputeNextWaypoint(startWorld, goalWorld, out foundPath);
            }

            // Re-evaluate K alternative paths only when no anchor is committed, expired, reached, or goal shifted far
            if (routeCommitTimer > 0) routeCommitTimer--;
            bool reachedAnchor = hasCommittedAnchor &&
                (Mathf.Abs(committedAnchorTile.x - start.x) + Mathf.Abs(committedAnchorTile.y - start.y) <= 2);
            bool goalShiftedFar = (Mathf.Abs(goal.x - lastRoutedGoalTile.x) + Mathf.Abs(goal.y - lastRoutedGoalTile.y)) > 6;

            if (hasCommittedAnchor && !reachedAnchor && !goalShiftedFar && routeCommitTimer > 0)
            {
                Vector2 anchorWorld = room.TileToWorldCenter(committedAnchorTile.x, committedAnchorTile.y);
                return base.ComputeNextWaypoint(startWorld, anchorWorld, out foundPath);
            }

            // Build up to K = (active Yellow Lizards + 1) distinct alternative paths
            EnsureRouteScratch();
            routePenaltyId++;
            if (routePenaltyId >= int.MaxValue - 1)
            {
                System.Array.Clear(routePenaltyStamp, 0, routePenaltyStamp.Length);
                routePenaltyId = 1;
            }

            int targetK = Mathf.Clamp(CountActivePackInRoom() + 1, 2, MaxAlternativePaths);
            int foundCount = 0;

            for (int k = 0; k < targetK; k++)
            {
                if (!RunDijkstra(start, goal, routePenalty, routePenaltyStamp, routePenaltyId, out Vector2Int firstStep, out int pathCost))
                    break;

                // Trace forward path start -> goal through bfsNext
                int len = 0;
                Vector2Int cur = start;
                int maxLen = tracePathBuffer.Length;
                while (cur != goal && len < maxLen)
                {
                    tracePathBuffer[len++] = cur;
                    Vector2Int nxt = bfsNext[cur.x, cur.y];
                    if (nxt == cur) break;
                    cur = nxt;
                }
                if (len < maxLen) tracePathBuffer[len++] = goal;

                Vector2Int anchor = len >= 4
                    ? tracePathBuffer[Mathf.Clamp(Mathf.RoundToInt(len * 0.45f), 1, len - 2)]
                    : firstStep;

                // Keep only genuinely distinct routes (different first step or distinct mid-route anchor)
                bool duplicate = false;
                for (int prev = 0; prev < foundCount; prev++)
                {
                    if (altFirstSteps[prev] == firstStep &&
                        Mathf.Abs(altAnchors[prev].x - anchor.x) + Mathf.Abs(altAnchors[prev].y - anchor.y) <= 2)
                    {
                        duplicate = true;
                        break;
                    }
                }

                if (!duplicate)
                {
                    altFirstSteps[foundCount] = firstStep;
                    altAnchors[foundCount] = anchor;
                    altCosts[foundCount] = Mathf.Max(1, pathCost);
                    foundCount++;
                }

                // Heavily penalize this route's interior + 1-tile halo so the next pass takes a different corridor/bridge
                int startPad = Mathf.Min(2, len - 1);
                int endPad = Mathf.Max(startPad, len - 2);
                for (int p = startPad; p < endPad; p++)
                {
                    Vector2Int pt = tracePathBuffer[p];
                    AddPenaltyTile(pt.x, pt.y, 260);
                    AddPenaltyTile(pt.x + 1, pt.y, 120);
                    AddPenaltyTile(pt.x - 1, pt.y, 120);
                    AddPenaltyTile(pt.x, pt.y + 1, 120);
                    AddPenaltyTile(pt.x, pt.y - 1, 120);
                }
            }

            if (foundCount == 0)
            {
                hasCommittedAnchor = false;
                return base.ComputeNextWaypoint(startWorld, goalWorld, out foundPath);
            }

            // Probabilistically choose one of the K routes (allowing even much longer detours, while spreading packmates)
            int bestBaseCost = altCosts[0];
            float totalWeight = 0f;
            for (int k = 0; k < foundCount; k++)
            {
                float ratio = (float)altCosts[k] / Mathf.Max(1, bestBaseCost);
                // Gentle cost falloff so much longer alternative routes remain viable
                float w = 1f / (1f + 0.15f * Mathf.Max(0f, ratio - 1f));

                // Soft pack de-confliction: reduce weight if another Yellow Lizard already picked a nearby anchor
                for (int m = 0; m < AllYellowLizards.Count; m++)
                {
                    YellowLizard mate = AllYellowLizards[m] as YellowLizard;
                    if (mate == null || mate == this || !mate.alive || mate.consumed || !mate.hasCommittedAnchor) continue;
                    int anchorDist = Mathf.Abs(mate.committedAnchorTile.x - altAnchors[k].x) +
                                     Mathf.Abs(mate.committedAnchorTile.y - altAnchors[k].y);
                    if (anchorDist <= 4)
                        w *= 0.32f;
                }

                altWeights[k] = Mathf.Max(0.05f, w);
                totalWeight += altWeights[k];
            }

            float roll = Random.Range(0f, totalWeight);
            int chosen = foundCount - 1;
            float accum = 0f;
            for (int k = 0; k < foundCount; k++)
            {
                accum += altWeights[k];
                if (roll <= accum)
                {
                    chosen = k;
                    break;
                }
            }

            committedAnchorTile = altAnchors[chosen];
            hasCommittedAnchor = true;
            routeCommitTimer = Random.Range(8, 14); // 8-14 path recalc cycles (~1.0-1.7s at 5 ticks/recalc)
            lastRoutedGoalTile = goal;

            foundPath = true;
            return room.TileToWorldCenter(altFirstSteps[chosen].x, altFirstSteps[chosen].y);
        }

        public override LizardVisualConfig CreateVisualConfig()
        {
            return new LizardVisualConfig
            {
                primaryColor = new Color(1.00f, 0.72f, 0.04f, 1f),
                bodyDarkColor = new Color(0.012f, 0.010f, 0.005f, 1f),
                headAttachment = HeadAttachmentType.Antennae,
                dorsalAttachment = DorsalAttachmentType.ShortSpikes,
                dorsalRows = 2,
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

    public class CyanLizard : Lizard
    {
        public CyanLizard(RWRoom room, Vector2 spawnPos, int patrolOffset = 0)
            : base(room, spawnPos, LizardSpecies.Cyan, patrolOffset) { }

        public override float MaxHealth => 2.1f;
        public override float BodyRadiusScale => 0.88f;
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
            if (base.TrySpeciesAttack(player, targetWorldPos, distToTarget))
                return true;

            if (jetCooldown == 0 && aiState == LizardAIState.Hunt &&
                distToTarget > 85f && distToTarget < 640f && !tongueLatched && framesInLegalTerrain > 3 &&
                room.HasLineOfSight(Body.pos, targetWorldPos))
            {
                Vector2 aim = targetWorldPos + activeTargetChunk.vel * 6.5f;
                Vector2 rawDir = aim - Body.pos;
                if (rawDir.sqrMagnitude > 1f)
                {
                    rawDir.Normalize();
                    jetDir = (rawDir + Vector2.up * 0.30f).normalized;
                    flipDirection = jetDir.x >= 0 ? 1 : -1;
                    aiState = LizardAIState.JetCharge;
                    EmitAudio(CreatureAudioType.JetCharge, Body.pos, 0.9f, 1f, 420f, 0.8f);
                    jetChargeTimer = CyanJetChargeTicks;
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

                if (seesTarget && jetChargeTimer > 8)
                {
                    Vector2 aim = targetWorldPos + activeTargetChunk.vel * 6.0f;
                    Vector2 d = (aim - Body.pos).normalized;
                    jetDir = Vector2.Lerp(jetDir, (d + Vector2.up * 0.30f).normalized, 0.22f).normalized;
                    flipDirection = jetDir.x >= 0 ? 1 : -1;
                }

                if (jetChargeTimer <= 0)
                {
                    aiState = LizardAIState.JetLeaping;
                    EmitAudio(CreatureAudioType.JetLaunch, Body.pos, 1f, 1.1f, 520f, 1f);
                    jetLeapTimer = 34;
                    jetCooldown = 44;
                    float launchSpeed = 24.5f;
                    Head.vel = jetDir * launchSpeed;
                    Body.vel = jetDir * launchSpeed;
                    Hips.vel = jetDir * launchSpeed;

                    dustEventTrigger = true;
                    dustEventPos = Hips.pos - jetDir * (35f * SpeciesLengthScale);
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
                if (jetLeapTimer <= 0 || (jetLeapTimer < 26 && touchedTerrain))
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
                hasJumpRings = true,
                eyeRadiusScale = 0.72f,
                tailRadii = new[] { 6.2f, 5.4f, 4.9f, 5.0f, 5.0f, 4.6f, 3.8f, 2.9f, 1.9f, 1.1f },
                spineRadii = new[] {
                    8.4f, 9.8f, 10.5f, 10.2f, 9.2f, 8.0f,
                    6.2f, 5.4f, 4.9f, 5.0f, 5.0f, 4.6f, 3.8f, 2.9f, 1.9f, 1.1f
                },
                headAttachment = HeadAttachmentType.PointedRods,
                headFinCount = 2,
                headFinMinLen = 10.5f,
                headFinMaxLen = 14.5f,
                headFinWidthRatio = 0.17f,
                headFinStartDeg = 192f,
                headFinEndDeg = 158f,
                dorsalAttachment = DorsalAttachmentType.PointedRods,
                dorsalRows = 2,
                dorsalPerRow = 2,
                dorsalBaseLen = 10.5f,
                dorsalWidthRatio = 0.18f,
                tailAttachment = TailAttachmentType.SymmetricLeafScales,
                hasTailTipFin = false,
                tongueStyle = TongueStyle.FishingRod
            };
        }
    }

    public class WhiteLizard : Lizard
    {
        private static readonly Color StrobeYellow = new Color(1.00f, 0.90f, 0.06f, 1f);
        private static readonly Color StrobeRed = new Color(1.00f, 0.08f, 0.08f, 1f);
        private static readonly Color StrobeWhite = new Color(0.98f, 0.98f, 0.98f, 1f);

        private int campCycleTimer;
        public bool revealedByFirstBite { get; private set; }

        public WhiteLizard(RWRoom room, Vector2 spawnPos, int patrolOffset = 0)
            : base(room, spawnPos, LizardSpecies.White, patrolOffset)
        {
            revealedByFirstBite = false;
            camoAmount = 1.0f;
        }

        public override void Reset(Vector2 spawnPos, LizardSpecies newSpecies, int patrolOffset = 0)
        {
            base.Reset(spawnPos, newSpecies, patrolOffset);
            revealedByFirstBite = false;
            camoAmount = 1.0f;
            campCycleTimer = 0;
        }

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
            revealedByFirstBite &&
            (aiState == LizardAIState.Hunt ||
             aiState == LizardAIState.BiteWindup ||
             aiState == LizardAIState.Lunge ||
             tongueActive ||
             stunTimer > 0);

        protected override void OnSuccessfulBite(RWCreature target)
        {
            revealedByFirstBite = true;
            camoAmount = 0f;
        }

        protected override void OnUpdateSpecies(SlugcatPlayer player, List<Lizard> allLizards, DaddyLongLegs dll)
        {
            // Stay fully hidden until the White Lizard lands its first bite on prey
            if (!revealedByFirstBite)
            {
                camoAmount = 1.0f;
                return;
            }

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
            if (revealedByFirstBite)
                camoAmount = 0f;
        }

        protected override void OnDeath(RWCreature killer)
        {
            base.OnDeath(killer);
            revealedByFirstBite = true;
            camoAmount = 0f;
        }

        public override void GetActiveVisualState(Color baseSpeciesColor, out Color activeColor, out float bodyAlpha)
        {
            if (!revealedByFirstBite)
            {
                activeColor = baseSpeciesColor;
                bodyAlpha = 0.10f;
                return;
            }

            if (IsViolentlyFlashing)
            {
                int step = (simTickCount / 2) % 3;
                activeColor = step == 0 ? StrobeYellow : (step == 1 ? StrobeRed : StrobeWhite);
                bodyAlpha = 1f;
                return;
            }

            activeColor = baseSpeciesColor;
            bodyAlpha = Mathf.Lerp(1.0f, 0.10f, Mathf.Clamp01(camoAmount));
        }

public override LizardVisualConfig CreateVisualConfig()
        {
            return new LizardVisualConfig
            {
                primaryColor = new Color(0.92f, 0.94f, 0.92f, 1f),
                bodyDarkColor = new Color(0.08f, 0.08f, 0.09f, 1f),
                headAttachment = HeadAttachmentType.CurvedMane,
                headFinCount = 5,
                headFinMinLen = 16.0f,
                headFinMaxLen = 30.5f,
                headFinWidthRatio = 0.26f,
                headFinStartDeg = 218f,
                headFinEndDeg = 156f,
                dorsalAttachment = DorsalAttachmentType.CurvedTeardrops,
                dorsalRows = 2,
                dorsalPerRow = 6,
                dorsalBaseLen = 12.2f,
                dorsalWidthRatio = 0.28f,
                dorsalCurveRatio = 0.44f,
                tailAttachment = TailAttachmentType.None,
                hasTailTipFin = false,
                tongueStyle = TongueStyle.FishingRod
            };
        }
    }

}
