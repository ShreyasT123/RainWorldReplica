
```

---

### 2. Updates in `LizardGraphics.cs` (90% Leg Bones & Chunky Thick Fingers)

In `LizardGraphics.cs`, update the leg bone length constants:

```csharp
        // 90% limb bone lengths
        private const float UpperLegLength = 12.87f * VisualScale;
        private const float LowerLegLength = 12.42f * VisualScale;
        private const float FootLength = 14.5f * VisualScale;
        private const float FootHeight = 11.5f * VisualScale;
```

And in `CreateLizardParts()` inside `LizardGraphics.cs`, update the `pawSprite` baking code with **substantially thicker fingers**:

```csharp
            float pawScale = VisualScale * 1.45f;
            Vector2 pawWorldPivot = new Vector2(-1.4f * pawScale, 0.0f);
            Sprite pawSprite = BakeSpriteWithWorldBounds(
                -3.8f * pawScale, 8.2f * pawScale,
                -3.8f * pawScale, 4.8f * pawScale,
                TexelsPerUnit, pawWorldPivot,
                (x, y) =>
                {
                    Vector2 p = new Vector2(x, y) / pawScale;
                    float dPalm = SdTaperedCapsule(p, new Vector2(-1.8f, 0.0f), new Vector2(1.0f, 0.0f), 1.45f, 1.15f);
                    // Chunky, thick reptilian digits (doubled thickness, clean separation)
                    float dThumb = SdTaperedCapsule(p, new Vector2(-0.1f, 0.70f), new Vector2(2.8f, 3.50f), 0.85f, 0.46f);
                    float dFinger1 = SdTaperedCapsule(p, new Vector2(0.8f, 0.30f), new Vector2(6.6f, 0.80f), 0.92f, 0.48f);
                    float dFinger2 = SdTaperedCapsule(p, new Vector2(0.7f, -0.60f), new Vector2(6.0f, -2.40f), 0.88f, 0.46f);
                    float dDigits = Mathf.Min(dThumb, Mathf.Min(dFinger1, dFinger2));
                    return Mathf.Min(dPalm, dDigits) * pawScale;
                },
                (_, __, ___) => Color.white);
```

---

### 3. Updates in `Lizard.cs` (90% Reach & Strides)

In `Lizard.cs`, update `LimbReach` to 90%:

```csharp
        public float LimbReach => 29.7f; // 90% of 33.0f
```

And in `UpdateAutonomousLimbs(...)` inside `Lizard.cs`:

```csharp
            float speedT = Mathf.InverseLerp(0.3f, 6.5f, bodySpeed);
            float reachAheadFar = Mathf.Lerp(8.5f, 19.8f, speedT);
            float reachAheadNear = Mathf.Lerp(4.0f, 10.0f, speedT);
            float limbStepSpeed = Mathf.Max(3.2f, bodySpeed * 1.55f);
            bool isGreen = species == LizardSpecies.Green;
```

And under `LimbMode.Grip`:

```csharp
                    float trailDist = isGreen ? limb.reachLength * 0.94f : limb.reachLength * 0.86f;
                    float trailAxis = isGreen ? 8.5f : 6.5f;
```