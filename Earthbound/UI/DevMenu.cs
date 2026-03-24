using EarthBound.World;
using EarthBound.World.Blocks;
using EarthBound.Graphics;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;
using System;
using System.Linq;

namespace EarthBound.UI
{
    internal class DevMenu
    {
        private Game gameInstance;
        private int activeTab = 0; // 0=Player, 1=World, 2=Items, 3=Teleport
        private string[] tabs = { "Player", "World", "Items", "Teleport" };

        // Состояния текстовых полей
        private int focusedField = 0; // 0=none, 1=search, 2=amount, 3=tpX, 4=tpY, 5=tpZ
        private string strSearch = "";
        private string strAmount = "1";
        private string strTpX = "0", strTpY = "100", strTpZ = "0";

        private float listScroll = 0;
        private BlockType selectedItem = BlockType.AIR;

        public DevMenu(Game game)
        {
            gameInstance = game;
        }

        public void ProcessTextInput(char c)
        {
            if (focusedField == 0) return;
            if (focusedField == 1) strSearch += c;
            else if (focusedField == 2 && char.IsDigit(c)) strAmount += c;
            else if (focusedField == 3 && (char.IsDigit(c) || c == '-')) strTpX += c;
            else if (focusedField == 4 && (char.IsDigit(c) || c == '-')) strTpY += c;
            else if (focusedField == 5 && (char.IsDigit(c) || c == '-')) strTpZ += c;
        }

        public void ProcessBackspace()
        {
            if (focusedField == 0) return;
            if (focusedField == 1 && strSearch.Length > 0) strSearch = strSearch.Substring(0, strSearch.Length - 1);
            else if (focusedField == 2 && strAmount.Length > 0) strAmount = strAmount.Substring(0, strAmount.Length - 1);
            else if (focusedField == 3 && strTpX.Length > 0) strTpX = strTpX.Substring(0, strTpX.Length - 1);
            else if (focusedField == 4 && strTpY.Length > 0) strTpY = strTpY.Substring(0, strTpY.Length - 1);
            else if (focusedField == 5 && strTpZ.Length > 0) strTpZ = strTpZ.Substring(0, strTpZ.Length - 1);
        }

        public void Render(UIRenderer ui, TextRenderer tr, TextureArray texArray, float sw, float sh)
        {
            ui.Prepare();
            ui.DrawRect(0, 0, sw, sh, new Vector3(0), 0.4f);

            tr.UpdateText("DEVELOPER MENU");
            tr.Render(20, 20, 0.7f, ui.GetProjection());

            float tabX = 20;
            float tabY = 80;
            for (int i = 0; i < tabs.Length; i++)
            {
                if (DrawTransparentBtn(ui, tr, tabs[i], tabX, tabY, 150, 40, activeTab == i))
                {
                    activeTab = i;
                    focusedField = 0;
                }
                tabX += 160;
            }

            ui.DrawRect(20, 125, sw - 40, 2, new Vector3(0.5f, 0.2f, 0.9f), 0.8f);

            float contentY = 150;
            Camera cam = (Camera)gameInstance.GetType().GetField("camera", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(gameInstance);
            WorldClass world = (WorldClass)gameInstance.GetType().GetField("world", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(gameInstance);
            InventorySystem inv = (InventorySystem)gameInstance.GetType().GetField("inventory", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(gameInstance);

            if (activeTab == 0)
            {
                if (DrawTransparentBtn(ui, tr, Settings.NoClip ? "NoClip: ON" : "NoClip: OFF", 20, contentY, 250, 40, false))
                {
                    Settings.NoClip = !Settings.NoClip;
                    gameInstance.notifSystem.Add("Dev", $"NoClip is now {Settings.NoClip}", NotifIcon.Custom);
                }
                if (DrawTransparentBtn(ui, tr, "Heal Max", 20, contentY + 50, 250, 40, false))
                {
                    gameInstance.GetType().GetField("playerHealth", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(gameInstance, 20.0f);
                    gameInstance.notifSystem.Add("Dev", "Healed to Max", NotifIcon.Success);
                }
                if (DrawTransparentBtn(ui, tr, "Kill Self", 20, contentY + 100, 250, 40, false))
                {
                    gameInstance.GetType().GetField("playerHealth", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(gameInstance, 0.0f);
                }
                if (DrawTransparentBtn(ui, tr, "Extinguish Fire", 20, contentY + 150, 250, 40, false))
                {
                    gameInstance.GetType().GetField("isBurning", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(gameInstance, false);
                    gameInstance.notifSystem.Add("Dev", "Fire extinguished", NotifIcon.Success);
                }
            }
            else if (activeTab == 1)
            {
                if (DrawTransparentBtn(ui, tr, Settings.DisableLiquids ? "Liquids: FROZEN" : "Liquids: FLOWING", 20, contentY, 300, 40, false))
                    Settings.DisableLiquids = !Settings.DisableLiquids;

                if (DrawTransparentBtn(ui, tr, "TickRate: " + Settings.TickRate, 20, contentY + 50, 300, 40, false))
                    Settings.TickRate = Settings.TickRate == 1 ? 10 :
                    Settings.TickRate == 10 ? 20 :
                    Settings.TickRate == 20 ? 50 :
                    Settings.TickRate == 50 ? 100 :
                    Settings.TickRate == 100 ? 200 :
                    Settings.TickRate == 200 ? 300 :
                    Settings.TickRate == 300 ? 400 :
                    Settings.TickRate == 400 ? 500 :
                    Settings.TickRate == 500 ? 600 :
                    Settings.TickRate == 600 ? 700 :
                    Settings.TickRate == 700 ? 800 :
                    Settings.TickRate == 800 ? 900 :
                    Settings.TickRate == 900 ? 1000 : 1;

                if (DrawTransparentBtn(ui, tr, "Clear Dropped Items", 20, contentY + 100, 300, 40, false))
                {
                    world.ItemEntities.Clear();
                    gameInstance.notifSystem.Add("Dev", "Cleared drops", NotifIcon.Warning);
                }
                if (DrawTransparentBtn(ui, tr, "Spawn TNT Here", 20, contentY + 150, 300, 40, false))
                {
                    world.SetBlock((int)cam.position.X, (int)cam.position.Y, (int)cam.position.Z, BlockType.TNT);
                }

                // --- NEW WEATHER CYCLER ---
                WorldTime wTime = (WorldTime)gameInstance.GetType().GetField("worldTime", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(gameInstance);
                string weatherText = "Weather: AUTO";
                if (wTime.CurrentWeatherState == WeatherState.ForceClear) weatherText = "Weather: CLEAR";
                else if (wTime.CurrentWeatherState == WeatherState.ForceRain) weatherText = "Weather: RAIN / SNOW";

                if (DrawTransparentBtn(ui, tr, weatherText, 20, contentY + 200, 300, 40, false))
                {
                    if (wTime.CurrentWeatherState == WeatherState.Auto) wTime.CurrentWeatherState = WeatherState.ForceClear;
                    else if (wTime.CurrentWeatherState == WeatherState.ForceClear) wTime.CurrentWeatherState = WeatherState.ForceRain;
                    else wTime.CurrentWeatherState = WeatherState.Auto;

                    gameInstance.notifSystem.Add("Dev", $"Weather set to: {wTime.CurrentWeatherState}", NotifIcon.Success);
                }

                // Слайдер интенсивности дождя
                tr.UpdateText("Rain intensity:");
                tr.Render(20, contentY + 250, 0.45f, ui.GetProjection());
                float sliderX = 20, sliderY = contentY + 272, sliderW = 300;
                float sliderVal = wTime.ManualIntensityOverride >= 0f ? wTime.ManualIntensityOverride : wTime.RainIntensity;

                // Фон слайдера
                ui.DrawRect(sliderX, sliderY, sliderW, 14, new Vector3(0.2f), 0.8f);
                // Заполнение
                ui.DrawRect(sliderX, sliderY, sliderW * sliderVal, 14, new Vector3(0.3f, 0.55f, 1.0f), 0.9f);
                // Обводка
                ui.DrawRect(sliderX, sliderY, sliderW, 14, new Vector3(0.5f), 0.5f);
                // Клик по слайдеру
                var mouse = gameInstance.MouseState;
                if (mouse.IsButtonDown(OpenTK.Windowing.GraphicsLibraryFramework.MouseButton.Left))
                {
                    float mx = mouse.X, my = mouse.Y;
                    if (mx >= sliderX && mx <= sliderX + sliderW && my >= sliderY && my <= sliderY + 14)
                    {
                        wTime.ManualIntensityOverride = Math.Clamp((mx - sliderX) / sliderW, 0f, 1f);
                    }
                }
                // Сброс на авто при правом клике
                if (mouse.IsButtonDown(OpenTK.Windowing.GraphicsLibraryFramework.MouseButton.Right))
                {
                    float mx = mouse.X, my = mouse.Y;
                    if (mx >= sliderX && mx <= sliderX + sliderW && my >= sliderY && my <= sliderY + 14)
                        wTime.ManualIntensityOverride = -1f;
                }

                string intensityLabel = wTime.ManualIntensityOverride >= 0f
                    ? $"{(int)(wTime.ManualIntensityOverride * 100)}% (manual)"
                    : $"{(int)(wTime.RainIntensity * 100)}% (auto)";
                tr.UpdateText(intensityLabel);
                tr.Render(20, contentY + 290, 0.45f, ui.GetProjection());

                // === WIND DIRECTION DROPDOWN ===
                string[] windDirs = { "East (0°)", "NE (45°)", "North (90°)", "NW (135°)",
                       "West (180°)", "SW (225°)", "South (270°)", "SE (315°)" };
                float[] windAngles = { 0f, 45f, 90f, 135f, 180f, 225f, 270f, 315f };

                tr.UpdateText("Wind dir:");
                tr.Render(20, contentY + 320, 0.45f, ui.GetProjection());

                // Найти текущий индекс
                int curWindIdx = 0;
                for (int i = 0; i < windAngles.Length; i++)
                    if (Math.Abs(wTime.WindAngleDeg - windAngles[i]) < 1f) curWindIdx = i;

                // Кнопка-дроп (простой циклический переключатель)
                if (DrawTransparentBtn(ui, tr, windDirs[curWindIdx], 20, contentY + 338, 200, 32, false))
                    wTime.WindAngleDeg = windAngles[(curWindIdx + 1) % windAngles.Length];

                // === WIND STRENGTH SLIDER ===
                tr.UpdateText("Wind strength:");
                tr.Render(20, contentY + 380, 0.45f, ui.GetProjection());
                float wsX = 20, wsY = contentY + 398, wsW = 300;
                ui.DrawRect(wsX, wsY, wsW, 14, new Vector3(0.2f), 0.8f);
                ui.DrawRect(wsX, wsY, wsW * wTime.WindStrength, 14, new Vector3(0.3f, 0.8f, 0.5f), 0.9f);
                ui.DrawRect(wsX, wsY, wsW, 14, new Vector3(0.5f), 0.5f);
                if (mouse.IsButtonDown(MouseButton.Left))
                {
                    float mx = mouse.X, my = mouse.Y;
                    if (mx >= wsX && mx <= wsX + wsW && my >= wsY && my <= wsY + 14)
                        wTime.WindStrength = Math.Clamp((mx - wsX) / wsW, 0f, 1f);
                }
                string windLabel = $"{(int)(wTime.WindStrength * 100)}%";
                tr.UpdateText(windLabel);
                tr.Render(20, contentY + 416, 0.45f, ui.GetProjection());

            }
            else if (activeTab == 2)
            {
                DrawTextField(ui, tr, "Search:", strSearch, 20, contentY, 300, 40, 1);

                float listY = contentY + 50;
                float listH = sh - listY - 80;
                ui.DrawRect(20, listY, 300, listH, new Vector3(0.1f), 0.5f);

                var mouse = gameInstance.MouseState;
                if (mouse.Position.X > 20 && mouse.Position.X < 320 && mouse.Position.Y > listY && mouse.Position.Y < listY + listH)
                    listScroll -= mouse.ScrollDelta.Y * 20f;
                if (listScroll < 0) listScroll = 0;

                var allBlocks = Enum.GetValues(typeof(BlockType)).Cast<BlockType>()
                    .Where(b => b != BlockType.AIR && BlocksManager.GetBlock(b).DisplayName.ToLower().Contains(strSearch.ToLower()))
                    .ToList();

                float itemY = listY + 10 - listScroll;
                foreach (var b in allBlocks)
                {
                    if (itemY > listY && itemY < listY + listH - 30)
                    {
                        bool isSel = (selectedItem == b);
                        if (DrawTransparentBtn(ui, tr, BlocksManager.GetBlock(b).DisplayName, 30, itemY, 280, 25, isSel))
                            selectedItem = b;
                    }
                    itemY += 30;
                }

                DrawTextField(ui, tr, "Amount:", strAmount, 340, contentY + 50, 150, 40, 2);
                if (DrawTransparentBtn(ui, tr, "-> Drop Item <-", 340, contentY + 100, 200, 40, false))
                {
                    int amt = int.TryParse(strAmount, out int a) ? a : 1;
                    if (selectedItem != BlockType.AIR)
                    {
                        world.SpawnItem(cam.position + cam.Front * 2f, selectedItem, amt);
                        gameInstance.notifSystem.Add("Dev", $"Spawned {amt}x {selectedItem}", NotifIcon.Success);
                    }
                }

                if (DrawTransparentBtn(ui, tr, "Make Held Unbreakable", 340, contentY + 200, 250, 40, false))
                {
                    int selSlot = (int)gameInstance.GetType().GetField("selectedHotbarSlot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(gameInstance);
                    ItemStack held = inv.GetStack(selSlot);
                    if (held != null)
                    {
                        held.MaxDurability = 999999;
                        held.CurrentDurability = 999999;
                        gameInstance.notifSystem.Add("Dev", "Item upgraded!", NotifIcon.Custom);
                    }
                }
            }
            else if (activeTab == 3)
            {
                DrawTextField(ui, tr, "X:", strTpX, 20, contentY, 150, 40, 3);
                DrawTextField(ui, tr, "Y:", strTpY, 20, contentY + 50, 150, 40, 4);
                DrawTextField(ui, tr, "Z:", strTpZ, 20, contentY + 100, 150, 40, 5);

                if (DrawTransparentBtn(ui, tr, "Teleport", 20, contentY + 160, 150, 50, false))
                {
                    float px = float.TryParse(strTpX, out float x) ? x : cam.position.X;
                    float py = float.TryParse(strTpY, out float y) ? y : cam.position.Y;
                    float pz = float.TryParse(strTpZ, out float z) ? z : cam.position.Z;

                    cam.position = new Vector3(px, py, pz);
                    cam.velocity = Vector3.Zero;
                    cam.ResetFallState();
                    gameInstance.notifSystem.Add("Teleport", $"Warped to {px}, {py}, {pz}", NotifIcon.Success);
                }

                if (DrawTransparentBtn(ui, tr, "Teleport to Sky (F4)", 200, contentY + 160, 200, 50, false))
                {
                    cam.position = new Vector3(cam.position.X, 240, cam.position.Z);
                    cam.velocity = Vector3.Zero;
                    cam.ResetFallState();
                    gameInstance.notifSystem.Add("Teleport", "Sent to sky!", NotifIcon.Custom);
                }
            }
        }

        private bool DrawTransparentBtn(UIRenderer ui, TextRenderer tr, string text, float x, float y, float w, float h, bool isActive)
        {
            var mouse = gameInstance.MouseState;
            bool hover = mouse.Position.X >= x && mouse.Position.X <= x + w && mouse.Position.Y >= y && mouse.Position.Y <= y + h;

            Vector3 color = isActive ? new Vector3(0.5f, 0.2f, 0.9f) : (hover ? new Vector3(0.4f) : new Vector3(0.2f));
            float alpha = hover || isActive ? 0.8f : 0.4f; // Прозрачный фон

            ui.DrawRect(x, y, w, h, color, alpha);
            ui.DrawRect(x, y, 2, h, new Vector3(1), 0.5f); // Рамка слева

            tr.UpdateText(text);
            tr.Render(x + 10, y + (h / 2) - 10, 0.45f, ui.GetProjection()); // Текст немного прозрачный по умолчанию из-за рендера

            bool clicked = hover && mouse.IsButtonPressed(MouseButton.Left);
            if (clicked) gameInstance.Audio.PlayClick();
            return clicked;
        }

        private void DrawTextField(UIRenderer ui, TextRenderer tr, string label, string text, float x, float y, float w, float h, int fieldId)
        {
            tr.UpdateText(label);
            tr.Render(x, y + 10, 0.45f, ui.GetProjection());

            float boxX = x + 100; // Отступ под лейбл
            float boxW = w - 100;

            var mouse = gameInstance.MouseState;
            bool hover = mouse.Position.X >= boxX && mouse.Position.X <= boxX + boxW && mouse.Position.Y >= y && mouse.Position.Y <= y + h;

            if (hover && mouse.IsButtonPressed(MouseButton.Left)) focusedField = fieldId;

            Vector3 color = focusedField == fieldId ? new Vector3(0.4f, 0.4f, 0.6f) : new Vector3(0.1f);
            ui.DrawRect(boxX, y, boxW, h, color, 0.6f);

            string display = text + (focusedField == fieldId && (DateTime.Now.Millisecond % 1000 < 500) ? "_" : "");
            tr.UpdateText(display);
            tr.Render(boxX + 10, y + 10, 0.45f, ui.GetProjection());
        }
    }
}