using JoJoStands.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace JoJoStands.Buffs.ItemBuff
{
    public class FleshPatchBuff : JoJoBuff
    {
        public override void SetStaticDefaults()
        {
            Main.buffNoTimeDisplay[Type] = false;
        }

        public override void UpdateBuffOnPlayer(Player player)
        {
            CreamStarterPlayer csPlayer = player.GetModPlayer<CreamStarterPlayer>();
            csPlayer.TickFleshPatchBuff();

            if (csPlayer.ActivePatchTier >= 2)
                player.ClearBuff(BuffID.Bleeding);
            if (csPlayer.ActivePatchTier >= 3)
            {
                player.ClearBuff(BuffID.Poisoned);
                player.ClearBuff(BuffID.Venom);
            }
            // Intentionally does NOT clear BuffID.Stoned or BuffID.Cursed.

            if (Main.rand.NextBool(4))
            {
                int d = Dust.NewDust(player.position, player.width, player.height, DustID.TintableDustLighted, 0f, -0.6f, 80, new Color(255, 190, 185), 1.0f);
                Main.dust[d].noGravity = true;
            }
        }
    }
}
