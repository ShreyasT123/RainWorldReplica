using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    public enum LeviathanState { Patrol, Hunt, JawWindup, BiteClamp, TailWhip, Dormant }

    public class Leviathan : RWCreature
    {
        private const float JawFullyOpenThreshold = 0.98f;
        private const int JawOpenTargetWaitTicks = 18;
        public BodyChunk[] chunks;
        public BodyChunkConnection[] conns;

        public LeviathanState state = LeviathanState.Patrol;
        public float jawOpen;
        public float jawExtension;
        public int stateTimer;
        public int mealsEaten;
        public float swimCycle;
        public Vector2 lookDir = Vector2.right;
        public Vector2 lastLookDir = Vector2.right;
        public bool consumedPlayer;

        public bool tailWhipping;
        public float tailWhipAngle;
        public int tailWhipCooldown;
        private int tailHitCooldown;

        private Vector2 patrolTarget;
        private int patrolPhaseTimer;
        private BodyChunk preyTarget;
        private Lizard preyLizard;
        private Vulture preyVulture;
        private DaddyLongLegs preyDLL;

        public BodyChunk Head => chunks[0];
        public BodyChunk Throat => chunks[1];
        public BodyChunk Chest => chunks[2];
        public BodyChunk TailTip => chunks[chunks.Length - 1];

        public Leviathan(RWRoom room, Vector2 spawnPos)
            : base(room)
        {
            const float CurrentBodyLengthWorldUnits = 515.2f;
            float measuredLengthScale = RWCreatureMeasurements.ToWorldUnits(RWCreatureMeasurements.LeviathanLengthMeters) /
                                        CurrentBodyLengthWorldUnits;

            // 28 Articulated Chunks: Slimmer, sleek serpentine body (44f max radius)
            // tapering smoothly into a strong whip tail
            float[] radii =
            {
                42f, 44f, 43f, 41f, 39f, 37f, 35f, 33f, 30f, 27f,
                25f, 23f, 21f, 19f, 17f, 15.5f, 14f, 12.5f, 11f, 9.6f,
                8.4f, 7.2f, 6.2f, 5.2f, 4.4f, 3.8f, 3.4f, 3.2f
            };
            float[] dists =
            {
                28f, 28f, 27f, 26f, 26f, 25f, 24f, 23f, 22f, 21f,
                20f, 19f, 18f, 17f, 16f, 15f, 14f, 13f, 12f, 11f,
                11f, 10f, 10f, 9f, 9f, 8f, 8f
            };

            chunks = new BodyChunk[radii.Length];
            conns = new BodyChunkConnection[dists.Length];

            Vector2 p = spawnPos;
            for (int i = 0; i < chunks.Length; i++)
            {
                float mass = Mathf.Lerp(18.0f, 0.8f, (float)i / chunks.Length);
                chunks[i] = new BodyChunk(p, radii[i] * measuredLengthScale, mass);
                chunks[i].airFriction = 0.92f;
                chunks[i].terrainFriction = 0.95f;
                p.x -= (i < dists.Length ? dists[i] * measuredLengthScale : 10f * measuredLengthScale);
            }

            for (int i = 0; i < dists.Length; i++)
            {
                float elasticity = (i > 14) ? 0.92f : 0.85f;
                conns[i] = new BodyChunkConnection(chunks[i], chunks[i + 1], dists[i] * measuredLengthScale, ConnectionType.PullAndPush, elasticity, 0.45f);
            }

            bodyChunks = chunks;
            connections = conns;
            maxHealth = health = 35f;
            armorResistance = 0.82f;

            patrolTarget = InitialPatrolTarget(spawnPos);
        }

        public void Reset(Vector2 spawnPos)
        {
            ResetBase(spawnPos);
            Vector2 p = spawnPos;
            for (int i = 0; i < chunks.Length; i++)
            {
                chunks[i].Reset(p);
                p.x -= (i < conns.Length ? conns[i].distance : 10f);
            }
            state = LeviathanState.Patrol;
            jawOpen = 0f;
            jawExtension = 0f;
            stateTimer = 0;
            armorFlashTimer = 0;
            mealsEaten = 0;
            consumedPlayer = false;
            splashTrigger = false;
            lookDir = Vector2.right;
            lastLookDir = Vector2.right;
            tailWhipping = false;
            tailWhipCooldown = 0;
            tailHitCooldown = 0;
            patrolPhaseTimer = 0;
            preyTarget = null;
            preyLizard = null;
            preyVulture = null;
            preyDLL = null;
            patrolTarget = InitialPatrolTarget(spawnPos);
        }

        private Vector2 InitialPatrolTarget(Vector2 spawnPos)
        {
            float minX = room.SourceTileBoundaryToWorldX(room.useLizardTestMap ? 152 : 76);
            float maxX = room.SourceTileBoundaryToWorldX(178);
            float midX = (minX + maxX) * 0.5f;
            return new Vector2(spawnPos.x < midX ? maxX - 110f : minX + 110f, spawnPos.y);
        }

        public bool HitByRock(RWRock rock)
        {
            if (!alive || rock == null) return false;
            for (int i = 0; i < chunks.Length; i++)
            {
                if (Vector2.Distance(rock.chunk.pos, chunks[i].pos) < chunks[i].rad + rock.chunk.rad)
                {
                    Vector2 defl = (rock.chunk.pos - chunks[i].pos).normalized;
                    if (defl.sqrMagnitude < 0.01f) defl = Vector2.up;
                    rock.chunk.vel = defl * 5.8f + Vector2.up * 1.8f;
                    TakeDamage(new CreatureDamageInfo { damage = 0.35f, stunTicks = 8, impulse = defl * 1.2f, hitPos = chunks[i].pos, isBlunt = true });
                    return true;
                }
            }
            return false;
        }

        public void UpdateTick(SlugcatPlayer player, List<Lizard> lizards, Vulture vulture = null, DaddyLongLegs dll = null)
        {
            TickBaseTimers();
            splashTrigger = false;
            swimCycle += 0.12f;
            patrolPhaseTimer++;
            lastLookDir = lookDir;
            if (tailWhipCooldown > 0) tailWhipCooldown--;
            if (tailHitCooldown > 0) tailHitCooldown--;

            IntegrateBodyChunks(room.gravity * 0.85f, 0.99f, 0f, 0.94f, applyBuoyancy: false);

            if (consumed) return;
            if (!alive)
            {
                SolveBodyTerrainAndConnections(ignorePlatforms: true);
                return;
            }

            UpdateAI(player, lizards, vulture, dll);

            SolveBodyTerrainAndConnections(ignorePlatforms: true);
        }

        public override float FoodChainTier => RWFoodChain.TierLeviathan;
        public override Color LifeBarColor => new Color(0.18f, 0.52f, 0.98f, 1f);
        public override Vector2 LifeBarOffset => new Vector2(0f, Head.rad + 22f);

        protected override void OnDeath(RWCreature killer)
        {
            state = LeviathanState.Dormant;
            tailWhipping = false;
        }

        private void UpdateAI(SlugcatPlayer player, List<Lizard> lizards, Vulture vulture, DaddyLongLegs dll)
        {
            float minX = room.SourceTileBoundaryToWorldX(room.useLizardTestMap ? 152 : 76);
            float maxX = room.SourceTileBoundaryToWorldX(178);
            float basinScale = room.useLizardTestMap ? RWRoom.LeviathanPoolScale : RWRoom.WorldScale;
            float edgeMargin = (room.useLizardTestMap ? 3.5f : 4.5f) * RWRoom.TileSize * basinScale;
            float targetInset = (room.useLizardTestMap ? 6f : 10f) * RWRoom.TileSize * basinScale;

            if (state != LeviathanState.JawWindup && state != LeviathanState.BiteClamp)
            {
                if (Head.pos.x > maxX - edgeMargin && lookDir.x > 0f)
                {
                    lookDir = Vector2.Lerp(lookDir, new Vector2(-1f, 0.08f), 0.16f).normalized;
                    patrolTarget = new Vector2(minX + targetInset, patrolTarget.y);
                }
                else if (Head.pos.x < minX + edgeMargin && lookDir.x < 0f)
                {
                    lookDir = Vector2.Lerp(lookDir, new Vector2(1f, 0.08f), 0.16f).normalized;
                    patrolTarget = new Vector2(maxX - targetInset, patrolTarget.y);
                }
            }

            if (state == LeviathanState.Dormant)
            {
                jawOpen = Mathf.Lerp(jawOpen, 0f, 0.15f);
                jawExtension = Mathf.Lerp(jawExtension, 0f, 0.15f);
                stateTimer--;
                Head.vel = Vector2.Lerp(Head.vel, new Vector2(0f, -0.3f), 0.1f);
                if (stateTimer <= 0)
                {
                    mealsEaten = 0;
                    state = LeviathanState.Patrol;
                }
                return;
            }

            bool hasPrey = ((state == LeviathanState.JawWindup || state == LeviathanState.BiteClamp) && preyTarget != null)
                || FindAquaticPrey(player, lizards, vulture, dll, out preyTarget, out preyLizard, out preyVulture, out preyDLL);

            // Trigger tail whip against ANY nearby creature behind/flanking the tail (even while hunting)
            if (tailWhipCooldown == 0 && state != LeviathanState.JawWindup && state != LeviathanState.BiteClamp && state != LeviathanState.TailWhip)
            {
                if (TryFindTailTarget(player, lizards, vulture, dll, out Vector2 tailTargetPos))
                {
                    Vector2 tailAxis = (chunks[18].pos - chunks[14].pos).normalized;
                    if (tailAxis.sqrMagnitude < 0.01f) tailAxis = -lookDir;
                    Vector2 tailPerp = new Vector2(-tailAxis.y, tailAxis.x);

                    state = LeviathanState.TailWhip;
                    EmitAudio(CreatureAudioType.TailWhip, Head.pos, 0.9f, 0.75f, 420f, 0.85f);
                    stateTimer = 22;
                    tailWhipCooldown = 75;
                    tailHitCooldown = 0;
                    tailWhipping = true;
                    float sideDot = Vector2.Dot(tailPerp, tailTargetPos - chunks[18].pos);
                    tailWhipAngle = sideDot >= 0f ? 1f : -1f;
                }
            }

            // 2-Phase Tail Whip: Coil away -> Snap violently across & knock out anything struck
            if (state == LeviathanState.TailWhip)
            {
                stateTimer--;
                Vector2 tailAxis = (chunks[18].pos - chunks[14].pos).normalized;
                if (tailAxis.sqrMagnitude < 0.01f) tailAxis = -lookDir;
                Vector2 whipNormal = new Vector2(-tailAxis.y, tailAxis.x) * tailWhipAngle;

                if (stateTimer > 14)
                {
                    // Phase 1: Coil back away from target
                    for (int i = 14; i < chunks.Length; i++)
                    {
                        float force = (i - 13) * 2.4f;
                        chunks[i].vel -= whipNormal * force;
                    }
                }
                else
                {
                    // Phase 2: Lash violently through target & apply knockout hits along full tail
                    for (int i = 14; i < chunks.Length; i++)
                    {
                        float force = (i - 13) * 6.2f;
                        chunks[i].vel += whipNormal * force;
                    }

                    if (tailHitCooldown == 0 && ApplyTailWhipHits(player, lizards, vulture, dll, whipNormal))
                        tailHitCooldown = 14;
                }

                if (stateTimer <= 0)
                {
                    tailWhipping = false;
                    state = hasPrey ? LeviathanState.Hunt : LeviathanState.Patrol;
                }
                return;
            }

            if (state == LeviathanState.JawWindup)
            {
                if (stateTimer > 0) stateTimer--;
                jawOpen = Mathf.Lerp(jawOpen, 1.0f, 0.45f);
                jawExtension = Mathf.Lerp(jawExtension, 1.0f, 0.40f);
                if (jawOpen >= JawFullyOpenThreshold) jawOpen = 1f;

                if (preyTarget != null && stateTimer > 3)
                {
                    Vector2 mouthOrigin = Head.pos - lookDir * 12f;
                    Vector2 toPrey = preyTarget.pos + preyTarget.vel * 2.0f - mouthOrigin;
                    float dist = toPrey.magnitude;
                    if (dist > 36f)
                    {
                        Vector2 d = toPrey / dist;
                        if (Vector2.Dot(d, lookDir) > 0.25f)
                        {
                            lookDir = Vector2.Lerp(lookDir, d, 0.16f).normalized;
                            Head.vel = Vector2.Lerp(Head.vel, lookDir * 12.5f, 0.28f);
                        }
                    }
                }

                // Only commit the bite once the jaws are fully open and the locked prey is
                // inside the actual bite radius; otherwise hold open briefly for it to enter.
                if (jawOpen >= JawFullyOpenThreshold && IsPreyInBiteRange(player))
                {
                    state = LeviathanState.BiteClamp;
                    EmitAudio(CreatureAudioType.BiteSnap, Head.pos, 1f, 0.72f, 520f, 1f);
                    stateTimer = 14;
                    splashTrigger = true;
                    splashPos = Head.pos + lookDir * 50f;
                    EmitAudio(CreatureAudioType.Splash, splashPos, 0.85f, 0.75f, 420f, 0.75f);
                    Head.vel += lookDir * 14.5f;
                    AttemptCrush(player, lizards, vulture, dll);
                }
                else if (stateTimer <= 0)
                {
                    stateTimer--;
                    if (stateTimer <= -JawOpenTargetWaitTicks)
                    {
                        state = hasPrey ? LeviathanState.Hunt : LeviathanState.Patrol;
                        jawOpen = Mathf.Lerp(jawOpen, hasPrey ? 0.28f : 0.10f, 0.40f);
                        jawExtension = Mathf.Lerp(jawExtension, 0f, 0.40f);
                    }
                }
                return;
            }

            if (state == LeviathanState.BiteClamp)
            {
                stateTimer--;
                jawOpen = Mathf.Lerp(jawOpen, 0f, 0.72f);
                jawExtension = Mathf.Lerp(jawExtension, 0f, 0.28f);
                if (stateTimer <= 0)
                {
                    state = mealsEaten >= 5 ? LeviathanState.Dormant : LeviathanState.Patrol;
                    if (state == LeviathanState.Dormant) stateTimer = 110;
                }
                return;
            }

            jawOpen = Mathf.Lerp(jawOpen, hasPrey ? 0.28f : 0.10f, 0.16f);
            jawExtension = Mathf.Lerp(jawExtension, 0f, 0.22f);

            Vector2 goal;
            float speed;
            if (hasPrey)
            {
                state = LeviathanState.Hunt;
                Vector2 predictedPrey = preyTarget.pos + preyTarget.vel * 5.0f;
                goal = predictedPrey;
                speed = 9.8f;

                Vector2 jawStrikePos = Head.pos + lookDir * 52f;
                if (Vector2.Distance(jawStrikePos, preyTarget.pos) < 125f || Vector2.Distance(Head.pos, preyTarget.pos) < 145f)
                {
                    state = LeviathanState.JawWindup;
                    EmitAudio(CreatureAudioType.BiteWindup, Head.pos, 0.7f, 0.78f, 360f, 0.62f);
                    stateTimer = 10;
                    return;
                }
            }
            else
            {
                state = LeviathanState.Patrol;
                float maxY = Mathf.Max(35f, room.waterLevel - 28f);
                float minY = Mathf.Min(42f, maxY * 0.40f);
                if (Vector2.Distance(Head.pos, patrolTarget) < 110f)
                {
                    float midX = (minX + maxX) * 0.5f;
                    float nextX = patrolTarget.x < midX ? (maxX - targetInset) : (minX + targetInset);
                    float nextY = Mathf.Lerp(minY, maxY, 0.5f + 0.5f * Mathf.Sin(patrolPhaseTimer * 0.035f));
                    patrolTarget = new Vector2(nextX, nextY);
                }
                goal = new Vector2(patrolTarget.x, Mathf.Clamp(patrolTarget.y + Mathf.Sin(patrolPhaseTimer * 0.045f) * 28f, minY, maxY));
                speed = 6.2f;
            }

            Vector2 toGoal = goal - Head.pos;
            if (toGoal.sqrMagnitude > 1f)
            {
                Vector2 dir = toGoal.normalized;
                if (!hasPrey && goal.y > room.waterLevel - 10f && Head.pos.y >= room.waterLevel - 14f)
                {
                    dir.y = Mathf.Min(dir.y, 0.20f);
                    dir.Normalize();
                }
                lookDir = Vector2.Lerp(lookDir, dir, hasPrey ? 0.22f : 0.14f).normalized;
                Head.vel = Vector2.Lerp(Head.vel, dir * speed, hasPrey ? 0.24f : 0.18f);
            }

            Vector2 perp = new Vector2(-lookDir.y, lookDir.x);
            int totalChunks = chunks.Length;
            for (int i = 1; i < totalChunks; i++)
            {
                float progress = (float)i / (totalChunks - 1);
                float waveAmp = Mathf.Pow(progress, 2.3f) * (hasPrey ? 3.8f : 2.9f);
                float wave = Mathf.Sin(swimCycle - i * 0.28f) * waveAmp;
                chunks[i].vel += perp * wave;
            }
        }

        private bool TryFindTailTarget(SlugcatPlayer player, List<Lizard> lizards, Vulture vulture, DaddyLongLegs dll, out Vector2 targetPos)
        {
            targetPos = Vector2.zero;
            float bestDist = 175f;
            bool found = false;

            if (!consumedPlayer && CanAttackTarget(player) && !player.consumedByHazard)
            {
                for (int i = 15; i < chunks.Length; i += 3)
                {
                    float d = Vector2.Distance(chunks[i].pos, player.Head.pos);
                    if (d < bestDist) { bestDist = d; targetPos = player.Head.pos; found = true; }
                }
            }

            if (lizards != null)
            {
                for (int l = 0; l < lizards.Count; l++)
                {
                    Lizard liz = lizards[l];
                    if (liz.consumed || !CanAttackTarget(liz) || liz.stunTimer > 30) continue;
                    for (int i = 15; i < chunks.Length; i += 3)
                    {
                        float d = Vector2.Distance(chunks[i].pos, liz.Body.pos);
                        if (d < bestDist) { bestDist = d; targetPos = liz.Body.pos; found = true; }
                    }
                }
            }

            if (vulture != null && CanAttackTarget(vulture) && vulture.aiState != VultureAIState.SkyPatrol && vulture.stunTimer < 20)
            {
                for (int i = 15; i < chunks.Length; i += 3)
                {
                    float d = Vector2.Distance(chunks[i].pos, vulture.Body.pos);
                    if (d < bestDist) { bestDist = d; targetPos = vulture.Body.pos; found = true; }
                }
            }

            if (dll != null && CanAttackTarget(dll) && dll.deafTimer == 0)
            {
                for (int i = 15; i < chunks.Length; i += 3)
                {
                    float d = Vector2.Distance(chunks[i].pos, dll.MainCore.pos);
                    if (d < bestDist) { bestDist = d; targetPos = dll.MainCore.pos; found = true; }
                }
            }

            return found;
        }

        private bool ApplyTailWhipHits(SlugcatPlayer player, List<Lizard> lizards, Vulture vulture, DaddyLongLegs dll, Vector2 whipNormal)
        {
            bool anyHit = false;

            // Check Slugcat against all rear tail segments (15..27)
            if (!consumedPlayer && !player.consumedByHazard)
            {
                for (int i = 15; i < chunks.Length; i++)
                {
                    float hitR = chunks[i].rad + player.Head.rad + 22f;
                    if (Vector2.Distance(chunks[i].pos, player.Head.pos) < hitR || Vector2.Distance(chunks[i].pos, player.Hips.pos) < hitR)
                    {
                        Vector2 knock = (whipNormal * 18.0f + Vector2.up * 8.5f);
                        player.TakeDamage(new CreatureDamageInfo { damage = 0.16f, stunTicks = 24, impulse = knock * player.Hips.mass, hitPos = chunks[i].pos, isBlunt = true, attacker = this });
                        player.Head.vel = knock;
                        player.Hips.vel = knock * 0.85f;
                        splashTrigger = true;
                        splashPos = chunks[i].pos;
                        EmitAudio(CreatureAudioType.Splash, splashPos, 0.72f, 0.8f, 380f, 0.62f);
                        anyHit = true;
                        break;
                    }
                }
            }

            // Check Lizards against rear tail -> knock out (95 tick stun + heavy fling + release prey)
            if (lizards != null)
            {
                for (int l = 0; l < lizards.Count; l++)
                {
                    Lizard liz = lizards[l];
                    if (liz.consumed) continue;
                    for (int i = 15; i < chunks.Length; i++)
                    {
                        if (Vector2.Distance(chunks[i].pos, liz.Body.pos) < chunks[i].rad + liz.Body.rad + 24f)
                        {
                            Vector2 knock = whipNormal * 16.5f + Vector2.up * 7.5f;
                            liz.HitByBite(this, knock, 95, 1.35f);
                            splashTrigger = true;
                            splashPos = chunks[i].pos;
                            EmitAudio(CreatureAudioType.Splash, splashPos, 0.72f, 0.8f, 380f, 0.62f);
                            anyHit = true;
                            break;
                        }
                    }
                }
            }

            // Check Vulture -> knock out of sky (75 tick stun + drop prey)
            if (vulture != null && vulture.aiState != VultureAIState.SkyPatrol)
            {
                for (int i = 15; i < chunks.Length; i++)
                {
                    if (Vector2.Distance(chunks[i].pos, vulture.Body.pos) < chunks[i].rad + vulture.Body.rad + 26f)
                    {
                        Vector2 knock = whipNormal * 15.0f + Vector2.up * 6.5f;
                        vulture.HitByBite(knock, this);
                        vulture.stunTimer = Mathf.Max(vulture.stunTimer, 75);
                        splashTrigger = true;
                        splashPos = chunks[i].pos;
                        EmitAudio(CreatureAudioType.Splash, splashPos, 0.72f, 0.8f, 380f, 0.62f);
                        anyHit = true;
                        break;
                    }
                }
            }

            // Check DaddyLongLegs -> stun deafen + drop prey + knock cores
            if (dll != null)
            {
                for (int i = 15; i < chunks.Length; i++)
                {
                    if (Vector2.Distance(chunks[i].pos, dll.MainCore.pos) < chunks[i].rad + dll.MainCore.rad + 28f)
                    {
                        Vector2 knock = whipNormal * 14.0f + Vector2.up * 5.0f;
                        dll.HitByLizardBite(chunks[i].pos, 2.5f, knock, this);
                        dll.deafTimer = Mathf.Max(dll.deafTimer, 110);
                        dll.ReleaseAllPrey();
                        splashTrigger = true;
                        splashPos = chunks[i].pos;
                        EmitAudio(CreatureAudioType.Splash, splashPos, 0.72f, 0.8f, 380f, 0.62f);
                        anyHit = true;
                        break;
                    }
                }
            }

            return anyHit;
        }

        private void AttemptCrush(SlugcatPlayer player, List<Lizard> lizards, Vulture vulture, DaddyLongLegs dll)
        {
            Vector2 jawCenter = Head.pos + lookDir * 58f;
            float crushRad = 82f;

            if (!consumedPlayer && !player.consumedByHazard && Vector2.Distance(jawCenter, player.Head.pos) < crushRad)
            {
                consumedPlayer = true;
                player.consumedByHazard = true;
                mealsEaten++;
            }

            if (lizards != null)
            {
                for (int i = 0; i < lizards.Count; i++)
                {
                    Lizard liz = lizards[i];
                    if (liz.consumed) continue;
                    if (Vector2.Distance(jawCenter, liz.Body.pos) < crushRad + 16f)
                    {
                        liz.Unregister();
                        mealsEaten++;
                    }
                }
            }

            if (vulture != null && vulture.aiState != VultureAIState.SkyPatrol && Vector2.Distance(jawCenter, vulture.Body.pos) < crushRad + 28f)
            {
                vulture.HitByBite(new Vector2(-lookDir.x * 10f, -14f));
                mealsEaten++;
            }

            if (dll != null)
            {
                bool hitDLL = false;
                for (int c = 0; c < dll.cores.Length; c++)
                {
                    if (Vector2.Distance(jawCenter, dll.cores[c].pos) < crushRad + dll.cores[c].rad)
                    {
                        dll.cores[c].vel += lookDir * 14f;
                        dll.deafTimer = Mathf.Max(dll.deafTimer, 90);
                        dll.ReleaseAllPrey();
                        hitDLL = true;
                    }
                }
                for (int t = 0; t < dll.tentacles.Length; t++)
                {
                    for (int n = 2; n < dll.tentacles[t].nodes.Length; n++)
                    {
                        if (Vector2.Distance(jawCenter, dll.tentacles[t].nodes[n].pos) < crushRad)
                        {
                        dll.HitByLizardBite(dll.tentacles[t].nodes[n].pos, 3.0f, lookDir * 14f, this);
                            hitDLL = true;
                            break;
                        }
                    }
                }
                if (hitDLL) mealsEaten++;
            }
        }

        /// <summary>Checks the locked prey against the same jaw center used when applying bite impacts.</summary>
        private bool IsPreyInBiteRange(SlugcatPlayer player)
        {
            if (preyTarget == null || player == null) return false;

            Vector2 jawCenter = Head.pos + lookDir * 58f;
            Vector2 targetPosition = preyTarget.pos;
            if (preyTarget == player.Head || preyTarget == player.Hips)
                targetPosition = player.Head.pos;
            else if (preyLizard != null && !preyLizard.consumed)
                targetPosition = preyLizard.Body.pos;
            else if (preyVulture != null)
                targetPosition = preyVulture.Body.pos;

            return Vector2.Distance(jawCenter, targetPosition) < 82f;
        }

        private bool FindAquaticPrey(SlugcatPlayer player, List<Lizard> lizards, Vulture vulture, DaddyLongLegs dll,
            out BodyChunk best, out Lizard bestLiz, out Vulture bestVult, out DaddyLongLegs bestDLL)
        {
            best = null;
            bestLiz = null;
            bestVult = null;
            bestDLL = null;
            float bestScore = -1f;
            float breachHeight = room.waterLevel + 165f;

            if (!consumedPlayer && CanAttackTarget(player) && !player.consumedByHazard && player.Hips.pos.y < breachHeight)
            {
                float d = Vector2.Distance(Head.pos, player.Head.pos);
                float score = ScoreTarget(player, d);
                if (d < 1800f && score > bestScore) { bestScore = score; best = player.Head; }
            }

            if (lizards != null)
            {
                for (int i = 0; i < lizards.Count; i++)
                {
                    Lizard liz = lizards[i];
                    if (liz.consumed || !CanAttackTarget(liz) || liz.Body.pos.y > breachHeight) continue;
                    float d = Vector2.Distance(Head.pos, liz.Body.pos);
                    float score = ScoreTarget(liz, d);
                    if (d < 1800f && score > bestScore) { bestScore = score; best = liz.Body; bestLiz = liz; bestVult = null; bestDLL = null; }
                }
            }

            if (vulture != null && CanAttackTarget(vulture) && vulture.Body.pos.y < breachHeight + 45f && vulture.aiState != VultureAIState.SkyPatrol)
            {
                float d = Vector2.Distance(Head.pos, vulture.Body.pos);
                float score = ScoreTarget(vulture, d);
                if (d < 1800f && score > bestScore) { bestScore = score; best = vulture.Body; bestLiz = null; bestVult = vulture; bestDLL = null; }
            }

            if (dll != null && CanAttackTarget(dll) && dll.MainCore.pos.y < breachHeight + 55f && dll.deafTimer == 0)
            {
                float d = Vector2.Distance(Head.pos, dll.MainCore.pos);
                float score = ScoreTarget(dll, d);
                if (d < 1800f && score > bestScore) { bestScore = score; best = dll.MainCore; bestLiz = null; bestVult = null; bestDLL = dll; }
            }

            return best != null;
        }
    }
}
