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

        private static readonly Color SkinLight = new Color(242, 198, 164);
        private static readonly Color SkinMid = new Color(224, 168, 134);
        private static readonly Color SkinDark = new Color(196, 132, 106);
        private static readonly Color MeatFleck = new Color(175, 88, 86);

        private int _maxUpdates = 20;

        public override void SetDefaults()
        {
            Projectile.width = 18;
            Projectile.height = 18;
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

            Projectile.velocity *= 0.985f;
            Projectile.velocity.Y += 0.08f;

            float lifeProgress = 1f - (Projectile.timeLeft / (float)Math.Max(1, _maxUpdates));
            float puffScale = MathHelper.Lerp(0.85f, 1.95f, lifeProgress);

            for (int i = 0; i < 2; i++)
            {
                Color tone = Main.rand.NextBool(3) ? SkinLight : (Main.rand.NextBool() ? SkinMid : SkinDark);
                Vector2 offset = new Vector2(Main.rand.NextFloat(-4f, 4f), Main.rand.NextFloat(-4f, 4f));
                int d = Dust.NewDust(Projectile.position + offset, Projectile.width, Projectile.height, DustID.TintableDust,
                    Projectile.velocity.X * 0.45f, Projectile.velocity.Y * 0.45f, 65, tone, puffScale);
                Main.dust[d].noGravity = true;
            }

            if (Main.rand.NextBool(4))
            {
                int fleck = Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.TintableDust,
                    Projectile.velocity.X * 0.6f, Projectile.velocity.Y * 0.6f, 30, MeatFleck, 0.85f);
                Main.dust[fleck].noGravity = false;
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
                Color tone = Main.rand.NextBool() ? SkinMid : SkinLight;
                int d = Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.TintableDust,
                    Main.rand.NextFloat(-1.8f, 1.8f), Main.rand.NextFloat(-1.8f, 1.8f), 50, tone, 1.15f);
                Main.dust[d].noGravity = true;
            }
        }
    }
}
