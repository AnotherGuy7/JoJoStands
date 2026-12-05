using System;
using System.Collections.Generic;
using JoJoStands.Config;
using JoJoStands.Items;
using JoJoStands.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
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
            _canister.Height.Set(140f, 0f);
            Append(_canister);
        }
    }

    public class FleshSupplyCanisterElement : UIElement
    {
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

            int centerX = (int)(dims.X + dims.Width * 0.5f);
            int bodyW = 36;
            int bodyH = 92;
            int bodyX = centerX - bodyW / 2;
            int bodyY = (int)dims.Y + 20;

            Rectangle nozzleRect = new Rectangle(centerX - 6, bodyY - 14, 12, 8);
            Rectangle capRect = new Rectangle(centerX - 13, bodyY - 6, 26, 6);
            Rectangle bodyOuter = new Rectangle(bodyX - 2, bodyY - 2, bodyW + 4, bodyH + 4);
            Rectangle bodyInner = new Rectangle(bodyX, bodyY, bodyW, bodyH);

            bool overdrawing = cs.IsOverdrawing;
            float pulse = (float)(Math.Sin(Main.GameUpdateCount * 0.25f) * 0.5 + 0.5);
            Color borderColor = overdrawing
                ? Color.Lerp(new Color(180, 30, 40), new Color(255, 70, 70), pulse)
                : new Color(40, 35, 45);

            spriteBatch.Draw(pixel, nozzleRect, new Color(210, 210, 220));
            spriteBatch.Draw(pixel, capRect, new Color(150, 150, 165));
            spriteBatch.Draw(pixel, bodyOuter, borderColor);
            spriteBatch.Draw(pixel, bodyInner, new Color(28, 22, 26, 220));

            // Reserve fill (skin tone)
            int reservePx = (int)Math.Round(bodyH * reserveRatio);
            if (reservePx > 0)
            {
                Rectangle reserveRect = new Rectangle(bodyX, bodyY + bodyH - reservePx, bodyW, reservePx);
                spriteBatch.Draw(pixel, reserveRect, new Color(235, 182, 146));
            }

            // Deployed fill (hatched skin stripes stacked above Reserve)
            int deployedPx = (int)Math.Round(bodyH * deployedRatio);
            if (deployedPx > 0)
            {
                int deployedTop = bodyY + bodyH - reservePx - deployedPx;
                Rectangle deployedBase = new Rectangle(bodyX, deployedTop, bodyW, deployedPx);
                spriteBatch.Draw(pixel, deployedBase, new Color(165, 98, 78));

                for (int y = 0; y < deployedPx; y += 6)
                {
                    int stripeH = Math.Min(3, deployedPx - y);
                    Rectangle stripe = new Rectangle(bodyX, deployedTop + y, bodyW, stripeH);
                    spriteBatch.Draw(pixel, stripe, new Color(248, 210, 180));
                }
            }

            if (overdrawing)
                spriteBatch.Draw(pixel, bodyInner, new Color(220, 30, 45) * (0.2f + 0.25f * pulse));

            string label = cs.Deployed > 0.05f
                ? $"{cs.Reserve:0.#}/{(int)totalPool} (+{cs.Deployed:0.#})"
                : $"{cs.Reserve:0.#}/{(int)totalPool}";
            Color labelColor = overdrawing ? new Color(255, 110, 110) : Color.White;
            Utils.DrawBorderString(spriteBatch, label, new Vector2(centerX, bodyY + bodyH + 8), labelColor, 0.72f, 0.5f, 0f);

            string cdLine = "";
            if (cs.FleshPatchCooldown > 0) cdLine += $"Patch:{(int)Math.Ceiling(cs.FleshPatchCooldown / 60f)}s ";
            if (cs.FleshMaskCooldown > 0) cdLine += $"Mask:{(int)Math.Ceiling(cs.FleshMaskCooldown / 60f)}s ";
            if (cs.SeverCooldown > 0) cdLine += $"Sever:{(int)Math.Ceiling(cs.SeverCooldown / 60f)}s";
            if (!string.IsNullOrEmpty(cdLine))
                Utils.DrawBorderString(spriteBatch, cdLine.Trim(), new Vector2(centerX, bodyY + bodyH + 24), new Color(255, 200, 140), 0.62f, 0.5f, 0f);

            // Active Channel / Charge / Liquefy Indicator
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
                int barX = centerX - barW / 2;
                int barY = bodyY - 26;
                spriteBatch.Draw(pixel, new Rectangle(barX - 1, barY - 1, barW + 2, barH + 2), Color.Black);
                spriteBatch.Draw(pixel, new Rectangle(barX, barY, (int)(barW * Math.Clamp(channelProgress, 0f, 1f)), barH), new Color(238, 190, 156));
                Utils.DrawBorderString(spriteBatch, channelLabel, new Vector2(centerX, barY - 14), Color.White, 0.62f, 0.5f, 0f);
            }
        }
    }
}
