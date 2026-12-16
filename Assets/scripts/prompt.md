Refactor all creature classes in RainWorldReplica (`Lizard` + subclasses, `Vulture`, `Leviathan`, `DaddyLongLegs`, `PolePlant` if present, and `SlugcatPlayer`) to inherit from `RWCreature` (`RWCreature.cs`) and integrate all shared properties cleanly without breaking existing visuals or room manager APIs.

### Migration Requirements

1. **Inheritance & Constructors (`: RWCreature`)**
   - Change `Lizard`, `Vulture`, `Leviathan`, `DaddyLongLegs`, and `SlugcatPlayer` to inherit from `RWCreature`.
   - Call `base(room, id)` in constructors and `ResetBase(spawnPos)` inside each `Reset(...)` method.
   - Map each creature's existing chunks and connections onto `RWCreature.bodyChunks` and `RWCreature.connections` (`HeadChunk`, `MainChunk`, `LifeBarAnchor`).
   - Remove duplicate fields now owned by `RWCreature` (`room`, `consumed`, `stunTimer`, `deafTimer`, `armorFlashTimer`, `lastHitWasArmor`, `excitement`, `noiseTrigger`, `noisePos`, `noiseStrength`, `dustEventTrigger`, `dustEventPos`, `splashTrigger`, `splashPos`, `health`, `maxHealth`), or forward existing property names cleanly so graphics/room scripts don't break.

2. **Food Chain Tiering & Retaliation (`RWFoodChain`)**
   - Override `FoodChainTier` on every creature using `RWFoodChain.Tier...` (e.g., `GreenLizard` -> `TierGreenLizard`, `PinkLizard` -> `TierPinkLizard`, `YellowLizard` -> `TierYellowLizard`, `CyanLizard` -> `TierCyanLizard`, `WhiteLizard` -> `TierWhiteLizard`, `Vulture` -> `TierVulture`, `DaddyLongLegs` -> `TierDaddyLongLegs`, `Leviathan` -> `TierLeviathan`, `SlugcatPlayer` -> `TierSlugcat`).
   - Replace hardcoded target filtering with `CanAttackTarget(target)` and `ScoreTarget(target, dist)` so lower-tier creatures mostly avoid higher tiers unless `IsRetaliatingAgainst(target)` is true (100% retaliation after taking damage from `lastAttacker`), while still allowing rare opportunistic/pack attacks per `RWFoodChain.GetAttackProbability`.

3. **Health, Armor, Death & Corpse Behavior**
   - Route all rock (`TryHitByRock`), bite, and tail-whip impacts through `TakeDamage(CreatureDamageInfo)` so `health`, `armorResistance`, `lastAttacker`, `retaliationTimer`, `armorFlashTimer`, and `hitFXTrigger` stay consistent across all creatures.
   - Implement proper **death (`!alive && !consumed`)** vs **consumed (`consumed`)**:
     - When `health <= 0`, `Die(killer)` sets `alive = false`, drops grabs (`ReleaseAllGrabs()`), disables AI propulsion/attacks, and sets `SetCorpseLimps(true)` so dead creatures remain as physical limp ragdoll carcasses in the room until eaten (`Consume()`) or decayed (`corpseDecayTimer`).
     - Keep `YellowLizard.Unregister()` / `Die()` updating `AllYellowLizards` pack Alpha assignment.
     - Ensure `Vulture` drops its mask on head hits (`hasMask = false`), retreats when injured with mask, and fights until death (`!alive`) when demasked; ensure `WhiteLizard` drops stealth (`camoAmount = 0`) when dead/injured.

4. **Life Bars (`RWLifeBar`)**
   - Attach `RWLifeBar` to each creature's graphics object (`Init`, `DrawBar()` inside `DrawSprites`), respecting `LifeBarColor`, `LifeBarOffset`, and hiding automatically when `WhiteLizard` is camouflaged (`camoAmount > 0.5f`) or when `consumed`.

5. **Physics Integration, Soft-Body Collisions & Audio Events**
   - Use `TickBaseTimers()`, `IntegrateBodyChunks(...)`, and `SolveBodyTerrainAndConnections(...)` in `UpdateTick` where applicable, preserving each creature's custom gravity/climbing/buoyancy overrides (`Lizard` legal terrain / `JetCharge`, `Vulture` flight vs crawl, `Leviathan` water buoyancy, `DaddyLongLegs` tentacle grip).
   - Register all active creatures in the room controller's `IList<RWCreature>` and call `RWCreatureSimulation.ResolveAllCollisions(allCreatures)` once per physics tick for physical bumping/shoving between non-grabbing creatures.
   - Replace raw sound/FX flags with `EmitAudio(CreatureAudioType, pos, volume, pitch, aiNoiseRadius, aiNoiseStrength)` on footsteps, hisses, bites, armor deflects, wing flaps, thruster/smoke bursts, cyan jet launches, tongue fires/latches, splashes, hurts, and deaths. Forward emitted AI noise events to `DaddyLongLegs.HearSound(...)` and `Lizard.AlertSound(...)`, and drain audio events in the scene audio controller.

