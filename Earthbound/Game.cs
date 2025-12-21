using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using Minecraft_Clone_Tutorial_Series_videoproj.UI;
using Minecraft_Clone_Tutorial_Series_videoproj.World;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Common.Input;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using StbImageSharp;
using System;
using System.Collections.Generic;
using System.IO;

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
        Paused,
        InventoryOpen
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

        // Словарь для иконок миров
        Dictionary<string, Texture> worldIcons = new Dictionary<string, Texture>();

        InventorySystem inventory;
        int selectedHotbarSlot = 0;
        bool isBreaking = false;
        float breakingTimer = 0.0f;
        Vector3i breakingTarget;

        // --- ДЛЯ РУКИ ---
        ItemEntity handItemEntity;

        // --- ДЛЯ АНИМАЦИИ ---
        float handSwing = 0.0f;

        // --- ДЛЯ ТРЕЩИН ---
        VAO crackVAO;
        VBO crackVBO, crackUV;
        IBO crackIBO;
        bool crackInit = false;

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

            // ЗАГРУЗКА ИКОНКИ
            string iconPath = "assets/game_icon.ico";
            if (File.Exists(iconPath))
            {
                try
                {
                    using (var stream = File.OpenRead(iconPath))
                    {
                        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
                        Icon = new WindowIcon(new OpenTK.Windowing.Common.Input.Image(image.Width, image.Height, image.Data));
                    }
                }
                catch (Exception e)
                {
                    Console.WriteLine($"Icon error: {e.Message}");
                }
            }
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

            uiRenderer = new UIRenderer(Size.X, Size.Y);
            textRenderer = new TextRenderer(Size.X, Size.Y);

            camera = new Camera(Size.X, Size.Y, new Vector3(0, 100, 0));
            inventory = new InventorySystem();

            // Инициализация пустышки для руки
            handItemEntity = new ItemEntity(Vector3.Zero, BlockType.DIRT);

            // Инициализация системы трещин
            crackVAO = new VAO();
            crackVAO.Bind();
            crackVBO = new VBO(new List<Vector3>());
            crackUV = new VBO(new List<Vector2>());
            crackIBO = new IBO(new List<uint> { 0, 1, 2, 2, 3, 0, 4, 5, 6, 6, 7, 4, 8, 9, 10, 10, 11, 8, 12, 13, 14, 14, 15, 12, 16, 17, 18, 18, 19, 16, 20, 21, 22, 22, 23, 20 });

            crackVAO.LinkToVAO(0, 3, crackVBO);
            crackVAO.LinkToVAO(1, 2, crackUV);
            // Заглушка для цвета, чтобы шейдер не ругался
            VBO dummyColor = new VBO(new List<Vector3>());
            crackVAO.LinkToVAO(2, 3, dummyColor);

            crackVAO.Unbind();
            crackInit = true;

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

            float dt = (float)args.Time;

            // Анимация руки
            if (handSwing > 0)
            {
                handSwing -= dt * 5.0f;
                if (handSwing < 0) handSwing = 0;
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

                    world.UpdateEntities(dt, camera.position, inventory);

                    // Скролл
                    if (MouseState.ScrollDelta.Y > 0) selectedHotbarSlot--;
                    if (MouseState.ScrollDelta.Y < 0) selectedHotbarSlot++;
                    if (selectedHotbarSlot < 0) selectedHotbarSlot = 8;
                    if (selectedHotbarSlot > 8) selectedHotbarSlot = 0;

                    for (int i = 0; i < 9; i++) if (KeyboardState.IsKeyPressed(Keys.D1 + i)) selectedHotbarSlot = i;

                    // Выкинуть (G)
                    if (KeyboardState.IsKeyPressed(Keys.G))
                    {
                        ItemStack current = inventory.GetStack(selectedHotbarSlot);
                        if (current != null)
                        {
                            inventory.ConsumeItem(selectedHotbarSlot, 1);
                            world.SpawnItem(camera.position + camera.GetViewMatrix().Inverted().Row2.Xyz * -1.0f, current.Type);
                        }
                    }

                    if (KeyboardState.IsKeyPressed(Keys.E))
                    {
                        CurrentState = GameState.InventoryOpen;
                        CursorState = CursorState.Normal;
                    }

                    if (KeyboardState.IsKeyPressed(Keys.Escape))
                    {
                        CurrentState = GameState.Paused;
                        CursorState = CursorState.Normal;
                    }

                    // Интерактив
                    RaycastResult hit = Physics.Raycast(camera.position + new Vector3(0, 1.62f, 0), camera.GetViewMatrix().Inverted().Row2.Xyz * -1, 5.0f, world);

                    // Ломание (ЛКМ)
                    if (MouseState.IsButtonDown(MouseButton.Left))
                    {
                        if (handSwing == 0) handSwing = 1.0f;

                        if (hit.Hit)
                        {
                            if (!isBreaking || breakingTarget != hit.BlockPos)
                            {
                                isBreaking = true;
                                breakingTarget = hit.BlockPos;
                                breakingTimer = 0;
                            }

                            BlockType targetType = world.GetBlock(new Vector3(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z));
                            float hardness = BlockStats.GetHardness(targetType);

                            breakingTimer += dt;

                            if (breakingTimer >= hardness)
                            {
                                world.SetBlock(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z, BlockType.AIR);
                                world.SpawnItem(new Vector3(hit.BlockPos.X + 0.5f, hit.BlockPos.Y + 0.5f, hit.BlockPos.Z + 0.5f), targetType);
                                isBreaking = false;
                                breakingTimer = 0;
                            }
                        }
                        else
                        {
                            isBreaking = false;
                            breakingTimer = 0;
                        }
                    }
                    else
                    {
                        isBreaking = false;
                        breakingTimer = 0;
                    }

                    // Установка (ПКМ)
                    if (MouseState.IsButtonPressed(MouseButton.Right))
                    {
                        if (handSwing == 0) handSwing = 1.0f;

                        if (hit.Hit)
                        {
                            ItemStack current = inventory.GetStack(selectedHotbarSlot);
                            if (current != null)
                            {
                                Vector3i placePos = hit.BlockPos + hit.FaceNormal;
                                Vector3 pPos = new Vector3(placePos.X + 0.5f, placePos.Y + 0.5f, placePos.Z + 0.5f);
                                if (Vector3.Distance(camera.position + new Vector3(0, 1, 0), pPos) > 1.3f)
                                {
                                    world.SetBlock(placePos.X, placePos.Y, placePos.Z, current.Type);
                                    inventory.ConsumeItem(selectedHotbarSlot, 1);
                                }
                            }
                        }
                    }
                    break;

                case GameState.InventoryOpen:
                    if (KeyboardState.IsKeyPressed(Keys.E) || KeyboardState.IsKeyPressed(Keys.Escape))
                    {
                        CurrentState = GameState.Playing;
                        CursorState = CursorState.Grabbed;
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
            // Ждем, пока сгенерируются чанки вокруг спавна (радиус 6)
            if (world.GenerateSpawnArea(6))
            {
                PlayerData loadedData = SaveManager.LoadPlayer(currentWorldFolder, "Player");

                // Если сохранение есть и оно валидное (игрок не в бездне, Y > -50)
                if (loadedData != null && loadedData.Y > -50)
                {
                    loadedData.ApplyToGame(camera, inventory);
                }
                else
                {
                    // === ФИКС СПАВНА: Ищем землю сверху вниз ===
                    int spawnX = 0;
                    int spawnZ = 0;
                    int spawnY = 100; // Безопасная высота по умолчанию

                    // Ищем твердый блок
                    for (int y = 128; y > 0; y--)
                    {
                        if (world.IsBlockSolid(spawnX, y, spawnZ))
                        {
                            spawnY = y + 2; // Спавним на 2 блока выше земли
                            break;
                        }
                    }

                    camera.position = new Vector3(spawnX + 0.5f, spawnY, spawnZ + 0.5f);

                    // ВАЖНО: Сразу сохраняем начальное состояние, чтобы при перезагрузке не падать в пустоту
                    PlayerData newData = new PlayerData();
                    newData.SetFromGame(camera, inventory);
                    SaveManager.SavePlayer(currentWorldFolder, "Player", newData);
                }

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
                case GameState.InventoryOpen:
                case GameState.Paused:
                    RenderGame();
                    if (CurrentState == GameState.Paused) RenderPauseMenu();
                    break;
            }

            Context.SwapBuffers();
        }

        private void RenderGame()
        {
            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace);

            bool isUnderwater = world != null && world.IsWater(camera.position.X, camera.position.Y + 1.62f, camera.position.Z);
            if (isUnderwater) GL.ClearColor(0.0f, 0.1f, 0.4f, 1.0f);
            else GL.ClearColor(0.5f, 0.7f, 1.0f, 1.0f);

            shader.Bind();
            GL.Uniform3(GL.GetUniformLocation(shader.ID, "fogColor"), isUnderwater ? new Vector3(0, 0.1f, 0.4f) : new Vector3(0.5f, 0.7f, 1f));
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "fogDensity"), isUnderwater ? 0.15f : 0.007f);
            GL.Uniform4(GL.GetUniformLocation(shader.ID, "overlayColor"), Vector4.Zero);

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
                world.RenderEntities(shader);
                world.RenderTransparent(shader);
            }

            // --- РЕНДЕР ТРЕЩИН ---
            if (isBreaking && crackInit)
            {
                BlockType targetType = world.GetBlock(new Vector3(breakingTarget.X, breakingTarget.Y, breakingTarget.Z));
                float hardness = BlockStats.GetHardness(targetType);
                if (hardness > 0)
                {
                    int stage = (int)((breakingTimer / hardness) * 10.0f);
                    if (stage > 9) stage = 9;
                    if (stage >= 0)
                    {
                        RenderBreakOverlay(breakingTarget, stage);
                    }
                }
            }

            // --- РЕНДЕР РУКИ ---
            ItemStack held = inventory.GetStack(selectedHotbarSlot);
            if (held != null && CurrentState == GameState.Playing)
            {
                GL.Clear(ClearBufferMask.DepthBufferBit);

                Matrix4 handProj = Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(60), Size.X / (float)Size.Y, 0.1f, 100f);
                Matrix4 handView = Matrix4.LookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY);

                float swingAngle = MathF.Sin(handSwing * MathF.PI) * 0.8f;

                Matrix4 handModel =
                    Matrix4.CreateRotationZ(swingAngle) *
                    Matrix4.CreateRotationY(MathHelper.DegreesToRadians(45)) *
                    Matrix4.CreateRotationX(MathHelper.DegreesToRadians(10)) *
                    Matrix4.CreateTranslation(0.5f - (swingAngle * 0.4f), -0.6f + (swingAngle * 0.2f), -1.0f - (swingAngle * 0.4f));

                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref handProj);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref handView);

                handItemEntity.SetType(held.Type);
                handItemEntity.RenderWithModel(shader, handModel);
            }

            uiRenderer.Prepare();
            if (CurrentState == GameState.Playing) uiRenderer.RenderCrosshair(Size.X, Size.Y);
            uiRenderer.RenderInventory(inventory, selectedHotbarSlot, CurrentState == GameState.InventoryOpen, textRenderer, Size.X, Size.Y);

            GL.BindVertexArray(0);
        }

        private bool DrawButton(string text, float x, float y, float w, float h)
        {
            Vector2 mouse = MouseState.Position;
            bool hover = mouse.X >= x && mouse.X <= x + w && mouse.Y >= y && mouse.Y <= y + h;

            uiRenderer.DrawButton(x, y, w, h, hover);

            textRenderer.UpdateText(text);

            float charWidth = 14f;
            float textWidth = text.Length * charWidth;

            float tX = x + (w / 2) - (textWidth / 2);
            float tY = y + (h / 2) - 12;

            textRenderer.Render(tX, tY, 0.5f, uiRenderer.GetProjection());

            if (hover && MouseState.IsButtonPressed(MouseButton.Left))
            {
                return true;
            }
            return false;
        }

        private void RenderMainMenu()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground(Size.X, Size.Y);

            textRenderer.UpdateText("EARTHBOUND");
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

                // Загрузка иконки (простая версия)
                if (!worldIcons.ContainsKey(w.FolderName))
                {
                    string possiblePath = $"saves/{w.FolderName}/icon.png";
                    if (File.Exists(possiblePath))
                    {
                        try
                        {
                            // Чтобы это сработало, Texture должен уметь грузить по полному пути
                            // Если не сработает, будет квадрат
                            worldIcons[w.FolderName] = new Texture(possiblePath);
                        }
                        catch { }
                    }
                }

                Vector3 color = isSelected ? new Vector3(0.6f, 0.6f, 0.6f) : new Vector3(0.3f, 0.3f, 0.3f);
                uiRenderer.DrawRect(listX, y, itemW, itemH, color, 1.0f);

                // Рисуем квадрат для иконки
                uiRenderer.DrawRect(listX + 5, y + 5, itemH - 10, itemH - 10, new Vector3(1, 1, 1), 1.0f);

                string info = $"{w.Name} ({w.GameMode})\n{w.LastPlayed}";
                textRenderer.UpdateText(info);
                textRenderer.Render(listX + itemH + 20, y + 20, 0.4f, uiRenderer.GetProjection());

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

            // === ФИКС: Подняли кнопки выше ===
            float btnY = Size.Y - 140;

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
            selectedWorldIndex = index;
            var meta = savedWorlds[index];
            currentWorldFolder = meta.FolderName;
            currentSeed = meta.Seed;

            // ВАЖНО: Передаем FolderName, чтобы WorldClass знал, откуда грузить регионы
            // Убедись, что WorldClass обновлен и принимает (string, int)
            world = new WorldClass(currentWorldFolder, currentSeed);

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

            uiRenderer.RenderLoadingBar(Size.X, Size.Y, progress);
        }

        private void RenderPauseMenu()
        {
            uiRenderer.Prepare();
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
                PerformSaveAndExit();
            }
        }

        // --- НОВЫЙ МЕТОД: Сохранение и Выход ---
        private void PerformSaveAndExit()
        {
            if (selectedWorldIndex >= 0 && world != null)
            {
                // 1. Очищаем экран
                GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

                // 2. Рисуем ТОЛЬКО мир (без UI)
                shader.Bind();
                bool isUnderwater = world.IsWater(camera.position.X, camera.position.Y + 1.62f, camera.position.Z);
                GL.Uniform3(GL.GetUniformLocation(shader.ID, "fogColor"), isUnderwater ? new Vector3(0, 0.1f, 0.4f) : new Vector3(0.5f, 0.7f, 1f));
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "fogDensity"), isUnderwater ? 0.15f : 0.007f);
                GL.Uniform4(GL.GetUniformLocation(shader.ID, "overlayColor"), Vector4.Zero);

                Matrix4 model = Matrix4.Identity;
                Matrix4 view = camera.GetViewMatrix();
                Matrix4 projection = camera.GetProjectionMatrix();

                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref view);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref projection);

                world.RenderSolid(shader);
                world.RenderTransparent(shader);
                // Руку не рисуем, UI не рисуем

                // 3. Делаем скриншот (теперь он будет чистым)
                SaveManager.CaptureIcon(savedWorlds[selectedWorldIndex].FolderName, Size.X, Size.Y);

                // 4. Сохраняем данные игрока и мира
                PlayerData pd = new PlayerData();
                pd.SetFromGame(camera, inventory);
                SaveManager.SavePlayer(savedWorlds[selectedWorldIndex].FolderName, "Player", pd);

                world.SaveWorld(savedWorlds[selectedWorldIndex].FolderName);
                SaveManager.UpdateWorldData(currentWorldFolder, savedWorlds[selectedWorldIndex].Name, currentSeed);
            }

            world = null;
            CurrentState = GameState.MainMenu;
            savedWorlds = SaveManager.GetWorlds();
        }

        // --- НОВЫЙ МЕТОД: Сохранение при нажатии на крестик ---
        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            base.OnClosing(e);
            if (CurrentState == GameState.Playing || CurrentState == GameState.Paused)
            {
                PerformSaveAndExit();
            }
        }

        private double TimeSinceStart() => GLFW.GetTime();

        protected override void OnResize(ResizeEventArgs e)
        {
            base.OnResize(e);
            GL.Viewport(0, 0, e.Width, e.Height);
            camera.UpdateSize(e.Width, e.Height);
            if (uiRenderer != null) uiRenderer.UpdateSize(e.Width, e.Height);
        }

        private void RenderBreakOverlay(Vector3i pos, int stage)
        {
            List<Vector2> uvs = TextureData.GetUVs(stage, 15);

            float size = 0.505f;
            float x = pos.X + 0.5f;
            float y = pos.Y + 0.5f;
            float z = pos.Z + 0.5f;

            List<Vector3> verts = new List<Vector3>();

            // FRONT
            verts.Add(new Vector3(x - size, y - size, z + size));
            verts.Add(new Vector3(x + size, y - size, z + size));
            verts.Add(new Vector3(x + size, y + size, z + size));
            verts.Add(new Vector3(x - size, y + size, z + size));
            // BACK
            verts.Add(new Vector3(x + size, y - size, z - size));
            verts.Add(new Vector3(x - size, y - size, z - size));
            verts.Add(new Vector3(x - size, y + size, z - size));
            verts.Add(new Vector3(x + size, y + size, z - size));
            // LEFT
            verts.Add(new Vector3(x - size, y - size, z - size));
            verts.Add(new Vector3(x - size, y - size, z + size));
            verts.Add(new Vector3(x - size, y + size, z + size));
            verts.Add(new Vector3(x - size, y + size, z - size));
            // RIGHT
            verts.Add(new Vector3(x + size, y - size, z + size));
            verts.Add(new Vector3(x + size, y - size, z - size));
            verts.Add(new Vector3(x + size, y + size, z - size));
            verts.Add(new Vector3(x + size, y + size, z + size));
            // TOP
            verts.Add(new Vector3(x - size, y + size, z + size));
            verts.Add(new Vector3(x + size, y + size, z + size));
            verts.Add(new Vector3(x + size, y + size, z - size));
            verts.Add(new Vector3(x - size, y + size, z - size));
            // BOTTOM
            verts.Add(new Vector3(x - size, y - size, z - size));
            verts.Add(new Vector3(x + size, y - size, z - size));
            verts.Add(new Vector3(x + size, y - size, z + size));
            verts.Add(new Vector3(x - size, y - size, z + size));

            List<Vector2> allUVs = new List<Vector2>();
            for (int i = 0; i < 6; i++) allUVs.AddRange(uvs);

            crackVAO.Bind();

            GL.BindBuffer(BufferTarget.ArrayBuffer, crackVBO.ID);
            GL.BufferData(BufferTarget.ArrayBuffer, verts.Count * Vector3.SizeInBytes, verts.ToArray(), BufferUsageHint.DynamicDraw);

            GL.BindBuffer(BufferTarget.ArrayBuffer, crackUV.ID);
            GL.BufferData(BufferTarget.ArrayBuffer, allUVs.Count * Vector2.SizeInBytes, allUVs.ToArray(), BufferUsageHint.DynamicDraw);

            Matrix4 model = Matrix4.Identity;
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);

            crackIBO.Bind();
            GL.DrawElements(PrimitiveType.Triangles, 36, DrawElementsType.UnsignedInt, 0);

            crackVAO.Unbind();
        }
    }
}