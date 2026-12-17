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
        public float bounciness = 0f;

        public Vector2Int contactPoint;
        public Vector2Int lastContactPoint;
        public Vector2 terrainNormal;
        public bool onSlope;
        public bool onPlatform;

        public float lastImpactSpeed;
        public Vector2 lastImpactNormal;

        private bool appliedFloorFriction;
        private bool subSteppedThisTick;
        private float bestFloorNormalY;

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
            lastImpactSpeed = 0f;
            lastImpactNormal = Vector2.zero;
            appliedFloorFriction = false;
            subSteppedThisTick = false;
            bestFloorNormalY = -1f;
        }

        public void Integrate(float gravity, float dragMultiplier = 1f)
        {
            lastPos = pos;
            vel.y -= gravity;
            // Clamp retention factor so values > 1 can never cause exponential velocity blow-up
            vel *= Mathf.Clamp01(airFriction * dragMultiplier);
            pos += vel;
        }

        public void BeginTerrainResolve()
        {
            lastContactPoint = contactPoint;
            contactPoint = Vector2Int.zero;
            terrainNormal = Vector2.zero;
            onSlope = false;
            onPlatform = false;
            lastImpactSpeed = 0f;
            lastImpactNormal = Vector2.zero;
            appliedFloorFriction = false;
            subSteppedThisTick = false;
            bestFloorNormalY = -1f;
        }

        public void ResolveTerrain(RWRoom room, bool ignorePlatforms)
        {
            if (room == null) return;

            Vector2 totalMove = pos - lastPos;
            float moveDist = totalMove.magnitude;

            // Sub-step high-speed motion on the first resolve pass to prevent tunneling
            // through 1-tile walls, platforms, and slopes (critical for thrown rocks & leaps).
            if (!subSteppedThisTick && rad > 0.25f && moveDist > rad * 0.7f)
            {
                subSteppedThisTick = true;
                int steps = Mathf.Clamp(Mathf.CeilToInt(moveDist / (rad * 0.7f)), 2, 8);
                Vector2 stepVec = totalMove / steps;
                pos = lastPos;

                for (int s = 0; s < steps; s++)
                {
                    float prevY = pos.y;
                    pos += stepVec;
                    ResolveTileOverlap(room, ignorePlatforms, prevY, ref stepVec);
                }
                return;
            }

            subSteppedThisTick = true;
            Vector2 dummyStep = Vector2.zero;
            ResolveTileOverlap(room, ignorePlatforms, lastPos.y, ref dummyStep);
        }

        private void ResolveTileOverlap(RWRoom room, bool ignorePlatforms, float prevY, ref Vector2 stepVec)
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
                        ResolveSolidAABB(room, gx, gy, x0, y0, x1, y1, prevY, ref stepVec);
                    }
                    else if (tile.type == TileType.Platform && !ignorePlatforms)
                    {
                        if (prevY - rad >= y1 - 3.5f && vel.y <= 0.15f &&
                            pos.x + rad * 0.45f > x0 && pos.x - rad * 0.45f < x1)
                        {
                            float pen = y1 - (pos.y - rad);
                            if (pen > 0f && pen < RWRoom.TileSize * 0.75f)
                            {
                                ApplyTerrainPush(new Vector2(0f, pen), isSlopeTile: false, isPlatformTile: true, ref stepVec);
                            }
                        }
                    }
                    else if (tile.type == TileType.SlopeUpRight)
                    {
                        ResolveTriangle(room, gx, gy, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), true, ref stepVec);
                    }
                    else if (tile.type == TileType.SlopeUpLeft)
                    {
                        ResolveTriangle(room, gx, gy, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x0, y1), false, ref stepVec);
                    }
                }
            }
        }

        private void ResolveSolidAABB(RWRoom room, int gx, int gy, float x0, float y0, float x1, float y1, float prevY, ref Vector2 stepVec)
        {
            float cx = Mathf.Clamp(pos.x, x0, x1);
            float cy = Mathf.Clamp(pos.y, y0, y1);
            Vector2 delta = pos - new Vector2(cx, cy);
            float distSq = delta.sqrMagnitude;

            if (distSq >= rad * rad) return;

            TileType leftT = room.GetTile(gx - 1, gy).type;
            TileType rightT = room.GetTile(gx + 1, gy).type;
            TileType downT = room.GetTile(gx, gy - 1).type;
            TileType upT = room.GetTile(gx, gy + 1).type;

            bool sealedLeft = leftT == TileType.Solid || leftT == TileType.SlopeUpRight;
            bool sealedRight = rightT == TileType.Solid || rightT == TileType.SlopeUpLeft;
            bool sealedDown = downT == TileType.Solid;
            bool sealedUp = upT == TileType.Solid || upT == TileType.SlopeUpRight || upT == TileType.SlopeUpLeft;

            Vector2 push;
            if (distSq > 0.00001f)
            {
                float dist = Mathf.Sqrt(distSq);
                Vector2 normal = delta / dist;

                if (Mathf.Approximately(cx, x0) && sealedLeft) normal.x = 0f;
                if (Mathf.Approximately(cx, x1) && sealedRight) normal.x = 0f;
                if (Mathf.Approximately(cy, y0) && sealedDown) normal.y = 0f;
                if (Mathf.Approximately(cy, y1) && sealedUp) normal.y = 0f;

                if (normal.sqrMagnitude < 0.0001f) return;
                normal.Normalize();
                push = normal * (rad - dist);
            }
            else
            {
                // Chunk center is inside the tile: only eject through unsealed faces,
                // and bias upward if the chunk entered from above the tile.
                float left = pos.x - x0;
                float right = x1 - pos.x;
                float bottom = pos.y - y0;
                float top = y1 - pos.y;

                if (prevY >= y1 && !sealedUp)
                {
                    push = new Vector2(0f, top + rad);
                }
                else
                {
                    float bestDist = float.MaxValue;
                    push = Vector2.zero;

                    if (!sealedUp && top < bestDist) { bestDist = top; push = new Vector2(0f, top + rad); }
                    if (!sealedDown && bottom < bestDist) { bestDist = bottom; push = new Vector2(0f, -(bottom + rad)); }
                    if (!sealedLeft && left < bestDist) { bestDist = left; push = new Vector2(-(left + rad), 0f); }
                    if (!sealedRight && right < bestDist) { bestDist = right; push = new Vector2(right + rad, 0f); }

                    if (bestDist == float.MaxValue)
                    {
                        float min = Mathf.Min(Mathf.Min(left, right), Mathf.Min(bottom, top));
                        if (min == top) push = new Vector2(0f, top + rad);
                        else if (min == bottom) push = new Vector2(0f, -(bottom + rad));
                        else if (min == left) push = new Vector2(-(left + rad), 0f);
                        else push = new Vector2(right + rad, 0f);
                    }
                }
            }

            ApplyTerrainPush(push, isSlopeTile: false, isPlatformTile: false, ref stepVec);
        }

        private void ResolveTriangle(RWRoom room, int gx, int gy, Vector2 a, Vector2 b, Vector2 c, bool isUpRight, ref Vector2 stepVec)
        {
            Vector2 closest = ClosestPointOnTriangle(pos, a, b, c);
            Vector2 delta = pos - closest;
            float distSq = delta.sqrMagnitude;
            if (distSq >= rad * rad) return;

            bool sealedBottom = room.GetTile(gx, gy - 1).type == TileType.Solid;
            bool sealedSide = isUpRight ? room.IsSolidLike(gx + 1, gy) : room.IsSolidLike(gx - 1, gy);

            Vector2 push;
            if (distSq < 0.00001f)
            {
                // Chunk center penetrated inside triangle: choose shallowest unsealed face
                Vector2 hypNormal = isUpRight ? new Vector2(-0.7071068f, 0.7071068f) : new Vector2(0.7071068f, 0.7071068f);
                float lineY = isUpRight ? (a.y + (pos.x - a.x)) : (a.y + (b.x - pos.x));
                float hypDist = Mathf.Max(0.05f, (lineY - pos.y) * 0.7071068f);

                float bestDist = hypDist;
                push = hypNormal * (hypDist + rad);

                if (!sealedBottom)
                {
                    float botDist = Mathf.Max(0.05f, pos.y - a.y);
                    if (botDist < bestDist)
                    {
                        bestDist = botDist;
                        push = new Vector2(0f, -(botDist + rad));
                    }
                }

                if (!sealedSide)
                {
                    float sideDist = Mathf.Max(0.05f, isUpRight ? (b.x - pos.x) : (pos.x - a.x));
                    if (sideDist < bestDist)
                    {
                        push = new Vector2((isUpRight ? 1f : -1f) * (sideDist + rad), 0f);
                    }
                }
            }
            else
            {
                float dist = Mathf.Sqrt(distSq);
                Vector2 normal = delta / dist;

                if (Mathf.Abs(closest.y - a.y) < 0.01f && sealedBottom) normal.y = 0f;
                if (isUpRight && Mathf.Abs(closest.x - b.x) < 0.01f && sealedSide) normal.x = 0f;
                if (!isUpRight && Mathf.Abs(closest.x - a.x) < 0.01f && sealedSide) normal.x = 0f;

                if (normal.sqrMagnitude < 0.0001f) return;
                normal.Normalize();
                push = normal * (rad - dist);
            }

            ApplyTerrainPush(push, isSlopeTile: true, isPlatformTile: false, ref stepVec);
        }

        private void ApplyTerrainPush(Vector2 push, bool isSlopeTile, bool isPlatformTile, ref Vector2 stepVec)
        {
            if (push.sqrMagnitude < 1e-8f) return;

            pos += push;
            Vector2 n = push.normalized;

            float intoSurface = Vector2.Dot(vel, n);
            bool bounced = false;
            if (intoSurface < 0f)
            {
                float impactSpeed = -intoSurface;
                if (impactSpeed > lastImpactSpeed)
                {
                    lastImpactSpeed = impactSpeed;
                    lastImpactNormal = n;
                }

                float bounce = (bounciness > 0f && impactSpeed > 1.5f) ? bounciness : 0f;
                vel -= (1f + bounce) * intoSurface * n;
                bounced = bounce > 0f;
            }

            if (stepVec.sqrMagnitude > 0f)
            {
                float stepInto = Vector2.Dot(stepVec, n);
                if (stepInto < 0f)
                    stepVec -= (bounced ? (1f + bounciness) : 1f) * stepInto * n;
            }

            if (n.y > 0.45f)
            {
                contactPoint.y = -1;
                if (n.y >= bestFloorNormalY)
                {
                    bestFloorNormalY = n.y;
                    terrainNormal = n;
                    onSlope = isSlopeTile;
                }
                if (isPlatformTile) onPlatform = true;

                // Apply friction strictly along the surface tangent so sloped surfaces
                // don't rotate velocity downward back into the slope.
                if (!appliedFloorFriction)
                {
                    Vector2 velNormal = Vector2.Dot(vel, n) * n;
                    Vector2 velTangent = vel - velNormal;
                    vel = velNormal + velTangent * terrainFriction;
                    appliedFloorFriction = true;
                }
            }
            else if (n.y < -0.60f)
            {
                contactPoint.y = 1;
            }

            // Threshold 0.72 excludes 45-degree floor slopes (0.707) while registering
            // vertical walls and exposed vertical backs of slope tiles without dead zones.
            if (Mathf.Abs(n.x) > 0.72f)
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
            Vector2 dir;

            if (dist < 0.0001f)
            {
                if (type == ConnectionType.Pull) return;
                dir = Vector2.up;
                dist = 0f;
            }
            else
            {
                dir = delta / dist;
            }

            if (type == ConnectionType.Pull && dist <= distance) return;
            if (type == ConnectionType.Push && dist >= distance) return;

            float invA = Mathf.Max(0.001f, weightSymmetry) / Mathf.Max(0.0001f, chunkA.mass);
            float invB = Mathf.Max(0.001f, 1f - weightSymmetry) / Mathf.Max(0.0001f, chunkB.mass);
            float invSum = invA + invB;
            float wA = invA / invSum;
            float wB = invB / invSum;

            float stiff = Mathf.Clamp01(elasticity);
            float diff = (dist - distance) * stiff;
            Vector2 move = dir * diff;

            chunkA.pos += move * wA;
            chunkB.pos -= move * wB;

            // Project relative velocity along the constraint axis rather than feeding back raw position error.
            // Preserves axial momentum, supports hanging/standing equilibrium, and eliminates Push-overlap chatter.
            float relVel = Vector2.Dot(chunkB.vel - chunkA.vel, dir);
            bool clampVel =
                (type == ConnectionType.PullAndPush) ||
                (type == ConnectionType.Pull && relVel > 0f) ||
                (type == ConnectionType.Push && relVel < 0f);

            if (clampVel)
            {
                float velImpulse = relVel * stiff;
                chunkA.vel += dir * (velImpulse * wA);
                chunkB.vel -= dir * (velImpulse * wB);
            }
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
        public float terrainFriction = 0.82f;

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

        public void Update(Vector2 connectedPos, Vector2 pushDir, float gravity, RWRoom room,
            bool ignorePlatforms = false, float dragMultiplier = 1f)
        {
            lastPos = pos;
            vel *= Mathf.Clamp01(airFriction * dragMultiplier);
            vel.y -= gravity * 0.25f;
            vel += pushDir;
            pos += vel;

            Vector2 delta = pos - connectedPos;
            float dist = delta.magnitude;
            if (dist > connectionRad && dist > 0.0001f)
            {
                Vector2 dir = delta / dist;
                Vector2 clamped = connectedPos + dir * connectionRad;
                pos = clamped;

                // Remove only outward stretching velocity along the rope axis
                float outwardVel = Vector2.Dot(vel, dir);
                if (outwardVel > 0f)
                    vel -= dir * (outwardVel * 0.75f);
            }

            ResolveTerrain(room, ignorePlatforms);
        }

        public void ResolveTerrain(RWRoom room, bool ignorePlatforms = false)
        {
            if (room == null) return;

            int minX = Mathf.FloorToInt((pos.x - rad) / RWRoom.TileSize) - 1;
            int maxX = Mathf.FloorToInt((pos.x + rad) / RWRoom.TileSize) + 1;
            int minY = Mathf.FloorToInt((pos.y - rad) / RWRoom.TileSize) - 1;
            int maxY = Mathf.FloorToInt((pos.y + rad) / RWRoom.TileSize) + 1;
            bool appliedFriction = false;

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

                    if (tile.type == TileType.Platform)
                    {
                        if (!ignorePlatforms && lastPos.y - rad >= y1 - 3f && vel.y <= 0.1f &&
                            pos.x + rad * 0.45f > x0 && pos.x - rad * 0.45f < x1)
                        {
                            float pen = y1 - (pos.y - rad);
                            if (pen > 0f && pen < RWRoom.TileSize * 0.5f)
                            {
                                pos.y += pen;
                                if (vel.y < 0f) vel.y = 0f;
                                if (!appliedFriction)
                                {
                                    vel.x *= terrainFriction;
                                    appliedFriction = true;
                                }
                            }
                        }
                        continue;
                    }

                    Vector2 closest;
                    bool isSlope = false;
                    bool isUpRight = false;
                    if (tile.type == TileType.Solid)
                    {
                        closest = new Vector2(Mathf.Clamp(pos.x, x0, x1), Mathf.Clamp(pos.y, y0, y1));
                    }
                    else if (tile.type == TileType.SlopeUpRight)
                    {
                        closest = BodyChunk.ClosestPointOnTriangle(pos, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1));
                        isSlope = true;
                        isUpRight = true;
                    }
                    else if (tile.type == TileType.SlopeUpLeft)
                    {
                        closest = BodyChunk.ClosestPointOnTriangle(pos, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x0, y1));
                        isSlope = true;
                    }
                    else
                    {
                        continue;
                    }

                    Vector2 d = pos - closest;
                    float dSq = d.sqrMagnitude;
                    if (dSq >= rad * rad) continue;

                    Vector2 push;
                    if (dSq > 0.0001f)
                    {
                        float dLen = Mathf.Sqrt(dSq);
                        Vector2 n = d / dLen;

                        if (!isSlope)
                        {
                            TileType leftT = room.GetTile(gx - 1, gy).type;
                            TileType rightT = room.GetTile(gx + 1, gy).type;
                            TileType downT = room.GetTile(gx, gy - 1).type;
                            TileType upT = room.GetTile(gx, gy + 1).type;

                            if (Mathf.Approximately(closest.x, x0) && (leftT == TileType.Solid || leftT == TileType.SlopeUpRight)) n.x = 0f;
                            if (Mathf.Approximately(closest.x, x1) && (rightT == TileType.Solid || rightT == TileType.SlopeUpLeft)) n.x = 0f;
                            if (Mathf.Approximately(closest.y, y0) && downT == TileType.Solid) n.y = 0f;
                            if (Mathf.Approximately(closest.y, y1) && (upT == TileType.Solid || upT == TileType.SlopeUpRight || upT == TileType.SlopeUpLeft)) n.y = 0f;
                        }
                        else
                        {
                            if (Mathf.Abs(closest.y - y0) < 0.01f && room.GetTile(gx, gy - 1).type == TileType.Solid) n.y = 0f;
                            if (isUpRight && Mathf.Abs(closest.x - x1) < 0.01f && room.IsSolidLike(gx + 1, gy)) n.x = 0f;
                            if (!isUpRight && Mathf.Abs(closest.x - x0) < 0.01f && room.IsSolidLike(gx - 1, gy)) n.x = 0f;
                        }

                        if (n.sqrMagnitude < 0.0001f) continue;
                        n.Normalize();
                        push = n * (rad - dLen);
                    }
                    else
                    {
                        // Center inside tile: push out along nearest unsealed direction
                        if (isSlope)
                        {
                            Vector2 hypNormal = isUpRight ? new Vector2(-0.7071068f, 0.7071068f) : new Vector2(0.7071068f, 0.7071068f);
                            float lineY = isUpRight ? (y0 + (pos.x - x0)) : (y0 + (x1 - pos.x));
                            float perpDist = Mathf.Max(0.05f, (lineY - pos.y) * 0.7071068f);
                            push = hypNormal * (perpDist + rad);
                        }
                        else
                        {
                            float left = pos.x - x0, right = x1 - pos.x, bottom = pos.y - y0, top = y1 - pos.y;
                            float min = Mathf.Min(Mathf.Min(left, right), Mathf.Min(bottom, top));
                            if (min == top) push = new Vector2(0f, top + rad);
                            else if (min == bottom) push = new Vector2(0f, -(bottom + rad));
                            else if (min == left) push = new Vector2(-(left + rad), 0f);
                            else push = new Vector2(right + rad, 0f);
                        }
                    }

                    pos += push;
                    Vector2 pushDirNorm = push.normalized;
                    float into = Vector2.Dot(vel, pushDirNorm);
                    if (into < 0f) vel -= into * pushDirNorm;

                    if (pushDirNorm.y > 0.45f && !appliedFriction)
                    {
                        Vector2 vn = Vector2.Dot(vel, pushDirNorm) * pushDirNorm;
                        Vector2 vt = vel - vn;
                        vel = vn + vt * terrainFriction;
                        appliedFriction = true;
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
            chunk.bounciness = 0.38f;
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