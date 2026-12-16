// ==================== FILE: PolePlant.cs ====================
using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public enum PolePlantState { Hidden, Active, Grabbing, Panicked, Retracted }

    public class PolePlant : RWCreature
    {
        public Vector2 rootPos;
        public readonly float length;
        public PolePlantState state = PolePlantState.Hidden;

        public Vector2[] nodes;
        public Vector2[] lastNodes;
        public Vector2[] velNodes;
        public float segLen;

        public float leafFlare;
        public int stateTimer;
        public int grabTimer;
        public BodyChunk grabbedChunk;
        public Lizard grabbedLizard;
        public bool consumedPlayer;

        private float twitchPhase;
        private Vector2 whipTarget;
        private BodyChunk rootChunk;

        public override float FoodChainTier => RWFoodChain.TierPolePlant;
        public override BodyChunk MainChunk => rootChunk;
        public override BodyChunk HeadChunk => rootChunk;
        public override Vector2 LifeBarOffset => new Vector2(0f, length + 10f);

        public PolePlant(RWRoom room, Vector2 rootPos, float length, int segmentCount = 18)
            : base(room)
        {
            if (length <= 0f) throw new System.ArgumentOutOfRangeException(nameof(length));
            if (segmentCount < 2) throw new System.ArgumentOutOfRangeException(nameof(segmentCount));

            this.rootPos = rootPos;
            this.length = length;
            rootChunk = new BodyChunk(rootPos, 8f, 3f);
            bodyChunks = new[] { rootChunk };
            connections = System.Array.Empty<BodyChunkConnection>();
            maxHealth = health = 2.5f;
            segLen = length / (segmentCount - 1);

            nodes = new Vector2[segmentCount];
            lastNodes = new Vector2[segmentCount];
            velNodes = new Vector2[segmentCount];
            Reset();
        }

        public void Reset()
        {
            ResetBase(rootPos);
            consumedPlayer = false;
            Reemerge();
        }

        public void Reemerge()
        {
            state = PolePlantState.Hidden;
            leafFlare = 0f;
            stateTimer = 0;
            grabTimer = 0;
            grabbedChunk = null;
            grabbedLizard = null;
            whipTarget = rootPos + Vector2.up * length;

            for (int i = 0; i < nodes.Length; i++)
            {
                Vector2 p = rootPos + Vector2.up * (i * segLen);
                nodes[i] = p;
                lastNodes[i] = p;
                velNodes[i] = Vector2.zero;
            }
        }

        public bool HitByRock(RWRock rock)
        {
            if (!alive || rock == null || state == PolePlantState.Retracted) return false;
            for (int i = 1; i < nodes.Length; i++)
            {
                if (Vector2.Distance(rock.chunk.pos, nodes[i]) < rock.chunk.rad + 8f)
                {
                    if (state == PolePlantState.Hidden)
                    {
                        state = PolePlantState.Active;
                        stateTimer = 180;
                    }
                    else
                    {
                        state = PolePlantState.Panicked;
                        stateTimer = 90;
                        grabbedChunk = null;
                        grabbedLizard = null;
                        grabTimer = 0;
                    }
                    velNodes[i] += rock.chunk.vel * 0.45f;
                    TakeDamage(new CreatureDamageInfo { damage = 0.35f, stunTicks = 10, impulse = Vector2.zero, hitPos = nodes[i], isBlunt = true });
                    rock.chunk.vel = new Vector2(-rock.chunk.vel.x * 0.35f, 3.5f);
                    return true;
                }
            }
            return false;
        }

        public void UpdateTick(SlugcatPlayer player, List<Lizard> lizards)
        {
            TickBaseTimers();
            if (consumed) return;
            if (!alive)
            {
                state = PolePlantState.Retracted;
                return;
            }
            twitchPhase += 0.08f;

            if (state == PolePlantState.Retracted)
            {
                leafFlare = Mathf.Lerp(leafFlare, 0f, 0.25f);
                for (int i = 0; i < nodes.Length; i++)
                {
                    lastNodes[i] = nodes[i];
                    nodes[i] = Vector2.Lerp(nodes[i], rootPos, 0.2f);
                }
                stateTimer--;
                if (stateTimer <= 0) Reemerge();
                return;
            }

            if (state == PolePlantState.Hidden)
            {
                leafFlare = Mathf.Lerp(leafFlare, 0f, 0.2f);
                for (int i = 0; i < nodes.Length; i++)
                {
                    lastNodes[i] = nodes[i];
                    float microTwitch = (i == nodes.Length - 1 && Mathf.Sin(twitchPhase * 0.4f) > 0.92f) ? Mathf.Sin(twitchPhase * 5f) * 1.4f : 0f;
                    Vector2 target = rootPos + new Vector2(microTwitch, i * segLen);
                    nodes[i] = Vector2.Lerp(nodes[i], target, 0.35f);
                }

                if (!consumedPlayer && CanAttackTarget(player) && !player.consumedByHazard)
                {
                    for (int i = 1; i < nodes.Length; i++)
                    {
                        if (Vector2.Distance(player.Head.pos, nodes[i]) < 15f || Vector2.Distance(player.Hips.pos, nodes[i]) < 15f)
                        {
                            if (player.input.y > 0 || Vector2.Distance(player.Hips.pos, nodes[i]) < 11f)
                            {
                                state = PolePlantState.Active;
                                EmitAudio(CreatureAudioType.BiteWindup, nodes[i], 0.6f, 0.75f, 240f, 0.52f);
                                stateTimer = 200;
                                whipTarget = player.Head.pos;
                                break;
                            }
                        }
                    }
                }

                if (state == PolePlantState.Hidden && lizards != null)
                {
                    for (int l = 0; l < lizards.Count; l++)
                    {
                        if (lizards[l].consumed || !CanAttackTarget(lizards[l])) continue;
                        for (int i = 1; i < nodes.Length; i++)
                        {
                            if (Vector2.Distance(lizards[l].Head.pos, nodes[i]) < 16f)
                            {
                                state = PolePlantState.Active;
                                EmitAudio(CreatureAudioType.AlertCry, nodes[i], 0.55f, 0.85f, 190f, 0.4f);
                                stateTimer = 200;
                                whipTarget = lizards[l].Body.pos;
                                break;
                            }
                        }
                        if (state != PolePlantState.Hidden) break;
                    }
                }
                return;
            }

            if (state == PolePlantState.Panicked)
            {
                leafFlare = Mathf.Lerp(leafFlare, 0.85f, 0.25f);
                stateTimer--;
                for (int i = 1; i < nodes.Length; i++)
                {
                    lastNodes[i] = nodes[i];
                    velNodes[i] *= 0.82f;
                    velNodes[i].x += Mathf.Sin(twitchPhase * 4.5f + i) * 1.8f;
                    velNodes[i].y -= room.gravity * 0.25f;
                    nodes[i] += velNodes[i];
                }
                SolveChain();
                if (stateTimer <= 0)
                {
                    state = PolePlantState.Retracted;
                    stateTimer = 200;
                }
                return;
            }

            if (state == PolePlantState.Active)
            {
                leafFlare = Mathf.Lerp(leafFlare, 1f, 0.3f);
                stateTimer--;

                float bestD = length + 36f;
                float bestScore = -1f;
                BodyChunk candChunk = null;
                Lizard candLiz = null;

                if (!consumedPlayer && CanAttackTarget(player) && !player.consumedByHazard)
                {
                    float pd = Vector2.Distance(rootPos, player.Head.pos);
                    float score = ScoreTarget(player, pd);
                    if (pd < bestD && score > bestScore) { bestD = pd; bestScore = score; candChunk = player.Head; }
                }

                if (lizards != null)
                {
                    for (int l = 0; l < lizards.Count; l++)
                    {
                        Lizard liz = lizards[l];
                        if (liz.consumed || !CanAttackTarget(liz)) continue;
                        float ld = Vector2.Distance(rootPos, liz.Body.pos);
                        float score = ScoreTarget(liz, ld);
                        if (ld < bestD && score > bestScore) { bestD = ld; bestScore = score; candChunk = liz.Body; candLiz = liz; }
                    }
                }

                if (candChunk != null) whipTarget = candChunk.pos;
                else whipTarget = rootPos + new Vector2(Mathf.Sin(twitchPhase) * 35f, length * 0.7f);

                for (int i = 1; i < nodes.Length; i++)
                {
                    lastNodes[i] = nodes[i];
                    velNodes[i] *= 0.84f;
                    if (i >= nodes.Length - 2)
                        velNodes[i] += (whipTarget - nodes[i]).normalized * 2.2f;
                    else
                        velNodes[i].x += Mathf.Sin(twitchPhase * 2f + i) * 0.45f;
                    nodes[i] += velNodes[i];
                }
                SolveChain();

                if (candChunk != null)
                {
                    for (int i = 3; i < nodes.Length; i++)
                    {
                        if (Vector2.Distance(nodes[i], candChunk.pos) < candChunk.rad + 8f)
                        {
                            grabbedChunk = candChunk;
                            grabbedLizard = candLiz;
                            if (candLiz != null) candLiz.ReleaseGrab();
                            state = PolePlantState.Grabbing;
                            grabTimer = 0;
                            break;
                        }
                    }
                }

                if (stateTimer <= 0)
                {
                    state = PolePlantState.Hidden;
                }
            }
            else if (state == PolePlantState.Grabbing)
            {
                leafFlare = Mathf.Lerp(leafFlare, 1f, 0.3f);
                if (grabbedChunk == null || (grabbedLizard != null && grabbedLizard.consumed))
                {
                    state = PolePlantState.Retracted;
                    stateTimer = 180;
                    return;
                }

                grabTimer++;
                bool isPlayer = grabbedChunk == player.Head || grabbedChunk == player.Hips;

                float progress = Mathf.Clamp01(grabTimer / 68f);
                Vector2 pullSpot = Vector2.Lerp(nodes[nodes.Length - 1], rootPos + Vector2.up * 6f, 0.14f);
                grabbedChunk.pos = Vector2.Lerp(grabbedChunk.pos, pullSpot, 0.65f);
                grabbedChunk.vel = Vector2.zero;

                for (int i = 1; i < nodes.Length; i++)
                {
                    lastNodes[i] = nodes[i];
                    Vector2 target = Vector2.Lerp(rootPos, grabbedChunk.pos, (float)i / (nodes.Length - 1));
                    nodes[i] = Vector2.Lerp(nodes[i], target, 0.35f);
                }

                if ((progress >= 1f && Vector2.Distance(grabbedChunk.pos, rootPos) < 26f) || grabTimer > 200)
                {
                    if (isPlayer)
                    {
                        consumedPlayer = true;
                        player.consumedByHazard = true;
                    }
                    else if (grabbedLizard != null)
                    {
                        grabbedLizard.Consume();
                    }
                    grabbedChunk = null;
                    grabbedLizard = null;
                    state = PolePlantState.Retracted;
                    stateTimer = 220;
                }
            }
        }

        private void SolveChain()
        {
            nodes[0] = rootPos;
            for (int iter = 0; iter < 3; iter++)
            {
                nodes[0] = rootPos;
                for (int i = 0; i < nodes.Length - 1; i++)
                {
                    Vector2 d = nodes[i + 1] - nodes[i];
                    float dist = d.magnitude;
                    if (dist > segLen && dist > 0.0001f)
                    {
                        Vector2 corr = (d / dist) * (dist - segLen);
                        if (i == 0) nodes[i + 1] -= corr;
                        else { nodes[i] += corr * 0.5f; nodes[i + 1] -= corr * 0.5f; }
                    }
                }
            }
        }

        public override void ReleaseAllGrabs()
        {
            grabbedChunk = null;
            grabbedLizard = null;
            consumedPlayer = false;
        }

        protected override void OnDeath(RWCreature killer)
        {
            state = PolePlantState.Retracted;
            stateTimer = 0;
            leafFlare = 0f;
            ReleaseAllGrabs();
        }
    }
}
