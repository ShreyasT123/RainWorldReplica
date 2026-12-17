using System.Collections.Generic;
using UnityEngine;

namespace RainWorldReplica
{
    /// <summary>Converts the requested real-world creature measurements into the prototype's world units.</summary>
    public static class RWCreatureMeasurements
    {
        public const float SlugcatReferenceHeightMeters = 0.65f;
        public const float SlugcatReferenceHeightWorldUnits = 34f;
        public const float WorldUnitsPerMeter = SlugcatReferenceHeightWorldUnits / SlugcatReferenceHeightMeters;

        public const float BlueLizardLengthMeters = 2.25f;
        public const float YellowLizardLengthMeters = 2.60f;
        public const float WhiteLizardLengthMeters = 2.80f;
        public const float PinkLizardLengthMeters = 2.95f;
        public const float CyanLizardLengthMeters = 3.15f;
        public const float TurquoiseLizardLengthMeters = 3.15f;
        public const float GreenLizardLengthMeters = 3.85f;
        public const float RedLizardLengthMeters = 4.40f;
        public const float DaddyLongLegsCoreDiameterMeters = 1.1f;
        public const float DaddyLongLegsLongestTentacleMeters = 10.2f;
        public const float VultureBodyHeightMeters = 0.66f;
        public const float VultureWingLengthMeters = 2.8f;
        public const float LeviathanLengthMeters = 12f;

        public static float ToWorldUnits(float meters) => meters * WorldUnitsPerMeter;
    }

    public enum CreatureAudioType
    {
        Footstep,
        Hiss,
        BiteWindup,
        BiteSnap,
        BiteHit,
        TailWhip,
        ArmorDeflect,
        Hurt,
        Death,
        Stun,
        WingFlap,
        ThrusterBurst,
        JetCharge,
        JetLaunch,
        TongueFire,
        TongueLatch,
        Splash,
        AlertCry
    }

    public struct CreatureAudioEvent
    {
        public CreatureAudioType type;
        public Vector2 pos;
        public float volume;
        public float pitch;
        public float aiNoiseRadius;
        public float aiNoiseStrength;
    }

    public struct CreatureDamageInfo
    {
        public float damage;
        public int stunTicks;
        public Vector2 impulse;
        public Vector2 hitPos;
        public bool isBite;
        public bool isBlunt;
        public bool bypassArmor;
        public RWCreature attacker;
    }

    /// <summary>
    /// Shared base class for all physical Rain World creatures:
    /// - Food-chain index & retaliation tracking
    /// - Behaviour traits, stun/deaf states, and target scoring
    /// - Health, armor mitigation, life-bar anchor, and physical limp-corpse death
    /// - BodyChunk integration, terrain solving, and creature-to-creature soft-body collisions
    /// - Spatial audio & AI hearing event queues + dust/splash/blood FX triggers
    /// </summary>
    public abstract class RWCreature
    {
        public RWRoom room;
        public int creatureID;

        // ---------- Food Chain & Behaviour Properties ----------
        public virtual float FoodChainTier => RWFoodChain.TierSlugcat;
        public virtual Color LifeBarColor => new Color(0.25f, 0.92f, 0.35f, 1f);
        public virtual Vector2 LifeBarOffset => new Vector2(0f, MainChunk != null ? MainChunk.rad + 14f : 24f);

        public float aggression = 0.5f;
        public float bravery = 0.5f;
        public float dominance = 0.5f;
        public float awareness = 1.0f;

        public virtual float VisualRadius => 900f;
        public virtual float HearingRadius => 600f;
        public virtual bool CanBeGrabbed => true;
        public virtual bool CollideWithCreatures => true;

        // ---------- Life, Armor & Death State ----------
        public float maxHealth = 3.0f;
        public float health = 3.0f;
        public float armorResistance = 0f; // 0 = unarmored, 0.8 = heavy head/shell armor
        public bool alive = true;
        public bool consumed = false;
        public int corpseDecayTimer = 0;

        public int stunTimer = 0;
        public int deafTimer = 0;
        public int armorFlashTimer = 0;
        public bool lastHitWasArmor = false;
        public float excitement = 0f;

        public RWCreature lastAttacker;
        public int retaliationTimer = 0;
        public RWCreature grabbedBy;

        public bool IsAlive => alive && !consumed;
        public bool IsDead => !alive;
        public bool IsStunned => stunTimer > 0 || !alive;
        public float HealthFraction => maxHealth > 0.0001f ? Mathf.Clamp01(health / maxHealth) : 0f;

        // ---------- Physical Chunks & Connections ----------
        public BodyChunk[] bodyChunks;
        public BodyChunkConnection[] connections;
        public virtual BodyChunk HeadChunk => (bodyChunks != null && bodyChunks.Length > 0) ? bodyChunks[0] : null;
        public virtual BodyChunk MainChunk => (bodyChunks != null && bodyChunks.Length > 1) ? bodyChunks[1] : HeadChunk;
        public virtual Vector2 LifeBarAnchor => HeadChunk != null ? HeadChunk.pos + LifeBarOffset : Vector2.zero;

        protected bool lastIgnorePlatforms;

        // ---------- Physics FX & Audio Events ----------
        public bool noiseTrigger;
        public Vector2 noisePos;
        public float noiseStrength;
        public float noiseRadius;

        public bool dustEventTrigger;
        public Vector2 dustEventPos;

        public bool splashTrigger;
        public Vector2 splashPos;

        public bool hitFXTrigger;
        public Vector2 hitFXPos;
        public Color hitFXColor = Color.red;

        private readonly List<CreatureAudioEvent> pendingAudio = new List<CreatureAudioEvent>();
        private bool wasInWater;

        protected RWCreature(RWRoom room, int creatureID = 0)
        {
            this.room = room;
            this.creatureID = creatureID;
        }

        // ==================== LIFECYCLE ====================

        public virtual void ResetBase(Vector2 spawnPos)
        {
            health = maxHealth;
            alive = true;
            consumed = false;
            corpseDecayTimer = 0;
            stunTimer = 0;
            deafTimer = 0;
            armorFlashTimer = 0;
            lastHitWasArmor = false;
            excitement = 0f;
            lastAttacker = null;
            retaliationTimer = 0;
            grabbedBy = null;
            lastIgnorePlatforms = false;
            noiseTrigger = false;
            noiseStrength = 0f;
            noiseRadius = 0f;
            dustEventTrigger = false;
            splashTrigger = false;
            hitFXTrigger = false;
            wasInWater = false;
            pendingAudio.Clear();
        }

        public void TickBaseTimers()
        {
            noiseTrigger = false;
            noiseStrength = 0f;
            noiseRadius = 0f;
            dustEventTrigger = false;
            splashTrigger = false;
            hitFXTrigger = false;

            if (stunTimer > 0) stunTimer--;
            if (deafTimer > 0) deafTimer--;
            if (armorFlashTimer > 0) armorFlashTimer--;

            if (retaliationTimer > 0)
            {
                retaliationTimer--;
                if (retaliationTimer == 0) lastAttacker = null;
            }

            if (!alive && !consumed)
                corpseDecayTimer++;
        }

        // ==================== FOOD CHAIN & TARGETING ====================

        public bool IsRetaliatingAgainst(RWCreature target)
        {
            return target != null && lastAttacker == target && retaliationTimer > 0;
        }

        public virtual bool CanAttackTarget(RWCreature target)
        {
            if (target == null || target == this || target.consumed) return false;
            return RWFoodChain.RollAttack(FoodChainTier, target.FoodChainTier, IsRetaliatingAgainst(target));
        }

        public virtual float ScoreTarget(RWCreature target, float distance)
        {
            if (target == null || target == this || target.consumed) return -1f;
            float distScore = Mathf.Clamp01(1f - distance / Mathf.Max(100f, VisualRadius));
            float chainWeight = RWFoodChain.GetPreyPreferenceWeight(FoodChainTier, target.FoodChainTier, bravery);
            if (IsRetaliatingAgainst(target)) chainWeight *= 1.65f;
            if (!target.alive) chainWeight *= 0.45f; // Lower priority on dead corpses unless scavenging
            return distScore * chainWeight * (0.65f + aggression * 0.55f);
        }

        // ==================== DAMAGE, STUN & DEATH ====================

        protected BodyChunk FindNearestChunk(Vector2 worldPos)
        {
            if (bodyChunks == null || bodyChunks.Length == 0) return null;
            if (worldPos == Vector2.zero) return MainChunk;

            BodyChunk best = bodyChunks[0];
            float bestDistSq = (bodyChunks[0].pos - worldPos).sqrMagnitude;
            for (int i = 1; i < bodyChunks.Length; i++)
            {
                float dSq = (bodyChunks[i].pos - worldPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = bodyChunks[i];
                }
            }
            return best;
        }

        public virtual bool TakeDamage(CreatureDamageInfo info)
        {
            if (consumed) return false;

            if (alive && info.attacker != null && info.attacker != this)
            {
                lastAttacker = info.attacker;
                retaliationTimer = 320;
            }

            BodyChunk impactChunk = FindNearestChunk(info.hitPos) ?? MainChunk;

            // Zero-damage, zero-stun hits (e.g., immune armor shoves) deflect cleanly without Hurt FX/audio
            if (info.damage <= 0f && info.stunTicks <= 0)
            {
                lastHitWasArmor = true;
                armorFlashTimer = 4;
                EmitAudio(CreatureAudioType.ArmorDeflect, info.hitPos, 0.55f, Random.Range(0.95f, 1.15f), 200f, 0.40f);
                if (impactChunk != null && info.impulse.sqrMagnitude > 0.0001f)
                    impactChunk.vel += info.impulse / Mathf.Max(0.15f, impactChunk.mass);
                return false;
            }

            float resistance = info.bypassArmor ? 0f : Mathf.Clamp01(armorResistance);
            float finalDmg = info.damage * (1f - resistance);

            // Armor only deflects completely when damage is heavily mitigated and stun is negligible
            bool deflected = !info.bypassArmor && resistance >= 0.70f && finalDmg < 0.15f && info.stunTicks <= 15;
            lastHitWasArmor = deflected;
            armorFlashTimer = deflected ? 8 : 5;

            if (deflected)
            {
                EmitAudio(CreatureAudioType.ArmorDeflect, info.hitPos, 0.75f, Random.Range(0.92f, 1.12f), 260f, 0.55f);
                if (impactChunk != null && info.impulse.sqrMagnitude > 0.0001f)
                    impactChunk.vel += (info.impulse * 0.25f) / Mathf.Max(0.15f, impactChunk.mass);
                return false;
            }

            if (impactChunk != null && info.impulse.sqrMagnitude > 0.0001f)
                impactChunk.vel += info.impulse / Mathf.Max(0.15f, impactChunk.mass);

            hitFXTrigger = true;
            hitFXPos = info.hitPos;
            hitFXColor = new Color(0.82f, 0.10f, 0.14f, 1f);

            if (!alive)
                return true;

            health = Mathf.Max(0f, health - finalDmg);
            stunTimer = Mathf.Max(stunTimer, info.stunTicks);

            if (health <= 0f)
            {
                Die(info.attacker);
            }
            else
            {
                EmitAudio(info.stunTicks > 20 ? CreatureAudioType.Stun : CreatureAudioType.Hurt,
                    info.hitPos, 0.85f, Random.Range(0.90f, 1.10f), 320f, 0.70f);
                OnDamaged(info);
            }

            return true;
        }

        public virtual void Heal(float amount)
        {
            if (!alive || consumed) return;
            health = Mathf.Min(maxHealth, health + Mathf.Max(0f, amount));
        }

        public virtual void Die(RWCreature killer = null)
        {
            if (!alive) return;
            alive = false;
            health = 0f;
            excitement = 0f;
            ReleaseAllGrabs();
            SetCorpseLimps(true);

            Vector2 pos = MainChunk != null ? MainChunk.pos : Vector2.zero;
            EmitAudio(CreatureAudioType.Death, pos, 1.0f, 0.9f, 400f, 0.85f);
            OnDeath(killer);
        }

        public virtual void Consume()
        {
            if (consumed) return;
            if (alive) Die(null);
            consumed = true;
            ReleaseAllGrabs();
            OnConsumed();
        }

        protected virtual void OnDamaged(CreatureDamageInfo info) { }
        protected virtual void OnDeath(RWCreature killer) { }
        protected virtual void OnConsumed() { }
        public virtual void ReleaseAllGrabs() { }

        protected virtual void SetCorpseLimps(bool limp)
        {
            if (connections == null) return;
            for (int i = 0; i < connections.Length; i++)
                connections[i].elasticity = limp ? 0.08f : 0.65f;
        }

        // ==================== PHYSICS & COLLISION HELPERS ====================

        protected bool IsChunkInWater(BodyChunk chunk)
        {
            if (room == null || !room.hasWater || chunk == null) return false;
            if (room.theme == RoomTheme.ConnectedWorld && chunk.pos.y < 66f * RWRoom.TileSize) return false;
            return chunk.pos.y < room.waterLevel;
        }

        public virtual void IntegrateBodyChunks(float gravity, float dragMultiplier = 1f, bool applyBuoyancy = true)
        {
            IntegrateBodyChunks(gravity, dragMultiplier, gravity, dragMultiplier, applyBuoyancy);
        }

        public virtual void IntegrateBodyChunks(float airGravity, float airDragMultiplier,
            float waterGravity, float waterDragMultiplier, bool applyBuoyancy)
        {
            if (bodyChunks == null) return;

            bool nowInWater = false;
            float bestCrossSpeed = 0f;
            float bestCrossX = 0f;

            for (int i = 0; i < bodyChunks.Length; i++)
            {
                BodyChunk c = bodyChunks[i];
                bool inWater = IsChunkInWater(c);
                c.Integrate(inWater ? waterGravity : airGravity, inWater ? waterDragMultiplier : airDragMultiplier);
                if (applyBuoyancy && room != null)
                    room.ApplyWaterBuoyancy(c);

                bool postInWater = IsChunkInWater(c);
                if (postInWater) nowInWater = true;

                if (room != null && room.hasWater &&
                    !(room.theme == RoomTheme.ConnectedWorld && c.pos.y < 66f * RWRoom.TileSize))
                {
                    bool crossedSurface = (c.lastPos.y < room.waterLevel) != (c.pos.y < room.waterLevel);
                    if (crossedSurface)
                    {
                        float spd = c.vel.magnitude;
                        if (spd > bestCrossSpeed)
                        {
                            bestCrossSpeed = spd;
                            bestCrossX = c.pos.x;
                        }
                    }
                }
            }

            // Emit splash whenever any chunk crosses the water surface at speed
            if (bestCrossSpeed > 2.2f && room != null)
            {
                splashTrigger = true;
                splashPos = new Vector2(bestCrossX, room.waterLevel);
                float vol = Mathf.Clamp01(bestCrossSpeed / 12f);
                EmitAudio(CreatureAudioType.Splash, splashPos, vol, Random.Range(0.85f, 1.15f), 420f * vol, vol);
            }
            else if (room != null && room.hasWater && nowInWater != wasInWater && MainChunk != null && MainChunk.vel.magnitude > 2.2f)
            {
                splashTrigger = true;
                splashPos = new Vector2(MainChunk.pos.x, room.waterLevel);
                float vol = Mathf.Clamp01(MainChunk.vel.magnitude / 12f);
                EmitAudio(CreatureAudioType.Splash, splashPos, vol, Random.Range(0.85f, 1.15f), 420f * vol, vol);
            }
            wasInWater = nowInWater;
        }

        public virtual void SolveBodyTerrainAndConnections(bool ignorePlatforms, int iterations = 2)
        {
            if (bodyChunks == null) return;
            lastIgnorePlatforms = ignorePlatforms;

            for (int i = 0; i < bodyChunks.Length; i++)
                bodyChunks[i].BeginTerrainResolve();

            for (int iter = 0; iter < iterations; iter++)
            {
                if (connections != null)
                {
                    for (int c = 0; c < connections.Length; c++)
                        connections[c].Solve();
                }
                for (int i = 0; i < bodyChunks.Length; i++)
                    bodyChunks[i].ResolveTerrain(room, ignorePlatforms);
            }
        }

        public void ResolvePostInteractionTerrain()
        {
            if (room == null || bodyChunks == null) return;
            for (int i = 0; i < bodyChunks.Length; i++)
                bodyChunks[i].ResolveTerrain(room, lastIgnorePlatforms);
        }

        /// <summary>
        /// Checks circle-circle overlap between two creatures' BodyChunks.
        /// </summary>
        public bool CheckChunkOverlap(RWCreature other, out int myChunkIdx, out int otherChunkIdx, float extraPadding = 0f)
        {
            myChunkIdx = -1;
            otherChunkIdx = -1;
            if (other == null || bodyChunks == null || other.bodyChunks == null) return false;

            for (int i = 0; i < bodyChunks.Length; i++)
            {
                BodyChunk a = bodyChunks[i];
                for (int j = 0; j < other.bodyChunks.Length; j++)
                {
                    BodyChunk b = other.bodyChunks[j];
                    float rSum = a.rad + b.rad + extraPadding;
                    if ((a.pos - b.pos).sqrMagnitude <= rSum * rSum)
                    {
                        myChunkIdx = i;
                        otherChunkIdx = j;
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Soft-body elastic separation between two overlapping creatures weighted by inverse mass.
        /// Returns true if any chunk was displaced.
        /// </summary>
        public bool ResolveCreatureCollision(RWCreature other, float softness = 0.45f)
        {
            if (other == null || other == this || !CollideWithCreatures || !other.CollideWithCreatures) return false;
            if (consumed || other.consumed || bodyChunks == null || other.bodyChunks == null) return false;
            if (grabbedBy == other || other.grabbedBy == this) return false;

            bool moved = false;
            for (int i = 0; i < bodyChunks.Length; i++)
            {
                BodyChunk a = bodyChunks[i];
                for (int j = 0; j < other.bodyChunks.Length; j++)
                {
                    BodyChunk b = other.bodyChunks[j];
                    Vector2 delta = b.pos - a.pos;
                    float minDist = a.rad + b.rad;
                    float distSq = delta.sqrMagnitude;
                    if (distSq >= minDist * minDist) continue;

                    Vector2 n;
                    float dist;
                    if (distSq < 0.0001f)
                    {
                        n = ((i + j) % 2 == 0) ? Vector2.right : Vector2.up;
                        dist = 0f;
                    }
                    else
                    {
                        dist = Mathf.Sqrt(distSq);
                        n = delta / dist;
                    }

                    float pen = (minDist - dist) * softness;
                    float invA = 1f / Mathf.Max(0.1f, a.mass);
                    float invB = 1f / Mathf.Max(0.1f, b.mass);
                    float invSum = invA + invB;

                    a.pos -= n * (pen * (invA / invSum));
                    b.pos += n * (pen * (invB / invSum));

                    float relVel = Vector2.Dot(b.vel - a.vel, n);
                    if (relVel < 0f)
                    {
                        float impulse = -relVel * 0.35f;
                        a.vel -= n * (impulse * (invA / invSum));
                        b.vel += n * (impulse * (invB / invSum));
                    }
                    moved = true;
                }
            }
            return moved;
        }

        /// <summary>
        /// Standardized swept rock/projectile impact check across all BodyChunks.
        /// </summary>
        public virtual bool TryHitByRock(RWRock rock, float baseDamage = 0.35f, int headStun = 22, int bodyStun = 42, RWCreature thrower = null)
        {
            if (consumed || rock == null || rock.chunk == null || rock.carried || rock.hitCooldown > 0 || bodyChunks == null)
                return false;
            if (rock.chunk.vel.sqrMagnitude < 16f)
                return false;

            for (int i = 0; i < bodyChunks.Length; i++)
            {
                BodyChunk c = bodyChunks[i];
                float rSum = c.rad + rock.chunk.rad + 2f;
                Vector2 closest = ClosestPointOnSegment(rock.chunk.lastPos, rock.chunk.pos, c.pos);
                if ((closest - c.pos).sqrMagnitude <= rSum * rSum)
                {
                    float origVx = rock.chunk.vel.x;
                    float hitDir = Mathf.Abs(origVx) > 0.1f ? Mathf.Sign(origVx) : Mathf.Sign(c.pos.x - closest.x);
                    if (hitDir == 0f) hitDir = 1f;

                    bool isHead = (i == 0);
                    rock.chunk.pos = closest;
                    rock.chunk.vel = new Vector2(-hitDir * Mathf.Max(3.5f, Mathf.Abs(origVx) * 0.35f), isHead ? 5.0f : 3.0f);

                    TakeDamage(new CreatureDamageInfo
                    {
                        damage = isHead ? baseDamage * 0.6f : baseDamage,
                        stunTicks = isHead ? headStun : bodyStun,
                        impulse = new Vector2(hitDir * 4.5f, 2.4f),
                        hitPos = closest,
                        isBlunt = true,
                        attacker = thrower
                    });
                    return true;
                }
            }
            return false;
        }

        protected static Vector2 ClosestPointOnSegment(Vector2 a, Vector2 b, Vector2 p)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return a;
            return a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
        }

        // ==================== AUDIO & AI NOISE EVENTS ====================

        public void EmitAudio(CreatureAudioType type, Vector2 pos, float volume = 1f, float pitch = 1f, float aiNoiseRadius = 0f, float aiNoiseStrength = 0f)
        {
            if (pendingAudio.Count < 64)
            {
                pendingAudio.Add(new CreatureAudioEvent
                {
                    type = type,
                    pos = pos,
                    volume = Mathf.Clamp01(volume),
                    pitch = pitch,
                    aiNoiseRadius = aiNoiseRadius,
                    aiNoiseStrength = aiNoiseStrength
                });
            }

            if (aiNoiseRadius > 0f && aiNoiseStrength > noiseStrength)
            {
                noiseTrigger = true;
                noisePos = pos;
                noiseStrength = aiNoiseStrength;
                noiseRadius = aiNoiseRadius;
            }
        }

        public void DrainAudioEvents(List<CreatureAudioEvent> outBuffer)
        {
            if (pendingAudio.Count == 0) return;
            outBuffer.AddRange(pendingAudio);
            pendingAudio.Clear();
        }
    }

    // ==================== WORLD-SPACE LIFE BAR COMPONENT ====================

    /// <summary>
    /// Lightweight procedural world-space life & stun bar for any RWCreature.
    /// Requires no external UI Canvas or prefab assets.
    /// </summary>
    public class RWLifeBar : MonoBehaviour
    {
        public RWCreature creature;
        public float barWidth = 34f;
        public float barHeight = 4.5f;
        public bool alwaysShow = false;

        private static Texture2D sharedWhiteTex;
        private static Sprite sharedWhiteSprite;

        private Transform bgTr, fillTr, stunTr;
        private SpriteRenderer bgSR, fillSR, stunSR;
        private float smoothFill = 1f;
        private float visibilityTimer;

        private static Sprite GetSharedWhiteSprite()
        {
            if (sharedWhiteSprite == null)
            {
                sharedWhiteTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                sharedWhiteTex.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                sharedWhiteTex.Apply();
                sharedWhiteSprite = Sprite.Create(sharedWhiteTex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
            }
            return sharedWhiteSprite;
        }

        public void Init(RWCreature creature, float width = 34f, float height = 4.5f, bool alwaysShow = false)
        {
            if (bgTr != null) Destroy(bgTr.gameObject);
            if (fillTr != null) Destroy(fillTr.gameObject);
            if (stunTr != null) Destroy(stunTr.gameObject);

            this.creature = creature;
            this.barWidth = width;
            this.barHeight = height;
            this.alwaysShow = alwaysShow;

            Sprite sprite = GetSharedWhiteSprite();
            bgTr = MakeBarPart("LifeBarBG", sprite, new Color(0.06f, 0.06f, 0.09f, 0.85f), 50, out bgSR);
            fillTr = MakeBarPart("LifeBarFill", sprite, creature.LifeBarColor, 51, out fillSR);
            stunTr = MakeBarPart("StunBarFill", sprite, new Color(0.25f, 0.85f, 1.0f, 0.90f), 51, out stunSR);
        }

        private Transform MakeBarPart(string name, Sprite sprite, Color col, int sortOrder, out SpriteRenderer sr)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform);
            sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = col;
            sr.sortingOrder = sortOrder;
            return go.transform;
        }

        public void DrawBar()
        {
            if (creature == null || creature.consumed || (creature is SlugcatPlayer slugcat && slugcat.consumedByHazard))
            {
                if (gameObject.activeSelf) gameObject.SetActive(false);
                return;
            }
            if (!gameObject.activeSelf) gameObject.SetActive(true);

            float tickSteps = Mathf.Clamp(Time.deltaTime * 40f, 0.1f, 3f);
            float frac = creature.HealthFraction;
            smoothFill = Mathf.Lerp(smoothFill, frac, 1f - Mathf.Pow(1f - 0.22f, tickSteps));

            if (creature.armorFlashTimer > 0 || creature.IsStunned || frac < 0.999f)
                visibilityTimer = 90f;
            else if (visibilityTimer > 0f)
                visibilityTimer -= tickSteps;

            bool hiddenByCamouflage = creature is WhiteLizard white && white.camoAmount > 0.5f;
            bool visible = !hiddenByCamouflage && (alwaysShow || visibilityTimer > 0f);
            bgSR.enabled = visible;
            fillSR.enabled = visible && smoothFill > 0.005f;
            stunSR.enabled = visible && creature.IsAlive && creature.stunTimer > 0;
            if (!visible) return;

            Vector2 anchor = creature.LifeBarAnchor;
            bgTr.position = new Vector3(anchor.x, anchor.y, -2.50f);
            bgTr.localScale = new Vector3(barWidth + 2.5f, barHeight + 2.5f, 1f);

            float fillW = barWidth * smoothFill;
            float leftX = anchor.x - barWidth * 0.5f;
            fillTr.position = new Vector3(leftX + fillW * 0.5f, anchor.y, -2.51f);
            fillTr.localScale = new Vector3(fillW, barHeight, 1f);

            if (!creature.alive)
                fillSR.color = new Color(0.35f, 0.35f, 0.38f, 0.85f);
            else if (creature.armorFlashTimer > 0)
                fillSR.color = Color.white;
            else
                fillSR.color = Color.Lerp(new Color(0.95f, 0.16f, 0.16f, 1f), creature.LifeBarColor, smoothFill);

            if (stunSR.enabled)
            {
                float stunFrac = Mathf.Clamp01(creature.stunTimer / 90f);
                float stunW = barWidth * stunFrac;
                stunTr.position = new Vector3(leftX + stunW * 0.5f, anchor.y - barHeight * 0.85f, -2.51f);
                stunTr.localScale = new Vector3(stunW, Mathf.Max(1.6f, barHeight * 0.45f), 1f);
            }
        }
    }

    // ==================== SHARED COLLISION & AUDIO DISPATCHER ====================

    public static class RWCreatureSimulation
    {
        /// <summary>
        /// Resolves soft-body overlaps between all active RWCreatures in a room
        /// and keeps displaced creatures from being pushed inside walls or floors.
        /// </summary>
        public static void ResolveAllCollisions(IList<RWCreature> creatures)
        {
            if (creatures == null) return;
            for (int i = 0; i < creatures.Count; i++)
            {
                RWCreature a = creatures[i];
                if (a == null || a.consumed) continue;

                bool aDisplaced = false;
                for (int j = i + 1; j < creatures.Count; j++)
                {
                    RWCreature b = creatures[j];
                    if (b == null || b.consumed) continue;
                    if (a.ResolveCreatureCollision(b))
                    {
                        aDisplaced = true;
                        b.ResolvePostInteractionTerrain();
                    }
                }
                if (aDisplaced)
                    a.ResolvePostInteractionTerrain();
            }
        }
    }
}
