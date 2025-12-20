using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using Minecraft_Clone_Tutorial_Series_videoproj.UI;
using Minecraft_Clone_Tutorial_Series_videoproj.World;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Minecraft_Clone_Tutorial_Series_videoproj
{
    // Состояния игры
    public enum GameState
    {
        MainMenu,
        WorldSelect,
        CreateWorld,
        Settings,
        Loading,
        Playing,
        Paused
    }

    internal class Game : GameWindow
    {
        // === ГРАФИКА И МИР ===
        ShaderProgram shader;
        Camera camera;
        WorldClass world;
        UIRenderer uiRenderer;
        TextRenderer textRenderer;

        // === СОСТОЯНИЕ ===
        public GameState CurrentState = GameState.MainMenu;
        bool isGameLoaded = false;

        // === ПЕРЕМЕННЫЕ ДЛЯ МЕНЮ ===
        List<WorldMetadata> savedWorlds = new List<WorldMetadata>();
        int selectedWorldIndex = -1;
        string inputWorldName = "New World";
        string inputSeed = "";
        bool isTypingName = false;
        bool isTypingSeed = false;

        // Для двойного клика
        double lastClickTime = 0;
        int lastClickIndex = -1;

        // Данные текущей сессии
        string currentWorldFolder = "";
        int currentSeed = 0;

        // FPS
        int fps = 0;
        int frames = 0;
        double frameTime = 0;

        public Game(int width, int height)
            : base(GameWindowSettings.Default, new NativeWindowSettings()
            {
                ClientSize = new Vector2i(width, height),
                Title = "Earthbound",
                NumberOfSamples = 0
            })
        {
            VSync = VSyncMode.On;
            CenterWindow(new Vector2i(width, height));
            SaveManager.Init(); // Проверяем папку saves
        }

        protected override void OnLoad()
        {
            base.OnLoad();

            // OpenGL настройки
            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace);
            GL.CullFace(TriangleFace.Back);
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.ClearColor(0.5f, 0.7f, 1f, 1f);

            // Инициализация систем
            shader = new ShaderProgram("Default.vert", "Default.frag");
            uiRenderer = new UIRenderer();
            textRenderer = new TextRenderer(Size.X, Size.Y);
            camera = new Camera(Size.X, Size.Y, new Vector3(0, 100, 0));

            // В меню курсор должен быть виден
            CursorState = CursorState.Normal;

            // Получаем список миров при запуске
            savedWorlds = SaveManager.GetWorlds();
        }

        protected override void OnUpdateFrame(FrameEventArgs args)
        {
            base.OnUpdateFrame(args);

            // Счетчик FPS
            frameTime += args.Time;
            frames++;
            if (frameTime >= 1.0)
            {
                fps = frames;
                frames = 0;
                frameTime = 0;
            }

            // Логика состояний
            switch (CurrentState)
            {
                case GameState.Loading:
                    UpdateLoading();
                    break;

                case GameState.Playing:
                    if (IsFocused && CursorState == CursorState.Grabbed)
                    {
                        camera.Update(KeyboardState, MouseState, args, world);
                        world.UpdateChunksAroundPlayer(camera.position, 8);
                    }

                    // Пауза по ESC
                    if (KeyboardState.IsKeyPressed(Keys.Escape))
                    {
                        CurrentState = GameState.Paused;
                        CursorState = CursorState.Normal;
                    }
                    break;

                case GameState.Paused:
                    if (KeyboardState.IsKeyPressed(Keys.Escape))
                    {
                        CurrentState = GameState.Playing;
                        CursorState = CursorState.Grabbed;
                    }
                    break;
            }
        }

        // Генерация мира (покадрово)
        private void UpdateLoading()
        {
            // Генерация спавна
            if (world.GenerateSpawnArea(6))
            {
                // Поиск безопасной точки
                int y = 150;
                while (!world.IsBlockSolid(0, y, 0) && y > 0) y--;
                camera.position = new Vector3(0.5f, y + 2.5f, 0.5f);

                world.BuildAllMeshes();
                isGameLoaded = true;
                CurrentState = GameState.Playing;
                CursorState = CursorState.Grabbed;

                // Сохраняем дату входа
                SaveManager.UpdateWorldData(currentWorldFolder, savedWorlds[selectedWorldIndex].Name, currentSeed);
            }
        }

        protected override void OnRenderFrame(FrameEventArgs args)
        {
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

            switch (CurrentState)
            {
                case GameState.MainMenu:
                    RenderMainMenu();
                    break;
                case GameState.WorldSelect:
                    RenderWorldSelect();
                    break;
                case GameState.CreateWorld:
                    RenderCreateWorld();
                    break;
                case GameState.Settings:
                    RenderSettings();
                    break;
                case GameState.Loading:
                    RenderLoading();
                    break;
                case GameState.Playing:
                    RenderGame();
                    break;
                case GameState.Paused:
                    RenderGame(); // Рисуем игру на фоне
                    RenderPauseMenu();
                    break;
            }

            Context.SwapBuffers();
        }

        // ======================= РЕНДЕР ИГРЫ =======================

        private void RenderGame()
        {
            // Небо
            bool isUnderwater = world != null && world.IsWater(camera.position.X, camera.position.Y + 1.62f, camera.position.Z);
            if (isUnderwater) GL.ClearColor(0.0f, 0.1f, 0.4f, 1.0f);
            else GL.ClearColor(0.5f, 0.7f, 1.0f, 1.0f);

            shader.Bind();

            // Туман
            GL.Uniform3(GL.GetUniformLocation(shader.ID, "fogColor"), isUnderwater ? new Vector3(0, 0.1f, 0.4f) : new Vector3(0.5f, 0.7f, 1f));
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "fogDensity"), isUnderwater ? 0.15f : 0.007f);

            Matrix4 model = Matrix4.Identity;
            Matrix4 view = camera.GetViewMatrix();
            Matrix4 projection = camera.GetProjectionMatrix();

            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref view);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref projection);

            if (world != null)
            {
                GL.Disable(EnableCap.Blend);
                world.RenderSolid(shader);
                GL.Enable(EnableCap.Blend);
                world.RenderTransparent(shader);
            }

            // HUD
            if (CurrentState == GameState.Playing)
            {
                uiRenderer.RenderCrosshair();
                string info = $"FPS: {fps}\nXYZ: {(int)camera.position.X} {(int)camera.position.Y} {(int)camera.position.Z}";
                textRenderer.UpdateText(info);
                textRenderer.Render(new Vector2(0.01f, 0.01f), 0.3f);
            }
        }

        // ======================= UI СИСТЕМА =======================

        // Хелпер для кнопки
        private bool DrawButton(string text, float x, float y, float w, float h)
        {
            // Мышь в NDC (-1..1)
            Vector2 mouse = MouseState.Position;
            float mx = (mouse.X / Size.X) * 2f - 1f;
            float my = -((mouse.Y / Size.Y) * 2f - 1f); // Инверсия Y

            bool hover = mx >= x - w && mx <= x + w && my >= y - h && my <= y + h;

            // Цвет: Серый, если навели - светлее
            Vector3 color = hover ? new Vector3(0.7f, 0.7f, 0.7f) : new Vector3(0.5f, 0.5f, 0.5f);

            // Окантовка (Черный прямоугольник чуть больше)
            uiRenderer.DrawRect(x, y, w + 0.005f, h + 0.01f, Vector3.Zero);
            // Сама кнопка
            uiRenderer.DrawRect(x, y, w, h, color);

            // Текст по центру
            // Считаем примерную ширину текста (очень грубо, шрифт моноширинный)
            float textScale = 0.5f;
            float textW = text.Length * 0.015f;
            // Перевод координат для TextRenderer (он использует 0..1, где 0,0 - верх-лево)
            float tx = (x + 1f) / 2f - textW;
            float ty = (1f - y) / 2f - 0.02f;

            textRenderer.UpdateText(text);
            textRenderer.Render(new Vector2(tx, ty), textScale);

            // Обработка нажатия (только если кнопка мыши только что нажата)
            if (hover && MouseState.IsButtonPressed(MouseButton.Left))
            {
                return true;
            }
            return false;
        }

        // ======================= МЕНЮ ЭКРАНЫ =======================

        private void RenderMainMenu()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground((float)Size.X / Size.Y);

            // Заголовок
            textRenderer.UpdateText("EARTHBOUND");
            textRenderer.Render(new Vector2(0.35f, 0.1f), 1.0f);

            if (DrawButton("PLAY", 0f, 0.3f, 0.3f, 0.08f))
            {
                CurrentState = GameState.WorldSelect;
                savedWorlds = SaveManager.GetWorlds();
                selectedWorldIndex = -1;
            }

            if (DrawButton("SETTINGS", 0f, 0.0f, 0.3f, 0.08f))
            {
                CurrentState = GameState.Settings;
            }

            if (DrawButton("EXIT", 0f, -0.3f, 0.3f, 0.08f))
            {
                Close();
            }
        }

        private void RenderSettings()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground((float)Size.X / Size.Y);

            textRenderer.UpdateText("Сорян нечего щяс настраивать");
            textRenderer.Render(new Vector2(0.1f, 0.4f), 0.5f);

            if (DrawButton("Back", 0f, -0.5f, 0.3f, 0.08f))
            {
                CurrentState = GameState.MainMenu;
            }
        }

        private void RenderWorldSelect()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground((float)Size.X / Size.Y);

            textRenderer.UpdateText("Select World");
            textRenderer.Render(new Vector2(0.35f, 0.05f), 0.7f);

            // Список миров
            float startY = 0.6f;
            for (int i = 0; i < savedWorlds.Count; i++)
            {
                float y = startY - (i * 0.25f);
                WorldMetadata w = savedWorlds[i];

                // Плашка мира
                bool isSelected = (i == selectedWorldIndex);
                Vector3 color = isSelected ? new Vector3(0.6f, 0.6f, 0.6f) : new Vector3(0.4f, 0.4f, 0.4f);

                // Рисуем рамку и фон слота
                uiRenderer.DrawRect(0f, y, 0.6f, 0.1f, new Vector3(0, 0, 0)); // Border
                uiRenderer.DrawRect(0f, y, 0.59f, 0.09f, color);

                // Текст инфо о мире
                string line1 = $"{w.Name} ({w.GameMode})";
                string line2 = $"{w.LastPlayed}";

                textRenderer.UpdateText(line1);
                textRenderer.Render(new Vector2(0.25f, 0.5f - (y + 0.05f) / 2f), 0.4f); // Конвертация координат

                textRenderer.UpdateText(line2);
                textRenderer.Render(new Vector2(0.25f, 0.5f - (y - 0.05f) / 2f), 0.3f);

                // Логика клика по слоту
                Vector2 mouse = MouseState.Position;
                float mx = (mouse.X / Size.X) * 2f - 1f;
                float my = -((mouse.Y / Size.Y) * 2f - 1f);

                if (mx >= -0.6f && mx <= 0.6f && my >= y - 0.1f && my <= y + 0.1f)
                {
                    if (MouseState.IsButtonPressed(MouseButton.Left))
                    {
                        if (selectedWorldIndex == i && (TimeSinceStart() - lastClickTime) < 0.5f)
                        {
                            // Двойной клик -> Загрузка
                            LoadWorld(i);
                        }
                        else
                        {
                            selectedWorldIndex = i;
                            lastClickTime = TimeSinceStart();
                        }
                    }
                }
            }

            // Кнопки управления
            if (DrawButton("Create World", -0.4f, -0.8f, 0.25f, 0.08f))
            {
                CurrentState = GameState.CreateWorld;
                inputWorldName = "New World";
                inputSeed = "";
            }

            bool canDelete = selectedWorldIndex >= 0 && selectedWorldIndex < savedWorlds.Count;
            if (canDelete)
            {
                if (DrawButton("Delete World", 0.4f, -0.8f, 0.25f, 0.08f))
                {
                    SaveManager.DeleteWorld(savedWorlds[selectedWorldIndex].FolderName);
                    savedWorlds = SaveManager.GetWorlds();
                    selectedWorldIndex = -1;
                }
            }

            if (DrawButton("Back", 0f, -0.9f, 0.2f, 0.06f))
            {
                CurrentState = GameState.MainMenu;
            }
        }

        private void LoadWorld(int index)
        {
            var meta = savedWorlds[index];
            currentWorldFolder = meta.FolderName;
            currentSeed = meta.Seed;

            // Сброс мира
            world = new WorldClass(currentSeed);
            isGameLoaded = false;
            CurrentState = GameState.Loading;
        }

        private void RenderCreateWorld()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground((float)Size.X / Size.Y);

            textRenderer.UpdateText("Create New World");
            textRenderer.Render(new Vector2(0.3f, 0.1f), 0.7f);

            // Поле ввода имени
            textRenderer.UpdateText("Name: " + inputWorldName + (isTypingName ? "_" : ""));
            textRenderer.Render(new Vector2(0.2f, 0.3f), 0.5f);

            // Клик для фокуса
            if (MouseState.IsButtonPressed(MouseButton.Left))
            {
                // Простая проверка зоны клика (верхняя половина)
                if (MouseState.Position.Y < Size.Y * 0.4f) { isTypingName = true; isTypingSeed = false; }
                else if (MouseState.Position.Y < Size.Y * 0.6f) { isTypingName = false; isTypingSeed = true; }
                else { isTypingName = false; isTypingSeed = false; }
            }

            // Поле ввода сида
            textRenderer.UpdateText("Seed: " + (inputSeed == "" ? "(Random)" : inputSeed) + (isTypingSeed ? "_" : ""));
            textRenderer.Render(new Vector2(0.2f, 0.45f), 0.5f);

            textRenderer.UpdateText("Game Mode: Creative");
            textRenderer.Render(new Vector2(0.2f, 0.6f), 0.5f);

            if (DrawButton("Create New World", 0f, -0.5f, 0.4f, 0.08f))
            {
                int seed = string.IsNullOrEmpty(inputSeed) ? new Random().Next() : inputSeed.GetHashCode();
                SaveManager.CreateWorld(inputWorldName, seed);

                // Сразу загружаем
                savedWorlds = SaveManager.GetWorlds();
                LoadWorld(savedWorlds.Count - 1); // Последний созданный
            }

            if (DrawButton("Cancel", 0f, -0.7f, 0.3f, 0.08f))
            {
                CurrentState = GameState.WorldSelect;
                savedWorlds = SaveManager.GetWorlds(); // Обновить список
            }
        }

        // Ввод текста
        protected override void OnTextInput(TextInputEventArgs e)
        {
            base.OnTextInput(e);
            if (CurrentState == GameState.CreateWorld)
            {
                if (isTypingName)
                {
                    inputWorldName += (char)e.Unicode;
                }
                else if (isTypingSeed)
                {
                    // Для сида разрешаем только цифры и буквы
                    inputSeed += (char)e.Unicode;
                }
            }
        }

        protected override void OnKeyDown(KeyboardKeyEventArgs e)
        {
            base.OnKeyDown(e);
            // Удаление символов (Backspace)
            if (CurrentState == GameState.CreateWorld && e.Key == Keys.Backspace)
            {
                if (isTypingName && inputWorldName.Length > 0)
                    inputWorldName = inputWorldName.Substring(0, inputWorldName.Length - 1);

                if (isTypingSeed && inputSeed.Length > 0)
                    inputSeed = inputSeed.Substring(0, inputSeed.Length - 1);
            }
        }

        private void RenderLoading()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground((float)Size.X / Size.Y);

            float progress = world.GetLoadingProgress();
            textRenderer.UpdateText($"Loading World... {(int)(progress * 100)}%");
            textRenderer.Render(new Vector2(0.25f, 0.45f), 0.6f);

            uiRenderer.RenderLoadingBar(progress);
        }

        private void RenderPauseMenu()
        {
            // Полупрозрачный фон
            uiRenderer.Prepare();
            uiRenderer.DrawRect(0, 0, 2f, 2f, new Vector3(0, 0, 0), 0.6f); // Весь экран черный

            textRenderer.UpdateText("Game Paused");
            textRenderer.Render(new Vector2(0.35f, 0.2f), 0.7f);

            if (DrawButton("Resume Game", 0f, 0.1f, 0.35f, 0.08f))
            {
                CurrentState = GameState.Playing;
                CursorState = CursorState.Grabbed;
            }

            if (DrawButton("Save and Quit to Title", 0f, -0.2f, 0.45f, 0.08f))
            {
                // Сохранение происходит автоматически в SaveManager (структура папок уже есть)
                // Но мы обновим дату входа
                SaveManager.UpdateWorldData(currentWorldFolder, savedWorlds[selectedWorldIndex].Name, currentSeed);

                // Имитация сохранения
                RenderSavingScreen();

                world = null; // Очистка памяти (грубо)
                CurrentState = GameState.MainMenu;
                savedWorlds = SaveManager.GetWorlds();
            }
        }

        private void RenderSavingScreen()
        {
            // Просто рисуем один кадр "Saving..." перед выходом
            GL.Clear(ClearBufferMask.ColorBufferBit);
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground((float)Size.X / Size.Y);
            textRenderer.UpdateText("Saving world...");
            textRenderer.Render(new Vector2(0.3f, 0.45f), 0.7f);
            Context.SwapBuffers();
            System.Threading.Thread.Sleep(500); // Чтобы игрок заметил надпись
        }

        private double TimeSinceStart() => GLFW.GetTime();

        protected override void OnResize(ResizeEventArgs e)
        {
            base.OnResize(e);
            GL.Viewport(0, 0, e.Width, e.Height);
            camera.UpdateSize(e.Width, e.Height);
        }
    }
}