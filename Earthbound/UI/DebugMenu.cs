using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;
using System;
using System.Collections.Generic;

namespace EarthBound.UI
{
    internal class DebugMenu
    {
        public bool IsVisible { get; set; } = false;

        // Weather
        private int weatherMode = 0; // 0 = None, 1 = Rain, 2 = Snow
        private string[] weatherOptions = { "None", "Rain", "Snow" };

        // Time input
        private string timeInput = "300";
        private bool isTimeInputFocused = false;

        // Health input
        private string healthInput = "20";
        private bool isHealthInputFocused = false;

        // Hunger input
        private string hungerInput = "20";
        private bool isHungerInputFocused = false;

        // Item spawn input
        private string itemNameInput = "";
        private bool isItemNameFocused = false;

        private float panelY = 50;
        private const float PANEL_WIDTH = 400;
        private const float PANEL_HEIGHT = 700;

        public DebugMenu()
        {
        }

        public void Update(KeyboardState keyboard)
        {
            // Toggle menu on F7
            if (keyboard.IsKeyPressed(Keys.F7))
            {
                IsVisible = !IsVisible;
            }
        }

        public void Render(TextRenderer textRenderer, UIRenderer uiRenderer, float gameTime, 
                          float fps, int playerHealth, Matrix4 proj, 
                          World.WorldTime worldTime)
        {
            if (!IsVisible) return;

            // Draw semi-transparent background panel
            DrawPanel(uiRenderer, 20, panelY, PANEL_WIDTH, PANEL_HEIGHT, new Vector3(0.1f, 0.1f, 0.1f), 0.8f, proj);

            float y = panelY + 20;
            float x = 40;
            float lineHeight = 35;

            // Title
            textRenderer.UpdateText("=== DEBUG MENU (F7) ===");
            textRenderer.Render(x, y, 0.7f, proj);
            y += lineHeight * 1.5f;

            // --- WEATHER CONTROL ---
            textRenderer.UpdateText("Weather:");
            textRenderer.Render(x, y, 0.5f, proj);
            y += lineHeight;

            for (int i = 0; i < weatherOptions.Length; i++)
            {
                string prefix = weatherMode == i ? "[X] " : "[ ] ";
                textRenderer.UpdateText($"{prefix}{weatherOptions[i]}");
                textRenderer.Render(x + 20, y, 0.45f, proj);
                y += lineHeight * 0.8f;
            }

            y += lineHeight * 0.5f;

            // --- TIME CONTROL ---
            textRenderer.UpdateText("Time (0-1200):");
            textRenderer.Render(x, y, 0.5f, proj);
            y += lineHeight;

            DrawInputField(uiRenderer, x + 20, y, 150, 30, isTimeInputFocused, new Vector3(0.3f, 0.3f, 0.3f), proj);
            textRenderer.UpdateText(timeInput);
            textRenderer.Render(x + 25, y + 5, 0.45f, proj);
            y += lineHeight;

            // --- HEALTH CONTROL ---
            textRenderer.UpdateText("Health (0-20):");
            textRenderer.Render(x, y, 0.5f, proj);
            y += lineHeight;

            DrawInputField(uiRenderer, x + 20, y, 150, 30, isHealthInputFocused, new Vector3(0.3f, 0.1f, 0.1f), proj);
            textRenderer.UpdateText(healthInput);
            textRenderer.Render(x + 25, y + 5, 0.45f, proj);
            y += lineHeight;

            // --- HUNGER CONTROL ---
            textRenderer.UpdateText("Hunger (0-20):");
            textRenderer.Render(x, y, 0.5f, proj);
            y += lineHeight;

            DrawInputField(uiRenderer, x + 20, y, 150, 30, isHungerInputFocused, new Vector3(0.2f, 0.1f, 0.2f), proj);
            textRenderer.UpdateText(hungerInput);
            textRenderer.Render(x + 25, y + 5, 0.45f, proj);
            y += lineHeight;

            y += lineHeight * 0.5f;

            // --- ITEM SPAWN ---
            textRenderer.UpdateText("Item Name:");
            textRenderer.Render(x, y, 0.5f, proj);
            y += lineHeight;

            DrawInputField(uiRenderer, x + 20, y, 200, 30, isItemNameFocused, new Vector3(0.2f, 0.2f, 0.1f), proj);
            textRenderer.UpdateText(itemNameInput.Length > 0 ? itemNameInput : "Enter item name");
            textRenderer.Render(x + 25, y + 5, 0.45f, proj);
            y += lineHeight;

            // Spawn button
            DrawButton(uiRenderer, x + 220, y - lineHeight, 150, 30, new Vector3(0.2f, 0.5f, 0.2f), proj);
            textRenderer.UpdateText("[SPAWN]");
            textRenderer.Render(x + 250, y - lineHeight + 5, 0.45f, proj);

            // Info at bottom
            y = panelY + PANEL_HEIGHT - 40;
            textRenderer.UpdateText($"FPS: {fps}");
            textRenderer.Render(x, y, 0.4f, proj);
        }

        private void DrawPanel(UIRenderer uiRenderer, float x, float y, float w, float h, Vector3 color, float alpha, Matrix4 proj)
        {
            float[] verts = new float[]
            {
                x,     y,     0, 0,
                x + w, y,     1, 0,
                x + w, y + h, 1, 1,
                x,     y + h, 0, 1
            };

            uiRenderer.RenderQuadCustomVerts(verts, null, color, alpha);
        }

        private void DrawInputField(UIRenderer uiRenderer, float x, float y, float w, float h, bool focused, Vector3 color, Matrix4 proj)
        {
            float[] verts = new float[]
            {
                x,     y,     0, 0,
                x + w, y,     1, 0,
                x + w, y + h, 1, 1,
                x,     y + h, 0, 1
            };

            uiRenderer.RenderQuadCustomVerts(verts, null, color, 1.0f);
        }

        private void DrawButton(UIRenderer uiRenderer, float x, float y, float w, float h, Vector3 color, Matrix4 proj)
        {
            float[] verts = new float[]
            {
                x,     y,     0, 0,
                x + w, y,     1, 0,
                x + w, y + h, 1, 1,
                x,     y + h, 0, 1
            };

            uiRenderer.RenderQuadCustomVerts(verts, null, color, 1.0f);
        }

        public void HandleInput(KeyboardState keyboard, MouseState mouse)
        {
            if (!IsVisible) return;

            // Weather selection (number keys 0-2)
            if (keyboard.IsKeyPressed(Keys.D0)) weatherMode = 0;
            if (keyboard.IsKeyPressed(Keys.D1)) weatherMode = 1;
            if (keyboard.IsKeyPressed(Keys.D2)) weatherMode = 2;

            // Check if clicking on input fields or buttons (simplified - use screen positions)
            // In real implementation, you'd have proper button bounds checking
        }

        public int GetWeatherMode => weatherMode;
        
        public float GetTimeValue
        {
            get
            {
                if (float.TryParse(timeInput, out float t))
                    return Math.Clamp(t, 0, 1200);
                return 300;
            }
        }

        public float GetHealthValue
        {
            get
            {
                if (float.TryParse(healthInput, out float h))
                    return Math.Clamp(h, 0, 20);
                return 20;
            }
        }

        public float GetHungerValue
        {
            get
            {
                if (float.TryParse(hungerInput, out float h))
                    return Math.Clamp(h, 0, 20);
                return 20;
            }
        }

        public string GetItemToSpawn => itemNameInput;

        public void UpdateInputs(char key, bool backspace)
        {
            if (isTimeInputFocused)
            {
                if (backspace && timeInput.Length > 0)
                    timeInput = timeInput.Substring(0, timeInput.Length - 1);
                else if (char.IsDigit(key) || key == '.')
                    timeInput += key;
            }
            else if (isHealthInputFocused)
            {
                if (backspace && healthInput.Length > 0)
                    healthInput = healthInput.Substring(0, healthInput.Length - 1);
                else if (char.IsDigit(key))
                    healthInput += key;
            }
            else if (isHungerInputFocused)
            {
                if (backspace && hungerInput.Length > 0)
                    hungerInput = hungerInput.Substring(0, hungerInput.Length - 1);
                else if (char.IsDigit(key))
                    hungerInput += key;
            }
            else if (isItemNameFocused)
            {
                if (backspace && itemNameInput.Length > 0)
                    itemNameInput = itemNameInput.Substring(0, itemNameInput.Length - 1);
                else if (char.IsLetterOrDigit(key) || key == '_')
                    itemNameInput += key;
            }
        }
    }
}
