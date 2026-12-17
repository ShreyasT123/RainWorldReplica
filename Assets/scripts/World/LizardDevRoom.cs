using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    [System.Serializable]
    public class LizardDevRoomSettings
    {
        public int width = 132;
        public int height = 60;
        [Range(0.1f, 2.0f)] public float gravity = 0.9f;
        public bool includeWaterPool = false;
        public float waterLevelTiles = 3.85f;
        public bool showTileGrid = true;
    }

    /// <summary>
    /// Builds a 132x60 multi-zone lizard & slugcat test gym with hurdles, ramps,
    /// staggered platforms, poles, 1-tile/2-tile tunnels, climbable pillars/ceilings,
    /// high drop cliffs, and an optional sloped water basin.
    /// </summary>
    public static class LizardDevRoomBuilder
    {
        private const string VisualRootName = "LizardDevRoomVisuals";

        public static void Build(RWRoom room, LizardDevRoomSettings settings, List<Object> ownedAssets)
        {
            if (room == null) return;
            if (settings == null) settings = new LizardDevRoomSettings();

            Transform existing = room.transform.Find(VisualRootName);
            if (existing != null) Object.Destroy(existing.gameObject);
            CleanupAssets(ownedAssets);

            int w = Mathf.Max(132, settings.width);
            int h = Mathf.Max(60, settings.height);

            room.width = w;
            room.height = h;
            room.gravity = settings.gravity;
            room.hasWater = settings.includeWaterPool;
            room.waterLevel = settings.includeWaterPool ? settings.waterLevelTiles * RWRoom.TileSize : -100f;
            room.openSky = false;
            room.theme = RoomTheme.Outskirts;
            room.tiles = new Tile[w, h];
            room.creatures.Clear();

            CarveGeometry(room, w, h);

            GameObject visualRoot = new GameObject(VisualRootName);
            visualRoot.transform.SetParent(room.transform, false);

            CreateMeshLayer(visualRoot.transform, "DevBackdrop", 20f, -100, BuildBackdropMesh(w, h, settings.showTileGrid), ownedAssets);
            CreateMeshLayer(visualRoot.transform, "DevWhiteChamberPanel", 15f, -50, BuildWhiteChamberBackdropMesh(), ownedAssets);
            CreateMeshLayer(visualRoot.transform, "DevTerrain", 0f, 0, BuildTerrainMesh(room, w, h), ownedAssets);
            CreateMeshLayer(visualRoot.transform, "DevProps", 1f, -10, BuildPropsMesh(room, w, h), ownedAssets);

            if (room.hasWater)
                CreateMeshLayer(visualRoot.transform, "DevWater", -1.5f, 15, BuildWaterMesh(room, w), ownedAssets);
        }

        private static Mesh BuildWhiteChamberBackdropMesh()
        {
            var v = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            float ts = RWRoom.TileSize;
            float x0 = 86f * ts, x1 = 100f * ts, y0 = 3f * ts, y1 = 16f * ts;

            // Detailed slate panel backdrop inside the White Lizard mini-room to test camo blending
            AddQuad(v, c, t, x0, y0, x1, y1, new Color(0.22f, 0.025f, 0.035f, 1f), new Color(0.38f, 0.045f, 0.055f, 1f));
            Color panelLine = new Color(0.72f, 0.12f, 0.14f, 0.65f);
            for (float gx = x0 + ts; gx < x1; gx += ts * 2f)
                AddQuad(v, c, t, gx, y0, gx + 2f, y1, panelLine, panelLine);
            for (float gy = y0 + ts; gy < y1; gy += ts * 2f)
                AddQuad(v, c, t, x0, gy, x1, gy + 2f, panelLine, panelLine);

            Mesh m = new Mesh();
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return m;
        }

        private static void CarveGeometry(RWRoom room, int w, int h)
        {
            SetSolidRect(room, 0, 0, w, 3);
            SetSolidRect(room, 0, h - 3, w, 3);
            SetSolidRect(room, 0, 0, 2, h);
            SetSolidRect(room, w - 2, 0, 2, h);

            // ZONE 1 (x = 2..29): Step Hurdles, Pyramid Slopes & Green Runway
            SetSolidRect(room, 11, 3, 2, 1);
            SetSolidRect(room, 16, 3, 2, 2);
            room.tiles[20, 3].type = TileType.SlopeUpRight;
            SetSolidRect(room, 21, 3, 1, 1);
            room.tiles[21, 4].type = TileType.SlopeUpRight;
            SetSolidRect(room, 22, 3, 1, 2);
            room.tiles[22, 5].type = TileType.SlopeUpRight;
            SetSolidRect(room, 23, 3, 3, 3);
            room.tiles[26, 5].type = TileType.SlopeUpLeft;
            SetSolidRect(room, 26, 3, 1, 2);
            room.tiles[27, 4].type = TileType.SlopeUpLeft;
            SetSolidRect(room, 27, 3, 1, 1);
            room.tiles[28, 3].type = TileType.SlopeUpLeft;

            for (int x = 7; x <= 16; x++) room.tiles[x, 10].type = TileType.Platform;
            for (int y = 3; y <= 18; y++) room.tiles[14, y].verticalPole = true;
            for (int x = 9; x <= 25; x++) room.tiles[x, 14].horizontalPole = true;

            // ZONE 2 (x = 30..52): Cliff Drop, Pole Forest & Platform Hurdles (Pink)
            SetSolidRect(room, 34, 3, 6, 16);
            for (int y = 3; y <= 26; y++) room.tiles[32, y].verticalPole = true;
            for (int y = 3; y <= 28; y++) room.tiles[42, y].verticalPole = true;
            for (int y = 3; y <= 28; y++) room.tiles[48, y].verticalPole = true;

            for (int x = 29; x <= 33; x++) room.tiles[x, 11].type = TileType.Platform;
            for (int x = 40; x <= 46; x++) room.tiles[x, 9].type = TileType.Platform;
            for (int x = 44; x <= 51; x++) room.tiles[x, 15].type = TileType.Platform;
            for (int x = 32; x <= 40; x++) room.tiles[x, 24].type = TileType.Platform;
            for (int x = 32; x <= 53; x++) room.tiles[x, 21].horizontalPole = true;
            for (int x = 42; x <= 56; x++) room.tiles[x, 29].horizontalPole = true;

            // ZONE 3 (x = 53..83): Spacious 4-Yellow-Lizard Pack Arena
            SetSolidRect(room, 55, 5, 26, 4); // Lower tunnel roof (top = 9)
            CarveAirRect(room, 61, 5, 3, 4);
            CarveAirRect(room, 72, 5, 3, 4);
            for (int y = 3; y <= 11; y++) room.tiles[62, y].verticalPole = true;
            for (int y = 3; y <= 11; y++) room.tiles[73, y].verticalPole = true;

            SetSolidRect(room, 58, 12, 20, 1); // 1-tile squeeze tunnel (y = 13)
            SetSolidRect(room, 58, 14, 20, 2); // Top = 16

            for (int y = 3; y <= 26; y++) room.tiles[54, y].verticalPole = true;
            for (int y = 3; y <= 26; y++) room.tiles[81, y].verticalPole = true;
            for (int x = 53; x <= 61; x++) room.tiles[x, 20].type = TileType.Platform;
            for (int x = 64; x <= 71; x++) room.tiles[x, 22].type = TileType.Platform;
            for (int x = 74; x <= 82; x++) room.tiles[x, 20].type = TileType.Platform;
            for (int x = 54; x <= 82; x++) room.tiles[x, 26].horizontalPole = true;

            // ZONE 4 (x = 85..101): White Lizard Camouflage Mini-Room
            SetSolidRect(room, 85, 7, 2, 10);  // Left wall (doorway y = 3..6)
            SetSolidRect(room, 100, 7, 2, 10); // Right wall (doorway y = 3..6)
            SetSolidRect(room, 85, 16, 17, 3); // Mini-room ceiling (top = 19)
            CarveAirRect(room, 92, 16, 3, 3);  // Top shaft entrance
            for (int y = 3; y <= 21; y++) room.tiles[93, y].verticalPole = true;
            for (int x = 88; x <= 98; x++) room.tiles[x, 10].horizontalPole = true;
            for (int x = 87; x <= 91; x++) room.tiles[x, 7].type = TileType.Platform;
            for (int x = 95; x <= 99; x++) room.tiles[x, 7].type = TileType.Platform;

            // ZONE 5 (x = 103..119): Cyan Leap Pillars & Ceiling Bridge
            SetSolidRect(room, 104, 12, 3, 26);
            SetSolidRect(room, 117, 12, 3, 26);
            SetSolidRect(room, 104, 38, 16, 3);
            SetSolidRect(room, 110, 22, 4, 3);
            for (int y = 3; y <= 37; y++) room.tiles[115, y].verticalPole = true;
            for (int x = 107; x <= 116; x++) room.tiles[x, 15].horizontalPole = true;
            for (int x = 107; x <= 116; x++) room.tiles[x, 31].horizontalPole = true;

            // ZONE 6 (x = 121..129): Sloped Basin / Optional Water Pool
            CarveAirRect(room, 123, 2, 5, 1);
            SetSolidRect(room, 122, 2, 1, 1);
            room.tiles[122, 3].type = TileType.SlopeUpLeft;
            room.tiles[123, 2].type = TileType.SlopeUpLeft;
            room.tiles[127, 2].type = TileType.SlopeUpRight;
            SetSolidRect(room, 128, 2, 1, 1);
            room.tiles[128, 3].type = TileType.SlopeUpRight;
            for (int x = 123; x <= 127; x++) room.tiles[x, 9].type = TileType.Platform;
            for (int x = 121; x <= 129; x++) room.tiles[x, 14].horizontalPole = true;
        }

        private static void SetSolidRect(RWRoom room, int startX, int startY, int w, int h)
        {
            for (int x = startX; x < startX + w; x++)
                for (int y = startY; y < startY + h; y++)
                    if (room.InBounds(x, y)) room.tiles[x, y].type = TileType.Solid;
        }

        private static void CarveAirRect(RWRoom room, int startX, int startY, int w, int h)
        {
            for (int x = startX; x < startX + w; x++)
                for (int y = startY; y < startY + h; y++)
                    if (room.InBounds(x, y)) room.tiles[x, y].type = TileType.Air;
        }

        private static void CreateMeshLayer(Transform parent, string name, float z, int sortingOrder, Mesh mesh, List<Object> ownedAssets)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0f, z);

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            Material mat = new Material(Shader.Find("Sprites/Default")) { color = Color.white };
            mr.sharedMaterial = mat;
            mr.sortingOrder = sortingOrder;

            ownedAssets.Add(mesh);
            ownedAssets.Add(mat);
        }

        private static Mesh BuildBackdropMesh(int w, int h, bool showGrid)
        {
            var v = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            float ts = RWRoom.TileSize;
            float maxX = w * ts;
            float maxY = h * ts;

            AddQuad(v, c, t, 0f, 0f, maxX, maxY, new Color(0.18f, 0.21f, 0.25f, 1f), new Color(0.28f, 0.32f, 0.37f, 1f));

            if (showGrid)
            {
                Color minor = new Color(1f, 1f, 1f, 0.04f);
                Color major = new Color(1f, 1f, 1f, 0.11f);
                for (int x = 0; x <= w; x++)
                {
                    Color col = (x % 5 == 0) ? major : minor;
                    AddQuad(v, c, t, x * ts - 0.4f, 0f, x * ts + 0.4f, maxY, col, col);
                }
                for (int y = 0; y <= h; y++)
                {
                    Color col = (y % 5 == 0) ? major : minor;
                    AddQuad(v, c, t, 0f, y * ts - 0.4f, maxX, y * ts + 0.4f, col, col);
                }
            }

            Mesh m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return m;
        }

        private static Mesh BuildTerrainMesh(RWRoom room, int w, int h)
        {
            var v = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            float ts = RWRoom.TileSize;
            Color solidCol = new Color(0.03f, 0.035f, 0.045f, 1f);
            Color whiteChamberWall = new Color(0.62f, 0.045f, 0.06f, 1f);

            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    TileType tt = room.tiles[x, y].type;
                    float x0 = x * ts, y0 = y * ts, x1 = x0 + ts, y1 = y0 + ts;
                    Color tileColor = x >= 85 && x <= 101 ? whiteChamberWall : solidCol;
                    if (tt == TileType.Solid)
                        AddQuad(v, c, t, x0, y0, x1, y1, tileColor, tileColor);
                    else if (tt == TileType.SlopeUpRight)
                        AddTri(v, c, t, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), tileColor);
                    else if (tt == TileType.SlopeUpLeft)
                        AddTri(v, c, t, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x0, y1), tileColor);
                }
            }

            Mesh m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return m;
        }

        private static Mesh BuildPropsMesh(RWRoom room, int w, int h)
        {
            var v = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            float ts = RWRoom.TileSize;
            Color platCol = new Color(0.09f, 0.10f, 0.12f, 1f);
            Color poleCol = new Color(0.06f, 0.07f, 0.08f, 1f);
            Color poleHi = new Color(0.24f, 0.28f, 0.33f, 1f);

            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++)
                {
                    Tile tile = room.tiles[x, y];
                    float x0 = x * ts, y0 = y * ts, x1 = x0 + ts, y1 = y0 + ts;
                    if (tile.type == TileType.Platform)
                        AddQuad(v, c, t, x0, y1 - 4f, x1, y1, platCol, platCol);
                    if (tile.verticalPole)
                    {
                        AddQuad(v, c, t, x0 + 8.6f, y0, x0 + 11.4f, y1, poleCol, poleCol);
                        AddQuad(v, c, t, x0 + 8.6f, y0, x0 + 9.3f, y1, poleHi, poleHi);
                    }
                    if (tile.horizontalPole)
                    {
                        AddQuad(v, c, t, x0, y0 + 8.6f, x1, y0 + 11.4f, poleCol, poleCol);
                        AddQuad(v, c, t, x0, y0 + 10.7f, x1, y0 + 11.4f, poleHi, poleHi);
                    }
                }
            }

            Mesh m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return m;
        }

        private static Mesh BuildWaterMesh(RWRoom room, int w)
        {
            var v = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            float maxX = w * RWRoom.TileSize;
            AddQuad(v, c, t, 121f * RWRoom.TileSize, 0f, maxX, room.waterLevel,
                new Color(0.06f, 0.14f, 0.18f, 0.65f), new Color(0.10f, 0.24f, 0.30f, 0.65f));
            AddQuad(v, c, t, 121f * RWRoom.TileSize, room.waterLevel - 3f, maxX, room.waterLevel,
                new Color(0.55f, 0.80f, 0.85f, 0.75f), new Color(0.55f, 0.80f, 0.85f, 0.75f));

            Mesh m = new Mesh();
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return m;
        }

        private static void AddQuad(List<Vector3> v, List<Color> c, List<int> t, float x0, float y0, float x1, float y1, Color bot, Color top)
        {
            int i = v.Count;
            v.Add(new Vector3(x0, y0)); v.Add(new Vector3(x1, y0)); v.Add(new Vector3(x1, y1)); v.Add(new Vector3(x0, y1));
            c.Add(bot); c.Add(bot); c.Add(top); c.Add(top);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        private static void AddTri(List<Vector3> v, List<Color> c, List<int> t, Vector2 a, Vector2 b, Vector2 d, Color col)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(d);
            c.Add(col); c.Add(col); c.Add(col);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        public static void CleanupAssets(List<Object> assets)
        {
            if (assets == null) return;
            for (int i = 0; i < assets.Count; i++)
                if (assets[i] != null) Object.Destroy(assets[i]);
            assets.Clear();
        }
    }
}
