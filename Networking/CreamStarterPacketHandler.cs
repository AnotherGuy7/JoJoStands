using System;
using System.Collections.Generic;
using System.IO;
using JoJoStands.StandBoundItems;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace JoJoStands.Networking
{
    public class CreamStarterPacketHandler : PacketHandler
    {
        public const byte RequestSpawnBoundItem = 0;
        public const byte SpawnBoundItemApproved = 1;
        public const byte RequestFullInventoryDrop = 2;
        public const byte RequestDespawnBoundItem = 3;
        public const byte PurgeBoundInstance = 4;
        public const byte RequestSyncActiveInstances = 5;
        public const byte SyncActiveInstancesSnapshot = 6;
        public const byte SyncPlayerUuid = 7;

        public const byte SyncFleshSupply = 8;
        public const byte SyncCreamStarterAbility = 9;

        public static Action<byte, BinaryReader, int> GameplayPacketHook;

        public CreamStarterPacketHandler(byte handlerType) : base(handlerType)
        { }

        public override void HandlePacket(BinaryReader reader, int fromWho)
        {
            byte messageType = reader.ReadByte();
            switch (messageType)
            {
                case RequestSpawnBoundItem:
                    ReceiveRequestSpawnBoundItem(reader, fromWho);
                    break;
                case SpawnBoundItemApproved:
                    ReceiveSpawnBoundItemApproved(reader);
                    break;
                case RequestFullInventoryDrop:
                    ReceiveRequestFullInventoryDrop(reader, fromWho);
                    break;
                case RequestDespawnBoundItem:
                    ReceiveRequestDespawnBoundItem(reader, fromWho);
                    break;
                case PurgeBoundInstance:
                    ReceivePurgeBoundInstance(reader);
                    break;
                case RequestSyncActiveInstances:
                    ReceiveRequestSyncActiveInstances(fromWho);
                    break;
                case SyncActiveInstancesSnapshot:
                    ReceiveSyncActiveInstancesSnapshot(reader);
                    break;
                case SyncPlayerUuid:
                    ReceiveSyncPlayerUuid(reader, fromWho);
                    break;
                case SyncFleshSupply:
                case SyncCreamStarterAbility:
                    GameplayPacketHook?.Invoke(messageType, reader, fromWho);
                    break;
            }
        }

        public void SendRequestSpawnBoundItem(int itemType, int tier, string standIdentifier, Guid playerUuid)
        {
            ModPacket packet = CreatePacket(RequestSpawnBoundItem);
            packet.Write(itemType);
            packet.Write((byte)tier);
            packet.Write(standIdentifier);
            packet.Write(playerUuid.ToByteArray());
            packet.Send();
        }

        private void ReceiveRequestSpawnBoundItem(BinaryReader reader, int fromWho)
        {
            int itemType = reader.ReadInt32();
            int tier = reader.ReadByte();
            string standIdentifier = reader.ReadString();
            Guid uuid = new Guid(reader.ReadBytes(16));

            if (Main.netMode != NetmodeID.Server || fromWho < 0 || fromWho >= Main.maxPlayers)
                return;

            Player player = Main.player[fromWho];
            if (!player.active)
                return;

            player.GetModPlayer<StandBoundItemPlayer>().PlayerUuid = uuid;
            StandBoundItemSystem.ServerAuthorizeAndSpawn(fromWho, itemType, tier, standIdentifier);
        }

        public void SendSpawnBoundItemApproved(int toWho, int fromWho, StandBoundItemSystem.ActiveBoundInstance info)
        {
            ModPacket packet = CreatePacket(SpawnBoundItemApproved);
            packet.Write(info.InstanceId.ToByteArray());
            packet.Write(info.OwnerUuid.ToByteArray());
            packet.Write((byte)info.OwnerWhoAmI);
            packet.Write(info.ItemType);
            packet.Write((byte)info.Tier);
            packet.Write(info.StandIdentifier);
            packet.Send(toWho, fromWho);
        }

        private void ReceiveSpawnBoundItemApproved(BinaryReader reader)
        {
            var info = new StandBoundItemSystem.ActiveBoundInstance
            {
                InstanceId = new Guid(reader.ReadBytes(16)),
                OwnerUuid = new Guid(reader.ReadBytes(16)),
                OwnerWhoAmI = reader.ReadByte(),
                ItemType = reader.ReadInt32(),
                Tier = reader.ReadByte(),
                StandIdentifier = reader.ReadString()
            };

            if (Main.netMode != NetmodeID.MultiplayerClient)
                return;

            StandBoundItemSystem.RegisterActiveInstanceClient(info);
            if (info.OwnerWhoAmI >= 0 && info.OwnerWhoAmI < Main.maxPlayers && Main.player[info.OwnerWhoAmI].active)
            {
                Player owner = Main.player[info.OwnerWhoAmI];
                owner.GetModPlayer<StandBoundItemPlayer>().SetActiveInstance(info);
                if (info.OwnerWhoAmI == Main.myPlayer)
                    StandBoundItemSystem.GiveOrDropStampedItemLocal(owner, info);
            }
        }

        public void SendRequestFullInventoryDrop(Guid instanceId)
        {
            ModPacket packet = CreatePacket(RequestFullInventoryDrop);
            packet.Write(instanceId.ToByteArray());
            packet.Send();
        }

        private void ReceiveRequestFullInventoryDrop(BinaryReader reader, int fromWho)
        {
            Guid instanceId = new Guid(reader.ReadBytes(16));
            if (Main.netMode != NetmodeID.Server || fromWho < 0 || fromWho >= Main.maxPlayers)
                return;

            if (StandBoundItemSystem.GetActiveInstances().TryGetValue(instanceId, out StandBoundItemSystem.ActiveBoundInstance info) &&
                info.OwnerWhoAmI == fromWho &&
                Main.player[fromWho].active)
            {
                StandBoundItemSystem.SpawnDroppedStampedItem(Main.player[fromWho], info);
            }
        }

        public void SendRequestDespawnBoundItem(Guid instanceId)
        {
            ModPacket packet = CreatePacket(RequestDespawnBoundItem);
            packet.Write(instanceId.ToByteArray());
            packet.Send();
        }

        private void ReceiveRequestDespawnBoundItem(BinaryReader reader, int fromWho)
        {
            Guid instanceId = new Guid(reader.ReadBytes(16));
            if (Main.netMode != NetmodeID.Server)
                return;

            if (StandBoundItemSystem.GetActiveInstances().TryGetValue(instanceId, out StandBoundItemSystem.ActiveBoundInstance info) &&
                info.OwnerWhoAmI == fromWho)
            {
                StandBoundItemSystem.DespawnInstance(instanceId, broadcast: true);
            }
        }

        public void SendPurgeBoundInstance(int toWho, int fromWho, Guid instanceId)
        {
            ModPacket packet = CreatePacket(PurgeBoundInstance);
            packet.Write(instanceId.ToByteArray());
            packet.Send(toWho, fromWho);
        }

        private void ReceivePurgeBoundInstance(BinaryReader reader)
        {
            Guid instanceId = new Guid(reader.ReadBytes(16));
            if (Main.netMode != NetmodeID.MultiplayerClient)
                return;

            StandBoundItemSystem.DespawnInstance(instanceId, broadcast: false);
        }

        public void SendRequestSyncActiveInstances()
        {
            ModPacket packet = CreatePacket(RequestSyncActiveInstances);
            packet.Send();
        }

        private void ReceiveRequestSyncActiveInstances(int fromWho)
        {
            if (Main.netMode != NetmodeID.Server)
                return;

            IReadOnlyDictionary<Guid, StandBoundItemSystem.ActiveBoundInstance> instances = StandBoundItemSystem.GetActiveInstances();
            ModPacket packet = CreatePacket(SyncActiveInstancesSnapshot);
            packet.Write(instances.Count);
            foreach (StandBoundItemSystem.ActiveBoundInstance info in instances.Values)
            {
                packet.Write(info.InstanceId.ToByteArray());
                packet.Write(info.OwnerUuid.ToByteArray());
                packet.Write((byte)info.OwnerWhoAmI);
                packet.Write(info.ItemType);
                packet.Write((byte)info.Tier);
                packet.Write(info.StandIdentifier);
            }
            packet.Send(fromWho, -1);
        }

        private void ReceiveSyncActiveInstancesSnapshot(BinaryReader reader)
        {
            int count = reader.ReadInt32();
            if (Main.netMode != NetmodeID.MultiplayerClient)
                return;

            StandBoundItemSystem.ClearAllActiveInstances();
            for (int i = 0; i < count; i++)
            {
                var info = new StandBoundItemSystem.ActiveBoundInstance
                {
                    InstanceId = new Guid(reader.ReadBytes(16)),
                    OwnerUuid = new Guid(reader.ReadBytes(16)),
                    OwnerWhoAmI = reader.ReadByte(),
                    ItemType = reader.ReadInt32(),
                    Tier = reader.ReadByte(),
                    StandIdentifier = reader.ReadString()
                };
                StandBoundItemSystem.RegisterActiveInstanceClient(info);
                if (info.OwnerWhoAmI >= 0 && info.OwnerWhoAmI < Main.maxPlayers && Main.player[info.OwnerWhoAmI].active)
                    Main.player[info.OwnerWhoAmI].GetModPlayer<StandBoundItemPlayer>().SetActiveInstance(info);
            }
            StandBoundItemSystem.SweepOrphansEverywhere();
        }

        public void SendSyncPlayerUuid(int toWho, int fromWho, int playerWhoAmI, Guid uuid, Guid activeInstanceId)
        {
            ModPacket packet = CreatePacket(SyncPlayerUuid);
            packet.Write((byte)playerWhoAmI);
            packet.Write(uuid.ToByteArray());
            packet.Write(activeInstanceId.ToByteArray());
            packet.Send(toWho, fromWho);
        }

        private void ReceiveSyncPlayerUuid(BinaryReader reader, int fromWho)
        {
            int whoAmI = reader.ReadByte();
            Guid uuid = new Guid(reader.ReadBytes(16));
            Guid activeInstanceId = new Guid(reader.ReadBytes(16));

            if (whoAmI >= 0 && whoAmI < Main.maxPlayers && Main.player[whoAmI].active)
            {
                StandBoundItemPlayer bp = Main.player[whoAmI].GetModPlayer<StandBoundItemPlayer>();
                bp.PlayerUuid = uuid;
                if (activeInstanceId != Guid.Empty)
                    bp.ActiveInstanceId = activeInstanceId;
            }

            if (Main.netMode == NetmodeID.Server)
                SendSyncPlayerUuid(-1, fromWho, whoAmI, uuid, activeInstanceId);
        }

        public ModPacket CreateGameplayPacket(byte messageType) => CreatePacket(messageType);
    }
}
