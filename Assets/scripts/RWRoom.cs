using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public enum TileType { Air, Solid, Platform, SlopeUpRight, SlopeUpLeft }
    public enum RoomTheme { ConnectedWorld, SkyIslands, Metropolis, Shoreline, LooksToTheMoon, FivePebblesRot, Outskirts }

    public struct Tile
    {
        public TileType type;
        public bool verticalPole;
        public bool horizontalPole;
    }

    public struct LizardTestSpawn
    {
        public LizardSpecies species;
        public Vector2 worldPos;
    }

    public class RWRoom : MonoBehaviour
    {
        public const float TileSize = 20f;
        public const int WorldScale = 2;
        public const int LeviathanPoolScale = 4;
        private const int LeviathanPoolStartX = 151;
        private const int LeviathanPoolEndX = 178;
        private const int LeviathanPoolStartY = 2;
        private const int LeviathanPoolEndY = 6;

        [Header("Test Mode")]
        public bool useLizardTestMap = true;

        public int width = 250;
        public int height = 56;
        public float gravity = 0.9f;
        public bool hasWater;
        public float waterLevel;
        public bool openSky;
        public RoomTheme theme = RoomTheme.ConnectedWorld;
        [System.NonSerialized] public Tile[,] tiles;

        private struct AmbientMote { public Transform tr; public Vector2 pos, vel; }
        private AmbientMote[] motes;
        private readonly List<GameObject> createdLayers = new List<GameObject>();
        private readonly List<Mesh> createdMeshes = new List<Mesh>();
        private readonly List<Material> createdMaterials = new List<Material>();
        private Texture2D moteTex;
        private Sprite moteSprite;
        private int[] sourceTileXStarts;
        private int[] sourceTileYStarts;
        private int[] sourceTileXScales;
        private int[] sourceTileYScales;

        // Safe player start on top of the corridor floor in the authored map.
        public Vector2 TestMapPlayerSpawn => SourceTileToWorldCenter(12, 21);

        /// <summary>
        /// Returns 11 lizard spawn entries, including additional Yellow and Cyan lizards for pack AI testing.
        /// </summary>
        public LizardTestSpawn[] GetLizardTestSpawns()
        {
            return new[]
            {
                // Lower 5 rooms (dry floor at y = 7, ceiling at y = 18..19)
                new LizardTestSpawn { species = LizardSpecies.Green,      worldPos = SourceTileToWorldCenter(20, 9) },
                new LizardTestSpawn { species = LizardSpecies.Pink,       worldPos = SourceTileToWorldCenter(55, 9) },
                new LizardTestSpawn { species = LizardSpecies.Blue,       worldPos = SourceTileToWorldCenter(90, 9) },
                new LizardTestSpawn { species = LizardSpecies.White,      worldPos = SourceTileToWorldCenter(124, 14) },
                new LizardTestSpawn { species = LizardSpecies.Salamander, worldPos = SourceTileToWorldCenter(162, 9) },

                // Upper 4 rooms (floor at y = 32)
                new LizardTestSpawn { species = LizardSpecies.Yellow,     worldPos = SourceTileToWorldCenter(36, 34) },
                new LizardTestSpawn { species = LizardSpecies.Yellow,     worldPos = SourceTileToWorldCenter(50, 34) },
                new LizardTestSpawn { species = LizardSpecies.Yellow,     worldPos = SourceTileToWorldCenter(44, 34) },
                new LizardTestSpawn { species = LizardSpecies.Cyan,       worldPos = SourceTileToWorldCenter(82, 34) },
                new LizardTestSpawn { species = LizardSpecies.Cyan,       worldPos = SourceTileToWorldCenter(120, 34) },
                new LizardTestSpawn { species = LizardSpecies.Red,        worldPos = SourceTileToWorldCenter(162, 34) },
            };
        }

        public void BuildLizardTestMap()
        {
            ClearVisuals();

            theme = RoomTheme.Outskirts;
            width = 180;
            height = 52;
            hasWater = true;
            openSky = true;
            waterLevel = 120f; // y = 6 (only fills the recessed Salamander pool on the bottom-right)
            tiles = new Tile[width, height];

            // Base ground solid (y = 0..6) & outer walls
            SetSolidRect(0, 0, width, 7);
            SetSolidRect(0, 0, 2, height);
            SetSolidRect(width - 2, 0, 2, height);

            // ==================== LOWER 5 ROOMS (interior y = 7..17, ceiling y = 18..19) ====================
            SetSolidRect(2, 18, width - 4, 2);
            SetSolidRect(35, 7, 1, 11);
            SetSolidRect(70, 7, 1, 11);
            SetSolidRect(105, 7, 1, 11);
            SetSolidRect(140, 7, 1, 11);

            // Entry shafts + vertical rods from corridor (y = 20..27) down into each lower room
            CreateVerticalRoomShaft(6, 7, 27, hatchY: 18);
            CreateVerticalRoomShaft(41, 7, 27, hatchY: 18);
            CreateVerticalRoomShaft(76, 7, 27, hatchY: 18);
            CreateVerticalRoomShaft(111, 7, 27, hatchY: 18);
            CreateVerticalRoomShaft(146, 7, 27, hatchY: 18);

            // Room 1: Green (open charge floor + low slope mound)
            SetSolidRect(18, 7, 6, 2);
            tiles[17, 7].type = TileType.SlopeUpRight;
            tiles[17, 8].type = TileType.Air;
            tiles[24, 7].type = TileType.SlopeUpLeft;

            // Room 2: Pink (platforms + climbing rods)
            for (int x = 46; x <= 64; x++) tiles[x, 11].type = TileType.Platform;
            for (int x = 50; x <= 60; x++) tiles[x, 15].type = TileType.Platform;
            for (int y = 7; y <= 17; y++) tiles[50, y].verticalPole = true;
            for (int y = 7; y <= 17; y++) tiles[60, y].verticalPole = true;
            for (int x = 44; x <= 66; x++) tiles[x, 14].horizontalPole = true;

            // Room 3: Blue (wall-crawler pillars & ceiling overhangs)
            SetSolidRect(84, 7, 3, 7);
            SetSolidRect(95, 10, 4, 5);
            for (int y = 7; y <= 17; y++) tiles[80, y].verticalPole = true;
            for (int y = 7; y <= 17; y++) tiles[92, y].verticalPole = true;
            for (int x = 78; x <= 102; x++) tiles[x, 15].horizontalPole = true;

            // Room 4: White (elevated ambush perch + sightline rods)
            SetSolidRect(120, 7, 8, 4);
            for (int x = 117; x <= 130; x++) tiles[x, 11].type = TileType.Platform;
            for (int y = 7; y <= 17; y++) tiles[117, y].verticalPole = true;
            for (int y = 7; y <= 17; y++) tiles[132, y].verticalPole = true;
            for (int x = 115; x <= 136; x++) tiles[x, 14].horizontalPole = true;

            // Room 5: Salamander (dry shore x=142..150 + sloped ramp into recessed water pool x=152..177, y=2..6)
            for (int x = 152; x <= 177; x++)
                for (int y = 2; y <= 6; y++)
                    tiles[x, y].type = TileType.Air;
            tiles[151, 6].type = TileType.SlopeUpLeft;
            tiles[151, 5].type = TileType.Solid;
            tiles[152, 5].type = TileType.SlopeUpLeft;
            tiles[152, 4].type = TileType.Solid;
            for (int y = 2; y <= 17; y++) tiles[166, y].verticalPole = true;
            for (int x = 152; x <= 176; x++)
                if (x < 160 || x > 164) tiles[x, 11].horizontalPole = true;

            // Small island above the water, leaving the basin open around the Leviathan.
            SetSolidRect(160, 8, 5, 4);
            tiles[159, 8].type = TileType.SlopeUpRight;
            tiles[165, 8].type = TileType.SlopeUpLeft;

            // ==================== CENTRAL ROD CORRIDOR (y = 20..29, floor at y = 20) ====================
            for (int x = 2; x <= width - 3; x++)
            {
                tiles[x, 24].horizontalPole = true;
                tiles[x, 27].horizontalPole = true;
            }

            // ==================== UPPER 4 ROOMS (floor y = 30..31, interior y = 32..47, roof y = 48..49) ====================
            SetSolidRect(21, 30, width - 23, 2);
            SetSolidRect(21, 48, width - 23, 2);
            SetSolidRect(21, 32, 1, 16);
            SetSolidRect(59, 32, 1, 16);
            SetSolidRect(98, 32, 1, 16);
            SetSolidRect(137, 32, 1, 16);

            // Entry shafts + vertical rods from corridor floor (y = 20) up into each upper room (y = 47)
            CreateVerticalRoomShaft(26, 20, 47, hatchY: 30);
            CreateVerticalRoomShaft(64, 20, 47, hatchY: 30);
            CreateVerticalRoomShaft(103, 20, 47, hatchY: 30);
            CreateVerticalRoomShaft(142, 20, 47, hatchY: 30);

            // Room 6: Yellow Pack (flanking bridge & dual vertical rods)
            for (int x = 31; x <= 54; x++) tiles[x, 38].type = TileType.Platform;
            for (int y = 32; y <= 47; y++) tiles[33, y].verticalPole = true;
            for (int y = 32; y <= 47; y++) tiles[52, y].verticalPole = true;
            for (int x = 28; x <= 56; x++) tiles[x, 42].horizontalPole = true;

            // Room 7: Black Mole (enclosed multi-tier corridor shelves)
            SetSolidRect(70, 38, 18, 2);
            for (int x = 66; x <= 95; x++) tiles[x, 43].type = TileType.Platform;
            for (int y = 32; y <= 47; y++) tiles[68, y].verticalPole = true;
            for (int y = 32; y <= 47; y++) tiles[92, y].verticalPole = true;

            // Room 8: Cyan (gap platforms + rods for jet-leaps)
            SetSolidRect(110, 32, 5, 5);
            for (int x = 118; x <= 130; x++) tiles[x, 38].type = TileType.Platform;
            for (int x = 108; x <= 122; x++) tiles[x, 43].type = TileType.Platform;
            for (int y = 32; y <= 47; y++) tiles[112, y].verticalPole = true;
            // PolePlant replaces this climb pole; the divider at x = 137 keeps its tendrils out of the next room.
            for (int x = 105; x <= 135; x++) tiles[x, 41].horizontalPole = true;

            // Room 9: Red (wide arena + sniper perch + rods)
            SetSolidRect(158, 32, 10, 4);
            for (int x = 152; x <= 172; x++) tiles[x, 39].type = TileType.Platform;
            for (int y = 32; y <= 47; y++) tiles[150, y].verticalPole = true;
            for (int y = 32; y <= 47; y++) tiles[170, y].verticalPole = true;
            for (int x = 145; x <= 174; x++) tiles[x, 43].horizontalPole = true;

            // Top roof rod + side climb rods for full loop connectivity
            for (int y = 20; y <= 50; y++) tiles[3, y].verticalPole = true;
            for (int y = 20; y <= 50; y++) tiles[width - 3, y].verticalPole = true;
            for (int x = 3; x <= width - 3; x++) tiles[x, 50].horizontalPole = true;

            ScaleWorldTiles();
            BuildTestMapVisuals();
        }

        private void CreateVerticalRoomShaft(int poleX, int minY, int maxY, int hatchY)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int x = poleX + dx;
                if (!InBounds(x, hatchY)) continue;
                tiles[x, hatchY].type = TileType.Platform;
                if (InBounds(x, hatchY + 1)) tiles[x, hatchY + 1].type = TileType.Air;
            }
            for (int y = minY; y <= maxY; y++)
            {
                if (InBounds(poleX, y)) tiles[poleX, y].verticalPole = true;
            }
        }

        public void BuildConnectedWorld()
        {
            if (useLizardTestMap)
            {
                BuildLizardTestMap();
                return;
            }

            ClearVisuals();
            theme = RoomTheme.ConnectedWorld;
            width = 250;
            height = 56;
            hasWater = true;
            openSky = true;
            waterLevel = 320f;
            tiles = new Tile[width, height];

            for (int x = 0; x < width; x++) SetSolidRect(x, 0, 1, 2);
            for (int y = 0; y < height; y++)
            {
                SetSolidRect(0, y, 2, 1);
                SetSolidRect(width - 2, y, 2, 1);
            }

            // ==================== REGION 1: SHORELINE & MOON'S SHRINE (x = 2..72) ====================
            SetSolidRect(2, 2, 14, 18);
            tiles[16, 18].type = TileType.SlopeUpLeft;
            tiles[17, 17].type = TileType.SlopeUpLeft;

            SetSolidRect(24, 20, 24, 3);
            for (int x = 22; x <= 49; x++) tiles[x, 23].type = TileType.Platform;

            SetSolidRect(24, 30, 3, 4);
            SetSolidRect(45, 30, 3, 4);
            SetSolidRect(24, 33, 24, 3);
            SetSolidRect(22, 36, 14, 2);

            for (int x = 15; x <= 24; x++) tiles[x, 23].type = TileType.Platform;
            for (int y = 16; y <= 36; y++) tiles[22, y].verticalPole = true;
            for (int y = 16; y <= 36; y++) tiles[49, y].verticalPole = true;

            SetSolidRect(54, 2, 16, 15);
            tiles[53, 16].type = TileType.SlopeUpRight;
            tiles[70, 16].type = TileType.SlopeUpLeft;
            for (int y = 14; y <= 36; y++) tiles[56, y].verticalPole = true;
            for (int y = 14; y <= 36; y++) tiles[68, y].verticalPole = true;

            // ==================== REGION 2: LEVIATHAN DEEP OCEAN & SKY ISLANDS (x = 72..180) ====================
            SetSolidRect(80, 28, 22, 10);
            tiles[78, 37].type = TileType.SlopeUpRight;
            tiles[79, 37].type = TileType.SlopeUpRight;

            int[] v1Poles = { 104, 108, 112, 116 };
            for (int p = 0; p < v1Poles.Length; p++)
            {
                int px = v1Poles[p];
                for (int y = 14; y <= 40; y++) tiles[px, y].verticalPole = true;
            }
            for (int x = 100; x <= 120; x++)
            {
                tiles[x, 26].horizontalPole = true;
                tiles[x, 34].horizontalPole = true;
                tiles[x, 40].type = TileType.Platform;
            }

            SetSolidRect(118, 26, 30, 12);
            tiles[116, 37].type = TileType.SlopeUpRight;
            tiles[148, 37].type = TileType.SlopeUpLeft;
            SetSolidRect(130, 38, 6, 12);
            for (int y = 22; y <= 52; y++) tiles[124, y].verticalPole = true;
            for (int y = 22; y <= 52; y++) tiles[142, y].verticalPole = true;
            for (int x = 116; x <= 150; x++) tiles[x, 38].type = TileType.Platform;

            int[] v2Poles = { 150, 154, 158, 162 };
            for (int p = 0; p < v2Poles.Length; p++)
            {
                int px = v2Poles[p];
                for (int y = 14; y <= 40; y++) tiles[px, y].verticalPole = true;
            }
            for (int x = 146; x <= 168; x++)
            {
                tiles[x, 26].horizontalPole = true;
                tiles[x, 34].horizontalPole = true;
                tiles[x, 40].type = TileType.Platform;
            }

            SetSolidRect(166, 28, 20, 10);
            tiles[186, 37].type = TileType.SlopeUpLeft;

            // Small floating island above the deep basin water surface.
            SetSolidRect(122, 18, 9, 2);
            tiles[121, 18].type = TileType.SlopeUpRight;
            tiles[131, 18].type = TileType.SlopeUpLeft;

            // ==================== REGION 3: METROPOLIS COLOSSUS (x = 180..248) ====================
            SetSolidRect(188, 2, 14, 18);
            SetSolidRect(192, 20, 10, 14);
            SetSolidRect(196, 34, 8, 12);

            for (int x = 186; x <= 224; x++) tiles[x, 24].type = TileType.Platform;
            for (int x = 196; x <= 246; x++) tiles[x, 36].type = TileType.Platform;
            for (int y = 2; y <= 44; y++) tiles[206, y].verticalPole = true;
            for (int y = 20; y <= 50; y++) tiles[224, y].verticalPole = true;

            SetSolidRect(228, 2, 18, 24);
            SetSolidRect(234, 26, 12, 16);
            SetSolidRect(238, 42, 8, 10);
            for (int y = 16; y <= 52; y++) tiles[232, y].verticalPole = true;

            for (int x = 14; x <= 240; x++)
            {
                tiles[x, 22].horizontalPole = true;
                tiles[x, 32].horizontalPole = true;
                tiles[x, 42].horizontalPole = true;
            }

            ScaleWorldTiles();
            BuildVisuals();
            CreateAmbientMotes();
        }

        public void ApplyWaterBuoyancy(BodyChunk chunk, bool isRock = false)
        {
            if (!hasWater || chunk.pos.y >= waterLevel) return;
            if (isRock)
            {
                chunk.vel.y -= gravity * 0.15f;
                chunk.vel *= 0.88f;
                return;
            }
            float depth = Mathf.Clamp01((waterLevel - chunk.pos.y) / 22f);
            chunk.vel.y += gravity * (0.78f + depth * 0.35f);
            chunk.vel *= 0.89f;
        }

        private void ClearVisuals()
        {
            foreach (GameObject go in createdLayers) if (go != null) Destroy(go);
            createdLayers.Clear();
            foreach (Mesh m in createdMeshes) if (m != null) Destroy(m);
            createdMeshes.Clear();
            foreach (Material mat in createdMaterials) if (mat != null) Destroy(mat);
            createdMaterials.Clear();
            if (motes != null)
            {
                for (int i = 0; i < motes.Length; i++)
                    if (motes[i].tr != null) Destroy(motes[i].tr.gameObject);
                motes = null;
            }
        }

        private void OnDestroy()
        {
            ClearVisuals();
            if (moteSprite != null) Destroy(moteSprite);
            if (moteTex != null) Destroy(moteTex);
        }

        private void Update()
        {
            if (motes == null) return;
            float maxW = width * TileSize;
            float maxH = height * TileSize;
            for (int i = 0; i < motes.Length; i++)
            {
                motes[i].pos += motes[i].vel * Time.deltaTime;
                if (motes[i].pos.x > maxW) motes[i].pos.x = 20f * WorldScale;
                if (motes[i].pos.x < 10f * WorldScale) motes[i].pos.x = maxW - 20f * WorldScale;
                if (motes[i].pos.y < waterLevel - 10f * WorldScale) motes[i].pos.y = maxH - 30f * WorldScale;
                motes[i].tr.position = new Vector3(motes[i].pos.x, motes[i].pos.y, 4f);
            }
        }

        private void SetSolidRect(int startX, int startY, int w, int h)
        {
            for (int x = startX; x < startX + w; x++)
                for (int y = startY; y < startY + h; y++)
                    if (InBounds(x, y)) tiles[x, y].type = TileType.Solid;
        }

        private void ScaleWorldTiles()
        {
            int sourceWidth = width;
            int sourceHeight = height;
            Tile[,] sourceTiles = tiles;
            sourceTileXStarts = new int[sourceWidth + 1];
            sourceTileYStarts = new int[sourceHeight + 1];
            sourceTileXScales = new int[sourceWidth];
            sourceTileYScales = new int[sourceHeight];

            for (int x = 0; x < sourceWidth; x++)
            {
                sourceTileXScales[x] = useLizardTestMap && x >= LeviathanPoolStartX && x < LeviathanPoolEndX
                    ? LeviathanPoolScale
                    : WorldScale;
                sourceTileXStarts[x + 1] = sourceTileXStarts[x] + sourceTileXScales[x];
            }
            for (int y = 0; y < sourceHeight; y++)
            {
                sourceTileYScales[y] = useLizardTestMap && y >= LeviathanPoolStartY && y < LeviathanPoolEndY
                    ? LeviathanPoolScale
                    : WorldScale;
                sourceTileYStarts[y + 1] = sourceTileYStarts[y] + sourceTileYScales[y];
            }

            Tile[,] scaledTiles = new Tile[sourceTileXStarts[sourceWidth], sourceTileYStarts[sourceHeight]];

            for (int x = 0; x < sourceWidth; x++)
            {
                for (int y = 0; y < sourceHeight; y++)
                {
                    Tile sourceTile = sourceTiles[x, y];
                    int scaleX = sourceTileXScales[x];
                    int scaleY = sourceTileYScales[y];
                    for (int dx = 0; dx < scaleX; dx++)
                    {
                        for (int dy = 0; dy < scaleY; dy++)
                        {
                            Tile scaledTile = sourceTile;
                            if (sourceTile.type == TileType.SlopeUpRight)
                            {
                                scaledTile.type = ScaleSlope(sourceTile.type, dx, dy, scaleX, scaleY);
                            }
                            else if (sourceTile.type == TileType.SlopeUpLeft)
                            {
                                scaledTile.type = ScaleSlope(sourceTile.type, dx, dy, scaleX, scaleY);
                            }

                            scaledTiles[sourceTileXStarts[x] + dx, sourceTileYStarts[y] + dy] = scaledTile;
                        }
                    }
                }
            }

            tiles = scaledTiles;
            width = sourceTileXStarts[sourceWidth];
            height = sourceTileYStarts[sourceHeight];
            waterLevel = SourceYToWorld(waterLevel);
        }

        private static TileType ScaleSlope(TileType type, int dx, int dy, int scaleX, int scaleY)
        {
            float xMin = (float)dx / scaleX;
            float xMax = (float)(dx + 1) / scaleX;
            float yMin = (float)dy / scaleY;
            float yMax = (float)(dy + 1) / scaleY;

            if (type == TileType.SlopeUpRight)
            {
                if (yMax <= xMin) return TileType.Solid;
                if (yMin >= xMax) return TileType.Air;
                return TileType.SlopeUpRight;
            }

            if (yMax <= 1f - xMax) return TileType.Solid;
            if (yMin >= 1f - xMin) return TileType.Air;
            return TileType.SlopeUpLeft;
        }

        public bool InBounds(int x, int y) => x >= 0 && x < width && y >= 0 && y < height;

        public Tile GetTile(int x, int y)
        {
            if (openSky && y >= height && x >= 0 && x < width) return new Tile { type = TileType.Air };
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

            float lx = worldPos.x - tc.x * TileSize;
            float ly = worldPos.y - tc.y * TileSize;
            return (t == TileType.SlopeUpRight) ? (ly <= lx) : (ly <= TileSize - lx);
        }

        public Vector2Int WorldToTile(Vector2 pos) =>
            new Vector2Int(Mathf.FloorToInt(pos.x / TileSize), Mathf.FloorToInt(pos.y / TileSize));

        public Vector2 TileToWorldCenter(int x, int y) =>
            new Vector2((x + 0.5f) * TileSize, (y + 0.5f) * TileSize);

        public Vector2 SourceTileToWorldCenter(int x, int y) =>
            new Vector2(SourceXToWorld((x + 0.5f) * TileSize), SourceYToWorld((y + 0.5f) * TileSize));

        public float SourceTileBoundaryToWorldX(int x) => SourceXToWorld(x * TileSize);

        public float SourceTileBoundaryToWorldY(int y) => SourceYToWorld(y * TileSize);

        private float SourceXToWorld(float sourceWorldX) =>
            SourceCoordinateToWorld(sourceWorldX, sourceTileXStarts, sourceTileXScales);

        private float SourceYToWorld(float sourceWorldY) =>
            SourceCoordinateToWorld(sourceWorldY, sourceTileYStarts, sourceTileYScales);

        private float SourceCoordinateToWorld(float sourceWorldPosition, int[] starts, int[] scales)
        {
            if (starts == null || scales == null)
                return sourceWorldPosition * WorldScale;

            float sourceTile = sourceWorldPosition / TileSize;
            int tileIndex = Mathf.FloorToInt(sourceTile);
            if (tileIndex < 0)
                return sourceWorldPosition * WorldScale;
            if (tileIndex >= scales.Length)
                return (starts[scales.Length] + (sourceTile - scales.Length) * WorldScale) * TileSize;

            float scaledTile = starts[tileIndex] + (sourceTile - tileIndex) * scales[tileIndex];
            return scaledTile * TileSize;
        }

        private static Mesh CreateRoomMesh()
        {
            Mesh mesh = new Mesh();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            return mesh;
        }

        private static Mesh ScaleMesh(Mesh mesh, float scale)
        {
            Vector3[] vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
                vertices[i] *= scale;
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            return mesh;
        }

        private Mesh TransformSourceMesh(Mesh mesh)
        {
            Vector3[] vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
            {
                vertices[i].x = SourceXToWorld(vertices[i].x);
                vertices[i].y = SourceYToWorld(vertices[i].y);
            }
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            return mesh;
        }

        public bool HasLineOfSight(Vector2 a, Vector2 b)
        {
            Vector2 delta = b - a;
            float dist = delta.magnitude;
            if (dist < 1f) return true;
            int steps = Mathf.CeilToInt(dist / 6f);
            Vector2 step = delta / steps;
            Vector2 p = a;
            for (int i = 1; i < steps; i++)
            {
                p += step;
                if (IsPointSolid(p)) return false;
            }
            return true;
        }

        // ==================== TEST MAP VISUALS (LIGHTWEIGHT) ====================

        private void BuildTestMapVisuals()
        {
            CreateColoredLayer("RoomSky", 16f, -100, BuildSkyMesh());
            CreateColoredLayer("TestRoomBackdrops", 8f, -60, BuildTestRoomBackdropsMesh());
            CreateColoredLayer("ForegroundTerrain", 0f, 0, BuildForegroundTerrainMesh());
            CreateColoredLayer("PolesAndGrates", 1f, -10, BuildPropsMesh());
            CreateColoredLayer("WaterSurface", -1.6f, 15, BuildTestPoolWaterMesh());
        }

        private Mesh BuildTestRoomBackdropsMesh()
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> t = new List<int>();

            Color normalRoomBg = new Color(0.76f, 0.52f, 0.43f, 0.85f);
            Color darkCaveBg = new Color(0.14f, 0.10f, 0.15f, 0.94f); // Darker backdrop for Black mole lizard room

            // Lower 5 rooms (y = 7..18)
            AddColoredQuad(v, c, t, 2 * TileSize, 7 * TileSize, 35 * TileSize, 18 * TileSize, normalRoomBg);
            AddColoredQuad(v, c, t, 36 * TileSize, 7 * TileSize, 70 * TileSize, 18 * TileSize, normalRoomBg);
            AddColoredQuad(v, c, t, 71 * TileSize, 7 * TileSize, 105 * TileSize, 18 * TileSize, normalRoomBg);
            AddColoredQuad(v, c, t, 106 * TileSize, 7 * TileSize, 140 * TileSize, 18 * TileSize, normalRoomBg);
            AddColoredQuad(v, c, t, 141 * TileSize, 2 * TileSize, 178 * TileSize, 18 * TileSize, normalRoomBg);

            // Upper 4 rooms
            AddColoredQuad(v, c, t, 22 * TileSize, 32 * TileSize, 59 * TileSize, 48 * TileSize, normalRoomBg);
            AddColoredQuad(v, c, t, 60 * TileSize, 32 * TileSize, 98 * TileSize, 48 * TileSize, darkCaveBg);
            AddColoredQuad(v, c, t, 99 * TileSize, 32 * TileSize, 137 * TileSize, 48 * TileSize, normalRoomBg);
            AddColoredQuad(v, c, t, 138 * TileSize, 32 * TileSize, 178 * TileSize, 48 * TileSize, normalRoomBg);

            Mesh m = CreateRoomMesh();
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return TransformSourceMesh(m);
        }

        private Mesh BuildTestPoolWaterMesh()
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> t = new List<int>();

            Color deepPool = new Color(0.08f, 0.06f, 0.11f, 0.72f);
            Color foamLine = new Color(0.84f, 0.54f, 0.40f, 0.70f);

            float x0 = SourceTileBoundaryToWorldX(LeviathanPoolStartX);
            float x1 = SourceTileBoundaryToWorldX(LeviathanPoolEndX);
            float y0 = SourceTileBoundaryToWorldY(LeviathanPoolStartY);
            AddColoredQuad(v, c, t, x0, y0, x1, waterLevel, deepPool);
            AddColoredQuad(v, c, t, x0, waterLevel - 3.5f * LeviathanPoolScale, x1, waterLevel, foamLine);

            Mesh m = CreateRoomMesh();
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return m;
        }

        // ==================== SKY ISLANDS VISUAL PIPELINE ====================

        private void BuildVisuals()
        {
            CreateColoredLayer("RoomSky", 16f, -100, BuildSkyMesh());
            CreateColoredLayer("DistantSilhouettes", 12f, -80, BuildBgDetailMesh());
            CreateColoredLayer("MidgroundRuins", 5f, -60, BuildMidgroundMesh());
            CreateColoredLayer("ForegroundTerrain", 0f, 0, BuildForegroundTerrainMesh());
            CreateColoredLayer("PolesAndGrates", 1f, -10, BuildPropsMesh());
            if (hasWater) CreateColoredLayer("WaterSurface", -1.6f, 15, BuildWaterMesh());
        }

        private void CreateColoredLayer(string layerName, float zPos, int sortOrder, Mesh mesh)
        {
            GameObject go = new GameObject(layerName);
            go.transform.SetParent(transform);
            go.transform.position = new Vector3(0f, 0f, zPos);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            Material mat = new Material(Shader.Find("Sprites/Default"));
            mat.color = Color.white;
            mr.sharedMaterial = mat;
            mr.sortingOrder = sortOrder;
            createdLayers.Add(go);
            createdMeshes.Add(mesh);
            createdMaterials.Add(mat);
        }

        private Mesh BuildSkyMesh()
        {
            float w = width * TileSize;
            float h = height * TileSize;
            Color bot = new Color(0.86f, 0.58f, 0.44f, 1f);
            Color top = new Color(0.46f, 0.28f, 0.34f, 1f);

            Mesh m = CreateRoomMesh();
            m.vertices = new[] { new Vector3(0, 0), new Vector3(w, 0), new Vector3(w, h), new Vector3(0, h) };
            m.colors = new[] { bot, bot, top, top };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            return m;
        }

        private Mesh BuildBgDetailMesh()
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> t = new List<int>();
            float maxW = width * TileSize / WorldScale;

            Color farHaze = new Color(0.72f, 0.48f, 0.38f, 1f);
            Color midHaze = new Color(0.58f, 0.38f, 0.34f, 1f);
            Color darkHaze = new Color(0.45f, 0.29f, 0.28f, 1f);
            Color grooveCol = new Color(0.38f, 0.24f, 0.24f, 1f);

            for (float x = 80f; x < maxW - 140f; x += 320f)
            {
                AddColoredQuad(v, c, t, x, 260f, x + 190f, 840f, farHaze);
                AddColoredQuad(v, c, t, x + 40f, 340f, x + 260f, 680f, midHaze);

                AddDiagonalBeam(v, c, t, x + 160f, 320f, x + 310f, 820f, 9f, farHaze);
                AddDiagonalBeam(v, c, t, x + 310f, 320f, x + 160f, 820f, 9f, farHaze);

                AddColoredQuad(v, c, t, x + 60f, 440f, x + 170f, 590f, darkHaze);
                for (float gy = 455f; gy < 580f; gy += 16f)
                    AddColoredQuad(v, c, t, x + 70f, gy, x + 160f, gy + 5f, grooveCol);

                AddLouveredTurbine(v, c, t, new Vector2(x + 20f, 520f), 62f, darkHaze, grooveCol);
            }

            Mesh m = CreateRoomMesh();
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return ScaleMesh(m, WorldScale);
        }

        private Mesh BuildMidgroundMesh()
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> t = new List<int>();
            float maxW = width * TileSize / WorldScale;

            Color pipeCol = new Color(0.28f, 0.17f, 0.19f, 1f);
            Color pipeShade = new Color(0.18f, 0.11f, 0.14f, 1f);
            Color cableCol = new Color(0.15f, 0.09f, 0.12f, 1f);
            Color palmTrunk = new Color(0.26f, 0.16f, 0.17f, 1f);
            Color palmIndigo = new Color(0.30f, 0.25f, 0.62f, 1f);
            Color palmCyanTip = new Color(0.24f, 0.72f, 0.78f, 1f);
            Color sphereRelay = new Color(0.26f, 0.14f, 0.16f, 1f);

            for (float x = 140f; x < maxW - 300f; x += 380f)
            {
                AddColoredQuad(v, c, t, x, 320f, x + 22f, 960f, pipeCol);
                AddColoredQuad(v, c, t, x + 15f, 320f, x + 22f, 960f, pipeShade);
                AddHangingCable(v, c, t, x + 11f, 820f, x + 391f, 820f, 130f, cableCol);
                AddHangingCable(v, c, t, x + 11f, 620f, x + 391f, 620f, 90f, cableCol);
            }

            float[] palmX = { 340f, 660f, 1740f, 2000f, 2600f, 2900f, 3440f, 4050f, 4680f };
            float[] palmBaseY = { 710f, 700f, 760f, 760f, 760f, 760f, 760f, 720f, 840f };
            for (int i = 0; i < palmX.Length; i++)
            {
                float bend = (i % 2 == 0) ? 1f : -1f;
                AddCurvedFeatherPalm(v, c, t, new Vector2(palmX[i], palmBaseY[i]), 160f + (i % 3) * 35f, bend, palmTrunk, palmIndigo, palmCyanTip);
            }

            float[] dishX = { 540f, 1840f, 2500f, 3520f, 4200f };
            for (int i = 0; i < dishX.Length; i++)
            {
                float dx = dishX[i];
                float dy = 760f;
                AddColoredQuad(v, c, t, dx - 2f, dy, dx + 2f, dy + 65f, cableCol);
                AddCircleBlob(v, c, t, new Vector2(dx, dy + 72f), 16f, sphereRelay);
            }

            Mesh m = CreateRoomMesh();
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return ScaleMesh(m, WorldScale);
        }

        private Mesh BuildWaterMesh()
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> t = new List<int>();
            float maxW = width * TileSize;

            Color deepOcean = new Color(0.08f, 0.06f, 0.11f, 0.70f);
            Color foamLine = new Color(0.84f, 0.54f, 0.40f, 0.65f);

            AddColoredQuad(v, c, t, 0f, 40f * WorldScale, maxW, waterLevel, deepOcean);
            AddColoredQuad(v, c, t, 0f, waterLevel - 3.5f * WorldScale, maxW, waterLevel, foamLine);

            Mesh m = CreateRoomMesh();
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return m;
        }

        private Mesh BuildForegroundTerrainMesh()
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> t = new List<int>();

            Color concrete = new Color(0.08f, 0.055f, 0.08f, 1f);
            Color panelInset = new Color(0.14f, 0.09f, 0.12f, 1f);
            Color bevel = new Color(0.32f, 0.18f, 0.18f, 1f);
            Color topSunEdge = new Color(0.54f, 0.32f, 0.25f, 1f);
            Color grassTuft = new Color(0.46f, 0.30f, 0.20f, 1f);
            Color vineCol = new Color(0.06f, 0.04f, 0.06f, 1f);
            Color shadow = new Color(0.02f, 0.015f, 0.025f, 0.65f);

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    Tile tile = tiles[x, y];
                    float x0 = x * TileSize, y0 = y * TileSize, x1 = x0 + TileSize, y1 = y0 + TileSize;

                    if (tile.type == TileType.Solid)
                    {
                        AddColoredQuad(v, c, t, x0, y0, x1, y1, concrete);

                        if ((x + y) % 3 == 0 && x % 2 == 0)
                            AddColoredQuad(v, c, t, x0 + 4f, y0 + 4f, x1 - 4f, y1 - 4f, panelInset);

                        if (y - 1 >= 0 && tiles[x, y - 1].type == TileType.Air)
                        {
                            AddColoredQuad(v, c, t, x0, y0 - 8f, x1, y0, shadow);
                            if (x % 2 == 0)
                            {
                                float vineLen = 8f + ((x * 7) % 14);
                                AddColoredQuad(v, c, t, x0 + 4f, y0 - vineLen, x0 + 6.5f, y0, vineCol);
                                AddColoredQuad(v, c, t, x0 + 13f, y0 - vineLen * 0.6f, x0 + 15f, y0, vineCol);
                            }
                        }

                        if (x - 1 >= 0 && tiles[x - 1, y].type == TileType.Air)
                            AddColoredQuad(v, c, t, x0, y0, x0 + 2.5f, y1, bevel);
                        if (x + 1 < width && tiles[x + 1, y].type == TileType.Air)
                            AddColoredQuad(v, c, t, x1 - 2.5f, y0, x1, y1, bevel);

                        if (y + 1 < height && tiles[x, y + 1].type == TileType.Air && !tiles[x, y + 1].verticalPole)
                        {
                            AddColoredQuad(v, c, t, x0, y1 - 3.2f, x1, y1, topSunEdge);
                            if ((x * 3) % 4 != 0)
                                AddColoredTri(v, c, t, new Vector2(x0 + 3f, y1), new Vector2(x0 + 12f, y1), new Vector2(x0 + 7f, y1 + 6f + (x % 4)), grassTuft);
                        }
                    }
                    else if (tile.type == TileType.SlopeUpRight)
                    {
                        AddColoredTri(v, c, t, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), concrete);
                        AddColoredTri(v, c, t, new Vector2(x0, y0), new Vector2(x1, y1 - 2.5f), new Vector2(x1, y1), topSunEdge);
                    }
                    else if (tile.type == TileType.SlopeUpLeft)
                    {
                        AddColoredTri(v, c, t, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x0, y1), concrete);
                        AddColoredTri(v, c, t, new Vector2(x1, y0), new Vector2(x0, y1), new Vector2(x0, y1 - 2.5f), topSunEdge);
                    }
                }
            }

            Mesh m = CreateRoomMesh();
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return m;
        }

        private Mesh BuildPropsMesh()
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> t = new List<int>();

            Color grateCol = new Color(0.28f, 0.17f, 0.19f, 1f);
            Color poleCol = new Color(0.18f, 0.10f, 0.12f, 1f);
            Color poleHighlight = new Color(0.45f, 0.25f, 0.22f, 1f);

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    Tile tile = tiles[x, y];
                    float x0 = x * TileSize, y0 = y * TileSize, x1 = x0 + TileSize, y1 = y0 + TileSize;

                    if (tile.type == TileType.Platform)
                        AddColoredQuad(v, c, t, x0, y1 - 4.2f, x1, y1, grateCol);
                    if (tile.verticalPole)
                    {
                        AddColoredQuad(v, c, t, x0 + 8.8f, y0, x0 + 11.2f, y1, poleCol);
                        AddColoredQuad(v, c, t, x0 + 8.8f, y0, x0 + 9.6f, y1, poleHighlight);
                    }
                    if (tile.horizontalPole)
                    {
                        AddColoredQuad(v, c, t, x0, y0 + 8.8f, x1, y0 + 11.2f, poleCol);
                        AddColoredQuad(v, c, t, x0, y0 + 10.4f, x1, y0 + 11.2f, poleHighlight);
                    }
                }
            }

            Mesh m = CreateRoomMesh();
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return m;
        }

        private void CreateAmbientMotes()
        {
            moteTex = new Texture2D(8, 8);
            moteTex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    moteTex.SetPixel(x, y, new Color(1, 1, 1, 0.6f));
            moteTex.Apply();
            moteSprite = Sprite.Create(moteTex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f), 8);

            motes = new AmbientMote[48];
            for (int i = 0; i < motes.Length; i++)
            {
                GameObject go = new GameObject("Mote");
                go.transform.SetParent(transform);
                go.transform.localScale = new Vector3(Random.Range(2.0f, 4.0f), Random.Range(2.0f, 4.0f), 1f);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = moteSprite;
                sr.color = new Color(0.98f, 0.78f, 0.55f, 0.28f);

                motes[i] = new AmbientMote
                {
                    tr = go.transform,
                    pos = new Vector2(Random.Range(40f, width * TileSize - 40f), Random.Range(40f, height * TileSize - 40f)),
                    vel = new Vector2(Random.Range(15f, 42f), Random.Range(-3f, 7f))
                };
                createdLayers.Add(go);
            }
        }

        private static void AddCurvedFeatherPalm(List<Vector3> v, List<Color> c, List<int> t,
            Vector2 root, float height, float bendDir, Color trunkCol, Color frondIndigo, Color tipCyan)
        {
            int segs = 8;
            Vector2 prev = root;
            for (int i = 1; i <= segs; i++)
            {
                float frac = (float)i / segs;
                Vector2 cur = root + new Vector2(Mathf.Sin(frac * Mathf.PI * 0.85f) * 28f * bendDir, frac * height);
                Color segCol = Color.Lerp(trunkCol, frondIndigo, Mathf.Pow(frac, 1.5f));
                AddDiagonalBeam(v, c, t, prev.x, prev.y, cur.x, cur.y, Mathf.Lerp(5.5f, 2.5f, frac), segCol);
                prev = cur;
            }

            for (int f = -4; f <= 4; f++)
            {
                float ang = 90f + f * 18f;
                Vector2 frondDir = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
                Vector2 mid = prev + frondDir * 28f;
                Vector2 tip = mid + new Vector2(frondDir.x * 24f, frondDir.y * 12f - 18f);
                AddDiagonalBeam(v, c, t, prev.x, prev.y, mid.x, mid.y, 1.8f, frondIndigo);
                AddDiagonalBeam(v, c, t, mid.x, mid.y, tip.x, tip.y, 1.2f, tipCyan);
            }
        }

        private static void AddLouveredTurbine(List<Vector3> v, List<Color> c, List<int> t, Vector2 center, float radius, Color ringCol, Color slatCol)
        {
            AddCircleBlob(v, c, t, center, radius, ringCol);
            for (float y = -radius * 0.8f; y <= radius * 0.8f; y += 10f)
            {
                float halfW = Mathf.Sqrt(Mathf.Max(0f, radius * radius - y * y)) * 0.88f;
                AddColoredQuad(v, c, t, center.x - halfW, center.y + y - 2f, center.x + halfW, center.y + y + 2f, slatCol);
            }
        }

        private static void AddCircleBlob(List<Vector3> v, List<Color> c, List<int> t, Vector2 center, float rad, Color col)
        {
            int steps = 12;
            int centerIdx = v.Count;
            v.Add(center);
            c.Add(col);
            for (int i = 0; i <= steps; i++)
            {
                float a = (i / (float)steps) * Mathf.PI * 2f;
                v.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad);
                c.Add(col);
            }
            for (int i = 1; i <= steps; i++)
            {
                t.Add(centerIdx);
                t.Add(centerIdx + i + 1);
                t.Add(centerIdx + i);
            }
        }

        private static void AddDiagonalBeam(List<Vector3> v, List<Color> c, List<int> t, float x0, float y0, float x1, float y1, float halfW, Color col)
        {
            Vector2 d = new Vector2(x1 - x0, y1 - y0);
            if (d.sqrMagnitude < 0.0001f) return;
            Vector2 perp = new Vector2(-d.y, d.x).normalized * halfW;
            int idx = v.Count;
            v.Add(new Vector2(x0, y0) - perp); v.Add(new Vector2(x0, y0) + perp);
            v.Add(new Vector2(x1, y1) + perp); v.Add(new Vector2(x1, y1) - perp);
            c.Add(col); c.Add(col); c.Add(col); c.Add(col);
            t.Add(idx); t.Add(idx + 1); t.Add(idx + 2);
            t.Add(idx); t.Add(idx + 2); t.Add(idx + 3);
        }

        private static void AddHangingCable(List<Vector3> v, List<Color> c, List<int> t, float x0, float y0, float x1, float y1, float sag, Color col)
        {
            int segs = 14;
            for (int i = 0; i < segs; i++)
            {
                float t0 = (float)i / segs, t1 = (float)(i + 1) / segs;
                Vector2 p0 = new Vector2(Mathf.Lerp(x0, x1, t0), Mathf.Lerp(y0, y1, t0) - Mathf.Sin(t0 * Mathf.PI) * sag);
                Vector2 p1 = new Vector2(Mathf.Lerp(x0, x1, t1), Mathf.Lerp(y0, y1, t1) - Mathf.Sin(t1 * Mathf.PI) * sag);
                Vector2 perp = new Vector2(-(p1 - p0).y, (p1 - p0).x).normalized * 1.4f;
                int idx = v.Count;
                v.Add(p0 - perp); v.Add(p0 + perp); v.Add(p1 + perp); v.Add(p1 - perp);
                c.Add(col); c.Add(col); c.Add(col); c.Add(col);
                t.Add(idx); t.Add(idx + 1); t.Add(idx + 2);
                t.Add(idx); t.Add(idx + 2); t.Add(idx + 3);
            }
        }

        private static void AddColoredQuad(List<Vector3> v, List<Color> c, List<int> t, float x0, float y0, float x1, float y1, Color col)
        {
            int i = v.Count;
            v.Add(new Vector3(x0, y0)); v.Add(new Vector3(x1, y0)); v.Add(new Vector3(x1, y1)); v.Add(new Vector3(x0, y1));
            c.Add(col); c.Add(col); c.Add(col); c.Add(col);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
            t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        private static void AddColoredTri(List<Vector3> v, List<Color> c, List<int> t, Vector2 a, Vector2 b, Vector2 d, Color col)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(d);
            c.Add(col); c.Add(col); c.Add(col);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }
    }
}