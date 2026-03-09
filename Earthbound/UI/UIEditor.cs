// UI\UIEditor.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;
using EarthBound.Graphics;

namespace EarthBound.UI
{
    public class UIElementData
    {
        public string Type { get; set; } = "Rect"; // Rect, Text, Button, Image, Slider, Line, Circle, Triangle
        public string Name { get; set; } = "New Element";
        public float X { get; set; } = 100;
        public float Y { get; set; } = 100;
        public float Width { get; set; } = 100;
        public float Height { get; set; } = 100;
        public float Angle { get; set; } = 0;
        public float R { get; set; } = 0.8f;
        public float G { get; set; } = 0.8f;
        public float B { get; set; } = 0.8f;
        public float A { get; set; } = 1.0f;
        public string Text { get; set; } = "Text";
        public float TextScale { get; set; } = 0.5f; // Новый параметр для размера текста
        public string TexturePath { get; set; } = "";
    }

    public enum EditorMode { Select, Move, Resize, Rotate, Brush, Eraser }

    internal class UIEditor
    {
        private Game game;
        public List<UIElementData> Elements = new List<UIElementData>();
        public UIElementData Selected = null;

        private EditorMode CurrentMode = EditorMode.Select;

        private int activeTextField = 0; // 0=None, 1=Text, 2=TexturePath

        private Vector2 dragStartMouse;
        private Vector2 dragStartSize;
        private Vector2 dragOffset;
        private float dragStartAngle;
        private bool isDragging = false;

        // Для кисти и ластика
        private Vector2 lastBrushPos;
        private bool isPaintingOrErasing = false;

        // Undo System
        private List<string> undoStack = new List<string>();

        public UIEditor(Game game)
        {
            this.game = game;
            SaveUndoState();
        }

        private void SaveUndoState()
        {
            string state = JsonSerializer.Serialize(Elements);
            if (undoStack.Count == 0 || undoStack.Last() != state)
            {
                undoStack.Add(state);
                if (undoStack.Count > 30) undoStack.RemoveAt(0);
            }
        }

        private void Undo()
        {
            if (undoStack.Count > 1)
            {
                undoStack.RemoveAt(undoStack.Count - 1);
                string previousState = undoStack.Last();
                Elements = JsonSerializer.Deserialize<List<UIElementData>>(previousState) ?? new List<UIElementData>();
                Selected = null;
                game.Audio.PlayClick();
            }
        }

        public void ProcessTextInput(char c)
        {
            if (Selected == null) return;
            if (activeTextField == 1) Selected.Text += c;
            else if (activeTextField == 2) Selected.TexturePath += c;
        }

        public void ProcessBackspace()
        {
            if (Selected == null) return;
            if (activeTextField == 1 && Selected.Text.Length > 0)
                Selected.Text = Selected.Text.Substring(0, Selected.Text.Length - 1);
            else if (activeTextField == 2 && Selected.TexturePath.Length > 0)
                Selected.TexturePath = Selected.TexturePath.Substring(0, Selected.TexturePath.Length - 1);
        }

        public void DeleteSelected()
        {
            if (Selected != null)
            {
                SaveUndoState();
                Elements.Remove(Selected);
                Selected = null;
                game.Audio.PlayClick();
            }
        }

        public unsafe void UpdateAndRender(UIRenderer ui, TextRenderer tr, TextureArray texArray, float sw, float sh, float dt)
        {
            ui.Prepare();
            ui.DrawTiledBackground(sw, sh);
            ui.DrawRect(0, 0, sw, sh, new Vector3(0.08f, 0.08f, 0.1f), 0.85f); // Более приятный темный фон

            var mouse = game.MouseState;
            var kb = game.KeyboardState;
            bool leftDown = mouse.IsButtonDown(MouseButton.Left);
            bool leftPressed = mouse.IsButtonPressed(MouseButton.Left);
            bool leftReleased = mouse.IsButtonReleased(MouseButton.Left);
            Vector2 m = mouse.Position;

            // Хоткеи
            if (kb.IsKeyDown(Keys.LeftControl) && kb.IsKeyPressed(Keys.Z)) Undo();
            if (kb.IsKeyPressed(Keys.V)) { CurrentMode = EditorMode.Select; game.Audio.PlayClick(); }
            if (kb.IsKeyPressed(Keys.M)) { CurrentMode = EditorMode.Move; game.Audio.PlayClick(); }
            if (kb.IsKeyPressed(Keys.S)) { CurrentMode = EditorMode.Resize; game.Audio.PlayClick(); }
            if (kb.IsKeyPressed(Keys.E)) { CurrentMode = EditorMode.Eraser; game.Audio.PlayClick(); }
            if (kb.IsKeyPressed(Keys.B)) { CurrentMode = EditorMode.Brush; game.Audio.PlayClick(); }
            if (kb.IsKeyPressed(Keys.Delete)) DeleteSelected();

            // Сохраняем стейт при отпускании мыши
            if (leftReleased && (isDragging || isPaintingOrErasing))
            {
                SaveUndoState();
                isDragging = false;
                isPaintingOrErasing = false;
            }

            // --- 1. ОТРИСОВКА ЭЛЕМЕНТОВ (КАНВАС) ---
            foreach (var el in Elements)
            {
                Vector3 col = new Vector3(el.R, el.G, el.B);

                if (el.Type == "Rect")
                    ui.DrawRect(el.X, el.Y, el.Width, el.Height, col, el.A);
                else if (el.Type == "Line")
                {
                    ui.DrawRect(el.X, el.Y + el.Height / 2 - 2, el.Width, 4, col, el.A);
                }
                else if (el.Type == "Circle")
                {
                    // РЕАЛЬНЫЙ КРУГ (отрисовка горизонтальными линиями)
                    float rX = el.Width / 2f;
                    float rY = el.Height / 2f;
                    float cx = el.X + rX;
                    float cy = el.Y + rY;
                    for (float dy = -rY; dy <= rY; dy += 2f) // Шаг 2 пикселя для оптимизации
                    {
                        float dx = rX * MathF.Sqrt(Math.Max(0, 1f - (dy * dy) / (rY * rY)));
                        ui.DrawRect(cx - dx, cy + dy, dx * 2, 2.5f, col, el.A);
                    }
                }
                else if (el.Type == "Triangle")
                {
                    // РЕАЛЬНЫЙ ТРЕУГОЛЬНИК
                    for (float dy = 0; dy <= el.Height; dy += 2f)
                    {
                        float stripW = el.Width * (dy / el.Height);
                        ui.DrawRect(el.X + el.Width / 2 - stripW / 2, el.Y + dy, stripW, 2.5f, col, el.A);
                    }
                }
                else if (el.Type == "Button")
                {
                    ui.DrawButton(el.X, el.Y, el.Width, el.Height, false);
                    float tw = tr.UpdateText(el.Text) * el.TextScale;
                    tr.Render(el.X + (el.Width / 2) - (tw / 2), el.Y + el.Height / 2 - (15 * el.TextScale), el.TextScale, ui.GetProjection());
                }
                else if (el.Type == "Text")
                {
                    tr.UpdateText(el.Text);
                    tr.Render(el.X, el.Y, el.TextScale, ui.GetProjection());
                }
                else if (el.Type == "Image")
                {
                    if (!string.IsNullOrEmpty(el.TexturePath))
                    {
                        int layer = texArray.GetOrLoadLayer(el.TexturePath);
                        float[] verts = {
                            el.X, el.Y, 0, 1, layer,
                            el.X + el.Width, el.Y, 1, 1, layer,
                            el.X + el.Width, el.Y + el.Height, 1, 0, layer,
                            el.X, el.Y + el.Height, 0, 0, layer
                        };
                        ui.RenderQuadCustomVertsArray(verts, texArray, col, el.A);
                    }
                    else
                    {
                        ui.DrawRect(el.X, el.Y, el.Width, el.Height, col, el.A);
                        tr.UpdateText("IMG");
                        tr.Render(el.X + 5, el.Y + 5, 0.4f, ui.GetProjection());
                    }
                }
                else if (el.Type == "Slider")
                {
                    ui.RenderSlider(el.X, el.Y + el.Height / 2 - 10, el.Width, 20, 0.5f, 0f, 1f, false);
                }
            }

            // Рамка выделения
            if (Selected != null)
            {
                ui.DrawRect(Selected.X - 2, Selected.Y - 2, Selected.Width + 4, 2, new Vector3(0.2f, 0.8f, 1f), 1f);
                ui.DrawRect(Selected.X - 2, Selected.Y + Selected.Height, Selected.Width + 4, 2, new Vector3(0.2f, 0.8f, 1f), 1f);
                ui.DrawRect(Selected.X - 2, Selected.Y, 2, Selected.Height, new Vector3(0.2f, 0.8f, 1f), 1f);
                ui.DrawRect(Selected.X + Selected.Width, Selected.Y, 2, Selected.Height, new Vector3(0.2f, 0.8f, 1f), 1f);

                // Resize Handle
                ui.DrawRect(Selected.X + Selected.Width - 6, Selected.Y + Selected.Height - 6, 12, 12, new Vector3(1, 1, 1), 1f);
            }

            // --- РАЗМЕРЫ ПАНЕЛЕЙ ИНТЕРФЕЙСА ---
            float leftW = 60; // Левый тулбар
            float topH = 50;  // Верхнее меню
            float rightW = 320; // Правая панель свойств
            float rightX = sw - rightW;

            bool hoverLeft = m.X <= leftW;
            bool hoverTop = m.Y <= topH;
            bool hoverRight = m.X >= rightX;
            bool hoverUI = hoverLeft || hoverTop || hoverRight;

            // --- 2. ЛОГИКА ИНСТРУМЕНТОВ НА КАНВАСЕ ---
            if (!hoverUI)
            {
                // Поиск элемента под мышкой
                UIElementData hoveredEl = null;
                for (int i = Elements.Count - 1; i >= 0; i--)
                {
                    var el = Elements[i];
                    if (m.X >= el.X && m.X <= el.X + el.Width && m.Y >= el.Y && m.Y <= el.Y + el.Height)
                    {
                        hoveredEl = el;
                        break;
                    }
                }

                if (CurrentMode == EditorMode.Eraser)
                {
                    // ЛАСТИК: Стирает всё, чего касается при зажатой ЛКМ
                    if (leftPressed) SaveUndoState(); // Сохраняем стейт 1 раз в начале клика
                    if (leftDown)
                    {
                        isPaintingOrErasing = true;
                        int removed = Elements.RemoveAll(e => m.X >= e.X && m.X <= e.X + e.Width && m.Y >= e.Y && m.Y <= e.Y + e.Height);
                        if (removed > 0 && Selected != null && !Elements.Contains(Selected)) Selected = null;
                    }
                }
                else if (CurrentMode == EditorMode.Brush)
                {
                    // КИСТЬ: Рисует выбранным элементом при зажатой ЛКМ
                    if (leftPressed) { SaveUndoState(); lastBrushPos = m; }
                    if (leftDown)
                    {
                        isPaintingOrErasing = true;
                        if ((m - lastBrushPos).Length > 15f) // Шаг кисти (расстояние между спавнами)
                        {
                            string brushType = Selected != null ? Selected.Type : "Rect";
                            float bw = Selected != null ? Selected.Width : 20;
                            float bh = Selected != null ? Selected.Height : 20;
                            var copy = new UIElementData
                            {
                                Type = brushType,
                                X = m.X - bw / 2,
                                Y = m.Y - bh / 2,
                                Width = bw,
                                Height = bh,
                                R = Selected != null ? Selected.R : 0.8f,
                                G = Selected != null ? Selected.G : 0.8f,
                                B = Selected != null ? Selected.B : 0.8f,
                                A = Selected != null ? Selected.A : 1.0f,
                                Text = Selected != null ? Selected.Text : "",
                                TexturePath = Selected != null ? Selected.TexturePath : ""
                            };
                            Elements.Add(copy);
                            lastBrushPos = m;
                        }
                    }
                }
                else if (leftPressed) // Select, Move, Resize
                {
                    activeTextField = 0;
                    bool hitHandle = false;

                    if (Selected != null && (CurrentMode == EditorMode.Resize || CurrentMode == EditorMode.Select))
                    {
                        if (m.X >= Selected.X + Selected.Width - 10 && m.X <= Selected.X + Selected.Width + 10 &&
                            m.Y >= Selected.Y + Selected.Height - 10 && m.Y <= Selected.Y + Selected.Height + 10)
                        {
                            SaveUndoState();
                            isDragging = true;
                            dragStartMouse = m;
                            dragStartSize = new Vector2(Selected.Width, Selected.Height);
                            hitHandle = true;
                            CurrentMode = EditorMode.Resize;
                        }
                    }

                    if (!hitHandle && hoveredEl != null)
                    {
                        Selected = hoveredEl;
                        if (CurrentMode == EditorMode.Select) CurrentMode = EditorMode.Move;

                        SaveUndoState();
                        isDragging = true;
                        dragOffset = new Vector2(m.X - Selected.X, m.Y - Selected.Y);
                        dragStartMouse = m;
                    }
                    else if (!hitHandle)
                    {
                        Selected = null;
                    }
                }

                // Выполнение драга (перемещение/ресайз)
                if (leftDown && isDragging && Selected != null)
                {
                    if (CurrentMode == EditorMode.Move)
                    {
                        Selected.X = (float)Math.Round(m.X - dragOffset.X);
                        Selected.Y = (float)Math.Round(m.Y - dragOffset.Y);
                    }
                    else if (CurrentMode == EditorMode.Resize)
                    {
                        Selected.Width = (float)Math.Max(10, Math.Round(dragStartSize.X + (m.X - dragStartMouse.X)));
                        Selected.Height = (float)Math.Max(10, Math.Round(dragStartSize.Y + (m.Y - dragStartMouse.Y)));
                    }
                }
            }

            // --- 3. ОТРИСОВКА ИНТЕРФЕЙСА ---

            // ВЕРХНЕЕ МЕНЮ (Файлы и добавление)
            ui.DrawRect(0, 0, sw, topH, new Vector3(0.12f, 0.12f, 0.14f), 1f);
            ui.DrawRect(0, topH, sw, 2, new Vector3(0.2f), 1f); // Тень

            float bx = leftW + 10;
            // File tools
            if (DrawTopBtn(ui, tr, "Save", bx, 10, 60, 30, m, leftPressed)) Save(); bx += 70;
            if (DrawTopBtn(ui, tr, "Load", bx, 10, 60, 30, m, leftPressed)) Load(); bx += 70;
            if (DrawTopBtn(ui, tr, "Export", bx, 10, 70, 30, m, leftPressed)) ExportToClipboard(); bx += 80;
            if (DrawTopBtn(ui, tr, "Clear", bx, 10, 60, 30, m, leftPressed)) { SaveUndoState(); Elements.Clear(); Selected = null; }
            bx += 70;
            if (DrawTopBtn(ui, tr, "Exit", bx, 10, 60, 30, m, leftPressed)) { Selected = null; game.CurrentState = GameState.MainMenu; }
            bx += 90;

            // Add elements
            ui.DrawRect(bx, 15, 2, 20, new Vector3(0.3f), 1f); bx += 15; // Разделитель
            if (DrawTopBtn(ui, tr, "+ Rect", bx, 10, 70, 30, m, leftPressed)) AddElement("Rect"); bx += 80;
            if (DrawTopBtn(ui, tr, "+ Circle", bx, 10, 80, 30, m, leftPressed)) AddElement("Circle"); bx += 90;
            if (DrawTopBtn(ui, tr, "+ Triangle", bx, 10, 100, 30, m, leftPressed)) AddElement("Triangle"); bx += 110;
            if (DrawTopBtn(ui, tr, "+ Text", bx, 10, 60, 30, m, leftPressed)) AddElement("Text"); bx += 70;
            if (DrawTopBtn(ui, tr, "+ Button", bx, 10, 80, 30, m, leftPressed)) AddElement("Button"); bx += 90;
            if (DrawTopBtn(ui, tr, "+ Image", bx, 10, 70, 30, m, leftPressed)) AddElement("Image");

            // ЛЕВЫЙ ТУЛБАР (Инструменты)
            ui.DrawRect(0, 0, leftW, sh, new Vector3(0.1f, 0.1f, 0.12f), 1f);
            ui.DrawRect(leftW, 0, 2, sh, new Vector3(0.2f), 1f);

            float ty = topH + 20;
            if (DrawSideTool(ui, tr, "Sel", 10, ty, m, leftPressed, CurrentMode == EditorMode.Select)) CurrentMode = EditorMode.Select; ty += 50;
            if (DrawSideTool(ui, tr, "Mov", 10, ty, m, leftPressed, CurrentMode == EditorMode.Move)) CurrentMode = EditorMode.Move; ty += 50;
            if (DrawSideTool(ui, tr, "Scl", 10, ty, m, leftPressed, CurrentMode == EditorMode.Resize)) CurrentMode = EditorMode.Resize; ty += 50;
            ui.DrawRect(15, ty, 30, 2, new Vector3(0.3f), 1f); ty += 15; // Разделитель
            if (DrawSideTool(ui, tr, "Brs", 10, ty, m, leftPressed, CurrentMode == EditorMode.Brush)) CurrentMode = EditorMode.Brush; ty += 50;
            if (DrawSideTool(ui, tr, "Ers", 10, ty, m, leftPressed, CurrentMode == EditorMode.Eraser)) CurrentMode = EditorMode.Eraser;


            // ПРАВАЯ ПАНЕЛЬ СВОЙСТВ
            if (Selected != null)
            {
                ui.DrawRect(rightX, topH, rightW, sh - topH, new Vector3(0.12f, 0.12f, 0.14f), 1f);
                ui.DrawRect(rightX, topH, 2, sh - topH, new Vector3(0.2f), 1f);

                float py = topH + 15;

                // Заголовок панели
                tr.UpdateText($"Properties: {Selected.Type}");
                tr.Render(rightX + 15, py, 0.5f, ui.GetProjection()); py += 35;
                ui.DrawRect(rightX + 15, py, rightW - 30, 2, new Vector3(0.3f), 1f); py += 15;

                // Базовые свойства (Текст)
                tr.UpdateText($"X: {(int)Selected.X}  Y: {(int)Selected.Y}");
                tr.Render(rightX + 15, py, 0.35f, ui.GetProjection()); py += 20;
                tr.UpdateText($"W: {(int)Selected.Width}  H: {(int)Selected.Height}");
                tr.Render(rightX + 15, py, 0.35f, ui.GetProjection()); py += 30;

                // Специфичные поля
                if (Selected.Type == "Text" || Selected.Type == "Button")
                {
                    DrawInputBox(ui, tr, "Text:", Selected.Text, rightX + 15, ref py, m, leftPressed, 1);
                    Selected.TextScale = DrawEditorSlider(ui, tr, "Text Scale", Selected.TextScale, 0.1f, 3.0f, rightX + 15, ref py, m, leftDown);
                }

                if (Selected.Type == "Image")
                {
                    DrawInputBox(ui, tr, "Texture Path:", Selected.TexturePath, rightX + 15, ref py, m, leftPressed, 2);
                }

                ui.DrawRect(rightX + 15, py, rightW - 30, 2, new Vector3(0.3f), 1f); py += 15;

                // Цвета
                Selected.R = DrawEditorSlider(ui, tr, "Red", Selected.R, 0, 1, rightX + 15, ref py, m, leftDown);
                Selected.G = DrawEditorSlider(ui, tr, "Green", Selected.G, 0, 1, rightX + 15, ref py, m, leftDown);
                Selected.B = DrawEditorSlider(ui, tr, "Blue", Selected.B, 0, 1, rightX + 15, ref py, m, leftDown);
                Selected.A = DrawEditorSlider(ui, tr, "Alpha", Selected.A, 0, 1, rightX + 15, ref py, m, leftDown);

                // Кнопка удаления в самом низу
                if (DrawTopBtn(ui, tr, "Delete Element", rightX + 15, sh - 50, rightW - 30, 35, m, leftPressed)) DeleteSelected();
            }
            else
            {
                // Подсказка, если ничего не выбрано
                tr.UpdateText("Select an element");
                tr.Render(rightX + 60, sh / 2, 0.4f, ui.GetProjection());
            }
        }

        // --- ВСПОМОГАТЕЛЬНЫЕ ФУНКЦИИ ОТРИСОВКИ ---

        private bool DrawTopBtn(UIRenderer ui, TextRenderer tr, string text, float x, float y, float w, float h, Vector2 m, bool clicked)
        {
            bool hover = m.X >= x && m.X <= x + w && m.Y >= y && m.Y <= y + h;
            ui.DrawRect(x, y, w, h, hover ? new Vector3(0.3f, 0.4f, 0.8f) : new Vector3(0.2f, 0.2f, 0.25f), 1f);

            // Рамка кнопки
            ui.DrawRect(x, y, w, 1, new Vector3(0.4f), 1f);
            ui.DrawRect(x, y + h - 1, w, 1, new Vector3(0.1f), 1f);

            float textWidth = tr.UpdateText(text);
            tr.Render(x + (w / 2) - (textWidth * 0.35f / 2), y + h / 2 - 7, 0.35f, ui.GetProjection());

            if (hover && clicked) { game.Audio.PlayClick(); return true; }
            return false;
        }

        private bool DrawSideTool(UIRenderer ui, TextRenderer tr, string text, float x, float y, Vector2 m, bool clicked, bool isActive)
        {
            float size = 40;
            bool hover = m.X >= x && m.X <= x + size && m.Y >= y && m.Y <= y + size;

            Vector3 col = isActive ? new Vector3(0.2f, 0.6f, 0.9f) : (hover ? new Vector3(0.3f, 0.3f, 0.35f) : new Vector3(0.15f, 0.15f, 0.18f));
            ui.DrawRect(x, y, size, size, col, 1f);

            float textWidth = tr.UpdateText(text);
            tr.Render(x + (size / 2) - (textWidth * 0.35f / 2), y + size / 2 - 7, 0.35f, ui.GetProjection());

            if (hover && clicked) { game.Audio.PlayClick(); return true; }
            return false;
        }

        private void DrawInputBox(UIRenderer ui, TextRenderer tr, string label, string val, float x, ref float y, Vector2 m, bool clicked, int fieldId)
        {
            tr.UpdateText(label);
            tr.Render(x, y, 0.4f, ui.GetProjection());

            float boxY = y + 20;
            float boxW = 290;
            bool hover = m.X >= x && m.X <= x + boxW && m.Y >= boxY && m.Y <= boxY + 30;

            if (hover && clicked) activeTextField = fieldId;

            ui.DrawRect(x, boxY, boxW, 30, activeTextField == fieldId ? new Vector3(0.2f, 0.3f, 0.5f) : new Vector3(0.1f), 1f);
            ui.DrawRect(x, boxY, boxW, 1, new Vector3(0.3f), 1f); // Top border

            string display = val + (activeTextField == fieldId && (DateTime.Now.Millisecond % 1000 < 500) ? "_" : "");

            // Защита от слишком длинного текста
            if (display.Length > 25) display = "..." + display.Substring(display.Length - 25);

            tr.UpdateText(display);
            tr.Render(x + 10, boxY + 7, 0.35f, ui.GetProjection());

            y += 60;
        }

        private float DrawEditorSlider(UIRenderer ui, TextRenderer tr, string lbl, float val, float min, float max, float x, ref float y, Vector2 m, bool leftDown)
        {
            tr.UpdateText($"{lbl}: {val:0.00}");
            tr.Render(x, y, 0.4f, ui.GetProjection());

            float w = 290;
            float h = 15;
            float ty = y + 20;

            bool hover = m.X >= x && m.X <= x + w && m.Y >= ty - 5 && m.Y <= ty + h + 5;
            if (hover && leftDown)
            {
                float t = (m.X - x) / w;
                float oldVal = val;
                val = Math.Clamp(min + t * (max - min), min, max);
                if (oldVal != val && !isDragging) { SaveUndoState(); isDragging = true; } // Сохраняем начало движения ползунка
            }

            // Трек
            ui.DrawRect(x, ty + h / 2 - 2, w, 4, new Vector3(0.05f), 1f);

            // Заполненная часть
            float fillW = w * ((val - min) / (max - min));
            ui.DrawRect(x, ty + h / 2 - 2, fillW, 4, new Vector3(0.3f, 0.6f, 0.9f), 1f);

            // Ручка
            ui.DrawRect(x + fillW - 5, ty, 10, h, new Vector3(0.8f), 1f);

            y += 45;
            return val;
        }

        private void AddElement(string type)
        {
            SaveUndoState();
            var el = new UIElementData { Type = type, X = 300, Y = 300 };

            if (type == "Text") { el.Width = 200; el.Height = 40; el.Text = "New Text"; }
            else if (type == "Button") { el.Width = 150; el.Height = 40; el.Text = "Button"; }
            else if (type == "Image") { el.Width = 100; el.Height = 100; el.TexturePath = "ui/hud/crosshair.png"; }
            else if (type == "Slider") { el.Width = 200; el.Height = 40; }
            else if (type == "Line") { el.Width = 200; el.Height = 10; }
            else if (type == "Circle") { el.Width = 100; el.Height = 100; }
            else if (type == "Triangle") { el.Width = 100; el.Height = 100; }
            else { el.Width = 100; el.Height = 100; }

            Elements.Add(el);
            Selected = el;
            CurrentMode = EditorMode.Move;
            game.Audio.PlayClick();
        }

        private void Save()
        {
            try
            {
                if (!Directory.Exists("saves")) Directory.CreateDirectory("saves");
                string json = JsonSerializer.Serialize(Elements, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText("saves/ui_layout.json", json);
                game.notifSystem.Add("UI Editor", "Saved to saves/ui_layout.json", NotifIcon.Success);
            }
            catch (Exception ex) { game.notifSystem.Add("Error", ex.Message, NotifIcon.Error); }
        }

        private void Load()
        {
            try
            {
                if (File.Exists("saves/ui_layout.json"))
                {
                    SaveUndoState();
                    string json = File.ReadAllText("saves/ui_layout.json");
                    Elements = JsonSerializer.Deserialize<List<UIElementData>>(json) ?? new List<UIElementData>();
                    Selected = null;
                    game.notifSystem.Add("UI Editor", "Loaded successfully!", NotifIcon.Success);
                }
                else game.notifSystem.Add("UI Editor", "No saved layout found.", NotifIcon.Warning);
            }
            catch (Exception ex) { game.notifSystem.Add("Error", ex.Message, NotifIcon.Error); }
        }

        public unsafe void ExportToClipboard()
        {
            try
            {
                string json = JsonSerializer.Serialize(Elements, new JsonSerializerOptions { WriteIndented = true });
                GLFW.SetClipboardString(game.WindowPtr, json);
                game.notifSystem.Add("Export Success", "JSON is copied to clipboard!", NotifIcon.Success);
            }
            catch (Exception ex) { game.notifSystem.Add("Error", ex.Message, NotifIcon.Error); }
        }
    }
}