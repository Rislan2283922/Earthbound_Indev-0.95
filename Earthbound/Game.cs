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

namespace Minecraft_Clone_Tutorial_Series_videoproj
{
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
        ShaderProgram shader;
        Camera camera;
        WorldClass world;
        UIRenderer uiRenderer;
        TextRenderer textRenderer;

        public GameState CurrentState = GameState.MainMenu;
        bool isGameLoaded = false;

        // Меню
        List<WorldMetadata> savedWorlds = new List<WorldMetadata>();
        int selectedWorldIndex = -1;
        string inputWorldName = "New World";
        string inputSeed = "";
        bool isTypingName = false;
        bool isTypingSeed = false;

        double lastClickTime = 0;

        string currentWorldFolder = "";
        int currentSeed = 0;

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
            SaveManager.Init();
        }

        protected override void OnLoad()
        {
            base.OnLoad();

            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace);
            GL.CullFace(TriangleFace.Back);
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.ClearColor(0.5f, 0.7f, 1f, 1f);

            shader = new ShaderProgram("Default.vert", "Default.frag");

            // ИСПРАВЛЕНИЕ: Передаем размеры окна в конструкторы
            uiRenderer = new UIRenderer(Size.X, Size.Y);
            textRenderer = new TextRenderer(Size.X, Size.Y);

            camera = new Camera(Size.X, Size.Y, new Vector3(0, 100, 0));

            CursorState = CursorState.Normal;
            savedWorlds = SaveManager.GetWorlds();
        }

        protected override void OnUpdateFrame(FrameEventArgs args)
        {
            base.OnUpdateFrame(args);

            frameTime += args.Time;
            frames++;
            if (frameTime >= 1.0)
            {
                fps = frames;
                frames = 0;
                frameTime = 0;
            }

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

        private void UpdateLoading()
        {
            // Ждем генерации спавна
            if (world.GenerateSpawnArea(6))
            {
                int bestX = 0;
                int bestZ = 0;
                int maxY = -100;

                // Сканируем область вокруг 0,0, чтобы найти высокую точку
                for (int x = -10; x <= 10; x++)
                {
                    for (int z = -10; z <= 10; z++)
                    {
                        // Начинаем поиск сверху вниз
                        for (int y = 130; y > 0; y--)
                        {
                            // Если нашли твердый блок ИЛИ воду - это поверхность
                            if (world.IsBlockSolid(x, y, z) || world.IsWater(x, y, z))
                            {
                                if (y > maxY)
                                {
                                    maxY = y;
                                    bestX = x;
                                    bestZ = z;
                                }
                                break; // Переходим к следующему столбцу
                            }
                        }
                    }
                }

                // Если вдруг вообще ничего не нашли (баг), ставим на 80 высоту
                if (maxY < 0) maxY = 80;

                // Ставим игрока на 2 блока выше поверхности
                camera.position = new Vector3(bestX + 0.5f, maxY + 2.5f, bestZ + 0.5f);

                world.BuildAllMeshes();
                isGameLoaded = true;
                CurrentState = GameState.Playing;
                CursorState = CursorState.Grabbed;

                if (selectedWorldIndex >= 0 && selectedWorldIndex < savedWorlds.Count)
                {
                    SaveManager.UpdateWorldData(currentWorldFolder, savedWorlds[selectedWorldIndex].Name, currentSeed);
                }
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
                    RenderGame();
                    RenderPauseMenu();
                    break;
            }

            Context.SwapBuffers();
        }

        private void RenderGame()
        {
            // 1. Рендер 3D Мира
            bool isUnderwater = world != null && world.IsWater(camera.position.X, camera.position.Y + 1.62f, camera.position.Z);
            if (isUnderwater) GL.ClearColor(0.0f, 0.1f, 0.4f, 1.0f);
            else GL.ClearColor(0.5f, 0.7f, 1.0f, 1.0f);

            shader.Bind();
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

            // 2. Рендер UI (FPS и Прицел)
            // Рисуем ТОЛЬКО если играем (не в паузе), либо рисуем поверх паузы (как хочешь)
            // Но ты просил, чтобы было видно.
            if (CurrentState == GameState.Playing)
            {
                // Прицел (по центру)
                uiRenderer.RenderCrosshair(Size.X, Size.Y);

                // Текст FPS (Слева сверху)
                string info = $"FPS: {fps}\nXYZ: {(int)camera.position.X} {(int)camera.position.Y} {(int)camera.position.Z}";

                // ВАЖНО: Обновляем текст
                textRenderer.UpdateText(info);

                // ВАЖНО: Координаты 10, 10. Скейл 0.5. Проекция из UIRenderer
                textRenderer.Render(10, 10, 0.5f, uiRenderer.GetProjection());
            }
        }
        // ======================= UI ХЕЛПЕР (ПИКСЕЛЬНЫЙ) =======================
        private bool DrawButton(string text, float x, float y, float w, float h)
        {
            Vector2 mouse = MouseState.Position;
            bool hover = mouse.X >= x && mouse.X <= x + w && mouse.Y >= y && mouse.Y <= y + h;

            uiRenderer.DrawButton(x, y, w, h, hover);

            textRenderer.UpdateText(text);

            // Центрирование (Более точная формула)
            // Ширина текста ~ (кол-во символов * 20 пикселей) * масштаб
            // Но проще на глаз:
            float charWidth = 14f; // Примерная ширина буквы при скейле 0.5
            float textWidth = text.Length * charWidth;

            float tX = x + (w / 2) - (textWidth / 2);
            float tY = y + (h / 2) - 12; // -12 чтобы поднять текст по вертикали

            textRenderer.Render(tX, tY, 0.5f, uiRenderer.GetProjection());

            if (hover && MouseState.IsButtonPressed(MouseButton.Left))
            {
                return true;
            }
            return false;
        }

        // ======================= ЭКРАНЫ (ПИКСЕЛЬНЫЕ) =======================

        private void RenderMainMenu()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground(Size.X, Size.Y);

            textRenderer.UpdateText("EARTHBOUND");
            // Центр экрана по X
            textRenderer.Render((Size.X / 2) - 200, 100, 1.5f, uiRenderer.GetProjection());

            float btnW = 400;
            float btnH = 50;
            float centerX = (Size.X - btnW) / 2;
            float startY = Size.Y / 2 - 50;

            if (DrawButton("PLAY", centerX, startY, btnW, btnH))
            {
                CurrentState = GameState.WorldSelect;
                savedWorlds = SaveManager.GetWorlds();
                selectedWorldIndex = -1;
            }

            if (DrawButton("SETTINGS", centerX, startY + 60, btnW, btnH))
            {
                CurrentState = GameState.Settings;
            }

            if (DrawButton("EXIT", centerX, startY + 120, btnW, btnH))
            {
                Close();
            }
        }

        private void RenderSettings()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground(Size.X, Size.Y);

            textRenderer.UpdateText("Nothing here yet...");
            textRenderer.Render((Size.X / 2) - 200, Size.Y / 2, 0.8f, uiRenderer.GetProjection());

            if (DrawButton("Back", (Size.X / 2) - 200, Size.Y - 100, 400, 50))
            {
                CurrentState = GameState.MainMenu;
            }
        }

        private void RenderWorldSelect()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground(Size.X, Size.Y);

            textRenderer.UpdateText("Select World");
            textRenderer.Render((Size.X / 2) - 150, 50, 1.0f, uiRenderer.GetProjection());

            float listY = 150;
            float itemH = 80;
            float itemW = 600;
            float listX = (Size.X - itemW) / 2;

            for (int i = 0; i < savedWorlds.Count; i++)
            {
                float y = listY + (i * (itemH + 10));
                WorldMetadata w = savedWorlds[i];
                bool isSelected = (i == selectedWorldIndex);

                // Цвет: серый или чуть светлее если выделен
                Vector3 color = isSelected ? new Vector3(0.6f, 0.6f, 0.6f) : new Vector3(0.3f, 0.3f, 0.3f);

                // Рисуем подложку слота
                // ИСПРАВЛЕНИЕ: DrawRect теперь принимает alpha
                uiRenderer.DrawRect(listX, y, itemW, itemH, color, 1.0f);

                // Обводка (просто прямоугольник побольше черного цвета сзади, но тут упростим)

                string info = $"{w.Name} ({w.GameMode})\n{w.LastPlayed}";
                textRenderer.UpdateText(info);
                textRenderer.Render(listX + 20, y + 20, 0.4f, uiRenderer.GetProjection());

                // Клик
                Vector2 mouse = MouseState.Position;
                if (mouse.X >= listX && mouse.X <= listX + itemW && mouse.Y >= y && mouse.Y <= y + itemH)
                {
                    if (MouseState.IsButtonPressed(MouseButton.Left))
                    {
                        if (selectedWorldIndex == i && (TimeSinceStart() - lastClickTime) < 0.5f)
                        {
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

            // Кнопки снизу
            float btnY = Size.Y - 80;
            if (DrawButton("Create New", listX, btnY, 200, 50))
            {
                CurrentState = GameState.CreateWorld;
                inputWorldName = "New World";
                inputSeed = "";
            }

            if (selectedWorldIndex >= 0 && selectedWorldIndex < savedWorlds.Count)
            {
                if (DrawButton("Delete", listX + 220, btnY, 150, 50))
                {
                    SaveManager.DeleteWorld(savedWorlds[selectedWorldIndex].FolderName);
                    savedWorlds = SaveManager.GetWorlds();
                    selectedWorldIndex = -1;
                }

                if (DrawButton("Play", listX + 390, btnY, 210, 50))
                {
                    LoadWorld(selectedWorldIndex);
                }
            }

            if (DrawButton("Back", 20, 20, 100, 40))
            {
                CurrentState = GameState.MainMenu;
            }
        }

        private void LoadWorld(int index)
        {
            selectedWorldIndex = index; // Фикс краша
            var meta = savedWorlds[index];
            currentWorldFolder = meta.FolderName;
            currentSeed = meta.Seed;

            world = new WorldClass(currentSeed);
            isGameLoaded = false;
            CurrentState = GameState.Loading;
        }

        private void RenderCreateWorld()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground(Size.X, Size.Y);

            textRenderer.UpdateText("Create World");
            textRenderer.Render((Size.X / 2) - 150, 50, 1.0f, uiRenderer.GetProjection());

            float centerX = (Size.X - 400) / 2;

            // Поля ввода
            uiRenderer.DrawRect(centerX, 200, 400, 50, new Vector3(0, 0, 0), 0.7f);
            textRenderer.UpdateText(inputWorldName + (isTypingName ? "_" : ""));
            textRenderer.Render(centerX + 10, 210, 0.5f, uiRenderer.GetProjection());

            uiRenderer.DrawRect(centerX, 300, 400, 50, new Vector3(0, 0, 0), 0.7f);
            textRenderer.UpdateText("Seed: " + inputSeed + (isTypingSeed ? "_" : ""));
            textRenderer.Render(centerX + 10, 310, 0.5f, uiRenderer.GetProjection());

            Vector2 mouse = MouseState.Position;
            if (MouseState.IsButtonPressed(MouseButton.Left))
            {
                isTypingName = (mouse.X > centerX && mouse.X < centerX + 400 && mouse.Y > 200 && mouse.Y < 250);
                isTypingSeed = (mouse.X > centerX && mouse.X < centerX + 400 && mouse.Y > 300 && mouse.Y < 350);
            }

            if (DrawButton("Create", centerX, 400, 400, 50))
            {
                // ИСПРАВЛЕНИЕ: Сначала пробуем сделать из строки число.
                // Если ввел "123" -> сид будет 123. Если ввел "жопа" -> сид будет хеш от "жопа".
                int seed;
                if (string.IsNullOrEmpty(inputSeed))
                    seed = new Random().Next();
                else if (int.TryParse(inputSeed, out int parsedSeed))
                    seed = parsedSeed;
                else
                    seed = inputSeed.GetHashCode();

                SaveManager.CreateWorld(inputWorldName, seed);
                savedWorlds = SaveManager.GetWorlds();
                LoadWorld(savedWorlds.Count - 1);
            }

            if (DrawButton("Cancel", centerX, 470, 400, 50))
            {
                CurrentState = GameState.WorldSelect;
            }
        }

        protected override void OnTextInput(TextInputEventArgs e)
        {
            base.OnTextInput(e);
            if (CurrentState == GameState.CreateWorld)
            {
                if (isTypingName) inputWorldName += (char)e.Unicode;
                else if (isTypingSeed) inputSeed += (char)e.Unicode;
            }
        }

        protected override void OnKeyDown(KeyboardKeyEventArgs e)
        {
            base.OnKeyDown(e);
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
            uiRenderer.DrawTiledBackground(Size.X, Size.Y);

            float progress = world.GetLoadingProgress();
            textRenderer.UpdateText($"Loading... {(int)(progress * 100)}%");
            textRenderer.Render((Size.X / 2) - 150, (Size.Y / 2) - 50, 0.8f, uiRenderer.GetProjection());

            // ИСПРАВЛЕНИЕ: Передаем размеры
            uiRenderer.RenderLoadingBar(Size.X, Size.Y, progress);
        }

        private void RenderPauseMenu()
        {
            // Полупрозрачный фон
            uiRenderer.Prepare();
            // ИСПРАВЛЕНИЕ: DrawRect на весь экран с альфой
            uiRenderer.DrawRect(0, 0, Size.X, Size.Y, new Vector3(0, 0, 0), 0.6f);

            textRenderer.UpdateText("PAUSED");
            textRenderer.Render((Size.X / 2) - 100, 100, 1.2f, uiRenderer.GetProjection());

            float btnW = 300;
            float btnX = (Size.X - btnW) / 2;

            if (DrawButton("Resume", btnX, 300, btnW, 50))
            {
                CurrentState = GameState.Playing;
                CursorState = CursorState.Grabbed;
            }

            if (DrawButton("Quit to Title", btnX, 370, btnW, 50))
            {
                if (selectedWorldIndex >= 0)
                {
                    // === СОХРАНЕНИЕ ===
                    // 1. Сохраняем иконку (скриншот)
                    SaveManager.CaptureIcon(savedWorlds[selectedWorldIndex].FolderName, Size.X, Size.Y);

                    // 2. Сохраняем игрока
                    PlayerData pd = new PlayerData();
                    pd.SetFromCamera(camera);
                    // Тут можно заполнить инвентарь тестовыми данными
                    pd.Inventory.Add(new InventorySlot { ItemID = "minecraft:dirt", Count = 64, Slot = 0 });
                    SaveManager.SavePlayer(savedWorlds[selectedWorldIndex].FolderName, "Player", pd);

                    // 3. Сохраняем чанки (Регионы)
                    world.SaveWorld(savedWorlds[selectedWorldIndex].FolderName);

                    // 4. Обновляем метаданные
                    SaveManager.UpdateWorldData(currentWorldFolder, savedWorlds[selectedWorldIndex].Name, currentSeed);
                }

                world = null;
                CurrentState = GameState.MainMenu;
                savedWorlds = SaveManager.GetWorlds(); // Обновляем список, чтобы увидеть новую иконку
            }
        }

        private double TimeSinceStart() => GLFW.GetTime();

        protected override void OnResize(ResizeEventArgs e)
        {
            base.OnResize(e);
            GL.Viewport(0, 0, e.Width, e.Height);
            camera.UpdateSize(e.Width, e.Height);

            // ИСПРАВЛЕНИЕ: Обновляем ортографию при ресайзе
            if (uiRenderer != null) uiRenderer.UpdateSize(e.Width, e.Height);
        }
    }
}