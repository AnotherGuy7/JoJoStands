using System;
using System.Collections.Generic;
using JoJoStands.Config;
using JoJoStands.Players;
using JoJoStands.StandBoundItems;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace JoJoStands.Items
{
    public class CreamStarterItem : ModItem, IBoundStandItem
    {
        public string BoundStandIdentifier => "CreamStarter";

        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 0;
        }

        public override void SetDefaults()
        {
            Item.damage = CreamStarterTuning.DamageByTier[0];
            Item.DamageType = DamageClass.Generic;
            Item.width = 28;
            Item.height = 32;
            Item.useTime = CreamStarterTuning.UseTimeByTier[0];
            Item.useAnimation = CreamStarterTuning.UseTimeByTier[0];
            Item.useStyle = ItemUseStyleID.Shoot;
            Item.noMelee = true;
            Item.knockBack = 1f;
            Item.value = 0;
            Item.rare = ItemRarityID.LightPurple;
            Item.autoReuse = true;
            Item.maxStack = 1;
        }

        public void GetOwnershipInfo(Player player, out int tier, out bool isOwner, out float effectiveness)
        {
            StandBoundItemGlobal global = Item.GetGlobalItem<StandBoundItemGlobal>();
            tier = Math.Clamp(global.BoundTier <= 0 ? 1 : global.BoundTier, 1, 4);
            Guid localUuid = player.GetModPlayer<StandBoundItemPlayer>().PlayerUuid;
            isOwner = (global.OwnerUuid != Guid.Empty && localUuid == global.OwnerUuid) ||
                      (global.OwnerWhoAmI == player.whoAmI && player.whoAmI >= 0);

            bool halfToggle = CreamStarterConfig.Instance != null && CreamStarterConfig.Instance.NonOwnerHalfEffectiveness;
            effectiveness = (!isOwner && halfToggle) ? CreamStarterTuning.NonOwnerEffectivenessMultiplier : 1f;
        }

        public override void ModifyWeaponDamage(Player player, ref StatModifier damage)
        {
            GetOwnershipInfo(player, out int tier, out _, out float effectiveness);
            int idx = CreamStarterTuning.TierIndex(tier);
            float tierScale = (float)CreamStarterTuning.DamageByTier[idx] / CreamStarterTuning.DamageByTier[0];
            MyPlayer mPlayer = player.GetModPlayer<MyPlayer>();
            damage *= tierScale * mPlayer.standDamageBoosts * effectiveness;
        }

        public override void ModifyWeaponCrit(Player player, ref float crit)
        {
            crit = (int)player.GetModPlayer<MyPlayer>().standCritChangeBoosts;
        }

        public override float UseSpeedMultiplier(Player player)
        {
            GetOwnershipInfo(player, out int tier, out _, out _);
            int idx = CreamStarterTuning.TierIndex(tier);
            MyPlayer mPlayer = player.GetModPlayer<MyPlayer>();
            int targetUseTime = Math.Max(2, CreamStarterTuning.UseTimeByTier[idx] - mPlayer.standSpeedBoosts);
            return (float)CreamStarterTuning.UseTimeByTier[0] / targetUseTime;
        }

        public override bool AltFunctionUse(Player player) => true;

        public override bool CanRightClick() => false;

        public override bool CanUseItem(Player player)
        {
            StandBoundItemGlobal global = Item.GetGlobalItem<StandBoundItemGlobal>();
            if (!StandBoundItemSystem.IsInstanceActive(global.InstanceId, global.OwnerUuid))
            {
                Item.TurnToAir();
                return false;
            }

            CreamStarterPlayer csPlayer = player.GetModPlayer<CreamStarterPlayer>();
            if (csPlayer.IsLiquefied)
                return false;

            GetOwnershipInfo(player, out int tier, out bool isOwner, out float effectiveness);
            if (player.altFunctionUse == 2)
                return csPlayer.CanUseFaceCover(isOwner, tier, effectiveness);

            return csPlayer.CanUseSpray(isOwner);
        }

        public override bool? UseItem(Player player)
        {
            GetOwnershipInfo(player, out int tier, out bool isOwner, out float effectiveness);
            CreamStarterPlayer csPlayer = player.GetModPlayer<CreamStarterPlayer>();
            csPlayer.ExecuteHeldWeaponUse(Item, isOwner, tier, effectiveness, isRmb: player.altFunctionUse == 2);
            return true;
        }

        public override void HoldItem(Player player)
        {
            StandBoundItemGlobal global = Item.GetGlobalItem<StandBoundItemGlobal>();
            if (!StandBoundItemSystem.IsInstanceActive(global.InstanceId, global.OwnerUuid))
            {
                Item.TurnToAir();
                return;
            }

            GetOwnershipInfo(player, out int tier, out bool isOwner, out float effectiveness);
            player.GetModPlayer<CreamStarterPlayer>().OnHoldingCreamStarter(Item, isOwner, tier, effectiveness);
        }

        public override bool OnPickup(Player player)
        {
            StandBoundItemGlobal global = Item.GetGlobalItem<StandBoundItemGlobal>();
            if (!StandBoundItemSystem.IsInstanceActive(global.InstanceId, global.OwnerUuid))
            {
                Item.TurnToAir();
                return false;
            }
            return base.OnPickup(player);
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            Player player = Main.LocalPlayer;
            GetOwnershipInfo(player, out int tier, out bool isOwner, out float effectiveness);
            string ownerText = isOwner
                ? "Owner: You (100% power)"
                : $"Borrowed ({(int)(effectiveness * 100f)}% effectiveness, uses your HP)";

            tooltips.Add(new TooltipLine(Mod, "CreamStarterTier", $"Stand Tier: {tier}") { OverrideColor = new Color(255, 190, 175) });
            tooltips.Add(new TooltipLine(Mod, "CreamStarterOwner", ownerText) { OverrideColor = isOwner ? Color.LightGreen : Color.Orange });
            tooltips.Add(new TooltipLine(Mod, "CreamStarterControls", "LMB: Flesh Spray | RMB: Face Cover" + (isOwner ? " | Special: Absorb / Flesh Mask | Second Special: Flesh Patch" + (tier >= 4 ? " / Liquefy" : "") : "")));
        }
    }
}
