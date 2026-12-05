using System;
using JoJoStands.Buffs.Debuffs;
using JoJoStands.Config;
using JoJoStands.NPCs;
using JoJoStands.Players;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace JoJoStands.Projectiles
{
    public class FleshSprayDroplet : ModProjectile
    {
        public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.WaterStream;

        // Pure warm skin palette (zero purple, R > G >> B)
        private static readonly Color SkinLight = new Color(252, 222, 194);
        private static readonly Color SkinPeach = new Color(244, 196, 164);
        private static readonly Color SkinWarm  = new Color(232, 180, 146);

        private int _maxUpdates = 20;

        public override void SetDefaults()
        {
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.friendly = true;
            Projectile.DamageType = DamageClass.Generic;
            Projectile.penetrate = 1;
            Projectile.tileCollide = true;
            Projectile.ignoreWater = false;
            Projectile.extraUpdates = 1;
            Projectile.timeLeft = 40;
            Projectile.alpha = 255;
        }

        public override void AI()
        {
            if (Projectile.localAI[0] == 0f)
            {
                Projectile.localAI[0] = 1f;
                int idx = CreamStarterTuning.TierIndex((int)Projectile.ai[0]);
                float ownerRangeBoost = 0f;
                if (Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers && Main.player[Projectile.owner].active)
                    ownerRangeBoost = Main.player[Projectile.owner].GetModPlayer<MyPlayer>().standRangeBoosts;

                float reachPx = (CreamStarterTuning.SprayReachTilesByTier[idx] * 16f) + ownerRangeBoost;
                _maxUpdates = Math.Max(8, (int)Math.Ceiling(reachPx / CreamStarterTuning.SprayProjectileSpeed));
                Projectile.timeLeft = _maxUpdates;
            }

            Projectile.velocity *= 0.975f;

            float lifeProgress = 1f - (Projectile.timeLeft / (float)Math.Max(1, _maxUpdates));
            float sprayScale = MathHelper.Lerp(0.85f, 1.85f, lifeProgress);

            // Fast, expanding skin-colored cream aerosol mist
            Color skinColor = Main.rand.NextBool(3) ? SkinLight : (Main.rand.NextBool() ? SkinPeach : SkinWarm);
            Vector2 offset = Main.rand.NextVector2Circular(2.5f, 2.5f);
            int spray = Dust.NewDust(Projectile.position + offset, Projectile.width, Projectile.height, DustID.TintableDust,
                Projectile.velocity.X * 0.35f, Projectile.velocity.Y * 0.35f, 25, skinColor, sprayScale);
            Main.dust[spray].noGravity = true;

            if (Main.rand.NextBool(2))
            {
                int mist = Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.TintableDust,
                    Projectile.velocity.X * 0.2f, Projectile.velocity.Y * 0.2f, 35, SkinLight, sprayScale * 0.75f);
                Main.dust[mist].noGravity = true;
            }
        }

        public override bool PreDraw(ref Color lightColor) => false;

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            int tier = Math.Clamp((int)Projectile.ai[0], 1, 4);
            float paidUnits = Projectile.ai[1];
            float effectiveness = Projectile.ai[2] > 0f ? Projectile.ai[2] : 1f;
            int idx = CreamStarterTuning.TierIndex(tier);
            int duration = Math.Max(30, (int)(CreamStarterTuning.FleshedDurationTicksByTier[idx] * effectiveness));

            if (Projectile.owner != Main.myPlayer)
                return;

            if (!target.active || target.life <= 0)
            {
                if (paidUnits > 0f && Projectile.owner >= 0 && Projectile.owner < Main.maxPlayers && Main.player[Projectile.owner].active)
                    Main.player[Projectile.owner].GetModPlayer<CreamStarterPlayer>().AddReserve(paidUnits);
                return;
            }

            target.AddBuff(ModContent.BuffType<FleshedDebuff>(), duration);
            target.GetGlobalNPC<CreamStarterGlobalNPC>().RegisterFleshSprayHit(Projectile.owner, paidUnits);
        }

        public override void OnHitPlayer(Player target, Player.HurtInfo info)
        {
            if (!info.PvP)
                return;

            int tier = Math.Clamp((int)Projectile.ai[0], 1, 4);
            float effectiveness = Projectile.ai[2] > 0f ? Projectile.ai[2] : 1f;
            int idx = CreamStarterTuning.TierIndex(tier);
            int duration = Math.Max(30, (int)(CreamStarterTuning.FleshedDurationTicksByTier[idx] * effectiveness));
            target.AddBuff(ModContent.BuffType<FleshedDebuff>(), duration);
        }

        public override void OnKill(int timeLeft)
        {
            for (int i = 0; i < 4; i++)
            {
                Color tone = Main.rand.NextBool() ? SkinLight : SkinPeach;
                int d = Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.TintableDust,
                    Main.rand.NextFloat(-1.2f, 1.2f), Main.rand.NextFloat(-1.2f, 1.2f), 30, tone, 1.15f);
                Main.dust[d].noGravity = true;
            }
        }
    }
}
