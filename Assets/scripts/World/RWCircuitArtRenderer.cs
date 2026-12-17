using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public static class RWCircuitArtRenderer
    {
        public struct CircuitBackdropResult
        {
            public Texture2D texture;
            public Sprite sprite;
        }

        private static readonly byte[] ReliefShades = { 22, 30, 40, 52, 66, 82, 100 };
        private static readonly Color CharcoalBlack = new Color(4f / 255f, 2f / 255f, 0f, 1f); // #040200

        // =========================================================================
        // STACKED ROOM: UPPER SUPERSTRUCTURE SHAFT + LOWER SQUARE MOON CHAMBER
        // =========================================================================

        public static CircuitBackdropResult BuildStackedShaftAndMoonBackdrop(int tileWidth, int totalTileHeight, int splitY, float tileSize)
        {
            const int pxPerTile = 10;
            int w = tileWidth * pxPerTile;
            int h = totalTileHeight * pxPerTile;
            int splitPx = splitY * pxPerTile;

            byte[] hm = new byte[w * h];
            System.Random rng = new System.Random(773311);

            BuildSculptedReliefRegion(hm, w, h, 0, splitPx, w, h - splitPx, rng);
            CarveVerticalTempleColumns(hm, w, h, splitPx, h, rng);
            CarvePerforatedPlate(hm, w, h, 302, splitPx + 300, 6, 5, 5, 1);
            CarveSculptedCoreRing(hm, w, h, 334, splitPx + 486, 26, 15);

            BuildSculptedReliefRegion(hm, w, h, 0, 0, w, splitPx, new System.Random(884422));

            Color32[] buf = new Color32[w * h];
            ShadeShaftRegion(hm, buf, w, h, splitPx, h);
            ShadeSquareMoonRegion(hm, buf, w, h, 0, splitPx);

            return FinalizeTexture(buf, w, h, pxPerTile, tileSize);
        }

        public static CircuitBackdropResult BuildSquareMoonChamberBackdrop(int tileWidth, int tileHeight, float tileSize)
        {
            const int pxPerTile = 10;
            int w = tileWidth * pxPerTile;
            int h = tileHeight * pxPerTile;

            byte[] hm = new byte[w * h];
            BuildSculptedReliefRegion(hm, w, h, 0, 0, w, h, new System.Random(884422));

            Color32[] buf = new Color32[w * h];
            ShadeSquareMoonRegion(hm, buf, w, h, 0, h);

            return FinalizeTexture(buf, w, h, pxPerTile, tileSize);
        }

        private static void ShadeSquareMoonRegion(byte[] hm, Color32[] buf, int w, int h, int yStart, int yEnd)
        {
            float cx = 340f;

            // Inner pool color #35433E -> RGB(53, 67, 62)
            const float poolR = 53f;
            const float poolG = 67f;
            const float poolB = 62f;

            const float railInnerDist = 236f;
            const float railOuterDist = 248f;
            const float segOuterDist  = 268f;
            const float level3EndDist = 286f;
            const float level2EndDist = 308f;

            for (int y = yStart; y < yEnd; y++)
            {
                int ly = y - yStart;
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    int center = hm[idx];
                    int left = x > 0 ? hm[idx - 1] : center;
                    int up = y + 1 < h ? hm[(y + 1) * w + x] : center;
                    float bevel = ((center - left) + (center - up)) * 0.55f;
                    float relief = Mathf.Clamp(center + bevel, 10f, 145f);

                    float dx = Mathf.Abs(x - cx);
                    float dy = Mathf.Abs(ly - 330f);

                    float boxDist = Mathf.Max(dx, dy);
                    float bevelDist = (dx + dy) * 0.7071f;
                    float dist = Mathf.Max(boxDist, bevelDist - 68f);

                    if (dist < railInnerDist)
                    {
                        int gx = Mathf.Abs(x - 80) % 52;
                        int gy = Mathf.Abs(ly - 70) % 52;
                        bool grout = (gx == 0 || gy == 0 || gx == 51 || gy == 51);
                        bool groutHi = (gx == 1 || gy == 1);

                        float rimShade = Mathf.Lerp(1.02f, 0.70f, Mathf.SmoothStep(railInnerDist - 42f, railInnerDist, dist));
                        float tileMul = rimShade;
                        if (grout) tileMul *= 0.62f;
                        else if (groutHi) tileMul *= 1.07f;

                        buf[idx] = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt(poolR * tileMul), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(poolG * tileMul), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(poolB * tileMul), 0, 255),
                            255);
                    }
                    else if (dist < railOuterDist)
                    {
                        float u = (dist - railInnerDist) / (railOuterDist - railInnerDist);
                        float railLum;
                        if (u < 0.25f) railLum = 152f;
                        else if (u < 0.55f) railLum = 112f;
                        else if (u < 0.78f) railLum = 56f;
                        else railLum = 92f;

                        float perimPos = (dx > dy) ? ly : x;
                        if (((int)perimPos % 24) < 2) railLum *= 0.72f;

                        buf[idx] = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt(railLum * 0.90f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(railLum * 0.98f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(railLum * 0.95f), 0, 255),
                            255);
                    }
                    else if (dist < segOuterDist)
                    {
                        float perimCoord = (dx > dy) ? ly : x;
                        int segPitch = 28;
                        int inSeg = ((int)perimCoord) % segPitch;
                        bool isGap = inSeg < 3;

                        if (isGap)
                        {
                            float gVal = relief * 0.55f;
                            buf[idx] = new Color32(
                                (byte)Mathf.Clamp(Mathf.RoundToInt(gVal * 0.78f), 0, 255),
                                (byte)Mathf.Clamp(Mathf.RoundToInt(gVal * 0.96f), 0, 255),
                                (byte)Mathf.Clamp(Mathf.RoundToInt(gVal * 0.85f), 0, 255),
                                255);
                        }
                        else
                        {
                            bool edge = (inSeg == 3 || inSeg == segPitch - 1 || dist < railOuterDist + 2f || dist > segOuterDist - 2f);
                            buf[idx] = edge ? new Color32(28, 25, 22, 255) : new Color32(4, 2, 0, 255); // #040200
                        }
                    }
                    else
                    {
                        float lineMask = Mathf.Clamp01((relief - 24f) / 76f);
                        float r = 4f + relief * 0.14f;
                        float g = 2f + relief * 0.14f;
                        float b = 0f + relief * 0.14f;

                        if (dist < level3EndDist)
                        {
                            r += lineMask * 34f;
                            g += lineMask * 46f;
                            b += lineMask * 38f;
                        }
                        else if (dist < level2EndDist)
                        {
                            r += lineMask * 48f;
                            g += lineMask * 24f;
                            b += lineMask * 24f;
                        }
                        else
                        {
                            r += lineMask * 34f;
                            g += lineMask * 24f;
                            b += lineMask * 19f;
                        }

                        buf[idx] = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255),
                            255);
                    }
                }
            }
        }

        private static void ShadeShaftRegion(byte[] hm, Color32[] buf, int w, int h, int yStart, int yEnd)
        {
            for (int y = yStart; y < yEnd; y++)
            {
                int ly = y - yStart;
                float vHalfWidth = ly < 340 ? Mathf.Lerp(65f, 215f, Mathf.Clamp01((ly - 75f) / 265f)) : 225f;

                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    int center = hm[idx];
                    int left = x > 0 ? hm[idx - 1] : center;
                    int up = y + 1 < h ? hm[(y + 1) * w + x] : center;
                    float bevel = ((center - left) + (center - up)) * 0.55f;

                    float grey = Mathf.Clamp(center + bevel, 8f, 155f);
                    float distCenter = Mathf.Abs(x - 340f);
                    float valley = Mathf.Clamp01(1f - (distCenter - vHalfWidth * 0.55f) / (vHalfWidth * 0.55f));
                    grey *= Mathf.Lerp(0.46f, 1.16f, valley);

                    float topWash = Mathf.Clamp01(1f - Mathf.Abs(x - 325f) / 130f) * Mathf.Clamp01((ly - 610f) / 150f);
                    float botWash = Mathf.Clamp01(1f - Mathf.Abs(ly - 65f) / 62f) * Mathf.Clamp01(1f - Mathf.Abs(x - 340f) / 230f);
                    float redAmbient = Mathf.Clamp01(topWash * 0.58f + botWash * 0.58f);

                    buf[idx] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(grey + redAmbient * 82f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(grey + redAmbient * 4f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(grey + redAmbient * 6f), 0, 255),
                        255);
                }
            }
        }

        // =========================================================================
        // ROOM 1 & ROOM 3 STANDALONE BACKDROPS
        // =========================================================================

        public static CircuitBackdropResult BuildSuperstructureCircuitBackdrop(int tileWidth, int tileHeight, float tileSize)
        {
            const int pxPerTile = 10;
            int w = tileWidth * pxPerTile;
            int h = tileHeight * pxPerTile;

            byte[] hm = new byte[w * h];
            BuildSculptedReliefRegion(hm, w, h, 0, 0, w, h, new System.Random(421337));
            CarvePerforatedPlate(hm, w, h, 306, 222, 8, 7, 6, 2);
            CarvePerforatedPlate(hm, w, h, 244, 134, 6, 5, 5, 1);
            CarveSculptedCoreRing(hm, w, h, 398, 288, 42, 26);

            Color32[] buf = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float diagBoundaryX = 240f + y * 0.78f;
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    int center = hm[idx];
                    int left = x > 0 ? hm[idx - 1] : center;
                    int up = y + 1 < h ? hm[(y + 1) * w + x] : center;
                    float bevel = ((center - left) + (center - up)) * 0.55f;
                    float grey = Mathf.Clamp(center + bevel, 8f, 155f);

                    float lit = Mathf.Clamp01(1f - ((x - diagBoundaryX) + 3f) / 10f);
                    grey *= Mathf.Lerp(0.42f, 1.18f, lit);

                    float leftWash = Mathf.Clamp01(1f - Mathf.Abs(x - 105f) / 62f) * Mathf.Clamp01(1f - Mathf.Abs(y - 250f) / 190f);
                    float rightWash = Mathf.Clamp01(1f - Mathf.Abs(x - 520f) / 90f) * Mathf.Clamp01(1f - Mathf.Abs(y - 335f) / 88f);
                    float redAmbient = Mathf.Clamp01(leftWash * 0.65f + rightWash * 0.72f);

                    buf[idx] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(grey + redAmbient * 82f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(grey + redAmbient * 4f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(grey + redAmbient * 6f), 0, 255),
                        255);
                }
            }
            return FinalizeTexture(buf, w, h, pxPerTile, tileSize);
        }

        public static CircuitBackdropResult BuildSuperstructureShaftBackdrop(int tileWidth, int tileHeight, float tileSize)
        {
            const int pxPerTile = 10;
            int w = tileWidth * pxPerTile;
            int h = tileHeight * pxPerTile;

            byte[] hm = new byte[w * h];
            System.Random rng = new System.Random(773311);
            BuildSculptedReliefRegion(hm, w, h, 0, 0, w, h, rng);
            CarveVerticalTempleColumns(hm, w, h, 0, h, rng);
            CarvePerforatedPlate(hm, w, h, 302, 300, 6, 5, 5, 1);
            CarveSculptedCoreRing(hm, w, h, 334, 486, 26, 15);

            Color32[] buf = new Color32[w * h];
            ShadeShaftRegion(hm, buf, w, h, 0, h);
            return FinalizeTexture(buf, w, h, pxPerTile, tileSize);
        }

        public static Mesh BuildSquareMoonChamberDetailMesh(float tileSize, float yOffsetTiles = 0f)
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> t = new List<int>();

            float oy = yOffsetTiles * tileSize;
            Color whiteIcon = new Color(0.94f, 0.96f, 0.95f, 1f);

            AddQuad(v, c, t, 32.0f * tileSize, oy + 56.5f * tileSize, 36.0f * tileSize, oy + 61.0f * tileSize, CharcoalBlack);
            AddPipeBarsIcon(v, c, t, new Vector2(34.0f * tileSize, oy + 58.6f * tileSize), whiteIcon);
            AddQuad(v, c, t, 32.8f * tileSize, oy + 54.8f * tileSize, 33.2f * tileSize, oy + 56.5f * tileSize, CharcoalBlack);
            AddQuad(v, c, t, 34.8f * tileSize, oy + 54.8f * tileSize, 35.2f * tileSize, oy + 56.5f * tileSize, CharcoalBlack);

            Mesh m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return m;
        }

        public static Mesh BuildSuperstructureDetailMesh(float tileSize)
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> t = new List<int>();

            AddBeam(v, c, t, 31f * tileSize, 39.2f * tileSize, 37f * tileSize, 43.2f * tileSize, 3.2f, CharcoalBlack);
            AddBeam(v, c, t, 37f * tileSize, 39.2f * tileSize, 31f * tileSize, 43.2f * tileSize, 3.2f, CharcoalBlack);
            AddBeam(v, c, t, 45f * tileSize, 27f * tileSize, 58f * tileSize, 39f * tileSize, 7.5f, CharcoalBlack);
            AddBeam(v, c, t, 58f * tileSize, 27f * tileSize, 45f * tileSize, 39f * tileSize, 7.5f, CharcoalBlack);

            float[] dropX = { 10.5f, 13.8f, 17.5f, 24.5f, 28.2f, 43.5f };
            float[] dropTop = { 37f, 37f, 38f, 38f, 38f, 40f };
            float[] dropBot = { 21f, 3f, 30f, 30f, 30f, 21f };
            for (int i = 0; i < dropX.Length; i++)
            {
                float x = dropX[i] * tileSize;
                AddQuad(v, c, t, x - 1.3f, dropBot[i] * tileSize, x + 1.3f, dropTop[i] * tileSize, CharcoalBlack);
            }
            AddCircle(v, c, t, new Vector2(49.5f * tileSize, 13.5f * tileSize), 15f, CharcoalBlack);

            Mesh m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return m;
        }

        public static Mesh BuildSuperstructureShaftDetailMesh(float tileSize, float yOffsetTiles = 0f)
        {
            List<Vector3> v = new List<Vector3>();
            List<Color> c = new List<Color>();
            List<int> t = new List<int>();

            float oy = yOffsetTiles * tileSize;
            Color darkHose = new Color(9f / 255f, 6f / 255f, 3f / 255f, 1f);
            Color hoseGroove = new Color(0.06f, 0.055f, 0.05f, 1f);
            Color whiteIcon = new Color(0.92f, 0.92f, 0.94f, 1f);

            AddQuad(v, c, t, 8.2f * tileSize, oy + 10f * tileSize, 11.4f * tileSize, oy + 31f * tileSize, CharcoalBlack);
            AddQuad(v, c, t, 14.5f * tileSize, oy + 10f * tileSize, 17.5f * tileSize, oy + 26f * tileSize, CharcoalBlack);
            AddQuad(v, c, t, 11.4f * tileSize, oy + 25f * tileSize, 17.5f * tileSize, oy + 28f * tileSize, CharcoalBlack);

            AddQuad(v, c, t, 54.0f * tileSize, oy + 10f * tileSize, 57.2f * tileSize, oy + 30f * tileSize, CharcoalBlack);
            AddQuad(v, c, t, 57.2f * tileSize, oy + 24f * tileSize, 61.5f * tileSize, oy + 27f * tileSize, CharcoalBlack);

            AddCurvedHose(v, c, t, 15.5f * tileSize, oy + 41f * tileSize, 29.5f * tileSize, oy + 29f * tileSize, 23f * tileSize, oy + 36f * tileSize, 4.0f, darkHose, hoseGroove);
            AddCurvedHose(v, c, t, 29.5f * tileSize, oy + 29f * tileSize, 27.5f * tileSize, oy + 9f * tileSize, 25f * tileSize, oy + 19f * tileSize, 3.6f, darkHose, hoseGroove);
            AddCurvedHose(v, c, t, 35.5f * tileSize, oy + 75f * tileSize, 35.0f * tileSize, oy + 44f * tileSize, 38.5f * tileSize, oy + 60f * tileSize, 2.2f, CharcoalBlack, hoseGroove);
            AddCurvedHose(v, c, t, 35.0f * tileSize, oy + 44f * tileSize, 49.5f * tileSize, oy + 27f * tileSize, 41.5f * tileSize, oy + 31f * tileSize, 2.6f, darkHose, hoseGroove);

            AddSegmentedArm(v, c, t, new Vector2(17.5f * tileSize, oy + 52.0f * tileSize), new Vector2(27.2f * tileSize, oy + 53.6f * tileSize), -14f);
            AddSegmentedArm(v, c, t, new Vector2(53.0f * tileSize, oy + 53.4f * tileSize), new Vector2(38.5f * tileSize, oy + 51.6f * tileSize), 22f);

            AddPipeBarsIcon(v, c, t, new Vector2(32.0f * tileSize, oy + 72.5f * tileSize), whiteIcon);
            AddPipeBarsIcon(v, c, t, new Vector2(55.0f * tileSize, oy + 59.0f * tileSize), whiteIcon);
            AddPipeBarsIcon(v, c, t, new Vector2(32.0f * tileSize, oy + 9.2f * tileSize), whiteIcon);
            AddLeftArrowIcon(v, c, t, new Vector2(15.2f * tileSize, oy + 59.0f * tileSize), whiteIcon);
            AddLeftArrowIcon(v, c, t, new Vector2(15.2f * tileSize, oy + 42.0f * tileSize), whiteIcon);

            Mesh m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0);
            return m;
        }

        // =========================================================================
        // TEMPLE-WALL BAS-RELIEF SCULPTING
        // =========================================================================

        private static void BuildSculptedReliefRegion(byte[] hm, int w, int h, int rx, int ry, int rw, int rh, System.Random rng)
        {
            for (int py = ry; py < ry + rh; py++)
            {
                int row = py * w;
                for (int px = rx; px < rx + rw; px++) hm[row + px] = 28;
            }

            int y = ry;
            while (y < ry + rh)
            {
                int rowH = Mathf.Min(rng.Next(22, 46), ry + rh - y);
                int x = rx;
                while (x < rx + rw)
                {
                    int colW = Mathf.Min(rng.Next(24, 56), rx + rw - x);
                    byte baseElev = ReliefShades[rng.Next(1, 5)];
                    FillHRect(hm, w, h, x + 1, y + 1, colW - 2, rowH - 2, baseElev);

                    int motif = rng.Next(5);
                    if (motif == 0) CarveConcentricFrames(hm, w, h, x + 3, y + 3, colW - 6, rowH - 6, baseElev);
                    else if (motif == 1) CarveFlutedChannels(hm, w, h, x + 3, y + 3, colW - 6, rowH - 6, baseElev, rng.Next(2) == 0);
                    else if (motif == 2) CarveDenseCircuitTraces(hm, w, h, x + 2, y + 2, colW - 4, rowH - 4, baseElev, rng);
                    else if (motif == 3) CarveSteppedGlyphBlock(hm, w, h, x + 3, y + 3, colW - 6, rowH - 6, baseElev, rng);
                    else CarveMicroPerforatedPanel(hm, w, h, x + 4, y + 4, colW - 8, rowH - 8, baseElev);

                    x += colW;
                }
                y += rowH;
            }

            int longTraceCount = (rw * rh) / 650;
            for (int i = 0; i < longTraceCount; i++)
            {
                int sx = rng.Next(rx + 4, rx + rw - 4);
                int sy = rng.Next(ry + 4, ry + rh - 4);
                byte ridge = (byte)(rng.Next(2) == 0 ? 94 : 18);
                int segments = rng.Next(3, 7);
                bool horiz = rng.Next(2) == 0;

                for (int s = 0; s < segments; s++)
                {
                    int len = rng.Next(10, 38);
                    int dir = rng.Next(2) == 0 ? 1 : -1;
                    if (horiz)
                    {
                        int nx = Mathf.Clamp(sx + dir * len, rx + 2, rx + rw - 3);
                        DrawHHLine(hm, w, h, sx, nx, sy, ridge);
                        if (rng.Next(2) == 0) DrawHHLine(hm, w, h, sx, nx, sy + 2, ridge);
                        sx = nx;
                    }
                    else
                    {
                        int ny = Mathf.Clamp(sy + dir * len, ry + 2, ry + rh - 3);
                        DrawHVLine(hm, w, h, sx, sy, ny, ridge);
                        if (rng.Next(2) == 0) DrawHVLine(hm, w, h, sx + 2, sy, ny, ridge);
                        sy = ny;
                    }
                    FillHRect(hm, w, h, sx - 1, sy - 1, 3, 3, (byte)Mathf.Min(115, ridge + 18));
                    horiz = !horiz;
                }
            }
        }

        private static void CarveVerticalTempleColumns(byte[] hm, int w, int h, int yMin, int yMax, System.Random rng)
        {
            int[] colStarts = { 150, 212, 286, 374, 456, 515 };
            for (int c = 0; c < colStarts.Length; c++)
            {
                int cx = colStarts[c];
                int cw = rng.Next(36, 62);
                for (int rx = cx + 4; rx < cx + cw - 4; rx += 7)
                    DrawHVLine(hm, w, h, rx, yMin + 20, yMax - 20, (rx % 14 == 0) ? (byte)76 : (byte)22);
            }
        }

        private static void CarveConcentricFrames(byte[] hm, int w, int h, int x, int y, int bw, int bh, byte baseElev)
        {
            int inset = 0;
            bool raised = true;
            while (bw - inset * 2 >= 8 && bh - inset * 2 >= 8)
            {
                byte e = raised ? (byte)Mathf.Min(112, baseElev + 24) : (byte)Mathf.Max(14, baseElev - 18);
                StrokeHRect(hm, w, h, x + inset, y + inset, bw - inset * 2, bh - inset * 2, e);
                inset += 3;
                raised = !raised;
            }
        }

        private static void CarveFlutedChannels(byte[] hm, int w, int h, int x, int y, int bw, int bh, byte baseElev, bool horizontal)
        {
            byte groove = (byte)Mathf.Max(12, baseElev - 20);
            byte ridge = (byte)Mathf.Min(110, baseElev + 18);
            if (horizontal)
            {
                for (int py = y; py < y + bh; py += 4)
                {
                    DrawHHLine(hm, w, h, x, x + bw - 1, py, groove);
                    if (py + 2 < y + bh) DrawHHLine(hm, w, h, x, x + bw - 1, py + 2, ridge);
                }
            }
            else
            {
                for (int px = x; px < x + bw; px += 4)
                {
                    DrawHVLine(hm, w, h, px, y, y + bh - 1, groove);
                    if (px + 2 < x + bw) DrawHVLine(hm, w, h, px + 2, y, y + bh - 1, ridge);
                }
            }
        }

        private static void CarveDenseCircuitTraces(byte[] hm, int w, int h, int x, int y, int bw, int bh, byte baseElev, System.Random rng)
        {
            if (bw < 6 || bh < 6) return;
            int count = Mathf.Max(6, (bw * bh) / 48);
            for (int i = 0; i < count; i++)
            {
                int px = x + rng.Next(0, bw);
                int py = y + rng.Next(0, bh);
                int l1 = rng.Next(4, Mathf.Max(6, bw / 2));
                int l2 = rng.Next(4, Mathf.Max(6, bh / 2));
                byte val = (i % 2 == 0) ? (byte)Mathf.Min(115, baseElev + 28) : (byte)Mathf.Max(12, baseElev - 18);

                int ex = Mathf.Clamp(px + (rng.Next(2) == 0 ? l1 : -l1), x, x + bw - 1);
                int ey = Mathf.Clamp(py + (rng.Next(2) == 0 ? l2 : -l2), y, y + bh - 1);
                DrawHHLine(hm, w, h, px, ex, py, val);
                DrawHVLine(hm, w, h, ex, py, ey, val);
                FillHRect(hm, w, h, ex - 1, ey - 1, 2, 2, (byte)Mathf.Min(120, baseElev + 36));
            }
        }

        private static void CarveSteppedGlyphBlock(byte[] hm, int w, int h, int x, int y, int bw, int bh, byte baseElev, System.Random rng)
        {
            if (bw < 10 || bh < 10) return;
            byte deep = (byte)Mathf.Max(12, baseElev - 22);
            byte high = (byte)Mathf.Min(115, baseElev + 26);
            FillHRect(hm, w, h, x + 2, y + 2, bw - 4, bh - 4, deep);
            int mx = x + bw / 2, my = y + bh / 2;
            FillHRect(hm, w, h, mx - 2, y + 4, 4, bh - 8, high);
            FillHRect(hm, w, h, x + 4, my - 2, bw - 8, 4, high);
            if (rng.Next(2) == 0) FillHRect(hm, w, h, mx - 4, my - 4, 8, 8, deep);
        }

        private static void CarveMicroPerforatedPanel(byte[] hm, int w, int h, int x, int y, int bw, int bh, byte baseElev)
        {
            if (bw < 8 || bh < 8) return;
            FillHRect(hm, w, h, x, y, bw, bh, (byte)Mathf.Min(108, baseElev + 20));
            for (int py = y + 2; py < y + bh - 2; py += 4)
                for (int px = x + 2; px < x + bw - 2; px += 4)
                    FillHRect(hm, w, h, px, py, 2, 2, 14);
        }

        private static void CarvePerforatedPlate(byte[] hm, int w, int h, int gx, int gy, int cols, int rows, int pitch, int holeR)
        {
            int pw = cols * pitch + 6, ph = rows * pitch + 6;
            FillHRect(hm, w, h, gx - 3, gy - 3, pw, ph, 98);
            StrokeHRect(hm, w, h, gx - 3, gy - 3, pw, ph, 24);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    FillHCircle(hm, w, h, gx + c * pitch + pitch / 2, gy + r * pitch + pitch / 2, holeR, 10);
        }

        private static void CarveSculptedCoreRing(byte[] hm, int w, int h, int cx, int cy, int outerR, int innerR)
        {
            FillHCircle(hm, w, h, cx, cy, outerR + 3, 14);
            FillHRing(hm, w, h, cx, cy, outerR - 4, outerR, 105);
            FillHCircle(hm, w, h, cx, cy, outerR - 4, 22);
            FillHRing(hm, w, h, cx, cy, innerR - 2, innerR, 74);

            for (int i = 0; i < 11; i++)
            {
                float ang = Mathf.Lerp(0.15f * Mathf.PI, 0.85f * Mathf.PI, i / 10f);
                int px0 = cx + Mathf.RoundToInt(Mathf.Cos(ang) * outerR);
                int py0 = cy + Mathf.RoundToInt(Mathf.Sin(ang) * outerR);
                int len = (i % 2 == 0) ? 10 : 6;
                DrawHLineSeg(hm, w, h, px0, py0, cx + Mathf.RoundToInt(Mathf.Cos(ang) * (outerR + len)), cy + Mathf.RoundToInt(Mathf.Sin(ang) * (outerR + len)), 108);
            }
        }

        private static CircuitBackdropResult FinalizeTexture(Color32[] buf, int w, int h, int pxPerTile, float tileSize)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(buf);
            tex.Apply();
            return new CircuitBackdropResult
            {
                texture = tex,
                sprite = Sprite.Create(tex, new Rect(0, 0, w, h), Vector2.zero, pxPerTile / tileSize)
            };
        }

        private static void FillHRect(byte[] hm, int w, int h, int x, int y, int rw, int rh, byte val)
        {
            int x0 = Mathf.Max(0, x), y0 = Mathf.Max(0, y), x1 = Mathf.Min(w, x + rw), y1 = Mathf.Min(h, y + rh);
            for (int py = y0; py < y1; py++)
            {
                int row = py * w;
                for (int px = x0; px < x1; px++) hm[row + px] = val;
            }
        }

        private static void StrokeHRect(byte[] hm, int w, int h, int x, int y, int rw, int rh, byte val)
        {
            DrawHHLine(hm, w, h, x, x + rw - 1, y, val);
            DrawHHLine(hm, w, h, x, x + rw - 1, y + rh - 1, val);
            DrawHVLine(hm, w, h, x, y, y + rh - 1, val);
            DrawHVLine(hm, w, h, x + rw - 1, y, y + rh - 1, val);
        }

        private static void DrawHHLine(byte[] hm, int w, int h, int x0, int x1, int y, byte val)
        {
            if ((uint)y >= (uint)h) return;
            int a = Mathf.Max(0, Mathf.Min(x0, x1)), b = Mathf.Min(w - 1, Mathf.Max(x0, x1));
            int row = y * w;
            for (int x = a; x <= b; x++) hm[row + x] = val;
        }

        private static void DrawHVLine(byte[] hm, int w, int h, int x, int y0, int y1, byte val)
        {
            if ((uint)x >= (uint)w) return;
            int a = Mathf.Max(0, Mathf.Min(y0, y1)), b = Mathf.Min(h - 1, Mathf.Max(y0, y1));
            for (int y = a; y <= b; y++) hm[y * w + x] = val;
        }

        private static void DrawHLineSeg(byte[] hm, int w, int h, int x0, int y0, int x1, int y1, byte val)
        {
            int steps = Mathf.Max(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0));
            if (steps == 0) { if ((uint)x0 < (uint)w && (uint)y0 < (uint)h) hm[y0 * w + x0] = val; return; }
            for (int i = 0; i <= steps; i++)
            {
                float f = i / (float)steps;
                int px = Mathf.RoundToInt(Mathf.Lerp(x0, x1, f)), py = Mathf.RoundToInt(Mathf.Lerp(y0, y1, f));
                if ((uint)px < (uint)w && (uint)py < (uint)h) hm[py * w + px] = val;
            }
        }

        private static void FillHCircle(byte[] hm, int w, int h, int cx, int cy, int r, byte val)
        {
            int r2 = r * r;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                    if (dx * dx + dy * dy <= r2 && (uint)(cx + dx) < (uint)w && (uint)(cy + dy) < (uint)h)
                        hm[(cy + dy) * w + (cx + dx)] = val;
        }

        private static void FillHRing(byte[] hm, int w, int h, int cx, int cy, int rIn, int rOut, byte val)
        {
            int rIn2 = rIn * rIn, rOut2 = rOut * rOut;
            for (int dy = -rOut; dy <= rOut; dy++)
                for (int dx = -rOut; dx <= rOut; dx++)
                {
                    int d2 = dx * dx + dy * dy;
                    if (d2 >= rIn2 && d2 <= rOut2 && (uint)(cx + dx) < (uint)w && (uint)(cy + dy) < (uint)h)
                        hm[(cy + dy) * w + (cx + dx)] = val;
                }
        }

        private static void AddCurvedHose(List<Vector3> v, List<Color> c, List<int> t, float x0, float y0, float x1, float y1, float cx, float cy, float radius, Color bodyCol, Color ringCol)
        {
            int segs = 22;
            Vector2 p0 = new Vector2(x0, y0), ctrl = new Vector2(cx, cy), p1 = new Vector2(x1, y1);
            for (int i = 0; i < segs; i++)
            {
                Vector2 a = QuadBezier(p0, ctrl, p1, i / (float)segs);
                Vector2 b = QuadBezier(p0, ctrl, p1, (i + 1) / (float)segs);
                AddBeam(v, c, t, a.x, a.y, b.x, b.y, radius, (i % 2 == 0) ? bodyCol : ringCol);
            }
        }

        private static void AddSegmentedArm(List<Vector3> v, List<Color> c, List<int> t, Vector2 start, Vector2 end, float sag)
        {
            Color segCol = new Color(0.14f, 0.14f, 0.15f, 1f);
            Vector2 prev = start;
            for (int i = 1; i <= 12; i++)
            {
                float f = i / 12f;
                Vector2 cur = Vector2.Lerp(start, end, f) - new Vector2(0f, Mathf.Sin(f * Mathf.PI) * sag);
                AddBeam(v, c, t, prev.x, prev.y, cur.x, cur.y, 2.6f, segCol);
                AddCircle(v, c, t, prev, 2.4f, CharcoalBlack);
                prev = cur;
            }
        }

        private static void AddPipeBarsIcon(List<Vector3> v, List<Color> c, List<int> t, Vector2 center, Color col)
        {
            for (int i = -1; i <= 1; i++)
            {
                float bx = center.x + i * 3.5f;
                AddQuad(v, c, t, bx - 0.9f, center.y - 5f, bx + 0.9f, center.y + 5f, col);
            }
        }

        private static void AddLeftArrowIcon(List<Vector3> v, List<Color> c, List<int> t, Vector2 center, Color col)
        {
            AddTri(v, c, t, center + new Vector2(-5f, 0f), center + new Vector2(3f, 5f), center + new Vector2(3f, -5f), col);
        }

        private static Vector2 QuadBezier(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
        }

        private static void AddQuad(List<Vector3> v, List<Color> c, List<int> t, float x0, float y0, float x1, float y1, Color col)
        {
            int i = v.Count;
            v.Add(new Vector3(x0, y0)); v.Add(new Vector3(x1, y0)); v.Add(new Vector3(x1, y1)); v.Add(new Vector3(x0, y1));
            c.Add(col); c.Add(col); c.Add(col); c.Add(col);
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        private static void AddTri(List<Vector3> v, List<Color> c, List<int> t, Vector2 a, Vector2 b, Vector2 d, Color col)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(d);
            c.Add(col); c.Add(col); c.Add(col);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        private static void AddBeam(List<Vector3> v, List<Color> c, List<int> t, float x0, float y0, float x1, float y1, float halfW, Color col)
        {
            Vector2 d = new Vector2(x1 - x0, y1 - y0);
            if (d.sqrMagnitude < 0.0001f) return;
            Vector2 perp = new Vector2(-d.y, d.x).normalized * halfW;
            int idx = v.Count;
            v.Add(new Vector2(x0, y0) - perp); v.Add(new Vector2(x0, y0) + perp);
            v.Add(new Vector2(x1, y1) + perp); v.Add(new Vector2(x1, y1) - perp);
            c.Add(col); c.Add(col); c.Add(col); c.Add(col);
            t.Add(idx); t.Add(idx + 1); t.Add(idx + 2); t.Add(idx); t.Add(idx + 2); t.Add(idx + 3);
        }

        private static void AddCircle(List<Vector3> v, List<Color> c, List<int> t, Vector2 center, float rad, Color col)
        {
            int steps = 16;
            int centerIdx = v.Count;
            v.Add(center); c.Add(col);
            for (int i = 0; i <= steps; i++)
            {
                float a = (i / (float)steps) * Mathf.PI * 2f;
                v.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad); c.Add(col);
            }
            for (int i = 1; i <= steps; i++) { t.Add(centerIdx); t.Add(centerIdx + i + 1); t.Add(centerIdx + i); }
        }
    }
}