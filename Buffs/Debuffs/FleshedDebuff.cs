using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace JoJoStands.Buffs.Debuffs
{
    public class FleshedDebuff : JoJoBuff
    {
        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            Main.pvpBuff[Type] = true;
        }

        public override void UpdateBuffOnPlayer(Player player)
        {
            player.moveSpeed *= 0.65f;
            if (Main.rand.NextBool(4))
            {
                int d = Dust.NewDust(player.position, player.width, player.height, DustID.TintableDustLighted, 0f, 0f, 100, new Color(255, 165, 160), 1.1f);
                Main.dust[d].noGravity = true;
            }
        }

        public override void UpdateBuffOnNPC(NPC npc)
        {
            if (Main.rand.NextBool(4))
            {
                int d = Dust.NewDust(npc.position, npc.width, npc.height, DustID.TintableDustLighted, 0f, 0f, 100, new Color(255, 165, 160), 1.1f);
                Main.dust[d].noGravity = true;
            }
        }
    }
}
