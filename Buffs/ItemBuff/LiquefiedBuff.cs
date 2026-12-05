using JoJoStands.Config;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace JoJoStands.Buffs.ItemBuff
{
    public class LiquefiedBuff : JoJoBuff
    {
        public override void SetStaticDefaults()
        {
            Main.buffNoTimeDisplay[Type] = true;
        }

        public override void UpdateBuffOnPlayer(Player player)
        {
            player.GetModPlayer<MyPlayer>().canStandBasicAttack = false;
            player.noFallDmg = true;
            player.moveSpeed += CreamStarterTuning.LiquefyMoveSpeedBonus;
            player.runAcceleration *= 1.4f;
            if (Main.rand.NextBool(3))
            {
                int d = Dust.NewDust(player.position, player.width, player.height, DustID.TintableDust, 0f, 0.25f, 40, new Color(235, 184, 148), 1.0f);
                Main.dust[d].noGravity = true;
            }
        }
    }
}
