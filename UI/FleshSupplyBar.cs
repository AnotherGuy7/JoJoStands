using System;
using System.Collections.Generic;
using JoJoStands.Config;
using JoJoStands.Items;
using JoJoStands.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace JoJoStands.UI
{
    public class FleshSupplyUISystem : ModSystem
    {
        private UserInterface _fleshInterface;
        private FleshSupplyBar _fleshBar;

        public override void Load()
        {
            if (Main.dedServ)
                return;

            _fleshInterface = new UserInterface();
            _fleshBar = new FleshSupplyBar();
            _fleshBar.Activate();
            _fleshInterface.SetState(_fleshBar);
        }

        public override void Unload()
        {
            _fleshBar = null;
            _fleshInterface = null;
        }

        public override void UpdateUI(GameTime gameTime)
        {
            if (FleshSupplyBar.ShouldBeVisible())
                _fleshInterface?.Update(gameTime);
        }

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int resourceBarIndex = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Resource Bars"));
            if (resourceBarIndex != -1)
            {
                layers.Insert(resourceBarIndex, new LegacyGameInterfaceLayer(
                    "JoJoStands: Flesh Supply Bar",
                    delegate
                    {
                        if (FleshSupplyBar.ShouldBeVisible())
                            _fleshInterface?.Draw(Main.spriteBatch, new GameTime());
                        return true;
                    },
                    InterfaceScaleType.UI));
            }
        }
    }

    public class FleshSupplyBar : UIState
    {
        private FleshSupplyCanisterElement _canister;

        public static bool ShouldBeVisible()
        {
            if (Main.dedServ || Main.gameMenu || Main.LocalPlayer == null || !Main.LocalPlayer.active)
                return false;

            CreamStarterPlayer cs = Main.LocalPlayer.GetModPlayer<CreamStarterPlayer>();
            return cs.HasCreamStarterEquippedOut() || Main.LocalPlayer.HeldItem.type == ModContent.ItemType<CreamStarterItem>();
        }

        public override void OnInitialize()
        {
            _canister = new FleshSupplyCanisterElement();
            _canister.Left.Set(Main.screenWidth * 0.88f, 0f);
            _canister.Top.Set(Main.screenHeight * 0.72f, 0f);
            _canister.Width.Set(64f, 0f);
            _canister.Height.Set(150f, 0f);
            Append(_canister);
        }
    }

    public class FleshSupplyCanisterElement : UIElement
    {
        private const string BackgroundTexturePath = "JoJoStands/UI/CreamStarterBar";
        private const string FrameTexturePath = "JoJoStands/UI/CreamStarterBarBar";

        private const float BarScale = 2f;
        private const int TexWidth = 28;
        private const int TexHeight = 45;
        // 0-indexed bounds inside the 28x45 sprite:
        // Cropped 1 more pixel from left: index 9 (10th pixel from left)
        // Ends 8th from right = index 20 -> width = 11
        // 15th pixel from top = index 14
        // Ends 9th from bottom = index 36 -> height = 22
        private const int FillLeft = 9;
        private const int FillTop = 14;
        private const int FillWidth = 11;
        private const int FillHeight = 22;

        private bool _dragging;
        private Vector2 _dragOffset;

        public override void LeftMouseDown(UIMouseEvent evt)
        {
            base.LeftMouseDown(evt);
            _dragging = true;
            _dragOffset = evt.MousePosition - new Vector2(Left.Pixels, Top.Pixels);
        }

        public override void LeftMouseUp(UIMouseEvent evt)
        {
            base.LeftMouseUp(evt);
            _dragging = false;
        }

        public override void Update(GameTime gameTime)
        {
            base.Update(gameTime);
            if (ContainsPoint(Main.MouseScreen))
                Main.LocalPlayer.mouseInterface = true;

            if (_dragging)
            {
                float newX = Math.Clamp(Main.mouseX - _dragOffset.X, 0f, Math.Max(0f, Main.screenWidth - Width.Pixels));
                float newY = Math.Clamp(Main.mouseY - _dragOffset.Y, 0f, Math.Max(0f, Main.screenHeight - Height.Pixels));
                Left.Set(newX, 0f);
                Top.Set(newY, 0f);
                Recalculate();
            }
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            Player player = Main.LocalPlayer;
            CreamStarterPlayer cs = player.GetModPlayer<CreamStarterPlayer>();
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            CalculatedStyle dims = GetDimensions();

            float totalPool = Math.Max(1f, cs.TotalPool);
            float reserveRatio = Math.Clamp(cs.Reserve / totalPool, 0f, 1f);
            float deployedRatio = Math.Clamp(cs.Deployed / totalPool, 0f, 1f - reserveRatio);

            float scaledW = TexWidth * BarScale;
            float scaledH = TexHeight * BarScale;
            float canisterX = (float)Math.Round(dims.X + (dims.Width - scaledW) * 0.5f);
            float canisterY = (float)Math.Round(dims.Y + 22f);
            float centerX = canisterX + scaledW * 0.5f;

            Vector2 canisterPos = new Vector2(canisterX, canisterY);

            bool hasCustomBg = ModContent.HasAsset(BackgroundTexturePath);
            bool hasCustomFrame = ModContent.HasAsset(FrameTexturePath);

            // 1. Background Texture (or procedural fallback)
            if (hasCustomBg)
            {
                Texture2D bgTex = ModContent.Request<Texture2D>(BackgroundTexturePath, AssetRequestMode.ImmediateLoad).Value;
                spriteBatch.Draw(bgTex, canisterPos, null, Color.White, 0f, Vector2.Zero, BarScale, SpriteEffects.None, 0f);
            }
            else
            {
                spriteBatch.Draw(pixel, new Rectangle((int)canisterX, (int)canisterY, (int)scaledW, (int)scaledH), new Color(28, 22, 26, 220));
            }

            // 2. Flesh Fill Window
            float screenFillX = canisterX + (FillLeft * BarScale);
            float screenFillY = canisterY + (FillTop * BarScale);
            float screenFillW = FillWidth * BarScale;
            float screenFillH = FillHeight * BarScale;

            bool overdrawing = cs.IsOverdrawing;
            float pulse = (float)(Math.Sin(Main.GameUpdateCount * 0.25f) * 0.5 + 0.5);
            // Stand-authentic creamy flesh palette
            Color reserveFlesh = new Color(242, 168, 178);
            Color deployedFleshBase = new Color(176, 96, 110);
            Color deployedFleshStripe = new Color(255, 212, 220);

            int reservePx = (int)Math.Round(screenFillH * reserveRatio);
            int deployedPx = (int)Math.Round(screenFillH * deployedRatio);
            int totalLiquidPx = reservePx + deployedPx;

            if (totalLiquidPx > 0)
            {
                int liquidTop = (int)(screenFillY + screenFillH - totalLiquidPx);
                int cornerInset = Math.Max(1, (int)BarScale);

                // Reserve Fill (creamy flesh pink, bottom-up)
                if (reservePx > 0)
                {
                    int reserveTop = (int)(screenFillY + screenFillH - reservePx);
                    Rectangle reserveRect = new Rectangle((int)screenFillX, reserveTop, (int)screenFillW, reservePx);
                    spriteBatch.Draw(pixel, reserveRect, reserveFlesh);
                }

                // Deployed Fill (hatched flesh stripes stacked above Reserve)
                if (deployedPx > 0)
                {
                    int deployedTop = (int)(screenFillY + screenFillH - totalLiquidPx);
                    Rectangle deployedBase = new Rectangle((int)screenFillX, deployedTop, (int)screenFillW, deployedPx);
                    spriteBatch.Draw(pixel, deployedBase, deployedFleshBase);

                    int step = Math.Max(2, (int)(3 * BarScale));
                    for (int y = 0; y < deployedPx; y += step)
                    {
                        int stripeH = Math.Min((int)BarScale, deployedPx - y);
                        Rectangle stripe = new Rectangle((int)screenFillX, deployedTop + y, (int)screenFillW, stripeH);
                        spriteBatch.Draw(pixel, stripe, deployedFleshStripe);
                    }
                }

                // Smooth edge 1: Rounded top surface corners (meniscus)
                if (totalLiquidPx > cornerInset)
                {
                    Color cornerBlend = hasCustomBg ? Color.Transparent : new Color(28, 22, 26, 220);
                    Rectangle topCutLeft = new Rectangle((int)screenFillX, liquidTop, cornerInset, cornerInset);
                    Rectangle topCutRight = new Rectangle((int)(screenFillX + screenFillW - cornerInset), liquidTop, cornerInset, cornerInset);
                    if (hasCustomBg)
                    {
                        Texture2D bgTex = ModContent.Request<Texture2D>(BackgroundTexturePath, AssetRequestMode.ImmediateLoad).Value;
                        spriteBatch.Draw(bgTex, topCutLeft, new Rectangle(FillLeft, FillTop, 1, 1), Color.White);
                        spriteBatch.Draw(bgTex, topCutRight, new Rectangle(FillLeft + FillWidth - 1, FillTop, 1, 1), Color.White);
                    }
                    else
                    {
                        spriteBatch.Draw(pixel, topCutLeft, cornerBlend);
                        spriteBatch.Draw(pixel, topCutRight, cornerBlend);
                    }
                }

                // Smooth edge 2: Left and right vertical inner shadow for depth
                int edgeW = Math.Max(1, (int)(BarScale * 0.75f));
                Rectangle leftEdgeShadow = new Rectangle((int)screenFillX, liquidTop, edgeW, totalLiquidPx);
                Rectangle rightEdgeShadow = new Rectangle((int)(screenFillX + screenFillW - edgeW), liquidTop, edgeW, totalLiquidPx);
                spriteBatch.Draw(pixel, leftEdgeShadow, new Color(0, 0, 0, 45));
                spriteBatch.Draw(pixel, rightEdgeShadow, new Color(0, 0, 0, 55));

                // Smooth edge 3: Vertical gloss/cylinder specular highlight down the fill
                int shineX = (int)(screenFillX + screenFillW * 0.25f);
                int shineW = Math.Max(1, (int)BarScale);
                Rectangle verticalShine = new Rectangle(shineX, liquidTop, shineW, totalLiquidPx);
                spriteBatch.Draw(pixel, verticalShine, new Color(255, 255, 255, 40));

                // Smooth edge 4: Top meniscus surface gleam
                int meniscusW = Math.Max(2, (int)screenFillW - (cornerInset * 2));
                Rectangle topGleam = new Rectangle((int)(screenFillX + cornerInset), liquidTop, meniscusW, Math.Max(1, (int)(BarScale * 0.5f)));
                spriteBatch.Draw(pixel, topGleam, new Color(255, 240, 245, 120));
            }

            // Overdraw crimson tint overlay on the fill window
            if (overdrawing)
            {
                Rectangle fillArea = new Rectangle((int)screenFillX, (int)screenFillY, (int)screenFillW, (int)screenFillH);
                spriteBatch.Draw(pixel, fillArea, new Color(220, 30, 45) * (0.35f + 0.35f * pulse));
            }

            // 3. Frame Texture (drawn on top of fills)
            if (hasCustomFrame)
            {
                Texture2D frameTex = ModContent.Request<Texture2D>(FrameTexturePath, AssetRequestMode.ImmediateLoad).Value;
                Color frameColor = overdrawing ? Color.Lerp(Color.White, new Color(255, 120, 120), pulse) : Color.White;
                spriteBatch.Draw(frameTex, canisterPos, null, frameColor, 0f, Vector2.Zero, BarScale, SpriteEffects.None, 0f);
            }
            else
            {
                Rectangle bodyOuter = new Rectangle((int)canisterX - 2, (int)canisterY - 2, (int)scaledW + 4, (int)scaledH + 4);
                Color borderColor = overdrawing ? Color.Lerp(new Color(180, 30, 40), new Color(255, 70, 70), pulse) : new Color(40, 35, 45);
                spriteBatch.Draw(pixel, bodyOuter, borderColor);
            }

            // 4. Numeric Readout & Cooldowns
            string label = cs.Deployed > 0.05f
                ? $"{cs.Reserve:0.#}/{(int)totalPool} (+{cs.Deployed:0.#})"
                : $"{cs.Reserve:0.#}/{(int)totalPool}";
            Color labelColor = overdrawing ? new Color(255, 110, 110) : Color.White;
            Utils.DrawBorderString(spriteBatch, label, new Vector2(centerX, canisterY + scaledH + 6f), labelColor, 0.72f, 0.5f, 0f);

            string cdLine = "";
            if (cs.FleshPatchCooldown > 0) cdLine += $"Patch:{(int)Math.Ceiling(cs.FleshPatchCooldown / 60f)}s ";
            if (cs.FleshMaskCooldown > 0) cdLine += $"Mask:{(int)Math.Ceiling(cs.FleshMaskCooldown / 60f)}s ";
            if (cs.SeverCooldown > 0) cdLine += $"Sever:{(int)Math.Ceiling(cs.SeverCooldown / 60f)}s";
            if (!string.IsNullOrEmpty(cdLine))
                Utils.DrawBorderString(spriteBatch, cdLine.Trim(), new Vector2(centerX, canisterY + scaledH + 22f), new Color(255, 200, 140), 0.62f, 0.5f, 0f);

            // 5. Procedural Channeling / Progress Bar above the canister
            float channelProgress = 0f;
            string channelLabel = "";
            if (cs.MaskChannelTimer > 0)
            {
                channelProgress = cs.MaskChannelTimer / (float)CreamStarterTuning.FleshMaskChannelTicks;
                channelLabel = "Flesh Mask";
            }
            else if (cs.SeverChannelTimer > 0)
            {
                channelProgress = cs.SeverChannelTimer / (float)CreamStarterTuning.SeverChannelTicks;
                channelLabel = "Sever";
            }
            else if (cs.LiquefyChannelTimer > 0)
            {
                channelProgress = cs.LiquefyChannelTimer / (float)CreamStarterTuning.LiquefyChannelTicks;
                channelLabel = "Liquefy";
            }
            else if (cs.FaceCoverChargeDisplayTicks > 0)
            {
                channelProgress = cs.FaceCoverChargeDisplayTicks / (float)CreamStarterTuning.FaceCoverMaxLingerTicks;
                channelLabel = $"Cover {(cs.FaceCoverChargeDisplayTicks / 60f):0.0}s";
            }
            else if (cs.IsLiquefyActive)
            {
                channelProgress = reserveRatio;
                channelLabel = "Liquefied";
            }

            if (channelProgress > 0f)
            {
                int barW = 64;
                int barH = 6;
                int barX = (int)(centerX - barW / 2);
                int barY = (int)(canisterY - 26f);
                spriteBatch.Draw(pixel, new Rectangle(barX - 1, barY - 1, barW + 2, barH + 2), Color.Black);
                spriteBatch.Draw(pixel, new Rectangle(barX, barY, (int)(barW * Math.Clamp(channelProgress, 0f, 1f)), barH), new Color(238, 190, 156));
                Utils.DrawBorderString(spriteBatch, channelLabel, new Vector2(centerX, barY - 14), Color.White, 0.62f, 0.5f, 0f);
            }
        }
    }
}
