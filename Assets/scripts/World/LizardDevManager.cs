using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RainWorldReplica
{
    [System.Serializable]
    public struct LizardDevSpawnEntry
    {
        public LizardSpecies species;
        public Vector2Int tilePos;
        public bool enabled;
    }

    /// <summary>
    /// Standalone dev/testing manager for Slugcat + all Lizards in the 132x60 test gym.
    /// Includes slow-mo, pause, single-tick stepping, species/pack mouse spawning,
    /// camera zoom & focus cycling, invincible player mode, and Scene Gizmo physics debug.
    /// </summary>
    public class LizardDevManager : MonoBehaviour
    {
        [Header("Room Settings")]
        public LizardDevRoomSettings roomSettings = new LizardDevRoomSettings();

        [Header("Simulation Controls")]
        [Range(0.1f, 2.0f)] public float simulationSpeed = 1.0f;
        public float ticksPerSecond = 40f;
        public bool paused = false;

        [Header("Player & Props")]
        public bool spawnSlugcat = true;
        public bool invincibleSlugcat = true;
        public Vector2Int playerSpawnTile = new Vector2Int(6, 5);
        public int rockCount = 7;

        [Header("Lizard Spawns")]
        public List<LizardDevSpawnEntry> initialLizards = new List<LizardDevSpawnEntry>
        {
            // Zone 1: Green on sloped plateau
            new LizardDevSpawnEntry { species = LizardSpecies.Green, tilePos = new Vector2Int(24, 8), enabled = true },
            // Zone 2: Pink on pole forest
            new LizardDevSpawnEntry { species = LizardSpecies.Pink, tilePos = new Vector2Int(44, 11), enabled = true },
            // Zone 3: 4 Yellow Lizards spread across spacious pack arena
            new LizardDevSpawnEntry { species = LizardSpecies.Yellow, tilePos = new Vector2Int(57, 10), enabled = true },
            new LizardDevSpawnEntry { species = LizardSpecies.Yellow, tilePos = new Vector2Int(68, 10), enabled = true },
            new LizardDevSpawnEntry { species = LizardSpecies.Yellow, tilePos = new Vector2Int(79, 10), enabled = true },
            new LizardDevSpawnEntry { species = LizardSpecies.Yellow, tilePos = new Vector2Int(67, 24), enabled = true },
            // Zone 4: White inside camouflage mini-room
            new LizardDevSpawnEntry { species = LizardSpecies.White, tilePos = new Vector2Int(96, 12), enabled = true },
            // Zone 5: Cyan on leap shaft & perch
            new LizardDevSpawnEntry { species = LizardSpecies.Cyan, tilePos = new Vector2Int(105, 43), enabled = true },
            new LizardDevSpawnEntry { species = LizardSpecies.Cyan, tilePos = new Vector2Int(111, 27), enabled = true },
        };

        [Header("Debug & Camera")]
        public bool showHUD = true;
        public bool drawPhysicsGizmos = true;
        public float cameraOrthoSize = 400f;

        private RWRoom room;
        private SlugcatPlayer player;
        private SlugcatGraphics playerGfx;
        private readonly List<Lizard> lizards = new List<Lizard>();
        private readonly List<LizardGraphics> lizardGfxs = new List<LizardGraphics>();
        private readonly List<RWRock> rocks = new List<RWRock>();
        private readonly List<Transform> rockTrs = new List<Transform>();
        private readonly List<CreatureAudioEvent> audioScratch = new List<CreatureAudioEvent>();
        private readonly List<Object> ownedAssets = new List<Object>();

        private Sprite rockSprite;
        private Texture2D rockTex;
        private Camera cam;
        private Vector3 camBasePos;
        private float accumulator;
        private bool bufferedJump;
        private bool bufferedThrow;
        private int cameraFocusIndex = -1;
        private int nextLizardId;

        private float TickDuration => 1f / Mathf.Max(1f, ticksPerSecond);

        private void Start()
        {
            cam = Camera.main;
            if (cam == null)
            {
                GameObject camGo = new GameObject("MainCamera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = cameraOrthoSize;
            cam.nearClipPlane = -20f;
            cam.farClipPlane = 50f;
            cam.backgroundColor = new Color(0.11f, 0.13f, 0.16f, 1f);

            CreateRockSprite();
            RebuildRoomAndEntities();
        }

        private void OnDestroy()
        {
            ClearEntities();
            if (room != null) Destroy(room.gameObject);
            LizardDevRoomBuilder.CleanupAssets(ownedAssets);
            if (rockSprite != null) Destroy(rockSprite);
            if (rockTex != null) Destroy(rockTex);
            LizardGraphics.ReleaseSharedSprites();
        }

        [ContextMenu("Rebuild Dev Room")]
        public void RebuildRoomAndEntities()
        {
            ClearEntities();
            if (room != null) Destroy(room.gameObject);

            GameObject roomGo = new GameObject("LizardDevRoom");
            room = roomGo.AddComponent<RWRoom>();
            LizardDevRoomBuilder.Build(room, roomSettings, ownedAssets);

            Vector2 pSpawn = room.TileToWorldCenter(playerSpawnTile.x, playerSpawnTile.y);
            player = new SlugcatPlayer(room, pSpawn);
            if (spawnSlugcat)
            {
                GameObject pg = new GameObject("SlugcatGraphics");
                playerGfx = pg.AddComponent<SlugcatGraphics>();
                playerGfx.Init(player);
            }

            nextLizardId = 0;
            int spawnedYellowCount = 0;
            Vector2Int[] yellowPackTiles =
            {
                new Vector2Int(57, 10),
                new Vector2Int(68, 10),
                new Vector2Int(79, 10),
                new Vector2Int(67, 24)
            };
            bool[] yellowPackSpawned = new bool[yellowPackTiles.Length];
            for (int i = 0; i < initialLizards.Count; i++)
            {
                if (!initialLizards[i].enabled) continue;
                LizardDevSpawnEntry entry = initialLizards[i];
                if (entry.species == LizardSpecies.Yellow)
                {
                    // Ignore old serialized Yellow positions from the previous room layout.
                    if (entry.tilePos.x < 53 || entry.tilePos.x > 83) continue;
                    spawnedYellowCount++;

                    for (int packIndex = 0; packIndex < yellowPackTiles.Length; packIndex++)
                        if (entry.tilePos == yellowPackTiles[packIndex])
                            yellowPackSpawned[packIndex] = true;
                }
                SpawnLizard(entry.species, room.TileToWorldCenter(entry.tilePos.x, entry.tilePos.y));
            }

            // Older serialized manager components can retain pre-gym Yellow positions or omit the pack.
            // Fill to four pack members when an older serialized manager has fewer Yellow entries.
            for (int i = 0; i < yellowPackTiles.Length && spawnedYellowCount < 4; i++)
            {
                if (yellowPackSpawned[i]) continue;
                Vector2Int tile = yellowPackTiles[i];
                SpawnLizard(LizardSpecies.Yellow, room.TileToWorldCenter(tile.x, tile.y));
                spawnedYellowCount++;
            }

            // Older Inspector lists may still reference the former layout. Keep the updated
            // Green, Pink, White camouflage chamber, and Cyan leap locations populated.
            EnsureLizardAt(LizardSpecies.Green, new Vector2Int(24, 8));
            EnsureLizardAt(LizardSpecies.Pink, new Vector2Int(44, 11));
            EnsureLizardAt(LizardSpecies.White, new Vector2Int(96, 12));
            EnsureLizardAt(LizardSpecies.Cyan, new Vector2Int(105, 43));
            EnsureLizardAt(LizardSpecies.Cyan, new Vector2Int(111, 27));

            for (int i = 0; i < rockCount; i++)
            {
                int rx = i < 5 ? (4 + i * 2) : (36 + (i - 5) * 20);
                int ry = i < 5 ? 4 : 21;
                Vector2 rPos = room.TileToWorldCenter(Mathf.Clamp(rx, 3, room.width - 4), ry);
                RWRock rock = new RWRock(rPos);
                rocks.Add(rock);

                GameObject go = new GameObject("DevRock_" + i);
                go.transform.localScale = new Vector3(8.5f, 7.5f, 1f);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = rockSprite;
                sr.color = new Color(0.55f, 0.60f, 0.66f, 1f);
                sr.sortingOrder = 10;
                rockTrs.Add(go.transform);
            }

            // Start on the Slugcat at a closer scale; Tab cycles through the lizards.
            cameraFocusIndex = -1;
            if (cameraFocusIndex < 0 && !spawnSlugcat && lizards.Count > 0)
                cameraFocusIndex = 0;

            Vector2 initialFocus = GetCameraFocusWorldPos(1f);
            camBasePos = new Vector3(initialFocus.x, initialFocus.y + 30f, -10f);
            cam.transform.position = camBasePos;
            accumulator = 0f;
            bufferedJump = false;
            bufferedThrow = false;
        }

        private void ClearEntities()
        {
            for (int i = 0; i < lizards.Count; i++)
            {
                if (lizards[i] != null) lizards[i].Unregister();
                if (lizardGfxs[i] != null) Destroy(lizardGfxs[i].gameObject);
            }
            lizards.Clear();
            lizardGfxs.Clear();

            if (playerGfx != null) Destroy(playerGfx.gameObject);
            playerGfx = null;
            player = null;

            for (int i = 0; i < rockTrs.Count; i++)
                if (rockTrs[i] != null) Destroy(rockTrs[i].gameObject);
            rockTrs.Clear();
            rocks.Clear();
        }

        private void Update()
        {
            if (room == null || player == null) return;

            HandleDevHotkeys();

            if (WasPressed(Key.Space) || WasPressed(Key.Z) || WasPressed(Key.K))
                bufferedJump = true;
            if (WasPressed(Key.X) || WasPressed(Key.J) || WasPressed(Key.E))
                bufferedThrow = true;

            bool stepSingleTick = paused && WasPressed(Key.Period);
            if (!paused)
            {
                accumulator += Time.deltaTime * simulationSpeed;
                if (accumulator > 0.15f) accumulator = 0.15f;
                while (accumulator >= TickDuration)
                {
                    StepSimulationTick();
                    accumulator -= TickDuration;
                }
            }
            else if (stepSingleTick)
            {
                StepSimulationTick();
            }
        }

        private void StepSimulationTick()
        {
            if (spawnSlugcat)
            {
                if (bufferedThrow)
                {
                    player.HandleGrabOrThrow(rocks, null);
                    bufferedThrow = false;
                }

                if (invincibleSlugcat && player.alive && player.health < player.maxHealth)
                    player.Heal(player.maxHealth);

                player.UpdateTick(ReadPlayerInput(), bufferedJump);
                if (playerGfx != null) playerGfx.UpdateTick();
            }
            else
            {
                player.consumedByHazard = true;
            }

            StepRocks();

            bool anyHoldingPlayer = false;
            for (int i = 0; i < lizards.Count; i++)
            {
                Lizard liz = lizards[i];
                if (liz == null) continue;
                liz.UpdateTick(player, lizards, null, null);
                lizardGfxs[i].UpdateTick();
                if (liz.holdingPlayer) anyHoldingPlayer = true;

                if (liz.dustEventTrigger && playerGfx != null)
                {
                    playerGfx.SpawnExternalDust(liz.dustEventPos, new Vector2(-1.4f, 0.9f));
                    playerGfx.SpawnExternalDust(liz.dustEventPos, new Vector2(1.4f, 0.9f));
                }
            }
            player.grabbedByLizard = anyHoldingPlayer;

            ResolveCollisionsAndDrainAudio();
            bufferedJump = false;
        }

        private void StepRocks()
        {
            for (int i = 0; i < rocks.Count; i++)
            {
                RWRock r = rocks[i];
                if (r.throwCooldown > 0) r.throwCooldown--;
                if (r.hitCooldown > 0) r.hitCooldown--;
                if (r.carried) continue;

                float speedSq = r.chunk.vel.sqrMagnitude;
                r.chunk.Integrate(room.gravity);
                room.ApplyWaterBuoyancy(r.chunk, isRock: true);
                r.chunk.BeginTerrainResolve();
                r.chunk.ResolveTerrain(room, ignorePlatforms: false);

                bool wasTouching = r.chunk.lastContactPoint.x != 0 || r.chunk.lastContactPoint.y != 0;
                bool isTouching = r.chunk.contactPoint.x != 0 || r.chunk.contactPoint.y != 0;
                if (speedSq > 25f && isTouching && !wasTouching)
                {
                    r.chunk.vel *= 0.45f;
                    for (int l = 0; l < lizards.Count; l++) lizards[l].AlertSound(r.chunk.pos);
                }

                if (speedSq > 36f && r.hitCooldown == 0)
                {
                    for (int l = 0; l < lizards.Count; l++)
                    {
                        Lizard liz = lizards[l];
                        if (liz.consumed) continue;
                        if (liz.TryHitByRock(r, 0.35f, 22, 46, player))
                        {
                            r.hitCooldown = 7;
                            break;
                        }
                    }
                }
            }
        }

        private void ResolveCollisionsAndDrainAudio()
        {
            room.creatures.Clear();
            if (spawnSlugcat) room.creatures.Add(player);
            for (int i = 0; i < lizards.Count; i++) room.creatures.Add(lizards[i]);

            for (int i = 0; i < room.creatures.Count; i++) room.creatures[i].grabbedBy = null;
            for (int i = 0; i < lizards.Count; i++)
            {
                Lizard liz = lizards[i];
                if (liz.grabbedLizard != null)
                {
                    liz.grabbedBy = liz.grabbedLizard;
                    liz.grabbedLizard.grabbedBy = liz;
                }
                if (spawnSlugcat && (liz.grabbedChunk == player.Head || liz.grabbedChunk == player.Hips))
                {
                    liz.grabbedBy = player;
                    player.grabbedBy = liz;
                }
            }

            RWCreatureSimulation.ResolveAllCollisions(room.creatures);

            for (int i = 0; i < room.creatures.Count; i++)
            {
                RWCreature source = room.creatures[i];
                if (source == null) continue;
                audioScratch.Clear();
                source.DrainAudioEvents(audioScratch);
                for (int e = 0; e < audioScratch.Count; e++)
                {
                    CreatureAudioEvent ev = audioScratch[e];
                    if (ev.aiNoiseRadius <= 0f) continue;
                    for (int l = 0; l < lizards.Count; l++)
                    {
                        Lizard listener = lizards[l];
                        if (listener != source && Vector2.Distance(listener.Head.pos, ev.pos) <= ev.aiNoiseRadius)
                            listener.AlertSound(ev.pos);
                    }
                }
            }
        }

        private void LateUpdate()
        {
            if (room == null || player == null || cam == null) return;

            float timeStacker = paused ? 1f : Mathf.Clamp01(accumulator / TickDuration);
            if (spawnSlugcat && playerGfx != null) playerGfx.DrawSprites(timeStacker);
            for (int i = 0; i < lizardGfxs.Count; i++)
                if (lizardGfxs[i] != null) lizardGfxs[i].DrawSprites(timeStacker);

            for (int i = 0; i < rocks.Count && i < rockTrs.Count; i++)
            {
                Vector2 rp = Vector2.Lerp(rocks[i].chunk.lastPos, rocks[i].chunk.pos, timeStacker);
                rockTrs[i].position = new Vector3(rp.x, rp.y, -1.35f);
            }

            UpdateCamera(timeStacker);
        }

        private void UpdateCamera(float timeStacker)
        {
            cam.orthographicSize = cameraOrthoSize;
            Vector2 focusPos = GetCameraFocusWorldPos(timeStacker);

            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            float maxX = room.width * RWRoom.TileSize - halfW;
            float maxY = room.height * RWRoom.TileSize - halfH;

            Vector3 target = new Vector3(
                Mathf.Clamp(focusPos.x, halfW, Mathf.Max(halfW, maxX)),
                Mathf.Clamp(focusPos.y + 20f, halfH, Mathf.Max(halfH, maxY)),
                -10f);

            camBasePos = Vector3.Lerp(camBasePos, target, 1f - Mathf.Exp(-10f * Time.deltaTime));
            cam.transform.position = camBasePos;
        }

        private Vector2 GetCameraFocusWorldPos(float timeStacker)
        {
            if (cameraFocusIndex >= 0 && cameraFocusIndex < lizards.Count && lizards[cameraFocusIndex] != null && !lizards[cameraFocusIndex].consumed)
            {
                Lizard liz = lizards[cameraFocusIndex];
                return Vector2.Lerp(liz.Body.lastPos, liz.Body.pos, timeStacker);
            }
            if (spawnSlugcat)
                return Vector2.Lerp(player.Hips.lastPos, player.Hips.pos, timeStacker);
            return room.TileToWorldCenter(room.width / 2, room.height / 2);
        }

        private void HandleDevHotkeys()
        {
            if (WasPressed(Key.R)) { RebuildRoomAndEntities(); return; }
            if (WasPressed(Key.P)) paused = !paused;
            if (WasPressed(Key.G)) drawPhysicsGizmos = !drawPhysicsGizmos;
            if (WasPressed(Key.F1)) showHUD = !showHUD;

            if (IsPressed(Key.Equals) || IsPressed(Key.NumpadPlus))
                cameraOrthoSize = Mathf.Clamp(cameraOrthoSize - 180f * Time.deltaTime, 120f, 520f);
            if (IsPressed(Key.Minus) || IsPressed(Key.NumpadMinus))
                cameraOrthoSize = Mathf.Clamp(cameraOrthoSize + 180f * Time.deltaTime, 120f, 520f);

            if (WasPressed(Key.Tab))
            {
                if (lizards.Count == 0) cameraFocusIndex = -1;
                else cameraFocusIndex = (cameraFocusIndex + 2) % (lizards.Count + 1) - 1;
            }

            if (WasPressed(Key.C)) ClearOnlyLizards();
            if (WasPressed(Key.T)) DropTestAllLizards();

            if (WasPressed(Key.Digit1)) SpawnLizardAtMouse(LizardSpecies.Pink);
            if (WasPressed(Key.Digit2)) SpawnLizardAtMouse(LizardSpecies.Green);
            if (WasPressed(Key.Digit3)) SpawnLizardAtMouse(LizardSpecies.Yellow);
            if (WasPressed(Key.Digit4)) SpawnLizardAtMouse(LizardSpecies.Cyan);
            if (WasPressed(Key.Digit5)) SpawnLizardAtMouse(LizardSpecies.White);
            if (WasPressed(Key.Digit6)) SpawnLizardAtMouse(LizardSpecies.Blue);
            if (WasPressed(Key.Digit7)) SpawnYellowPackAtMouse();
        }

        private Vector2 GetMouseWorldClamped()
        {
            Vector2 pos = room.TileToWorldCenter(room.width / 2, room.height / 2);
            Mouse mouse = Mouse.current;
            if (mouse != null && cam != null)
            {
                Vector2 screenPos = mouse.position.ReadValue();
                Vector3 wp = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, 10f));
                pos = new Vector2(
                    Mathf.Clamp(wp.x, 3f * RWRoom.TileSize, (room.width - 3f) * RWRoom.TileSize),
                    Mathf.Clamp(wp.y, 4f * RWRoom.TileSize, (room.height - 4f) * RWRoom.TileSize));
            }
            return pos;
        }

        private void SpawnLizardAtMouse(LizardSpecies species)
        {
            SpawnLizard(species, GetMouseWorldClamped());
        }

        private void SpawnYellowPackAtMouse()
        {
            Vector2 center = GetMouseWorldClamped();
            SpawnLizard(LizardSpecies.Yellow, center + new Vector2(-30f, 0f));
            SpawnLizard(LizardSpecies.Yellow, center);
            SpawnLizard(LizardSpecies.Yellow, center + new Vector2(30f, 0f));
        }

        private void SpawnLizard(LizardSpecies species, Vector2 worldPos)
        {
            Lizard liz = Lizard.Create(room, worldPos, species, nextLizardId++);
            lizards.Add(liz);

            GameObject go = new GameObject("DevLizard_" + species + "_" + liz.lizardID);
            LizardGraphics lg = go.AddComponent<LizardGraphics>();
            lg.Init(liz);
            lizardGfxs.Add(lg);
        }

        private void EnsureLizardAt(LizardSpecies species, Vector2Int tilePos)
        {
            Vector2 target = room.TileToWorldCenter(tilePos.x, tilePos.y);
            for (int i = 0; i < lizards.Count; i++)
            {
                Lizard existing = lizards[i];
                if (existing != null && existing.species == species && !existing.consumed &&
                    Vector2.Distance(existing.Body.pos, target) < 48f)
                    return;
            }
            SpawnLizard(species, target);
        }

        private void ClearOnlyLizards()
        {
            for (int i = 0; i < lizards.Count; i++)
            {
                if (lizards[i] != null) lizards[i].Unregister();
                if (lizardGfxs[i] != null) Destroy(lizardGfxs[i].gameObject);
            }
            lizards.Clear();
            lizardGfxs.Clear();
            cameraFocusIndex = -1;
        }

        private void DropTestAllLizards()
        {
            for (int i = 0; i < lizards.Count; i++)
            {
                Lizard liz = lizards[i];
                if (liz == null || !liz.alive || liz.consumed) continue;
                Vector2 upImpulse = new Vector2(Random.Range(-3.5f, 3.5f), 11f);
                liz.Head.vel += upImpulse;
                liz.Body.vel += upImpulse;
                liz.Hips.vel += upImpulse;
            }
        }

        private void CreateRockSprite()
        {
            rockTex = new Texture2D(16, 16, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8f, 8f));
                    rockTex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((7.5f - d) * 1.2f)));
                }
            rockTex.Apply();
            rockSprite = Sprite.Create(rockTex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16);
        }

        private static PlayerInputPackage ReadPlayerInput()
        {
            int ix = 0, iy = 0;
            if (IsPressed(Key.LeftArrow) || IsPressed(Key.A)) ix -= 1;
            if (IsPressed(Key.RightArrow) || IsPressed(Key.D)) ix += 1;
            if (IsPressed(Key.DownArrow) || IsPressed(Key.S)) iy -= 1;
            if (IsPressed(Key.UpArrow) || IsPressed(Key.W)) iy += 1;
            return new PlayerInputPackage
            {
                x = ix,
                y = iy,
                jmp = IsPressed(Key.Space) || IsPressed(Key.Z) || IsPressed(Key.K)
            };
        }

        private static bool IsPressed(Key key) => Keyboard.current != null && Keyboard.current[key].isPressed;
        private static bool WasPressed(Key key) => Keyboard.current != null && Keyboard.current[key].wasPressedThisFrame;

        private void OnGUI()
        {
            if (!showHUD) return;

            string focusLabel = (cameraFocusIndex >= 0 && cameraFocusIndex < lizards.Count && lizards[cameraFocusIndex] != null)
                ? $"Lizard #{cameraFocusIndex} ({lizards[cameraFocusIndex].species})"
                : "Slugcat";

            int boxH = 118 + Mathf.Min(lizards.Count, 10) * 18;
            GUI.Box(new Rect(12, 12, 430, boxH), "LIZARD DEV SANDBOX (132x60)");
            GUI.Label(new Rect(22, 34, 410, 22), $"Focus [Tab]: {focusLabel} | Speed: {simulationSpeed:0.00}x {(paused ? "[PAUSED]" : "")} | Zoom [+/-]: {cameraOrthoSize:0}");
            GUI.Label(new Rect(22, 54, 410, 22), "Spawn @ Mouse [1:Pink 2:Green 3:Yellow 4:Cyan 5:White 6:Blue 7:YellowPack]");
            GUI.Label(new Rect(22, 74, 410, 22), "[P] Pause  [.] Step 1 Tick  [T] Toss Lizards  [C] Clear  [R] Reset");
            GUI.Label(new Rect(22, 94, 410, 22), "[G] Toggle Gizmos  [F1] Hide HUD");

            int y = 116;
            for (int i = 0; i < lizards.Count && i < 10; i++)
            {
                Lizard l = lizards[i];
                if (l == null) continue;
                string extra = l.species == LizardSpecies.Yellow && l.isPackAlpha ? " [ALPHA]" : "";
                GUI.Label(new Rect(22, y, 410, 20),
                    $"#{i} {l.species,-6}{extra} | {l.aiState,-11} | v={l.Body.vel.magnitude:0.0} | climb={l.isClimbingWall || l.isClimbingCeiling || l.isClimbingVertPole}");
                y += 18;
            }
        }

        private void OnDrawGizmos()
        {
            if (!drawPhysicsGizmos || lizards == null) return;

            for (int i = 0; i < lizards.Count; i++)
            {
                Lizard liz = lizards[i];
                if (liz == null || liz.consumed) continue;

                Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
                for (int c = 0; c < liz.bodyChunks.Length; c++)
                    Gizmos.DrawWireSphere(liz.bodyChunks[c].pos, liz.bodyChunks[c].rad);

                Gizmos.color = liz.jackknifing ? Color.magenta : Color.white;
                if (liz.connections != null)
                {
                    for (int k = 0; k < liz.connections.Length; k++)
                        Gizmos.DrawLine(liz.connections[k].chunkA.pos, liz.connections[k].chunkB.pos);
                }

                if (liz.limbs != null)
                {
                    for (int l = 0; l < liz.limbs.Length; l++)
                    {
                        LizardLimb limb = liz.limbs[l];
                        switch (limb.mode)
                        {
                            case LimbMode.Grip: Gizmos.color = Color.green; break;
                            case LimbMode.Reaching: Gizmos.color = Color.yellow; break;
                            case LimbMode.CatchingUp: Gizmos.color = Color.cyan; break;
                            default: Gizmos.color = Color.red; break;
                        }
                        Vector2 root = limb.isFront ? liz.Body.pos : liz.Hips.pos;
                        Gizmos.DrawLine(root, limb.pos);
                        Gizmos.DrawSphere(limb.gripPos, 1.3f);
                    }
                }

                Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.5f);
                Gizmos.DrawLine(liz.Head.pos, liz.targetGoal);
            }
        }
    }
}
