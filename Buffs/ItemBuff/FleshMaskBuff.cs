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
            CreamStarterPlayer csPlayer = player.GetModPlayer<CreamStarterPlayer>();
            int idx = CreamStarterTuning.TierIndex(csPlayer.ActiveFleshMaskTier);
            player.aggro -= CreamStarterTuning.FleshMaskAggroReductionByTier[idx];
        }
    }
}
