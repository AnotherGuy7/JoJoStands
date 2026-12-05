using JoJoStands.Config;
using JoJoStands.Items.CraftingMaterials;
using JoJoStands.StandBoundItems;
using JoJoStands.Tiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace JoJoStands.Items
{
    public class CreamStarterT1 : StandItemClass
    {
        public override int StandSpeed => CreamStarterTuning.UseTimeByTier[0];
        public override int StandType => 2;
        public override string StandIdentifierName => "CreamStarter";
        public override int StandTier => 1;
        public override Color StandTierDisplayColor => new Color(255, 175, 165);
        public override bool TakesMinionSlot => false;

        public override void SetStaticDefaults()
        {
            if (!JoJoStands.standTier1List.Contains(Type))
                JoJoStands.standTier1List.Add(Type);
        }

        public override void SetDefaults()
        {
            Item.damage = CreamStarterTuning.DamageByTier[0];
            Item.width = 36;
            Item.height = 42;
            Item.maxStack = 1;
            Item.value = 0;
            Item.noUseGraphic = true;
            Item.rare = ItemRarityID.LightPurple;
        }

        public override bool ManualStandSpawning(Player player)
        {
            MyPlayer mPlayer = player.GetModPlayer<MyPlayer>();
            mPlayer.standType = 2;
            mPlayer.standHasNoPrimary = true;
            if (player.whoAmI == Main.myPlayer)
                player.GetModPlayer<StandBoundItemPlayer>().RequestSpawnBoundItem(ModContent.ItemType<CreamStarterItem>(), StandTier, StandIdentifierName);
            return true;
        }

        public override void AddRecipes()
        {
            // PLACEHOLDER RECIPE
            CreateRecipe()
                .AddIngredient(ModContent.ItemType<StandArrow>())
                .AddIngredient(ModContent.ItemType<WillToProtect>())
                .AddIngredient(ItemID.BottledWater, 2)
                .AddTile(ModContent.TileType<RemixTableTile>())
                .Register();
        }
    }
}
