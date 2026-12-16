// ==================== FILE: PolePlantGraphics.cs ====================
using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public class PolePlantGraphics : MonoBehaviour
    {
        private const int FeathersPerSide = 10;

        private PolePlant plant;
        private RWLifeBar lifeBar;
        private Mesh stalkMesh;
        private Vector3[] verts;
        private Color[] cols;
        private Material stalkMat;
        private Transform[] leftLeaves;
        private Transform[] rightLeaves;
        private SpriteRenderer[] leftSRs;
        private SpriteRenderer[] rightSRs;
        private int[] featherNodeIndices;
        private float[] leafBaseLens;
        private readonly List<Texture2D> textures = new List<Texture2D>();
        private readonly List<Sprite> sprites = new List<Sprite>();

        public void Init(PolePlant plant)
        {
            this.plant = plant;
            lifeBar = gameObject.AddComponent<RWLifeBar>();
            lifeBar.Init(plant);
            CreateVisuals();
        }

        private void OnDestroy()
        {
            if (stalkMesh != null) Destroy(stalkMesh);
            if (stalkMat != null) Destroy(stalkMat);
            foreach (Sprite s in sprites) if (s != null) Destroy(s);
            foreach (Texture2D t in textures) if (t != null) Destroy(t);
        }

        public void DrawSprites(float timeStacker)
        {
            if (lifeBar != null) lifeBar.DrawBar();
            int n = plant.nodes.Length;
            bool hidden = plant.state == PolePlantState.Hidden;
            bool retracted = plant.state == PolePlantState.Retracted;

            Color stalkCol = hidden ? new Color(0.18f, 0.11f, 0.11f, 1f) : new Color(0.05f, 0.04f, 0.05f, 1f);

            for (int i = 0; i < n; i++)
            {
                Vector2 p = Vector2.Lerp(plant.lastNodes[i], plant.nodes[i], timeStacker);
                Vector2 tang = (i == 0) ? (plant.nodes[1] - plant.nodes[0]) : (plant.nodes[i] - plant.nodes[i - 1]);
                if (tang.sqrMagnitude < 0.0001f) tang = Vector2.up;
                tang.Normalize();
                Vector2 perp = new Vector2(-tang.y, tang.x) * (hidden ? 1.55f : 1.85f);

                verts[i * 2] = p + perp;
                verts[i * 2 + 1] = p - perp;
                cols[i * 2] = stalkCol;
                cols[i * 2 + 1] = stalkCol;
            }

            for (int i = 0; i < featherNodeIndices.Length; i++)
            {
                int nodeIndex = featherNodeIndices[i];
                Vector2 p = Vector2.Lerp(plant.lastNodes[nodeIndex], plant.nodes[nodeIndex], timeStacker);
                Vector2 tang = plant.nodes[nodeIndex] - plant.nodes[nodeIndex - 1];
                if (tang.sqrMagnitude < 0.0001f) tang = Vector2.up;
                tang.Normalize();

                float t = (float)i / Mathf.Max(1, featherNodeIndices.Length - 1);
                float tangAng = Mathf.Atan2(tang.y, tang.x) * Mathf.Rad2Deg - 90f;
                float openAmt = plant.leafFlare;
                float outAng = Mathf.Lerp(2f, 68f, openAmt);
                float leafW = Mathf.Lerp(0.4f, 2.6f, openAmt);
                float leafL = Mathf.Lerp(1.5f, leafBaseLens[i], openAmt);
                Color featherCol = t < 0.65f
                    ? Color.Lerp(new Color(0.022f, 0.014f, 0.028f), new Color(0.30f, 0.05f, 0.36f), t / 0.65f)
                    : Color.Lerp(new Color(0.30f, 0.05f, 0.36f), new Color(0.18f, 0.27f, 0.11f), (t - 0.65f) / 0.35f);

                leftLeaves[i].gameObject.SetActive(!retracted);
                rightLeaves[i].gameObject.SetActive(!retracted);
                if (retracted) continue;

                leftLeaves[i].position = new Vector3(p.x, p.y, -0.52f);
                leftLeaves[i].rotation = Quaternion.Euler(0f, 0f, tangAng + outAng);
                leftLeaves[i].localScale = new Vector3(leafW, leafL, 1f);
                leftSRs[i].color = Color.Lerp(stalkCol, featherCol, openAmt);

                rightLeaves[i].position = new Vector3(p.x, p.y, -0.52f);
                rightLeaves[i].rotation = Quaternion.Euler(0f, 0f, tangAng - outAng);
                rightLeaves[i].localScale = new Vector3(leafW, leafL, 1f);
                rightSRs[i].color = Color.Lerp(stalkCol, featherCol, openAmt);
            }

            stalkMesh.vertices = verts;
            stalkMesh.colors = cols;
            stalkMesh.RecalculateBounds();
        }

        private void CreateVisuals()
        {
            GameObject go = new GameObject("PolePlantStalk");
            go.transform.SetParent(transform);
            go.transform.position = new Vector3(0f, 0f, -0.50f);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            stalkMat = new Material(Shader.Find("Sprites/Default"));
            stalkMat.color = Color.white;
            mr.sharedMaterial = stalkMat;
            mr.sortingOrder = 0;

            int n = plant.nodes.Length;
            stalkMesh = new Mesh();
            stalkMesh.MarkDynamic();
            verts = new Vector3[n * 2];
            cols = new Color[n * 2];
            int[] tris = new int[(n - 1) * 6];
            int k = 0;
            for (int i = 0; i < n - 1; i++)
            {
                int b = i * 2;
                tris[k++] = b; tris[k++] = b + 2; tris[k++] = b + 1;
                tris[k++] = b + 1; tris[k++] = b + 2; tris[k++] = b + 3;
            }
            stalkMesh.vertices = verts;
            stalkMesh.triangles = tris;
            mf.sharedMesh = stalkMesh;

            Sprite leaf = CreateLeafSprite(32);
            int leafCount = Mathf.Min(FeathersPerSide, n - 1);
            leftLeaves = new Transform[leafCount];
            rightLeaves = new Transform[leafCount];
            leftSRs = new SpriteRenderer[leafCount];
            rightSRs = new SpriteRenderer[leafCount];
            featherNodeIndices = new int[leafCount];
            leafBaseLens = new float[leafCount];

            for (int i = 0; i < leafCount; i++)
            {
                float t = (float)i / Mathf.Max(1, leafCount - 1);
                featherNodeIndices[i] = Mathf.RoundToInt(Mathf.Lerp(1f, n - 1f, t));
                leafBaseLens[i] = t < 0.65f
                    ? Mathf.Lerp(22f, 30f, t / 0.65f)
                    : Mathf.Lerp(32f, 42f, (t - 0.65f) / 0.35f);

                leftLeaves[i] = MakeLeaf("FeatherL" + i, leaf, out leftSRs[i]);
                rightLeaves[i] = MakeLeaf("FeatherR" + i, leaf, out rightSRs[i]);
            }
        }

        private Transform MakeLeaf(string name, Sprite s, out SpriteRenderer sr)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform);
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = 1;
            return go.transform;
        }

        private Sprite CreateLeafSprite(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            {
                float ny = (float)y / size;
                float halfW = Mathf.Sin(ny * Mathf.PI) * 0.42f + (1f - ny) * 0.1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((float)x / size - 0.5f);
                    tex.SetPixel(x, y, nx <= halfW ? Color.white : Color.clear);
                }
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.Apply();
            textures.Add(tex);
            Sprite s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.05f), size);
            sprites.Add(s);
            return s;
        }
    }
}
