using System;
using System.Collections.Generic;
using System.IO;
using JoJoStands.Buffs.Debuffs;
using JoJoStands.Buffs.ItemBuff;
using JoJoStands.Config;
using JoJoStands.Items;
using JoJoStands.Networking;
using JoJoStands.NPCs;
using JoJoStands.Projectiles;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;

namespace JoJoStands.Players
{
    public class CreamStarterNetSystem : ModSystem
    {
        public override void Load()
        {
            CreamStarterPacketHandler.GameplayPacketHook = CreamStarterPlayer.HandleGameplayPacket;
        }

        public override void Unload()
        {
            CreamStarterPacketHandler.GameplayPacketHook = null;
        }
    }

    public class CreamStarterPlayer : ModPlayer
    {
        private static readonly Color SkinDustLight = new Color(242, 198, 164);
        private static readonly Color SkinDustMid = new Color(224, 168, 134);

        public float Reserve { get; private set; } = 12f;
        public float Deployed { get; private set; } = 0f;
        public int CurrentStandTier { get; private set; } = 1;
        public float TotalPool => CreamStarterTuning.PoolMaxByTier[CreamStarterTuning.TierIndex(CurrentStandTier)];
        public bool IsOverdrawing { get; private set; }
        public bool IsLiquefyActive { get; private set; }
        public bool IsLiquefied => IsLiquefyActive || _compressedInGap;
        public bool IsFleshMaskSpotted { get; private set; }

        public int SeverCooldown { get; private set; }
        public int FleshMaskCooldown { get; private set; }
        public int FleshPatchCooldown { get; private set; }

        public int SeverChannelTimer { get; private set; }
        public int MaskChannelTimer { get; private set; }
        public int LiquefyChannelTimer { get; private set; }
        public int FaceCoverChargeDisplayTicks { get; private set; }

        public int ActiveFleshMaskTier = 1;
        public int ActivePatchTier = 1;
        public float ActivePatchEffectiveness = 1f;

        private bool _initializedPool = false;
        private int _overdrawDisplayTimer = 0;
        private int _hintCooldownTimer = 0;
        private int _absorbTickTimer = 0;
        private int _severTargetWhoAmI = -1;
        private int _maskHoldTicks = 0;
        private bool _maskHintShownThisHold = false;
        private bool _secondSpecialHeld = false;
        private bool _liquefyToggledThisHold = false;
        private bool _suppressSecondSpecialUntilRelease = false;
        private bool _compressedInGap = false;
        private float _patchHealAccumulator = 0f;
        private float _sprayUnitAccumulator = 0f;
        private int _heldCreamStarterFrames = 0;
        private int _lastHeldTier = 1;
        private bool _lastHeldIsOwner = true;
        private float _lastHeldEffectiveness = 1f;
        private bool _rmbActiveLastTick = false;
        private int _syncFleshTimer = 0;
        private bool _wasFleshMaskSpotted = false;
        private int _spottedAlertCooldown = 0;

        private readonly List<int> _attachedFaceCoverNpcs = new List<int>();

        public bool HasCreamStarterEquippedOut()
        {
            MyPlayer mPlayer = Player.GetModPlayer<MyPlayer>();
            return mPlayer.standOut && mPlayer.standName == "CreamStarter" && mPlayer.standTier >= 1;
        }

        public override void OnEnterWorld()
        {
            SyncPoolTierFromSlot();
            if (!_initializedPool)
            {
                Reserve = TotalPool;
                Deployed = 0f;
                _initializedPool = true;
            }
            IsLiquefyActive = false;
            _compressedInGap = false;
            ReleaseAllFaceCovers();
        }

        public override void OnRespawn()
        {
            SyncPoolTierFromSlot();
            Reserve = TotalPool;
            Deployed = 0f;
            _initializedPool = true;
            IsOverdrawing = false;
            IsLiquefyActive = false;
            _compressedInGap = false;
            _overdrawDisplayTimer = 0;
            ReleaseAllFaceCovers();
        }

        public override void UpdateDead()
        {
            ReleaseAllFaceCovers();
            Deployed = 0f;
            SeverChannelTimer = 0;
            MaskChannelTimer = 0;
            LiquefyChannelTimer = 0;
            FaceCoverChargeDisplayTicks = 0;
            _maskHoldTicks = 0;
            IsOverdrawing = false;
            IsLiquefyActive = false;
            _suppressSecondSpecialUntilRelease = false;
            _compressedInGap = false;
        }

        public override void ResetEffects()
        {
            if (_overdrawDisplayTimer > 0)
                _overdrawDisplayTimer--;
            else
                IsOverdrawing = false;
        }

        public override void PreUpdate()
        {
            SyncPoolTierFromSlot();

            if (_hintCooldownTimer > 0) _hintCooldownTimer--;
            if (SeverCooldown > 0) SeverCooldown--;
            if (FleshMaskCooldown > 0) FleshMaskCooldown--;
            if (FleshPatchCooldown > 0) FleshPatchCooldown--;
            if (_heldCreamStarterFrames > 0)
                _heldCreamStarterFrames--;
            if (_spottedAlertCooldown > 0)
                _spottedAlertCooldown--;

            UpdateFleshMaskDisguise();

            if (_rmbActiveLastTick && (!Main.mouseRight || Player.whoAmI != Main.myPlayer || Player.HeldItem.type != ModContent.ItemType<CreamStarterItem>()))
            {
                // Release RMB: leave Face Cover lingering for its charged duration and sync final remaining ticks.
                if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
                    SyncAttachedFaceCoverLingers();
                FaceCoverChargeDisplayTicks = 0;
                _rmbActiveLastTick = false;
            }

            if (IsLiquefyActive)
            {
                if (Player.whoAmI == Main.myPlayer)
                {
                    if (!HasCreamStarterEquippedOut() || Player.dead)
                    {
                        SetLiquefyActive(false);
                    }
                    else
                    {
                        Reserve = Math.Max(0f, Reserve - (CreamStarterTuning.LiquefyDrainPerSecond / 60f));
                        if (Reserve <= 0f)
                            SetLiquefyActive(false);
                    }
                }

                if (IsLiquefyActive)
                {
                    Player.AddBuff(ModContent.BuffType<LiquefiedBuff>(), 2);
                    Player.GetModPlayer<MyPlayer>().canStandBasicAttack = false;
                }
            }
            else if (_compressedInGap)
            {
                // Try restoring normal 20x42 collision once out of tight 1-tile hole.
                Vector2 standingPos = Player.position - new Vector2(4f, 30f);
                if (!Collision.SolidCollision(standingPos, 20, 42))
                {
                    Player.position = standingPos;
                    _compressedInGap = false;
                }
                else
                {
                    Player.moveSpeed *= 0.7f;
                    Player.GetModPlayer<MyPlayer>().canStandBasicAttack = false;
                }
            }
            if (Player.whoAmI == Main.myPlayer || Main.netMode == NetmodeID.SinglePlayer)
                ReconcileDeployedFlesh();

            if (!HasCreamStarterEquippedOut())
            {
                if (_attachedFaceCoverNpcs.Count > 0)
                    ReleaseAllFaceCovers();
                if (Deployed > 0f)
                    ReturnDeployedFlesh(Deployed);
            }

            if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            {
                _syncFleshTimer++;
                if (_syncFleshTimer >= 20)
                {
                    _syncFleshTimer = 0;
                    BroadcastFleshSupply();
                }
            }
        }
        public override void PostUpdateRunSpeeds()
        {
            if (IsLiquefyActive)
            {
                Player.maxRunSpeed += CreamStarterTuning.LiquefyMaxRunSpeedBonus;
                Player.accRunSpeed += CreamStarterTuning.LiquefyMaxRunSpeedBonus;
            }
        }

        public override void PreUpdateMovement()
        {
            if (IsLiquefied)
            {
                if (Player.width != 12 || Player.height != 12)
                {
                    Player.position.X += (Player.width - 12) * 0.5f;
                    Player.position.Y += Player.height - 12;
                }
                Player.width = 12;
                Player.height = 12;
                Player.stairFall = true;
            }
        }
        public override void DrawEffects(PlayerDrawSet drawInfo, ref float r, ref float g, ref float b, ref float a, ref bool fullBright)
        {
            if (Player.HasBuff(ModContent.BuffType<FleshMaskBuff>()) && !IsFleshMaskSpotted)
            {
                a *= 0.65f;
                r *= 0.95f;
                g *= 0.88f;
                b *= 0.88f;
            }
        }

        public override void HideDrawLayers(PlayerDrawSet drawInfo)
        {
            if (!IsLiquefied)
                return;

            PlayerDrawLayer blobLayer = ModContent.GetInstance<CreamStarterBlobLayer>();
            foreach (PlayerDrawLayer layer in PlayerDrawLayerLoader.Layers)
            {
                if (layer != blobLayer)
                    layer.Hide();
            }
        }

        public override void ModifyHurt(ref Player.HurtModifiers modifiers)
        {
            if (IsLiquefyActive)
                modifiers.FinalDamage *= CreamStarterTuning.LiquefyDamageMultiplier;
        }

        public override bool CanUseItem(Item item)
        {
            if (IsLiquefied)
                return false;

            return base.CanUseItem(item);
        }

        public void OnHoldingCreamStarter(Item item, bool isOwner, int tier, float effectiveness)
        {
            _heldCreamStarterFrames = 2;
            _lastHeldTier = tier;
            _lastHeldIsOwner = isOwner;
            _lastHeldEffectiveness = effectiveness;

            if (Player.whoAmI == Main.myPlayer && Main.mouseRight && !IsLiquefied)
            {
                _rmbActiveLastTick = true;
                TickFaceCoverHold(isOwner, tier, effectiveness);
            }
        }

        public bool CanUseSpray(bool isOwner)
        {
            if (isOwner)
                return Reserve > 0.01f || CanSpendOwnHp(1f);

            return CanSpendOwnHp(1f);
        }

        public bool CanUseFaceCover(bool isOwner, int tier, float effectiveness)
        {
            if (_attachedFaceCoverNpcs.Count > 0)
                return true;

            if (isOwner)
                return Reserve >= CreamStarterTuning.FaceCoverCostPerTarget;

            return CanSpendOwnHp(CreamStarterTuning.FaceCoverCostPerTarget);
        }

        public void ExecuteHeldWeaponUse(Item item, bool isOwner, int tier, float effectiveness, bool isRmb)
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            if (isRmb)
            {
                _rmbActiveLastTick = true;
                TickFaceCoverHold(isOwner, tier, effectiveness);
                return;
            }

            int idx = CreamStarterTuning.TierIndex(tier);
            MyPlayer mPlayer = Player.GetModPlayer<MyPlayer>();
            int actualUseTime = Math.Max(2, CreamStarterTuning.UseTimeByTier[idx] - mPlayer.standSpeedBoosts);
            float shotUnits = CreamStarterTuning.SprayCostPerSecond * (actualUseTime / 60f);

            bool paidFromReserve = false;
            if (isOwner)
            {
                if (!TrySpendReserveOrOverdraw(shotUnits, allowOverdraw: true, out paidFromReserve))
                    return;
            }
            else
            {
                if (!TrySpendOwnHp(shotUnits))
                    return;
            }

            Vector2 baseDir = Main.MouseWorld - Player.Center;
            if (baseDir == Vector2.Zero)
                baseDir = new Vector2(Player.direction, 0f);
            baseDir.Normalize();
            float angle = baseDir.ToRotation() + Main.rand.NextFloat(-CreamStarterTuning.SpraySpreadRadians, CreamStarterTuning.SpraySpreadRadians);
            Vector2 vel = angle.ToRotationVector2() * CreamStarterTuning.SprayProjectileSpeed;
            Vector2 nozzlePos = Player.Center + baseDir * 20f;
            for (int i = 0; i < 3; i++)
            {
                Vector2 mistVel = vel * Main.rand.NextFloat(0.45f, 0.85f);
                int d = Dust.NewDust(nozzlePos - new Vector2(4f), 8, 8, DustID.TintableDust, mistVel.X, mistVel.Y, 25, new Color(252, 222, 194), 1.15f);
                Main.dust[d].noGravity = true;
            }

            int damage = (int)(CreamStarterTuning.DamageByTier[idx] * mPlayer.standDamageBoosts * effectiveness);
            int projIdx = Projectile.NewProjectile(
                Player.GetSource_ItemUse(item),
                nozzlePos,
                vel,
                ModContent.ProjectileType<FleshSprayDroplet>(),
                Math.Max(1, damage),
                1f,
                Player.whoAmI,
                ai0: tier,
                ai1: paidFromReserve ? shotUnits : 0f,
                ai2: effectiveness);
            if (projIdx >= 0 && projIdx < Main.maxProjectiles)
                Main.projectile[projIdx].netUpdate = true;

            SoundEngine.PlaySound(SoundID.Item13 with { Volume = 0.35f, Pitch = 0.25f }, Player.Center);
        }

        public override void ProcessTriggers(TriggersSet triggersSet)
        {
            if (Player.whoAmI != Main.myPlayer)
                return;

            bool specialHeld = JoJoStands.SpecialHotKey.Current;
            bool secondSpecialJustPressed = JoJoStands.SecondSpecialHotKey.JustPressed;
            bool secondSpecialHeld = JoJoStands.SecondSpecialHotKey.Current;
            if (_suppressSecondSpecialUntilRelease)
            {
                if (!secondSpecialHeld)
                    _suppressSecondSpecialUntilRelease = false;
                _secondSpecialHeld = false;
                _liquefyToggledThisHold = false;
                LiquefyChannelTimer = 0;
            }

            // Allow leaving Blob mode manually at any time with Second Special without triggering Flesh Patch.
            if (IsLiquefyActive)
            {
                SeverChannelTimer = 0;
                MaskChannelTimer = 0;
                LiquefyChannelTimer = 0;
                _maskHoldTicks = 0;
                _secondSpecialHeld = false;
                if (secondSpecialJustPressed)
                {
                    _suppressSecondSpecialUntilRelease = true;
                    _liquefyToggledThisHold = true;
                    SetLiquefyActive(false);
                }
                return;
            }

            bool holdingItem = Player.HeldItem.type == ModContent.ItemType<CreamStarterItem>();

            if (!holdingItem)
            {
                SeverChannelTimer = 0;
                MaskChannelTimer = 0;
                LiquefyChannelTimer = 0;
                _maskHoldTicks = 0;
                _maskHintShownThisHold = false;
                _secondSpecialHeld = false;

                if (HasCreamStarterEquippedOut() && (JoJoStands.SpecialHotKey.JustPressed || secondSpecialJustPressed))
                    ShowThrottledHint("Hold Cream Starter to use its abilities!", Color.Orange);
                return;
            }

            if (!_lastHeldIsOwner)
            {
                SeverChannelTimer = 0;
                MaskChannelTimer = 0;
                LiquefyChannelTimer = 0;
                _maskHoldTicks = 0;
                if (JoJoStands.SpecialHotKey.JustPressed || secondSpecialJustPressed)
                    ShowThrottledHint("Only the Stand owner can use Special abilities.", Color.Orange);
                return;
            }

            int tier = Math.Clamp(_lastHeldTier, 1, 4);

            // Special Key: Absorb / Sever (tier-scaled range) or Flesh Mask (requires hold past MaskIntentGraceTicks)
            if (specialHeld && !IsLiquefied)
            {
                NPC touchTarget = FindAbsorbTarget(tier);
                if (touchTarget != null)
                {
                    MaskChannelTimer = 0;
                    _maskHoldTicks = 0;
                    _maskHintShownThisHold = false;
                    TickAbsorbAndSever(touchTarget, tier);
                }
                else
                {
                    SeverChannelTimer = 0;
                    _severTargetWhoAmI = -1;
                    TickFleshMaskChannel(tier);
                }
            }
            else
            {
                SeverChannelTimer = 0;
                MaskChannelTimer = 0;
                _maskHoldTicks = 0;
                _maskHintShownThisHold = false;
                _absorbTickTimer = 0;
                _severTargetWhoAmI = -1;
            }

            if (_suppressSecondSpecialUntilRelease)
                return;

            // Second Special Key: Patch (tap) / Liquefy (Tier 4 hold)
            if (tier < 4)
            {
                LiquefyChannelTimer = 0;
                if (secondSpecialJustPressed && !IsLiquefied)
                    TryCastFleshPatch(tier, _lastHeldEffectiveness);
            }
            else
            {
                if (secondSpecialHeld && !IsLiquefied)
                {
                    if (!_secondSpecialHeld)
                    {
                        _secondSpecialHeld = true;
                        _liquefyToggledThisHold = false;
                        LiquefyChannelTimer = 0;
                    }

                    if (!_liquefyToggledThisHold)
                    {
                        LiquefyChannelTimer++;
                        SpawnInwardTelegraphDust(Player.Center, 36f, SkinDustLight, 2);
                        if (LiquefyChannelTimer >= CreamStarterTuning.LiquefyChannelTicks)
                        {
                            _liquefyToggledThisHold = true;
                            LiquefyChannelTimer = 0;
                            TryActivateLiquefy();
                        }
                    }
                }
                else if (_secondSpecialHeld)
                {
                    if (!_liquefyToggledThisHold && !IsLiquefied)
                        TryCastFleshPatch(tier, _lastHeldEffectiveness);

                    _secondSpecialHeld = false;
                    _liquefyToggledThisHold = false;
                    LiquefyChannelTimer = 0;
                }
            }
        }

        private float GetFaceCoverRangePx(int tier)
        {
            int idx = CreamStarterTuning.TierIndex(tier);
            return (CreamStarterTuning.FaceCoverAimRangeTilesByTier[idx] * 16f) + Player.GetModPlayer<MyPlayer>().standRangeBoosts;
        }

        private float GetAbsorbRangePx(int tier)
        {
            int idx = CreamStarterTuning.TierIndex(tier);
            return (CreamStarterTuning.AbsorbRangeTilesByTier[idx] * 16f) + Player.GetModPlayer<MyPlayer>().standRangeBoosts;
        }

        private void TickFaceCoverHold(bool isOwner, int tier, float effectiveness)
        {
            int idx = CreamStarterTuning.TierIndex(tier);
            int maxTargets = CreamStarterTuning.FaceCoverMaxTargetsByTier[idx];
            float maxRangePx = GetFaceCoverRangePx(tier);

            for (int i = _attachedFaceCoverNpcs.Count - 1; i >= 0; i--)
            {
                int npcId = _attachedFaceCoverNpcs[i];
                if (npcId < 0 || npcId >= Main.maxNPCs || !Main.npc[npcId].active ||
                    !Main.npc[npcId].GetGlobalNPC<CreamStarterGlobalNPC>().HasFaceCover)
                {
                    _attachedFaceCoverNpcs.RemoveAt(i);
                }
            }

            // Charge linger duration on already attached Face Covers & spawn tether telegraph
            int maxChargedRemaining = 0;
            for (int i = 0; i < _attachedFaceCoverNpcs.Count; i++)
            {
                NPC target = Main.npc[_attachedFaceCoverNpcs[i]];
                CreamStarterGlobalNPC gNpc = target.GetGlobalNPC<CreamStarterGlobalNPC>();
                gNpc.ChargeFaceCoverLinger(CreamStarterTuning.FaceCoverLingerTicksPerHoldTick, CreamStarterTuning.FaceCoverMaxLingerTicks);
                if (gNpc.FaceCoverTimeoutRemaining > maxChargedRemaining)
                    maxChargedRemaining = gNpc.FaceCoverTimeoutRemaining;

                SpawnTetherTelegraph(Player.Center, target.Center, SkinDustMid);
            }
            FaceCoverChargeDisplayTicks = maxChargedRemaining;

            // Telegraph aim ring around hovered candidate
            NPC hoveredCandidate = FindFaceCoverCandidate(maxRangePx);
            if (hoveredCandidate != null)
                SpawnRingTelegraph(hoveredCandidate.Center, Math.Max(hoveredCandidate.width, hoveredCandidate.height) * 0.65f, SkinDustLight, 6);

            if (_attachedFaceCoverNpcs.Count >= maxTargets || hoveredCandidate == null)
                return;

            bool fromReserve = false;
            if (isOwner)
            {
                if (Reserve < CreamStarterTuning.FaceCoverCostPerTarget)
                {
                    ShowThrottledHint("Not enough Reserve flesh for Face Cover!", Color.Orange);
                    return;
                }
                Reserve -= CreamStarterTuning.FaceCoverCostPerTarget;
                Deployed = Math.Min(TotalPool, Deployed + CreamStarterTuning.FaceCoverCostPerTarget);
                fromReserve = true;
            }
            else
            {
                if (!TrySpendOwnHp(CreamStarterTuning.FaceCoverCostPerTarget))
                    return;
            }

            _attachedFaceCoverNpcs.Add(hoveredCandidate.whoAmI);
            CreamStarterGlobalNPC attachedGlobal = hoveredCandidate.GetGlobalNPC<CreamStarterGlobalNPC>();
            attachedGlobal.AttachFaceCover(Player.whoAmI, tier, effectiveness, fromReserve);
            FaceCoverChargeDisplayTicks = Math.Max(FaceCoverChargeDisplayTicks, attachedGlobal.FaceCoverTimeoutRemaining);

            if (Main.netMode == NetmodeID.MultiplayerClient)
                SendFaceCoverPacket(hoveredCandidate.whoAmI, tier, effectiveness, fromReserve, attach: true, attachedGlobal.FaceCoverTimeoutRemaining);

            SoundEngine.PlaySound(SoundID.NPCHit13 with { Volume = 0.5f }, hoveredCandidate.Center);
        }

        private NPC FindFaceCoverCandidate(float maxRangePx)
        {
            NPC best = null;
            float bestCursorDist = 150f;
            for (int n = 0; n < Main.maxNPCs; n++)
            {
                NPC npc = Main.npc[n];
                if (!npc.active || npc.friendly || npc.immortal || npc.dontTakeDamage || npc.lifeMax <= 5)
                    continue;
                if (_attachedFaceCoverNpcs.Contains(n))
                    continue;
                if (npc.GetGlobalNPC<CreamStarterGlobalNPC>().HasFaceCover)
                    continue;
                if (Vector2.Distance(Player.Center, npc.Center) > maxRangePx)
                    continue;

                float cursorDist = Vector2.Distance(Main.MouseWorld, npc.Center);
                if (cursorDist < bestCursorDist)
                {
                    bestCursorDist = cursorDist;
                    best = npc;
                }
            }
            return best;
        }

        private void SyncAttachedFaceCoverLingers()
        {
            for (int i = 0; i < _attachedFaceCoverNpcs.Count; i++)
            {
                int npcId = _attachedFaceCoverNpcs[i];
                if (npcId >= 0 && npcId < Main.maxNPCs && Main.npc[npcId].active)
                {
                    CreamStarterGlobalNPC gNpc = Main.npc[npcId].GetGlobalNPC<CreamStarterGlobalNPC>();
                    if (gNpc.HasFaceCover)
                        SendFaceCoverPacket(npcId, gNpc.FaceCoverTier, gNpc.FaceCoverEffectiveness, gNpc.FaceCoverFromReserve, attach: true, gNpc.FaceCoverTimeoutRemaining);
                }
            }
        }

        private void UpdateFleshMaskDisguise()
        {
            if (!Player.HasBuff(ModContent.BuffType<FleshMaskBuff>()))
            {
                IsFleshMaskSpotted = false;
                _wasFleshMaskSpotted = false;
                return;
            }

            int idx = CreamStarterTuning.TierIndex(ActiveFleshMaskTier);
            float detectionRadiusPx = CreamStarterTuning.FleshMaskDetectionRadiusTilesByTier[idx] * 16f;

            bool enemyNearby = false;
            for (int n = 0; n < Main.maxNPCs; n++)
            {
                NPC npc = Main.npc[n];
                if (npc.active && !npc.friendly && npc.lifeMax > 5 && !npc.immortal && !npc.dontTakeDamage)
                {
                    if (Vector2.Distance(Player.Center, npc.Center) <= detectionRadiusPx)
                    {
                        enemyNearby = true;
                        break;
                    }
                }
            }

            if (enemyNearby)
            {
                IsFleshMaskSpotted = true;
                if (!_wasFleshMaskSpotted && _spottedAlertCooldown <= 0)
                {
                    _spottedAlertCooldown = 75;
                    SoundEngine.PlaySound(SoundID.DoubleJump with { Volume = 0.35f, Pitch = 0.6f }, Player.Center);
                    for (int i = 0; i < 7; i++)
                    {
                        int d = Dust.NewDust(Player.TopLeft - new Vector2(0f, 10f), Player.width, 8, DustID.Torch, 0f, -1.2f, 0, default, 1.15f);
                        Main.dust[d].noGravity = true;
                    }
                }
            }
            else
            {
                IsFleshMaskSpotted = false;
                Player.aggro -= CreamStarterTuning.FleshMaskAggroReductionByTier[idx];
            }

            _wasFleshMaskSpotted = enemyNearby;
        }

        private void ReleaseAllFaceCovers()
        {
            for (int i = 0; i < _attachedFaceCoverNpcs.Count; i++)
            {
                int npcId = _attachedFaceCoverNpcs[i];
                if (npcId >= 0 && npcId < Main.maxNPCs && Main.npc[npcId].active)
                {
                    Main.npc[npcId].GetGlobalNPC<CreamStarterGlobalNPC>().ReleaseFaceCover(Main.npc[npcId], returnDeployed: true);
                    if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
                        SendFaceCoverPacket(npcId, 1, 1f, false, attach: false, 0);
                }
            }
            _attachedFaceCoverNpcs.Clear();
            FaceCoverChargeDisplayTicks = 0;
        }

        private NPC FindAbsorbTarget(int tier)
        {
            NPC best = null;
            float maxDist = GetAbsorbRangePx(tier);
            float bestDist = maxDist;

            for (int n = 0; n < Main.maxNPCs; n++)
            {
                NPC npc = Main.npc[n];
                if (!npc.active || npc.friendly || npc.immortal || npc.dontTakeDamage || npc.lifeMax <= 5)
                    continue;
                float dist = Vector2.Distance(Player.Center, npc.Center);
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    best = npc;
                }
            }
            return best;
        }

        private void TickAbsorbAndSever(NPC target, int tier)
        {
            int idx = CreamStarterTuning.TierIndex(tier);
            float gainPerTick = CreamStarterTuning.AbsorbRatePerSecondByTier[idx] / 60f;
            AddReserve(gainPerTick);

            // Absorb siphon stream & range telegraph
            if (Main.GameUpdateCount % 2 == 0)
                SpawnTetherTelegraph(target.Center, Player.Center, SkinDustLight);
            if (Main.GameUpdateCount % 6 == 0)
                SpawnRingTelegraph(Player.Center, GetAbsorbRangePx(tier), SkinDustMid, 12);

            _absorbTickTimer++;
            if (_absorbTickTimer >= CreamStarterTuning.AbsorbTickInterval)
            {
                _absorbTickTimer = 0;
                int hitDmg = Math.Max(1, (int)(CreamStarterTuning.AbsorbTickDamage * Player.GetModPlayer<MyPlayer>().standDamageBoosts));
                target.SimpleStrikeNPC(hitDmg, Player.direction, false, 0f, DamageClass.Generic);
            }

            if (tier >= 3 && SeverCooldown <= 0)
            {
                if (_severTargetWhoAmI != target.whoAmI)
                {
                    _severTargetWhoAmI = target.whoAmI;
                    SeverChannelTimer = 0;
                }

                SeverChannelTimer++;
                float progress = Math.Clamp(SeverChannelTimer / (float)CreamStarterTuning.SeverChannelTicks, 0f, 1f);
                float startRadius = Math.Max(target.width, target.height) * 0.9f + 16f;
                float currentRadius = MathHelper.Lerp(startRadius, 6f, progress);
                SpawnRingTelegraph(target.Center, currentRadius, new Color(220, 75, 85), 6);

                if (SeverChannelTimer >= CreamStarterTuning.SeverChannelTicks)
                {
                    SeverChannelTimer = 0;
                    SeverCooldown = ScaleCooldown(CreamStarterTuning.SeverCooldownTicks);
                    int burstDmg = Math.Max(1, (int)(CreamStarterTuning.DamageByTier[idx] * 2f * Player.GetModPlayer<MyPlayer>().standDamageBoosts));
                    target.SimpleStrikeNPC(burstDmg, Player.direction, true, 4f, DamageClass.Generic);
                    target.AddBuff(ModContent.BuffType<SeveredDebuff>(), CreamStarterTuning.SeverDebuffTicks);
                    AddReserve(CreamStarterTuning.SeverGainUnits);
                    SpawnSlashTelegraph(target.Center);
                    SoundEngine.PlaySound(SoundID.Item71, target.Center);
                }
            }
            else
            {
                SeverChannelTimer = 0;
            }
        }

        private void TickFleshMaskChannel(int tier)
        {
            _maskHoldTicks++;
            if (_maskHoldTicks < CreamStarterTuning.MaskIntentGraceTicks)
                return;

            if (FleshMaskCooldown > 0)
            {
                MaskChannelTimer = 0;
                if (!_maskHintShownThisHold)
                {
                    _maskHintShownThisHold = true;
                    ShowThrottledHint($"Flesh Mask on cooldown ({Math.Ceiling(FleshMaskCooldown / 60f)}s).", Color.Orange);
                }
                return;
            }

            if (Reserve < CreamStarterTuning.FleshMaskCost)
            {
                MaskChannelTimer = 0;
                if (!_maskHintShownThisHold)
                {
                    _maskHintShownThisHold = true;
                    ShowThrottledHint("Need 3 Reserve units to make a Flesh Mask!", Color.Orange);
                }
                return;
            }

            MaskChannelTimer++;
            SpawnInwardTelegraphDust(Player.Center, 44f, SkinDustLight, 2);

            if (MaskChannelTimer >= CreamStarterTuning.FleshMaskChannelTicks)
            {
                MaskChannelTimer = 0;
                _maskHoldTicks = 0;
                Reserve = Math.Max(0f, Reserve - CreamStarterTuning.FleshMaskCost);
                FleshMaskCooldown = ScaleCooldown(CreamStarterTuning.FleshMaskCooldownTicks);
                SpawnFleshMaskDrop(tier);
                SpawnRingTelegraph(Player.Center, 36f, SkinDustLight, 14);
                SoundEngine.PlaySound(SoundID.Grab, Player.Center);
            }
        }

        private void SpawnFleshMaskDrop(int tier)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                ModPacket packet = ModNetHandler.CreamStarterSync.CreateGameplayPacket(CreamStarterPacketHandler.SyncCreamStarterAbility);
                packet.Write((byte)0);
                packet.Write((byte)Player.whoAmI);
                packet.Write((byte)tier);
                packet.Send();
                return;
            }

            SpawnFleshMaskDropServer(Player, tier);
        }

        private static void SpawnFleshMaskDropServer(Player owner, int tier)
        {
            int itemIdx = Item.NewItem(owner.GetSource_FromThis(), owner.Bottom, ModContent.ItemType<FleshMaskItem>(), 1, noBroadcast: false);
            if (itemIdx >= 0 && itemIdx < Main.maxItems && Main.item[itemIdx].ModItem is FleshMaskItem mask)
            {
                mask.MaskTier = Math.Clamp(tier, 1, 4);
                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncItem, -1, -1, null, itemIdx);
            }
        }

        private void TryCastFleshPatch(int tier, float effectiveness)
        {
            if (FleshPatchCooldown > 0)
            {
                ShowThrottledHint($"Flesh Patch on cooldown ({Math.Ceiling(FleshPatchCooldown / 60f)}s).", Color.Orange);
                return;
            }

            if (!TrySpendReserveOrOverdraw(CreamStarterTuning.PatchCost, allowOverdraw: true, out _))
            {
                ShowThrottledHint("Not enough Flesh Supply or HP to use Flesh Patch!", Color.Red);
                return;
            }

            int idx = CreamStarterTuning.TierIndex(tier);
            FleshPatchCooldown = ScaleCooldown(CreamStarterTuning.PatchCooldownTicksByTier[idx]);

            Player target = FindPatchTargetPlayer() ?? Player;
            if (target.whoAmI == Player.whoAmI || Main.netMode == NetmodeID.SinglePlayer)
            {
                target.GetModPlayer<CreamStarterPlayer>().ApplyFleshPatch(tier, effectiveness);
            }
            else
            {
                ModPacket packet = ModNetHandler.CreamStarterSync.CreateGameplayPacket(CreamStarterPacketHandler.SyncCreamStarterAbility);
                packet.Write((byte)1);
                packet.Write((byte)target.whoAmI);
                packet.Write((byte)tier);
                packet.Write(effectiveness);
                packet.Send();
            }

            SpawnRingTelegraph(target.Center, 34f, SkinDustLight, 16);
            SoundEngine.PlaySound(SoundID.Item4, target.Center);
        }

        private Player FindPatchTargetPlayer()
        {
            Player best = null;
            float bestCursorDist = 96f;
            float maxRangePx = CreamStarterTuning.PatchAimRangeTiles * 16f;

            for (int p = 0; p < Main.maxPlayers; p++)
            {
                Player other = Main.player[p];
                if (!other.active || other.dead || other.whoAmI == Player.whoAmI)
                    continue;
                if (Vector2.Distance(Player.Center, other.Center) > maxRangePx)
                    continue;

                float d = Vector2.Distance(Main.MouseWorld, other.Center);
                if (d < bestCursorDist)
                {
                    bestCursorDist = d;
                    best = other;
                }
            }
            return best;
        }

        public void ApplyFleshPatch(int tier, float effectiveness)
        {
            ActivePatchTier = Math.Clamp(tier, 1, 4);
            ActivePatchEffectiveness = effectiveness;
            _patchHealAccumulator = 0f;
            Player.AddBuff(ModContent.BuffType<FleshPatchBuff>(), CreamStarterTuning.PatchDurationTicks);
        }

        public void TickFleshPatchBuff()
        {
            int idx = CreamStarterTuning.TierIndex(ActivePatchTier);
            float totalHeal = Player.statLifeMax2 * CreamStarterTuning.PatchHealRatioByTier[idx] * ActivePatchEffectiveness;
            _patchHealAccumulator += totalHeal / CreamStarterTuning.PatchDurationTicks;
            if (_patchHealAccumulator >= 1f)
            {
                int healAmount = (int)_patchHealAccumulator;
                _patchHealAccumulator -= healAmount;
                if (Player.statLife < Player.statLifeMax2)
                {
                    int actual = Math.Min(healAmount, Player.statLifeMax2 - Player.statLife);
                    Player.statLife += actual;
                    if (actual > 0 && Player.whoAmI == Main.myPlayer)
                        Player.HealEffect(actual);
                }
            }
        }

        private void TryActivateLiquefy()
        {
            if (Reserve < CreamStarterTuning.LiquefyMinReserveToEnter)
            {
                ShowThrottledHint($"Liquefy requires at least {(int)CreamStarterTuning.LiquefyMinReserveToEnter} Reserve units (no overdraw)!", Color.Orange);
                return;
            }

            SetLiquefyActive(true);
            SpawnRingTelegraph(Player.Center, 32f, SkinDustMid, 16);
            SoundEngine.PlaySound(SoundID.Item21, Player.Center);
        }

        private void SetLiquefyActive(bool active)
        {
            if (IsLiquefyActive == active)
                return;

            if (active)
            {
                IsLiquefyActive = true;
                _compressedInGap = false;
                Player.AddBuff(ModContent.BuffType<LiquefiedBuff>(), 2);
            }
            else
            {
                IsLiquefyActive = false;
                Player.ClearBuff(ModContent.BuffType<LiquefiedBuff>());
                Vector2 standingPos = Player.position - new Vector2(4f, 30f);
                if (Collision.SolidCollision(standingPos, 20, 42))
                {
                    _compressedInGap = true;
                    ShowThrottledHint("In tight space - move to open ground to solidify!", Color.Orange);
                }
                else
                {
                    Player.position = standingPos;
                    _compressedInGap = false;
                }
            }

            if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            {
                ModPacket packet = ModNetHandler.CreamStarterSync.CreateGameplayPacket(CreamStarterPacketHandler.SyncCreamStarterAbility);
                packet.Write((byte)3);
                packet.Write((byte)Player.whoAmI);
                packet.Write(IsLiquefyActive);
                packet.Send();
            }
        }

        public void ApplyFleshMaskTier(int tier)
        {
            ActiveFleshMaskTier = Math.Clamp(tier, 1, 4);
        }
        public float TryLockDeployedFromSpray(float units)
        {
            float availableSpace = Math.Max(0f, TotalPool - Reserve - Deployed);
            float lockAmt = Math.Min(units, availableSpace);
            if (lockAmt <= 0.0001f)
                return 0f;

            Deployed += lockAmt;
            return lockAmt;
        }

        public void ReturnDeployedFlesh(float units)
        {
            if (units <= 0f)
                return;

            float returned = Math.Min(units, Deployed);
            Deployed = Math.Max(0f, Deployed - returned);
            if (Deployed < 0.01f)
                Deployed = 0f;
            AddReserve(returned);
        }

        private void ReconcileDeployedFlesh()
        {
            if (Deployed <= 0f)
                return;

            int fleshedType = ModContent.BuffType<FleshedDebuff>();
            float liveDeployed = 0f;

            for (int n = 0; n < Main.maxNPCs; n++)
            {
                NPC npc = Main.npc[n];
                if (!npc.active || npc.life <= 0)
                    continue;

                CreamStarterGlobalNPC gNpc = npc.GetGlobalNPC<CreamStarterGlobalNPC>();
                if (gNpc.FleshedOwnerWhoAmI == Player.whoAmI && gNpc.FleshedDeployedAmount > 0f)
                {
                    if (npc.HasBuff(fleshedType))
                        liveDeployed += gNpc.FleshedDeployedAmount;
                    else
                    {
                        gNpc.FleshedDeployedAmount = 0f;
                        gNpc.FleshedOwnerWhoAmI = -1;
                    }
                }

                if (gNpc.FaceCoverOwnerWhoAmI == Player.whoAmI && gNpc.HasFaceCover && gNpc.FaceCoverFromReserve)
                    liveDeployed += CreamStarterTuning.FaceCoverCostPerTarget;
            }

            if (Deployed > liveDeployed + 0.005f)
                ReturnDeployedFlesh(Deployed - liveDeployed);

            if (Deployed < 0.01f && liveDeployed <= 0f)
                Deployed = 0f;
        }

        public void AddReserve(float units)
        {
            if (units <= 0f)
                return;

            float maxReserve = Math.Max(0f, TotalPool - Deployed);
            Reserve = Math.Min(maxReserve, Reserve + units);
        }

        public bool TrySpendReserveOrOverdraw(float units, bool allowOverdraw, out bool paidFromReserve)
        {
            paidFromReserve = false;
            if (Reserve >= units)
            {
                Reserve -= units;
                paidFromReserve = true;
                return true;
            }

            if (!allowOverdraw)
                return false;

            float missing = units - Reserve;
            if (!CanSpendOwnHp(missing))
                return false;

            Reserve = 0f;
            SpendOwnHp(missing);
            IsOverdrawing = true;
            _overdrawDisplayTimer = 15;
            return true;
        }

        public bool CanSpendOwnHp(float units)
        {
            int minHp = (int)Math.Ceiling(Player.statLifeMax2 * CreamStarterTuning.OverdrawMinHpRatio);
            int hpCost = Math.Max(1, (int)Math.Ceiling(units * CreamStarterTuning.OverdrawHpPerUnit));
            return Player.statLife - hpCost >= minHp;
        }

        public bool TrySpendOwnHp(float units)
        {
            _sprayUnitAccumulator += units;
            int hpCost = (int)Math.Floor(_sprayUnitAccumulator * CreamStarterTuning.OverdrawHpPerUnit);
            if (hpCost <= 0)
                return CanSpendOwnHp(units);

            int minHp = (int)Math.Ceiling(Player.statLifeMax2 * CreamStarterTuning.OverdrawMinHpRatio);
            if (Player.statLife - hpCost < minHp)
                return false;

            _sprayUnitAccumulator -= hpCost / (float)CreamStarterTuning.OverdrawHpPerUnit;
            SpendOwnHpImmediate(hpCost);
            return true;
        }

        private void SpendOwnHp(float units)
        {
            int hpCost = Math.Max(1, (int)Math.Ceiling(units * CreamStarterTuning.OverdrawHpPerUnit));
            SpendOwnHpImmediate(hpCost);
        }

        private void SpendOwnHpImmediate(int hpCost)
        {
            int minHp = (int)Math.Ceiling(Player.statLifeMax2 * CreamStarterTuning.OverdrawMinHpRatio);
            int actual = Math.Min(hpCost, Math.Max(0, Player.statLife - minHp));
            if (actual <= 0)
                return;

            Player.statLife -= actual;
            CombatText.NewText(Player.getRect(), CombatText.DamagedFriendly, actual, false, true);
        }

        private int ScaleCooldown(int baseTicks)
        {
            float cdr = Math.Clamp(Player.GetModPlayer<MyPlayer>().standCooldownReduction, 0f, 0.5f);
            return Math.Max(1, (int)(baseTicks * (1f - cdr)));
        }

        private void SyncPoolTierFromSlot()
        {
            MyPlayer mPlayer = Player.GetModPlayer<MyPlayer>();
            if (mPlayer.StandSlot?.SlotItem != null && !mPlayer.StandSlot.SlotItem.IsAir &&
                mPlayer.StandSlot.SlotItem.ModItem is StandItemClass standItem &&
                standItem.StandIdentifierName == "CreamStarter")
            {
                int oldTier = CurrentStandTier;
                CurrentStandTier = Math.Clamp(standItem.StandTier, 1, 4);
                if (!_initializedPool)
                {
                    Reserve = TotalPool;
                    Deployed = 0f;
                    _initializedPool = true;
                }
                else if (CurrentStandTier != oldTier)
                {
                    Deployed = Math.Min(Deployed, TotalPool);
                    Reserve = Math.Clamp(Reserve, 0f, TotalPool - Deployed);
                }
            }
        }

        private static void SpawnTetherTelegraph(Vector2 from, Vector2 to, Color color)
        {
            for (int i = 0; i < 3; i++)
            {
                float t = Main.rand.NextFloat(0.1f, 0.95f);
                Vector2 pos = Vector2.Lerp(from, to, t);
                Vector2 vel = (to - from).SafeNormalize(Vector2.Zero) * 2.4f;
                int d = Dust.NewDust(pos, 2, 2, DustID.TintableDust, vel.X, vel.Y, 40, color, 1.0f);
                Main.dust[d].noGravity = true;
            }
        }

        private static void SpawnRingTelegraph(Vector2 center, float radius, Color color, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = MathHelper.TwoPi * i / count;
                Vector2 pos = center + angle.ToRotationVector2() * radius;
                int d = Dust.NewDust(pos, 2, 2, DustID.TintableDust, 0f, 0f, 40, color, 0.95f);
                Main.dust[d].noGravity = true;
                Main.dust[d].velocity = Vector2.Zero;
            }
        }

        private static void SpawnInwardTelegraphDust(Vector2 center, float radius, Color color, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = Main.rand.NextFloat(MathHelper.TwoPi);
                Vector2 pos = center + angle.ToRotationVector2() * radius;
                Vector2 vel = (center - pos) * 0.1f;
                int d = Dust.NewDust(pos, 2, 2, DustID.TintableDust, vel.X, vel.Y, 40, color, 1.1f);
                Main.dust[d].noGravity = true;
            }
        }

        private static void SpawnSlashTelegraph(Vector2 center)
        {
            for (int i = -6; i <= 6; i++)
            {
                Vector2 p1 = center + new Vector2(i * 4f, i * 4f);
                Vector2 p2 = center + new Vector2(i * 4f, -i * 4f);
                int d1 = Dust.NewDust(p1, 2, 2, DustID.Blood, 0f, 0f, 0, default, 1.4f);
                int d2 = Dust.NewDust(p2, 2, 2, DustID.Blood, 0f, 0f, 0, default, 1.4f);
                Main.dust[d1].noGravity = true;
                Main.dust[d2].noGravity = true;
            }
        }

        private void ShowThrottledHint(string text, Color color)
        {
            if (_hintCooldownTimer > 0)
                return;

            _hintCooldownTimer = 45;
            Main.NewText(text, color);
        }

        private void BroadcastFleshSupply()
        {
            ModPacket packet = ModNetHandler.CreamStarterSync.CreateGameplayPacket(CreamStarterPacketHandler.SyncFleshSupply);
            packet.Write((byte)Player.whoAmI);
            packet.Write(Reserve);
            packet.Write(Deployed);
            packet.Write(IsOverdrawing);
            packet.Send();
        }

        private void SendFaceCoverPacket(int npcWhoAmI, int tier, float effectiveness, bool fromReserve, bool attach, int remainingTicks)
        {
            ModPacket packet = ModNetHandler.CreamStarterSync.CreateGameplayPacket(CreamStarterPacketHandler.SyncCreamStarterAbility);
            packet.Write((byte)2);
            packet.Write(npcWhoAmI);
            packet.Write((byte)Player.whoAmI);
            packet.Write((byte)tier);
            packet.Write(effectiveness);
            packet.Write(fromReserve);
            packet.Write(attach);
            packet.Write(remainingTicks);
            packet.Send();
        }

        public static void HandleGameplayPacket(byte messageType, BinaryReader reader, int fromWho)
        {
            if (messageType == CreamStarterPacketHandler.SyncFleshSupply)
            {
                int whoAmI = reader.ReadByte();
                float reserve = reader.ReadSingle();
                float deployed = reader.ReadSingle();
                bool overdrawing = reader.ReadBoolean();

                if (whoAmI >= 0 && whoAmI < Main.maxPlayers && Main.player[whoAmI].active)
                {
                    CreamStarterPlayer cs = Main.player[whoAmI].GetModPlayer<CreamStarterPlayer>();
                    cs.Reserve = reserve;
                    cs.Deployed = deployed;
                    cs.IsOverdrawing = overdrawing;
                }

                if (Main.netMode == NetmodeID.Server)
                {
                    ModPacket fwd = ModNetHandler.CreamStarterSync.CreateGameplayPacket(CreamStarterPacketHandler.SyncFleshSupply);
                    fwd.Write((byte)whoAmI);
                    fwd.Write(reserve);
                    fwd.Write(deployed);
                    fwd.Write(overdrawing);
                    fwd.Send(-1, fromWho);
                }
                return;
            }

            if (messageType == CreamStarterPacketHandler.SyncCreamStarterAbility)
            {
                byte subType = reader.ReadByte();
                if (subType == 0)
                {
                    int ownerIdx = reader.ReadByte();
                    int tier = reader.ReadByte();
                    if (Main.netMode == NetmodeID.Server && ownerIdx >= 0 && ownerIdx < Main.maxPlayers && Main.player[ownerIdx].active)
                        SpawnFleshMaskDropServer(Main.player[ownerIdx], tier);
                }
                else if (subType == 1)
                {
                    int targetIdx = reader.ReadByte();
                    int tier = reader.ReadByte();
                    float effectiveness = reader.ReadSingle();
                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket fwd = ModNetHandler.CreamStarterSync.CreateGameplayPacket(CreamStarterPacketHandler.SyncCreamStarterAbility);
                        fwd.Write((byte)1);
                        fwd.Write((byte)targetIdx);
                        fwd.Write((byte)tier);
                        fwd.Write(effectiveness);
                        fwd.Send(targetIdx, -1);
                    }
                    else if (targetIdx == Main.myPlayer && Main.player[targetIdx].active)
                    {
                        Main.player[targetIdx].GetModPlayer<CreamStarterPlayer>().ApplyFleshPatch(tier, effectiveness);
                    }
                }
                else if (subType == 2)
                {
                    int npcIdx = reader.ReadInt32();
                    int ownerIdx = reader.ReadByte();
                    int tier = reader.ReadByte();
                    float effectiveness = reader.ReadSingle();
                    bool fromReserve = reader.ReadBoolean();
                    bool attach = reader.ReadBoolean();
                    int remainingTicks = reader.ReadInt32();

                    if (npcIdx >= 0 && npcIdx < Main.maxNPCs && Main.npc[npcIdx].active)
                    {
                        CreamStarterGlobalNPC gNpc = Main.npc[npcIdx].GetGlobalNPC<CreamStarterGlobalNPC>();
                        if (attach)
                        {
                            gNpc.AttachFaceCover(ownerIdx, tier, effectiveness, fromReserve);
                            if (remainingTicks > 0)
                                gNpc.FaceCoverTimeoutRemaining = remainingTicks;
                        }
                        else
                        {
                            gNpc.ReleaseFaceCover(Main.npc[npcIdx], returnDeployed: true);
                        }
                    }

                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket fwd = ModNetHandler.CreamStarterSync.CreateGameplayPacket(CreamStarterPacketHandler.SyncCreamStarterAbility);
                        fwd.Write((byte)2);
                        fwd.Write(npcIdx);
                        fwd.Write((byte)ownerIdx);
                        fwd.Write((byte)tier);
                        fwd.Write(effectiveness);
                        fwd.Write(fromReserve);
                        fwd.Write(attach);
                        fwd.Write(remainingTicks);
                        fwd.Send(-1, fromWho);
                    }
                }
                else if (subType == 3)
                {
                    int whoAmI = reader.ReadByte();
                    bool liquefyActive = reader.ReadBoolean();

                    if (whoAmI >= 0 && whoAmI < Main.maxPlayers && Main.player[whoAmI].active)
                    {
                        CreamStarterPlayer cs = Main.player[whoAmI].GetModPlayer<CreamStarterPlayer>();
                        cs.IsLiquefyActive = liquefyActive;
                    }

                    if (Main.netMode == NetmodeID.Server)
                    {
                        ModPacket fwd = ModNetHandler.CreamStarterSync.CreateGameplayPacket(CreamStarterPacketHandler.SyncCreamStarterAbility);
                        fwd.Write((byte)3);
                        fwd.Write((byte)whoAmI);
                        fwd.Write(liquefyActive);
                        fwd.Send(-1, fromWho);
                    }
                }
            }
        }
    }
}
