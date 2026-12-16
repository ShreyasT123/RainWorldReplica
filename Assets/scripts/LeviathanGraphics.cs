using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public class LeviathanGraphics : MonoBehaviour
    {
        private Leviathan lev;
        private RWLifeBar lifeBar;

        private Mesh bodyMesh;
        private Vector3[] bodyVerts;
        private Vector2[] bodyUVs;
        private Color[] bodyCols;
        private Material bodyMat;
        private Material tendrilMat;

        // Thick Heavy Compactor Jaws, Chassis & Scissor Struts
        private Transform jawTopTr, jawBotTr, chassisTr, optSensorTr;
        private SpriteRenderer jawTopSR, jawBotSR, chassisSR;
        private Transform[] scissorStruts = new Transform[4];
        private float facingSign = 1f;

        // 6 Jointed Mechanical Robotic Arms branching outward into open water
        private const int MechArmCount = 6;
        private Transform[] mechArmUpper = new Transform[MechArmCount];
        private Transform[] mechArmLower = new Transform[MechArmCount];
        private Transform[] mechArmTips = new Transform[MechArmCount];
        private SpriteRenderer[] mechArmUpperSR = new SpriteRenderer[MechArmCount];
        private SpriteRenderer[] mechArmLowerSR = new SpriteRenderer[MechArmCount];
        private SpriteRenderer[] mechArmTipSR = new SpriteRenderer[MechArmCount];
        private float[] mechArmSides = { -1f, 1f, -1f, 1f, -1f, 1f };
        private float[] mechArmPhases = { 0.2f, 1.4f, 2.8f, 3.9f, 4.8f, 5.7f };

        // 8 Long Blue Flank Ribbon-Fins
        private const int TendrilCount = 8;
        private const int SegsPerTendril = 8;
        private TailSegment[][] tendrils = new TailSegment[TendrilCount][];
        private Mesh[] tendrilMeshes = new Mesh[TendrilCount];
        private Vector3[][] tendrilVerts = new Vector3[TendrilCount][];
        private Color[][] tendrilCols = new Color[TendrilCount][];
        private int[] tendrilAnchorChunks = { 4, 4, 7, 7, 11, 11, 15, 15 };
        private float[] tendrilSides = { -1f, 1f, -1f, 1f, -1f, 1f, -1f, 1f };

        // Tail Sensory Bristles along the whip tail
        private const int BristleCount = 18;
        private Transform[] bristleTrs = new Transform[BristleCount];

        private readonly List<Texture2D> textures = new List<Texture2D>();
        private readonly List<Sprite> sprites = new List<Sprite>();

        private Color deepSkin = new Color(0.045f, 0.035f, 0.06f, 1f);
        private Color industrialSteel = new Color(0.36f, 0.38f, 0.42f, 1f);
        private Color darkSteel = new Color(0.20f, 0.22f, 0.26f, 1f);
        private Color hydraulicRod = new Color(0.72f, 0.76f, 0.82f, 1f);
        private Color ribbonBlue = new Color(0.18f, 0.42f, 0.95f, 1f);
        private Color opticCyan = new Color(0.15f, 0.95f, 0.92f, 1f);

        public void Init(Leviathan leviathan)
        {
            this.lev = leviathan;
            lifeBar = gameObject.AddComponent<RWLifeBar>();
            lifeBar.Init(leviathan, 52f, 5f);
            CreateVisuals();
        }

        private void OnDestroy()
        {
            if (bodyMesh != null) Destroy(bodyMesh);
            if (bodyMat != null) Destroy(bodyMat);
            if (tendrilMat != null) Destroy(tendrilMat);
            for (int i = 0; i < tendrilMeshes.Length; i++)
                if (tendrilMeshes[i] != null) Destroy(tendrilMeshes[i]);
            foreach (Sprite s in sprites) if (s != null) Destroy(s);
            foreach (Texture2D t in textures) if (t != null) Destroy(t);
        }

        public void UpdateTick()
        {
            Vector2 fwd = lev.lookDir;

            for (int t = 0; t < TendrilCount; t++)
            {
                int cIdx = tendrilAnchorChunks[t];
                Vector2 cPos = lev.chunks[cIdx].pos;
                float side = tendrilSides[t];
                Vector2 perp = new Vector2(-fwd.y, fwd.x) * side;
                Vector2 anchor = cPos + perp * (lev.chunks[cIdx].rad * 0.95f);

                for (int s = 0; s < SegsPerTendril; s++)
                {
                    Vector2 parent = (s == 0) ? anchor : tendrils[t][s - 1].pos;
                    float wave = Mathf.Sin(lev.swimCycle * 0.85f - t * 0.75f - s * 0.45f) * 2.2f;
                    Vector2 drag = -fwd * 1.15f + perp * (wave * 0.45f) + Vector2.up * (Mathf.Sin(lev.swimCycle + s) * 0.35f);
                    tendrils[t][s].Update(parent, drag, lev.room.gravity * 0.02f, lev.room);
                }
            }
        }

        public void DrawSprites(float timeStacker)
        {
            if (lifeBar != null) lifeBar.DrawBar();
            int n = lev.chunks.Length;

            for (int i = 0; i < n; i++)
            {
                Vector2 p = Vector2.Lerp(lev.chunks[i].lastPos, lev.chunks[i].pos, timeStacker);
                Vector2 tang = i == 0 ? (lev.chunks[0].pos - lev.chunks[1].pos) : (lev.chunks[i - 1].pos - lev.chunks[i].pos);
                if (tang.sqrMagnitude < 0.0001f) tang = Vector2.right;
                tang.Normalize();
                Vector2 perp = new Vector2(-tang.y, tang.x);

                float rad = lev.chunks[i].rad;
                bodyVerts[i * 2] = p + perp * rad;
                bodyVerts[i * 2 + 1] = p - perp * rad;

                Color c = Color.white;
                if (lev.armorFlashTimer > 0) c = Color.Lerp(c, Color.white * 1.8f, 0.45f);
                bodyCols[i * 2] = c;
                bodyCols[i * 2 + 1] = c;
            }
            bodyMesh.vertices = bodyVerts;
            bodyMesh.colors = bodyCols;
            bodyMesh.RecalculateBounds();

            Vector2 fwd = Vector2.Lerp(lev.lastLookDir, lev.lookDir, timeStacker);
            if (fwd.sqrMagnitude < 0.0001f) fwd = Vector2.right;
            fwd.Normalize();

            // 8 Long Blue Flank Ribbon-Fins
            for (int t = 0; t < TendrilCount; t++)
            {
                int cIdx = tendrilAnchorChunks[t];
                Vector2 cPos = Vector2.Lerp(lev.chunks[cIdx].lastPos, lev.chunks[cIdx].pos, timeStacker);
                Vector2 sidePerp = new Vector2(-fwd.y, fwd.x) * tendrilSides[t];
                Vector2 root = cPos + sidePerp * (lev.chunks[cIdx].rad * 0.95f);

                for (int s = 0; s < SegsPerTendril; s++)
                {
                    Vector2 prev = (s == 0) ? root : Vector2.Lerp(tendrils[t][s - 1].lastPos, tendrils[t][s - 1].pos, timeStacker);
                    Vector2 cur = Vector2.Lerp(tendrils[t][s].lastPos, tendrils[t][s].pos, timeStacker);
                    Vector2 d = cur - prev;
                    if (d.sqrMagnitude < 0.0001f) d = Vector2.right;
                    Vector2 nrm = new Vector2(-d.y, d.x).normalized;

                    float frac = (float)s / (SegsPerTendril - 1);
                    float w = Mathf.Lerp(4.8f, 1.0f, frac);

                    tendrilVerts[t][s * 2] = cur + nrm * w;
                    tendrilVerts[t][s * 2 + 1] = cur - nrm * w;

                    Color rCol = Color.Lerp(ribbonBlue, new Color(0.10f, 0.25f, 0.65f, 0.85f), frac);
                    tendrilCols[t][s * 2] = rCol;
                    tendrilCols[t][s * 2 + 1] = rCol;
                }
                tendrilMeshes[t].vertices = tendrilVerts[t];
                tendrilMeshes[t].colors = tendrilCols[t];
                tendrilMeshes[t].RecalculateBounds();
            }

            // Tail Sensory Bristles along the whip tail
            for (int b = 0; b < BristleCount; b++)
            {
                int cIdx = 16 + (b / 2);
                if (cIdx >= n - 1) cIdx = n - 2;
                float side = (b % 2 == 0) ? -1f : 1f;

                Vector2 p0 = Vector2.Lerp(lev.chunks[cIdx].lastPos, lev.chunks[cIdx].pos, timeStacker);
                Vector2 p1 = Vector2.Lerp(lev.chunks[cIdx + 1].lastPos, lev.chunks[cIdx + 1].pos, timeStacker);
                Vector2 spineTan = (p1 - p0).normalized;
                Vector2 spineNrm = new Vector2(-spineTan.y, spineTan.x) * side;

                float sway = Mathf.Sin(lev.swimCycle * 1.4f + b * 0.7f) * 18f;
                float rot = Mathf.Atan2(spineNrm.y, spineNrm.x) * Mathf.Rad2Deg + side * (32f + sway);
                Vector2 root = p0 + spineNrm * lev.chunks[cIdx].rad;

                bristleTrs[b].position = new Vector3(root.x, root.y, -0.76f);
                bristleTrs[b].rotation = Quaternion.Euler(0f, 0f, rot - 90f);
            }

            // Thick Rectangular Industrial Compactor Jaws (with facingSign hysteresis)
            Vector2 hPos = Vector2.Lerp(lev.Head.lastPos, lev.Head.pos, timeStacker);
            bool midBite = lev.state == LeviathanState.JawWindup || lev.state == LeviathanState.BiteClamp;
            if (!midBite && Mathf.Abs(fwd.x) > 0.28f)
                facingSign = fwd.x >= 0 ? 1f : -1f;

            Vector2 up = new Vector2(-fwd.y, fwd.x) * facingSign;
            float ang = Mathf.Atan2(fwd.y, fwd.x) * Mathf.Rad2Deg;

            chassisTr.position = new Vector3(hPos.x + fwd.x * 12f, hPos.y + fwd.y * 12f, -0.90f);
            chassisTr.rotation = Quaternion.Euler(0f, 0f, ang);
            optSensorTr.position = new Vector3(hPos.x + fwd.x * 22f + up.x * 26f, hPos.y + fwd.y * 22f + up.y * 26f, -0.94f);

            float reachOut = 28f + lev.jawExtension * 42f;
            float spread = 24f + lev.jawOpen * 46f;
            float jawTilt = lev.jawOpen * 22f;

            Vector2 topJawPos = hPos + fwd * reachOut + up * spread;
            Vector2 botJawPos = hPos + fwd * reachOut - up * spread;

            jawTopTr.position = new Vector3(topJawPos.x, topJawPos.y, -0.92f);
            jawTopTr.rotation = Quaternion.Euler(0f, 0f, ang + facingSign * jawTilt);
            jawTopSR.flipY = facingSign < 0;

            jawBotTr.position = new Vector3(botJawPos.x, botJawPos.y, -0.92f);
            jawBotTr.rotation = Quaternion.Euler(0f, 0f, ang - facingSign * jawTilt);
            jawBotSR.flipY = facingSign > 0;

            PositionRod(scissorStruts[0], hPos + up * 22f, topJawPos - fwd * 22f, 8.5f, -0.89f);
            PositionRod(scissorStruts[1], hPos - up * 22f, botJawPos - fwd * 22f, 8.5f, -0.89f);
            PositionRod(scissorStruts[2], hPos + fwd * 14f + up * 16f, topJawPos - fwd * 8f, 7.0f, -0.89f);
            PositionRod(scissorStruts[3], hPos + fwd * 14f - up * 16f, botJawPos - fwd * 8f, 7.0f, -0.89f);

            Color metalTint = lev.armorFlashTimer > 0 ? Color.white : industrialSteel;
            jawTopSR.color = metalTint;
            jawBotSR.color = metalTint;
            chassisSR.color = darkSteel;

            // 6 Jointed Mechanical Robotic Arms anchored neatly on the slimmer armored neck rim
            for (int m = 0; m < MechArmCount; m++)
            {
                float side = mechArmSides[m];
                int attachChunk = m / 2;
                Vector2 cPos = Vector2.Lerp(lev.chunks[attachChunk].lastPos, lev.chunks[attachChunk].pos, timeStacker);
                Vector2 throatUp = up * side;

                float neckRad = lev.chunks[attachChunk].rad;
                Vector2 shoulder = cPos + fwd * (10f - attachChunk * 14f) + throatUp * (neckRad * 0.90f);

                float armFlex = Mathf.Sin(lev.swimCycle * 1.2f + mechArmPhases[m]) * 18f;
                float armBaseDeg = ang + side * (75f + armFlex);

                Vector2 elbow = shoulder + new Vector2(Mathf.Cos(armBaseDeg * Mathf.Deg2Rad), Mathf.Sin(armBaseDeg * Mathf.Deg2Rad)) * 28f;
                float armTipDeg = armBaseDeg - side * (45f + armFlex * 0.5f);
                Vector2 wrist = elbow + new Vector2(Mathf.Cos(armTipDeg * Mathf.Deg2Rad), Mathf.Sin(armTipDeg * Mathf.Deg2Rad)) * 24f;

                PositionRod(mechArmUpper[m], shoulder, elbow, 5.2f, -0.92f);
                PositionRod(mechArmLower[m], elbow, wrist, 4.0f, -0.92f);
                mechArmTips[m].position = new Vector3(wrist.x, wrist.y, -0.94f);
            }
        }

        private static void PositionRod(Transform rod, Vector2 a, Vector2 b, float thick, float z)
        {
            Vector2 d = b - a;
            rod.position = new Vector3((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, z);
            rod.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
            rod.localScale = new Vector3(thick, d.magnitude + 2f, 1f);
        }

        private void CreateVisuals()
        {
            Texture2D bodyTex = CreateCyberBioluminescentSkin(128, 512);

            GameObject go = new GameObject("LeviathanColossusBody");
            go.transform.SetParent(transform);
            go.transform.position = new Vector3(0f, 0f, -0.80f);

            bodyMat = new Material(Shader.Find("Sprites/Default"));
            bodyMat.mainTexture = bodyTex;
            bodyMesh = new Mesh();
            bodyMesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = bodyMat;
            mr.sortingOrder = 1;

            int n = lev.chunks.Length;
            bodyVerts = new Vector3[n * 2];
            bodyUVs = new Vector2[n * 2];
            bodyCols = new Color[n * 2];
            int[] tris = new int[(n - 1) * 6];
            int k = 0;
            for (int i = 0; i < n - 1; i++)
            {
                int b = i * 2;
                tris[k++] = b; tris[k++] = b + 2; tris[k++] = b + 1;
                tris[k++] = b + 1; tris[k++] = b + 2; tris[k++] = b + 3;

                float v = (float)i / (n - 1);
                bodyUVs[i * 2] = new Vector2(0f, v);
                bodyUVs[i * 2 + 1] = new Vector2(1f, v);
            }
            bodyUVs[(n - 1) * 2] = new Vector2(0f, 1f);
            bodyUVs[(n - 1) * 2 + 1] = new Vector2(1f, 1f);

            bodyMesh.vertices = bodyVerts;
            bodyMesh.uv = bodyUVs;
            bodyMesh.colors = bodyCols;
            bodyMesh.triangles = tris;

            tendrilMat = new Material(Shader.Find("Sprites/Default"));
            tendrilMat.color = Color.white;

            for (int t = 0; t < TendrilCount; t++)
            {
                tendrils[t] = new TailSegment[SegsPerTendril];
                Vector2 cur = lev.chunks[tendrilAnchorChunks[t]].pos;
                for (int s = 0; s < SegsPerTendril; s++)
                {
                    cur += new Vector2(-26f, 0f);
                    tendrils[t][s] = new TailSegment(cur, 3.8f, 30f);
                }

                GameObject tgo = new GameObject("BlueRibbonFin_" + t);
                tgo.transform.SetParent(transform);
                tgo.transform.position = new Vector3(0f, 0f, -0.74f);

                Mesh tm = new Mesh();
                tm.MarkDynamic();
                tendrilMeshes[t] = tm;
                tgo.AddComponent<MeshFilter>().sharedMesh = tm;
                MeshRenderer tmr = tgo.AddComponent<MeshRenderer>();
                tmr.sharedMaterial = tendrilMat;
                tmr.sortingOrder = 0;

                tendrilVerts[t] = new Vector3[SegsPerTendril * 2];
                tendrilCols[t] = new Color[SegsPerTendril * 2];
                int[] tTris = new int[(SegsPerTendril - 1) * 6];
                int tk = 0;
                for (int s = 0; s < SegsPerTendril - 1; s++)
                {
                    int b = s * 2;
                    tTris[tk++] = b; tTris[tk++] = b + 2; tTris[tk++] = b + 1;
                    tTris[tk++] = b + 1; tTris[tk++] = b + 2; tTris[tk++] = b + 3;
                }
                tm.vertices = tendrilVerts[t];
                tm.colors = tendrilCols[t];
                tm.triangles = tTris;
            }

            Sprite bristleSp = CreatePillSprite(32, new Vector2(0.5f, 0.05f));
            for (int b = 0; b < BristleCount; b++)
                bristleTrs[b] = MakePart("WhipBristle_" + b, bristleSp, deepSkin, new Vector3(3.0f, Random.Range(18f, 36f), 1f), 0, out _);

            // Thicker Heavy Compactor Jaws (114 x 58) & Armored Chassis
            Sprite rectJawSp = CreateRectangularIndustrialJawSprite(64);
            Sprite chassisSp = CreateRectangularChassisSprite(64);
            Sprite optSensorSp = CreateOpticSensorClusterSprite(32);
            Sprite rodCenterSp = CreatePillSprite(32, new Vector2(0.5f, 0.5f));
            Sprite sensorTipSp = CreateCircleSprite(16);

            chassisTr = MakePart("LevChassis", chassisSp, darkSteel, new Vector3(84f, 54f, 1f), 2, out chassisSR);
            optSensorTr = MakePart("LevOpticSensors", optSensorSp, opticCyan, new Vector3(16f, 16f, 1f), 4, out _);
            jawTopTr = MakePart("LevJawTop", rectJawSp, industrialSteel, new Vector3(114f, 58f, 1f), 3, out jawTopSR);
            jawBotTr = MakePart("LevJawBot", rectJawSp, industrialSteel, new Vector3(114f, 58f, 1f), 3, out jawBotSR);

            for (int i = 0; i < 4; i++)
                scissorStruts[i] = MakePart("LevScissorStrut_" + i, rodCenterSp, hydraulicRod, Vector3.one, 2, out _);

            for (int m = 0; m < MechArmCount; m++)
            {
                mechArmUpper[m] = MakePart("MechArmU_" + m, rodCenterSp, darkSteel, Vector3.one, 4, out mechArmUpperSR[m]);
                mechArmLower[m] = MakePart("MechArmL_" + m, rodCenterSp, hydraulicRod, Vector3.one, 4, out mechArmLowerSR[m]);
                mechArmTips[m] = MakePart("MechArmTip_" + m, sensorTipSp, opticCyan, new Vector3(8f, 8f, 1f), 5, out mechArmTipSR[m]);
            }
        }

        private Texture2D CreateCyberBioluminescentSkin(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < height; y++)
            {
                float ny = (float)y / height;
                for (int x = 0; x < width; x++)
                {
                    float nx = (float)x / width;
                    float distFromCenter = Mathf.Abs(nx - 0.5f) * 2f;

                    Color col = deepSkin;

                    if (y % 28 < 3 && distFromCenter < 0.85f && ny < 0.75f)
                        col = new Color(0.02f, 0.02f, 0.03f, 1f);

                    float circuit1 = Mathf.PerlinNoise(nx * 8f + 1.2f, ny * 32f);
                    float circuit2 = Mathf.PerlinNoise(nx * 14f + 5.5f, ny * 50f);
                    bool isCircuit = Mathf.Abs(circuit1 - 0.52f) < 0.045f && ny < 0.88f;
                    bool isCell = circuit2 > 0.66f && distFromCenter < 0.70f && ny < 0.88f;

                    if (isCircuit || isCell)
                        col = Color.Lerp(opticCyan, ribbonBlue, circuit2);

                    col = Color.Lerp(col, deepSkin * 0.4f, distFromCenter * 0.45f);
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            textures.Add(tex);
            return tex;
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

        private Sprite RegisterSprite(Texture2D tex, Vector2 pivot)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            textures.Add(tex);
            Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, tex.width);
            sprites.Add(s);
            return s;
        }

        private Sprite CreateRectangularIndustrialJawSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size / 2, TextureFormat.RGBA32, false);
            int w = tex.width;
            int h = tex.height;
            float aa = 1.5f / h;

            for (int y = 0; y < h; y++)
            {
                float ny = (y + 0.5f) / h;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x + 0.5f) / w;
                    float top = (nx > 0.78f) ? Mathf.Lerp(0.95f, 0.44f, (nx - 0.78f) / 0.22f) : 0.95f;
                    float bot = 0.06f;

                    float d = Mathf.Max(Mathf.Max(0.04f - nx, nx - 0.97f), Mathf.Max(bot - ny, ny - top));

                    // Rivets / bolt recesses
                    d = Mathf.Max(d, 0.075f - Vector2.Distance(new Vector2(nx, ny), new Vector2(0.80f, 0.52f)));
                    d = Mathf.Max(d, 0.075f - Vector2.Distance(new Vector2(nx, ny), new Vector2(0.55f, 0.52f)));
                    d = Mathf.Max(d, 0.075f - Vector2.Distance(new Vector2(nx, ny), new Vector2(0.30f, 0.52f)));

                    // Serrated industrial crusher teeth along inner biting edge
                    if (ny < 0.28f && nx > 0.16f && ((x / 6) % 2 == 0))
                        d = Mathf.Max(d, 0.28f - ny);

                    float a = Mathf.Clamp01(0.5f - d / aa);
                    float shade = Mathf.Lerp(0.75f, 1.05f, ny);
                    tex.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            }
            return RegisterSprite(tex, new Vector2(0.20f, 0.45f));
        }

        private Sprite CreateRectangularChassisSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float aa = 1.5f / size;
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size;
                    float d = Mathf.Max(Mathf.Max(0.08f - nx, nx - 0.92f), Mathf.Max(0.10f - ny, ny - 0.90f));
                    if (nx > 0.75f)
                    {
                        d = Mathf.Max(d, ny - 0.80f);
                        d = Mathf.Max(d, 0.20f - ny);
                    }
                    float a = Mathf.Clamp01(0.5f - d / aa);
                    float shade = Mathf.Lerp(0.82f, 1.0f, ny);
                    tex.SetPixel(x, y, new Color(shade, shade, shade, a));
                }
            }
            return RegisterSprite(tex, new Vector2(0.45f, 0.5f));
        }

        private Sprite CreateOpticSensorClusterSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float aa = 1.4f / size;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                    float d = Vector2.Distance(p, new Vector2(0.35f, 0.65f)) - 0.22f;
                    d = Mathf.Min(d, Vector2.Distance(p, new Vector2(0.70f, 0.65f)) - 0.20f);
                    d = Mathf.Min(d, Vector2.Distance(p, new Vector2(0.50f, 0.32f)) - 0.22f);
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(0.5f - d / aa)));
                }
            return RegisterSprite(tex, new Vector2(0.5f, 0.5f));
        }

        private Sprite CreatePillSprite(int size, Vector2 pivot)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float rx = size * 0.45f, ry = size * 0.48f, cx = size * 0.5f, cy = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt(Mathf.Pow((x + 0.5f - cx) / rx, 2) + Mathf.Pow((y + 0.5f - cy) / ry, 2));
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((1f - d) * 12f)));
                }
            return RegisterSprite(tex, pivot);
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
