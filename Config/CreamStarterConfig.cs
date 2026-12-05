using System;
using System.ComponentModel;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace JoJoStands.Config
{
    public class CreamStarterConfig : ModConfig
    {
        public override ConfigScope Mode => ConfigScope.ServerSide;

        [DefaultValue(true)]
        public bool NonOwnerHalfEffectiveness { get; set; }

        public static CreamStarterConfig Instance => ModContent.GetInstance<CreamStarterConfig>();
    }

    public static class CreamStarterTuning
    {
        // Stats by tier (Tier 1..4 -> index 0..3)
        public static readonly int[] DamageByTier = { 22, 40, 66, 96 };
        public static readonly int[] UseTimeByTier = { 14, 13, 12, 10 };
        public static readonly int[] FleshedDurationTicksByTier = { 3 * 60, 4 * 60, 5 * 60, 6 * 60 };

        // Flesh Supply pool & overdraw
        public static readonly float[] PoolMaxByTier = { 12f, 12f, 20f, 30f };
        public const int OverdrawHpPerUnit = 5;
        public const float OverdrawMinHpRatio = 0.30f;

        // 1. Flesh Spray (LMB hold)
        public static readonly float[] SprayReachTilesByTier = { 7f, 10f, 14f, 19f };
        public const float SprayCostPerSecond = 1f;
        public const float SprayHitDeployUnits = 0.25f;
        public const float SprayProjectileSpeed = 10f;
        public const float SpraySpreadRadians = 0.32f;

        // 2. Face Cover (RMB hold-to-charge, lingers on release)
        public const float FaceCoverCostPerTarget = 3f;
        public static readonly int[] FaceCoverMaxTargetsByTier = { 1, 1, 2, 3 };
        public static readonly float[] FaceCoverAimRangeTilesByTier = { 10f, 14f, 19f, 25f };
        public const int FaceCoverMinLingerTicks = 2 * 60;
        public const int FaceCoverLingerTicksPerHoldTick = 3;
        public const int FaceCoverMaxLingerTicks = 12 * 60;
        public const float FaceCoverBaseDpsTier2 = 10f;
        public const float FaceCoverDpsPerTierAbove2 = 8f;
        public const float FaceCoverRampPerSecond = 0.25f;
        public const float FaceCoverBossDamageMult = 0.5f;

        // 3. Absorb & Sever (Special hold near enemy)
        public static readonly float[] AbsorbRatePerSecondByTier = { 2f, 2f, 3f, 4f };
        public static readonly float[] AbsorbRangeTilesByTier = { 3.5f, 5.5f, 8.0f, 11.0f };
        public const int AbsorbTickInterval = 15;
        public const int AbsorbTickDamage = 4;
        public const int SeverChannelTicks = 90;
        public const float SeverGainUnits = 4f;
        public const int SeverCooldownTicks = 10 * 60;
        public const float SeverDamageCutRatio = 0.25f;
        public const int SeverDebuffTicks = 12 * 60;
        // 4. Flesh Mask (Special hold, no enemy in range)
        public const int MaskIntentGraceTicks = 14;
        public const int FleshMaskChannelTicks = 45;
        public const float FleshMaskCost = 3f;
        public const int FleshMaskCooldownTicks = 30 * 60;
        public static readonly int[] FleshMaskDurationTicksByTier = { 60 * 60, 75 * 60, 90 * 60, 120 * 60 };
        public static readonly float[] FleshMaskStrengthByTier = { 0.20f, 0.30f, 0.40f, 0.50f };
        public static readonly int[] FleshMaskAggroReductionByTier = { 200, 300, 400, 500 };
        public static readonly float[] FleshMaskDetectionRadiusTilesByTier = { 16f, 13f, 10f, 7f };

        // 5. Flesh Patch (Second Special tap)
        public static readonly float[] PatchHealRatioByTier = { 0.10f, 0.15f, 0.20f, 0.25f };
        public static readonly int[] PatchCooldownTicksByTier = { 20 * 60, 18 * 60, 15 * 60, 12 * 60 };
        public const int PatchDurationTicks = 5 * 60;
        public const float PatchCost = 4f;
        public const float PatchAimRangeTiles = 12f;
        // 6. Liquefy (Tier 4, Second Special hold toggle, drains over time)
        public const int LiquefyChannelTicks = 30;
        public const float LiquefyMinReserveToEnter = 2f;
        public const float LiquefyDrainPerSecond = 3f;
        public const float LiquefyDamageMultiplier = 0.5f;
        public const float LiquefyMoveSpeedBonus = 0.45f;
        public const float LiquefyMaxRunSpeedBonus = 1.5f;

        // Non-owner toggle scaling
        public const float NonOwnerEffectivenessMultiplier = 0.5f;

        public static int TierIndex(int tier) => Math.Clamp(tier - 1, 0, 3);
    }
}
