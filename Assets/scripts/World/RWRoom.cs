using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public enum TileType { Air, Solid, Platform, SlopeUpRight, SlopeUpLeft }
    public enum RoomTheme { ConnectedWorld, SkyIslands, Metropolis, Shoreline, FivePebbles, Outskirts, SuperstructureCircuit, SuperstructureShaft, SquareMoonChamber }
    public enum ActiveRoomMode { SuperstructureWithMoonBelow, SquareMoonChamber, SuperstructureShaft, SuperstructureCircuit, ConnectedWorld }

    public struct Tile
    {
        public TileType type;
        public bool verticalPole;
        public bool horizontalPole;
        public bool roomConnectorPole;
    }

    public struct LizardTestSpawn
    {
        public LizardSpecies species;
        public Vector2 worldPos;
    }

    public interface IClimbableStructure
    {
        bool TryGetClosestPoint(Vector2 worldPos, float maxDist, out Vector2 closestPoint, out Vector2 tangent);
    }

    public interface IRWRoomRegion
    {
        string RegionName { get; }
        void Build(RWRoom room);
        Vector2 GetPlayerSpawn(RWRoom room);
    }

    public interface IRWRoomUpdatable
    {
        void TickRoomVisuals(RWRoom room, float dt);
        void Cleanup();
    }

    public class ClimbablePolyline : IClimbableStructure
    {
        private readonly Vector2[] points;
        private readonly int segmentCount;

        public ClimbablePolyline(Vector2[] points, int segmentCount)
        {
            this.points = points;
            this.segmentCount = segmentCount;
        }

        public bool TryGetClosestPoint(Vector2 worldPos, float maxDist, out Vector2 closestPoint, out Vector2 tangent)
        {
            closestPoint = Vector2.zero;
            tangent = Vector2.right;
            if (points == null || segmentCount <= 0) return false;

            float bestDistSq = maxDist * maxDist;
            bool found = false;
            int limit = Mathf.Min(segmentCount, points.Length - 1);

            for (int i = 0; i < limit; i++)
            {
                Vector2 a = points[i];
                Vector2 b = points[i + 1];
                Vector2 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                if (lenSq < 0.001f) continue;

                float u = Mathf.Clamp01(Vector2.Dot(worldPos - a, ab) / lenSq);
                Vector2 proj = a + ab * u;
                float dSq = (worldPos - proj).sqrMagnitude;
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    closestPoint = proj;
                    tangent = ab / Mathf.Sqrt(lenSq);
                    found = true;
                }
            }
            return found;
        }
    }

    public class RWRoom : MonoBehaviour
    {
        public const float TileSize = 20f;
        public const int WorldScale = 1;
        public const int LeviathanPoolScale = 1;

        public static readonly Color CharcoalBlack = new Color(4f / 255f, 2f / 255f, 0f, 1f); // #040200

        [Header("Active Room Selection")]
        public ActiveRoomMode activeRoom = ActiveRoomMode.SuperstructureWithMoonBelow;
        public bool useLizardTestMap = false;

        public int width = 250;
        public int height = 70;
        public float gravity = 0.9f;
        public bool hasWater = true;
        public float waterLevel = 13f * TileSize;
        public bool openSky = true;
        public RoomTheme theme = RoomTheme.ConnectedWorld;
        public IList<RWCreature> creatures = new List<RWCreature>();

        [System.NonSerialized] public Tile[,] tiles;

        public IRWRoomRegion ActiveRegion { get; private set; }

        public bool HasSquareMoonChamber { get; private set; }
        public Vector2 MoonChamberCenter { get; private set; }
        public float MoonRailX { get; private set; }
        public float MoonRailMinY { get; private set; }
        public float MoonRailMaxY { get; private set; }
        public float MoonRailBottomY { get; private set; }

        private readonly List<IClimbableStructure> climbables = new List<IClimbableStructure>();
        private readonly List<IRWRoomUpdatable> updatables = new List<IRWRoomUpdatable>();
        private readonly List<GameObject> createdLayers = new List<GameObject>();
        private readonly List<Mesh> createdMeshes = new List<Mesh>();
        private readonly List<Material> createdMaterials = new List<Material>();
        private readonly List<Texture2D> createdTextures = new List<Texture2D>();
        private readonly List<Sprite> createdSprites = new List<Sprite>();

        public Vector2 TestMapPlayerSpawn
        {
            get
            {
                if (ActiveRegion != null)
                    return ActiveRegion.GetPlayerSpawn(this);
                return FivePebblesRegion.GetSpawnForMode(this, activeRoom);
            }
        }

        public LizardTestSpawn[] GetLizardTestSpawns() => System.Array.Empty<LizardTestSpawn>();

        // ==================== MODULAR BUILDER ENTRYPOINTS ====================

        public void BuildRegion(IRWRoomRegion region)
        {
            if (region == null) return;
            ActiveRegion = region;
            region.Build(this);
        }

        public void BeginRoomBuild(int newWidth, int newHeight, float newGravity, bool waterEnabled, float newWaterLevel, bool isOpenSky, RoomTheme newTheme)
        {
            ClearVisuals();
            creatures.Clear();
            width = newWidth;
            height = newHeight;
            gravity = newGravity;
            hasWater = waterEnabled;
            waterLevel = newWaterLevel;
            openSky = isOpenSky;
            theme = newTheme;
            tiles = new Tile[width, height];
        }

        public void SetMoonChamberAnchors(Vector2 center, float railX, float railMinY, float railMaxY, float railBottomY)
        {
            HasSquareMoonChamber = true;
            MoonChamberCenter = center;
            MoonRailX = railX;
            MoonRailMinY = railMinY;
            MoonRailMaxY = railMaxY;
            MoonRailBottomY = railBottomY;
        }

        // Backward-compatible wrappers forwarding to FivePebblesRegion
        public void BuildSuperstructureWithMoonBelow() => BuildRegion(new FivePebblesRegion(ActiveRoomMode.SuperstructureWithMoonBelow));
        public void BuildSquareMoonChamberRoom() => BuildRegion(new FivePebblesRegion(ActiveRoomMode.SquareMoonChamber));
        public void BuildSuperstructureShaftRoom() => BuildRegion(new FivePebblesRegion(ActiveRoomMode.SuperstructureShaft));
        public void BuildSuperstructureCircuitRoom() => BuildRegion(new FivePebblesRegion(ActiveRoomMode.SuperstructureCircuit));
        public void BuildConnectedWorld() => BuildRegion(new FivePebblesRegion(activeRoom));
        public void BuildLizardTestMap() => BuildConnectedWorld();

        // ==================== SHARED REGISTRATION & ASSET TRACKING ====================

        public void RegisterClimbable(IClimbableStructure climbable)
        {
            if (climbable != null && !climbables.Contains(climbable))
                climbables.Add(climbable);
        }

        public void UnregisterClimbable(IClimbableStructure climbable)
        {
            if (climbable != null)
                climbables.Remove(climbable);
        }

        public void RegisterUpdatable(IRWRoomUpdatable updatable)
        {
            if (updatable != null && !updatables.Contains(updatable))
                updatables.Add(updatable);
        }

        public GameObject CreateColoredLayer(string layerName, float zPos, int sortOrder, Mesh mesh)
        {
            GameObject go = new GameObject(layerName);
            go.transform.SetParent(transform);
            go.transform.position = new Vector3(0f, 0f, zPos);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            Material mat = new Material(Shader.Find("Sprites/Default")) { color = Color.white };
            mr.sharedMaterial = mat;
            mr.sortingOrder = sortOrder;

            createdLayers.Add(go);
            createdMeshes.Add(mesh);
            createdMaterials.Add(mat);
            return go;
        }

        public GameObject CreateSpriteLayer(string layerName, Vector3 localPos, int sortOrder, Sprite sprite, Texture2D ownedTex = null)
        {
            GameObject go = new GameObject(layerName);
            go.transform.SetParent(transform);
            go.transform.localPosition = localPos;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortOrder;

            createdLayers.Add(go);
            if (sprite != null) createdSprites.Add(sprite);
            if (ownedTex != null) createdTextures.Add(ownedTex);
            return go;
        }

        public void TrackGeneratedObject(GameObject go) { if (go != null) createdLayers.Add(go); }
        public void TrackGeneratedSprite(Sprite s) { if (s != null) createdSprites.Add(s); }
        public void TrackGeneratedTexture(Texture2D tex) { if (tex != null) createdTextures.Add(tex); }

        public void SetSolidRect(int startX, int startY, int w, int h)
        {
            for (int x = startX; x < startX + w; x++)
                for (int y = startY; y < startY + h; y++)
                    if (InBounds(x, y)) tiles[x, y].type = TileType.Solid;
        }

        public void CarveAirRect(int startX, int startY, int w, int h)
        {
            for (int x = startX; x < startX + w; x++)
                for (int y = startY; y < startY + h; y++)
                    if (InBounds(x, y)) tiles[x, y].type = TileType.Air;
        }

        public Mesh BuildPureBlackTerrainMesh()
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> t = new List<int>();
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    TileType tt = tiles[x, y].type;
                    float x0 = x * TileSize, y0 = y * TileSize, x1 = x0 + TileSize, y1 = y0 + TileSize;
                    if (tt == TileType.Solid) AddColoredQuad(v, c, t, x0, y0, x1, y1, CharcoalBlack);
                    else if (tt == TileType.SlopeUpRight) AddColoredTri(v, c, t, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), CharcoalBlack);
                    else if (tt == TileType.SlopeUpLeft) AddColoredTri(v, c, t, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x0, y1), CharcoalBlack);
                }
            }
            Mesh m = CreateRoomMesh();
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return m;
        }

        public Mesh BuildPureBlackPropsMesh()
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> t = new List<int>();
            Color poleEdge = new Color(0.08f, 0.075f, 0.07f, 1f);
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    Tile tile = tiles[x, y];
                    float x0 = x * TileSize, y0 = y * TileSize, x1 = x0 + TileSize, y1 = y0 + TileSize;
                    if (tile.type == TileType.Platform) AddColoredQuad(v, c, t, x0, y1 - 4f, x1, y1, CharcoalBlack);
                    if (tile.verticalPole)
                    {
                        AddColoredQuad(v, c, t, x0 + 8.6f, y0, x0 + 11.4f, y1, CharcoalBlack);
                        AddColoredQuad(v, c, t, x0 + 8.6f, y0, x0 + 9.2f, y1, poleEdge);
                    }
                    if (tile.horizontalPole)
                    {
                        AddColoredQuad(v, c, t, x0, y0 + 8.6f, x1, y0 + 11.4f, CharcoalBlack);
                        AddColoredQuad(v, c, t, x0, y0 + 10.8f, x1, y0 + 11.4f, poleEdge);
                    }
                }
            }
            Mesh m = CreateRoomMesh();
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return m;
        }

        public static Mesh CreateRoomMesh() => new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };

        public static void AddColoredQuad(List<Vector3> v, List<Color> c, List<int> t, float x0, float y0, float x1, float y1, Color col) =>
            AddColoredQuad(v, c, t, x0, y0, x1, y1, col, col);

        public static void AddColoredQuad(List<Vector3> v, List<Color> c, List<int> t, float x0, float y0, float x1, float y1, Color botCol, Color topCol)
        {
            int i = v.Count;
            v.Add(new Vector3(x0, y0)); v.Add(new Vector3(x1, y0)); v.Add(new Vector3(x1, y1)); v.Add(new Vector3(x0, y1));
            c.Add(botCol); c.Add(botCol); c.Add(topCol); c.Add(topCol);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        public static void AddColoredTri(List<Vector3> v, List<Color> c, List<int> t, Vector2 a, Vector2 b, Vector2 d, Color col)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(d);
            c.Add(col); c.Add(col); c.Add(col);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        // ==================== QUERIES & PHYSICS ====================

        public bool TryFindClimbable(Vector2 worldPos, float maxDist, out IClimbableStructure climbable, out Vector2 closestPoint, out Vector2 tangent)
        {
            climbable = null;
            closestPoint = Vector2.zero;
            tangent = Vector2.right;

            float bestDistSq = maxDist * maxDist;
            for (int i = 0; i < climbables.Count; i++)
            {
                if (climbables[i].TryGetClosestPoint(worldPos, maxDist, out Vector2 pt, out Vector2 tan))
                {
                    float dSq = (worldPos - pt).sqrMagnitude;
                    if (dSq <= bestDistSq)
                    {
                        bestDistSq = dSq;
                        climbable = climbables[i];
                        closestPoint = pt;
                        tangent = tan;
                    }
                }
            }
            return climbable != null;
        }

        public void ApplyWaterBuoyancy(BodyChunk chunk, bool isRock = false)
        {
            if (!hasWater || chunk.pos.y >= waterLevel) return;
            if (theme == RoomTheme.ConnectedWorld && chunk.pos.y < 66f * TileSize) return;
            if (isRock) { chunk.vel.y -= gravity * 0.15f; chunk.vel *= 0.88f; return; }
            float depth = Mathf.Clamp01((waterLevel - chunk.pos.y) / 22f);
            chunk.vel.y += gravity * (0.80f + depth * 0.35f);
            chunk.vel *= 0.89f;
        }

        public bool InBounds(int x, int y) => x >= 0 && x < width && y >= 0 && y < height;

        public Tile GetTile(int x, int y)
        {
            if (openSky && y >= height && x >= 80 && x < width) return new Tile { type = TileType.Air };
            if (!InBounds(x, y)) return new Tile { type = TileType.Solid };
            return tiles[x, y];
        }

        public bool IsSolidLike(int x, int y)
        {
            TileType t = GetTile(x, y).type;
            return t == TileType.Solid || t == TileType.SlopeUpRight || t == TileType.SlopeUpLeft;
        }

        public bool IsPointSolid(Vector2 worldPos)
        {
            Vector2Int tc = WorldToTile(worldPos);
            TileType t = GetTile(tc.x, tc.y).type;
            if (t == TileType.Solid) return true;
            if (t == TileType.Air || t == TileType.Platform) return false;
            float lx = worldPos.x - tc.x * TileSize, ly = worldPos.y - tc.y * TileSize;
            return (t == TileType.SlopeUpRight) ? (ly <= lx) : (ly <= TileSize - lx);
        }

        public Vector2Int WorldToTile(Vector2 pos) =>
            new Vector2Int(Mathf.FloorToInt(pos.x / TileSize), Mathf.FloorToInt(pos.y / TileSize));

        public Vector2 TileToWorldCenter(int x, int y) =>
            new Vector2((x + 0.5f) * TileSize, (y + 0.5f) * TileSize);

        public Vector2 SourceTileToWorldCenter(int x, int y) => TileToWorldCenter(x, y);
        public float SourceTileBoundaryToWorldX(int x) => x * TileSize;
        public float SourceTileBoundaryToWorldY(int y) => y * TileSize;

        public bool HasLineOfSight(Vector2 a, Vector2 b)
        {
            Vector2 delta = b - a;
            float dist = delta.magnitude;
            if (dist < 1f) return true;
            int steps = Mathf.CeilToInt(dist / 6f);
            Vector2 step = delta / steps, p = a;
            for (int i = 1; i < steps; i++) { p += step; if (IsPointSolid(p)) return false; }
            return true;
        }

        // ==================== LIFECYCLE ====================

        public void ClearVisuals()
        {
            HasSquareMoonChamber = false;
            climbables.Clear();

            for (int i = 0; i < updatables.Count; i++) updatables[i]?.Cleanup();
            updatables.Clear();

            for (int i = 0; i < createdLayers.Count; i++) if (createdLayers[i] != null) Destroy(createdLayers[i]);
            createdLayers.Clear();
            for (int i = 0; i < createdMeshes.Count; i++) if (createdMeshes[i] != null) Destroy(createdMeshes[i]);
            createdMeshes.Clear();
            for (int i = 0; i < createdMaterials.Count; i++) if (createdMaterials[i] != null) Destroy(createdMaterials[i]);
            createdMaterials.Clear();
            for (int i = 0; i < createdSprites.Count; i++) if (createdSprites[i] != null) Destroy(createdSprites[i]);
            createdSprites.Clear();
            for (int i = 0; i < createdTextures.Count; i++) if (createdTextures[i] != null) Destroy(createdTextures[i]);
            createdTextures.Clear();
        }

        private void OnDestroy() => ClearVisuals();

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < updatables.Count; i++)
                updatables[i]?.TickRoomVisuals(this, dt);
        }
    }
}