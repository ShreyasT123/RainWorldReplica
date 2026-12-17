using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public class NeuronFly
    {
        public Vector2 pos;
        public Vector2 lastPos;
        public Vector2 vel;
        public float phase;
        public bool carried;
        public bool eaten;
        public Transform haloTr;
        public Transform bodyTr;
        public Transform tailATr;
        public Transform tailBTr;
        public SpriteRenderer haloSR;
        public SpriteRenderer bodySR;
        public SpriteRenderer tailASR;
        public SpriteRenderer tailBSR;
    }

    public class FivePebbles : MonoBehaviour
    {
        private const int ArmSegmentCount = 9;
        private const int ArmCurveSteps = 10;
        private const int ScarfNodeCount = 22;
        private const float ScarfSegmentLength = 9f;

        public Vector2 seatPos;
        public Vector2 wallAnchor;
        public NeuronFly[] neurons;
        public NeuronFly heldNeuron;

        public string currentDialogue = "";
        public float distressTimer;

        private RWRoom registeredRoom;
        private ClimbablePolyline armClimbable;

        private Transform torsoTr, cloakTr, headTr, markTr, eyeLTr, eyeRTr, antLTr, antRTr, armLTr, armRTr;
        private Vector2[] scarfNodes;
        private Vector2[] scarfLastNodes;
        private Vector3[] scarfVerts;
        private Mesh scarfMesh;
        private Transform armBaseClampTr, armBasePinTr;

        private Transform haloOuterTr, haloInnerTr;
        private Mesh haloOuterMesh, haloInnerMesh;
        private Material haloMat;
        private struct HaloFlit
        {
            public Transform tr;
            public SpriteRenderer sr;
            public float angle;
            public float radiusFrac;
            public float speed;
            public float phase;
        }
        private HaloFlit[] haloFlits;

        private Mesh[] armSegMeshes;
        private Vector3[][] armSegVerts;
        private Color[][] armSegColors;
        private Transform[] mechJoints;
        private Transform[] mechJointPins;
        private Vector2[] armJointPositions;
        private Vector2[] armJointVels;
        private float[] armSegLengths;

        private float[] segCurveA;
        private float[] segCurveB;
        private float[] segWaistShift;
        private float[] segTopBulge;
        private float[] segBotBulge;

        private Mesh[] hangingLoopMeshes;
        private Vector3[][] hangingLoopVerts;
        private Material sharedArmMat;

        private float railSlideX;
        private float railMinY;
        private float railMaxY;
        private float railBottomY;
        private float currentRailProgress;

        private Vector2 chamberCenter;
        private Vector2 chamberHalfExtents;
        private Vector2 pebblesVelocity;
        private Vector2 wanderTarget;
        private float behaviorTimer;
        private bool approachingPlayerPhase;

        private TailSegment[][] headCables;
        private Mesh[] cableMeshes;
        private Vector3[][] cableVerts;
        private Material cableMat;

        private readonly List<Texture2D> createdTextures = new List<Texture2D>();
        private readonly List<Sprite> createdSprites = new List<Sprite>();
        private readonly List<GameObject> createdObjs = new List<GameObject>();

        private float breathPhase;
        private float blinkTimer = 100f;
        private float talkTimer;
        private int dialogueStep;
        private int intactNeurons = 7;
        private bool greeted;

        private static readonly Color ArmColorMain   = new Color(0.827f, 0.710f, 0.694f, 1f);
        private static readonly Color ArmColorHi     = new Color(0.915f, 0.820f, 0.805f, 1f);
        private static readonly Color ArmColorShadow = new Color(0.555f, 0.450f, 0.440f, 1f);
        private static readonly Color JointDark      = new Color(0.145f, 0.118f, 0.115f, 1f);

        private Color faceBlue = new Color(0.25f, 0.52f, 0.92f, 1f);
        private Color bodyOrange = new Color(0.94f, 0.43f, 0.12f, 1f);
        private Color markPink = new Color(0.95f, 0.48f, 0.56f, 1f);
        private Color antennaGray = new Color(0.55f, 0.58f, 0.62f, 1f);

        private static readonly string[] FriendlyLines =
        {
            "...?",
            "Oh... hello, little creature.",
            "Please, stay as long as you like.",
            "The rains used to be so much quieter here..."
        };

        public void Init(RWRoom room, Vector2 moundCenter)
        {
            if (registeredRoom != null && armClimbable != null)
                registeredRoom.UnregisterClimbable(armClimbable);
            registeredRoom = room;

            if (room != null && room.HasSquareMoonChamber)
            {
                chamberCenter = room.MoonChamberCenter;
                chamberHalfExtents = new Vector2(310f, 290f);
                seatPos = chamberCenter;
                railSlideX = room.MoonRailX;
                railMinY = room.MoonRailMinY;
                railMaxY = room.MoonRailMaxY;
                railBottomY = room.MoonRailBottomY;
            }
            else
            {
                chamberCenter = moundCenter + new Vector2(0f, 40f);
                chamberHalfExtents = new Vector2(210f, 160f);
                seatPos = moundCenter;
                railSlideX = chamberCenter.x + 250f;
                railMinY = chamberCenter.y - 160f;
                railMaxY = chamberCenter.y + 180f;
                railBottomY = chamberCenter.y - 230f;
            }

            currentRailProgress = 0.22f;
            wallAnchor = EvaluateRailPoint(currentRailProgress, out _);

            CreateFivePebblesVisuals();
            CreateNeurons();

            armClimbable = new ClimbablePolyline(armJointPositions, ArmSegmentCount);
            registeredRoom?.RegisterClimbable(armClimbable);

            ResetState();
        }

        private void OnDestroy()
        {
            if (registeredRoom != null && armClimbable != null)
                registeredRoom.UnregisterClimbable(armClimbable);
            if (cableMat != null) Destroy(cableMat);
            if (sharedArmMat != null) Destroy(sharedArmMat);
            if (haloMat != null) Destroy(haloMat);
            if (haloOuterMesh != null) Destroy(haloOuterMesh);
            if (haloInnerMesh != null) Destroy(haloInnerMesh);
            if (scarfMesh != null) Destroy(scarfMesh);
            if (cableMeshes != null)
                for (int i = 0; i < cableMeshes.Length; i++)
                    if (cableMeshes[i] != null) Destroy(cableMeshes[i]);
            if (armSegMeshes != null)
                for (int i = 0; i < armSegMeshes.Length; i++)
                    if (armSegMeshes[i] != null) Destroy(armSegMeshes[i]);
            if (hangingLoopMeshes != null)
                for (int i = 0; i < hangingLoopMeshes.Length; i++)
                    if (hangingLoopMeshes[i] != null) Destroy(hangingLoopMeshes[i]);
            foreach (GameObject go in createdObjs) if (go != null) Destroy(go);
            foreach (Sprite s in createdSprites) if (s != null) Destroy(s);
            foreach (Texture2D t in createdTextures) if (t != null) Destroy(t);
        }

        public void ResetState()
        {
            distressTimer = 0f;
            talkTimer = 0f;
            dialogueStep = 0;
            greeted = false;
            currentDialogue = "";
            heldNeuron = null;
            intactNeurons = neurons.Length;

            seatPos = chamberCenter;
            pebblesVelocity = Vector2.zero;
            wanderTarget = chamberCenter + new Vector2(-80f, 40f);
            behaviorTimer = 90f;
            approachingPlayerPhase = false;

            currentRailProgress = 0.22f;
            wallAnchor = EvaluateRailPoint(currentRailProgress, out _);

            Vector2 tip = seatPos + new Vector2(8f, 2f);
            for (int i = 0; i <= ArmSegmentCount; i++)
            {
                float f = i / (float)ArmSegmentCount;
                Vector2 p = Vector2.Lerp(wallAnchor, tip, f);
                float wave = Mathf.Sin(f * Mathf.PI * 2.2f) * 85f;
                float arch = Mathf.Sin(f * Mathf.PI) * 95f;
                armJointPositions[i] = p + new Vector2(wave * 0.45f, -arch + wave * 0.55f);
                armJointVels[i] = Vector2.zero;
            }
            SolveNineSegmentArmIK(wallAnchor, tip);

            for (int i = 0; i < neurons.Length; i++)
            {
                float ang = i * 1.15f;
                Vector2 p = seatPos + new Vector2(Mathf.Cos(ang) * 42f, 48f + Mathf.Sin(ang * 1.4f) * 16f);
                neurons[i].pos = p;
                neurons[i].lastPos = p;
                neurons[i].vel = Vector2.zero;
                neurons[i].carried = false;
                neurons[i].eaten = false;
                SetNeuronActive(neurons[i], true);
            }

            Vector2 scarfRoot = seatPos + new Vector2(-4f, 14f);
            for (int i = 0; i < ScarfNodeCount; i++)
            {
                Vector2 p = scarfRoot + new Vector2(i * 7.5f, -i * 1.6f);
                scarfNodes[i] = p;
                scarfLastNodes[i] = p;
            }

            for (int c = 0; c < headCables.Length; c++)
            {
                Vector2 p = seatPos + new Vector2(6f, 16f);
                for (int s = 0; s < headCables[c].Length; s++)
                {
                    p += new Vector2(5f, -3f);
                    headCables[c][s].Reset(p);
                }
            }
        }

        private static void SetNeuronActive(NeuronFly nf, bool active)
        {
            nf.haloTr.gameObject.SetActive(active);
            nf.bodyTr.gameObject.SetActive(active);
            nf.tailATr.gameObject.SetActive(active);
            nf.tailBTr.gameObject.SetActive(active);
        }

        public bool TryGrabOrReleaseNeuron(SlugcatPlayer player)
        {
            if (heldNeuron != null)
            {
                heldNeuron.carried = false;
                heldNeuron.vel = new Vector2(player.flipDirection * 2.5f, 2.2f);
                if (Vector2.Distance(player.Head.pos, seatPos) < 160f)
                {
                    if (intactNeurons == neurons.Length && distressTimer <= 0f)
                        currentDialogue = "...Thank you, little friend.";
                    else if (intactNeurons > 0)
                        currentDialogue = "...Please leave them be.";
                    else
                        currentDialogue = "...";
                    talkTimer = 140f;
                }
                heldNeuron = null;
                return true;
            }

            if (player.heldRock != null) return false;

            for (int i = 0; i < neurons.Length; i++)
            {
                NeuronFly nf = neurons[i];
                if (nf.eaten || nf.carried) continue;
                if (Vector2.Distance(player.Head.pos, nf.pos) < 34f)
                {
                    nf.carried = true;
                    heldNeuron = nf;
                    distressTimer = 95f;
                    currentDialogue = "Please... don't take those. They are all I have left.";
                    talkTimer = 140f;
                    return true;
                }
            }
            return false;
        }

        public bool TryEatHeldNeuron(SlugcatPlayer player)
        {
            if (heldNeuron == null) return false;
            heldNeuron.eaten = true;
            heldNeuron.carried = false;
            SetNeuronActive(heldNeuron, false);
            heldNeuron = null;

            intactNeurons = Mathf.Max(0, intactNeurons - 1);
            player.hasNeuronGlow = true;
            distressTimer = 160f;
            talkTimer = 180f;
            currentDialogue = intactNeurons == 0
                ? "..."
                : (intactNeurons <= 2 ? "...Please... stop..." : "Aah...!! Why would you do that...");
            return true;
        }

        public void UpdateTick(SlugcatPlayer player, RWRoom room)
        {
            breathPhase += 0.06f;
            blinkTimer--;
            if (blinkTimer < -5f) blinkTimer = Random.Range(85f, 200f);

            if (distressTimer > 0f) distressTimer -= 1f;
            if (talkTimer > 0f)
            {
                talkTimer -= 1f;
                if (talkTimer <= 0f) currentDialogue = "";
            }

            if (player.consumedByHazard && heldNeuron != null)
            {
                heldNeuron.carried = false;
                heldNeuron = null;
            }

            bool playerInChamber =
                Mathf.Abs(player.Head.pos.x - chamberCenter.x) < chamberHalfExtents.x + 80f &&
                Mathf.Abs(player.Head.pos.y - chamberCenter.y) < chamberHalfExtents.y + 80f;

            behaviorTimer -= 1f;
            if (behaviorTimer <= 0f)
            {
                if (playerInChamber && intactNeurons > 0)
                {
                    approachingPlayerPhase = !approachingPlayerPhase;
                    behaviorTimer = approachingPlayerPhase ? Random.Range(110f, 175f) : Random.Range(95f, 155f);
                }
                else
                {
                    approachingPlayerPhase = false;
                    behaviorTimer = Random.Range(110f, 200f);
                }

                wanderTarget = chamberCenter + new Vector2(
                    Random.Range(-chamberHalfExtents.x * 0.72f, chamberHalfExtents.x * 0.72f),
                    Random.Range(-chamberHalfExtents.y * 0.65f, chamberHalfExtents.y * 0.72f));
            }

            Vector2 surfTarget = wanderTarget;
            if (playerInChamber && approachingPlayerPhase && intactNeurons > 0)
            {
                Vector2 sideOffset = (seatPos.x >= player.Head.pos.x) ? new Vector2(68f, 24f) : new Vector2(-68f, 24f);
                surfTarget = player.Head.pos + sideOffset;
            }

            surfTarget.x = Mathf.Clamp(surfTarget.x, chamberCenter.x - chamberHalfExtents.x * 0.80f, chamberCenter.x + chamberHalfExtents.x * 0.80f);
            surfTarget.y = Mathf.Clamp(surfTarget.y, chamberCenter.y - chamberHalfExtents.y * 0.72f, chamberCenter.y + chamberHalfExtents.y * 0.78f);

            if (intactNeurons > 0)
            {
                Vector2 toTarget = surfTarget - seatPos;
                Vector2 desiredVel = Vector2.ClampMagnitude(toTarget * 0.032f, approachingPlayerPhase ? 2.65f : 1.85f);
                pebblesVelocity = Vector2.Lerp(pebblesVelocity, desiredVel, 0.06f);
                pebblesVelocity += new Vector2(Mathf.Sin(breathPhase * 0.45f), Mathf.Cos(breathPhase * 0.6f)) * 0.045f;
                seatPos += pebblesVelocity;
            }
            else
            {
                pebblesVelocity *= 0.90f;
                seatPos += pebblesVelocity;
            }

            float distToPlayer = Vector2.Distance(player.Head.pos, seatPos);
            if (!greeted && distToPlayer < 170f && intactNeurons > 0 && distressTimer <= 0f)
            {
                greeted = true;
                currentDialogue = FriendlyLines[0];
                talkTimer = 130f;
                dialogueStep = 1;
            }
            else if (greeted && distToPlayer < 160f && talkTimer <= 0f && distressTimer <= 0f && intactNeurons >= 4 && Random.value < 0.008f)
            {
                currentDialogue = FriendlyLines[dialogueStep % FriendlyLines.Length];
                dialogueStep++;
                talkTimer = 140f;
            }

            float pebblesNormY = Mathf.InverseLerp(railBottomY, railMaxY, seatPos.y - 30f);
            float targetProgress = Mathf.Clamp01(0.12f + pebblesNormY * 0.82f + Mathf.Sin(breathPhase * 0.14f) * 0.06f);
            currentRailProgress = Mathf.Lerp(currentRailProgress, targetProgress, 0.035f);
            wallAnchor = EvaluateRailPoint(currentRailProgress, out _);

            float aliveYOff = intactNeurons > 0 ? Mathf.Sin(breathPhase) * 0.8f * 0.4f : -2.5f;
            Vector2 pebblesAnchor = seatPos + new Vector2(8f, 2f + aliveYOff);
            SolveNineSegmentArmIK(wallAnchor, pebblesAnchor);

            Vector2 headOrigin = seatPos + new Vector2(-2f, 14f + Mathf.Sin(breathPhase) * 0.5f);
            for (int c = 0; c < headCables.Length; c++)
            {
                Vector2 dirBias = new Vector2(0.45f + c * 0.08f, -0.25f);
                for (int s = 0; s < headCables[c].Length; s++)
                {
                    Vector2 parent = (s == 0) ? (headOrigin + new Vector2(2f, 2f - c * 1.2f)) : headCables[c][s - 1].pos;
                    headCables[c][s].Update(parent, dirBias * (1f - s * 0.1f), room.gravity * 0.7f, room);
                }
            }

            for (int i = 0; i < neurons.Length; i++)
            {
                NeuronFly nf = neurons[i];
                if (nf.eaten) continue;
                nf.lastPos = nf.pos;
                nf.phase += 0.14f;

                if (nf.carried)
                {
                    nf.pos = Vector2.Lerp(nf.pos, player.Head.pos + new Vector2(player.flipDirection * 9f, -2f), 0.7f);
                    nf.vel = player.Head.vel;
                }
                else if (i % 2 == 1 && distressTimer <= 0f)
                {
                    int jointIdx = Mathf.Clamp(2 + i, 2, ArmSegmentCount - 1);
                    Vector2 perchTarget = armJointPositions[jointIdx] + new Vector2(Mathf.Sin(nf.phase * 0.3f) * 3f, 8.5f + Mathf.Sin(nf.phase * 0.8f) * 1.5f);
                    Vector2 homing = Vector2.ClampMagnitude((perchTarget - nf.pos) * 0.12f, 4.0f);
                    nf.vel = Vector2.Lerp(nf.vel, homing, 0.28f);
                    nf.pos += nf.vel;
                }
                else
                {
                    float orbitAng = breathPhase * 0.65f + i * 1.35f;
                    Vector2 target = seatPos + new Vector2(Mathf.Cos(orbitAng) * 46f, 52f + Mathf.Sin(nf.phase * 0.7f + i) * 16f);
                    Vector2 jitter = new Vector2(Mathf.Sin(nf.phase * 1.7f), Mathf.Cos(nf.phase * 2.1f)) * 0.65f;
                    Vector2 homing = Vector2.ClampMagnitude((target - nf.pos) * 0.08f, 3.8f);
                    nf.vel = Vector2.Lerp(nf.vel, homing + jitter, 0.25f);
                    nf.pos += nf.vel;
                }
            }

            UpdateScarf(room);
        }

        /// <summary>
        /// Advances the long scarf as a pinned Verlet ribbon, with gravity, flutter, and
        /// repeated length constraints to keep the fabric connected while Five Pebbles moves.
        /// </summary>
        private void UpdateScarf(RWRoom room)
        {
            Vector2 root = seatPos + new Vector2(-4f, 14f + Mathf.Sin(breathPhase) * 0.35f);
            scarfLastNodes[0] = scarfNodes[0];
            scarfNodes[0] = root;

            Vector2 wind = new Vector2(
                Mathf.Sin(breathPhase * 0.72f) * 0.16f + pebblesVelocity.x * 0.30f,
                Mathf.Cos(breathPhase * 0.51f) * 0.06f);
            Vector2 gravity = Vector2.down * (0.10f + room.gravity * 0.07f);

            for (int i = 1; i < ScarfNodeCount; i++)
            {
                Vector2 current = scarfNodes[i];
                Vector2 velocity = (current - scarfLastNodes[i]) * 0.985f;
                scarfLastNodes[i] = current;
                scarfNodes[i] = current + velocity + gravity + wind * (0.45f + i / (float)ScarfNodeCount);
            }

            for (int iteration = 0; iteration < 5; iteration++)
            {
                scarfNodes[0] = root;
                for (int i = 0; i < ScarfNodeCount - 1; i++)
                {
                    Vector2 delta = scarfNodes[i + 1] - scarfNodes[i];
                    float distance = delta.magnitude;
                    if (distance < 0.001f) continue;

                    Vector2 correction = delta * ((distance - ScarfSegmentLength) / distance);
                    if (i == 0)
                        scarfNodes[i + 1] -= correction;
                    else
                    {
                        scarfNodes[i] += correction * 0.5f;
                        scarfNodes[i + 1] -= correction * 0.5f;
                    }
                }
            }
            scarfNodes[0] = root;
        }

        /// <summary>
        /// Rebuilds the scarf mesh from interpolated cloth nodes for smooth rendering.
        /// </summary>
        private void DrawScarf(float timeStacker)
        {
            for (int i = 0; i < ScarfNodeCount; i++)
            {
                int before = Mathf.Max(0, i - 1);
                int after = Mathf.Min(ScarfNodeCount - 1, i + 1);
                Vector2 tangent = Vector2.Lerp(scarfLastNodes[after], scarfNodes[after], timeStacker)
                                - Vector2.Lerp(scarfLastNodes[before], scarfNodes[before], timeStacker);
                Vector2 perpendicular = tangent.sqrMagnitude > 0.001f
                    ? new Vector2(-tangent.y, tangent.x).normalized
                    : Vector2.up;
                Vector2 position = Vector2.Lerp(scarfLastNodes[i], scarfNodes[i], timeStacker);
                float taper = i > ScarfNodeCount - 4 ? (ScarfNodeCount - 1 - i) / 3f : 1f;
                float halfWidth = Mathf.Lerp(7.5f, 4.5f, i / (float)(ScarfNodeCount - 1)) * taper;

                int vertex = i * 3;
                scarfVerts[vertex] = position - perpendicular * halfWidth;
                scarfVerts[vertex + 1] = position;
                scarfVerts[vertex + 2] = position + perpendicular * halfWidth;
            }

            scarfMesh.vertices = scarfVerts;
            scarfMesh.RecalculateBounds();
        }

        private Vector2 EvaluateRailPoint(float progress, out float clampAngleDeg)
        {
            Vector2 pBottom = new Vector2(railSlideX - 110f, railBottomY);
            Vector2 pBevelStart = new Vector2(railSlideX - 64f, railBottomY);
            Vector2 pBevelEnd = new Vector2(railSlideX, railMinY);
            Vector2 pTop = new Vector2(railSlideX, railMaxY);

            if (progress < 0.15f)
            {
                clampAngleDeg = 90f;
                return Vector2.Lerp(pBottom, pBevelStart, progress / 0.15f);
            }
            if (progress < 0.35f)
            {
                clampAngleDeg = 135f;
                return Vector2.Lerp(pBevelStart, pBevelEnd, (progress - 0.15f) / 0.20f);
            }
            clampAngleDeg = 180f;
            return Vector2.Lerp(pBevelEnd, pTop, (progress - 0.35f) / 0.65f);
        }

        private void SolveNineSegmentArmIK(Vector2 root, Vector2 tip)
        {
            for (int i = 1; i < ArmSegmentCount; i++)
            {
                float f = i / (float)ArmSegmentCount;
                float foldSign = (i % 2 == 0) ? 1f : -1f;
                Vector2 foldForce = new Vector2(foldSign * 0.42f, -0.55f + Mathf.Sin(f * Mathf.PI * 2f + breathPhase * 0.25f) * 0.32f);
                armJointVels[i] = armJointVels[i] * 0.82f + foldForce;
                armJointPositions[i] += armJointVels[i];
            }

            Vector2[] prevSnapshot = new Vector2[ArmSegmentCount + 1];
            for (int i = 0; i <= ArmSegmentCount; i++) prevSnapshot[i] = armJointPositions[i];

            for (int iter = 0; iter < 10; iter++)
            {
                armJointPositions[ArmSegmentCount] = tip;
                for (int i = ArmSegmentCount - 1; i >= 0; i--)
                {
                    Vector2 dir = armJointPositions[i] - armJointPositions[i + 1];
                    float d = dir.magnitude;
                    dir = d > 0.001f ? dir / d : new Vector2(1f, -0.5f).normalized;
                    armJointPositions[i] = armJointPositions[i + 1] + dir * armSegLengths[i];
                }

                armJointPositions[0] = root;
                for (int i = 0; i < ArmSegmentCount; i++)
                {
                    Vector2 dir = armJointPositions[i + 1] - armJointPositions[i];
                    float d = dir.magnitude;
                    dir = d > 0.001f ? dir / d : new Vector2(-1f, 0.5f).normalized;
                    armJointPositions[i + 1] = armJointPositions[i] + dir * armSegLengths[i];

                    if (i + 1 < ArmSegmentCount)
                    {
                        armJointPositions[i + 1].y = Mathf.Clamp(armJointPositions[i + 1].y, railBottomY + 14f, railMaxY + 30f);
                        armJointPositions[i + 1].x = Mathf.Clamp(armJointPositions[i + 1].x, chamberCenter.x - chamberHalfExtents.x, railSlideX - 4f);
                    }
                }
            }

            for (int i = 1; i < ArmSegmentCount; i++)
                armJointVels[i] = Vector2.ClampMagnitude((armJointPositions[i] - prevSnapshot[i]) * 0.45f, 4.5f);
        }

        public void DrawSprites(SlugcatPlayer player, float timeStacker)
        {
            bool alive = intactNeurons > 0;
            float convulse = distressTimer > 0f ? Mathf.Sin(Time.time * 42f) * (distressTimer / 160f) * 2.5f : 0f;
            float breath = alive ? Mathf.Sin(breathPhase) * 0.8f : 0f;

            Vector2 torsoPos = seatPos + new Vector2(convulse * 0.5f, alive ? breath * 0.4f : -2.5f);
            Vector2 toPlayer = player.Head.pos - torsoPos;
            float lookSign = toPlayer.x >= -10f ? -1f : 1f;
            float lookAng = alive
                ? Mathf.Clamp(Mathf.Atan2(toPlayer.y, Mathf.Abs(toPlayer.x)) * Mathf.Rad2Deg * 0.35f, -18f, 18f)
                : -12f;

            float t = Time.time;
            Vector2 haloCenter = torsoPos + new Vector2(0f, 8f);
            float outerScale = 1.0f + Mathf.Sin(t * 0.85f) * 0.16f + (distressTimer > 0f ? Mathf.Sin(t * 18f) * 0.06f : 0f);
            float innerScale = 1.0f + Mathf.Cos(t * 1.15f) * 0.14f;

            if (haloOuterTr != null)
            {
                haloOuterTr.position = new Vector3(haloCenter.x, haloCenter.y, -0.35f);
                haloOuterTr.rotation = Quaternion.Euler(0f, 0f, t * 11f);
                haloOuterTr.localScale = new Vector3(outerScale, outerScale, 1f);
            }
            if (haloInnerTr != null)
            {
                haloInnerTr.position = new Vector3(haloCenter.x, haloCenter.y, -0.36f);
                haloInnerTr.rotation = Quaternion.Euler(0f, 0f, -t * 17f);
                haloInnerTr.localScale = new Vector3(innerScale, innerScale, 1f);
            }
            if (haloFlits != null)
            {
                for (int f = 0; f < haloFlits.Length; f++)
                {
                    HaloFlit fl = haloFlits[f];
                    fl.angle += fl.speed * Time.deltaTime;
                    fl.phase += Time.deltaTime * 3.2f;
                    float rad = (34f + fl.radiusFrac * 44f) * ((outerScale + innerScale) * 0.5f) + Mathf.Sin(fl.phase) * 7f;
                    Vector2 fp = haloCenter + new Vector2(Mathf.Cos(fl.angle), Mathf.Sin(fl.angle)) * rad;
                    fl.tr.position = new Vector3(fp.x, fp.y, -0.37f);
                    float sz = 2.6f + Mathf.Sin(fl.phase * 1.7f) * 0.8f;
                    fl.tr.localScale = new Vector3(sz, sz, 1f);
                    if (fl.sr != null)
                    {
                        float a = 0.50f + 0.40f * Mathf.Sin(fl.phase * 2.1f);
                        fl.sr.color = distressTimer > 0f ? new Color(1f, 0.55f, 0.55f, a) : new Color(0.65f, 0.88f, 1f, a);
                    }
                    haloFlits[f] = fl;
                }
            }

            EvaluateRailPoint(currentRailProgress, out float clampAng);
            armBaseClampTr.position = new Vector3(wallAnchor.x, wallAnchor.y, -0.42f);
            armBaseClampTr.rotation = Quaternion.Euler(0f, 0f, clampAng - 90f);
            armBasePinTr.position = new Vector3(wallAnchor.x, wallAnchor.y, -0.44f);

            for (int i = 0; i < ArmSegmentCount; i++)
            {
                float t0 = i / (float)ArmSegmentCount;
                float t1 = (i + 1) / (float)ArmSegmentCount;
                float halfW0 = Mathf.Lerp(12.2f, 4.6f, t0);
                float halfW1 = Mathf.Lerp(12.2f, 4.6f, t1);

                UpdateIrregularArmSegmentMesh(i, armJointPositions[i], armJointPositions[i + 1], halfW0, halfW1);
                mechJoints[i].position = new Vector3(armJointPositions[i].x, armJointPositions[i].y, -0.48f);
                mechJointPins[i].position = new Vector3(armJointPositions[i].x, armJointPositions[i].y, -0.49f);
            }

            UpdateHangingLoopCableMesh(0, torsoPos + new Vector2(4f, -4f), armJointPositions[5], new Vector2(torsoPos.x - 18f, railBottomY + 26f));
            UpdateHangingLoopCableMesh(1, torsoPos + new Vector2(2f, -6f), armJointPositions[7], new Vector2(torsoPos.x + 28f, railBottomY + 34f));

            torsoTr.position = new Vector3(torsoPos.x, torsoPos.y, -0.60f);
            torsoTr.rotation = Quaternion.Euler(0f, 0f, (alive ? -6f : -15f) + convulse * 2f);
            cloakTr.position = new Vector3(torsoPos.x + 1f, torsoPos.y - 3f, -0.62f);
            cloakTr.rotation = Quaternion.Euler(0f, 0f, alive ? -4f : -12f);

            float wave = (alive && talkTimer > 0f && distressTimer <= 0f) ? Mathf.Sin(Time.time * 7f) * 14f : 0f;
            armLTr.position = new Vector3(torsoPos.x - 6f, torsoPos.y - 2f, -0.64f);
            armLTr.rotation = Quaternion.Euler(0f, 0f, (alive ? 28f : 8f) + wave + convulse * 6f);
            armRTr.position = new Vector3(torsoPos.x + 4f, torsoPos.y - 4f, -0.58f);
            armRTr.rotation = Quaternion.Euler(0f, 0f, (alive ? -18f : -28f) - wave * 0.5f);

            Vector2 headPos = torsoPos + new Vector2(alive ? (-2f + convulse) : (-4f + convulse), alive ? (14f + breath * 0.5f) : 10.5f);
            float headRot = alive ? ((lookSign > 0 ? -lookAng : lookAng) + convulse * 5f) : -22f;
            Quaternion hRot = Quaternion.Euler(0f, 0f, headRot);

            headTr.position = new Vector3(headPos.x, headPos.y, -0.68f);
            headTr.rotation = hRot;

            float eyeXDir = alive ? (toPlayer.x >= 0f ? 1f : -1f) : -1f;
            Vector2 markOff = hRot * new Vector2(eyeXDir * 3.0f, 3.2f);
            markTr.position = new Vector3(headPos.x + markOff.x, headPos.y + markOff.y, -0.72f);
            markTr.rotation = hRot;

            float eyeSquint = !alive ? 0.05f : (distressTimer > 0f ? 0.35f : (blinkTimer < 0f ? 0.2f : 1f));
            Vector2 eyeLOff = hRot * new Vector2(eyeXDir * 2.2f - 2.2f, -0.3f);
            Vector2 eyeROff = hRot * new Vector2(eyeXDir * 2.2f + 2.2f, -0.3f);
            eyeLTr.position = new Vector3(headPos.x + eyeLOff.x, headPos.y + eyeLOff.y, -0.73f);
            eyeRTr.position = new Vector3(headPos.x + eyeROff.x, headPos.y + eyeROff.y, -0.73f);
            eyeLTr.rotation = hRot;
            eyeRTr.rotation = hRot;
            eyeLTr.localScale = new Vector3(1.8f, 2.5f * eyeSquint, 1f);
            eyeRTr.localScale = new Vector3(1.8f, 2.5f * eyeSquint, 1f);

            Vector2 antLOff = hRot * new Vector2(-6.5f, 2f);
            Vector2 antROff = hRot * new Vector2(6.5f, 2f);
            antLTr.position = new Vector3(headPos.x + antLOff.x, headPos.y + antLOff.y, -0.66f);
            antLTr.rotation = Quaternion.Euler(0f, 0f, 25f + headRot);
            antRTr.position = new Vector3(headPos.x + antROff.x, headPos.y + antROff.y, -0.66f);
            antRTr.rotation = Quaternion.Euler(0f, 0f, -25f + headRot);

            for (int c = 0; c < headCables.Length; c++)
            {
                Vector2 rootOff = hRot * new Vector2(2f, 2f - c * 1.2f);
                Vector2 prev = headPos + rootOff;
                for (int s = 0; s < headCables[c].Length; s++)
                {
                    Vector2 cur = Vector2.Lerp(headCables[c][s].lastPos, headCables[c][s].pos, timeStacker);
                    Vector2 d = cur - prev;
                    Vector2 perp = (d.sqrMagnitude > 0.0001f ? new Vector2(-d.y, d.x).normalized : Vector2.up) * 0.9f;
                    cableVerts[c][s * 2] = cur + perp;
                    cableVerts[c][s * 2 + 1] = cur - perp;
                    prev = cur;
                }
                cableMeshes[c].vertices = cableVerts[c];
                cableMeshes[c].RecalculateBounds();
            }

            DrawScarf(timeStacker);

            for (int i = 0; i < neurons.Length; i++)
            {
                NeuronFly nf = neurons[i];
                if (nf.eaten) continue;
                Vector2 np = Vector2.Lerp(nf.lastPos, nf.pos, timeStacker);
                Vector2 dir = nf.vel.sqrMagnitude > 0.02f ? nf.vel.normalized : Vector2.right;
                float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

                float shift = Mathf.Sin(Time.time * 2.4f + i * 1.4f) * 0.5f + 0.5f;
                Color tint = Color.Lerp(new Color(0.50f, 0.96f, 1.0f, 1f), new Color(1.0f, 0.62f, 0.92f, 1f), shift);
                if (distressTimer > 0f) tint = Color.Lerp(tint, new Color(1f, 0.40f, 0.40f, 1f), 0.4f);

                float haloPulse = 26f + Mathf.Sin(Time.time * 4.5f + i) * 4f;
                nf.haloTr.position = new Vector3(np.x, np.y, -1.05f);
                nf.haloTr.localScale = new Vector3(haloPulse, haloPulse, 1f);
                nf.haloSR.color = new Color(tint.r, tint.g, tint.b, 0.34f);

                nf.bodyTr.position = new Vector3(np.x, np.y, -1.12f);
                nf.bodyTr.rotation = Quaternion.Euler(0f, 0f, ang);
                nf.bodySR.color = Color.Lerp(Color.white, tint, 0.25f);

                Vector2 tailBack = np - dir * 5.2f;
                Vector2 perp = new Vector2(-dir.y, dir.x);
                float flutter = Mathf.Sin(nf.phase * 2.4f) * 2.2f;

                nf.tailATr.position = new Vector3(tailBack.x + perp.x * (1.8f + flutter * 0.35f), tailBack.y + perp.y * (1.8f + flutter * 0.35f), -1.10f);
                nf.tailATr.rotation = Quaternion.Euler(0f, 0f, ang + 20f + flutter * 12f);
                nf.tailASR.color = tint;

                nf.tailBTr.position = new Vector3(tailBack.x - perp.x * (1.8f + flutter * 0.35f), tailBack.y - perp.y * (1.8f + flutter * 0.35f), -1.10f);
                nf.tailBTr.rotation = Quaternion.Euler(0f, 0f, ang - 20f - flutter * 12f);
                nf.tailBSR.color = tint;
            }
        }

        private void UpdateIrregularArmSegmentMesh(int idx, Vector2 a, Vector2 b, float hw0, float hw1)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            Vector2 dir = len > 0.001f ? d / len : Vector2.right;
            Vector2 perp = new Vector2(-dir.y, dir.x);

            Vector2 c1 = Vector2.Lerp(a, b, 0.30f) + perp * segCurveA[idx];
            Vector2 c2 = Vector2.Lerp(a, b, 0.72f) + perp * segCurveB[idx];

            Vector3[] verts = armSegVerts[idx];
            Color[] cols = armSegColors[idx];

            for (int s = 0; s <= ArmCurveSteps; s++)
            {
                float f = s / (float)ArmCurveSteps;
                float u = 1f - f;
                Vector2 pt = (u * u * u) * a + (3f * u * u * f) * c1 + (3f * u * f * f) * c2 + (f * f * f) * b;

                float baseW = Mathf.Lerp(hw0, hw1, f);
                float waist = Mathf.Sin((f + segWaistShift[idx]) * Mathf.PI * 2f);
                float topHw = baseW * (1f + segTopBulge[idx] * waist);
                float botHw = baseW * (1f + segBotBulge[idx] * Mathf.Cos(f * Mathf.PI * 1.5f));

                int vi = s * 3;
                verts[vi]     = pt + perp * Mathf.Max(2.2f, topHw);
                verts[vi + 1] = pt;
                verts[vi + 2] = pt - perp * Mathf.Max(2.2f, botHw);

                cols[vi]     = ArmColorHi;
                cols[vi + 1] = ArmColorMain;
                cols[vi + 2] = ArmColorShadow;
            }

            armSegMeshes[idx].vertices = verts;
            armSegMeshes[idx].colors = cols;
            armSegMeshes[idx].RecalculateBounds();
        }

        private void UpdateHangingLoopCableMesh(int idx, Vector2 start, Vector2 end, Vector2 sagLowest)
        {
            const int steps = 28;
            Vector3[] verts = hangingLoopVerts[idx];
            Vector2 prevPt = start;
            for (int s = 0; s <= steps; s++)
            {
                float f = s / (float)steps;
                float u = 1f - f;
                Vector2 pt = u * u * start + 2f * u * f * sagLowest + f * f * end;
                Vector2 d = s > 0 ? (pt - prevPt) : (sagLowest - start);
                Vector2 perp = (d.sqrMagnitude > 0.001f ? new Vector2(-d.y, d.x).normalized : Vector2.right) * 2.4f;
                verts[s * 2] = pt + perp;
                verts[s * 2 + 1] = pt - perp;
                prevPt = pt;
            }
            hangingLoopMeshes[idx].vertices = verts;
            hangingLoopMeshes[idx].RecalculateBounds();
        }

        private void CreateFivePebblesVisuals()
        {
            Sprite circ = CreateCircleSprite(48);
            Sprite pill = CreatePillSprite(48);
            Sprite uClamp = CreateUClampSprite(64);
            Sprite flitSprite = CreateCircleSprite(16);

            sharedArmMat = new Material(Shader.Find("Sprites/Default")) { color = Color.white };
            haloMat = new Material(Shader.Find("Sprites/Default")) { color = Color.white };

            CreateDynamicHaloRings(flitSprite);

            armBaseClampTr = MakePart("FivePebblesArmBaseUClamp", uClamp, ArmColorMain, new Vector3(44f, 36f, 1f), 2, out _);
            armBasePinTr = MakePart("FivePebblesArmBasePin", circ, JointDark, new Vector3(10f, 10f, 1f), 3, out _);

            armJointPositions = new Vector2[ArmSegmentCount + 1];
            armJointVels = new Vector2[ArmSegmentCount + 1];
            armSegMeshes = new Mesh[ArmSegmentCount];
            armSegVerts = new Vector3[ArmSegmentCount][];
            armSegColors = new Color[ArmSegmentCount][];
            mechJoints = new Transform[ArmSegmentCount];
            mechJointPins = new Transform[ArmSegmentCount];

            armSegLengths = new float[] { 158f, 136f, 118f, 100f, 86f, 72f, 60f, 50f, 42f };
            segCurveA     = new float[] {  26f, -22f,  18f, -25f,  21f, -15f,  14f, -11f,   9f };
            segCurveB     = new float[] { -14f,  24f, -16f,  15f, -20f,  17f, -10f,  12f,  -7f };
            segWaistShift = new float[] { 0.1f, 0.35f, 0.2f, 0.45f, 0.15f, 0.3f, 0.4f, 0.25f, 0.05f };
            segTopBulge   = new float[] { 0.22f, -0.18f, 0.28f, 0.15f, -0.24f, 0.20f, -0.16f, 0.24f, 0.12f };
            segBotBulge   = new float[] { -0.16f, 0.25f, -0.12f, 0.22f, 0.18f, -0.20f, 0.24f, -0.14f, 0.18f };

            for (int i = 0; i < ArmSegmentCount; i++)
            {
                GameObject segGo = new GameObject("FivePebblesCurvedArmSeg_" + i);
                segGo.transform.SetParent(transform);
                segGo.transform.position = new Vector3(0f, 0f, -0.45f);
                MeshFilter mf = segGo.AddComponent<MeshFilter>();
                MeshRenderer mr = segGo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = sharedArmMat;
                mr.sortingOrder = 1;
                createdObjs.Add(segGo);

                Mesh m = new Mesh();
                m.MarkDynamic();
                armSegVerts[i] = new Vector3[(ArmCurveSteps + 1) * 3];
                armSegColors[i] = new Color[(ArmCurveSteps + 1) * 3];
                int[] tris = new int[ArmCurveSteps * 12];
                int ti = 0;
                for (int s = 0; s < ArmCurveSteps; s++)
                {
                    int b = s * 3, n = (s + 1) * 3;
                    tris[ti++] = b;     tris[ti++] = n;     tris[ti++] = b + 1;
                    tris[ti++] = b + 1; tris[ti++] = n;     tris[ti++] = n + 1;
                    tris[ti++] = b + 1; tris[ti++] = n + 1; tris[ti++] = b + 2;
                    tris[ti++] = b + 2; tris[ti++] = n + 1; tris[ti++] = n + 2;
                }
                m.vertices = armSegVerts[i];
                m.colors = armSegColors[i];
                m.triangles = tris;
                mf.sharedMesh = m;
                armSegMeshes[i] = m;

                float jOuter = Mathf.Lerp(16f, 8f, i / (float)(ArmSegmentCount - 1));
                mechJoints[i] = MakePart("FivePebblesMechJoint_" + i, circ, ArmColorShadow, new Vector3(jOuter, jOuter, 1f), 2, out _);
                mechJointPins[i] = MakePart("FivePebblesMechJointPin_" + i, circ, JointDark, new Vector3(jOuter * 0.52f, jOuter * 0.52f, 1f), 3, out _);
            }

            const int loopSteps = 28;
            hangingLoopMeshes = new Mesh[2];
            hangingLoopVerts = new Vector3[2][];
            for (int l = 0; l < 2; l++)
            {
                GameObject go = new GameObject("FivePebblesHangingLoop_" + l);
                go.transform.SetParent(transform);
                go.transform.position = new Vector3(0f, 0f, -0.43f);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = sharedArmMat;
                mr.sortingOrder = 1;
                createdObjs.Add(go);

                Mesh m = new Mesh();
                m.MarkDynamic();
                hangingLoopVerts[l] = new Vector3[(loopSteps + 1) * 2];
                Color[] cols = new Color[(loopSteps + 1) * 2];
                for (int s = 0; s <= loopSteps; s++)
                {
                    Color sc = (s % 2 == 0) ? new Color(0.14f, 0.14f, 0.15f, 1f) : new Color(0.75f, 0.72f, 0.70f, 1f);
                    cols[s * 2] = sc;
                    cols[s * 2 + 1] = sc;
                }
                int[] tris = new int[loopSteps * 6];
                int ti = 0;
                for (int s = 0; s < loopSteps; s++)
                {
                    int b = s * 2;
                    tris[ti++] = b; tris[ti++] = b + 2; tris[ti++] = b + 1;
                    tris[ti++] = b + 1; tris[ti++] = b + 2; tris[ti++] = b + 3;
                }
                m.vertices = hangingLoopVerts[l];
                m.colors = cols;
                m.triangles = tris;
                mf.sharedMesh = m;
                hangingLoopMeshes[l] = m;
            }

            torsoTr = MakePart("FivePebblesTorso", pill, bodyOrange, new Vector3(11f, 16f, 1f), 3, out _);
            cloakTr = MakePart("FivePebblesCloak", pill, bodyOrange, new Vector3(14f, 11f, 1f), 4, out _);
            armLTr = MakePart("FivePebblesArmL", pill, bodyOrange, new Vector3(3.2f, 11f, 1f), 3, out _);
            armRTr = MakePart("FivePebblesArmR", pill, bodyOrange, new Vector3(3.2f, 11f, 1f), 3, out _);
            headTr = MakePart("FivePebblesHead", circ, faceBlue, new Vector3(13.5f, 12.5f, 1f), 5, out _);
            markTr = MakePart("FivePebblesMark", circ, markPink, new Vector3(2.8f, 2.8f, 1f), 7, out _);
            eyeLTr = MakePart("FivePebblesEyeL", circ, new Color(0.05f, 0.05f, 0.08f, 1f), new Vector3(1.8f, 2.5f, 1f), 7, out _);
            eyeRTr = MakePart("FivePebblesEyeR", circ, new Color(0.05f, 0.05f, 0.08f, 1f), new Vector3(1.8f, 2.5f, 1f), 7, out _);
            antLTr = MakePart("FivePebblesAntL", pill, antennaGray, new Vector3(2.0f, 8.5f, 1f), 6, out _);
            antRTr = MakePart("FivePebblesAntR", pill, antennaGray, new Vector3(2.0f, 8.5f, 1f), 6, out _);

            CreateScarfVisual();

            Color[] wireCols =
            {
                new Color(0.75f, 0.18f, 0.22f, 1f),
                new Color(0.20f, 0.40f, 0.78f, 1f),
                new Color(0.10f, 0.11f, 0.14f, 1f),
                new Color(0.70f, 0.20f, 0.24f, 1f),
                new Color(0.16f, 0.34f, 0.68f, 1f)
            };

            cableMat = new Material(Shader.Find("Sprites/Default")) { color = Color.white };
            headCables = new TailSegment[5][];
            cableMeshes = new Mesh[5];
            cableVerts = new Vector3[5][];

            for (int c = 0; c < 5; c++)
            {
                int segs = 6;
                headCables[c] = new TailSegment[segs];
                for (int s = 0; s < segs; s++)
                    headCables[c][s] = new TailSegment(seatPos, 1.0f, 5.5f);

                GameObject go = new GameObject("FivePebblesCable" + c);
                go.transform.SetParent(transform);
                go.transform.position = new Vector3(0f, 0f, -0.59f);
                MeshFilter mf = go.AddComponent<MeshFilter>();
                MeshRenderer mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = cableMat;
                mr.sortingOrder = 2;

                Mesh m = new Mesh();
                m.MarkDynamic();
                cableVerts[c] = new Vector3[segs * 2];
                Color[] cols = new Color[segs * 2];
                for (int k = 0; k < cols.Length; k++) cols[k] = wireCols[c];
                int[] tris = new int[(segs - 1) * 6];
                int idx = 0;
                for (int s = 0; s < segs - 1; s++)
                {
                    int b = s * 2;
                    tris[idx++] = b; tris[idx++] = b + 2; tris[idx++] = b + 1;
                    tris[idx++] = b + 1; tris[idx++] = b + 2; tris[idx++] = b + 3;
                }
                m.vertices = cableVerts[c];
                m.colors = cols;
                m.triangles = tris;
                mf.sharedMesh = m;
                cableMeshes[c] = m;
            }
        }

        private void CreateDynamicHaloRings(Sprite flitSprite)
        {
            Color ringCol = new Color(0.48f, 0.76f, 1.0f, 0.58f);
            Color rodCol  = new Color(0.62f, 0.85f, 1.0f, 0.45f);

            haloOuterMesh = BuildBrokenRingWithRodsMesh(58f, 2.2f, new[] { 0.0f, 1.25f, 2.6f, 3.8f, 5.1f }, new[] { 0.85f, 1.05f, 0.82f, 0.96f, 0.78f }, 12, 16f, ringCol, rodCol);
            GameObject outerGo = new GameObject("FivePebblesHaloOuterRing");
            outerGo.transform.SetParent(transform);
            outerGo.AddComponent<MeshFilter>().sharedMesh = haloOuterMesh;
            MeshRenderer mrOut = outerGo.AddComponent<MeshRenderer>();
            mrOut.sharedMaterial = haloMat;
            mrOut.sortingOrder = 0;
            haloOuterTr = outerGo.transform;
            createdObjs.Add(outerGo);

            haloInnerMesh = BuildBrokenRingWithRodsMesh(38f, 1.8f, new[] { 0.3f, 1.85f, 3.35f, 4.95f }, new[] { 1.15f, 0.95f, 1.10f, 0.85f }, 8, 10f, ringCol, rodCol);
            GameObject innerGo = new GameObject("FivePebblesHaloInnerRing");
            innerGo.transform.SetParent(transform);
            innerGo.AddComponent<MeshFilter>().sharedMesh = haloInnerMesh;
            MeshRenderer mrIn = innerGo.AddComponent<MeshRenderer>();
            mrIn.sharedMaterial = haloMat;
            mrIn.sortingOrder = 0;
            haloInnerTr = innerGo.transform;
            createdObjs.Add(innerGo);

            haloFlits = new HaloFlit[12];
            for (int i = 0; i < haloFlits.Length; i++)
            {
                Transform fTr = MakePart("FivePebblesHaloFlit_" + i, flitSprite, Color.white, new Vector3(2.8f, 2.8f, 1f), 1, out SpriteRenderer fSR);
                createdObjs.Add(fTr.gameObject);
                haloFlits[i] = new HaloFlit
                {
                    tr = fTr,
                    sr = fSR,
                    angle = (i / (float)haloFlits.Length) * Mathf.PI * 2f,
                    radiusFrac = Random.Range(0.15f, 1.05f),
                    speed = (i % 2 == 0 ? 1f : -1f) * Random.Range(0.6f, 1.6f),
                    phase = Random.Range(0f, Mathf.PI * 2f)
                };
            }
        }

        private static Mesh BuildBrokenRingWithRodsMesh(float radius, float thickness, float[] arcStarts, float[] arcLens, int rodCount, float rodLen, Color ringCol, Color rodCol)
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> t = new List<int>();

            for (int a = 0; a < arcStarts.Length; a++)
            {
                int steps = 10;
                float a0 = arcStarts[a];
                float a1 = a0 + arcLens[a];
                int baseIdx = v.Count;
                for (int s = 0; s <= steps; s++)
                {
                    float ang = Mathf.Lerp(a0, a1, s / (float)steps);
                    Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    v.Add(dir * (radius - thickness * 0.5f));
                    v.Add(dir * (radius + thickness * 0.5f));
                    c.Add(ringCol);
                    c.Add(ringCol);
                }
                for (int s = 0; s < steps; s++)
                {
                    int b = baseIdx + s * 2;
                    t.Add(b); t.Add(b + 2); t.Add(b + 1);
                    t.Add(b + 1); t.Add(b + 2); t.Add(b + 3);
                }
            }

            for (int r = 0; r < rodCount; r++)
            {
                float ang = (r / (float)rodCount) * Mathf.PI * 2f + (r % 2) * 0.14f;
                Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector2 perp = new Vector2(-dir.y, dir.x) * 0.9f;
                float inner = (r % 3 == 0) ? radius - rodLen * 0.45f : radius;
                float outer = radius + rodLen * (r % 2 == 0 ? 1.0f : 0.6f);

                int idx = v.Count;
                v.Add(dir * inner - perp);
                v.Add(dir * inner + perp);
                v.Add(dir * outer + perp);
                v.Add(dir * outer - perp);
                c.Add(rodCol); c.Add(rodCol); c.Add(rodCol); c.Add(rodCol);
                t.Add(idx); t.Add(idx + 1); t.Add(idx + 2);
                t.Add(idx); t.Add(idx + 2); t.Add(idx + 3);
            }

            Mesh m = new Mesh();
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return m;
        }

        /// <summary>
        /// Creates a long red ribbon mesh with shaded edges so the simulated fabric reads as a scarf.
        /// </summary>
        private void CreateScarfVisual()
        {
            scarfNodes = new Vector2[ScarfNodeCount];
            scarfLastNodes = new Vector2[ScarfNodeCount];
            scarfVerts = new Vector3[ScarfNodeCount * 3];

            Color[] colors = new Color[ScarfNodeCount * 3];
            for (int i = 0; i < ScarfNodeCount; i++)
            {
                colors[i * 3] = new Color(0.52f, 0.018f, 0.055f, 1f);
                colors[i * 3 + 1] = new Color(1f, 0.12f, 0.18f, 1f);
                colors[i * 3 + 2] = new Color(0.70f, 0.025f, 0.07f, 1f);
            }

            int[] triangles = new int[(ScarfNodeCount - 1) * 12];
            int index = 0;
            for (int i = 0; i < ScarfNodeCount - 1; i++)
            {
                int a = i * 3;
                int b = (i + 1) * 3;
                triangles[index++] = a; triangles[index++] = b; triangles[index++] = a + 1;
                triangles[index++] = a + 1; triangles[index++] = b; triangles[index++] = b + 1;
                triangles[index++] = a + 1; triangles[index++] = b + 1; triangles[index++] = a + 2;
                triangles[index++] = a + 2; triangles[index++] = b + 1; triangles[index++] = b + 2;
            }

            GameObject scarfObject = new GameObject("FivePebblesRedScarf");
            scarfObject.transform.SetParent(transform);
            scarfObject.transform.position = new Vector3(0f, 0f, -0.61f);
            MeshFilter meshFilter = scarfObject.AddComponent<MeshFilter>();
            MeshRenderer meshRenderer = scarfObject.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = sharedArmMat;
            meshRenderer.sortingOrder = 4;
            createdObjs.Add(scarfObject);

            scarfMesh = new Mesh { name = "FivePebblesScarfClothMesh" };
            scarfMesh.MarkDynamic();
            scarfMesh.vertices = scarfVerts;
            scarfMesh.colors = colors;
            scarfMesh.triangles = triangles;
            meshFilter.sharedMesh = scarfMesh;
        }

        private void CreateNeurons()
        {
            Sprite softGlow = CreateSoftGlowSprite(48);
            Sprite pill = CreatePillSprite(32);
            neurons = new NeuronFly[7];
            for (int i = 0; i < neurons.Length; i++)
            {
                Transform hTr = MakePart("NeuronHalo" + i, softGlow, new Color(0.6f, 0.95f, 1f, 0.35f), new Vector3(26f, 26f, 1f), 8, out SpriteRenderer hSR);
                Transform bTr = MakePart("Neuron" + i, pill, Color.white, new Vector3(9.5f, 5.2f, 1f), 10, out SpriteRenderer bSR);
                Transform tA = MakePart("NeuronTailA" + i, pill, Color.white, new Vector3(8.0f, 1.8f, 1f), 9, out SpriteRenderer tASR);
                Transform tB = MakePart("NeuronTailB" + i, pill, Color.white, new Vector3(8.0f, 1.8f, 1f), 9, out SpriteRenderer tBSR);
                neurons[i] = new NeuronFly
                {
                    haloTr = hTr, bodyTr = bTr, tailATr = tA, tailBTr = tB,
                    haloSR = hSR, bodySR = bSR, tailASR = tASR, tailBSR = tBSR,
                    phase = i * 1.1f
                };
            }
        }

        private Transform MakePart(string n, Sprite s, Color c, Vector3 scale, int sortOrder, out SpriteRenderer sr)
        {
            GameObject go = new GameObject(n);
            go.transform.SetParent(transform);
            go.transform.localScale = scale;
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

        private Sprite CreateUClampSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool inBody = x >= 8 && x <= size - 9 && y >= 6 && y <= size - 8;
                    bool inNotch = x >= 22 && x <= size - 23 && y <= 28;
                    bool isRim = inBody && !inNotch && (x <= 11 || x >= size - 12 || y >= size - 11);
                    float a = (inBody && !inNotch) ? 1f : 0f;
                    tex.SetPixel(x, y, isRim ? new Color(0.85f, 0.85f, 0.85f, a) : new Color(1f, 1f, 1f, a));
                }
            }
            return RegisterSprite(tex);
        }

        private Sprite CreateSoftGlowSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(1f - Mathf.Clamp01(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r), 2.2f)));
            return RegisterSprite(tex);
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

        private Sprite CreatePillSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float rx = size * 0.45f, ry = size * 0.48f, cx = size * 0.5f, cy = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((1f - Mathf.Sqrt(Mathf.Pow((x + 0.5f - cx) / rx, 2) + Mathf.Pow((y + 0.5f - cy) / ry, 2))) * 12f)));
            return RegisterSprite(tex);
        }
    }
}
