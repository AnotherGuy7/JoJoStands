using Terraria;
using Terraria.ID;

namespace JoJoStands.Buffs.Debuffs
{
    public class SeveredDebuff : JoJoBuff
    {
        public override void SetStaticDefaults()
        {
            Main.debuff[Type] = true;
        }

        public override void UpdateBuffOnNPC(NPC npc)
        {
            if (Main.rand.NextBool(5))
            {
                int d = Dust.NewDust(npc.position, npc.width, npc.height, DustID.Blood);
                Main.dust[d].noGravity = true;
            }
        }
    }
}
