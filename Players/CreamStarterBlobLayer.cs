using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace JoJoStands.Players
{
    public class CreamStarterBlobLayer : PlayerDrawLayer
    {
        private const string FleshBlobAsset = "JoJoStands/Extras/CreamStarter_FleshBlob";
        private const int FrameCount = 4;

        public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
        {
            return drawInfo.drawPlayer.active && !drawInfo.drawPlayer.dead && drawInfo.drawPlayer.GetModPlayer<CreamStarterPlayer>().IsLiquefied;
        }

        public override Position GetDefaultPosition() => PlayerDrawLayers.AfterLastVanillaLayer;

        protected override void Draw(ref PlayerDrawSet drawInfo)
        {
            if (drawInfo.shadow != 0f)
                return;

            Player player = drawInfo.drawPlayer;
            Vector2 bottomScreenPos = new Vector2((int)Math.Round(player.Bottom.X - Main.screenPosition.X), (int)Math.Round(player.Bottom.Y + player.gfxOffY - Main.screenPosition.Y));
            Color lightColor = Lighting.GetColor((int)(player.Center.X / 16f), (int)(player.Center.Y / 16f));

            if (ModContent.HasAsset(FleshBlobAsset))
            {
                Texture2D tex = ModContent.Request<Texture2D>(FleshBlobAsset, AssetRequestMode.ImmediateLoad).Value;
                int frameHeight = tex.Height / FrameCount;
                int speed = Math.Abs(player.velocity.X) > 0.5f ? 6 : 12;
                int frameIndex = (int)((Main.GameUpdateCount / speed) % FrameCount);
                Rectangle sourceRect = new Rectangle(0, frameIndex * frameHeight, tex.Width, frameHeight);
                Vector2 origin = new Vector2(tex.Width * 0.5f, frameHeight);
                SpriteEffects effects = player.direction < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

                drawInfo.DrawDataCache.Add(new DrawData(tex, bottomScreenPos, sourceRect, lightColor, 0f, origin, 1f, effects, 0));
            }
            else
            {
                // Procedural skin-blob fallback until Extras/CreamStarter_FleshBlob.png is supplied.
                Texture2D pixel = TextureAssets.MagicPixel.Value;
                float squish = (float)Math.Sin(Main.GameUpdateCount * 0.2f) * 2f;
                int w = (int)(16 + squish);
                int h = (int)(12 - squish * 0.5f);
                Color outer = new Color(196, 138, 108).MultiplyRGB(lightColor);
                Color inner = new Color(238, 190, 156).MultiplyRGB(lightColor);
                Color highlight = new Color(250, 214, 186).MultiplyRGB(lightColor);

                drawInfo.DrawDataCache.Add(new DrawData(pixel, bottomScreenPos, new Rectangle(0, 0, 1, 1), outer, 0f, new Vector2(0.5f, 1f), new Vector2(w + 2, h + 2), SpriteEffects.None, 0));
                drawInfo.DrawDataCache.Add(new DrawData(pixel, bottomScreenPos - new Vector2(0f, 1f), new Rectangle(0, 0, 1, 1), inner, 0f, new Vector2(0.5f, 1f), new Vector2(w, h), SpriteEffects.None, 0));
                drawInfo.DrawDataCache.Add(new DrawData(pixel, bottomScreenPos - new Vector2(2f * player.direction, h * 0.65f), new Rectangle(0, 0, 1, 1), highlight, 0f, new Vector2(0.5f, 0.5f), new Vector2(4f, 3f), SpriteEffects.None, 0));
            }
        }
    }
}
