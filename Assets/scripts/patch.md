To keep your room designs modular so you never overwrite or lose them, I split **`RWRoom.cs`** into:

1. **`RWRoom.cs`** — The **reusable room engine** (tile grid, physics/water/LOS queries, climbable registry, shared terrain/prop mesh builders, and automatic asset/updatable cleanup). You don't need to edit this file when designing new rooms.
2. **`FivePebblesRegion.cs`** — Your complete **Five Pebbles Region** saved in its own dedicated file (`SuperstructureWithMoonBelow`, `SquareMoonChamber`, `SuperstructureShaft`, `SuperstructureCircuit`, `ConnectedWorld`, circuit layers, neuron murmuration, and atmospheric motes).

Future regions (e.g., `OutskirtsRegion.cs`, `ShorelineRegion.cs`, `LizardGymRegion.cs`) just implement `IRWRoomRegion` in their own file and call `room.BuildRegion(new YourRegion())`. All existing calls in `RWGameManager`, `FivePebbles`, `SlugcatPlayer`, `Lizard`, and `LizardDevRoomBuilder` continue working unchanged.

---

### 1. `RWRoom.cs` (Clean Modular Host)

```csharp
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
```

---

### 2. `FivePebblesRegion.cs` (Saved Modular Region File)

```csharp
using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    /// <summary>
    /// Modular region definition for the Five Pebbles / Superstructure rooms
    /// (SuperstructureWithMoonBelow, SquareMoonChamber, SuperstructureShaft,
    /// SuperstructureCircuit, and ConnectedWorld).
    /// </summary>
    public class FivePebblesRegion : IRWRoomRegion
    {
        private const int RoomConnectorPoleX = 81;
        private const int RoomConnectorPoleBottomY = 16;
        private const int RoomConnectorPoleTopY = 70;

        public readonly ActiveRoomMode mode;
        public string RegionName => "FivePebblesRegion_" + mode;

        public FivePebblesRegion(ActiveRoomMode mode = ActiveRoomMode.SuperstructureWithMoonBelow)
        {
            this.mode = mode;
        }

        public Vector2 GetPlayerSpawn(RWRoom room) => GetSpawnForMode(room, mode);

        public static Vector2 GetSpawnForMode(RWRoom room, ActiveRoomMode mode)
        {
            if (mode == ActiveRoomMode.SuperstructureWithMoonBelow) return room.SourceTileToWorldCenter(34, 101);
            if (mode == ActiveRoomMode.SquareMoonChamber) return room.SourceTileToWorldCenter(34, 42);
            if (mode == ActiveRoomMode.SuperstructureShaft) return room.SourceTileToWorldCenter(34, 35);
            if (mode == ActiveRoomMode.SuperstructureCircuit) return room.SourceTileToWorldCenter(29, 17);
            return room.SourceTileToWorldCenter(10, 87);
        }

        public void Build(RWRoom room)
        {
            switch (mode)
            {
                case ActiveRoomMode.SuperstructureWithMoonBelow:
                    BuildSuperstructureWithMoonBelow(room);
                    break;
                case ActiveRoomMode.SquareMoonChamber:
                    BuildSquareMoonChamberRoom(room);
                    break;
                case ActiveRoomMode.SuperstructureShaft:
                    BuildSuperstructureShaftRoom(room);
                    break;
                case ActiveRoomMode.SuperstructureCircuit:
                    BuildSuperstructureCircuitRoom(room);
                    break;
                default:
                    BuildConnectedWorld(room);
                    break;
            }
        }

        // ==================== ROOM LAYOUTS ====================

        private void BuildSuperstructureWithMoonBelow(RWRoom room)
        {
            const int moonHeight = 66;
            const int shaftHeight = 82;
            room.BeginRoomBuild(68, moonHeight + shaftHeight, 0.9f, false, -100f, false, RoomTheme.SuperstructureShaft);

            CarveSquareMoonChamberTiles(room, 0, 0);
            CarveSuperstructureShaftTiles(room, moonHeight);

            for (int x = 32; x <= 35; x++)
                for (int y = 57; y <= moonHeight + 11; y++)
                    room.tiles[x, y].type = TileType.Air;
            for (int y = 54; y <= moonHeight + 12; y++)
            {
                room.tiles[34, y].verticalPole = true;
                room.tiles[34, y].roomConnectorPole = true;
            }

            RWCircuitArtRenderer.CircuitBackdropResult backdrop =
                RWCircuitArtRenderer.BuildStackedShaftAndMoonBackdrop(room.width, room.height, moonHeight, RWRoom.TileSize);
            room.CreateSpriteLayer("StackedShaftAndMoonBackdrop", new Vector3(0f, 0f, 18f), -90, backdrop.sprite, backdrop.texture);

            room.CreateColoredLayer("SuperstructureShaftDetails", 8f, -35, RWCircuitArtRenderer.BuildSuperstructureShaftDetailMesh(RWRoom.TileSize, moonHeight));
            room.CreateColoredLayer("SquareMoonChamberDetails", 4f, -15, RWCircuitArtRenderer.BuildSquareMoonChamberDetailMesh(RWRoom.TileSize, 0f));
            room.CreateColoredLayer("ForegroundTerrain", 0f, 0, room.BuildPureBlackTerrainMesh());
            room.CreateColoredLayer("PolesAndPlatforms", 1f, -10, room.BuildPureBlackPropsMesh());

            FivePebblesAmbientFX fx = new FivePebblesAmbientFX();
            fx.CreateNeuronMurmuration(room, 26, new Vector2(34f * RWRoom.TileSize, (moonHeight + 38f) * RWRoom.TileSize), moonHeight * RWRoom.TileSize, room.height * RWRoom.TileSize);
            room.RegisterUpdatable(fx);
        }

        private void BuildSquareMoonChamberRoom(RWRoom room)
        {
            room.BeginRoomBuild(68, 66, 0.9f, false, -100f, false, RoomTheme.SquareMoonChamber);
            CarveSquareMoonChamberTiles(room, 0, 0);

            RWCircuitArtRenderer.CircuitBackdropResult backdrop =
                RWCircuitArtRenderer.BuildSquareMoonChamberBackdrop(room.width, room.height, RWRoom.TileSize);
            room.CreateSpriteLayer("SquareMoonChamberBackdrop", new Vector3(0f, 0f, 18f), -90, backdrop.sprite, backdrop.texture);

            room.CreateColoredLayer("SquareMoonChamberDetails", 4f, -15, RWCircuitArtRenderer.BuildSquareMoonChamberDetailMesh(RWRoom.TileSize, 0f));
            room.CreateColoredLayer("ForegroundTerrain", 0f, 0, room.BuildPureBlackTerrainMesh());
            room.CreateColoredLayer("PolesAndPlatforms", 1f, -10, room.BuildPureBlackPropsMesh());
        }

        private void BuildSuperstructureShaftRoom(RWRoom room)
        {
            room.BeginRoomBuild(68, 82, 0.9f, false, -100f, false, RoomTheme.SuperstructureShaft);
            CarveSuperstructureShaftTiles(room, 0);

            RWCircuitArtRenderer.CircuitBackdropResult backdrop =
                RWCircuitArtRenderer.BuildSuperstructureShaftBackdrop(room.width, room.height, RWRoom.TileSize);
            room.CreateSpriteLayer("SuperstructureShaftBackdrop", new Vector3(0f, 0f, 18f), -90, backdrop.sprite, backdrop.texture);

            room.CreateColoredLayer("SuperstructureShaftDetails", 8f, -35, RWCircuitArtRenderer.BuildSuperstructureShaftDetailMesh(RWRoom.TileSize));
            room.CreateColoredLayer("ForegroundTerrain", 0f, 0, room.BuildPureBlackTerrainMesh());
            room.CreateColoredLayer("PolesAndPlatforms", 1f, -10, room.BuildPureBlackPropsMesh());

            FivePebblesAmbientFX fx = new FivePebblesAmbientFX();
            fx.CreateNeuronMurmuration(room, 26, new Vector2(34f * RWRoom.TileSize, 38f * RWRoom.TileSize), 0f, room.height * RWRoom.TileSize);
            room.RegisterUpdatable(fx);
        }

        private void BuildSuperstructureCircuitRoom(RWRoom room)
        {
            room.BeginRoomBuild(68, 44, 0.9f, false, -100f, false, RoomTheme.SuperstructureCircuit);

            room.SetSolidRect(0, 0, 8, room.height);
            room.SetSolidRect(59, 0, 9, room.height);
            room.SetSolidRect(0, 0, room.width, 3);
            room.SetSolidRect(0, 40, 31, 4);
            room.SetSolidRect(37, 40, 31, 4);
            room.SetSolidRect(31, 43, 6, 1);
            room.SetSolidRect(8, 37, 8, 3);
            room.SetSolidRect(19, 38, 12, 2);
            room.SetSolidRect(37, 39, 10, 1);
            room.SetSolidRect(46, 38, 13, 2);
            room.SetSolidRect(8, 28, 3, 2);
            room.SetSolidRect(8, 14, 3, 2);
            room.SetSolidRect(22, 3, 7, 3);
            room.SetSolidRect(45, 26, 14, 2);
            room.SetSolidRect(54, 17, 5, 5);
            room.SetSolidRect(52, 3, 7, 15);
            room.SetSolidRect(16, 25, 5, 5);
            room.SetSolidRect(21, 25, 8, 5);
            room.SetSolidRect(16, 17, 6, 5);
            room.SetSolidRect(24, 17, 4, 4);

            for (int x = 35; x <= 56; x++) room.tiles[x, 21].horizontalPole = true;
            for (int x = 21; x <= 24; x++) room.tiles[x, 19].horizontalPole = true;
            for (int x = 11; x <= 16; x++) room.tiles[x, 27].horizontalPole = true;
            for (int x = 10; x <= 30; x++) room.tiles[x, 33].horizontalPole = true;
            for (int y = 3; y <= 37; y++) room.tiles[12, y].verticalPole = true;
            for (int y = 6; y <= 38; y++) room.tiles[23, y].verticalPole = true;
            for (int y = 11; y <= 38; y++) room.tiles[30, y].verticalPole = true;
            for (int y = 3; y <= 26; y++) room.tiles[55, y].verticalPole = true;

            RWCircuitArtRenderer.CircuitBackdropResult backdrop =
                RWCircuitArtRenderer.BuildSuperstructureCircuitBackdrop(room.width, room.height, RWRoom.TileSize);
            room.CreateSpriteLayer("SuperstructureCircuitBackdrop", new Vector3(0f, 0f, 18f), -90, backdrop.sprite, backdrop.texture);

            room.CreateColoredLayer("SuperstructureDetailMesh", 10f, -45, RWCircuitArtRenderer.BuildSuperstructureDetailMesh(RWRoom.TileSize));
            room.CreateColoredLayer("ForegroundTerrain", 0f, 0, room.BuildPureBlackTerrainMesh());
            room.CreateColoredLayer("PolesAndPlatforms", 1f, -10, room.BuildPureBlackPropsMesh());

            FivePebblesAmbientFX fx = new FivePebblesAmbientFX();
            fx.CreateNeuronMurmuration(room, 40, new Vector2(37f * RWRoom.TileSize, 22f * RWRoom.TileSize), 0f, room.height * RWRoom.TileSize);
            room.RegisterUpdatable(fx);
        }

        private void BuildConnectedWorld(RWRoom room)
        {
            const int yOff = 66;
            room.BeginRoomBuild(250, 70 + yOff, 0.9f, true, (13f + yOff) * RWRoom.TileSize, true, RoomTheme.ConnectedWorld);

            room.SetSolidRect(0, yOff, room.width, 3);
            room.SetSolidRect(0, 0, 2, room.height);
            room.SetSolidRect(room.width - 2, 0, 2, room.height);

            CarveSquareMoonChamberTiles(room, 2, 0);

            room.SetSolidRect(2, yOff + 54, 72, 4);
            room.SetSolidRect(2, yOff + 3, 72, 6);
            room.SetSolidRect(2, yOff + 14, 72, 2);

            for (int x = 34; x <= 37; x++)
                for (int y = 57; y <= yOff + 16; y++)
                    room.tiles[x, y].type = TileType.Air;
            for (int y = 54; y <= yOff + 52; y++)
            {
                room.tiles[36, y].verticalPole = true;
                room.tiles[36, y].roomConnectorPole = true;
            }

            for (int x = 4; x <= 70; x++)
            {
                room.tiles[x, yOff + 44].horizontalPole = true;
                room.tiles[x, yOff + 48].horizontalPole = true;
            }
            for (int y = 16; y <= 52; y++) room.tiles[18, yOff + y].verticalPole = true;
            for (int y = 16; y <= 52; y++) room.tiles[62, yOff + y].verticalPole = true;

            room.SetSolidRect(73, yOff + 3, 7, 70 - 3);
            for (int x = 71; x <= 81; x++)
            {
                room.tiles[x, yOff + 21].type = TileType.Air;
                room.tiles[x, yOff + 22].type = TileType.Air;
                room.tiles[x, yOff + 21].horizontalPole = true;
            }

            int connectorPoleX = Mathf.Clamp(RoomConnectorPoleX, 1, room.width - 2);
            int connectorPoleBottomY = Mathf.Clamp(RoomConnectorPoleBottomY + yOff, 0, room.height - 1);
            int connectorPoleTopY = Mathf.Clamp(RoomConnectorPoleTopY + yOff, connectorPoleBottomY, room.height - 1);
            for (int y = connectorPoleBottomY; y < connectorPoleTopY; y++)
                for (int x = connectorPoleX - 1; x <= connectorPoleX + 1; x++)
                    room.tiles[x, y].type = TileType.Air;
            for (int y = connectorPoleBottomY; y <= connectorPoleTopY; y++)
            {
                room.tiles[connectorPoleX, y].verticalPole = true;
                room.tiles[connectorPoleX, y].roomConnectorPole = true;
            }

            room.SetSolidRect(80, yOff + 3, 6, 11);
            room.tiles[85, yOff + 13].type = TileType.SlopeUpLeft;
            room.SetSolidRect(90, yOff + 14, 16, 38);
            room.SetSolidRect(88, yOff + 50, 20, 3);
            for (int y = 14; y <= 56; y++) room.tiles[98, yOff + y].verticalPole = true;
            room.SetSolidRect(138, yOff + 14, 24, 48);
            room.SetSolidRect(134, yOff + 60, 32, 3);
            for (int y = 14; y <= 66; y++) room.tiles[146, yOff + y].verticalPole = true;
            for (int y = 14; y <= 66; y++) room.tiles[154, yOff + y].verticalPole = true;
            room.SetSolidRect(194, yOff + 14, 20, 34);
            room.SetSolidRect(190, yOff + 46, 28, 3);
            for (int y = 14; y <= 52; y++) room.tiles[204, yOff + y].verticalPole = true;
            room.SetSolidRect(108, yOff + 22, 18, 3);
            room.SetSolidRect(164, yOff + 24, 18, 3);
            for (int x = 106; x <= 128; x++) room.tiles[x, yOff + 26].horizontalPole = true;
            for (int x = 162; x <= 184; x++) room.tiles[x, yOff + 28].horizontalPole = true;
            for (int x = 106; x <= 136; x++) room.tiles[x, yOff + 38].type = TileType.Platform;
            for (int x = 162; x <= 192; x++) room.tiles[x, yOff + 44].type = TileType.Platform;
            for (int x = 112; x <= 132; x++) room.tiles[x, yOff + 48].type = TileType.Platform;
            for (int x = 168; x <= 190; x++) room.tiles[x, yOff + 56].type = TileType.Platform;
            for (int y = 22; y <= 52; y++) room.tiles[118, yOff + y].verticalPole = true;
            for (int y = 24; y <= 58; y++) room.tiles[176, yOff + y].verticalPole = true;

            RWCircuitArtRenderer.CircuitBackdropResult moonBg =
                RWCircuitArtRenderer.BuildSquareMoonChamberBackdrop(68, 66, RWRoom.TileSize);
            room.CreateSpriteLayer("SquareMoonChamberBackdrop", new Vector3(2f * RWRoom.TileSize, 0f, 18f), -90, moonBg.sprite, moonBg.texture);
            room.CreateColoredLayer("SquareMoonChamberDetails", 4f, -15, RWCircuitArtRenderer.BuildSquareMoonChamberDetailMesh(RWRoom.TileSize, 0f));

            BuildSeparatedVisualDomains(room, yOff);

            FivePebblesAmbientFX fx = new FivePebblesAmbientFX();
            fx.CreateAtmosphericMotes(room);
            room.RegisterUpdatable(fx);
        }

        // ==================== TILE CARVING HELPERS ====================

        private static void CarveSquareMoonChamberTiles(RWRoom room, int xOffset, int yOffset)
        {
            room.SetSolidRect(xOffset, yOffset, 68, 2);
            room.SetSolidRect(xOffset, yOffset + 64, 68, 2);
            room.SetSolidRect(xOffset, yOffset, 2, 66);
            room.SetSolidRect(xOffset + 66, yOffset, 2, 66);

            room.SetSolidRect(xOffset + 7, yOffset + 6, 54, 2);
            room.SetSolidRect(xOffset + 7, yOffset + 58, 25, 2);
            room.SetSolidRect(xOffset + 36, yOffset + 58, 25, 2);
            room.SetSolidRect(xOffset + 6, yOffset + 7, 2, 52);
            room.SetSolidRect(xOffset + 60, yOffset + 7, 2, 52);

            for (int k = 0; k < 6; k++)
            {
                room.SetSolidRect(xOffset + 7, yOffset + 7, 6 - k, 1 + k);
                room.tiles[xOffset + 13 - k, yOffset + 7 + k].type = TileType.SlopeUpLeft;

                room.SetSolidRect(xOffset + 55 + k, yOffset + 7, 6 - k, 1 + k);
                room.tiles[xOffset + 54 + k, yOffset + 7 + k].type = TileType.SlopeUpRight;
            }
            room.SetSolidRect(xOffset + 7, yOffset + 53, 5, 5);
            room.SetSolidRect(xOffset + 56, yOffset + 53, 5, 5);

            room.SetMoonChamberAnchors(
                room.SourceTileToWorldCenter(xOffset + 34, yOffset + 32),
                (xOffset + 58.6f) * RWRoom.TileSize,
                (yOffset + 14.5f) * RWRoom.TileSize,
                (yOffset + 49.5f) * RWRoom.TileSize,
                (yOffset + 9.4f) * RWRoom.TileSize);
        }

        private static void CarveSuperstructureShaftTiles(RWRoom room, int yOffset)
        {
            room.SetSolidRect(0, yOffset, 14, 82);
            room.SetSolidRect(54, yOffset, 14, 82);
            room.SetSolidRect(0, yOffset, room.width, 4);
            room.SetSolidRect(0, yOffset + 75, room.width, 7);

            room.SetSolidRect(30, yOffset + 71, 5, 5);
            room.SetSolidRect(14, yOffset + 72, 6, 3);
            room.SetSolidRect(48, yOffset + 72, 6, 3);

            room.SetSolidRect(12, yOffset + 4, 44, 5);
            room.SetSolidRect(29, yOffset + 8, 5, 3);
            room.SetSolidRect(8, yOffset, 6, 23);
            room.SetSolidRect(54, yOffset, 6, 23);
            room.SetSolidRect(14, yOffset + 4, 5, 11);
            room.SetSolidRect(50, yOffset + 4, 4, 11);

            room.SetSolidRect(19, yOffset + 56, 3, 7);
            room.SetSolidRect(23, yOffset + 56, 5, 7);
            room.SetSolidRect(29, yOffset + 56, 5, 8);
            room.SetSolidRect(35, yOffset + 56, 4, 8);
            room.SetSolidRect(41, yOffset + 56, 5, 7);
            room.SetSolidRect(47, yOffset + 56, 3, 7);

            room.SetSolidRect(20, yOffset + 39, 2, 6);
            room.SetSolidRect(23, yOffset + 39, 5, 6);
            room.SetSolidRect(30, yOffset + 39, 5, 6);
            room.SetSolidRect(36, yOffset + 39, 4, 6);
            room.SetSolidRect(46, yOffset + 39, 5, 6);

            for (int y = 9; y <= 68; y++) room.tiles[18, yOffset + y].verticalPole = true;
            for (int y = 9; y <= 38; y++) room.tiles[24, yOffset + y].verticalPole = true;
            for (int y = 46; y <= 55; y++) room.tiles[24, yOffset + y].verticalPole = true;
            for (int y = 9; y <= 73; y++) room.tiles[29, yOffset + y].verticalPole = true;
            for (int y = 9; y <= 73; y++) room.tiles[34, yOffset + y].verticalPole = true;
            for (int y = 9; y <= 73; y++) room.tiles[40, yOffset + y].verticalPole = true;
            for (int y = 9; y <= 68; y++) room.tiles[45, yOffset + y].verticalPole = true;
            for (int y = 23; y <= 65; y++) room.tiles[52, yOffset + y].verticalPole = true;

            for (int x = 18; x <= 51; x++) room.tiles[x, yOffset + 12].horizontalPole = true;
            for (int x = 20; x <= 48; x++) room.tiles[x, yOffset + 21].horizontalPole = true;
            for (int x = 22; x <= 46; x++) room.tiles[x, yOffset + 36].horizontalPole = true;
            for (int x = 16; x <= 52; x++) room.tiles[x, yOffset + 48].horizontalPole = true;
            for (int x = 16; x <= 52; x++) room.tiles[x, yOffset + 55].horizontalPole = true;
            for (int x = 16; x <= 52; x++) room.tiles[x, yOffset + 66].horizontalPole = true;
        }

        // ==================== CONNECTED WORLD VISUAL DOMAINS ====================

        private static void BuildSeparatedVisualDomains(RWRoom room, int yOff)
        {
            room.CreateColoredLayer("RuinedChamberBackdrop", 20f, -100, BuildRuinedChamberBackdropMesh(room, yOff));
            room.CreateColoredLayer("IndustrialSmogSky", 20f, -100, BuildIndustrialSkyMesh(room, yOff));
            room.CreateColoredLayer("IndustrialDistantSilos", 14f, -60, BuildIndustrialDistantSilosMesh(yOff));
            room.CreateColoredLayer("IndustrialHeavyChains", 8f, -30, BuildIndustrialChainsMesh(yOff));
            room.CreateColoredLayer("IndustrialCrimsonFlora", 2f, -5, BuildCrimsonTendrilsMesh(yOff));
            room.CreateColoredLayer("ForegroundTerrain", 0f, 0, room.BuildPureBlackTerrainMesh());
            room.CreateColoredLayer("PolesAndPlatforms", 1f, -10, room.BuildPureBlackPropsMesh());
            room.CreateColoredLayer("CanalWater", -1.5f, 15, BuildWaterMesh(room, yOff));
        }

        private static Mesh BuildRuinedChamberBackdropMesh(RWRoom room, int yOff)
        {
            List<Vector3> v = new List<Vector3>(); List<Color> c = new List<Color>(); List<int> t = new List<int>();
            float xEnd = 73f * RWRoom.TileSize, y0 = yOff * RWRoom.TileSize, y1 = room.height * RWRoom.TileSize;
            RWRoom.AddColoredQuad(v, c, t, 0f, y0, xEnd, y1, new Color(0.09f, 0.09f, 0.10f, 1f), new Color(0.06f, 0.06f, 0.07f, 1f));
            Color gridLine = new Color(0.15f, 0.15f, 0.17f, 0.45f);
            for (float gx = 0f; gx < xEnd; gx += 32f) RWRoom.AddColoredQuad(v, c, t, gx, y0, gx + 1.5f, y1, gridLine);
            for (float gy = y0; gy < y1; gy += 32f) RWRoom.AddColoredQuad(v, c, t, 0f, gy, xEnd, gy + 1.5f, gridLine);
            Mesh m = RWRoom.CreateRoomMesh(); m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); return m;
        }

        private static Mesh BuildIndustrialSkyMesh(RWRoom room, int yOff)
        {
            List<Vector3> v = new List<Vector3>(); List<Color> c = new List<Color>(); List<int> t = new List<int>();
            RWRoom.AddColoredQuad(v, c, t, 79f * RWRoom.TileSize, yOff * RWRoom.TileSize, room.width * RWRoom.TileSize, room.height * RWRoom.TileSize,
                new Color(0.72f, 0.68f, 0.64f, 1f), new Color(0.46f, 0.42f, 0.44f, 1f));
            Mesh m = RWRoom.CreateRoomMesh(); m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); return m;
        }

        private static Mesh BuildIndustrialDistantSilosMesh(int yOff)
        {
            List<Vector3> v = new List<Vector3>(); List<Color> c = new List<Color>(); List<int> t = new List<int>();
            float ts = RWRoom.TileSize, oy = yOff * ts;
            Color siloLight = new Color(0.56f, 0.53f, 0.50f, 1f), siloDark = new Color(0.38f, 0.35f, 0.35f, 1f);
            Color steelBand = new Color(0.28f, 0.25f, 0.26f, 1f), ventSlot = new Color(0.20f, 0.18f, 0.20f, 1f), craneBeam = new Color(0.30f, 0.26f, 0.28f, 1f);
            AddDetailedSilo(v, c, t, 92f * ts, oy + 14f * ts, 16f * ts, 56f * ts, siloLight, siloDark, steelBand, ventSlot);
            AddDetailedSilo(v, c, t, 142f * ts, oy + 14f * ts, 22f * ts, 64f * ts, siloLight, siloDark, steelBand, ventSlot);
            AddDetailedSilo(v, c, t, 198f * ts, oy + 14f * ts, 18f * ts, 58f * ts, siloLight, siloDark, steelBand, ventSlot);
            AddDiagonalBeam(v, c, t, 108f * ts, oy + 40f * ts, 140f * ts, oy + 58f * ts, 3.5f, craneBeam);
            AddDiagonalBeam(v, c, t, 140f * ts, oy + 40f * ts, 108f * ts, oy + 58f * ts, 3.5f, craneBeam);
            AddDiagonalBeam(v, c, t, 166f * ts, oy + 44f * ts, 198f * ts, oy + 58f * ts, 3.5f, craneBeam);
            Mesh m = RWRoom.CreateRoomMesh(); m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); return m;
        }

        private static void AddDetailedSilo(List<Vector3> v, List<Color> c, List<int> t, float x, float y, float w, float h, Color light, Color dark, Color bandCol, Color ventCol)
        {
            RWRoom.AddColoredQuad(v, c, t, x, y, x + w * 0.65f, y + h, light);
            RWRoom.AddColoredQuad(v, c, t, x + w * 0.65f, y, x + w, y + h, dark);
            AddCircleBlob(v, c, t, new Vector2(x + w * 0.5f, y + h), w * 0.5f, light);
            for (float by = y + 40f; by < y + h - 20f; by += 80f) RWRoom.AddColoredQuad(v, c, t, x - 2f, by, x + w + 2f, by + 4f, bandCol);
            float vx = x + w * 0.35f;
            for (float vy = y + 30f; vy < y + h - 30f; vy += 28f) RWRoom.AddColoredQuad(v, c, t, vx, vy, vx + 4.5f, vy + 12f, ventCol);
        }

        private static Mesh BuildIndustrialChainsMesh(int yOff)
        {
            List<Vector3> v = new List<Vector3>(); List<Color> c = new List<Color>(); List<int> t = new List<int>();
            float ts = RWRoom.TileSize, oy = yOff * ts; Color chainCol = new Color(0.14f, 0.10f, 0.12f, 1f);
            AddSaggingChain(v, c, t, 98f * ts, oy + 52f * ts, 146f * ts, oy + 60f * ts, 45f, 4.2f, chainCol);
            AddSaggingChain(v, c, t, 154f * ts, oy + 60f * ts, 204f * ts, oy + 48f * ts, 58f, 4.2f, chainCol);
            AddSaggingChain(v, c, t, 98f * ts, oy + 38f * ts, 146f * ts, oy + 44f * ts, 32f, 3.5f, chainCol);
            AddSaggingChain(v, c, t, 154f * ts, oy + 44f * ts, 204f * ts, oy + 38f * ts, 36f, 3.5f, chainCol);
            Mesh m = RWRoom.CreateRoomMesh(); m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); return m;
        }

        private static Mesh BuildCrimsonTendrilsMesh(int yOff)
        {
            List<Vector3> v = new List<Vector3>(); List<Color> c = new List<Color>(); List<int> t = new List<int>();
            float ts = RWRoom.TileSize, oy = yOff * ts; Color redCore = new Color(0.84f, 0.10f, 0.20f, 1f), redDark = new Color(0.55f, 0.05f, 0.14f, 1f);
            float[] tendrilRootsX = { 92f, 104f, 122f, 136f, 164f, 178f, 192f, 212f };
            float[] tendrilRootsY = { 50f, 38f, 48f, 24f, 24f, 44f, 56f, 46f };
            for (int i = 0; i < tendrilRootsX.Length; i++)
            {
                float rx = tendrilRootsX[i] * ts, ry = oy + tendrilRootsY[i] * ts;
                float tendrilH = 34f + (i % 3) * 16f, bend = (i % 2 == 0) ? 1f : -1f;
                Vector2 prev = new Vector2(rx, ry);
                for (int s = 1; s <= 6; s++)
                {
                    float frac = s / 6f;
                    Vector2 cur = new Vector2(rx + Mathf.Sin(frac * Mathf.PI * 0.9f) * 12f * bend, ry + frac * tendrilH);
                    AddDiagonalBeam(v, c, t, prev.x, prev.y, cur.x, cur.y, Mathf.Lerp(2.8f, 1.0f, frac), Color.Lerp(redDark, redCore, frac));
                    prev = cur;
                }
            }
            Mesh m = RWRoom.CreateRoomMesh(); m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); return m;
        }

        private static Mesh BuildWaterMesh(RWRoom room, int yOff)
        {
            List<Vector3> v = new List<Vector3>(); List<Color> c = new List<Color>(); List<int> t = new List<int>();
            float xStart = 80f * RWRoom.TileSize, maxW = room.width * RWRoom.TileSize, floorY = yOff * RWRoom.TileSize;
            RWRoom.AddColoredQuad(v, c, t, xStart, floorY, maxW, room.waterLevel, new Color(0.06f, 0.08f, 0.07f, 0.74f));
            RWRoom.AddColoredQuad(v, c, t, xStart, room.waterLevel - 4f, maxW, room.waterLevel, new Color(0.68f, 0.74f, 0.58f, 0.65f));
            Mesh m = RWRoom.CreateRoomMesh(); m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); return m;
        }

        private static void AddCircleBlob(List<Vector3> v, List<Color> c, List<int> t, Vector2 center, float rad, Color col)
        {
            int steps = 14, centerIdx = v.Count; v.Add(center); c.Add(col);
            for (int i = 0; i <= steps; i++) { float a = (i / (float)steps) * Mathf.PI * 2f; v.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad); c.Add(col); }
            for (int i = 1; i <= steps; i++) { t.Add(centerIdx); t.Add(centerIdx + i + 1); t.Add(centerIdx + i); }
        }

        private static void AddDiagonalBeam(List<Vector3> v, List<Color> c, List<int> t, float x0, float y0, float x1, float y1, float halfW, Color col)
        {
            Vector2 d = new Vector2(x1 - x0, y1 - y0); if (d.sqrMagnitude < 0.0001f) return;
            Vector2 perp = new Vector2(-d.y, d.x).normalized * halfW; int idx = v.Count;
            v.Add(new Vector2(x0, y0) - perp); v.Add(new Vector2(x0, y0) + perp); v.Add(new Vector2(x1, y1) + perp); v.Add(new Vector2(x1, y1) - perp);
            c.Add(col); c.Add(col); c.Add(col); c.Add(col); t.Add(idx); t.Add(idx + 1); t.Add(idx + 2); t.Add(idx); t.Add(idx + 2); t.Add(idx + 3);
        }

        private static void AddSaggingChain(List<Vector3> v, List<Color> c, List<int> t, float x0, float y0, float x1, float y1, float sag, float width, Color col)
        {
            int segs = 18;
            for (int i = 0; i < segs; i++)
            {
                float t0 = (float)i / segs, t1 = (float)(i + 1) / segs;
                Vector2 p0 = new Vector2(Mathf.Lerp(x0, x1, t0), Mathf.Lerp(y0, y1, t0) - Mathf.Sin(t0 * Mathf.PI) * sag);
                Vector2 p1 = new Vector2(Mathf.Lerp(x0, x1, t1), Mathf.Lerp(y0, y1, t1) - Mathf.Sin(t1 * Mathf.PI) * sag);
                Vector2 perp = new Vector2(-(p1 - p0).y, (p1 - p0).x).normalized * (width * 0.5f); int idx = v.Count;
                v.Add(p0 - perp); v.Add(p0 + perp); v.Add(p1 + perp); v.Add(p1 - perp);
                c.Add(col); c.Add(col); c.Add(col); c.Add(col); t.Add(idx); t.Add(idx + 1); t.Add(idx + 2); t.Add(idx); t.Add(idx + 2); t.Add(idx + 3);
            }
        }

        // ==================== REGION AMBIENT EFFECTS (NEURONS & MOTES) ====================

        private class FivePebblesAmbientFX : IRWRoomUpdatable
        {
            private struct AmbientMote { public Transform tr; public Vector2 pos, vel; public float baseAlpha; }
            private struct SwarmNeuron
            {
                public Vector2 pos, vel;
                public float phase;
                public Transform haloTr, bodyTr, tailATr, tailBTr;
                public SpriteRenderer haloSR;
            }

            private AmbientMote[] motes;
            private SwarmNeuron[] swarmNeurons;
            private float flockOrbitTime;
            private float swarmMinY, swarmMaxY;

            public void CreateAtmosphericMotes(RWRoom room)
            {
                Texture2D moteTex = new Texture2D(8, 8) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) moteTex.SetPixel(x, y, new Color(1, 1, 1, 0.65f));
                moteTex.Apply();
                Sprite moteSprite = Sprite.Create(moteTex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 8);
                room.TrackGeneratedTexture(moteTex);
                room.TrackGeneratedSprite(moteSprite);

                motes = new AmbientMote[64];
                for (int i = 0; i < motes.Length; i++)
                {
                    GameObject go = new GameObject("Mote");
                    go.transform.SetParent(room.transform);
                    go.transform.localScale = new Vector3(Random.Range(2.0f, 4.0f), Random.Range(2.0f, 4.0f), 1f);
                    SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = moteSprite;
                    float alpha = Random.Range(0.20f, 0.45f);
                    sr.color = new Color(0.85f, 0.75f, 0.65f, alpha);
                    motes[i] = new AmbientMote
                    {
                        tr = go.transform,
                        pos = new Vector2(Random.Range(40f, room.width * RWRoom.TileSize - 40f), Random.Range(room.waterLevel, room.height * RWRoom.TileSize - 40f)),
                        vel = new Vector2(Random.Range(10f, 28f), Random.Range(-4f, 6f)),
                        baseAlpha = alpha
                    };
                    room.TrackGeneratedObject(go);
                }
            }

            public void CreateNeuronMurmuration(RWRoom room, int count, Vector2 startCenter, float minYWorld, float maxYWorld)
            {
                swarmMinY = minYWorld + 5f * RWRoom.TileSize;
                swarmMaxY = maxYWorld - 5f * RWRoom.TileSize;
                flockOrbitTime = 0f;

                Sprite glowSprite = CreateSoftRadialSprite(room, 32);
                Sprite pillSprite = CreatePillSprite(room, 24);

                swarmNeurons = new SwarmNeuron[count];
                System.Random rng = new System.Random(5150);

                for (int i = 0; i < count; i++)
                {
                    Vector2 offset = new Vector2((float)(rng.NextDouble() * 240.0 - 120.0), (float)(rng.NextDouble() * 220.0 - 110.0));
                    float ang = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                    Transform hTr = CreateFlyPart(room, "NeuronHalo_" + i, glowSprite, new Color(1f, 1f, 1f, 0.24f), new Vector3(18f, 18f, 1f), 4);
                    Transform bTr = CreateFlyPart(room, "NeuronBody_" + i, pillSprite, Color.white, new Vector3(6.8f, 3.6f, 1f), 6);
                    Transform tA = CreateFlyPart(room, "NeuronTailA_" + i, pillSprite, Color.white, new Vector3(6.0f, 1.3f, 1f), 5);
                    Transform tB = CreateFlyPart(room, "NeuronTailB_" + i, pillSprite, Color.white, new Vector3(6.0f, 1.3f, 1f), 5);

                    swarmNeurons[i] = new SwarmNeuron
                    {
                        pos = startCenter + offset,
                        vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 55f,
                        phase = (float)(rng.NextDouble() * Mathf.PI * 2.0),
                        haloTr = hTr, bodyTr = bTr, tailATr = tA, tailBTr = tB,
                        haloSR = hTr.GetComponent<SpriteRenderer>()
                    };
                }
            }

            public void TickRoomVisuals(RWRoom room, float dt)
            {
                if (motes != null)
                {
                    float maxW = room.width * RWRoom.TileSize, maxH = room.height * RWRoom.TileSize;
                    for (int i = 0; i < motes.Length; i++)
                    {
                        motes[i].pos += motes[i].vel * dt;
                        if (motes[i].pos.x > maxW) motes[i].pos.x = 20f;
                        if (motes[i].pos.x < 10f) motes[i].pos.x = maxW - 20f;
                        if (motes[i].pos.y < room.waterLevel - 10f) motes[i].pos.y = maxH - 30f;
                        motes[i].tr.position = new Vector3(motes[i].pos.x, motes[i].pos.y, 4f);
                    }
                }

                if (swarmNeurons == null || swarmNeurons.Length == 0) return;
                float clampedDt = Mathf.Min(dt, 0.04f);
                flockOrbitTime += clampedDt * 0.45f;

                float roomMidX = room.width * RWRoom.TileSize * 0.50f, roomMidY = (swarmMinY + swarmMaxY) * 0.5f;
                Vector2 attractor = new Vector2(
                    roomMidX + Mathf.Sin(flockOrbitTime) * room.width * RWRoom.TileSize * 0.18f,
                    roomMidY + Mathf.Sin(flockOrbitTime * 1.4f) * (swarmMaxY - swarmMinY) * 0.32f);

                int n = swarmNeurons.Length;
                for (int i = 0; i < n; i++)
                {
                    SwarmNeuron f = swarmNeurons[i];
                    f.phase += clampedDt * 9.5f;
                    Vector2 align = Vector2.zero, cohese = Vector2.zero, separate = Vector2.zero;
                    int neighborCount = 0;

                    for (int j = 0; j < n; j++)
                    {
                        if (i == j) continue;
                        Vector2 diff = swarmNeurons[j].pos - f.pos;
                        float d2 = diff.sqrMagnitude;
                        if (d2 < 120f * 120f)
                        {
                            align += swarmNeurons[j].vel;
                            cohese += swarmNeurons[j].pos;
                            neighborCount++;
                            if (d2 < 26f * 26f && d2 > 0.01f) separate -= diff / Mathf.Sqrt(d2);
                        }
                    }

                    Vector2 steer = Vector2.zero;
                    if (neighborCount > 0)
                    {
                        align = (align / neighborCount).normalized * 72f - f.vel;
                        cohese = ((cohese / neighborCount) - f.pos).normalized * 48f;
                        steer += align * 1.3f + cohese * 0.85f + separate * 95f;
                    }
                    Vector2 toAttractor = attractor - f.pos;
                    steer += toAttractor.normalized * Mathf.Clamp(toAttractor.magnitude * 0.22f, 0f, 65f);
                    steer += new Vector2(Mathf.Cos(f.phase * 0.35f), Mathf.Sin(f.phase * 0.42f)) * 22f;

                    Vector2 dir = f.vel.sqrMagnitude > 1f ? f.vel.normalized : Vector2.right;
                    Vector2 probe = f.pos + dir * 24f;
                    if (room.IsPointSolid(probe) || probe.x < 10f * RWRoom.TileSize || probe.x > (room.width - 10f) * RWRoom.TileSize || probe.y < swarmMinY || probe.y > swarmMaxY)
                        steer += (new Vector2(roomMidX, roomMidY) - f.pos).normalized * 190f;

                    f.vel += steer * clampedDt;
                    f.vel = (f.vel.sqrMagnitude > 0.01f ? f.vel.normalized : dir) * Mathf.Clamp(f.vel.magnitude, 42f, 98f);
                    f.pos += f.vel * clampedDt;

                    Vector2 flyDir = f.vel.normalized;
                    float ang = Mathf.Atan2(flyDir.y, flyDir.x) * Mathf.Rad2Deg;
                    Vector2 perp = new Vector2(-flyDir.y, flyDir.x);
                    float flutter = Mathf.Sin(f.phase) * 1.8f;

                    float haloSize = 16f + Mathf.Sin(f.phase * 0.5f) * 2.5f;
                    f.haloTr.position = new Vector3(f.pos.x, f.pos.y, -0.4f);
                    f.haloTr.localScale = new Vector3(haloSize, haloSize, 1f);
                    if (f.haloSR != null) f.haloSR.color = new Color(1f, 1f, 1f, 0.20f + 0.07f * Mathf.Sin(f.phase * 0.6f));

                    f.bodyTr.position = new Vector3(f.pos.x, f.pos.y, -0.5f);
                    f.bodyTr.rotation = Quaternion.Euler(0f, 0f, ang);

                    Vector2 tailBack = f.pos - flyDir * 3.8f;
                    f.tailATr.position = new Vector3(tailBack.x + perp.x * (1.2f + flutter * 0.3f), tailBack.y + perp.y * (1.2f + flutter * 0.3f), -0.48f);
                    f.tailATr.rotation = Quaternion.Euler(0f, 0f, ang + 20f + flutter * 12f);
                    f.tailBTr.position = new Vector3(tailBack.x - perp.x * (1.2f + flutter * 0.3f), tailBack.y - perp.y * (1.2f + flutter * 0.3f), -0.48f);
                    f.tailBTr.rotation = Quaternion.Euler(0f, 0f, ang - 20f - flutter * 12f);

                    swarmNeurons[i] = f;
                }
            }

            public void Cleanup()
            {
                motes = null;
                swarmNeurons = null;
            }

            private static Transform CreateFlyPart(RWRoom room, string objName, Sprite sprite, Color col, Vector3 scale, int sortOrder)
            {
                GameObject go = new GameObject(objName);
                go.transform.SetParent(room.transform);
                go.transform.localScale = scale;
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite; sr.color = col; sr.sortingOrder = sortOrder;
                room.TrackGeneratedObject(go);
                return go.transform;
            }

            private static Sprite CreateSoftRadialSprite(RWRoom room, int size)
            {
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                float r = size * 0.5f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(1f - Mathf.Clamp01(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r), 2.2f)));
                tex.Apply();
                room.TrackGeneratedTexture(tex);
                Sprite s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                room.TrackGeneratedSprite(s);
                return s;
            }

            private static Sprite CreatePillSprite(RWRoom room, int size)
            {
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                float rx = size * 0.45f, ry = size * 0.48f, cx = size * 0.5f, cy = size * 0.5f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - Mathf.Sqrt(Mathf.Pow((x + 0.5f - cx) / rx, 2f) + Mathf.Pow((y + 0.5f - cy) / ry, 2f))) * 12f)));
                tex.Apply();
                room.TrackGeneratedTexture(tex);
                Sprite s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                room.TrackGeneratedSprite(s);
                return s;
            }
        }
    }
}
```

---

### How to Add More Rooms Later Without Overwriting Anything
1. Create a new file (e.g., `OutskirtsRegion.cs` or `LizardArenaRegion.cs`) with a class implementing `IRWRoomRegion`.
2. Inside `Build(RWRoom room)`, call `room.BeginRoomBuild(...)`, `room.SetSolidRect(...)` / `room.tiles[...]`, and `room.CreateColoredLayer(...)` / `room.CreateSpriteLayer(...)`.
3. Load it from any manager via `room.BuildRegion(new OutskirtsRegion());` — `RWRoom.cs` and `FivePebblesRegion.cs` remain untouched!
