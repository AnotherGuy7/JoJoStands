using JoJoStands.Config;
using JoJoStands.Players;
using Terraria;

namespace JoJoStands.Buffs.ItemBuff
{
    public class FleshMaskBuff : JoJoBuff
    {
        public override void SetStaticDefaults()
        {
            Main.buffNoTimeDisplay[Type] = false;
        }
        public override void UpdateBuffOnPlayer(Player player)
        {
            // Handled dynamically in CreamStarterPlayer.PreUpdate with distance-based enemy detection radius.
        }
    }
}
