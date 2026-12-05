using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace JoJoStands.Buffs.Debuffs
{
    public class BlindedDebuff : JoJoBuff
    {
        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            Main.pvpBuff[Type] = true;
            Main.buffNoTimeDisplay[Type] = true;
        }

        public override void UpdateBuffOnPlayer(Player player)
        {
            player.confused = true;
            player.blind = true;
        }

        public override void UpdateBuffOnNPC(NPC npc)
        {
            npc.confused = true;
            if (Main.rand.NextBool(3))
            {
                int d = Dust.NewDust(npc.TopLeft, npc.width, npc.height / 2, DustID.TintableDustLighted, 0f, 0f, 80, new Color(255, 175, 170), 1.2f);
                Main.dust[d].noGravity = true;
            }
        }
    }
}
