using System;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace JoJoStands.StandBoundItems
{
    public class StandBoundItemGlobal : GlobalItem
    {
        public override bool InstancePerEntity => true;

        public Guid InstanceId = Guid.Empty;
        public Guid OwnerUuid = Guid.Empty;
        public int OwnerWhoAmI = -1;
        public int BoundTier = 0;

        public static bool IsBoundItem(Item item) => item != null && !item.IsAir && item.ModItem is IBoundStandItem;

        public static void Stamp(Item item, Guid instanceId, Guid ownerUuid, int ownerWhoAmI, int tier)
        {
            if (item == null || item.IsAir)
                return;

            StandBoundItemGlobal global = item.GetGlobalItem<StandBoundItemGlobal>();
            global.InstanceId = instanceId;
            global.OwnerUuid = ownerUuid;
            global.OwnerWhoAmI = ownerWhoAmI;
            global.BoundTier = tier;
        }

        public static bool MatchesInstance(Item item, Guid instanceId)
        {
            if (!IsBoundItem(item))
                return false;

            return item.GetGlobalItem<StandBoundItemGlobal>().InstanceId == instanceId;
        }

        public override bool CanResearch(Item item)
        {
            if (IsBoundItem(item))
                return false;

            return base.CanResearch(item);
        }

        public override bool CanStack(Item item1, Item item2)
        {
            if (IsBoundItem(item1) || IsBoundItem(item2))
                return false;

            return base.CanStack(item1, item2);
        }

        public override bool CanStackInWorld(Item destination, Item source)
        {
            if (IsBoundItem(destination) || IsBoundItem(source))
                return false;

            return base.CanStackInWorld(destination, source);
        }

        public override void UpdateInventory(Item item, Player player)
        {
            if (!IsBoundItem(item))
                return;

            if (!StandBoundItemSystem.IsInstanceActive(InstanceId, OwnerUuid))
                item.TurnToAir();
        }

        public override void Update(Item item, ref float gravity, ref float maxFallSpeed)
        {
            if (!IsBoundItem(item))
                return;

            if (!StandBoundItemSystem.IsInstanceActive(InstanceId, OwnerUuid))
            {
                item.TurnToAir();
                item.active = false;
                if (Main.netMode == NetmodeID.Server)
                {
                    int idx = Array.IndexOf(Main.item, item);
                    if (idx >= 0)
                        NetMessage.SendData(MessageID.SyncItem, -1, -1, null, idx);
                }
            }
        }

        public override void NetSend(Item item, BinaryWriter writer)
        {
            bool bound = IsBoundItem(item);
            writer.Write(bound);
            if (!bound)
                return;

            writer.Write(InstanceId.ToByteArray());
            writer.Write(OwnerUuid.ToByteArray());
            writer.Write((sbyte)OwnerWhoAmI);
            writer.Write((byte)BoundTier);
        }

        public override void NetReceive(Item item, BinaryReader reader)
        {
            bool bound = reader.ReadBoolean();
            if (!bound)
                return;

            InstanceId = new Guid(reader.ReadBytes(16));
            OwnerUuid = new Guid(reader.ReadBytes(16));
            OwnerWhoAmI = reader.ReadSByte();
            BoundTier = reader.ReadByte();
        }

        public override void SaveData(Item item, TagCompound tag)
        {
            if (!IsBoundItem(item))
                return;

            tag["boundInstanceId"] = InstanceId.ToString();
            tag["boundOwnerUuid"] = OwnerUuid.ToString();
            tag["boundTier"] = BoundTier;
        }

        public override void LoadData(Item item, TagCompound tag)
        {
            if (!IsBoundItem(item))
                return;

            if (tag.ContainsKey("boundInstanceId") && Guid.TryParse(tag.GetString("boundInstanceId"), out Guid parsedInst))
                InstanceId = parsedInst;
            if (tag.ContainsKey("boundOwnerUuid") && Guid.TryParse(tag.GetString("boundOwnerUuid"), out Guid parsedOwner))
                OwnerUuid = parsedOwner;
            if (tag.ContainsKey("boundTier"))
                BoundTier = tag.GetInt("boundTier");
        }
    }
}
