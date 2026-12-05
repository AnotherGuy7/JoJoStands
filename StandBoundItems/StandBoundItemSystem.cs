using System;
using System.Collections.Generic;
using System.Reflection;
using JoJoStands.Items;
using JoJoStands.Networking;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Tile_Entities;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace JoJoStands.StandBoundItems
{
    public class StandBoundItemSystem : ModSystem
    {
        public struct ActiveBoundInstance
        {
            public Guid InstanceId;
            public Guid OwnerUuid;
            public int OwnerWhoAmI;
            public int ItemType;
            public int Tier;
            public string StandIdentifier;
        }

        private static readonly Dictionary<Guid, ActiveBoundInstance> ActiveInstances = new Dictionary<Guid, ActiveBoundInstance>();
        public static bool IsQuitting { get; internal set; }

        private static readonly FieldInfo[] DisplayDollArrayFields = CollectItemArrayFields(typeof(TEDisplayDoll));
        private static readonly FieldInfo[] HatRackArrayFields = CollectItemArrayFields(typeof(TEHatRack));

        private static FieldInfo[] CollectItemArrayFields(Type type)
        {
            FieldInfo[] all = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var list = new List<FieldInfo>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].FieldType == typeof(Item[]))
                    list.Add(all[i]);
            }
            return list.ToArray();
        }

        public static IReadOnlyDictionary<Guid, ActiveBoundInstance> GetActiveInstances() => ActiveInstances;

        public static bool IsInstanceActive(Guid instanceId, Guid ownerUuid)
        {
            if (instanceId == Guid.Empty || ownerUuid == Guid.Empty)
                return false;

            return ActiveInstances.TryGetValue(instanceId, out ActiveBoundInstance info) && info.OwnerUuid == ownerUuid;
        }

        public static void RegisterActiveInstanceClient(ActiveBoundInstance info)
        {
            ActiveInstances[info.InstanceId] = info;
        }

        public static void UnregisterActiveInstanceClient(Guid instanceId)
        {
            ActiveInstances.Remove(instanceId);
        }

        public static void ClearAllActiveInstances()
        {
            ActiveInstances.Clear();
        }

        public override void OnWorldLoad()
        {
            IsQuitting = false;
            ActiveInstances.Clear();
            SweepOrphansEverywhere();
        }

        public override void OnWorldUnload()
        {
            IsQuitting = true;
            SweepAllBoundItemsEverywhere();
            ActiveInstances.Clear();
        }

        public override void PreSaveAndQuit()
        {
            IsQuitting = true;
            SweepAllBoundItemsEverywhere();
        }

        public override void SaveWorldData(TagCompound tag)
        {
            SweepWorldContainers(Guid.Empty, clearAllBound: true);
        }

        public override void LoadWorldData(TagCompound tag)
        {
            SweepWorldContainers(Guid.Empty, clearAllBound: false, orphansOnly: true);
        }

        public override void PostUpdateWorld()
        {
            EnforceStoragePrevention();
        }

        public static bool ServerAuthorizeAndSpawn(int ownerWhoAmI, int itemType, int tier, string standIdentifier)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return false;

            if (ownerWhoAmI < 0 || ownerWhoAmI >= Main.maxPlayers)
                return false;

            Player owner = Main.player[ownerWhoAmI];
            if (!owner.active || owner.dead)
                return false;

            MyPlayer mPlayer = owner.GetModPlayer<MyPlayer>();
            if (!mPlayer.standOut || mPlayer.StandSlot.SlotItem.IsAir)
                return false;

            if (mPlayer.StandSlot.SlotItem.ModItem is not StandItemClass standItem ||
                standItem.StandIdentifierName != standIdentifier ||
                standItem.StandTier != tier)
                return false;

            StandBoundItemPlayer boundPlayer = owner.GetModPlayer<StandBoundItemPlayer>();
            if (boundPlayer.PlayerUuid == Guid.Empty)
                boundPlayer.PlayerUuid = Guid.NewGuid();

            if (boundPlayer.ActiveInstanceId != Guid.Empty)
                DespawnInstance(boundPlayer.ActiveInstanceId, broadcast: true);

            Guid instanceId = Guid.NewGuid();
            var info = new ActiveBoundInstance
            {
                InstanceId = instanceId,
                OwnerUuid = boundPlayer.PlayerUuid,
                OwnerWhoAmI = ownerWhoAmI,
                ItemType = itemType,
                Tier = tier,
                StandIdentifier = standIdentifier
            };

            ActiveInstances[instanceId] = info;
            boundPlayer.SetActiveInstance(info);

            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                GiveOrDropStampedItemLocal(owner, info);
            }
            else
            {
                ModNetHandler.CreamStarterSync.SendSpawnBoundItemApproved(-1, -1, info);
            }

            return true;
        }

        public static void GiveOrDropStampedItemLocal(Player player, ActiveBoundInstance info)
        {
            Item newItem = new Item();
            newItem.SetDefaults(info.ItemType);
            StandBoundItemGlobal.Stamp(newItem, info.InstanceId, info.OwnerUuid, info.OwnerWhoAmI, info.Tier);

            for (int i = 0; i < 50; i++)
            {
                if (player.inventory[i].IsAir)
                {
                    player.inventory[i] = newItem;
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, player.whoAmI, i);
                    return;
                }
            }

            Main.NewText("Inventory full! Cream Starter was dropped at your feet.", new Color(255, 190, 120));

            if (Main.netMode == NetmodeID.SinglePlayer)
            {
                SpawnDroppedStampedItem(player, info);
            }
            else if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                ModNetHandler.CreamStarterSync.SendRequestFullInventoryDrop(info.InstanceId);
            }
        }

        public static void SpawnDroppedStampedItem(Player owner, ActiveBoundInstance info)
        {
            int itemIdx = Item.NewItem(owner.GetSource_FromThis(), owner.Center, info.ItemType, 1, noBroadcast: false);
            if (itemIdx >= 0 && itemIdx < Main.maxItems)
            {
                StandBoundItemGlobal.Stamp(Main.item[itemIdx], info.InstanceId, info.OwnerUuid, info.OwnerWhoAmI, info.Tier);
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncItem, -1, -1, null, itemIdx);
            }
        }

        public static void DespawnInstance(Guid instanceId, bool broadcast = true)
        {
            if (instanceId == Guid.Empty)
                return;

            if (ActiveInstances.TryGetValue(instanceId, out ActiveBoundInstance info))
            {
                if (info.OwnerWhoAmI >= 0 && info.OwnerWhoAmI < Main.maxPlayers && Main.player[info.OwnerWhoAmI].active)
                {
                    StandBoundItemPlayer bp = Main.player[info.OwnerWhoAmI].GetModPlayer<StandBoundItemPlayer>();
                    if (bp.ActiveInstanceId == instanceId)
                        bp.ClearActiveInstanceFields();
                }
                ActiveInstances.Remove(instanceId);
            }

            SweepAllContainersForInstance(instanceId, clearAllBound: false);

            if (broadcast && Main.netMode == NetmodeID.Server)
                ModNetHandler.CreamStarterSync.SendPurgeBoundInstance(-1, -1, instanceId);
        }

        public static void SweepAllBoundItemsEverywhere()
        {
            SweepAllContainersForInstance(Guid.Empty, clearAllBound: true);
        }

        public static void SweepOrphansEverywhere()
        {
            for (int p = 0; p < Main.maxPlayers; p++)
            {
                Player player = Main.player[p];
                if (player == null || !player.active)
                    continue;
                SweepPlayerAllSlots(player, Guid.Empty, clearAllBound: false, orphansOnly: true);
            }
            SweepWorldContainers(Guid.Empty, clearAllBound: false, orphansOnly: true);
        }

        public static void SweepAllContainersForInstance(Guid targetInstanceId, bool clearAllBound)
        {
            for (int p = 0; p < Main.maxPlayers; p++)
            {
                Player player = Main.player[p];
                if (player == null || !player.active)
                    continue;
                SweepPlayerAllSlots(player, targetInstanceId, clearAllBound, orphansOnly: false);
            }
            SweepWorldContainers(targetInstanceId, clearAllBound, orphansOnly: false);
        }

        public static void SweepPlayerAllSlots(Player player, Guid targetInstanceId, bool clearAllBound, bool orphansOnly)
        {
            bool isLocal = player.whoAmI == Main.myPlayer;

            SweepItemArray(player.inventory, targetInstanceId, clearAllBound, orphansOnly, isLocal ? player.whoAmI : -1, syncEquip: true);
            SweepItemArray(player.armor, targetInstanceId, clearAllBound, orphansOnly, -1, syncEquip: false);
            SweepItemArray(player.dye, targetInstanceId, clearAllBound, orphansOnly, -1, syncEquip: false);
            SweepItemArray(player.miscEquips, targetInstanceId, clearAllBound, orphansOnly, -1, syncEquip: false);
            SweepItemArray(player.miscDyes, targetInstanceId, clearAllBound, orphansOnly, -1, syncEquip: false);

            if (player.Loadouts != null)
            {
                for (int l = 0; l < player.Loadouts.Length; l++)
                {
                    if (player.Loadouts[l] == null)
                        continue;
                    SweepItemArray(player.Loadouts[l].Armor, targetInstanceId, clearAllBound, orphansOnly, -1, syncEquip: false);
                    SweepItemArray(player.Loadouts[l].Dye, targetInstanceId, clearAllBound, orphansOnly, -1, syncEquip: false);
                }
            }

            if (player.bank?.item != null)
                SweepItemArray(player.bank.item, targetInstanceId, clearAllBound, orphansOnly, -1, syncEquip: false);
            if (player.bank2?.item != null)
                SweepItemArray(player.bank2.item, targetInstanceId, clearAllBound, orphansOnly, -1, syncEquip: false);
            if (player.bank3?.item != null)
                SweepItemArray(player.bank3.item, targetInstanceId, clearAllBound, orphansOnly, -1, syncEquip: false);
            if (player.bank4?.item != null)
                SweepItemArray(player.bank4.item, targetInstanceId, clearAllBound, orphansOnly, -1, syncEquip: false);

            if (ShouldClearItem(player.trashItem, targetInstanceId, clearAllBound, orphansOnly))
                player.trashItem.TurnToAir();

            if (isLocal && ShouldClearItem(Main.mouseItem, targetInstanceId, clearAllBound, orphansOnly))
                Main.mouseItem.TurnToAir();

            MyPlayer mPlayer = player.GetModPlayer<MyPlayer>();
            if (mPlayer.StandSlot?.SlotItem != null && ShouldClearItem(mPlayer.StandSlot.SlotItem, targetInstanceId, clearAllBound, orphansOnly))
                mPlayer.StandSlot.SlotItem.TurnToAir();
            if (mPlayer.StandDyeSlot?.SlotItem != null && ShouldClearItem(mPlayer.StandDyeSlot.SlotItem, targetInstanceId, clearAllBound, orphansOnly))
                mPlayer.StandDyeSlot.SlotItem.TurnToAir();
        }

        private static void SweepWorldContainers(Guid targetInstanceId, bool clearAllBound, bool orphansOnly = false)
        {
            if (Main.chest != null)
            {
                for (int c = 0; c < Main.maxChests; c++)
                {
                    Chest chest = Main.chest[c];
                    if (chest?.item == null)
                        continue;

                    for (int s = 0; s < chest.item.Length; s++)
                    {
                        if (ShouldClearItem(chest.item[s], targetInstanceId, clearAllBound, orphansOnly))
                        {
                            chest.item[s].TurnToAir();
                            if (Main.netMode == NetmodeID.Server)
                                NetMessage.SendData(MessageID.SyncChestItem, -1, -1, null, c, s);
                        }
                    }
                }
            }

            foreach (TileEntity te in TileEntity.ByID.Values)
            {
                bool changed = false;
                if (te is TEItemFrame frame && ShouldClearItem(frame.item, targetInstanceId, clearAllBound, orphansOnly))
                {
                    frame.item.TurnToAir();
                    changed = true;
                }
                else if (te is TEWeaponsRack rack && ShouldClearItem(rack.item, targetInstanceId, clearAllBound, orphansOnly))
                {
                    rack.item.TurnToAir();
                    changed = true;
                }
                else if (te is TEFoodPlatter platter && ShouldClearItem(platter.item, targetInstanceId, clearAllBound, orphansOnly))
                {
                    platter.item.TurnToAir();
                    changed = true;
                }
                else if (te is TEDisplayDoll doll)
                {
                    changed = SweepTileEntityArrays(doll, DisplayDollArrayFields, targetInstanceId, clearAllBound, orphansOnly);
                }
                else if (te is TEHatRack hatRack)
                {
                    changed = SweepTileEntityArrays(hatRack, HatRackArrayFields, targetInstanceId, clearAllBound, orphansOnly);
                }

                if (changed && Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.TileEntitySharing, -1, -1, null, te.ID);
            }

            if (Main.item != null)
            {
                for (int i = 0; i < Main.maxItems; i++)
                {
                    Item worldItem = Main.item[i];
                    if (worldItem != null && worldItem.active && ShouldClearItem(worldItem, targetInstanceId, clearAllBound, orphansOnly))
                    {
                        worldItem.TurnToAir();
                        worldItem.active = false;
                        if (Main.netMode == NetmodeID.Server)
                            NetMessage.SendData(MessageID.SyncItem, -1, -1, null, i);
                    }
                }
            }
        }

        private static bool SweepTileEntityArrays(TileEntity te, FieldInfo[] fields, Guid targetInstanceId, bool clearAllBound, bool orphansOnly)
        {
            bool changed = false;
            for (int f = 0; f < fields.Length; f++)
            {
                if (fields[f].GetValue(te) is not Item[] arr)
                    continue;
                for (int i = 0; i < arr.Length; i++)
                {
                    if (ShouldClearItem(arr[i], targetInstanceId, clearAllBound, orphansOnly))
                    {
                        arr[i].TurnToAir();
                        changed = true;
                    }
                }
            }
            return changed;
        }

        private static void SweepItemArray(Item[] arr, Guid targetInstanceId, bool clearAllBound, bool orphansOnly, int playerWhoAmI, bool syncEquip)
        {
            if (arr == null)
                return;

            for (int i = 0; i < arr.Length; i++)
            {
                if (ShouldClearItem(arr[i], targetInstanceId, clearAllBound, orphansOnly))
                {
                    arr[i].TurnToAir();
                    if (syncEquip && playerWhoAmI >= 0 && Main.netMode == NetmodeID.MultiplayerClient)
                        NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, playerWhoAmI, i);
                }
            }
        }

        private static bool ShouldClearItem(Item item, Guid targetInstanceId, bool clearAllBound, bool orphansOnly)
        {
            if (!StandBoundItemGlobal.IsBoundItem(item))
                return false;

            if (clearAllBound)
                return true;

            StandBoundItemGlobal global = item.GetGlobalItem<StandBoundItemGlobal>();
            if (orphansOnly)
                return !IsInstanceActive(global.InstanceId, global.OwnerUuid);

            return global.InstanceId == targetInstanceId;
        }

        private static void EnforceStoragePrevention()
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                for (int c = 0; c < Main.maxChests; c++)
                {
                    Chest chest = Main.chest[c];
                    if (chest?.item == null)
                        continue;

                    for (int s = 0; s < chest.item.Length; s++)
                    {
                        Item item = chest.item[s];
                        if (!StandBoundItemGlobal.IsBoundItem(item))
                            continue;

                        BounceOrClearItem(item);
                        if (Main.netMode == NetmodeID.Server)
                            NetMessage.SendData(MessageID.SyncChestItem, -1, -1, null, c, s);
                    }
                }

                foreach (TileEntity te in TileEntity.ByID.Values)
                {
                    bool changed = false;
                    if (te is TEItemFrame frame && StandBoundItemGlobal.IsBoundItem(frame.item))
                    {
                        BounceOrClearItem(frame.item);
                        changed = true;
                    }
                    else if (te is TEWeaponsRack rack && StandBoundItemGlobal.IsBoundItem(rack.item))
                    {
                        BounceOrClearItem(rack.item);
                        changed = true;
                    }
                    else if (te is TEFoodPlatter platter && StandBoundItemGlobal.IsBoundItem(platter.item))
                    {
                        BounceOrClearItem(platter.item);
                        changed = true;
                    }
                    else if (te is TEDisplayDoll doll)
                    {
                        changed = BounceTileEntityArrays(doll, DisplayDollArrayFields);
                    }
                    else if (te is TEHatRack hatRack)
                    {
                        changed = BounceTileEntityArrays(hatRack, HatRackArrayFields);
                    }

                    if (changed && Main.netMode == NetmodeID.Server)
                        NetMessage.SendData(MessageID.TileEntitySharing, -1, -1, null, te.ID);
                }
            }

            if (Main.netMode != NetmodeID.Server && Main.LocalPlayer != null && Main.LocalPlayer.active)
                BounceForbiddenPlayerSlots(Main.LocalPlayer);
        }

        private static bool BounceTileEntityArrays(TileEntity te, FieldInfo[] fields)
        {
            bool changed = false;
            for (int f = 0; f < fields.Length; f++)
            {
                if (fields[f].GetValue(te) is not Item[] arr)
                    continue;
                for (int i = 0; i < arr.Length; i++)
                {
                    if (StandBoundItemGlobal.IsBoundItem(arr[i]))
                    {
                        BounceOrClearItem(arr[i]);
                        changed = true;
                    }
                }
            }
            return changed;
        }

        private static void BounceForbiddenPlayerSlots(Player player)
        {
            for (int i = 50; i < 58; i++)
            {
                if (StandBoundItemGlobal.IsBoundItem(player.inventory[i]))
                    TryReturnToMainInventoryOrClear(player, player.inventory[i]);
            }

            BounceArrayToPlayer(player, player.armor);
            BounceArrayToPlayer(player, player.dye);
            BounceArrayToPlayer(player, player.miscEquips);
            BounceArrayToPlayer(player, player.miscDyes);

            if (player.Loadouts != null)
            {
                for (int l = 0; l < player.Loadouts.Length; l++)
                {
                    if (player.Loadouts[l] == null)
                        continue;
                    BounceArrayToPlayer(player, player.Loadouts[l].Armor);
                    BounceArrayToPlayer(player, player.Loadouts[l].Dye);
                }
            }

            BounceArrayToPlayer(player, player.bank?.item);
            BounceArrayToPlayer(player, player.bank2?.item);
            BounceArrayToPlayer(player, player.bank3?.item);
            BounceArrayToPlayer(player, player.bank4?.item);

            if (StandBoundItemGlobal.IsBoundItem(player.trashItem))
                TryReturnToMainInventoryOrClear(player, player.trashItem);
        }

        private static void BounceArrayToPlayer(Player player, Item[] arr)
        {
            if (arr == null)
                return;

            for (int i = 0; i < arr.Length; i++)
            {
                if (StandBoundItemGlobal.IsBoundItem(arr[i]))
                    TryReturnToMainInventoryOrClear(player, arr[i]);
            }
        }

        private static void TryReturnToMainInventoryOrClear(Player player, Item sourceSlot)
        {
            StandBoundItemGlobal global = sourceSlot.GetGlobalItem<StandBoundItemGlobal>();
            if (!IsInstanceActive(global.InstanceId, global.OwnerUuid))
            {
                sourceSlot.TurnToAir();
                return;
            }

            for (int i = 0; i < 50; i++)
            {
                if (player.inventory[i].IsAir)
                {
                    player.inventory[i] = sourceSlot.Clone();
                    sourceSlot.TurnToAir();
                    if (Main.netMode == NetmodeID.MultiplayerClient)
                        NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, player.whoAmI, i);
                    return;
                }
            }

            ActiveBoundInstance info = ActiveInstances[global.InstanceId];
            sourceSlot.TurnToAir();
            if (Main.netMode == NetmodeID.SinglePlayer)
                SpawnDroppedStampedItem(player, info);
            else if (Main.netMode == NetmodeID.MultiplayerClient)
                ModNetHandler.CreamStarterSync.SendRequestFullInventoryDrop(info.InstanceId);
        }

        private static void BounceOrClearItem(Item slotItem)
        {
            StandBoundItemGlobal global = slotItem.GetGlobalItem<StandBoundItemGlobal>();
            if (!IsInstanceActive(global.InstanceId, global.OwnerUuid))
            {
                slotItem.TurnToAir();
                return;
            }

            ActiveBoundInstance info = ActiveInstances[global.InstanceId];
            if (info.OwnerWhoAmI >= 0 && info.OwnerWhoAmI < Main.maxPlayers && Main.player[info.OwnerWhoAmI].active)
            {
                Player owner = Main.player[info.OwnerWhoAmI];
                if (Main.netMode == NetmodeID.SinglePlayer)
                {
                    for (int i = 0; i < 50; i++)
                    {
                        if (owner.inventory[i].IsAir)
                        {
                            owner.inventory[i] = slotItem.Clone();
                            slotItem.TurnToAir();
                            return;
                        }
                    }
                    slotItem.TurnToAir();
                    SpawnDroppedStampedItem(owner, info);
                    return;
                }
                else
                {
                    slotItem.TurnToAir();
                    SpawnDroppedStampedItem(owner, info);
                    return;
                }
            }

            slotItem.TurnToAir();
        }
    }
}
