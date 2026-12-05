using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace JoJoStands.Buffs.Debuffs
{
    public class SmotheredDebuff : JoJoBuff
    {
        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
            Main.pvpBuff[Type] = true;
            Main.buffNoTimeDisplay[Type] = true;
        }

        public override void UpdateBuffOnPlayer(Player player)
        {
            if (player.lifeRegen > 0)
                player.lifeRegen = 0;
            player.lifeRegenTime = 0;
            player.lifeRegen -= 16;
        }

        public override void UpdateBuffOnNPC(NPC npc)
        {
            if (Main.rand.NextBool(2))
            {
                int d = Dust.NewDust(npc.TopLeft, npc.width, npc.height / 2, DustID.Blood, 0f, -0.5f, 60, new Color(255, 160, 155), 1.0f);
                Main.dust[d].noGravity = true;
            }
        }
    }
}
