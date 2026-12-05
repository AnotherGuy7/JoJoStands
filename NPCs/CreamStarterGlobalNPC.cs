using System;
using JoJoStands.Buffs.Debuffs;
using JoJoStands.Config;
using JoJoStands.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace JoJoStands.NPCs
{
    public class CreamStarterGlobalNPC : GlobalNPC
    {
        public override bool InstancePerEntity => true;

        private const string FaceCoverOverlayAsset = "JoJoStands/Extras/CreamStarter_FaceCoverOverlay";

        public float FleshedDeployedAmount = 0f;
        public int FleshedOwnerWhoAmI = -1;

        public int FaceCoverOwnerWhoAmI = -1;
        public int FaceCoverTier = 1;
        public float FaceCoverEffectiveness = 1f;
        public bool FaceCoverFromReserve = false;
        public int FaceCoverHeldTicks = 0;
        public int FaceCoverTimeoutRemaining = 0;

        public bool HasFaceCover => FaceCoverOwnerWhoAmI >= 0;
        public void RegisterFleshSprayHit(int ownerWhoAmI, float paidUnits)
        {
            if (paidUnits <= 0f || ownerWhoAmI < 0 || ownerWhoAmI >= Main.maxPlayers || !Main.player[ownerWhoAmI].active)
                return;

            CreamStarterPlayer csPlayer = Main.player[ownerWhoAmI].GetModPlayer<CreamStarterPlayer>();
            float locked = csPlayer.TryLockDeployedFromSpray(paidUnits);
            if (locked > 0f)
            {
                FleshedDeployedAmount += locked;
                FleshedOwnerWhoAmI = ownerWhoAmI;
            }
        }

        public void AttachFaceCover(int ownerWhoAmI, int tier, float effectiveness, bool fromReserve)
        {
            FaceCoverOwnerWhoAmI = ownerWhoAmI;
            FaceCoverTier = Math.Clamp(tier, 1, 4);
            FaceCoverEffectiveness = effectiveness;
            FaceCoverFromReserve = fromReserve;
            FaceCoverHeldTicks = 0;
            FaceCoverTimeoutRemaining = Math.Max(FaceCoverTimeoutRemaining, CreamStarterTuning.FaceCoverMinLingerTicks);
        }

        public void ChargeFaceCoverLinger(int extraTicks, int maxTicks)
        {
            if (!HasFaceCover)
                return;

            FaceCoverTimeoutRemaining = Math.Min(maxTicks, FaceCoverTimeoutRemaining + extraTicks);
        }

        public void ReleaseFaceCover(NPC npc, bool returnDeployed)
        {
            if (FaceCoverOwnerWhoAmI < 0)
                return;

            int ownerIdx = FaceCoverOwnerWhoAmI;
            bool wasFromReserve = FaceCoverFromReserve;

            FaceCoverOwnerWhoAmI = -1;
            FaceCoverHeldTicks = 0;
            FaceCoverTimeoutRemaining = 0;
            FaceCoverFromReserve = false;

            if (npc != null && npc.active)
            {
                int blindIdx = npc.FindBuffIndex(ModContent.BuffType<BlindedDebuff>());
                if (blindIdx >= 0)
                    npc.DelBuff(blindIdx);
                int smotherIdx = npc.FindBuffIndex(ModContent.BuffType<SmotheredDebuff>());
                if (smotherIdx >= 0)
                    npc.DelBuff(smotherIdx);
            }

            if (returnDeployed && wasFromReserve && ownerIdx >= 0 && ownerIdx < Main.maxPlayers && Main.player[ownerIdx].active)
                Main.player[ownerIdx].GetModPlayer<CreamStarterPlayer>().ReturnDeployedFlesh(CreamStarterTuning.FaceCoverCostPerTarget);
        }

        private void ReturnFleshedDeployed()
        {
            if (FleshedDeployedAmount <= 0f)
                return;

            float amount = FleshedDeployedAmount;
            int ownerIdx = FleshedOwnerWhoAmI;
            FleshedDeployedAmount = 0f;
            FleshedOwnerWhoAmI = -1;

            if (ownerIdx >= 0 && ownerIdx < Main.maxPlayers && Main.player[ownerIdx].active)
                Main.player[ownerIdx].GetModPlayer<CreamStarterPlayer>().ReturnDeployedFlesh(amount);
        }
        public override void AI(NPC npc)
        {
            if (!npc.active || npc.life <= 0)
            {
                ReturnFleshedDeployed();
                if (HasFaceCover)
                    ReleaseFaceCover(npc, returnDeployed: true);
                return;
            }

            int fleshedType = ModContent.BuffType<FleshedDebuff>();
            if (npc.HasBuff(fleshedType))
            {
                float slowMult = npc.boss ? 0.96f : 0.90f;
                npc.velocity.X *= slowMult;
            }
            else if (FleshedDeployedAmount > 0f)
            {
                ReturnFleshedDeployed();
            }

            if (HasFaceCover)
            {
                if (FaceCoverOwnerWhoAmI < 0 || FaceCoverOwnerWhoAmI >= Main.maxPlayers ||
                    !Main.player[FaceCoverOwnerWhoAmI].active || Main.player[FaceCoverOwnerWhoAmI].dead ||
                    FaceCoverTimeoutRemaining <= 0)
                {
                    ReleaseFaceCover(npc, returnDeployed: true);
                    return;
                }

                FaceCoverHeldTicks++;
                FaceCoverTimeoutRemaining--;
                npc.AddBuff(ModContent.BuffType<BlindedDebuff>(), 4);
                if (FaceCoverTier >= 2)
                    npc.AddBuff(ModContent.BuffType<SmotheredDebuff>(), 4);
            }
        }

        public override void UpdateLifeRegen(NPC npc, ref int damage)
        {
            if (HasFaceCover && FaceCoverTier >= 2 && npc.HasBuff(ModContent.BuffType<SmotheredDebuff>()))
            {
                float baseDps = CreamStarterTuning.FaceCoverBaseDpsTier2 +
                                (FaceCoverTier - 2) * CreamStarterTuning.FaceCoverDpsPerTierAbove2;
                float rampMult = 1f + (FaceCoverHeldTicks / 60f) * CreamStarterTuning.FaceCoverRampPerSecond;
                float dps = baseDps * rampMult * FaceCoverEffectiveness;
                if (npc.boss)
                    dps *= CreamStarterTuning.FaceCoverBossDamageMult;

                if (npc.lifeRegen > 0)
                    npc.lifeRegen = 0;

                int lifeRegenPenalty = Math.Max(2, (int)(dps * 2f));
                npc.lifeRegen -= lifeRegenPenalty;
                damage = Math.Max(damage, Math.Max(1, lifeRegenPenalty / 4));
            }
        }

        public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            if (!HasFaceCover)
                return;

            float alpha = Math.Clamp(FaceCoverTimeoutRemaining / 30f, 0.35f, 1f);
            Vector2 drawCenter = new Vector2(npc.Center.X, npc.Top.Y + Math.Min(npc.height * 0.35f, 24f)) - screenPos;

            if (ModContent.HasAsset(FaceCoverOverlayAsset))
            {
                Texture2D overlayTex = ModContent.Request<Texture2D>(FaceCoverOverlayAsset).Value;
                float targetScale = Math.Clamp(Math.Min(npc.width, npc.height) / (float)Math.Max(1, overlayTex.Width), 0.7f, 2.2f);
                spriteBatch.Draw(
                    overlayTex,
                    drawCenter,
                    null,
                    drawColor * alpha,
                    npc.rotation * 0.25f,
                    overlayTex.Size() * 0.5f,
                    targetScale,
                    npc.spriteDirection < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None,
                    0f);
            }
            else
            {
                // Procedural flesh-patch fallback until Extras/CreamStarter_FaceCoverOverlay.png is supplied.
                Texture2D pixel = TextureAssets.MagicPixel.Value;
                int w = Math.Clamp((int)(npc.width * 0.72f), 16, 44);
                int h = Math.Clamp((int)(npc.height * 0.36f), 12, 30);
                Color border = new Color(195, 138, 108).MultiplyRGB(drawColor) * alpha;
                Color fill = new Color(238, 190, 156).MultiplyRGB(drawColor) * alpha;
                spriteBatch.Draw(pixel, drawCenter, new Rectangle(0, 0, 1, 1), border, 0f, new Vector2(0.5f, 0.5f), new Vector2(w + 4, h + 4), SpriteEffects.None, 0f);
                spriteBatch.Draw(pixel, drawCenter, new Rectangle(0, 0, 1, 1), fill, 0f, new Vector2(0.5f, 0.5f), new Vector2(w, h), SpriteEffects.None, 0f);
            }
        }

        public override void ModifyHitPlayer(NPC npc, Player target, ref Player.HurtModifiers modifiers)
        {
            if (npc.HasBuff(ModContent.BuffType<SeveredDebuff>()))
                modifiers.FinalDamage *= 1f - CreamStarterTuning.SeverDamageCutRatio;
        }

        public override void OnKill(NPC npc)
        {
            ReturnFleshedDeployed();
            if (HasFaceCover)
                ReleaseFaceCover(npc, returnDeployed: true);
        }
    }
}
