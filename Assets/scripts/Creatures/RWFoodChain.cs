using UnityEngine;

namespace RainWorldReplica
{
    public static class RWFoodChain
    {
        public const float TierSlugcat = 1.0f;
        public const float TierPolePlant = 2.0f;
        public const float TierBlueLizard = 2.6f;
        public const float TierWhiteLizard = 2.8f;
        public const float TierYellowLizard = 2.9f;
        public const float TierPinkLizard = 3.0f;
        public const float TierCyanLizard = 3.2f;
        public const float TierGreenLizard = 3.5f;
        public const float TierRedLizard = 4.2f;
        public const float TierVulture = 4.0f;
        public const float TierDaddyLongLegs = 5.0f;
        public const float TierLeviathan = 6.0f;

        /// <summary>
        /// Returns an attack probability in [0.25, 1.0].
        /// Attacking equal or lower tiers is near-guaranteed; attacking higher tiers is scaled by tier gap
        /// so every creature remains capable of fighting anyone.
        /// </summary>
        public static float GetAttackProbability(float attackerTier, float targetTier, bool isRetaliating = false)
        {
            if (isRetaliating) return 1.0f;
            float gap = targetTier - attackerTier;
            if (gap <= 0f) return Mathf.Clamp(0.92f + (-gap) * 0.03f, 0.92f, 1.0f);
            return Mathf.Clamp(0.86f - gap * 0.14f, 0.25f, 0.86f);
        }

        public static bool RollAttack(float attackerTier, float targetTier, bool isRetaliating = false)
        {
            return Random.value < GetAttackProbability(attackerTier, targetTier, isRetaliating);
        }

        /// <summary>
        /// Utility weight multiplier when ranking prey/threats by food-chain tier.
        /// Lower-tier targets yield higher hunt priority; much higher-tier targets yield fear/caution.
        /// </summary>
        public static float GetPreyPreferenceWeight(float seekerTier, float targetTier, float bravery)
        {
            float gap = targetTier - seekerTier;
            if (gap <= 0f) return 1.0f + Mathf.Min(0.4f, -gap * 0.1f);
            return Mathf.Clamp(1.0f - gap * Mathf.Lerp(0.26f, 0.10f, bravery), 0.20f, 1.0f);
        }

        public static bool ShouldFear(float selfTier, float otherTier, float bravery)
        {
            float threshold = Mathf.Lerp(0.6f, 2.2f, bravery);
            return (otherTier - selfTier) > threshold;
        }
    }
}