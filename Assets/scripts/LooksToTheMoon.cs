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

    public class LooksToTheMoon : MonoBehaviour
    {
        public Vector2 seatPos;
        public Vector2 wallAnchor;
        public NeuronFly[] neurons;
        public NeuronFly heldNeuron;

        public string currentDialogue = "";
        public float distressTimer;

        private Transform torsoTr, cloakTr, headTr, markTr, eyeLTr, eyeRTr, antLTr, antRTr, armLTr, armRTr;
        private Transform[] mechArmSegs;
        private Transform[] mechJoints;
        private TailSegment[][] headCables;
        private Mesh[] cableMeshes;
        private Vector3[][] cableVerts;
        private Material cableMat;

        private readonly List<Texture2D> createdTextures = new List<Texture2D>();
        private readonly List<Sprite> createdSprites = new List<Sprite>();

        private float breathPhase;
        private float blinkTimer = 100f;
        private float talkTimer;
        private int dialogueStep;
        private int intactNeurons = 5;
        private bool greeted;

        private Color moonBlue = new Color(0.32f, 0.58f, 0.88f, 1f);
        private Color cloakOrange = new Color(0.84f, 0.42f, 0.18f, 1f);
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
            seatPos = moundCenter;
            wallAnchor = seatPos + new Vector2(42f, 92f);
            CreateMoonVisuals();
            CreateNeurons();
            ResetState();
        }

        private void OnDestroy()
        {
            if (cableMat != null) Destroy(cableMat);
            if (cableMeshes != null)
                for (int i = 0; i < cableMeshes.Length; i++)
                    if (cableMeshes[i] != null) Destroy(cableMeshes[i]);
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

            for (int i = 0; i < neurons.Length; i++)
            {
                float ang = i * 1.25f;
                Vector2 p = seatPos + new Vector2(Mathf.Cos(ang) * 42f, 48f + Mathf.Sin(ang * 1.4f) * 16f);
                neurons[i].pos = p;
                neurons[i].lastPos = p;
                neurons[i].vel = Vector2.zero;
                neurons[i].carried = false;
                neurons[i].eaten = false;
                SetNeuronActive(neurons[i], true);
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
                if (Vector2.Distance(player.Head.pos, seatPos) < 120f)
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

            float distToPlayer = Vector2.Distance(player.Head.pos, seatPos);
            if (!greeted && distToPlayer < 125f && intactNeurons > 0 && distressTimer <= 0f)
            {
                greeted = true;
                currentDialogue = FriendlyLines[0];
                talkTimer = 130f;
                dialogueStep = 1;
            }
            else if (greeted && distToPlayer < 120f && talkTimer <= 0f && distressTimer <= 0f && intactNeurons >= 4 && Random.value < 0.008f)
            {
                currentDialogue = FriendlyLines[dialogueStep % FriendlyLines.Length];
                dialogueStep++;
                talkTimer = 140f;
            }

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

            Vector2 backAttach = torsoPos + new Vector2(6f, 2f);
            Vector2 mid1 = Vector2.Lerp(wallAnchor, backAttach, 0.35f) + new Vector2(18f, -10f);
            Vector2 mid2 = Vector2.Lerp(wallAnchor, backAttach, 0.72f) + new Vector2(10f, -14f);
            PositionBar(mechArmSegs[0], wallAnchor, mid1, 4.5f, -0.45f);
            PositionBar(mechArmSegs[1], mid1, mid2, 3.8f, -0.45f);
            PositionBar(mechArmSegs[2], mid2, backAttach, 3.2f, -0.45f);
            mechJoints[0].position = new Vector3(mid1.x, mid1.y, -0.48f);
            mechJoints[1].position = new Vector3(mid2.x, mid2.y, -0.48f);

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

        private static void PositionBar(Transform seg, Vector2 a, Vector2 b, float width, float z)
        {
            Vector2 d = b - a;
            seg.position = new Vector3((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, z);
            seg.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
            seg.localScale = new Vector3(width, d.magnitude + 2f, 1f);
        }

        private void CreateMoonVisuals()
        {
            Sprite circ = CreateCircleSprite(48);
            Sprite pill = CreatePillSprite(48);

            mechArmSegs = new Transform[3];
            for (int i = 0; i < 3; i++)
                mechArmSegs[i] = MakePart("MoonMechArm" + i, pill, new Color(0.18f, 0.22f, 0.25f, 1f), Vector3.one, 1, out _);
            mechJoints = new Transform[2];
            for (int i = 0; i < 2; i++)
                mechJoints[i] = MakePart("MoonMechJoint" + i, circ, new Color(0.32f, 0.38f, 0.42f, 1f), new Vector3(6.5f, 6.5f, 1f), 1, out _);

            torsoTr = MakePart("MoonTorso", pill, moonBlue, new Vector3(11f, 16f, 1f), 3, out _);
            cloakTr = MakePart("MoonCloak", pill, cloakOrange, new Vector3(14f, 11f, 1f), 4, out _);
            armLTr = MakePart("MoonArmL", pill, moonBlue, new Vector3(3.2f, 11f, 1f), 3, out _);
            armRTr = MakePart("MoonArmR", pill, moonBlue, new Vector3(3.2f, 11f, 1f), 3, out _);
            headTr = MakePart("MoonHead", circ, moonBlue, new Vector3(13.5f, 12.5f, 1f), 5, out _);
            markTr = MakePart("MoonMark", circ, markPink, new Vector3(2.8f, 2.8f, 1f), 7, out _);
            eyeLTr = MakePart("MoonEyeL", circ, new Color(0.05f, 0.05f, 0.08f, 1f), new Vector3(1.8f, 2.5f, 1f), 7, out _);
            eyeRTr = MakePart("MoonEyeR", circ, new Color(0.05f, 0.05f, 0.08f, 1f), new Vector3(1.8f, 2.5f, 1f), 7, out _);
            antLTr = MakePart("MoonAntL", pill, antennaGray, new Vector3(2.0f, 8.5f, 1f), 6, out _);
            antRTr = MakePart("MoonAntR", pill, antennaGray, new Vector3(2.0f, 8.5f, 1f), 6, out _);

            Color[] wireCols =
            {
                new Color(0.75f, 0.18f, 0.22f, 1f),
                new Color(0.20f, 0.40f, 0.78f, 1f),
                new Color(0.10f, 0.11f, 0.14f, 1f),
                new Color(0.70f, 0.20f, 0.24f, 1f),
                new Color(0.16f, 0.34f, 0.68f, 1f)
            };

            cableMat = new Material(Shader.Find("Sprites/Default"));
            cableMat.color = Color.white;
            headCables = new TailSegment[5][];
            cableMeshes = new Mesh[5];
            cableVerts = new Vector3[5][];

            for (int c = 0; c < 5; c++)
            {
                int segs = 6;
                headCables[c] = new TailSegment[segs];
                for (int s = 0; s < segs; s++)
                    headCables[c][s] = new TailSegment(seatPos, 1.0f, 5.5f);

                GameObject go = new GameObject("MoonCable" + c);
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

        private void CreateNeurons()
        {
            Sprite softGlow = CreateSoftGlowSprite(48);
            Sprite pill = CreatePillSprite(32);
            neurons = new NeuronFly[5];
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

        private Sprite CreateSoftGlowSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r);
                    float a = Mathf.Pow(1f - d, 2.2f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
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
                {
                    float d = Mathf.Sqrt(Mathf.Pow((x + 0.5f - cx) / rx, 2) + Mathf.Pow((y + 0.5f - cy) / ry, 2));
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((1f - d) * 12f)));
                }
            return RegisterSprite(tex);
        }
    }
}
