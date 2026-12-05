using System;
using System.Collections.Generic;
using System.IO;
using JoJoStands.Buffs.ItemBuff;
using JoJoStands.Config;
using JoJoStands.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace JoJoStands.Items
{
    public class FleshMaskItem : ModItem
    {
        public int MaskTier = 1;

        public override void SetStaticDefaults()
        {
            Item.ResearchUnlockCount = 1;
        }

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 99;
            Item.consumable = true;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.useTime = 20;
            Item.useAnimation = 20;
            Item.rare = ItemRarityID.Pink;
            Item.value = Item.sellPrice(silver: 5);
            Item.UseSound = SoundID.Item3;
        }

        public override bool CanStack(Item source)
        {
            return source.ModItem is FleshMaskItem other && other.MaskTier == MaskTier;
        }

        public override bool CanStackInWorld(Item source)
        {
            return source.ModItem is FleshMaskItem other && other.MaskTier == MaskTier;
        }

        public override bool? UseItem(Player player)
        {
            int idx = CreamStarterTuning.TierIndex(MaskTier);
            player.AddBuff(ModContent.BuffType<FleshMaskBuff>(), CreamStarterTuning.FleshMaskDurationTicksByTier[idx]);
            player.GetModPlayer<CreamStarterPlayer>().ApplyFleshMaskTier(Math.Clamp(MaskTier, 1, 4));
            return true;
        }
        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            int idx = CreamStarterTuning.TierIndex(MaskTier);
            int seconds = CreamStarterTuning.FleshMaskDurationTicksByTier[idx] / 60;
            int pct = (int)(CreamStarterTuning.FleshMaskStrengthByTier[idx] * 100f);
            float radiusTiles = CreamStarterTuning.FleshMaskDetectionRadiusTilesByTier[idx];
            tooltips.Add(new TooltipLine(Mod, "MaskTier", $"Crafted at Tier {Math.Clamp(MaskTier, 1, 4)}: Disguises presence (-{pct}% enemy aggro) for {seconds}s.\nEnemies spot you if you get closer than {radiusTiles:0} tiles!")
            {
                OverrideColor = new Color(255, 185, 175)
            });
        }

        public override void SaveData(TagCompound tag)
        {
            tag["maskTier"] = MaskTier;
        }

        public override void LoadData(TagCompound tag)
        {
            MaskTier = tag.ContainsKey("maskTier") ? Math.Clamp(tag.GetInt("maskTier"), 1, 4) : 1;
        }

        public override void NetSend(BinaryWriter writer)
        {
            writer.Write((byte)Math.Clamp(MaskTier, 1, 4));
        }

        public override void NetReceive(BinaryReader reader)
        {
            MaskTier = Math.Clamp((int)reader.ReadByte(), 1, 4);
        }
    }
}
