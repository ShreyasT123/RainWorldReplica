using UnityEngine;

namespace RainWorldReplica
{
    public enum ConnectionType { PullAndPush, Pull, Push }

    public class BodyChunk
    {
        public Vector2 pos;
        public Vector2 lastPos;
        public Vector2 vel;
        public float rad;
        public float mass;
        public float terrainFriction = 0.85f;
        public float airFriction = 0.999f;

        public Vector2Int contactPoint;
        public Vector2Int lastContactPoint;
        public Vector2 terrainNormal;
        public bool onSlope;
        public bool onPlatform;

        private bool appliedFloorFriction;

        public BodyChunk(Vector2 startPos, float rad, float mass)
        {
            this.pos = startPos;
            this.lastPos = startPos;
            this.rad = rad;
            this.mass = mass;
        }

        public void Reset(Vector2 p)
        {
            pos = p;
            lastPos = p;
            vel = Vector2.zero;
            contactPoint = Vector2Int.zero;
            lastContactPoint = Vector2Int.zero;
            terrainNormal = Vector2.zero;
            onSlope = false;
            onPlatform = false;
            appliedFloorFriction = false;
        }

        public void Integrate(float gravity, float dragMultiplier = 1f)
        {
            lastPos = pos;
            vel.y -= gravity;
            vel *= (airFriction * dragMultiplier);
            pos += vel;
        }

        public void BeginTerrainResolve()
        {
            lastContactPoint = contactPoint;
            contactPoint = Vector2Int.zero;
            terrainNormal = Vector2.zero;
            onSlope = false;
            onPlatform = false;
            appliedFloorFriction = false;
        }

        public void ResolveTerrain(RWRoom room, bool ignorePlatforms)
        {
            int minX = Mathf.FloorToInt((pos.x - rad) / RWRoom.TileSize) - 1;
            int maxX = Mathf.FloorToInt((pos.x + rad) / RWRoom.TileSize) + 1;
            int minY = Mathf.FloorToInt((pos.y - rad) / RWRoom.TileSize) - 1;
            int maxY = Mathf.FloorToInt((pos.y + rad) / RWRoom.TileSize) + 1;

            for (int gx = minX; gx <= maxX; gx++)
            {
                for (int gy = minY; gy <= maxY; gy++)
                {
                    Tile tile = room.GetTile(gx, gy);
                    if (tile.type == TileType.Air) continue;

                    float x0 = gx * RWRoom.TileSize;
                    float y0 = gy * RWRoom.TileSize;
                    float x1 = x0 + RWRoom.TileSize;
                    float y1 = y0 + RWRoom.TileSize;

                    if (tile.type == TileType.Solid)
                    {
                        ResolveSolidAABB(room, gx, gy, x0, y0, x1, y1);
                    }
                    else if (tile.type == TileType.Platform && !ignorePlatforms)
                    {
                        if (lastPos.y - rad >= y1 - 3.5f && vel.y <= 0.15f &&
                            pos.x + rad * 0.45f > x0 && pos.x - rad * 0.45f < x1)
                        {
                            float pen = y1 - (pos.y - rad);
                            if (pen > 0f && pen < RWRoom.TileSize * 0.75f)
                            {
                                pos.y += pen;
                                if (vel.y < 0f) vel.y = 0f;
                                if (!appliedFloorFriction)
                                {
                                    vel.x *= terrainFriction;
                                    appliedFloorFriction = true;
                                }
                                contactPoint.y = -1;
                                terrainNormal = Vector2.up;
                                onPlatform = true;
                            }
                        }
                    }
                    else if (tile.type == TileType.SlopeUpRight)
                    {
                        ResolveTriangle(room, gx, gy, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), true);
                    }
                    else if (tile.type == TileType.SlopeUpLeft)
                    {
                        ResolveTriangle(room, gx, gy, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x0, y1), false);
                    }
                }
            }
        }

        private void ResolveSolidAABB(RWRoom room, int gx, int gy, float x0, float y0, float x1, float y1)
        {
            float cx = Mathf.Clamp(pos.x, x0, x1);
            float cy = Mathf.Clamp(pos.y, y0, y1);
            Vector2 delta = pos - new Vector2(cx, cy);
            float distSq = delta.sqrMagnitude;

            if (distSq >= rad * rad) return;

            Vector2 push;
            if (distSq > 0.00001f)
            {
                float dist = Mathf.Sqrt(distSq);
                Vector2 normal = delta / dist;

                TileType leftT = room.GetTile(gx - 1, gy).type;
                TileType rightT = room.GetTile(gx + 1, gy).type;
                TileType downT = room.GetTile(gx, gy - 1).type;
                TileType upT = room.GetTile(gx, gy + 1).type;

                if (Mathf.Approximately(cx, x0) && (leftT == TileType.Solid || leftT == TileType.SlopeUpRight)) normal.x = 0f;
                if (Mathf.Approximately(cx, x1) && (rightT == TileType.Solid || rightT == TileType.SlopeUpLeft)) normal.x = 0f;
                if (Mathf.Approximately(cy, y0) && downT == TileType.Solid) normal.y = 0f;
                if (Mathf.Approximately(cy, y1) && (upT == TileType.Solid || upT == TileType.SlopeUpRight || upT == TileType.SlopeUpLeft)) normal.y = 0f;

                if (normal.sqrMagnitude < 0.0001f) return;
                normal.Normalize();
                push = normal * (rad - dist);
            }
            else
            {
                float left = pos.x - x0;
                float right = x1 - pos.x;
                float bottom = pos.y - y0;
                float top = y1 - pos.y;
                float min = Mathf.Min(Mathf.Min(left, right), Mathf.Min(bottom, top));

                if (min == top) push = new Vector2(0f, top + rad);
                else if (min == bottom) push = new Vector2(0f, -(bottom + rad));
                else if (min == left) push = new Vector2(-(left + rad), 0f);
                else push = new Vector2(right + rad, 0f);
            }

            ApplyTerrainPush(push, isSlopeTile: false);
        }

        private void ResolveTriangle(RWRoom room, int gx, int gy, Vector2 a, Vector2 b, Vector2 c, bool isUpRight)
        {
            Vector2 closest = ClosestPointOnTriangle(pos, a, b, c);
            Vector2 delta = pos - closest;
            float distSq = delta.sqrMagnitude;
            if (distSq >= rad * rad) return;

            Vector2 push;
            if (distSq < 0.00001f)
            {
                Vector2 hypNormal = isUpRight ? new Vector2(-0.7071068f, 0.7071068f) : new Vector2(0.7071068f, 0.7071068f);
                float lineY = isUpRight ? (a.y + (pos.x - a.x)) : (a.y + (b.x - pos.x));
                float vertGap = Mathf.Max(0.1f, lineY - pos.y);
                float perpDist = vertGap * 0.7071068f;
                push = hypNormal * (perpDist + rad);
            }
            else
            {
                float dist = Mathf.Sqrt(distSq);
                Vector2 normal = delta / dist;

                if (Mathf.Abs(closest.y - a.y) < 0.01f && room.GetTile(gx, gy - 1).type == TileType.Solid) normal.y = 0f;
                if (isUpRight && Mathf.Abs(closest.x - b.x) < 0.01f && room.IsSolidLike(gx + 1, gy)) normal.x = 0f;
                if (!isUpRight && Mathf.Abs(closest.x - a.x) < 0.01f && room.IsSolidLike(gx - 1, gy)) normal.x = 0f;

                if (normal.sqrMagnitude < 0.0001f) return;
                normal.Normalize();
                push = normal * (rad - dist);
            }

            ApplyTerrainPush(push, isSlopeTile: true);
        }

        private void ApplyTerrainPush(Vector2 push, bool isSlopeTile)
        {
            pos += push;
            Vector2 n = push.normalized;

            float intoSurface = Vector2.Dot(vel, n);
            if (intoSurface < 0f)
                vel -= intoSurface * n;

            if (n.y > 0.45f)
            {
                contactPoint.y = -1;
                terrainNormal = n;
                if (isSlopeTile) onSlope = true;
                if (!appliedFloorFriction)
                {
                    vel.x *= terrainFriction;
                    appliedFloorFriction = true;
                }
            }
            else if (n.y < -0.65f)
            {
                contactPoint.y = 1;
            }

            if (!isSlopeTile && Mathf.Abs(n.x) > 0.8f)
            {
                contactPoint.x = n.x > 0f ? -1 : 1;
            }
        }

        public static Vector2 ClosestPointOnTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            Vector2 ab = b - a;
            Vector2 ac = c - a;
            Vector2 ap = p - a;

            float d1 = Vector2.Dot(ab, ap);
            float d2 = Vector2.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;

            Vector2 bp = p - b;
            float d3 = Vector2.Dot(ab, bp);
            float d4 = Vector2.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;

            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f)
                return a + (d1 / (d1 - d3)) * ab;

            Vector2 cp = p - c;
            float d5 = Vector2.Dot(ab, cp);
            float d6 = Vector2.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;

            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f)
                return a + (d2 / (d2 - d6)) * ac;

            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f)
                return b + ((d4 - d3) / ((d4 - d3) + (d5 - d6))) * (c - b);

            float denom = 1f / (va + vb + vc);
            float v = vb * denom;
            float w = vc * denom;
            return a + ab * v + ac * w;
        }
    }

    public class BodyChunkConnection
    {
        public BodyChunk chunkA;
        public BodyChunk chunkB;
        public float distance;
        public ConnectionType type;
        public float elasticity;
        public float weightSymmetry;

        public BodyChunkConnection(BodyChunk a, BodyChunk b, float distance, ConnectionType type, float elasticity = 0.9f, float weightSymmetry = 0.5f)
        {
            this.chunkA = a;
            this.chunkB = b;
            this.distance = distance;
            this.type = type;
            this.elasticity = elasticity;
            this.weightSymmetry = weightSymmetry;
        }

        public void Solve()
        {
            Vector2 delta = chunkB.pos - chunkA.pos;
            float dist = delta.magnitude;
            if (dist < 0.0001f) return;

            if (type == ConnectionType.Pull && dist <= distance) return;
            if (type == ConnectionType.Push && dist >= distance) return;

            Vector2 dir = delta / dist;
            float diff = (dist - distance) * elasticity;
            Vector2 move = dir * diff;

            float wA = weightSymmetry;
            float wB = 1f - weightSymmetry;

            chunkA.pos += move * wA;
            chunkB.pos -= move * wB;

            // Gentle velocity feedback prevents spring-chatter and twitching across overlapping chunks
            float velFeedback = (type == ConnectionType.Push) ? 0.015f : 0.045f;
            chunkA.vel += move * wA * velFeedback;
            chunkB.vel -= move * wB * velFeedback;
        }
    }

    public class TailSegment
    {
        public Vector2 pos;
        public Vector2 lastPos;
        public Vector2 vel;
        public float rad;
        public float connectionRad;
        public float airFriction = 0.80f;

        public TailSegment(Vector2 startPos, float rad, float connectionRad)
        {
            this.pos = startPos;
            this.lastPos = startPos;
            this.rad = rad;
            this.connectionRad = connectionRad;
        }

        public void Reset(Vector2 p)
        {
            pos = p;
            lastPos = p;
            vel = Vector2.zero;
        }

        public void Update(Vector2 connectedPos, Vector2 pushDir, float gravity, RWRoom room)
        {
            lastPos = pos;
            vel *= airFriction;
            vel.y -= gravity * 0.25f;
            vel += pushDir;
            pos += vel;

            Vector2 delta = pos - connectedPos;
            float dist = delta.magnitude;
            if (dist > connectionRad && dist > 0.0001f)
            {
                Vector2 clamped = connectedPos + (delta / dist) * connectionRad;
                vel += (clamped - pos) * 0.45f;
                pos = clamped;
            }

            Vector2Int tileCoord = room.WorldToTile(pos);
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    int gx = tileCoord.x + dx;
                    int gy = tileCoord.y + dy;
                    Tile tile = room.GetTile(gx, gy);
                    if (tile.type == TileType.Air) continue;

                    float x0 = gx * RWRoom.TileSize;
                    float y0 = gy * RWRoom.TileSize;
                    float x1 = x0 + RWRoom.TileSize;
                    float y1 = y0 + RWRoom.TileSize;

                    if (tile.type == TileType.Platform)
                    {
                        if (lastPos.y - rad >= y1 - 3f && vel.y <= 0.1f && pos.x > x0 && pos.x < x1)
                        {
                            float pen = y1 - (pos.y - rad);
                            if (pen > 0f && pen < RWRoom.TileSize * 0.5f)
                            {
                                pos.y += pen;
                                if (vel.y < 0f) vel.y = 0f;
                            }
                        }
                        continue;
                    }

                    Vector2 closest;
                    if (tile.type == TileType.Solid)
                        closest = new Vector2(Mathf.Clamp(pos.x, x0, x1), Mathf.Clamp(pos.y, y0, y1));
                    else if (tile.type == TileType.SlopeUpRight)
                        closest = BodyChunk.ClosestPointOnTriangle(pos, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1));
                    else if (tile.type == TileType.SlopeUpLeft)
                        closest = BodyChunk.ClosestPointOnTriangle(pos, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x0, y1));
                    else
                        continue;

                    Vector2 d = pos - closest;
                    float dSq = d.sqrMagnitude;
                    if (dSq < rad * rad)
                    {
                        if (dSq > 0.0001f)
                        {
                            float dLen = Mathf.Sqrt(dSq);
                            Vector2 n = d / dLen;
                            Vector2 push = n * (rad - dLen);
                            pos += push;
                            if (n.y > 0.5f && vel.y < 0f) vel.y = 0f;
                            else vel += push * 0.18f;
                        }
                        else
                        {
                            pos += Vector2.up * (rad * 0.5f);
                        }
                    }
                }
            }
        }
    }

    public class RWRock
    {
        public BodyChunk chunk;
        public bool carried;
        public int throwCooldown;
        public int hitCooldown;

        public RWRock(Vector2 pos)
        {
            chunk = new BodyChunk(pos, 4.5f, 0.2f);
            chunk.terrainFriction = 0.72f;
        }

        public void Reset(Vector2 p)
        {
            chunk.Reset(p);
            carried = false;
            throwCooldown = 0;
            hitCooldown = 0;
        }
    }
}