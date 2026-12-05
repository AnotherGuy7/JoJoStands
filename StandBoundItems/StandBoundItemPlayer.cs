using System;
using System.Collections.Generic;
using JoJoStands.Items;
using JoJoStands.Networking;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace JoJoStands.StandBoundItems
{
    public class StandBoundItemPlayer : ModPlayer
    {
        public Guid PlayerUuid = Guid.Empty;
        public Guid ActiveInstanceId = Guid.Empty;
        public int ActiveItemType = ItemID.None;
        public int ActiveTier = 0;
        public string ActiveStandIdentifier = string.Empty;

        private struct SavedSlotSnapshot
        {
            public Item[] Array;
            public int Index;
            public Item ItemCopy;
        }

        private readonly List<SavedSlotSnapshot> _preSaveSnapshots = new List<SavedSlotSnapshot>();
        private Item _preSaveTrash;
        private Item _preSaveMouse;

        public void SetActiveInstance(StandBoundItemSystem.ActiveBoundInstance info)
        {
            ActiveInstanceId = info.InstanceId;
            ActiveItemType = info.ItemType;
            ActiveTier = info.Tier;
            ActiveStandIdentifier = info.StandIdentifier;
        }

        public void ClearActiveInstanceFields()
        {
            ActiveInstanceId = Guid.Empty;
            ActiveItemType = ItemID.None;
            ActiveTier = 0;
            ActiveStandIdentifier = string.Empty;
        }

        public void RequestSpawnBoundItem(int itemType, int tier, string standIdentifier)
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            if (PlayerUuid == Guid.Empty)
                PlayerUuid = Guid.NewGuid();

            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                StandBoundItemSystem.ServerAuthorizeAndSpawn(Player.whoAmI, itemType, tier, standIdentifier);
            }
            else if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                ModNetHandler.CreamStarterSync.SendRequestSpawnBoundItem(itemType, tier, standIdentifier, PlayerUuid);
            }
        }

        public void RequestDespawnBoundItem()
        {
            if (ActiveInstanceId == Guid.Empty)
                return;

            Guid id = ActiveInstanceId;
            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                StandBoundItemSystem.DespawnInstance(id, broadcast: false);
            }
            else if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            {
                ClearActiveInstanceFields();
                StandBoundItemSystem.UnregisterActiveInstanceClient(id);
                StandBoundItemSystem.SweepAllContainersForInstance(id, clearAllBound: false);
                ModNetHandler.CreamStarterSync.SendRequestDespawnBoundItem(id);
            }
            else if (Main.netMode == NetmodeID.Server)
            {
                StandBoundItemSystem.DespawnInstance(id, broadcast: true);
            }
        }

        public override void PreUpdate()
        {
            if (PlayerUuid == Guid.Empty)
                PlayerUuid = Guid.NewGuid();

            if (ActiveInstanceId == Guid.Empty)
                return;

            MyPlayer mPlayer = Player.GetModPlayer<MyPlayer>();
            bool standValid = mPlayer.standOut &&
                              !Player.dead &&
                              !mPlayer.StandSlot.SlotItem.IsAir &&
                              mPlayer.StandSlot.SlotItem.ModItem is StandItemClass standItem &&
                              standItem.StandIdentifierName == ActiveStandIdentifier &&
                              standItem.StandTier == ActiveTier;

            if (!standValid)
            {
                if (Main.netMode == NetmodeID.SinglePlayer ||
                    Main.netMode == NetmodeID.Server ||
                    Player.whoAmI == Main.myPlayer)
                {
                    RequestDespawnBoundItem();
                }
            }
        }

        public override void Kill(double damage, int hitDirection, bool pvp, PlayerDeathReason damageSource)
        {
            if (ActiveInstanceId != Guid.Empty)
                RequestDespawnBoundItem();
        }

        public override void UpdateDead()
        {
            if (ActiveInstanceId != Guid.Empty)
                RequestDespawnBoundItem();
        }

        public override void PlayerDisconnect()
        {
            if (ActiveInstanceId != Guid.Empty)
            {
                Guid id = ActiveInstanceId;
                ClearActiveInstanceFields();
                if (Main.netMode == NetmodeID.Server)
                    StandBoundItemSystem.DespawnInstance(id, broadcast: true);
                else
                {
                    StandBoundItemSystem.UnregisterActiveInstanceClient(id);
                    StandBoundItemSystem.SweepAllContainersForInstance(id, clearAllBound: false);
                }
            }
        }

        public override void OnEnterWorld()
        {
            if (PlayerUuid == Guid.Empty)
                PlayerUuid = Guid.NewGuid();

            StandBoundItemSystem.IsQuitting = false;
            StandBoundItemSystem.SweepPlayerAllSlots(Player, Guid.Empty, clearAllBound: false, orphansOnly: true);

            if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
                ModNetHandler.CreamStarterSync.SendRequestSyncActiveInstances();
        }

        public override bool CanSellItem(NPC vendor, Item[] shopInventory, Item item)
        {
            if (StandBoundItemGlobal.IsBoundItem(item))
                return false;

            return base.CanSellItem(vendor, shopInventory, item);
        }

        public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
        {
            ModNetHandler.CreamStarterSync.SendSyncPlayerUuid(toWho, fromWho, Player.whoAmI, PlayerUuid, ActiveInstanceId);
        }

        public override void PreSavePlayer()
        {
            _preSaveSnapshots.Clear();
            _preSaveTrash = null;
            _preSaveMouse = null;

            SnapshotAndStripArray(Player.inventory);
            SnapshotAndStripArray(Player.armor);
            SnapshotAndStripArray(Player.dye);
            SnapshotAndStripArray(Player.miscEquips);
            SnapshotAndStripArray(Player.miscDyes);

            if (Player.Loadouts != null)
            {
                for (int l = 0; l < Player.Loadouts.Length; l++)
                {
                    if (Player.Loadouts[l] == null)
                        continue;
                    SnapshotAndStripArray(Player.Loadouts[l].Armor);
                    SnapshotAndStripArray(Player.Loadouts[l].Dye);
                }
            }

            SnapshotAndStripArray(Player.bank?.item);
            SnapshotAndStripArray(Player.bank2?.item);
            SnapshotAndStripArray(Player.bank3?.item);
            SnapshotAndStripArray(Player.bank4?.item);

            if (StandBoundItemGlobal.IsBoundItem(Player.trashItem))
            {
                _preSaveTrash = Player.trashItem.Clone();
                Player.trashItem.TurnToAir();
            }

            if (Player.whoAmI == Main.myPlayer && StandBoundItemGlobal.IsBoundItem(Main.mouseItem))
            {
                _preSaveMouse = Main.mouseItem.Clone();
                Main.mouseItem.TurnToAir();
            }
        }

        public override void PostSavePlayer()
        {
            if (StandBoundItemSystem.IsQuitting || ActiveInstanceId == Guid.Empty || Player.dead)
            {
                _preSaveSnapshots.Clear();
                _preSaveTrash = null;
                _preSaveMouse = null;
                return;
            }

            for (int i = 0; i < _preSaveSnapshots.Count; i++)
            {
                SavedSlotSnapshot snap = _preSaveSnapshots[i];
                if (snap.Array[snap.Index].IsAir)
                    snap.Array[snap.Index] = snap.ItemCopy;
            }

            if (_preSaveTrash != null && Player.trashItem.IsAir)
                Player.trashItem = _preSaveTrash;

            if (_preSaveMouse != null && Player.whoAmI == Main.myPlayer && Main.mouseItem.IsAir)
                Main.mouseItem = _preSaveMouse;

            _preSaveSnapshots.Clear();
            _preSaveTrash = null;
            _preSaveMouse = null;
        }

        private void SnapshotAndStripArray(Item[] arr)
        {
            if (arr == null)
                return;

            for (int i = 0; i < arr.Length; i++)
            {
                if (StandBoundItemGlobal.IsBoundItem(arr[i]))
                {
                    _preSaveSnapshots.Add(new SavedSlotSnapshot
                    {
                        Array = arr,
                        Index = i,
                        ItemCopy = arr[i].Clone()
                    });
                    arr[i].TurnToAir();
                }
            }
        }

        public override void SaveData(TagCompound tag)
        {
            if (PlayerUuid == Guid.Empty)
                PlayerUuid = Guid.NewGuid();
            tag["standBoundPlayerUuid"] = PlayerUuid.ToString();
        }

        public override void LoadData(TagCompound tag)
        {
            if (tag.ContainsKey("standBoundPlayerUuid") && Guid.TryParse(tag.GetString("standBoundPlayerUuid"), out Guid parsed))
                PlayerUuid = parsed;
            else
                PlayerUuid = Guid.NewGuid();
        }
    }
}
