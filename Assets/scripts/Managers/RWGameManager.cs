using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RainWorldReplica
{
    public enum DemoLevel { ConnectedWorld }

    public class RWGameManager : MonoBehaviour
    {
        private const float TickDuration = 1f / 40f;
        private const float MapMaxWidth = 520f;
        private const float MapLeft = 12f;
        private const float MapTop = 12f;
        public AudioClip[] creatureAudioClips = new AudioClip[18];
        private AudioClip lizardHissClip;
        private AudioClip lizardBiteClip;
        private AudioClip leviathanJawWindupClip;
        private AudioClip leviathanJawBiteClip;
        private AudioClip waterSplashClip;

        private DemoLevel currentLevel = DemoLevel.ConnectedWorld;
        private RWRoom room;
        private Texture2D mapTexture;
        private SlugcatPlayer player;
        private SlugcatGraphics graphics;

        private FivePebbles fivePebbles;
        private readonly List<Lizard> lizards = new List<Lizard>();
        private readonly List<CreatureAudioEvent> audioEvents = new List<CreatureAudioEvent>();
        private readonly List<CreatureAudioEvent> creatureAudioScratch = new List<CreatureAudioEvent>();
        public IList<CreatureAudioEvent> RecentAudioEvents => audioEvents;
        private readonly List<LizardGraphics> lizardGraphicsList = new List<LizardGraphics>();
        private Vector2[] lizardSpawns;
        private LizardSpecies[] lizardSpeciesList;

        private DaddyLongLegs dll;
        private DaddyLongLegsGraphics dllGraphics;
        private Leviathan leviathan;
        private LeviathanGraphics leviathanGraphics;
        private Vulture vulture;
        private VultureGraphics vultureGraphics;
        private readonly List<PolePlant> polePlants = new List<PolePlant>();
        private readonly List<PolePlantGraphics> polePlantGraphics = new List<PolePlantGraphics>();

        private List<RWRock> rocks = new List<RWRock>();
        private List<Transform> rockTransforms = new List<Transform>();
        private Vector2[] rockSpawns;
        private Sprite sharedRockSprite;

        private Camera cam;
        private AudioSource sceneAudioSource;
        private float accumulator;
        private bool bufferedJumpPress;
        private bool bufferedThrowPress;
        private float shakeIntensity;
        private bool wasHoldingPlayer;
        private Vector3 camBasePos;
        private bool gameOver;
        private string gameOverReason;

        private Vector2 playerSpawn;
        private Vector2 dllSpawn;
        private Vector2 leviathanSpawn;
        private Vector2 vultureSpawn;

        private void Start()
        {
            sceneAudioSource = GetComponent<AudioSource>();
            if (sceneAudioSource == null) sceneAudioSource = gameObject.AddComponent<AudioSource>();
            sceneAudioSource.spatialBlend = 1f;
            sceneAudioSource.minDistance = 20f;
            sceneAudioSource.maxDistance = 1100f;
            LoadGeneratedCreatureAudio();

            cam = Camera.main;
            if (cam == null)
            {
                GameObject camGO = new GameObject("MainCamera");
                camGO.tag = "MainCamera";
                cam = camGO.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = 250f;
            cam.nearClipPlane = -20f;
            cam.farClipPlane = 50f;
            cam.backgroundColor = new Color(0.05f, 0.08f, 0.11f, 1f);

            CreateSharedRockSprite();
            LoadLevel(DemoLevel.ConnectedWorld);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < lizards.Count; i++)
                lizards[i].Unregister();

            ReleaseMapTexture();
            if (sharedRockSprite != null)
            {
                if (sharedRockSprite.texture != null) Destroy(sharedRockSprite.texture);
                Destroy(sharedRockSprite);
            }
            LizardGraphics.ReleaseSharedSprites();
        }

        private void CreateSharedRockSprite()
        {
            Texture2D tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8f, 8f));
                    tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((7.5f - d) * 1.2f)));
                }
            tex.Apply();
            sharedRockSprite = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16);
        }

        private void LoadLevel(DemoLevel level)
        {
            currentLevel = level;
            bool keepGlow = player != null && player.hasNeuronGlow;

            ReleaseMapTexture();
            if (room != null) Destroy(room.gameObject);
            if (graphics != null) Destroy(graphics.gameObject);
            if (fivePebbles != null) { Destroy(fivePebbles.gameObject); fivePebbles = null; }

            for (int i = 0; i < lizardGraphicsList.Count; i++)
            {
                if (lizardGraphicsList[i] != null) Destroy(lizardGraphicsList[i].gameObject);
                lizards[i].Unregister();
            }
            lizards.Clear();
            lizardGraphicsList.Clear();

            if (dllGraphics != null) { Destroy(dllGraphics.gameObject); dllGraphics = null; }
            dll = null;
            if (leviathanGraphics != null) { Destroy(leviathanGraphics.gameObject); leviathanGraphics = null; }
            leviathan = null;
            if (vultureGraphics != null) { Destroy(vultureGraphics.gameObject); vultureGraphics = null; }
            vulture = null;
            for (int i = 0; i < polePlantGraphics.Count; i++)
                if (polePlantGraphics[i] != null) Destroy(polePlantGraphics[i].gameObject);
            polePlantGraphics.Clear();
            polePlants.Clear();

            for (int i = 0; i < rockTransforms.Count; i++)
                if (rockTransforms[i] != null) Destroy(rockTransforms[i].gameObject);
            rocks.Clear();
            rockTransforms.Clear();

            GameObject roomGO = new GameObject("ConnectedWorld_Room");
            room = roomGO.AddComponent<RWRoom>();
            room.BuildConnectedWorld();
            CreateMapTexture();

            playerSpawn = room.TestMapPlayerSpawn;
            dllSpawn = room.SourceTileToWorldCenter(133, 24);
            leviathanSpawn = room.useLizardTestMap
                ? room.SourceTileToWorldCenter(162, 4)
                : room.SourceTileToWorldCenter(126, 7);
            vultureSpawn = new Vector2(2500f * RWRoom.WorldScale, room.height * RWRoom.TileSize + 90f * RWRoom.WorldScale);

            player = new SlugcatPlayer(room, playerSpawn);
            player.hasNeuronGlow = keepGlow;
            GameObject gfxGO = new GameObject("SlugcatGraphics");
            graphics = gfxGO.AddComponent<SlugcatGraphics>();
            graphics.Init(player);

            GameObject fivePebblesGO = new GameObject("FivePebbles");
            fivePebbles = fivePebblesGO.AddComponent<FivePebbles>();
            fivePebbles.Init(room, room.SourceTileToWorldCenter(36, 24) + new Vector2(0f, 8f * RWRoom.WorldScale));

            leviathan = new Leviathan(room, leviathanSpawn);
            GameObject leviathanGO = new GameObject("LeviathanGraphics");
            leviathanGraphics = leviathanGO.AddComponent<LeviathanGraphics>();
            leviathanGraphics.Init(leviathan);

            dll = new DaddyLongLegs(room, dllSpawn);
            GameObject dllGO = new GameObject("DaddyLongLegsGraphics");
            dllGraphics = dllGO.AddComponent<DaddyLongLegsGraphics>();
            dllGraphics.Init(dll);

            vulture = new Vulture(room, vultureSpawn);
            GameObject vultureGO = new GameObject("VultureGraphics");
            vultureGraphics = vultureGO.AddComponent<VultureGraphics>();
            vultureGraphics.Init(vulture);

            PolePlant[] plants =
                room.useLizardTestMap
                    ? new[]
                    {
                        new PolePlant(room, room.SourceTileToWorldCenter(108, 26) - new Vector2(0f, 10f * RWRoom.WorldScale), 100f),
                        new PolePlant(room, room.SourceTileToWorldCenter(132, 32) - new Vector2(0f, 10f * RWRoom.WorldScale),
                            16f * RWRoom.WorldScale * RWRoom.TileSize, 32)
                    }
                    : new[]
                    {
                        new PolePlant(room, room.SourceTileToWorldCenter(108, 26) - new Vector2(0f, 10f * RWRoom.WorldScale), 100f),
                        new PolePlant(room, room.SourceTileToWorldCenter(158, 26) - new Vector2(0f, 10f * RWRoom.WorldScale), 100f)
                    };
            for (int i = 0; i < plants.Length; i++)
            {
                polePlants.Add(plants[i]);
                GameObject plantGO = new GameObject("PolePlantGraphics_" + i);
                PolePlantGraphics pg = plantGO.AddComponent<PolePlantGraphics>();
                pg.Init(plants[i]);
                polePlantGraphics.Add(pg);
            }

            if (room.useLizardTestMap)
            {
                LizardTestSpawn[] testSpawns = room.GetLizardTestSpawns();
                lizardSpawns = new Vector2[testSpawns.Length];
                lizardSpeciesList = new LizardSpecies[testSpawns.Length];
                for (int i = 0; i < testSpawns.Length; i++)
                {
                    lizardSpawns[i] = testSpawns[i].worldPos;
                    lizardSpeciesList[i] = testSpawns[i].species;
                }

                rockSpawns = new[]
                {
                    room.SourceTileToWorldCenter(8, 21),
                    room.SourceTileToWorldCenter(32, 25),
                    room.SourceTileToWorldCenter(60, 18),
                    room.SourceTileToWorldCenter(88, 39),
                    room.SourceTileToWorldCenter(122, 39),
                    room.SourceTileToWorldCenter(144, 26),
                    room.SourceTileToWorldCenter(176, 26),
                    room.SourceTileToWorldCenter(22, 30),
                    room.SourceTileToWorldCenter(50, 30)
                };
            }
            else
            {
                lizardSpawns = new[]
                {
                    room.SourceTileToWorldCenter(62, 18),
                    room.SourceTileToWorldCenter(90, 39),
                    room.SourceTileToWorldCenter(126, 39),
                    room.SourceTileToWorldCenter(140, 39),
                    room.SourceTileToWorldCenter(176, 39),
                    room.SourceTileToWorldCenter(212, 26),
                    room.SourceTileToWorldCenter(230, 27),
                    room.SourceTileToWorldCenter(218, 28)
                };
                lizardSpeciesList = new[]
                {
                    LizardSpecies.Green,
                    LizardSpecies.Yellow,
                    LizardSpecies.Yellow,
                    LizardSpecies.White,
                    LizardSpecies.Cyan,
                    LizardSpecies.Cyan,
                    LizardSpecies.Red,
                    LizardSpecies.Yellow
                };
                rockSpawns = new[]
                {
                    room.SourceTileToWorldCenter(8, 21),
                    room.SourceTileToWorldCenter(32, 25),
                    room.SourceTileToWorldCenter(60, 18),
                    room.SourceTileToWorldCenter(88, 39),
                    room.SourceTileToWorldCenter(122, 39),
                    room.SourceTileToWorldCenter(144, 39),
                    room.SourceTileToWorldCenter(176, 39),
                    room.SourceTileToWorldCenter(210, 26),
                    room.SourceTileToWorldCenter(230, 27)
                };
            }

            for (int i = 0; i < lizardSpawns.Length; i++)
            {
                Lizard liz = Lizard.Create(room, lizardSpawns[i], lizardSpeciesList[i], i);
                lizards.Add(liz);

                GameObject lizGO = new GameObject("LizardGraphics_" + i);
                LizardGraphics lg = lizGO.AddComponent<LizardGraphics>();
                lg.Init(liz);
                lizardGraphicsList.Add(lg);
            }

            CreateRocks();
            camBasePos = new Vector3(playerSpawn.x + 80f, playerSpawn.y + 40f, -10f);
            cam.transform.position = camBasePos;
            accumulator = 0f;
            bufferedJumpPress = false;
            bufferedThrowPress = false;
            shakeIntensity = 0f;
            wasHoldingPlayer = false;
        }

        private void CreateRocks()
        {
            for (int i = 0; i < rockSpawns.Length; i++)
            {
                RWRock r = new RWRock(rockSpawns[i]);
                rocks.Add(r);

                GameObject go = new GameObject("Rock" + i);
                go.transform.localScale = new Vector3(8.5f, 7.5f, 1f);
                SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sharedRockSprite;
                sr.color = new Color(0.36f, 0.40f, 0.45f, 1f);
                sr.sortingOrder = 10;
                rockTransforms.Add(go.transform);
            }
        }

        private void Update()
        {
            if (WasKeyPressedThisFrame(Key.Space) || WasKeyPressedThisFrame(Key.Z) || WasKeyPressedThisFrame(Key.K))
                bufferedJumpPress = true;
            if (WasKeyPressedThisFrame(Key.X) || WasKeyPressedThisFrame(Key.J) || WasKeyPressedThisFrame(Key.E))
                bufferedThrowPress = true;

            if (WasKeyPressedThisFrame(Key.R))
            {
                if (player != null) ResetScene();
                return;
            }
            // Start creates the procedural room and player; skip frame callbacks until both exist.
            if (gameOver || player == null || graphics == null || room == null) return;

            if (fivePebbles != null && fivePebbles.heldNeuron != null && WasKeyPressedThisFrame(Key.F))
            {
                if (fivePebbles.TryEatHeldNeuron(player))
                    shakeIntensity = Mathf.Max(shakeIntensity, 3.0f);
            }

            accumulator += Time.deltaTime;
            if (accumulator > 0.15f) accumulator = 0.15f;

            while (accumulator >= TickDuration)
            {
                if (bufferedThrowPress)
                {
                    if (fivePebbles == null || !fivePebbles.TryGrabOrReleaseNeuron(player))
                        player.HandleGrabOrThrow(rocks, vulture != null ? vulture.droppedMask : null);
                    bufferedThrowPress = false;
                }

                UpdateThreatAwareness();

                PlayerInputPackage input = ReadInput();
                player.UpdateTick(input, bufferedJumpPress);
                graphics.UpdateTick();

                if (vulture != null && vulture.droppedMask != null &&
                    vulture.droppedMask.activeInWorld && !vulture.droppedMask.carried)
                {
                    vulture.droppedMask.chunk.Integrate(room.gravity, 0.98f);
                    room.ApplyWaterBuoyancy(vulture.droppedMask.chunk, isRock: true);
                    vulture.droppedMask.chunk.BeginTerrainResolve();
                    vulture.droppedMask.chunk.ResolveTerrain(room, false);
                }

                if (fivePebbles != null)
                    fivePebbles.UpdateTick(player, room);
                if (leviathan != null)
                {
                    leviathan.UpdateTick(player, lizards, vulture, dll);
                    if (leviathanGraphics != null) leviathanGraphics.UpdateTick();
                }
                if (vulture != null)
                {
                    vulture.UpdateTick(player, lizards, leviathan, dll);
                    if (vultureGraphics != null) vultureGraphics.UpdateTick();
                }

                bool anyPolePlantHolding = false;
                for (int i = 0; i < polePlants.Count; i++)
                {
                    polePlants[i].UpdateTick(player, lizards);
                    if (polePlants[i].state == PolePlantState.Grabbing && polePlants[i].grabbedChunk != null &&
                        (polePlants[i].grabbedChunk == player.Head || polePlants[i].grabbedChunk == player.Hips))
                    {
                        anyPolePlantHolding = true;
                    }
                }
                player.grabbedByPolePlant = anyPolePlantHolding;

                UpdateRocksTick();

                bool anyLizardHoldingPlayer = false;
                for (int i = 0; i < lizards.Count; i++)
                {
                    Lizard liz = lizards[i];
                    liz.UpdateTick(player, lizards, dll, vulture);
                    lizardGraphicsList[i].UpdateTick();
                    if (liz.holdingPlayer) anyLizardHoldingPlayer = true;
                    if (liz.dustEventTrigger)
                    {
                        graphics.SpawnExternalDust(liz.dustEventPos, new Vector2(-1.4f, 0.9f));
                        graphics.SpawnExternalDust(liz.dustEventPos, new Vector2(1.4f, 0.9f));
                        shakeIntensity = Mathf.Max(shakeIntensity, 2.0f);
                    }
                }
                player.grabbedByLizard = anyLizardHoldingPlayer;

                if (dll != null)
                {
                    dll.UpdateTick(player, lizards, vulture);
                    dllGraphics.UpdateTick();
                }

                ResolveCreatureInteractionsAndDrainAudio();
                UpdateGameOverState();

                bool holdingNow = player.grabbedByLizard || player.grabbedByDLL ||
                                  player.grabbedByVulture || player.grabbedByPolePlant ||
                                  player.consumedByHazard;
                if (holdingNow && !wasHoldingPlayer)
                    shakeIntensity = Mathf.Max(shakeIntensity, 5.2f);
                wasHoldingPlayer = holdingNow;

                bufferedJumpPress = false;
                accumulator -= TickDuration;
                if (gameOver) break;
            }

            shakeIntensity = Mathf.Max(0f, shakeIntensity - Time.deltaTime * 18f);
        }

        private void ResolveCreatureInteractionsAndDrainAudio()
        {
            room.creatures.Clear();
            if (player != null) room.creatures.Add(player);
            if (vulture != null) room.creatures.Add(vulture);
            if (leviathan != null) room.creatures.Add(leviathan);
            if (dll != null) room.creatures.Add(dll);
            for (int i = 0; i < lizards.Count; i++) room.creatures.Add(lizards[i]);
            for (int i = 0; i < polePlants.Count; i++) room.creatures.Add(polePlants[i]);

            for (int i = 0; i < room.creatures.Count; i++) room.creatures[i].grabbedBy = null;
            for (int i = 0; i < lizards.Count; i++)
            {
                Lizard lizard = lizards[i];
                if (lizard.grabbedLizard != null)
                {
                    lizard.grabbedBy = lizard.grabbedLizard;
                    lizard.grabbedLizard.grabbedBy = lizard;
                }
                if (lizard.grabbedChunk == player.Head || lizard.grabbedChunk == player.Hips)
                {
                    lizard.grabbedBy = player;
                    player.grabbedBy = lizard;
                }
            }
            if (vulture != null && vulture.grabbedChunk != null)
            {
                if (vulture.grabbedLizard != null)
                {
                    vulture.grabbedBy = vulture.grabbedLizard;
                    vulture.grabbedLizard.grabbedBy = vulture;
                }
                else if (vulture.grabbedChunk == player.Head || vulture.grabbedChunk == player.Hips)
                {
                    vulture.grabbedBy = player;
                    player.grabbedBy = vulture;
                }
            }
            if (dll != null && dll.holdingPlayer)
            {
                dll.grabbedBy = player;
                player.grabbedBy = dll;
            }
            if (player.consumedByHazard)
            {
                if (leviathan != null && leviathan.consumedPlayer)
                {
                    leviathan.grabbedBy = player;
                    player.grabbedBy = leviathan;
                }
                else if (vulture != null && vulture.consumedPlayer)
                {
                    vulture.grabbedBy = player;
                    player.grabbedBy = vulture;
                }
                else if (dll != null && dll.consumedPlayer)
                {
                    dll.grabbedBy = player;
                    player.grabbedBy = dll;
                }
                else
                {
                    for (int i = 0; i < polePlants.Count; i++)
                    {
                        if (!polePlants[i].consumedPlayer) continue;
                        polePlants[i].grabbedBy = player;
                        player.grabbedBy = polePlants[i];
                        break;
                    }
                }
            }
            if (dll != null)
            {
                for (int t = 0; t < dll.tentacles.Length; t++)
                {
                    DLLTentacle tentacle = dll.tentacles[t];
                    if (tentacle.grabbedLizard != null)
                    {
                        dll.grabbedBy = tentacle.grabbedLizard;
                        tentacle.grabbedLizard.grabbedBy = dll;
                    }
                    else if (tentacle.grabbedVulture != null)
                    {
                        dll.grabbedBy = tentacle.grabbedVulture;
                        tentacle.grabbedVulture.grabbedBy = dll;
                    }
                }
            }
            for (int i = 0; i < polePlants.Count; i++)
            {
                PolePlant plant = polePlants[i];
                if (plant.grabbedLizard != null)
                {
                    plant.grabbedBy = plant.grabbedLizard;
                    plant.grabbedLizard.grabbedBy = plant;
                }
                else if (plant.grabbedChunk == player.Head || plant.grabbedChunk == player.Hips)
                {
                    plant.grabbedBy = player;
                    player.grabbedBy = plant;
                }
            }

            for (int i = 0; i < room.creatures.Count; i++)
            {
                RWCreature creature = room.creatures[i];
                if (creature != null && !creature.alive && !creature.consumed && creature.corpseDecayTimer > 3600)
                    creature.Consume();
            }

            RWCreatureSimulation.ResolveAllCollisions(room.creatures);

            audioEvents.Clear();
            for (int i = 0; i < room.creatures.Count; i++)
            {
                RWCreature source = room.creatures[i];
                if (source == null) continue;
                creatureAudioScratch.Clear();
                source.DrainAudioEvents(creatureAudioScratch);
                for (int e = 0; e < creatureAudioScratch.Count; e++)
                {
                    CreatureAudioEvent audioEvent = creatureAudioScratch[e];
                    audioEvents.Add(audioEvent);
                    AudioClip clip = ResolveCreatureAudioClip(source, audioEvent.type);
                    if (sceneAudioSource != null && clip != null)
                    {
                        sceneAudioSource.transform.position = audioEvent.pos;
                        sceneAudioSource.pitch = audioEvent.pitch;
                        sceneAudioSource.PlayOneShot(clip, audioEvent.volume);
                    }
                    if (audioEvent.aiNoiseRadius <= 0f) continue;
                    if (dll != null && source != dll &&
                        Vector2.Distance(dll.MainCore.pos, audioEvent.pos) <= audioEvent.aiNoiseRadius)
                        dll.HearSound(audioEvent.pos, audioEvent.aiNoiseStrength);
                    for (int l = 0; l < lizards.Count; l++)
                    {
                        Lizard listener = lizards[l];
                        if (listener != source && Vector2.Distance(listener.Head.pos, audioEvent.pos) <= audioEvent.aiNoiseRadius)
                            listener.AlertSound(audioEvent.pos);
                    }
                }
            }
        }

        /// <summary>
        /// Loads the generated clips from Unity's Resources folder so this prototype can use
        /// its creature sounds without requiring manual inspector assignments in the scene.
        /// </summary>
        private void LoadGeneratedCreatureAudio()
        {
            lizardHissClip = Resources.Load<AudioClip>("CreatureAudio/LizardHiss");
            lizardBiteClip = Resources.Load<AudioClip>("CreatureAudio/LizardBite");
            leviathanJawWindupClip = Resources.Load<AudioClip>("CreatureAudio/LeviathanJawWindup");
            leviathanJawBiteClip = Resources.Load<AudioClip>("CreatureAudio/LeviathanJawBite");
            waterSplashClip = Resources.Load<AudioClip>("CreatureAudio/WaterSplash");
        }

        /// <summary>
        /// Chooses the species-specific generated effect for recognizable creature actions,
        /// then falls back to the original event-indexed inspector clips for all other events.
        /// </summary>
        private AudioClip ResolveCreatureAudioClip(RWCreature source, CreatureAudioType type)
        {
            if (type == CreatureAudioType.Splash && waterSplashClip != null)
                return waterSplashClip;

            if (source is Leviathan)
            {
                if (type == CreatureAudioType.BiteSnap && leviathanJawBiteClip != null)
                    return leviathanJawBiteClip;
                if (type == CreatureAudioType.BiteWindup && leviathanJawWindupClip != null)
                    return leviathanJawWindupClip;
            }
            else if (source is Lizard)
            {
                if (type == CreatureAudioType.Hiss && lizardHissClip != null)
                    return lizardHissClip;
                if ((type == CreatureAudioType.BiteSnap || type == CreatureAudioType.BiteHit) && lizardBiteClip != null)
                    return lizardBiteClip;
            }

            int clipIndex = (int)type;
            if (creatureAudioClips != null && clipIndex >= 0 && clipIndex < creatureAudioClips.Length)
                return creatureAudioClips[clipIndex];
            return null;
        }

        private void UpdateThreatAwareness()
        {
            if (player == null || player.Head == null) return;

            float targetAlert = 0f;
            if (dll != null && dll.MainCore != null && dll.deafTimer == 0 &&
                (dll.aiState == DLLAIState.Hunt || dll.aiState == DLLAIState.Investigate))
            {
                float d = Vector2.Distance(player.Head.pos, dll.MainCore.pos);
                targetAlert = Mathf.Max(targetAlert, Mathf.Clamp01(1f - d / 320f));
            }
            for (int i = 0; i < lizards.Count; i++)
            {
                Lizard liz = lizards[i];
                if (liz == null || liz.consumed || liz.stunTimer > 0 || liz.Head == null) continue;
                if (liz.aiState == LizardAIState.Hunt || liz.aiState == LizardAIState.BiteWindup || liz.aiState == LizardAIState.Lunge)
                {
                    float d = Vector2.Distance(player.Head.pos, liz.Head.pos);
                    targetAlert = Mathf.Max(targetAlert, Mathf.Clamp01(1f - d / 260f));
                }
            }
            player.threatAlert = Mathf.Lerp(player.threatAlert, targetAlert, 0.25f);
        }

        private PlayerInputPackage ReadInput()
        {
            int ix = 0, iy = 0;
            if (IsKeyPressed(Key.LeftArrow) || IsKeyPressed(Key.A)) ix -= 1;
            if (IsKeyPressed(Key.RightArrow) || IsKeyPressed(Key.D)) ix += 1;
            if (IsKeyPressed(Key.DownArrow) || IsKeyPressed(Key.S)) iy -= 1;
            if (IsKeyPressed(Key.UpArrow) || IsKeyPressed(Key.W)) iy += 1;

            return new PlayerInputPackage
            {
                x = ix,
                y = iy,
                jmp = IsKeyPressed(Key.Space) || IsKeyPressed(Key.Z) || IsKeyPressed(Key.K)
            };
        }

        /// <summary>Reads a held key through the installed Input System keyboard device.</summary>
        private static bool IsKeyPressed(Key key)
        {
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard[key].isPressed;
        }

        /// <summary>Reads a one-frame key press through the installed Input System keyboard device.</summary>
        private static bool WasKeyPressedThisFrame(Key key)
        {
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && keyboard[key].wasPressedThisFrame;
        }

        private void OnGUI()
        {
            DrawRoomMap();

            if (gameOver)
            {
                float panelWidth = Mathf.Min(560f, Screen.width - 32f);
                Rect gameOverPanel = new Rect((Screen.width - panelWidth) * 0.5f,
                    Screen.height * 0.5f - 74f, panelWidth, 148f);
                GUI.Box(gameOverPanel, "");
                GUI.Label(new Rect(gameOverPanel.x + 18f, gameOverPanel.y + 18f,
                    panelWidth - 36f, 32f), "GAME OVER");
                GUI.Label(new Rect(gameOverPanel.x + 18f, gameOverPanel.y + 54f,
                    panelWidth - 36f, 48f), gameOverReason);
                GUI.Label(new Rect(gameOverPanel.x + 18f, gameOverPanel.y + 108f,
                    panelWidth - 36f, 26f), "Press R to try again");
            }

            if (fivePebbles != null && !string.IsNullOrEmpty(fivePebbles.currentDialogue))
            {
                GUI.Box(new Rect(Screen.width * 0.5f - 260f, Screen.height - 76f, 520f, 44f), "");
                GUI.Label(new Rect(Screen.width * 0.5f - 245f, Screen.height - 64f, 490f, 26f), fivePebbles.currentDialogue);
            }
        }

        /// <summary>
        /// Freezes the simulation after the slugcat dies and remembers the attacker or hazard
        /// responsible so the game-over panel can explain the cause of death.
        /// </summary>
        private void UpdateGameOverState()
        {
            if (gameOver || (player.alive && !player.consumedByHazard)) return;

            gameOver = true;
            if (player.lastAttacker is Lizard lizard)
            {
                string speciesName = lizard.species == LizardSpecies.Pink ? "Purple" : lizard.species.ToString();
                gameOverReason = "The slugcat died from a " + speciesName + " Lizard bite.";
            }
            else if (player.consumedByHazard && leviathan != null && leviathan.consumedPlayer)
                gameOverReason = "The slugcat was swallowed by the Leviathan.";
            else if (player.consumedByHazard && vulture != null && vulture.consumedPlayer)
                gameOverReason = "The slugcat was carried off by the Vulture.";
            else if (player.consumedByHazard && dll != null && dll.consumedPlayer)
                gameOverReason = "The slugcat was consumed by the Daddy Long Legs.";
            else if (player.consumedByHazard)
                gameOverReason = "The slugcat was eaten by a Pole Plant.";
            else if (player.lastAttacker != null)
                gameOverReason = "The slugcat died from an attack by " + player.lastAttacker.GetType().Name + ".";
            else
                gameOverReason = "The slugcat succumbed to its injuries.";
        }

        private void CreateMapTexture()
        {
            mapTexture = new Texture2D(room.width, room.height, TextureFormat.RGBA32, false)
            {
                name = "RoomMap",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            for (int x = 0; x < room.width; x++)
            {
                for (int y = 0; y < room.height; y++)
                {
                    Tile tile = room.GetTile(x, y);
                    Color color;
                    switch (tile.type)
                    {
                        case TileType.Solid:
                            color = new Color(0.72f, 0.58f, 0.48f);
                            break;
                        case TileType.Platform:
                            color = new Color(0.96f, 0.73f, 0.34f);
                            break;
                        case TileType.SlopeUpRight:
                        case TileType.SlopeUpLeft:
                            color = new Color(0.88f, 0.38f, 0.31f);
                            break;
                        default:
                            color = tile.verticalPole || tile.horizontalPole
                                ? new Color(0.24f, 0.77f, 0.72f)
                                : new Color(0.045f, 0.065f, 0.085f);
                            break;
                    }

                    mapTexture.SetPixel(x, y, color);
                }
            }

            mapTexture.Apply();
        }

        private void ReleaseMapTexture()
        {
            if (mapTexture == null) return;
            Destroy(mapTexture);
            mapTexture = null;
        }

        private void DrawRoomMap()
        {
            if (room == null || mapTexture == null || room.width <= 0 || room.height <= 0) return;

            float mapWidth = Mathf.Min(MapMaxWidth, Screen.width - MapLeft * 2f);
            float mapHeight = mapWidth * room.height / room.width;
            Rect panelRect = new Rect(MapLeft, MapTop, mapWidth + 16f, mapHeight + 34f);
            Rect mapRect = new Rect(panelRect.x + 8f, panelRect.y + 22f, mapWidth, mapHeight);
            GUI.Box(panelRect, "ROOM MAP");
            GUI.DrawTexture(mapRect, mapTexture, ScaleMode.StretchToFill, false);

            Vector2Int playerTile = room.WorldToTile(player.Hips.pos);
            float markerX = mapRect.x + (Mathf.Clamp(playerTile.x, 0, room.width - 1) + 0.5f) * mapRect.width / room.width;
            float markerY = mapRect.y + (room.height - 0.5f - Mathf.Clamp(playerTile.y, 0, room.height - 1)) * mapRect.height / room.height;
            Color previousColor = GUI.color;
            GUI.color = new Color(1f, 0.95f, 0.55f);
            GUI.DrawTexture(new Rect(markerX - 3f, markerY - 3f, 6f, 6f), Texture2D.whiteTexture);
            GUI.color = previousColor;
        }

        private void UpdateRocksTick()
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
                    graphics.SpawnExternalDust(r.chunk.pos, new Vector2(0f, 1.0f));
                    for (int l = 0; l < lizards.Count; l++) lizards[l].AlertSound(r.chunk.pos);
                    if (dll != null) dll.HearSound(r.chunk.pos, 1.15f);
                }

                if (speedSq > 36f && r.hitCooldown == 0)
                {
                    bool hitSomething = false;
                    if (player != null && player.TryHitByRock(r, 0.12f, 10, 16))
                    {
                        r.hitCooldown = 7;
                        shakeIntensity = Mathf.Max(shakeIntensity, 2.5f);
                        hitSomething = true;
                    }
                    for (int l = 0; l < lizards.Count && !hitSomething; l++)
                    {
                        Lizard liz = lizards[l];
                        if (liz.consumed) continue;
                        for (int c = 0; c < 3; c++)
                        {
                            Vector2 closest = ClosestPointOnSegment(r.chunk.lastPos, r.chunk.pos, liz.bodyChunks[c].pos);
                            if (Vector2.Distance(closest, liz.bodyChunks[c].pos) < liz.bodyChunks[c].rad + r.chunk.rad)
                            {
                                r.chunk.pos = closest;
                                liz.HitByRock(r);
                                r.hitCooldown = 7;
                                shakeIntensity = Mathf.Max(shakeIntensity, liz.lastHitWasArmor ? 2.8f : 4.2f);
                                graphics.SpawnExternalDust(closest, new Vector2(-Mathf.Sign(r.chunk.vel.x) * 1.5f, 1.5f));
                                if (dll != null) dll.HearSound(closest, 1.0f);
                                hitSomething = true;
                                break;
                            }
                        }
                    }

                    if (!hitSomething && vulture != null && vulture.HitByRock(r))
                    {
                        r.hitCooldown = 8;
                        shakeIntensity = Mathf.Max(shakeIntensity, 3.6f);
                        graphics.SpawnExternalDust(r.chunk.pos, new Vector2(0f, 1.5f));
                        hitSomething = true;
                    }

                    if (!hitSomething && leviathan != null && leviathan.HitByRock(r))
                    {
                        r.hitCooldown = 8;
                        shakeIntensity = Mathf.Max(shakeIntensity, 2.6f);
                        graphics.SpawnExternalDust(r.chunk.pos, new Vector2(0f, 1.5f));
                        hitSomething = true;
                    }

                    for (int p = 0; p < polePlants.Count && !hitSomething; p++)
                    {
                        if (polePlants[p].HitByRock(r))
                        {
                            r.hitCooldown = 8;
                            shakeIntensity = Mathf.Max(shakeIntensity, 3.0f);
                            graphics.SpawnExternalDust(r.chunk.pos, new Vector2(0f, 1.5f));
                            hitSomething = true;
                        }
                    }

                    if (!hitSomething && dll != null && dll.HitByRock(r))
                    {
                        r.hitCooldown = 8;
                        shakeIntensity = Mathf.Max(shakeIntensity, 3.2f);
                        graphics.SpawnExternalDust(r.chunk.pos, new Vector2(0f, 1.5f));
                    }
                }
            }
        }

        private static Vector2 ClosestPointOnSegment(Vector2 a, Vector2 b, Vector2 p)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return a + ab * t;
        }

        private void ResetScene()
        {
            gameOver = false;
            gameOverReason = null;
            bool keepGlow = player.hasNeuronGlow;
            player.Reset(playerSpawn);
            player.hasNeuronGlow = keepGlow;
            graphics.Reset(playerSpawn);

            if (fivePebbles != null) fivePebbles.ResetState();
            if (dll != null)
            {
                dll.Reset(dllSpawn);
                dllGraphics.Reset();
            }
            if (leviathan != null) leviathan.Reset(leviathanSpawn);
            if (vulture != null) vulture.Reset(vultureSpawn);

            for (int i = 0; i < polePlants.Count; i++) polePlants[i].Reset();
            for (int i = 0; i < lizards.Count; i++)
            {
                lizards[i].Reset(lizardSpawns[i], lizardSpeciesList[i], i);
                lizardGraphicsList[i].Reset(lizardSpawns[i]);
            }
            for (int i = 0; i < rocks.Count; i++)
                rocks[i].Reset(rockSpawns[i]);

            accumulator = 0f;
            bufferedJumpPress = false;
            bufferedThrowPress = false;
            shakeIntensity = 0f;
            wasHoldingPlayer = false;
        }

        private void LateUpdate()
        {
            // Unity can call LateUpdate while this manager is being initialized or torn down.
            if (graphics == null || player == null || room == null || cam == null) return;

            float timeStacker = Mathf.Clamp01(accumulator / TickDuration);
            graphics.DrawSprites(timeStacker);
            if (fivePebbles != null) fivePebbles.DrawSprites(player, timeStacker);
            if (dllGraphics != null) dllGraphics.DrawSprites(timeStacker);
            if (leviathanGraphics != null) leviathanGraphics.DrawSprites(timeStacker);
            if (vultureGraphics != null) vultureGraphics.DrawSprites(timeStacker);
            for (int i = 0; i < polePlantGraphics.Count; i++)
                if (polePlantGraphics[i] != null) polePlantGraphics[i].DrawSprites(timeStacker);
            for (int i = 0; i < lizardGraphicsList.Count; i++)
                if (lizardGraphicsList[i] != null) lizardGraphicsList[i].DrawSprites(timeStacker);

            for (int i = 0; i < rocks.Count && i < rockTransforms.Count; i++)
            {
                if (rocks[i] == null || rocks[i].chunk == null || rockTransforms[i] == null) continue;
                Vector2 rp = Vector2.Lerp(rocks[i].chunk.lastPos, rocks[i].chunk.pos, timeStacker);
                rockTransforms[i].position = new Vector3(rp.x, rp.y, -1.35f);
            }

            Vector2 pPos = Vector2.Lerp(player.Hips.lastPos, player.Hips.pos, timeStacker);
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;
            float maxX = room.width * RWRoom.TileSize - halfW;
            float maxY = room.height * RWRoom.TileSize - halfH;

            Vector3 targetCam = new Vector3(
                Mathf.Clamp(pPos.x, halfW, Mathf.Max(halfW, maxX)),
                Mathf.Clamp(pPos.y + 35f, halfH, Mathf.Max(halfH, maxY)),
                -10f);

            camBasePos = Vector3.Lerp(camBasePos, targetCam, 1f - Mathf.Exp(-8f * Time.deltaTime));
            Vector3 finalCam = camBasePos;
            if (shakeIntensity > 0.01f)
                finalCam += new Vector3(Random.Range(-1f, 1f) * shakeIntensity, Random.Range(-1f, 1f) * shakeIntensity, 0f);
            cam.transform.position = finalCam;
        }
    }
}
