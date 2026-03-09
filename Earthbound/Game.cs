using EarthBound.World.Blocks;
using EarthBound.Graphics;
using EarthBound.UI;
using EarthBound.World;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Common.Input;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using System;
using System.Collections.Generic;
using System.IO;
using StbImageSharp; // Для загрузки картинки
using EarthBound.Audio; // <-- NEW

namespace EarthBound
{
    public enum GameState
    {
        MainMenu,
        WorldSelect,
        CreateWorld,
        Settings,
        WorkbenchOpen,
        Loading,
        Playing,
        Paused,
        InventoryOpen,
        Dead,
        LicenseMenu, // <-- NEW
        DevMenu,
        TomolkaOpen,
        UIRedactor

    }

    internal class Game : GameWindow
    {
        private const string GAME_VERSION = "Earthbound Indev 0.90";
        ShaderProgram shader;
        Camera camera;
        WorldClass world;
        UIRenderer uiRenderer;
        TextRenderer textRenderer;
        SkyRenderer skyRenderer;
        WorldTime worldTime;
        // particles
        private ParticleEmitter particleEmitter;
        private bool wasInWater = false;

        // --- AUDIO ---
        AudioSystem audio;
        public AudioSystem Audio => audio;
        float nextStepDistance = 0.0f;
        float hitSoundTimer = 0.0f; // Таймер для ритмичных звуков "тук-тук" при ломании
        // облака наконец тааааа
        EarthBound.Particles.CloudRenderer cloudRenderer;
        // --- TICK SYSTEM & DEBUG ---
        private double accumulatedTime = 0.0;
        private long totalTicks = 0;
        private int tps = 20;
        private int tickCounter = 0;
        private double oneSecondTimer = 0.0;

        private double TIME_PER_TICK => 1.0 / Settings.TickRate; // ДИНАМИЧЕСКИЙ TPS
        public NotificationSystem notifSystem = new NotificationSystem();
        private DevMenu devMenu;
        public UIEditor uiEditor;

        //нев хуета
        float currentStreamVol = 0f;
        private bool showDebugInfo = false; // Переключатель F3
        // глаза
        private float eyeAdaptation = 1.0f;
        // --- PERFORMANCE PROFILING --- НАДО УДАЛИТЬ !!!! ток вопрос схуяли  
        private System.Diagnostics.Stopwatch frameTimer = new System.Diagnostics.Stopwatch();
        private System.Diagnostics.Stopwatch renderTimer = new System.Diagnostics.Stopwatch();
        private System.Diagnostics.Stopwatch chunkUpdateTimer = new System.Diagnostics.Stopwatch();
        private double totalUpdateTimeMs = 0;
        private double totalRenderTimeMs = 0;
        private double totalChunkUpdateTimeMs = 0;

        ShaderProgram cloudShader;
        // --- PERFORMANCE GRAPH (F7) ---
        private bool showFrameGraph = false;
        private const int GRAPH_SIZE = 150; // Сколько кадров храним
        private float[] historyUpdate = new float[150];
        private float[] historyRender = new float[150];
        private int historyIndex = 0;
        // --- LICENSE MENU ---
        struct LicenseFile { public string Name; public string Path; public string Content; }
        List<LicenseFile> licenseFiles = new List<LicenseFile>();
        float licenseScroll = 0;
        Texture texBtnDocument;
        public GameState CurrentState = GameState.MainMenu;
        bool isGameLoaded = false;

        List<WorldMetadata> savedWorlds = new List<WorldMetadata>();
        int selectedWorldIndex = -1;
        string inputWorldName = "New World";
        string inputSeed = "";
        bool isTypingName = false;
        bool isTypingSeed = false;
        public bool Transformed = false; // Чтобы гравий превращался только один раз

        double lastClickTime = 0;
        string currentWorldFolder = "";
        int currentSeed = 0;
        // --- BURNING LOGIC ---
        bool isBurning = false;
        float burnTimer = 0.0f;
        // --- VARIABLES FOR AMBIENCE ---
        float waterAmbienceTimer = 0.0f;
        int waterSoundSource = -1;
        float musicTimer = 300.0f; // 5 минут до первой музыки

        int fps = 0;
        int frames = 0;
        double frameTime = 0;
        // To remember where to return after clicking "Back" in Settings
        private GameState previousState = GameState.MainMenu;
        // To remember where to return after clicking "Back" in Settings
        private int activeSettingsTab = 0;
        Dictionary<string, Texture> worldIcons = new Dictionary<string, Texture>();

        InventorySystem inventory;
        int selectedHotbarSlot = 0;
        bool isBreaking = false;
        float breakingTimer = 0.0f;
        Vector3i breakingTarget;
        // --- ДЛЯ РУКИ ---
        ItemEntity handItemEntity;
        float handSwing = 0.0f;
        float playerHealth = 20.0f;
        // --- ДЛЯ ТРЕЩИН ---
        VAO crackVAO;
        IBO crackIBO;
        bool crackInit = false;
        VBO crackVBO, crackUV, crackColor, crackLight; // Добавили crackLight
        // --- ДЛЯ ОБВОДКИ (OUTLINE) ---
        VAO outlineVAO;
        VBO outlineVBO;
        bool outlineInit = false;
        // --- TEXTURE ARRAY ---
        TextureArray globalTextureArray;
        // --- TOMOLKA UI STATE ---
        private Vector3i activeTomolkaPos;
        private BlockType activeTomolkaBaseBlock = BlockType.PLANKS;
        private ItemStack tomolkaInput;
        private ItemStack tomolkaOutput;

        private class MortarSeed
        {
            public Vector2 Pos; public Vector2 Vel; public float Size; public int HitsLeft; public float Rotation;
        }
        private class MortarParticle
        {
            public Vector2 Pos; public Vector2 Vel; public float Life;
        }
        private List<MortarSeed> t_seeds = new List<MortarSeed>();
        private List<MortarParticle> t_particles = new List<MortarParticle>();
        private float t_flourGrams = 0;
        private Vector2 t_pestlePos;
        private Vector2 t_pestleVel;
        private bool t_draggingPestle = false;
        private float t_draggedFlourGrams = 0;
        private bool t_draggingFlour = false;


        public Game(int width, int height)
    : base(GameWindowSettings.Default, new NativeWindowSettings()
    {
        ClientSize = new Vector2i(width, height),
        Title = "Earthbound",
        NumberOfSamples = 0,

        // ВОТ ЭТА СТРОЧКА РЕШАЕТ ПРОБЛЕМУ:
        Icon = LoadWindowIcon("earthbound.ico")
    })

        {
            VSync = VSyncMode.On;
            CenterWindow(new Vector2i(width, height));
            SaveManager.Init();
        }
        private static WindowIcon LoadWindowIcon(string path)
        {
            if (!File.Exists(path))
            {
                Console.WriteLine($"[ICON ERROR] Файл не найден: {path}");
                return null;
            }

            try
            {
                // Используем System.Drawing.Bitmap (он умеет читать .ico)
                using (var bitmap = new System.Drawing.Bitmap(path))
                {
                    // Блокируем биты изображения для чтения
                    var data = bitmap.LockBits(
                        new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height),
                        System.Drawing.Imaging.ImageLockMode.ReadOnly,
                        System.Drawing.Imaging.PixelFormat.Format32bppArgb);

                    int byteCount = data.Stride * data.Height;
                    byte[] bytes = new byte[byteCount];

                    // Копируем сырые байты из Bitmap в массив
                    System.Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, byteCount);

                    bitmap.UnlockBits(data);

                    // ВАЖНО: System.Drawing грузит как BGRA, а OpenTK нужно RGBA.
                    // Меняем местами Синий (B) и Красный (R) каналы.
                    for (int i = 0; i < bytes.Length; i += 4)
                    {
                        byte b = bytes[i];
                        byte r = bytes[i + 2];

                        bytes[i] = r;     // R
                        bytes[i + 2] = b; // B
                    }

                    // Создаем картинку для OpenTK
                    var iconImage = new OpenTK.Windowing.Common.Input.Image(bitmap.Width, bitmap.Height, bytes);
                    return new WindowIcon(iconImage);
                }
            }
            catch (Exception e)
            {
                Console.WriteLine($"[ICON ERROR] Ошибка загрузки иконки: {e.Message}");
                return null;
            }
        }

        private void RenderFrameGraph()
        {
            uiRenderer.Prepare();

            float barWidth = 4.0f;
            float startX = 20.0f;
            float startY = Size.Y - 40.0f; // Рисуем снизу вверх
            float scaleY = 3.0f; // 1 миллисекунда = 3 пикселя на экране

            // Фон графика
            uiRenderer.DrawRect(startX - 5, startY - (50 * scaleY), (GRAPH_SIZE * barWidth) + 10, (50 * scaleY) + 5, new Vector3(0, 0, 0), 0.6f);

            for (int i = 0; i < GRAPH_SIZE; i++)
            {
                int idx = (historyIndex + i) % GRAPH_SIZE;
                float upd = historyUpdate[idx];
                float rnd = historyRender[idx];

                float x = startX + (i * barWidth);

                // Защита от слишком длинных полосок
                if (upd > 50f) upd = 50f;
                if (rnd > 50f) rnd = 50f;

                // Синяя полоска - Update (Логика)
                float hUpd = upd * scaleY;
                uiRenderer.DrawRect(x, startY - hUpd, barWidth - 1, hUpd, new Vector3(0.2f, 0.4f, 1.0f), 1.0f);

                // Красная полоска - Render (Отрисовка) ставится поверх синей
                float hRnd = rnd * scaleY;
                uiRenderer.DrawRect(x, startY - hUpd - hRnd, barWidth - 1, hRnd, new Vector3(1.0f, 0.2f, 0.2f), 1.0f);
            }

            // Рисуем линию 60 FPS (16.6 мс)
            float y60 = startY - (16.6f * scaleY);
            uiRenderer.DrawRect(startX, y60, GRAPH_SIZE * barWidth, 2, new Vector3(0.0f, 1.0f, 0.0f), 0.8f);

            // Рисуем линию 30 FPS (33.3 мс)
            float y30 = startY - (33.3f * scaleY);
            uiRenderer.DrawRect(startX, y30, GRAPH_SIZE * barWidth, 2, new Vector3(1.0f, 1.0f, 0.0f), 0.8f);

            // Текст-пояснения
            textRenderer.UpdateText("60 FPS");
            textRenderer.Render(startX + (GRAPH_SIZE * barWidth) + 10, y60 - 8, 0.3f, uiRenderer.GetProjection());

            textRenderer.UpdateText("30 FPS");
            textRenderer.Render(startX + (GRAPH_SIZE * barWidth) + 10, y30 - 8, 0.3f, uiRenderer.GetProjection());
        }
        private Vector3 FindSafeSpawn()
        {
            // Ищем по спирали от центра мира
            for (int radius = 0; radius < 100; radius += 4)
            {
                for (int x = -radius; x <= radius; x += 4)
                {
                    for (int z = -radius; z <= radius; z += 4)
                    {
                        // Ищем только по периметру текущего квадрата
                        if (Math.Abs(x) != radius && Math.Abs(z) != radius) continue;

                        // Сканируем высоту (начиная выше уровня моря!)
                        for (int y = 120; y > TerrainGenerator.OceanLevel; y--)
                        {
                            BlockType b = world.GetBlock(new Vector3(x, y, z));
                            // Ищем твердый блок
                            if (b != BlockType.AIR && b != BlockType.WATER && b != BlockType.LEAVES && b != BlockType.LOG)
                            {
                                BlockType up1 = world.GetBlock(new Vector3(x, y + 1, z));
                                BlockType up2 = world.GetBlock(new Vector3(x, y + 2, z));

                                // Если над нами 2 блока воздуха — место найдено!
                                if (up1 == BlockType.AIR && up2 == BlockType.AIR)
                                {
                                    return new Vector3(x + 0.5f, y + 1.5f, z + 0.5f);
                                }
                            }
                        }
                    }
                }
            }
            // Если вся загруженная зона — море, спавним высоко, парашют спасет
            return new Vector3(0.5f, 100f, 0.5f);
        }


        protected override void OnFocusedChanged(FocusedChangedEventArgs e)
        {
            base.OnFocusedChanged(e);
            // Если потеряли фокус и мы в игре - ставим паузу
            if (!e.IsFocused && CurrentState == GameState.Playing)
            {
                CurrentState = GameState.Paused;
                CursorState = CursorState.Normal;
            }
        }

        private void RenderItemInfoPanel(ItemStack stack)
        {
            float x = 20;
            float y = 20;
            float w = 400;
            float h = 120;
            uiRenderer.DrawRect(x, y, w, h, new Vector3(0.1f, 0.1f, 0.1f), 0.8f);

            float iconSize = 60;
            uiRenderer.RenderIcon3D(x + 15, y + 25, iconSize, stack.Type, globalTextureArray);

            string name = EarthBound.World.Blocks.BlocksManager.GetBlock(stack.Type).DisplayName;
            textRenderer.UpdateText(name);
            textRenderer.Render(x + 90, y + 20, 0.5f, uiRenderer.GetProjection());

            float textY = y + 50;

            // Render durability if item has it
            if (stack.MaxDurability > 0)
            {
                textRenderer.UpdateText($"Durability: {stack.CurrentDurability}/{stack.MaxDurability}");
                textRenderer.Render(x + 90, textY, 0.4f, uiRenderer.GetProjection());
                textY += 20;
            }

            // Render volume for filled buckets
            if (stack.Type == BlockType.WATER_WOODEN_BUCKET || stack.Type == BlockType.WATER_METAL_BUCKET || stack.Type == BlockType.LAVA_METAL_BUCKET)
            {
                textRenderer.UpdateText($"Filled: {stack.Volume}L / 1000L");
                textRenderer.Render(x + 90, textY, 0.4f, uiRenderer.GetProjection());
                textY += 20;
            }

            // Render item description lines
            string desc = EarthBound.World.Blocks.BlocksManager.GetBlock(stack.Type).Description;
            if (!string.IsNullOrEmpty(desc))
            {
                var lines = desc.Split('\n');
                foreach (var line in lines)
                {
                    textRenderer.UpdateText(line);
                    textRenderer.Render(x + 90, textY, 0.35f, uiRenderer.GetProjection());
                    textY += 20;
                }
            }
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (world != null && (CurrentState == GameState.Playing || CurrentState == GameState.Paused || CurrentState == GameState.Dead))
            {
                PerformSaveAndExit();
            }
            if (audio != null) audio.Dispose();
            // Delete Texture Array resources if needed (optional)
            base.OnClosing(e);
            Settings.Save();
        }

        protected override void OnLoad()
        {
            uiEditor = new UIEditor(this);
            base.OnLoad();
            Settings.Load();
            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace);
            GL.CullFace(TriangleFace.Back);
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
            GL.ClearColor(0.5f, 0.7f, 1f, 1f);

            shader = new ShaderProgram("Default.vert", "Default.frag");
            cloudShader = new ShaderProgram("Clouds.vert", "Clouds.frag");

            uiRenderer = new UIRenderer(Size.X, Size.Y);
            textRenderer = new TextRenderer(Size.X, Size.Y);
            // Init Audio
            audio = new AudioSystem();
            notifSystem.InitAudio(audio);
            // Load License Button Icon (Document)
            texBtnDocument = new Texture("UI/Buttons/document.png");
            camera = new Camera(Size.X, Size.Y, new Vector3(0, 100, 0));
            inventory = new InventorySystem();



            // Initialize Texture Array and Layers
            globalTextureArray = new TextureArray();
            TextureData.InitLayers(globalTextureArray);
            // --- NEW: INITIALIZE BLOCKS MANAGER ---
            EarthBound.World.Blocks.BlocksManager.Initialize();
            handItemEntity = new ItemEntity(Vector3.Zero, BlockType.DIRT);
            // Инициализация трещин
            crackVAO = new VAO();
            crackVAO.Bind();

            crackVBO = new VBO(new List<Vector3>());
            crackUV = new VBO(new List<Vector3>()); // Used to be Vec2, now Vec3
            crackColor = new VBO(new List<Vector3>());

            // --- FIX: Initialize crackLight HERE ---
            crackLight = new VBO(new List<Vector2>()); // Init empty
            // ---------------------------------------

            crackIBO = new IBO(new List<uint> {
                0, 1, 2, 2, 3, 0,
                4, 5, 6, 6, 7, 4,
                8, 9, 10, 10, 11, 8,
                12, 13, 14, 14, 15, 12,
                16, 17, 18, 18, 19, 16,
                20, 21, 22, 22, 23, 20
            });

            crackVAO.LinkToVAO(0, 3, crackVBO);
            crackVAO.LinkToVAO(1, 3, crackUV); // Make sure this matches 3 floats
            crackVAO.LinkToVAO(2, 3, crackColor);

            // --- FIX: Link Light Attribute ---
            crackVAO.LinkToVAO(3, 2, crackLight);
            // ---------------------------------

            crackVAO.Unbind();
            crackInit = true;


            // Инициализация обводки (Outline)
            outlineVAO = new VAO();
            outlineVAO.Bind();
            outlineVBO = new VBO(new List<Vector3>());
            outlineVAO.LinkToVAO(0, 3, outlineVBO);
            outlineVAO.LinkToVAO(1, 2, new VBO(new List<Vector2>()));
            outlineVAO.LinkToVAO(2, 3, new VBO(new List<Vector3>()));
            outlineVAO.Unbind();
            outlineInit = true;

            // --- ADDED LIGHTER & FIRE ---
            // Just ensuring we start clean
            isBurning = false;
            burnTimer = 0;
            // Инициализация облаков (передаем текстурный массив)
            cloudRenderer = new EarthBound.Particles.CloudRenderer();
            cloudRenderer.Initialize(globalTextureArray); // texArray теперь можно убрать из Initialize в классе, но оставим для совместимости.


            CursorState = CursorState.Normal;
            savedWorlds = SaveManager.GetWorlds();
            skyRenderer = new SkyRenderer();
            worldTime = new WorldTime();
            particleEmitter = new ParticleEmitter(shader, globalTextureArray);
            devMenu = new DevMenu(this);

            if (Settings.IsFullscreen)
            {
                WindowState = WindowState.Fullscreen;
            }
        }


        protected override void OnUpdateFrame(FrameEventArgs args)
        {
            frameTimer.Restart();
            base.OnUpdateFrame(args);
            bool isMenu = (CurrentState != GameState.Playing && CurrentState != GameState.Paused && CurrentState != GameState.InventoryOpen && CurrentState != GameState.Dead);
            audio.UpdateMusic((float)args.Time, isMenu, Settings.MusicVolume);

            // --- TICK SYSTEM LOGIC (С ЗАЩИТОЙ ОТ СПИРАЛИ СМЕРТИ) ---
            accumulatedTime += args.Time;

            // ФИКС: Если игра зависла (например, при загрузке или из-за винды), 
            // не пытаемся просчитать 500 тиков за раз. Сбрасываем лишнее время!
            if (accumulatedTime > 0.5)
            {
                accumulatedTime = 0.5; // Максимум 10 тиков за один кадр
            }

            while (accumulatedTime >= TIME_PER_TICK)
            {
                GameTick();
                accumulatedTime -= TIME_PER_TICK;
            }

            // Подсчет FPS и TPS
            oneSecondTimer += args.Time;
            frames++;
            if (oneSecondTimer >= 1.0)
            {
                fps = frames;
                tps = tickCounter;

                // ВОЗВРАЩАЕМ ВЫВОД В КОНСОЛЬ
                double avgUpdate = frames > 0 ? totalUpdateTimeMs / frames : 0;
                double avgRender = frames > 0 ? totalRenderTimeMs / frames : 0;
                Console.WriteLine($"[PERFORMANCE] FPS: {fps} | TPS: {tps} | Update: {avgUpdate:0.00}ms | Render(CPU): {avgRender:0.00}ms");

                totalUpdateTimeMs = 0;
                totalRenderTimeMs = 0;
                totalChunkUpdateTimeMs = 0;

                frames = 0;
                tickCounter = 0;
                oneSecondTimer = 0;
            }

            // Переключение графиков
            if (KeyboardState.IsKeyPressed(Keys.F3)) showDebugInfo = !showDebugInfo;
            if (KeyboardState.IsKeyPressed(Keys.F8)) showFrameGraph = !showFrameGraph;

            // --- DEV MENU TOGGLE (F2) ---
            if (KeyboardState.IsKeyPressed(Keys.F2) && Settings.DevModeEnabled)
            {
                if (CurrentState == GameState.Playing)
                {
                    CurrentState = GameState.DevMenu;
                    CursorState = CursorState.Normal;
                }
                else if (CurrentState == GameState.DevMenu)
                {
                    CurrentState = GameState.Playing;
                    CursorState = CursorState.Grabbed;
                    camera.ResetMouse();
                }
            }

            // --- КНОПКА СПАСЕНИЯ (F4) - ТОЛЬКО DEV MODE ---
            if (KeyboardState.IsKeyPressed(Keys.F4) && Settings.DevModeEnabled)
            {
                camera.position = new Vector3(camera.position.X, 240, camera.position.Z);
                camera.velocity = Vector3.Zero;
                camera.ResetFallState();
                isBurning = false;
                burnTimer = 0;
            }


            float dt = (float)args.Time;

            if (handSwing > 0)
            {
                handSwing -= dt * 5.0f;
                if (handSwing < 0) handSwing = 0;
            }

            // Inventory logic
            if (CurrentState == GameState.InventoryOpen)
            {
                HandleInventoryInput();
            }

            switch (CurrentState)
            {
                case GameState.Loading:
                    UpdateLoading();
                    break;
                case GameState.TomolkaOpen:
                    if (KeyboardState.IsKeyPressed(Keys.Escape) || KeyboardState.IsKeyPressed(Keys.E))
                    {
                        if (tomolkaInput != null) { world.SpawnItem(camera.position, tomolkaInput.Type, tomolkaInput.Count); tomolkaInput = null; }
                        if (tomolkaOutput != null) { world.SpawnItem(camera.position, tomolkaOutput.Type, tomolkaOutput.Count); tomolkaOutput = null; }
                        CurrentState = GameState.Playing;
                        CursorState = CursorState.Grabbed;
                        camera.ResetMouse();
                    }

                    float dt_t = (float)args.Time;
                    if (dt_t > 0.1f) dt_t = 0.1f;
                    var mouse_t = MouseState;
                    Vector2 mPos = mouse_t.Position;

                    float sw = Size.X; float sh = Size.Y;
                    float cx = sw / 2; float cy = sh / 2;

                    // Координаты чаши
                    float bowlY = cy + 100;
                    float bowlLeft = cx - 120;
                    float bowlRight = cx + 120;

                    // Логика Пестика (Гравитация и таскание)
                    float pestleW = 40; float pestleH = 160;
                    bool hoverPestle = mPos.X > t_pestlePos.X - pestleW / 2 && mPos.X < t_pestlePos.X + pestleW / 2 &&
                                       mPos.Y > t_pestlePos.Y - pestleH / 2 && mPos.Y < t_pestlePos.Y + pestleH / 2;

                    if (mouse_t.IsButtonPressed(MouseButton.Left) && hoverPestle && !t_draggingFlour) t_draggingPestle = true;
                    if (mouse_t.IsButtonReleased(MouseButton.Left)) t_draggingPestle = false;

                    if (t_draggingPestle)
                    {
                        Vector2 oldPos = t_pestlePos;
                        t_pestlePos = mPos;
                        t_pestleVel = (t_pestlePos - oldPos) / (dt_t + 0.0001f);
                    }
                    else
                    {
                        // ГРАВИТАЦИЯ: Пестик падает вниз, пока не ударится о дно чаши
                        t_pestleVel.Y += 2500f * dt_t;
                        t_pestlePos += t_pestleVel * dt_t;

                        // Коллизия с дном чаши (учитываем муку)
                        float flourH = Math.Min((t_flourGrams / 1000f) * 100f, 100f);
                        float floorY = bowlY - flourH;

                        if (t_pestlePos.Y + pestleH / 2 > floorY)
                        {
                            t_pestlePos.Y = floorY - pestleH / 2;
                            t_pestleVel.Y = 0;
                        }

                        // Коллизия со стенками чаши, если пестик внутри
                        if (t_pestlePos.Y + pestleH / 2 > bowlY - 120)
                        {
                            if (t_pestlePos.X - pestleW / 2 < bowlLeft + 40)
                            {
                                t_pestlePos.X = bowlLeft + 40 + pestleW / 2;
                                t_pestleVel.X = 0;
                            }
                            if (t_pestlePos.X + pestleW / 2 > bowlRight - 40)
                            {
                                t_pestlePos.X = bowlRight - 40 - pestleW / 2;
                                t_pestleVel.X = 0;
                            }
                        }
                    }

                    // Физика семечек
                    for (int i = t_seeds.Count - 1; i >= 0; i--)
                    {
                        var s = t_seeds[i];
                        s.Vel.Y += 1200f * dt_t;
                        s.Pos += s.Vel * dt_t;
                        s.Rotation += s.Vel.X * 0.01f * dt_t;
                        float seedRadius = 20f * s.Size;

                        // Коллизия семечки с чашей
                        if (s.Pos.Y + seedRadius > bowlY) { s.Pos.Y = bowlY - seedRadius; s.Vel.Y = -s.Vel.Y * 0.4f; s.Vel.X *= 0.7f; }
                        if (s.Pos.Y > bowlY - 120)
                        {
                            if (s.Pos.X - seedRadius < bowlLeft + 40) { s.Pos.X = bowlLeft + 40 + seedRadius; s.Vel.X *= -0.6f; }
                            if (s.Pos.X + seedRadius > bowlRight - 40) { s.Pos.X = bowlRight - 40 - seedRadius; s.Vel.X *= -0.6f; }
                        }

                        // УДАР ПЕСТИКОМ ПО СЕМЕЧКЕ
                        float pestleTipY = t_pestlePos.Y + pestleH / 2;
                        if (t_pestleVel.Length > 300f || (t_draggingPestle && mouse_t.Delta.Length > 8f))
                        {
                            if (s.Pos.X > t_pestlePos.X - pestleW / 2 - seedRadius && s.Pos.X < t_pestlePos.X + pestleW / 2 + seedRadius &&
                                s.Pos.Y > t_pestlePos.Y - pestleH / 2 - seedRadius && s.Pos.Y < pestleTipY + seedRadius)
                            {

                                audio.PlayHitSound("wood", camera.position);
                                s.HitsLeft--;
                                s.Vel = new Vector2(((float)new Random().NextDouble() - 0.5f) * 1000f, -600f);

                                // Создаем немного партиклов от удара
                                for (int p = 0; p < 4; p++)
                                {
                                    t_particles.Add(new MortarParticle
                                    {
                                        Pos = s.Pos,
                                        Vel = new Vector2(((float)new Random().NextDouble() - 0.5f) * 400f, -200f - (float)new Random().NextDouble() * 300f),
                                        Life = 1.0f
                                    });
                                }

                                if (s.HitsLeft <= 0)
                                {
                                    if (s.Size > 0.4f)
                                    { // Распад на куски
                                        int split = new Random().Next(2, 4);
                                        for (int j = 0; j < split; j++)
                                        {
                                            t_seeds.Add(new MortarSeed
                                            {
                                                Pos = s.Pos + new Vector2((float)new Random().NextDouble() * 10 - 5, (float)new Random().NextDouble() * 10 - 5),
                                                Vel = new Vector2(((float)new Random().NextDouble() - 0.5f) * 600f, -300f),
                                                Size = s.Size * 0.6f,
                                                HitsLeft = 2,
                                                Rotation = (float)new Random().NextDouble() * 3f
                                            });
                                        }
                                    }
                                    else
                                    { // Полное уничтожение в муку
                                        for (int j = 0; j < 15; j++)
                                        {
                                            t_particles.Add(new MortarParticle
                                            {
                                                Pos = s.Pos,
                                                Vel = new Vector2(((float)new Random().NextDouble() - 0.5f) * 500f, -100f - (float)new Random().NextDouble() * 400f),
                                                Life = 1.5f
                                            });
                                        }
                                    }
                                    t_seeds.RemoveAt(i);
                                }
                            }
                        }
                    }

                    // Физика мелких партиклов (муки)
                    for (int i = t_particles.Count - 1; i >= 0; i--)
                    {
                        var p = t_particles[i];
                        p.Vel.Y += 800f * dt_t;
                        p.Pos += p.Vel * dt_t;
                        p.Life -= dt_t * 0.5f;

                        if (p.Pos.Y > bowlY - 120)
                        {
                            if (p.Pos.X < bowlLeft + 40) { p.Pos.X = bowlLeft + 40; p.Vel.X *= -0.5f; }
                            if (p.Pos.X > bowlRight - 40) { p.Pos.X = bowlRight - 40; p.Vel.X *= -0.5f; }
                        }

                        // При падении на дно прибавляется уровень муки
                        float currentFlourH = Math.Min((t_flourGrams / 1000f) * 100f, 100f);
                        float floorY = bowlY - currentFlourH;

                        if (p.Pos.Y > floorY)
                        {
                            t_flourGrams += 3.5f; // Грамм за партикл
                            t_particles.RemoveAt(i);
                        }
                        else if (p.Life <= 0) t_particles.RemoveAt(i);
                    }

                    // Таскание муки
                    float cFH = Math.Min((t_flourGrams / 1000f) * 100f, 100f);
                    bool hoverFlour = mPos.X > bowlLeft + 40 && mPos.X < bowlRight - 40 && mPos.Y > bowlY - cFH && mPos.Y < bowlY;

                    if (mouse_t.IsButtonPressed(MouseButton.Left) && hoverFlour && !t_draggingPestle && t_flourGrams > 0) t_draggingFlour = true;

                    if (t_draggingFlour)
                    {
                        if (t_flourGrams > 0)
                        {
                            float grabSpeed = 1200f * dt_t;
                            float grabbed = Math.Min(t_flourGrams, grabSpeed);
                            t_flourGrams -= grabbed;
                            t_draggedFlourGrams += grabbed;

                            if (new Random().NextDouble() < 0.6)
                            {
                                t_particles.Add(new MortarParticle { Pos = mPos + new Vector2(((float)new Random().NextDouble() - 0.5f) * 40, ((float)new Random().NextDouble() - 0.5f) * 40), Vel = new Vector2(0, 50f), Life = 0.5f });
                            }
                        }

                        if (mouse_t.IsButtonReleased(MouseButton.Left))
                        {
                            t_draggingFlour = false;
                            float outX = cx + 220; float outY = cy - 50;

                            // Бросили в слот
                            if (mPos.X > outX && mPos.X < outX + 80 && mPos.Y > outY && mPos.Y < outY + 80)
                            {
                                if (tomolkaOutput == null)
                                {
                                    tomolkaOutput = new ItemStack(BlockType.FLOUR, (int)t_draggedFlourGrams);
                                    t_draggedFlourGrams = 0;
                                }
                                else if (tomolkaOutput.Type == BlockType.FLOUR)
                                {
                                    int space = 1000 - tomolkaOutput.Count;
                                    int toAdd = Math.Min(space, (int)t_draggedFlourGrams);
                                    tomolkaOutput.Count += toAdd;
                                    t_draggedFlourGrams -= toAdd;
                                    if (t_draggedFlourGrams > 0)
                                    {
                                        notifSystem.Add("Warning", "Превышен лимит по количеству муки!", NotifIcon.Warning);
                                    }
                                }
                            }
                            t_flourGrams += t_draggedFlourGrams; // Возвращаем остаток обратно
                            t_draggedFlourGrams = 0;
                        }
                    }

                    HandleTomolkaInventoryInput();
                    break;

                case GameState.Playing:
                    if (IsFocused && CursorState == CursorState.Grabbed)
                    {
                        // Check Fall Damage from Camera
                        // 1. Урон от падения
                        if (camera.PendingDamage > 0)
                        {
                            ApplyDamage(camera.PendingDamage);
                            camera.PendingDamage = 0;

                            if (playerHealth <= 0)
                            {
                                playerHealth = 0;
                                CurrentState = GameState.Dead;
                                CursorState = CursorState.Normal;
                            }
                        }

                        // --- ВОДА И ВСПЛЕСКИ (Теперь всегда проверяется!) ---
                        float rSplash = 0.25f;
                        bool feetInWater = world.IsWater(camera.position.X, camera.position.Y + 0.2f, camera.position.Z) ||
                                           world.IsWater(camera.position.X - rSplash, camera.position.Y + 0.2f, camera.position.Z - rSplash) ||
                                           world.IsWater(camera.position.X + rSplash, camera.position.Y + 0.2f, camera.position.Z + rSplash);
                        bool eyesInWater = world.IsWater(camera.position.X, camera.position.Y + 1.8f, camera.position.Z);
                        bool isInLiquid = feetInWater || eyesInWater;

                        // Срабатывает при меньшей скорости падения (-2.0f)
                        if (isInLiquid && !wasInWater && camera.velocity.Y < -2.0f)
                        {
                            // Множитель скорости увеличен с 0.3f до 1.5f (чем быстрее летел, тем ОГРОМНЕЕ всплеск)
                            particleEmitter.EmitSplash(camera.position + new Vector3(0, 0.5f, 0), Math.Abs(camera.velocity.Y) * 1.5f);
                            audio.PlayFootstep("water", camera.position, 1.0f);
                        }
                        wasInWater = isInLiquid;

                        // 2. Логика Огня и Лавы
                        Vector3 pPos = camera.position;
                        BlockType feetBlock = world.GetBlock(pPos);
                        BlockType legBlock = world.GetBlock(new Vector3(pPos.X, pPos.Y - 1, pPos.Z));

                        bool inWater = feetBlock == BlockType.WATER || legBlock == BlockType.WATER;

                        // Если мы в воде, мы в безопасности, огонь тушится мгновенно
                        if (inWater)
                        {
                            if (isBurning)
                            {
                                isBurning = false;
                                burnTimer = 0;
                                audio.PlayFootstep("water", pPos); // Звук пшшш сыграет ОДИН раз
                            }
                        }
                        else
                        {
                            if (feetBlock == BlockType.LAVA || legBlock == BlockType.LAVA)
                            {
                                isBurning = true;
                                burnTimer = 10.0f;
                                if (hitSoundTimer <= 0) { ApplyDamage(4.0f); hitSoundTimer = 0.5f; }
                            }
                            else if (feetBlock == BlockType.FIRE || legBlock == BlockType.FIRE)
                            {
                                isBurning = true;
                                burnTimer = 5.0f;
                            }
                        }

                        if (isBurning)
                        {
                            burnTimer -= dt;
                            if (burnTimer <= 0) isBurning = false;
                            if (totalTicks % 20 == 0) ApplyDamage(1.0f);
                        }

                        // 3. Обновление камеры и аудио (Камера должна быть плавной, оставляем в Update)
                        camera.Update(KeyboardState, MouseState, args, world, false);
                        audio.UpdateListener(camera.position, camera.Front, Vector3.UnitY);

                        Vector3 headPos = camera.GetEyePosition();
                        int headSunLight = world.GetSunLight((int)headPos.X, (int)headPos.Y, (int)headPos.Z);
                        int headBlockLight = world.GetBlockLight((int)headPos.X, (int)headPos.Y, (int)headPos.Z);

                        // Вычисляем, насколько светло сейчас голове игрока
                        float ambientSun = (headSunLight / 15.0f) * worldTime.GlobalLight.X;
                        float ambientBlock = headBlockLight / 15.0f;
                        float currentHeadLight = Math.Max(ambientSun, ambientBlock);

                        // Если вышли на свет - слепнем (привыкаем) быстро. Если зашли в тьму - привыкаем медленно.
                        float adaptSpeed = (currentHeadLight > eyeAdaptation) ? 3.0f : 0.4f;
                        eyeAdaptation = MathHelper.Lerp(eyeAdaptation, currentHeadLight, dt * adaptSpeed);
                        // Обновляем логику облаков
                        if (Settings.CloudMode == 2)
                        {
                            cloudRenderer.Update(dt, camera.position);
                        }
                        // !!! ВАЖНО: Удалены TickFire, TickLiquids, UpdateEntities отсюда.
                        // Они теперь вызываются внутри GameTick() !!!

                        // 4. ЗВУК ПРИЗЕМЛЕНИЯ
                        if (camera.JustLanded)
                        {
                            camera.JustLanded = false;
                            Vector3 below = camera.position - Vector3.UnitY * 1.6f;
                            BlockType bLand = world.GetBlock(below);
                            if (bLand != BlockType.AIR)
                            {
                                string mat = EarthBound.World.Blocks.BlocksManager.GetBlock(bLand).SoundCategory;
                                audio.PlayFootstep(mat, camera.position, 1.0f, 1.2f);
                            }
                        }

                        // 5. ЗВУКИ ШАГОВ
                        if (camera.WalkDistance > nextStepDistance)
                        {
                            nextStepDistance = camera.WalkDistance + 2.5f;
                            feetInWater = world.IsWater(camera.position.X, camera.position.Y - 0.5f, camera.position.Z);

                            if (feetInWater)
                            {
                                audio.PlayFootstep("water", camera.position, 0.8f);
                            }
                            else
                            {
                                Vector3 underFeet = camera.position - new Vector3(0, 0.1f, 0);
                                BlockType bType = world.GetBlock(underFeet);

                                if (bType == BlockType.AIR || bType == BlockType.WATER || bType == BlockType.FIRE)
                                {
                                    Vector3 below = camera.position - new Vector3(0, 1.1f, 0);
                                    bType = world.GetBlock(below);
                                }

                                if (bType != BlockType.AIR && bType != BlockType.WATER)
                                {
                                    string mat = EarthBound.World.Blocks.BlocksManager.GetBlock(bType).SoundCategory;
                                    audio.PlayFootstep(mat, camera.position, 0.5f);
                                }
                            }
                        }
                        // --- MUSIC LOGIC ---
                        musicTimer -= dt;
                        if (musicTimer <= 0)
                        {
                            // ИСПОЛЬЗУЕМ НОВЫЙ МЕТОД (0.35f - это базовая громкость трека)
                            audio.PlayGameMusic("assets/audio/music/minecraft_track (1).ogg", 0.35f);
                            musicTimer = 300f + (float)new Random().NextDouble() * 300f;
                        }

                        // --- WATER AMBIENCE LOGIC (Continuous) ---
                        waterAmbienceTimer += dt;
                        if (waterAmbienceTimer > 0.2f)
                        {
                            waterAmbienceTimer = 0;
                            int waterSourceCount = 0;
                            int waterFlowCount = 0;
                            int lavaCount = 0; // Считаем лаву
                            int radius = 4;
                            Vector3 closestLava = camera.position;
                            float minDist = 999f;

                            int px = (int)camera.position.X; int py = (int)camera.position.Y; int pz = (int)camera.position.Z;

                            for (int x = -radius; x <= radius; x++)
                                for (int y = -2; y <= 2; y++)
                                    for (int z = -radius; z <= radius; z++)
                                    {
                                        BlockType b = world.GetBlock(new Vector3(px + x, py + y, pz + z));
                                        if (b == BlockType.WATER)
                                        {
                                            byte data = world.GetBlockData(new Vector3(px + x, py + y, pz + z));
                                            if (data == 8 || data == 0) waterSourceCount++; else waterFlowCount++;
                                        }
                                        else if (b == BlockType.LAVA)
                                        {
                                            lavaCount++;
                                            float d = new Vector3(x, y, z).Length;
                                            if (d < minDist) { minDist = d; closestLava = new Vector3(px + x, py + y, pz + z); }
                                        }
                                    }
                            audio.UpdateWaterStream(currentStreamVol, camera.position);
                            audio.UpdateWaterAmbience(Math.Clamp(waterSourceCount / 20.0f, 0.0f, 0.5f));
                            currentStreamVol = Math.Clamp(waterFlowCount / 5.0f, 0.0f, 0.8f);

                            // Эмбиент лавы
                            audio.UpdateLavaAmbience(lavaCount > 0 ? 0.6f : 0.0f, closestLava);
                        }

                        // Чанки обновляем каждый кадр для плавности загрузки
                        chunkUpdateTimer.Restart();
                        world.UpdateChunksAroundPlayer(camera.position, Settings.RenderDistance);
                        chunkUpdateTimer.Stop();
                        totalChunkUpdateTimeMs += chunkUpdateTimer.Elapsed.TotalMilliseconds;
                    }


                    // Время обновляем плавно для неба
                    worldTime.Update(dt);

                    // --- ТАЙМЕР ГОРЯЩЕГО ВЕДРА В ИНВЕНТАРЕ ---
                    for (int i = 0; i < 9; i++)
                    {
                        ItemStack st = inventory.GetStack(i);
                        if (st != null && st.Type == BlockType.BURNING_WOODEN_BUCKET)
                        {
                            st.CurrentDurability -= (int)(dt * 1000); // Используем durability как таймер (1-2 сек)
                            if (st.CurrentDurability <= 0)
                            {
                                inventory.ConsumeItem(i, 1); // Ведро сгорело
                                audio.PlaySteamSound(camera.position);
                            }
                        }
                    }

                    if (MouseState.ScrollDelta.Y > 0) selectedHotbarSlot--;
                    if (MouseState.ScrollDelta.Y < 0) selectedHotbarSlot++;
                    if (selectedHotbarSlot < 0) selectedHotbarSlot = 8;
                    if (selectedHotbarSlot > 8) selectedHotbarSlot = 0;

                    for (int i = 0; i < 9; i++) if (KeyboardState.IsKeyPressed(Keys.D1 + i)) selectedHotbarSlot = i;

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

                    RaycastResult hit = Physics.Raycast(camera.GetEyePosition(), camera.Front, 5.0f, world);

                    if (MouseState.IsButtonDown(MouseButton.Left))
                    {
                        if (handSwing == 0) handSwing = 1.0f;

                        // Логика зажигалки
                        ItemStack held = inventory.GetStack(selectedHotbarSlot);
                        if (MouseState.IsButtonPressed(MouseButton.Left))
                        {
                            if (held != null)
                            {
                                if (held.Type == BlockType.LIGHTER) { held.Type = BlockType.LIGHTER_ON; audio.PlayPlaceSound(BlockType.IRON_ORE, camera.position); return; }
                                else if (held.Type == BlockType.LIGHTER_ON) { held.Type = BlockType.LIGHTER; audio.PlayPlaceSound(BlockType.IRON_ORE, camera.position); return; }
                            }
                        }

                        if (hit.Hit)
                        {
                            BlockType targetType = world.GetBlock(new Vector3(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z));

                            // Тушим огонь сразу
                            if (targetType == BlockType.FIRE)
                            {
                                world.SetBlock(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z, BlockType.AIR);
                                audio.PlayFootstep("grass", camera.position);
                                isBreaking = false;
                            }
                            else
                            {
                                // Обычное ломание
                                if (!isBreaking || breakingTarget != hit.BlockPos)
                                {
                                    isBreaking = true;
                                    breakingTarget = hit.BlockPos;
                                    breakingTimer = 0;
                                    hitSoundTimer = 0;
                                }

                                // ИСПОЛЬЗУЕМ НОВЫЙ МЕНЕДЖЕР
                                float hardness = EarthBound.World.Blocks.BlocksManager.GetBlock(targetType).Hardness;
                                ItemStack heldItem = inventory.GetStack(selectedHotbarSlot);
                                BlockType toolType = (heldItem != null) ? heldItem.Type : BlockType.AIR;

                                // Используем локальный метод (мы его добавили скриптом)
                                float speedMultiplier = GetMiningSpeed(toolType, targetType);

                                breakingTimer += dt * speedMultiplier;
                                // --- ЧАСТИЦЫ ПРЯМО ВО ВРЕМЯ ЛОМАНИЯ БЛОКА ---
                                if (new Random().NextDouble() < 0.35) // Шанс увеличен с 12% до 35%
                                {
                                    int layer = EarthBound.World.Blocks.BlocksManager.GetBlock(targetType).GetTextureLayer(Faces.FRONT, 0);
                                    Vector3 blockColor = Vector3.One;

                                    if (targetType == BlockType.GRASS || targetType == BlockType.LEAVES) blockColor = new Vector3(0.4f, 0.8f, 0.3f);

                                    // Снижен отступ с 0.55f до 0.3f, чтобы партиклы липли к блоку
                                    Vector3 spawnPos = new Vector3(hit.BlockPos.X + 0.5f, hit.BlockPos.Y + 0.5f, hit.BlockPos.Z + 0.5f)
                                                       + new Vector3(hit.FaceNormal.X, hit.FaceNormal.Y, hit.FaceNormal.Z) * 0.3f;

                                    particleEmitter.EmitDebris(spawnPos, layer, blockColor, 3); // Выпускаем 3 частицы за раз вместо 1
                                }

                                hitSoundTimer -= dt;
                                if (hitSoundTimer <= 0)
                                {
                                    string mat = EarthBound.World.Blocks.BlocksManager.GetBlock(targetType).SoundCategory;
                                    audio.PlayHitSound(mat, camera.position);
                                    hitSoundTimer = 0.25f;
                                }

                                if (breakingTimer >= hardness)
                                {
                                    // --- ЛОГИКА МУЛЬТИ-БЛОКОВ (ЕЛКА) ---
                                    if (targetType == BlockType.CHRISTMAS_TREE)
                                    {
                                        byte data = world.GetBlockData(hit.BlockPos);
                                        if (data == 0) world.SetBlock(hit.BlockPos.X, hit.BlockPos.Y + 1, hit.BlockPos.Z, BlockType.AIR);
                                        else if (data == 1) world.SetBlock(hit.BlockPos.X, hit.BlockPos.Y - 1, hit.BlockPos.Z, BlockType.AIR);
                                    }
                                    // Читаем стадию роста ДО удаления блока!
                                    byte wData = 0;
                                    if (targetType == BlockType.WHEAT_BLOCK)
                                    {
                                        wData = world.GetBlockData(hit.BlockPos);
                                    }

                                    // --- BLOCK BREAK PARTICLES ---
                                    int layer = EarthBound.World.Blocks.BlocksManager.GetBlock(targetType).GetTextureLayer(Faces.FRONT, 0);
                                    Vector3 blockColor = Vector3.One;
                                    if (targetType == BlockType.GRASS || targetType == BlockType.LEAVES) blockColor = new Vector3(0.4f, 0.8f, 0.3f);

                                    particleEmitter.EmitBlockBreak(new Vector3(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z), layer, blockColor);

                                    // ТЕПЕРЬ УДАЛЯЕМ БЛОК
                                    world.SetBlock(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z, BlockType.AIR);

                                    // --- NEW DROP LOGIC ---
                                    BlockType dropType = targetType;
                                    int dropCount = 1;

                                    if (targetType == BlockType.COAL_ORE) dropType = BlockType.COAL;
                                    else if (targetType == BlockType.DIAMOND_ORE) dropType = BlockType.DIAMOND;
                                    else if (targetType == BlockType.IRON_ORE) dropType = BlockType.IRON_INGOT;
                                    else if (targetType == BlockType.GOLD_ORE) dropType = BlockType.GOLD_INGOT;
                                    else if (targetType == BlockType.STONE) dropType = BlockType.COBBLESTONE;
                                    else if (targetType == BlockType.GRASS || targetType == BlockType.FARMLAND)
                                    {
                                        dropType = BlockType.DIRT;
                                        // 10% chance to drop a wheat seed from grass
                                        if (new Random().NextDouble() < 0.1)
                                        {
                                            world.SpawnItem(new Vector3(hit.BlockPos.X + 0.5f, hit.BlockPos.Y + 0.5f, hit.BlockPos.Z + 0.5f), BlockType.WHEAT_SEED, 1);
                                        }
                                    }
                                    else if (targetType == BlockType.LEAVES)
                                    {
                                        if (new Random().NextDouble() < 0.1) dropType = BlockType.STICK;
                                        else dropType = BlockType.AIR;
                                    }
                                    else if (targetType == BlockType.GLASS) dropType = BlockType.AIR;
                                    else if (targetType == BlockType.GRAVEL)
                                    {
                                        if (new Random().NextDouble() < 0.1) dropType = BlockType.FLINT;
                                    }
                                    // --- HARVESTING WHEAT ---
                                    else if (targetType == BlockType.WHEAT_BLOCK)
                                    {
                                        int growth = wData & 0x07;
                                        int visualGrowth = Math.Min(growth, 4);

                                        if (visualGrowth == 4)
                                        {
                                            // 4-я стадия (Максимальная)
                                            dropType = BlockType.WHEAT_EAR;
                                            dropCount = new Random().Next(6, 13); // 6-12 шт (13 не включается)
                                            world.SpawnItem(new Vector3(hit.BlockPos.X + 0.5f, hit.BlockPos.Y + 0.5f, hit.BlockPos.Z + 0.5f), BlockType.WHEAT_SEED, new Random().Next(1, 3));
                                        }
                                        else if (visualGrowth == 3)
                                        {
                                            // 3-я стадия
                                            dropType = BlockType.WHEAT_EAR;
                                            dropCount = new Random().Next(4, 8); // 4-7 шт
                                            world.SpawnItem(new Vector3(hit.BlockPos.X + 0.5f, hit.BlockPos.Y + 0.5f, hit.BlockPos.Z + 0.5f), BlockType.WHEAT_SEED, new Random().Next(1, 3));
                                        }
                                        else
                                        {
                                            // Не доросла
                                            dropType = BlockType.WHEAT_SEED;
                                            dropCount = 1;
                                        }
                                    }

                                    if (dropType != BlockType.AIR)
                                    {
                                        world.SpawnItem(new Vector3(hit.BlockPos.X + 0.5f, hit.BlockPos.Y + 0.5f, hit.BlockPos.Z + 0.5f), dropType, dropCount);
                                    }

                                    string mat = EarthBound.World.Blocks.BlocksManager.GetBlock(targetType).SoundCategory;
                                    audio.PlayBreakSound(mat, new Vector3(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z));

                                    isBreaking = false;
                                    breakingTimer = 0;
                                }
                            }
                        }
                        else { isBreaking = false; breakingTimer = 0; }
                    }
                    else { isBreaking = false; breakingTimer = 0; }


                    if (MouseState.IsButtonPressed(MouseButton.Right))
                    {
                        if (handSwing == 0) handSwing = 1.0f;
                        if (hit.Hit)
                        {
                            BlockType targetType = world.GetBlock(new Vector3(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z));

                            // === INTERACTION ===
                            if (targetType == BlockType.WORKBENCH && !KeyboardState.IsKeyDown(Keys.LeftControl)) // Sprinting (Shift) ignores interaction to place blocks
                            {
                                CurrentState = GameState.WorkbenchOpen;
                                CursorState = CursorState.Normal;
                                // Очищаем крафт сетку при открытии (или оставляем, если хочешь сохранять)
                                inventory.ClearCrafting();
                                return; // Выход, чтобы не поставить блок
                            }
                            if (targetType == BlockType.TOMOLKA && !KeyboardState.IsKeyDown(Keys.LeftControl))
                            {
                                CurrentState = GameState.TomolkaOpen;
                                CursorState = CursorState.Normal;
                                activeTomolkaPos = hit.BlockPos;
                                BlockType baseType = world.GetBlock(hit.BlockPos - Vector3i.UnitY);
                                activeTomolkaBaseBlock = baseType != BlockType.AIR ? baseType : BlockType.PLANKS;
                                t_pestlePos = new Vector2(Size.X / 2 + 100, Size.Y / 2 - 50);
                                t_pestleVel = Vector2.Zero;
                                t_draggingPestle = false;
                                t_draggingFlour = false;
                                t_draggedFlourGrams = 0;
                                t_seeds.Clear();
                                t_particles.Clear();
                                return;
                            }
                            ItemStack current = inventory.GetStack(selectedHotbarSlot);
                            if (current != null)
                            {
                                // --- ЛОГИКА ВЕДЕР ---
                                if (current.Type == BlockType.WOODEN_BUCKET || current.Type == BlockType.METAL_BUCKET || current.Type == BlockType.WATER_WOODEN_BUCKET || current.Type == BlockType.WATER_METAL_BUCKET || current.Type == BlockType.LAVA_METAL_BUCKET)
                                {
                                    Vector3i placePos = hit.BlockPos + hit.FaceNormal;

                                    BlockType hitTarget = world.GetBlock(new Vector3(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z));
                                    BlockType placeTarget = world.GetBlock(new Vector3(placePos.X, placePos.Y, placePos.Z));

                                    Vector3i targetPos = hit.BlockPos;
                                    BlockType targetFluid = hitTarget;

                                    if ((hitTarget != BlockType.WATER && hitTarget != BlockType.LAVA) &&
                                        (placeTarget == BlockType.WATER || placeTarget == BlockType.LAVA))
                                    {
                                        targetPos = placePos;
                                        targetFluid = placeTarget;
                                    }

                                    // 1. Pickup fluid
                                    if ((current.Type == BlockType.WOODEN_BUCKET || current.Type == BlockType.METAL_BUCKET) && (targetFluid == BlockType.WATER || targetFluid == BlockType.LAVA))
                                    {
                                        byte fluidData = world.GetBlockData(targetPos);

                                        // Convert partial source markers back to real levels
                                        byte actualLevel = fluidData;
                                        if (fluidData == 0 || fluidData == 8) actualLevel = 8;
                                        else if (fluidData > 8) actualLevel = (byte)(fluidData - 8);

                                        int volumeLiters = (actualLevel >= 8) ? 1000 : actualLevel * 125;

                                        if (targetFluid == BlockType.WATER)
                                        {
                                            world.SetBlock(targetPos.X, targetPos.Y, targetPos.Z, BlockType.AIR);
                                            current.Type = current.Type == BlockType.WOODEN_BUCKET ? BlockType.WATER_WOODEN_BUCKET : BlockType.WATER_METAL_BUCKET;
                                            current.Volume = volumeLiters;
                                            audio.PlayBucketSound(true, camera.position);
                                        }
                                        else if (targetFluid == BlockType.LAVA)
                                        {
                                            if (current.Type == BlockType.WOODEN_BUCKET)
                                            {
                                                if (actualLevel >= 8) world.SetBlock(targetPos.X, targetPos.Y, targetPos.Z, BlockType.LAVA, 15);
                                                else if (fluidData > 1) world.SetBlock(targetPos.X, targetPos.Y, targetPos.Z, BlockType.LAVA, (byte)(fluidData - 1));
                                                else world.SetBlock(targetPos.X, targetPos.Y, targetPos.Z, BlockType.AIR);

                                                current.Type = BlockType.BURNING_WOODEN_BUCKET;
                                                current.CurrentDurability = 1500;
                                                audio.PlaySteamSound(camera.position);
                                            }
                                            else
                                            {
                                                world.SetBlock(targetPos.X, targetPos.Y, targetPos.Z, BlockType.AIR);
                                                current.Type = BlockType.LAVA_METAL_BUCKET;
                                                current.Volume = volumeLiters;
                                                audio.PlayBucketSound(true, camera.position);
                                            }
                                        }
                                        handSwing = 1.0f; return;
                                    }

                                    // 2. Place fluid
                                    if ((current.Type == BlockType.WATER_WOODEN_BUCKET || current.Type == BlockType.WATER_METAL_BUCKET || current.Type == BlockType.LAVA_METAL_BUCKET))
                                    {
                                        BlockType pt = world.GetBlock(new Vector3(placePos.X, placePos.Y, placePos.Z));
                                        if (pt == BlockType.AIR || pt == BlockType.FIRE || pt == BlockType.DEAD_BUSH || pt == BlockType.FLOWER_RED || pt == BlockType.FLOWER_YELLOW || pt == BlockType.SNOW_LAYER)
                                        {
                                            BlockType fluidToPlace = current.Type == BlockType.LAVA_METAL_BUCKET ? BlockType.LAVA : BlockType.WATER;

                                            byte dataToPlace = (byte)(current.Volume / 125);
                                            if (dataToPlace >= 8) dataToPlace = 8;
                                            if (dataToPlace <= 0) dataToPlace = 1;

                                            // MARK AS MINI-SOURCE (+8 offset)
                                            if (dataToPlace < 8) dataToPlace += 8;

                                            world.SetBlock(placePos.X, placePos.Y, placePos.Z, fluidToPlace, dataToPlace);

                                            current.CurrentDurability--;
                                            if (current.CurrentDurability <= 0)
                                            {
                                                inventory.ConsumeItem(selectedHotbarSlot, 1);
                                            }
                                            else
                                            {
                                                current.Type = current.Type == BlockType.WATER_WOODEN_BUCKET ? BlockType.WOODEN_BUCKET : BlockType.METAL_BUCKET;
                                                current.Volume = 0;
                                            }

                                            audio.PlayBucketSound(false, camera.position);
                                            handSwing = 1.0f; return;
                                        }
                                    }
                                }

                                // --- IGNITE LOGIC ---
                                if (current.Type == BlockType.LIGHTER_ON || current.Type == BlockType.LIGHTER)
                                {
                                    if (current.Type == BlockType.LIGHTER) { current.Type = BlockType.LIGHTER_ON; return; }

                                    BlockType hitBlock = world.GetBlock(new Vector3(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z));
                                    if (hitBlock == BlockType.TNT)
                                    {
                                        // Удаляем TNT из мира
                                        world.SetBlock(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z, BlockType.AIR);

                                        // Добавляем +0.5f только к Y, чтобы блок стоял ровно на земле, а не наполовину в ней
                                        world.Entities.Add(new TntEntity(
                                            new Vector3(hit.BlockPos.X, hit.BlockPos.Y + 0.5f, hit.BlockPos.Z),
                                            audio, camera, globalTextureArray));

                                        return; // Выходим, чтобы не поджечь что-то еще
                                    }
                                    else
                                    {
                                        Vector3i placePos = hit.BlockPos + hit.FaceNormal;
                                        if (world.GetBlock(new Vector3(placePos.X, placePos.Y, placePos.Z)) == BlockType.AIR)
                                        {
                                            // ... (старая логика огня без изменений) ...
                                            world.SetBlock(placePos.X, placePos.Y, placePos.Z, BlockType.FIRE);
                                            audio.PlayPlaceSound(BlockType.GRASS, new Vector3(placePos.X, placePos.Y, placePos.Z));
                                        }
                                    }
                                }

                                // --- ЛОГИКА ВСПАХИВАНИЯ (МОТЫГА) ---
                                else if (current.Type == BlockType.IRON_HOE)
                                {
                                    BlockType target = world.GetBlock(new Vector3(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z));

                                    if ((target == BlockType.GRASS || target == BlockType.DIRT || target == BlockType.FARMLAND) && hit.FaceNormal.Y == 1)
                                    {
                                        byte data = world.GetBlockData(hit.BlockPos);

                                        if (target != BlockType.FARMLAND)
                                        {
                                            world.SetBlock(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z, BlockType.FARMLAND, 1);
                                            audio.PlayHoeSound(camera.position, false);
                                        }
                                        else
                                        {
                                            if (data < 5)
                                            {
                                                // ФИКС: Прибавляем строго +1 за клик, чтобы видеть плавное изменение
                                                data += 1;
                                                world.SetBlock(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z, BlockType.FARMLAND, data);

                                                bool isFinished = (data >= 5);
                                                audio.PlayHoeSound(camera.position, isFinished);

                                                if (isFinished)
                                                {
                                                    Vector3 particlePos = new Vector3(hit.BlockPos.X + 0.5f, hit.BlockPos.Y + 0.5f, hit.BlockPos.Z + 0.5f);
                                                    particleEmitter.EmitDebris(particlePos, TextureData.BlockLayerIndices[BlockType.DIRT][Faces.TOP], Vector3.One, 15);
                                                }
                                            }
                                        }
                                        return;
                                    }
                                }
                                // --- ПОСАДКА СЕМЯН ПШЕНИЦЫ ---
                                else if (current.Type == BlockType.WHEAT_SEED)
                                {
                                    BlockType target = world.GetBlock(new Vector3(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z));

                                    if (target == BlockType.FARMLAND && hit.FaceNormal.Y == 1)
                                    {
                                        byte farmData = world.GetBlockData(hit.BlockPos);

                                        // ФИКС: Сажать можно ТОЛЬКО на готовую грядку (стадия 5 и выше)
                                        if (farmData >= 5)
                                        {
                                            Vector3i placePos = hit.BlockPos + hit.FaceNormal;
                                            if (world.GetBlock(new Vector3(placePos.X, placePos.Y, placePos.Z)) == BlockType.AIR)
                                            {
                                                world.SetBlock(placePos.X, placePos.Y, placePos.Z, BlockType.WHEAT_BLOCK, 0);
                                                audio.PlayPlaceSound(BlockType.GRASS, new Vector3(placePos.X, placePos.Y, placePos.Z));
                                                inventory.ConsumeItem(selectedHotbarSlot, 1);
                                            }
                                        }
                                    }
                                }

                                // --- SNOW LAYER STACKING LOGIC ---
                                else if (current.Type == BlockType.SNOW_LAYER)
                                {
                                    BlockType target = world.GetBlock(new Vector3(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z));
                                    byte data = world.GetBlockData(hit.BlockPos);

                                    // Если кликнули по слою снега тем же снегом -> увеличиваем слой
                                    if (target == BlockType.SNOW_LAYER && data < 7 && hit.FaceNormal.Y == 1)
                                    {
                                        world.SetBlock(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z, BlockType.SNOW_LAYER, (byte)(data + 1));
                                        audio.PlayPlaceSound(BlockType.SNOW, new Vector3(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z));
                                        inventory.ConsumeItem(selectedHotbarSlot, 1);
                                    }
                                    else
                                    {
                                        // Обычная установка
                                        Vector3i placePos = hit.BlockPos + hit.FaceNormal;
                                        // Проверяем, не пытаемся ли мы заменить слой снега на тот же слой (если кликнули сбоку)
                                        BlockType placeTarget = world.GetBlock(new Vector3(placePos.X, placePos.Y, placePos.Z));
                                        if (placeTarget == BlockType.SNOW_LAYER)
                                        {
                                            byte placeData = world.GetBlockData(placePos);
                                            if (placeData < 7)
                                            {
                                                world.SetBlock(placePos.X, placePos.Y, placePos.Z, BlockType.SNOW_LAYER, (byte)(placeData + 1));
                                                inventory.ConsumeItem(selectedHotbarSlot, 1);
                                            }
                                        }
                                        else if (!EarthBound.World.Blocks.BlocksManager.GetBlock(current.Type).IsItem)

                                        {
                                            world.SetBlock(placePos.X, placePos.Y, placePos.Z, current.Type);
                                            audio.PlayPlaceSound(current.Type, new Vector3(placePos.X, placePos.Y, placePos.Z));
                                            inventory.ConsumeItem(selectedHotbarSlot, 1);
                                        }
                                    }
                                }
                                // --- BLOCK PLACEMENT ---
                                else if (!BlocksManager.GetBlock(current.Type).IsItem)
                                {
                                    Vector3i placePos = hit.BlockPos + hit.FaceNormal;
                                    Block blockToPlace = BlocksManager.GetBlock(current.Type);
                                    bool canPlace = true;

                                    // Если блок твердый, проверяем, не ставим ли мы его в себя
                                    if (blockToPlace.IsSolid)
                                    {
                                        float px = camera.position.X;
                                        float py = camera.position.Y;
                                        float pz = camera.position.Z;
                                        float pr = 0.3f; // радиус игрока
                                        float ph = 1.9f; // высота игрока

                                        float bx = placePos.X;
                                        float by = placePos.Y;
                                        float bz = placePos.Z;

                                        // Пересекается ли игрок с блоком? (Блоки от -0.5 до +0.5 от центра)
                                        if (px + pr > bx - 0.5f && px - pr < bx + 0.5f &&
                                            py + ph > by - 0.5f && py < by + 0.5f &&
                                            pz + pr > bz - 0.5f && pz - pr < bz + 0.5f)
                                        {
                                            canPlace = false; // Запрещаем установку!
                                        }
                                    }

                                    if (canPlace)
                                    {
                                        // --- ЛОГИКА ЕЛКИ (ВЫСОТА 2 БЛОКА) ---
                                        if (current.Type == BlockType.CHRISTMAS_TREE)
                                        {
                                            Vector3i topPos = placePos + new Vector3i(0, 1, 0);
                                            BlockType above = world.GetBlock(new Vector3(topPos.X, topPos.Y, topPos.Z));
                                            bool canPlaceTop = (above == BlockType.AIR || above == BlockType.WATER || !BlocksManager.GetBlock(above).IsSolid);

                                            if (canPlaceTop)
                                            {
                                                world.SetBlock(placePos.X, placePos.Y, placePos.Z, current.Type, 0);
                                                world.SetBlock(topPos.X, topPos.Y, topPos.Z, current.Type, 1);
                                                audio.PlayPlaceSound(current.Type, new Vector3(placePos.X, placePos.Y, placePos.Z));
                                                inventory.ConsumeItem(selectedHotbarSlot, 1);
                                            }
                                        }
                                        else
                                        {
                                            // ОБЫЧНАЯ УСТАНОВКА (1 БЛОК)
                                            world.SetBlock(placePos.X, placePos.Y, placePos.Z, current.Type);
                                            audio.PlayPlaceSound(current.Type, new Vector3(placePos.X, placePos.Y, placePos.Z));
                                            inventory.ConsumeItem(selectedHotbarSlot, 1);
                                        }
                                    }
                                }
                            }
                        }
                    }

                    break;

                case GameState.WorkbenchOpen:
                    HandleInventoryInput();
                    if (KeyboardState.IsKeyPressed(Keys.E) || KeyboardState.IsKeyPressed(Keys.Escape))
                    {
                        // Выкинуть предметы из крафт сетки в инвентарь или на пол (пока просто в инвентарь)
                        for (int i = 0; i < 9; i++)
                        {
                            if (inventory.CraftingGrid[i] != null)
                            {
                                inventory.AddItem(inventory.CraftingGrid[i].Type, inventory.CraftingGrid[i].Count);
                                inventory.CraftingGrid[i] = null;

                            }
                        }
                        inventory.CraftResult = null;

                        // Вернуть курсор
                        if (inventory.DragStack != null)
                        {
                            inventory.AddItem(inventory.DragStack.Type, inventory.DragStack.Count);
                            inventory.DragStack = null;
                        }
                        CurrentState = GameState.Playing;
                        CursorState = CursorState.Grabbed;
                        camera.ResetMouse();
                    }
                    if (inventory.DragStack != null)
                    {
                        uiRenderer.RenderDraggedItem(inventory.DragStack, MouseState.Position.X, MouseState.Position.Y, textRenderer, globalTextureArray);
                    }
                    break;

                case GameState.Dead:
                    // Camera updates in Dead mode (Orbiting)
                    camera.Update(KeyboardState, MouseState, args, world, true);
                    break;

                case GameState.InventoryOpen:
                    if (KeyboardState.IsKeyPressed(Keys.E) || KeyboardState.IsKeyPressed(Keys.Escape))
                    {
                        if (inventory.DragStack != null)
                        {
                            inventory.AddItem(inventory.DragStack.Type, inventory.DragStack.Count);
                            inventory.DragStack = null;
                        }
                        CurrentState = GameState.Playing;
                        CursorState = CursorState.Grabbed;
                        camera.ResetMouse();
                    }
                    // Render dragged item on top
                    if (inventory.DragStack != null)
                    {
                        uiRenderer.RenderDraggedItem(inventory.DragStack, MouseState.Position.X, MouseState.Position.Y, textRenderer, globalTextureArray);
                    }
                    break;


                case GameState.Paused:
                    if (KeyboardState.IsKeyPressed(Keys.Escape))
                    {
                        CurrentState = GameState.Playing;
                        CursorState = CursorState.Grabbed;
                        camera.ResetMouse();
                    }
                    break;
            }

            frameTimer.Stop(); // СТОП ТАЙМЕРА ЛОГИКИ
            totalUpdateTimeMs += frameTimer.Elapsed.TotalMilliseconds;
        }
        private void ApplyDamage(float dmg)
        {
            if (playerHealth <= 0) return;

            playerHealth -= dmg;
            camera.TriggerDamageEffect();

            if (playerHealth <= 0)
            {
                playerHealth = 0;
                CurrentState = GameState.Dead;
                CursorState = CursorState.Normal;
            }
        }
        private void HandleInventoryInput()
        {
            float scale = 3.0f;
            float slotSize = 18 * scale;

            bool isWorkbench = (CurrentState == GameState.WorkbenchOpen);
            int craftW = isWorkbench ? 3 : 2;
            int craftSize = craftW * craftW;

            float panelW = 176 * scale;
            float panelH = 166 * scale;
            float panelX = (ClientSize.X - panelW) / 2;
            float panelY = (ClientSize.Y - panelH) / 2;

            // 1. Координаты Инвентаря
            float gridStartX = panelX + (7 * scale);
            float gridStartY = panelY + (83 * scale);
            float hbY = panelY + (141 * scale);

            // 2. Координаты Крафта (СОВПАДАЮТ С UIRenderer)
            float craftX, craftY;

            if (isWorkbench)
            {
                // Для верстака (3x3)
                craftX = panelX + (30 * scale);
                craftY = panelY + (16 * scale);
            }
            else
            {
                // Для инвентаря (2x2) - СДВИНУЛ ВЛЕВО (30 вместо 98)
                craftX = panelX + (30 * scale);
                craftY = panelY + (18 * scale);
            }

            // 3. Координаты Результата
            // Если это верстак, стрелка чуть дальше, если инвентарь - ближе
            float arrowXOffset = (isWorkbench) ? (3 * slotSize) + (10 * scale) : (2.5f * slotSize);
            float arrowX = craftX + arrowXOffset;

            float resX = arrowX + (25 * scale);

            // Подгонка высоты
            float resY;
            if (isWorkbench) resY = craftY + (1.0f * slotSize) - (2 * scale);
            else resY = craftY + (0.5f * slotSize) + (2 * scale); // +2 scale matching the render tweak

            // --- ХИТ ТЕСТ (КЛИКИ) ---
            Vector2 m = MouseState.Position;
            int hoveredType = -1; // 0=Inv, 1=Craft, 2=Result
            int hoveredIndex = -1;

            // Inv Main
            for (int i = 9; i < 36; i++)
            {
                int r = (i - 9) / 9; int c = (i - 9) % 9;
                float sx = gridStartX + c * slotSize;
                float sy = gridStartY + r * slotSize;
                if (m.X >= sx && m.X < sx + slotSize && m.Y >= sy && m.Y < sy + slotSize) { hoveredType = 0; hoveredIndex = i; }
            }
            // Inv Hotbar
            for (int i = 0; i < 9; i++)
            {
                float sx = gridStartX + i * slotSize;
                float sy = hbY;
                if (m.X >= sx && m.X < sx + slotSize && m.Y >= sy && m.Y < sy + slotSize) { hoveredType = 0; hoveredIndex = i; }
            }

            // Craft Grid
            for (int y = 0; y < craftW; y++)
            {
                for (int x = 0; x < craftW; x++)
                {
                    int idx = y * craftW + x;
                    float sx = craftX + x * slotSize;
                    float sy = craftY + y * slotSize;
                    if (m.X >= sx && m.X < sx + slotSize && m.Y >= sy && m.Y < sy + slotSize) { hoveredType = 1; hoveredIndex = idx; }
                }
            }

            // Result Slot
            if (m.X >= resX && m.X < resX + slotSize && m.Y >= resY && m.Y < resY + slotSize) { hoveredType = 2; hoveredIndex = 0; }

            // --- ЛОГИКА (Нажатия) ---
            bool leftClick = MouseState.IsButtonPressed(MouseButton.Left);
            bool rightClick = MouseState.IsButtonPressed(MouseButton.Right);

            if (leftClick || rightClick)
            {
                if (hoveredType == 0) // Inventory
                {
                    audio.PlayClick(); // ЗВУК ТУТ
                    ProcessSlotClick(inventory.Slots, hoveredIndex, leftClick, rightClick);
                }
                else if (hoveredType == 1) // Craft Grid
                {
                    audio.PlayClick(); // ЗВУК ТУТ
                    ProcessSlotClick(inventory.CraftingGrid, hoveredIndex, leftClick, rightClick);
                    inventory.CraftResult = CraftingSystem.CheckRecipe(inventory.CraftingGrid, craftW);
                }
                else if (hoveredType == 2 && inventory.CraftResult != null) // Result
                {
                    if (leftClick || rightClick)
                    {
                        audio.PlayClick(); // ЗВУК ТУТ

                        if (inventory.DragStack == null ||
                           (inventory.DragStack.Type == inventory.CraftResult.Type &&
                            inventory.DragStack.Count + inventory.CraftResult.Count <= ItemStack.GetMaxStack(inventory.CraftResult.Type)))
                        {
                            if (inventory.DragStack == null)
                                inventory.DragStack = new ItemStack(inventory.CraftResult.Type, inventory.CraftResult.Count);
                            else
                                inventory.DragStack.Count += inventory.CraftResult.Count;

                            for (int i = 0; i < craftSize; i++)
                            {
                                if (inventory.CraftingGrid[i] != null)
                                {
                                    inventory.CraftingGrid[i].Count--;
                                    if (inventory.CraftingGrid[i].Count <= 0) inventory.CraftingGrid[i] = null;
                                }
                            }

                            inventory.CraftResult = CraftingSystem.CheckRecipe(inventory.CraftingGrid, craftW);
                            audio.PlayPlaceSound(inventory.DragStack.Type, camera.position);
                        }
                    }
                }
            }

            this.lastHoverType = hoveredType;
            this.lastHoverIdx = hoveredIndex;
        }


        private int lastHoverType = -1;
        private int lastHoverIdx = -1;

        private void ProcessSlotClick(ItemStack[] array, int idx, bool isLeft, bool isRight)
        {
            if (idx < 0 || idx >= array.Length) return;
            ItemStack slot = array[idx];
            ItemStack hand = inventory.DragStack;

            if (isLeft)
            {
                // ЛКМ: Свап / Взять / Положить всё
                if (hand == null && slot != null)
                {
                    inventory.DragStack = slot;
                    array[idx] = null;
                }
                else if (hand != null && slot == null)
                {
                    array[idx] = hand;
                    inventory.DragStack = null;
                }
                else if (hand != null && slot != null)
                {
                    if (hand.Type == slot.Type)
                    {
                        int space = ItemStack.GetMaxStack(slot.Type) - slot.Count;
                        int toAdd = Math.Min(space, hand.Count);
                        slot.Count += toAdd;
                        hand.Count -= toAdd;
                        if (hand.Count <= 0) inventory.DragStack = null;
                    }
                    else
                    {
                        // Swap
                        array[idx] = hand;
                        inventory.DragStack = slot;
                    }
                }
            }
            else if (isRight)
            {
                // ПКМ
                if (hand == null && slot != null)
                {
                    // Взять половину
                    int take = (int)Math.Ceiling(slot.Count / 2.0);
                    inventory.DragStack = new ItemStack(slot.Type, take);
                    slot.Count -= take;
                    if (slot.Count <= 0) array[idx] = null;
                }
                else if (hand != null)
                {
                    // Положить ОДИН
                    if (slot == null)
                    {
                        array[idx] = new ItemStack(hand.Type, 1);
                        hand.Count--;
                        if (hand.Count <= 0) inventory.DragStack = null;
                    }
                    else if (slot.Type == hand.Type && slot.Count < ItemStack.GetMaxStack(slot.Type))
                    {
                        slot.Count++;
                        hand.Count--;
                        if (hand.Count <= 0) inventory.DragStack = null;
                    }
                }
            }
        }

        private void UpdateLoading()
        {
            if (world.GenerateSpawnArea(6))
            {
                PlayerData loadedData = SaveManager.LoadPlayer(currentWorldFolder, "Player");

                if (loadedData != null && loadedData.Y > -50)
                {
                    // Pass burning state
                    loadedData.ApplyToGame(camera, inventory, out isBurning, out burnTimer);
                    playerHealth = loadedData.Health;

                    camera.ResetFallState();

                    if (playerHealth <= 0)
                    {
                        playerHealth = 0;
                        camera.SetDeathState(camera.position);
                        CurrentState = GameState.Dead;
                        CursorState = CursorState.Normal;
                        return;
                    }
                }
                else
                {
                    int sX = 0;
                    int sZ = 0;
                    for (int y = 120; y > 0; y--)
                    {
                        BlockType b = world.GetBlock(new Vector3(sX, y, sZ));
                        if (b != BlockType.AIR && b != BlockType.WATER && b != BlockType.LEAVES && b != BlockType.LOG)
                        {
                            BlockType up1 = world.GetBlock(new Vector3(sX, y + 1, sZ));
                            BlockType up2 = world.GetBlock(new Vector3(sX, y + 2, sZ));

                            if (up1 != BlockType.LOG && up2 != BlockType.LOG)
                            {
                                camera.position = new Vector3(sX + 0.5f, y + 2, sZ + 0.5f);
                                break;
                            }
                        }
                    }

                    camera.ResetFallState();
                    playerHealth = 20.0f;
                    isBurning = false;
                    burnTimer = 0;

                    // Save initial
                    PlayerData newData = new PlayerData();
                    newData.SetFromGame(camera, inventory, false, 0);
                    newData.Health = playerHealth;
                    SaveManager.SavePlayer(currentWorldFolder, "Player", newData);
                }


                world.BuildAllMeshes();
                isGameLoaded = true;
                CurrentState = GameState.Playing;
                CursorState = CursorState.Grabbed;

                if (selectedWorldIndex >= 0 && selectedWorldIndex < savedWorlds.Count)
                {
                    SaveManager.UpdateWorldData(currentWorldFolder, savedWorlds[selectedWorldIndex].Name, currentSeed, worldTime.CurrentTime);
                }
            }
        }

        private void GameTick()
        {
            tickCounter++;
            totalTicks++;

            // Мир обновляется в игре И в инвентаре/верстаке (не пауза)
            if ((CurrentState == GameState.Playing || CurrentState == GameState.InventoryOpen || CurrentState == GameState.WorkbenchOpen) && world != null)
            {
                world.TickRandomBlocks((float)TIME_PER_TICK);
                world.TickLiquids((float)TIME_PER_TICK, particleEmitter);
                // Передаем камеру и аудио!
                world.UpdateEntities((float)TIME_PER_TICK, camera, inventory, audio);
            }
        }

        private void RenderVersionWatermark()
        {
            uiRenderer.Prepare();

            textRenderer.UpdateText(GAME_VERSION);
            float scale = 0.35f;

            // Расчет ширины
            float charWidth = 22.0f * scale;
            float totalWidth = GAME_VERSION.Length * charWidth;

            // Авто-позиционирование: 
            // X = Ширина экрана - Ширина текста - Отступ
            // Y = Высота экрана - Высота текста - Отступ
            float x = Size.X - totalWidth - 15;
            float y = Size.Y - (30 * scale) - 15;

            textRenderer.Render(x, y, scale, uiRenderer.GetProjection());
        }

        protected override void OnRenderFrame(FrameEventArgs args)
        {
            renderTimer.Restart(); // СТАРТ ТАЙМЕРА РЕНДЕРА
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

            switch (CurrentState)
            {
                case GameState.MainMenu:
                    RenderMainMenu();
                    break;
                case GameState.LicenseMenu:
                    RenderLicenseMenu();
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
                case GameState.UIRedactor:
                    uiEditor.UpdateAndRender(uiRenderer, textRenderer, globalTextureArray, Size.X, Size.Y, (float)args.Time);
                    break;
                case GameState.Playing:
                case GameState.InventoryOpen:
                case GameState.WorkbenchOpen:
                case GameState.Paused:
                case GameState.Dead:
                case GameState.DevMenu:
                case GameState.TomolkaOpen: // Added Tomolka state here to keep the world rendering
                    RenderGame();
                    if (CurrentState == GameState.Paused) RenderPauseMenu();
                    if (CurrentState == GameState.Dead) RenderDeathScreen();
                    if (CurrentState == GameState.DevMenu) devMenu.Render(uiRenderer, textRenderer, globalTextureArray, Size.X, Size.Y);
                    if (CurrentState == GameState.TomolkaOpen) RenderTomolkaMenu(); // Draw Tomolka UI over the game

                    // --- F3 DEBUG INFO ---
                    if (showDebugInfo)
                    {
                        string debugText = $"FPS: {fps} | TPS: {tps} | Ticks: {totalTicks}\n" +
                                           $"XYZ: {camera.position.X:0.0} / {camera.position.Y:0.0} / {camera.position.Z:0.0}";

                        // Получаем ширину (теперь она с запасом +50px)
                        float rawWidth = textRenderer.UpdateText(debugText);

                        float textScale = 0.5f;

                        // Считаем итоговую ширину на экране
                        float finalWidth = rawWidth * textScale;

                        // Позиция X: Ширина экрана - Ширина текста - Отступ(15)
                        float xPos = Size.X - finalWidth - 15;

                        textRenderer.Render(xPos, 10, textScale, uiRenderer.GetProjection());
                    }
                    break;
            }

            // --- ВЕРСИЯ ИГРЫ ---
            RenderVersionWatermark();

            // --- ОТРИСОВКА ГРАФИКА F7 ---
            if (showFrameGraph)
            {
                RenderFrameGraph();
            }

            renderTimer.Stop();
            double renderMs = renderTimer.Elapsed.TotalMilliseconds;
            totalRenderTimeMs += renderMs;

            // Сохраняем в кольцевой буфер для F7
            historyUpdate[historyIndex] = (float)frameTimer.Elapsed.TotalMilliseconds;
            historyRender[historyIndex] = (float)renderMs;
            historyIndex++;
            if (historyIndex >= GRAPH_SIZE) historyIndex = 0;

            // Отрисовка уведомлений поверх ВСЕГО
            notifSystem.UpdateAndRender((float)args.Time, uiRenderer, textRenderer, Size.X);
            Context.SwapBuffers();
        }
        private void RenderGame()
        {
            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace);

            Vector3 eyePos = camera.GetEyePosition();
            bool isUnderwater = world != null && world.IsWater(eyePos.X, eyePos.Y, eyePos.Z);
            Vector3 finalFogColor = isUnderwater ? new Vector3(0, 0.1f, 0.4f) : worldTime.SkyColor;

            // Red tint if burning
            if (isBurning) finalFogColor = Vector3.Lerp(finalFogColor, new Vector3(0.6f, 0.1f, 0.0f), 0.5f);

            GL.ClearColor(finalFogColor.X, finalFogColor.Y, finalFogColor.Z, 1.0f);

            if (!isUnderwater && world != null)
            {
                skyRenderer.Render(camera, worldTime);
            }

            shader.Bind();
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "time"), (float)TimeSinceStart());
            GL.Uniform3(GL.GetUniformLocation(shader.ID, "fogColor"), finalFogColor);
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "fogDensity"), isUnderwater ? 0.15f : 0.007f);

            Vector3 globalLight = isUnderwater ? worldTime.GlobalLight * 0.6f : worldTime.GlobalLight;

            float cloudShadowFactor = Math.Clamp((cloudRenderer.CurrentCloudiness - 0.3f) * 1.0f, 0.0f, 0.20f);
            globalLight *= (1.0f - cloudShadowFactor);


            // Dim light if burning to make fire look brighter
            if (isBurning) globalLight *= 0.8f;
            GL.Uniform3(GL.GetUniformLocation(shader.ID, "globalLight"), globalLight);
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "eyeAdaptation"), eyeAdaptation);


            // Add RED overlay intensity if burning
            float flash = camera.DamageFlash;
            if (isBurning) flash = Math.Max(flash, 0.3f + (MathF.Sin((float)TimeSinceStart() * 10) * 0.1f));

            GL.Uniform4(GL.GetUniformLocation(shader.ID, "overlayColor"), new Vector4(1, 0, 0, flash));
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "isCrack"), 0);

            Matrix4 model = Matrix4.Identity;
            Matrix4 view = camera.GetViewMatrix();
            Matrix4 projection = camera.GetProjectionMatrix();

            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref view);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref projection);
            // тут удалено 4 строки хз зач


            if (world != null)
            {
                Matrix4 viewProj = view * projection;

                GL.Disable(EnableCap.Blend);

                // Enable SSBO mode for solid chunks
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "useSSBO"), 1);
                world.RenderSolid(shader, viewProj, camera.position, globalTextureArray);

                GL.Enable(EnableCap.Blend);

                // Disable SSBO mode for entities
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "useSSBO"), 0);
                world.RenderEntities(shader, globalTextureArray);

                Matrix4 modelReset = Matrix4.Identity;
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref modelReset);

                // Enable SSBO mode for transparent chunks
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "useSSBO"), 1);
                world.RenderTransparent(shader, viewProj, camera.position, globalTextureArray);
                // Рендер частиц (после воды, чтобы они не перекрывались)
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "useSSBO"), 0);
                particleEmitter.UpdateAndRender((float)UpdateTime, world, camera, globalLight);

                // Disable SSBO mode for clouds, outlines and everything else
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "useSSBO"), 0);

                // 1. Включаем специальный шейдер для облаков
                cloudShader.Bind();

                // 2. Передаем ему настройки тумана И ГЛОБАЛЬНЫЙ СВЕТ
                GL.Uniform3(GL.GetUniformLocation(cloudShader.ID, "fogColor"), finalFogColor);
                GL.Uniform1(GL.GetUniformLocation(cloudShader.ID, "fogDensity"), isUnderwater ? 0.15f : 0.007f);
                GL.Uniform3(GL.GetUniformLocation(cloudShader.ID, "globalLight"), globalLight); // <-- ФИКС СВЕТА

                // 3. Рендерим облака
                cloudRenderer.Render(cloudShader, camera);

                // 4. ОЧЕНЬ ВАЖНО: Включаем основной шейдер обратно! 
                // Иначе обводка блоков и рука в инвентаре сломаются.
                shader.Bind();

                RaycastResult hit = Physics.Raycast(camera.GetEyePosition(), camera.Front, 5.0f, world);
                if (hit.Hit)
                {
                    RenderSelectionOutline(hit.BlockPos);
                }
            }

            if (isBreaking && crackInit)
            {
                BlockType targetType = world.GetBlock(new Vector3(breakingTarget.X, breakingTarget.Y, breakingTarget.Z));
                float hardness = BlocksManager.GetBlock(targetType).Hardness;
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
            // Рисуем 3D облака ТОЛЬКО если CloudMode == 2
            if (Settings.CloudMode == 2)
            {
                cloudShader.Bind();
                GL.Uniform3(GL.GetUniformLocation(cloudShader.ID, "fogColor"), finalFogColor);
                GL.Uniform1(GL.GetUniformLocation(cloudShader.ID, "fogDensity"), isUnderwater ? 0.15f : 0.007f);
                GL.Uniform3(GL.GetUniformLocation(cloudShader.ID, "globalLight"), globalLight); // <-- ФИКС СВЕТА
                cloudRenderer.Render(cloudShader, camera);
            }

            shader.Bind();

            // Рендер руки
            ItemStack held = inventory.GetStack(selectedHotbarSlot);
            if (held != null && CurrentState == GameState.Playing)
            {
                GL.Clear(ClearBufferMask.DepthBufferBit); // Очищаем глубину, чтобы рука была поверх мира

                Matrix4 handProj = Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(60), Size.X / (float)Size.Y, 0.1f, 100f);
                Matrix4 handView = Matrix4.LookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY);

                float swingAngle = MathF.Sin(handSwing * MathF.PI) * 0.8f;
                Matrix4 handModel;

                // Получаем блок
                Block b = BlocksManager.GetBlock(held.Type);
                bool isItem = b.IsItem;
                bool isPlant = b.IsPlant; // ТЕПЕРЬ ЮЗАЕМ ПРОВЕРКУ НА РАСТЕНИЕ

                if (isItem)
                {
                    // ПРЕДМЕТ (ПЛОСКИЙ)
                    // Используем уникальные настройки блока для наклона и размера
                    handModel = Matrix4.CreateScale(b.HandScale) *
                                Matrix4.CreateRotationY(MathHelper.DegreesToRadians(180)) *
                                Matrix4.CreateRotationZ(MathHelper.DegreesToRadians(b.HandRotationZ) + swingAngle) *
                                Matrix4.CreateTranslation(0.6f, -0.6f + (swingAngle * 0.2f), -1.2f - (swingAngle * 0.4f));
                }
                else if (isPlant)
                {
                    // РАСТЕНИЕ
                    handModel = Matrix4.CreateScale(0.85f * b.HandScale) *
                               Matrix4.CreateRotationY(MathHelper.DegreesToRadians(180)) *
                               Matrix4.CreateTranslation(0.5f, -0.5f + (swingAngle * 0.2f), -1.0f - (swingAngle * 0.4f));
                }
                else
                {
                    // БЛОК
                    handModel = Matrix4.CreateRotationZ(swingAngle) *
                                Matrix4.CreateRotationY(MathHelper.DegreesToRadians(45)) *
                                Matrix4.CreateRotationX(MathHelper.DegreesToRadians(10)) *
                                Matrix4.CreateTranslation(0.5f - (swingAngle * 0.4f), -0.6f + (swingAngle * 0.2f), -1.0f - (swingAngle * 0.4f));
                }

                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref handProj);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref handView);

                handItemEntity.SetType(held.Type);
                handItemEntity.RenderWithModel(shader, handModel, globalTextureArray);
            }



            uiRenderer.Prepare();
            if (CurrentState == GameState.Playing)
            {
                uiRenderer.RenderCrosshair(ClientSize.X, ClientSize.Y);
                uiRenderer.RenderHearts(playerHealth, 20, ClientSize.X, ClientSize.Y);


                // --- FIRE OVERLAY ---
                if (isBurning)
                {
                    // Retrieve fire layer
                    int layer = 0;
                    if (TextureData.BlockLayerIndices.ContainsKey(BlockType.FIRE))
                        layer = TextureData.BlockLayerIndices[BlockType.FIRE][Faces.FRONT];
                    // Full Quad with vec3 UVs
                    float[] fVerts = {
                    0, Size.Y - 300,  0.0f, 0.0f, layer,
                    Size.X, Size.Y - 300, 1.0f, 0.0f, layer,
                    Size.X, Size.Y,       1.0f, 1.0f, layer,
                    0, Size.Y,            0.0f, 1.0f, layer
                };

                    // Use the Array Render method
                    uiRenderer.RenderQuadCustomVertsArray(fVerts, globalTextureArray, new Vector3(1f, 0.8f, 0.8f), 0.9f);
                }

                if (held != null)
                {
                    RenderItemInfoPanel(held);
                }
            }

            // Pass TextureArray to Inventory
            if (CurrentState == GameState.InventoryOpen)
            {
                // Рисуем инвентарь с крафтом 2x2
                uiRenderer.RenderInventory(inventory, selectedHotbarSlot, true, textRenderer, ClientSize.X, ClientSize.Y, globalTextureArray, lastHoverType, lastHoverIdx);
            }
            else if (CurrentState == GameState.WorkbenchOpen)
            {
                // Рисуем верстак 3x3
                uiRenderer.RenderWorkbench(inventory, textRenderer, ClientSize.X, ClientSize.Y, globalTextureArray, lastHoverType, lastHoverIdx);
            }
            else if (CurrentState == GameState.Playing)
            {
                // Просто играем: Рисуем только хотбар
                uiRenderer.RenderInventory(inventory, selectedHotbarSlot, false, textRenderer, ClientSize.X, ClientSize.Y, globalTextureArray, -1, -1);

                if (inventory.DragStack != null)
                {
                    uiRenderer.RenderDraggedItem(inventory.DragStack, MouseState.Position.X, MouseState.Position.Y, textRenderer, globalTextureArray);
                }
            }
            // ============================================================

            GL.BindVertexArray(0);
        }

        private void RenderSelectionOutline(Vector3i pos)
        {
            BlockType type = world.GetBlock(new Vector3(pos.X, pos.Y, pos.Z));
            byte data = world.GetBlockData(pos);
            var boxes = EarthBound.World.Blocks.BlocksManager.GetBlock(type).GetBoundingBoxes(data);

            if (type == BlockType.SNOW_LAYER)
            {
                int layers = (data & 7) + 1;
                boxes.Clear();
                boxes.Add(new AABB(new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f + (layers * 0.125f), 0.5f)));
            }

            if (boxes.Count == 0) return;

            List<Vector3> verts = new List<Vector3>();
            float expand = 0.002f;

            foreach (var box in boxes)
            {
                float x1 = pos.X + box.Min.X - expand;
                float y1 = pos.Y + box.Min.Y - expand;
                float z1 = pos.Z + box.Min.Z - expand;
                float x2 = pos.X + box.Max.X + expand;
                float y2 = pos.Y + box.Max.Y + expand;
                float z2 = pos.Z + box.Max.Z + expand;

                // Линии каркаса
                Vector3 p1 = new Vector3(x1, y1, z1); Vector3 p2 = new Vector3(x2, y1, z1);
                Vector3 p3 = new Vector3(x2, y1, z2); Vector3 p4 = new Vector3(x1, y1, z2);
                Vector3 p5 = new Vector3(x1, y2, z1); Vector3 p6 = new Vector3(x2, y2, z1);
                Vector3 p7 = new Vector3(x2, y2, z2); Vector3 p8 = new Vector3(x1, y2, z2);

                verts.AddRange(new[] { p1, p2, p2, p3, p3, p4, p4, p1 }); // Низ
                verts.AddRange(new[] { p5, p6, p6, p7, p7, p8, p8, p5 }); // Верх
                verts.AddRange(new[] { p1, p5, p2, p6, p3, p7, p4, p8 }); // Стойки
            }

            shader.Bind();
            GL.Uniform4(GL.GetUniformLocation(shader.ID, "overlayColor"), new Vector4(0, 0, 0, 1));

            outlineVAO.Bind();
            GL.BindBuffer(BufferTarget.ArrayBuffer, outlineVBO.ID);
            GL.BufferData(BufferTarget.ArrayBuffer, verts.Count * Vector3.SizeInBytes, verts.ToArray(), BufferUsageHint.StreamDraw);

            Matrix4 model = Matrix4.Identity;
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);

            GL.LineWidth(2.5f);
            GL.DrawArrays(PrimitiveType.Lines, 0, verts.Count);
            GL.LineWidth(1.0f);

            outlineVAO.Unbind();
            GL.Uniform4(GL.GetUniformLocation(shader.ID, "overlayColor"), Vector4.Zero);
        }

        private bool DrawButton(string text, float x, float y, float w, float h)
        {
            Vector2 m = MouseState.Position;
            bool hover = m.X >= x && m.X <= x + w && m.Y >= y && m.Y <= y + h;

            uiRenderer.DrawButton(x, y, w, h, hover);
            textRenderer.UpdateText(text);

            float tw = text.Length * 14f;
            textRenderer.Render(x + (w / 2) - (tw / 2), y + (h / 2) - 12, 0.5f, uiRenderer.GetProjection());

            if (hover && MouseState.IsButtonPressed(MouseButton.Left))
            {
                audio.PlayClick();
                return true;
            }
            return false;
        }

        private void RenderMainMenu()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground(Size.X, Size.Y);

            // Заголовок
            string title = "EARTHBOUND";
            // Учитываем масштаб 1.5 при расчете ширины!
            float rawW = textRenderer.UpdateText(title);
            float realW = rawW * 1.5f;
            textRenderer.Render((Size.X - realW) / 2, 100, 1.5f, uiRenderer.GetProjection());

            float cx = (Size.X - 400) / 2;
            float startY = Size.Y / 2 - 50;

            if (DrawButton("PLAY", cx, startY, 400, 50))
            {
                CurrentState = GameState.WorldSelect;
                savedWorlds = SaveManager.GetWorlds();
                selectedWorldIndex = -1;
            }
            if (DrawButton("SETTINGS", cx, startY + 60, 400, 50))
            {
                previousState = GameState.MainMenu;
                CurrentState = GameState.Settings;
            }
            if (DrawButton("EXIT", cx, startY + 120, 400, 50))
            {
                Close();
            }
            if (Settings.DevModeEnabled)
            {
                if (DrawButton("UI REDACTOR", cx, startY + 180, 400, 50))
                {
                    CurrentState = GameState.UIRedactor;
                    CursorState = CursorState.Normal;
                }
            }


            // --- КНОПКА ЛИЦЕНЗИЙ ---
            float docSize = 50;
            // СДВИНУЛ ЛЕВЕЕ: Было -20, стало -60
            float docX = Size.X - docSize - 60;
            float docY = 20;

            bool hoverDoc = MouseState.Position.X >= docX && MouseState.Position.X <= docX + docSize &&
                            MouseState.Position.Y >= docY && MouseState.Position.Y <= docY + docSize;

            uiRenderer.DrawButton(docX, docY, docSize, docSize, hoverDoc);

            float iconPad = 10;
            float iconSize = docSize - (iconPad * 2);
            float ix = docX + iconPad;
            float iy = docY + iconPad;

            uiRenderer.RenderQuadCustomVerts(
                new float[] {
                    ix,            iy,             0, 1, 0,
                    ix + iconSize, iy,             1, 1, 0,
                    ix + iconSize, iy + iconSize,  1, 0, 0,
                    ix,            iy + iconSize,  0, 0, 0
                },
                texBtnDocument, Vector3.One, 1.0f);

            if (hoverDoc && MouseState.IsButtonPressed(MouseButton.Left))
            {
                LoadLicenses();
                CurrentState = GameState.LicenseMenu;
            }
        }

        private void RenderSettings()
        {
            uiRenderer.Prepare();
            if (previousState == GameState.MainMenu) uiRenderer.DrawTiledBackground(Size.X, Size.Y);
            else uiRenderer.DrawRect(0, 0, Size.X, Size.Y, new Vector3(0), 0.7f);

            // Размеры и координаты главного контейнера
            float padding = 50f;
            float leftPanelW = 250f;
            float panelH = Size.Y - padding * 2;
            float rightPanelW = Size.X - leftPanelW - padding * 3;
            float rightPanelX = padding * 2 + leftPanelW;

            // --- ОТРИСОВКА ЛЕВОЙ ПАНЕЛИ (ТАБЫ) ---
            uiRenderer.DrawRect(padding, padding, leftPanelW, panelH, new Vector3(0.15f), 0.9f); // Фон

            textRenderer.UpdateText("SETTINGS");
            textRenderer.Render(padding + 20, padding + 20, 0.8f, uiRenderer.GetProjection());

            float tabY = padding + 100;
            if (DrawTabButton("Graphics", padding + 10, tabY, leftPanelW - 20, 50, activeSettingsTab == 0)) activeSettingsTab = 0;
            if (DrawTabButton("Audio", padding + 10, tabY + 60, leftPanelW - 20, 50, activeSettingsTab == 1)) activeSettingsTab = 1;

            // Кнопка BACK в самом низу левой панели
            if (DrawButton("Back", padding + 10, padding + panelH - 60, leftPanelW - 20, 50))
            {
                Settings.Save();
                CurrentState = previousState;
            }

            // --- ОТРИСОВКА ПРАВОЙ ПАНЕЛИ (КОНТЕНТ) ---
            uiRenderer.DrawRect(rightPanelX, padding, rightPanelW, panelH, new Vector3(0.1f), 0.9f);

            // Начинка в зависимости от таба
            if (activeSettingsTab == 0) // GRAPHICS
            {
                float itemY = padding + 10;

                DrawSettingBox("Render Distance", $"View distance: {Settings.RenderDistance} chunks.\nHigher values drop FPS.", rightPanelX + 30, itemY, rightPanelW - 60, 80);
                DrawSettingSlider(Settings.RenderDistance, Settings.MinRenderDistance, Settings.MaxRenderDistance, rightPanelX + rightPanelW - 250, itemY + 15, true, (v) => Settings.RenderDistance = (int)v);

                itemY += 100; // УВЕЛИЧЕН ОТСТУП
                DrawSettingBox("UI Sensitivity", $"Mouse look speed: {Settings.Sensitivity:0.0}", rightPanelX + 30, itemY, rightPanelW - 60, 80);
                DrawSettingSlider(Settings.Sensitivity, 0.1f, 2.0f, rightPanelX + rightPanelW - 250, itemY + 15, false, (v) => Settings.Sensitivity = v);

                itemY += 100; // УВЕЛИЧЕН ОТСТУП
                DrawSettingBox("Clouds Mode", "3D - Volumetric Voxel Clouds\n2D - Flat image (dont use pls)\nOff - No clouds", rightPanelX + 30, itemY, rightPanelW - 60, 140);

                float cbX = rightPanelX + 50;
                float cbY = itemY + 95;
                if (DrawSettingCheckbox("3D Clouds", cbX, cbY, Settings.CloudMode == 2)) Settings.CloudMode = 2;
                if (DrawSettingCheckbox("2D Clouds", cbX + 180, cbY, Settings.CloudMode == 1)) Settings.CloudMode = 1;
                if (DrawSettingCheckbox("Off", cbX + 360, cbY, Settings.CloudMode == 0)) Settings.CloudMode = 0;
            }
            else if (activeSettingsTab == 1) // AUDIO
            {
                float itemY = padding + 10;

                DrawSettingBox("Music Volume", $"Current: {(int)(Settings.MusicVolume * 100)}%", rightPanelX + 30, itemY, rightPanelW - 60, 80);
                DrawSettingSlider(Settings.MusicVolume, 0.0f, 1.0f, rightPanelX + rightPanelW - 250, itemY + 15, false, (v) => Settings.MusicVolume = v);

                itemY += 100; // УВЕЛИЧЕН ОТСТУП
                DrawSettingBox("SFX Volume", $"Current: {(int)(Settings.SoundVolume * 100)}%", rightPanelX + 30, itemY, rightPanelW - 60, 80);
                DrawSettingSlider(Settings.SoundVolume, 0.0f, 1.0f, rightPanelX + rightPanelW - 250, itemY + 15, false, (v) => Settings.SoundVolume = v);
            }
        }

        // Хелпер для кнопки таба (меняет цвет если активна)
        private bool DrawTabButton(string text, float x, float y, float w, float h, bool isActive)
        {
            Vector2 m = MouseState.Position;
            bool hover = m.X >= x && m.X <= x + w && m.Y >= y && m.Y <= y + h;

            // Активная кнопка подсвечена белым
            Vector3 color = isActive ? new Vector3(0.8f) : (hover ? new Vector3(0.4f) : new Vector3(0.2f));
            uiRenderer.DrawRect(x, y, w, h, color, 1.0f);

            textRenderer.UpdateText(text);
            textRenderer.Render(x + 20, y + 15, 0.5f, uiRenderer.GetProjection());

            bool clicked = hover && MouseState.IsButtonPressed(MouseButton.Left);
            if (clicked) audio.PlayClick();
            return clicked;
        }

        // Хелпер для красивого блока с описанием
        private void DrawSettingBox(string title, string desc, float x, float y, float w, float h)
        {
            // Обводка
            uiRenderer.DrawRect(x - 2, y - 2, w + 4, h + 4, new Vector3(0.3f, 0.2f, 0.1f), 1.0f); // Коричневая обводка как в Paint
            // Внутрянка
            uiRenderer.DrawRect(x, y, w, h, new Vector3(0.15f), 1.0f);

            // Текст
            textRenderer.UpdateText(title);
            textRenderer.Render(x + 15, y + 15, 0.6f, uiRenderer.GetProjection());

            // Описание (построчно)
            string[] lines = desc.Split('\n');
            float textY = y + 45;
            foreach (var line in lines)
            {
                textRenderer.UpdateText(line);
                textRenderer.Render(x + 15, textY, 0.35f, uiRenderer.GetProjection());
                textY += 15;
            }
        }

        // Хелпер для чекбоксов
        private bool DrawSettingCheckbox(string label, float x, float y, bool isChecked)
        {
            float size = 30f;
            Vector2 m = MouseState.Position;
            bool hover = m.X >= x && m.X <= x + size + 100 && m.Y >= y && m.Y <= y + size;

            uiRenderer.RenderCheckbox(x, y, size, isChecked, hover);

            textRenderer.UpdateText(label);
            textRenderer.Render(x + size + 10, y + 5, 0.45f, uiRenderer.GetProjection());

            bool clicked = hover && MouseState.IsButtonPressed(MouseButton.Left);
            if (clicked) audio.PlayClick();
            return clicked;
        }

        // Обновленный слайдер, который рисуется без текста (текст теперь в боксе)
        private void DrawSettingSlider(float val, float min, float max, float x, float y, bool isInt, Action<float> setter)
        {
            float w = 200, h = 50;
            bool hover = MouseState.Position.X >= x - 10 && MouseState.Position.X <= x + w + 10 &&
                         MouseState.Position.Y >= y && MouseState.Position.Y <= y + h;

            if (MouseState.IsButtonDown(MouseButton.Left) && hover)
            {
                float t = (MouseState.Position.X - x) / w;
                t = Math.Clamp(t, 0f, 1f);
                float newVal = min + t * (max - min);
                if (isInt) newVal = MathF.Round(newVal);
                setter(newVal);
            }
            uiRenderer.RenderSlider(x, y, w, h, val, min, max, hover);
        }

        private void RenderWorldSelect()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground(Size.X, Size.Y);
            textRenderer.UpdateText("Select World");
            textRenderer.Render((Size.X / 2) - 150, 50, 1.0f, uiRenderer.GetProjection());

            float ly = 150;
            float lw = 600;
            float lx = (Size.X - lw) / 2;

            for (int i = 0; i < savedWorlds.Count; i++)
            {
                float y = ly + (i * 90);
                WorldMetadata w = savedWorlds[i];
                bool sel = (i == selectedWorldIndex);

                if (!worldIcons.ContainsKey(w.FolderName))
                {
                    // Исправленная загрузка
                    worldIcons[w.FolderName] = new Texture($"saves/{w.FolderName}/icon.png");
                }

                uiRenderer.DrawRect(lx, y, lw, 80, sel ? new Vector3(0.6f, 0.6f, 0.6f) : new Vector3(0.3f, 0.3f, 0.3f), 1.0f);

                // --- ИСПРАВЛЕНИЕ: 4 точки вместо 3 ---
                // Координаты: X, Y, U, V, Layer(0)
                float[] iconVerts = {
                    lx + 5,  y + 5,   0, 1, 0, // Top Left
                    lx + 75, y + 5,   1, 1, 0, // Top Right
                    lx + 75, y + 75,  1, 0, 0, // Bottom Right (ЭТОЙ НЕ БЫЛО)
                    lx + 5,  y + 75,  0, 0, 0  // Bottom Left
                };

                // Рисуем иконку
                uiRenderer.RenderQuadCustomVerts(iconVerts, worldIcons[w.FolderName], Vector3.One, 1f);



                // --- ФИКС ДЛИННОГО ИМЕНИ ---
                string displayName = w.Name;
                if (displayName.Length > 25)
                {
                    displayName = displayName.Substring(0, 25) + "...";
                }

                textRenderer.UpdateText($"{displayName}\n{w.LastPlayed}");
                textRenderer.Render(lx + 90, y + 20, 0.4f, uiRenderer.GetProjection());

                Vector2 m = MouseState.Position;

                if (m.X >= lx && m.X <= lx + lw && m.Y >= y && m.Y <= y + 80 && MouseState.IsButtonPressed(MouseButton.Left))
                {
                    if (selectedWorldIndex == i && (TimeSinceStart() - lastClickTime) < 0.5f) LoadWorld(i);
                    else { selectedWorldIndex = i; lastClickTime = TimeSinceStart(); }
                }
            }

            if (DrawButton("Create New", lx, Size.Y - 140, 200, 50))
            {
                CurrentState = GameState.CreateWorld;
                inputWorldName = "New World";
                inputSeed = "";
            }

            if (selectedWorldIndex >= 0)
            {
                if (DrawButton("Delete", lx + 220, Size.Y - 140, 150, 50))
                {
                    SaveManager.DeleteWorld(savedWorlds[selectedWorldIndex].FolderName);
                    savedWorlds = SaveManager.GetWorlds();
                    selectedWorldIndex = -1;
                }
                if (DrawButton("Play", lx + 390, Size.Y - 140, 210, 50))
                {
                    LoadWorld(selectedWorldIndex);
                }
            }
            if (DrawButton("Back", 20, 20, 100, 40)) CurrentState = GameState.MainMenu;
        }

        private void LoadWorld(int index)
        {
            selectedWorldIndex = index;
            var meta = savedWorlds[index];
            currentWorldFolder = meta.FolderName;
            currentSeed = meta.Seed;

            // СБРОС СОСТОЯНИЯ
            world = new WorldClass(currentWorldFolder, currentSeed);
            inventory = new InventorySystem(); // Очистить инвентарь от старого мира

            camera.position = new Vector3(0, 100, 0); // Сбросить позицию
            camera.velocity = Vector3.Zero;
            camera.smoothRotation = new Vector3(0, -90, 0);
            camera.rawRotation = new Vector3(0, -90, 0);

            isGameLoaded = false;
            // Load time from file
            float t = SaveManager.LoadWorldTime(currentWorldFolder);
            worldTime.SetTime(t);
            CurrentState = GameState.Loading;
        }

        private void LoadLicenses()
        {
            licenseFiles.Clear();
            if (!Directory.Exists("assets")) return;

            try
            {
                var files = Directory.GetFiles("assets", "*.*", SearchOption.AllDirectories)
                    .Where(s => s.EndsWith(".txt") || s.ToLower().Contains("license"));

                foreach (var f in files)
                {
                    string content = File.ReadAllText(f);

                    // Делаем красивое имя: "footsteps / grass / license.txt"
                    // Берем имя папки, в которой лежит файл, и имя файла
                    DirectoryInfo parent = Directory.GetParent(f);
                    string displayTitle = $"{parent.Name} / {Path.GetFileName(f)}";

                    licenseFiles.Add(new LicenseFile { Name = displayTitle, Path = f, Content = content });
                }
            }
            catch { }
        }

        private void RenderLicenseMenu()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground(Size.X, Size.Y);

            // --- ЗАГОЛОВОК ---
            string header = "LICENSES & ATTRIBUTION";
            float headerWidth = textRenderer.UpdateText(header);
            textRenderer.Render((Size.X - headerWidth) / 2, 30, 1.0f, uiRenderer.GetProjection());

            // --- КОНТЕЙНЕР (БОКС) ---
            float boxMarginX = 100;
            float boxTop = 100;
            float boxBottom = 100;

            float boxX = boxMarginX;
            float boxY = boxTop;
            float boxW = Size.X - (boxMarginX * 2);
            float boxH = Size.Y - boxTop - boxBottom;

            uiRenderer.DrawRect(boxX, boxY, boxW, boxH, new Vector3(0, 0, 0), 0.5f);

            // --- СКРОЛЛ ---
            float scrollSpeed = 30f;
            licenseScroll += MouseState.ScrollDelta.Y * scrollSpeed;
            if (licenseScroll > 0) licenseScroll = 0;

            float contentY = boxY + 20 + licenseScroll;
            float contentWidth = boxW - 40;
            float startX = boxX + 20;
            float totalHeight = 20;

            // --- SCISSOR TEST (ОБРЕЗКА) ---
            GL.Enable(EnableCap.ScissorTest);
            int sY = (int)(ClientSize.Y - (boxY + boxH)); // Исправленный расчет Y
            GL.Scissor((int)boxX, sY, (int)boxW, (int)boxH);

            foreach (var file in licenseFiles)
            {
                string[] lines = file.Content.Split('\n');
                float blockHeight = 40 + (lines.Length * 20) + 20;

                // Рисуем только видимое
                if (contentY + blockHeight > boxY && contentY < boxY + boxH)
                {
                    // 1. ЗАГОЛОВОК
                    uiRenderer.DrawRect(startX, contentY, contentWidth, 30, new Vector3(0.3f), 0.9f);
                    textRenderer.UpdateText(file.Name);
                    textRenderer.Render(startX + 10, contentY + 5, 0.4f, uiRenderer.GetProjection());

                    // 2. ФОН ТЕКСТА
                    float bodyHeight = (lines.Length * 20) + 10;
                    uiRenderer.DrawRect(startX, contentY + 30, contentWidth, bodyHeight, new Vector3(0.1f), 0.8f);

                    // 3. ТЕКСТ
                    float textY = contentY + 35;
                    foreach (var line in lines)
                    {
                        if (textY > boxY - 20 && textY < boxY + boxH)
                        {
                            string fittedLine = FitTextToWidth(line, contentWidth - 20, 0.35f);
                            textRenderer.UpdateText(fittedLine);
                            textRenderer.Render(startX + 10, textY, 0.35f, uiRenderer.GetProjection());
                        }
                        textY += 20;
                    }
                }

                contentY += blockHeight;
                totalHeight += blockHeight;
            }

            GL.Disable(EnableCap.ScissorTest);
            // -----------------------------

            // --- ОГРАНИЧЕНИЕ СКРОЛЛА (ВОЗВРАЩЕНО) ---
            float minScroll = -(totalHeight - boxH + 20);
            if (totalHeight < boxH) minScroll = 0;
            if (licenseScroll < minScroll) licenseScroll = minScroll;

            // --- КНОПКА BACK (ВОЗВРАЩЕНА) ---
            if (DrawButton("Back", (Size.X - 200) / 2, Size.Y - 100, 200, 50))
            {
                CurrentState = GameState.MainMenu;
                licenseScroll = 0;
            }
        }


        private void RenderCreateWorld()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground(Size.X, Size.Y);
            textRenderer.UpdateText("Create World");
            textRenderer.Render((Size.X / 2) - 150, 50, 1.0f, uiRenderer.GetProjection());

            float cx = (Size.X - 400) / 2;
            uiRenderer.DrawRect(cx, 200, 400, 50, new Vector3(0), 0.7f);
            textRenderer.UpdateText(inputWorldName + (isTypingName ? "_" : ""));
            textRenderer.Render(cx + 10, 210, 0.5f, uiRenderer.GetProjection());

            uiRenderer.DrawRect(cx, 300, 400, 50, new Vector3(0), 0.7f);
            textRenderer.UpdateText("Seed: " + inputSeed + (isTypingSeed ? "_" : ""));
            textRenderer.Render(cx + 10, 310, 0.5f, uiRenderer.GetProjection());

            Vector2 m = MouseState.Position;
            if (MouseState.IsButtonPressed(MouseButton.Left))
            {
                isTypingName = (m.X > cx && m.X < cx + 400 && m.Y > 200 && m.Y < 250);
                isTypingSeed = (m.X > cx && m.X < cx + 400 && m.Y > 300 && m.Y < 350);
            }

            if (DrawButton("Create", cx, 400, 400, 50))
            {
                // СЕКРЕТНАЯ АКТИВАЦИЯ DEV MODE
                if (inputWorldName == "walter" && inputSeed == "water" && !Settings.DevModeEnabled)
                {
                    Settings.DevModeEnabled = true;
                    Settings.Save();
                    inputWorldName = "DevWorld142512r";
                    inputSeed = new Random().Next().ToString();
                    notifSystem.Add("Developer Mode", "Dev Mode Enabled! Press F2 in game.", NotifIcon.Custom);
                }
                else
                {
                    int s = string.IsNullOrEmpty(inputSeed) ? new Random().Next() : (int.TryParse(inputSeed, out int ps) ? ps : inputSeed.GetHashCode());
                    SaveManager.CreateWorld(inputWorldName, s);
                    savedWorlds = SaveManager.GetWorlds();
                    LoadWorld(savedWorlds.Count - 1);
                }
            }
            if (DrawButton("Cancel", cx, 470, 400, 50)) CurrentState = GameState.WorldSelect;
        }

        protected override void OnTextInput(TextInputEventArgs e)
        {
            base.OnTextInput(e);
            if (CurrentState == GameState.CreateWorld)
            {
                if (isTypingName) inputWorldName += (char)e.Unicode;
                else if (isTypingSeed) inputSeed += (char)e.Unicode;
            }
            else if (CurrentState == GameState.DevMenu)
            {
                devMenu.ProcessTextInput((char)e.Unicode);
            }
            else if (CurrentState == GameState.UIRedactor)
            {
                uiEditor.ProcessTextInput((char)e.Unicode);
            }
        }

        protected override void OnKeyDown(KeyboardKeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (CurrentState == GameState.CreateWorld && e.Key == Keys.Backspace)
            {
                if (isTypingName && inputWorldName.Length > 0) inputWorldName = inputWorldName.Substring(0, inputWorldName.Length - 1);
                if (isTypingSeed && inputSeed.Length > 0) inputSeed = inputSeed.Substring(0, inputSeed.Length - 1);
            }
            else if (CurrentState == GameState.DevMenu && e.Key == Keys.Backspace)
            {
                devMenu.ProcessBackspace();
            }
            else if (CurrentState == GameState.UIRedactor)
            {
                if (e.Key == Keys.Backspace) uiEditor.ProcessBackspace();
                if (e.Key == Keys.Delete) uiEditor.DeleteSelected(); // Удаление на кнопку Delete
            }
        }

        private void RenderLoading()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawTiledBackground(Size.X, Size.Y);
            float p = world.GetLoadingProgress();
            textRenderer.UpdateText($"Loading... {(int)(p * 100)}%");
            textRenderer.Render((Size.X / 2) - 150, (Size.Y / 2) - 50, 0.8f, uiRenderer.GetProjection());
            uiRenderer.RenderLoadingBar(Size.X, Size.Y, p);
        }

        private void RenderPauseMenu()
        {
            uiRenderer.Prepare();
            uiRenderer.DrawRect(0, 0, Size.X, Size.Y, new Vector3(0), 0.6f);
            textRenderer.UpdateText("PAUSED");
            textRenderer.Render((Size.X / 2) - 100, 100, 1.2f, uiRenderer.GetProjection());

            float btnW = 300;
            float btnX = (Size.X - btnW) / 2;

            if (DrawButton("Resume", btnX, 300, btnW, 50))
            {
                CurrentState = GameState.Playing;
                CursorState = CursorState.Grabbed;
                camera.ResetMouse();
            }

            // --- NEW SETTINGS BUTTON ---
            if (DrawButton("Settings", btnX, 370, btnW, 50))
            {
                previousState = GameState.Paused; // Remember we came from Pause
                CurrentState = GameState.Settings;
            }
            // ---------------------------

            if (DrawButton("Quit", btnX, 440, btnW, 50)) PerformSaveAndExit();
        }
        private void RenderDeathScreen()
        {
            uiRenderer.Prepare();
            // Фон
            uiRenderer.DrawRect(0, 0, Size.X, Size.Y, new Vector3(0.5f, 0, 0), 0.6f);

            // Текст "YOU DIED"
            // Смещаем сильнее влево. (Size.X / 2) - 220
            textRenderer.UpdateText("YOU DIED");
            textRenderer.Render((Size.X / 2) - 220, Size.Y / 3, 2.0f, uiRenderer.GetProjection());

            float btnW = 300;
            float btnX = (Size.X - btnW) / 2;
            float btnStart = Size.Y / 2;

            if (DrawButton("Respawn", btnX, btnStart, btnW, 50))
            {
                RespawnPlayer();
            }
            if (DrawButton("Back to Menu", btnX, btnStart + 70, btnW, 50))
            {
                PerformSaveAndExit();
            }
        }

        private void RespawnPlayer()
        {
            // Reset logic
            playerHealth = 20.0f;

            // Find world spawn (same logic as Loading)
            int sX = 0; int sZ = 0;
            for (int y = 120; y > 0; y--)
            {
                BlockType b = world.GetBlock(new Vector3(sX, y, sZ));
                if (b != BlockType.AIR && b != BlockType.WATER && b != BlockType.LEAVES && b != BlockType.LOG)
                {
                    camera.position = new Vector3(sX + 0.5f, y + 2, sZ + 0.5f);
                    break;
                }
            }

            camera.Reset();

            camera.ResetFallState();
            CurrentState = GameState.Playing;
            CursorState = CursorState.Grabbed;
        }
        private void PerformSaveAndExit()
        {
            if (world != null && !string.IsNullOrEmpty(currentWorldFolder))
            {
                GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
                shader.Bind();

                Vector3 eyePos = camera.GetEyePosition();
                bool underwater = world != null && world.IsWater(eyePos.X, eyePos.Y, eyePos.Z);

                GL.Uniform3(
                    GL.GetUniformLocation(shader.ID, "fogColor"),
                    underwater
                        ? new Vector3(0, 0.1f, 0.4f)
                        : new Vector3(0.5f, 0.7f, 1f)
                );

                GL.Uniform1(
                    GL.GetUniformLocation(shader.ID, "fogDensity"),
                    underwater ? 0.15f : 0.007f
                );

                Matrix4 model = Matrix4.Identity;
                Matrix4 view = camera.GetViewMatrix();
                Matrix4 projection = camera.GetProjectionMatrix();

                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref view);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref projection);

                Matrix4 viewProj = view * projection;
                world.RenderSolid(shader, viewProj, camera.position, globalTextureArray);
                world.RenderTransparent(shader, viewProj, camera.position, globalTextureArray);



                SaveManager.CaptureIcon(currentWorldFolder, Size.X, Size.Y);

                PlayerData pd = new PlayerData();
                // --- SAVE BURNING STATE ---
                pd.SetFromGame(camera, inventory, isBurning, burnTimer);

                if (CurrentState == GameState.Dead)
                {
                    Vector3 bodyPos = camera.GetPositionForSave(true);
                    pd.X = bodyPos.X;
                    pd.Y = bodyPos.Y;
                    pd.Z = bodyPos.Z;
                }

                pd.Health = playerHealth;
                SaveManager.SavePlayer(currentWorldFolder, "Player", pd);

                Console.WriteLine($"[GAME] Saving world to: {currentWorldFolder}");
                world.SaveWorld(currentWorldFolder);

                SaveManager.UpdateWorldData(currentWorldFolder, inputWorldName, currentSeed, worldTime.CurrentTime);
            }

            world = null;
            CurrentState = GameState.MainMenu;
            savedWorlds = SaveManager.GetWorlds();
        }



        private double TimeSinceStart() => GLFW.GetTime();

        protected override void OnResize(ResizeEventArgs e)
        {
            base.OnResize(e);
            GL.Viewport(0, 0, e.Width, e.Height);

            // ВАЖНО: Проверяем, создана ли камера, прежде чем трогать её
            if (camera != null)
            {
                camera.UpdateSize(e.Width, e.Height);
            }

            // Для UI проверка уже была, но на всякий случай
            if (uiRenderer != null)
            {
                uiRenderer.UpdateSize(e.Width, e.Height);
            }
        }

        private void RenderBreakOverlay(Vector3i pos, int stage)
        {
            if (stage < 0 || stage >= TextureData.BreakLayerIndices.Count) return;
            int layer = TextureData.BreakLayerIndices[stage];

            BlockType type = world.GetBlock(new Vector3(pos.X, pos.Y, pos.Z));
            byte data = world.GetBlockData(pos);
            var boxes = EarthBound.World.Blocks.BlocksManager.GetBlock(type).GetBoundingBoxes(data);

            if (type == BlockType.SNOW_LAYER)
            {
                int layers = (data & 7) + 1;
                boxes.Clear();
                boxes.Add(new AABB(new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f + (layers * 0.125f), 0.5f)));
            }

            List<Vector3> verts = new List<Vector3>();
            List<Vector3> uvs = new List<Vector3>();
            List<Vector3> colors = new List<Vector3>();
            List<Vector2> lights = new List<Vector2>();

            float expand = 0.003f;

            foreach (var box in boxes)
            {
                float x1 = pos.X + box.Min.X - expand; float y1 = pos.Y + box.Min.Y - expand; float z1 = pos.Z + box.Min.Z - expand;
                float x2 = pos.X + box.Max.X + expand; float y2 = pos.Y + box.Max.Y + expand; float z2 = pos.Z + box.Max.Z + expand;

                // Добавляем 6 граней для каждой коробки
                AddCrackFace(verts, uvs, x1, y1, z2, x2, y1, z2, x2, y2, z2, x1, y2, z2, layer); // Front
                AddCrackFace(verts, uvs, x2, y1, z1, x1, y1, z1, x1, y2, z1, x2, y2, z1, layer); // Back
                AddCrackFace(verts, uvs, x1, y1, z1, x1, y1, z2, x1, y2, z2, x1, y2, z1, layer); // Left
                AddCrackFace(verts, uvs, x2, y1, z2, x2, y1, z1, x2, y2, z1, x2, y2, z2, layer); // Right
                AddCrackFace(verts, uvs, x1, y2, z2, x2, y2, z2, x2, y2, z1, x1, y2, z1, layer); // Top
                AddCrackFace(verts, uvs, x1, y1, z1, x2, y1, z1, x2, y1, z2, x1, y1, z2, layer); // Bottom
            }

            for (int i = 0; i < verts.Count; i++) { colors.Add(Vector3.One); lights.Add(new Vector2(15, 15)); }

            crackVAO.Bind();
            GL.BindBuffer(BufferTarget.ArrayBuffer, crackVBO.ID);
            GL.BufferData(BufferTarget.ArrayBuffer, verts.Count * Vector3.SizeInBytes, verts.ToArray(), BufferUsageHint.StreamDraw);
            GL.BindBuffer(BufferTarget.ArrayBuffer, crackUV.ID);
            GL.BufferData(BufferTarget.ArrayBuffer, uvs.Count * Vector3.SizeInBytes, uvs.ToArray(), BufferUsageHint.StreamDraw);
            GL.BindBuffer(BufferTarget.ArrayBuffer, crackColor.ID);
            GL.BufferData(BufferTarget.ArrayBuffer, colors.Count * Vector3.SizeInBytes, colors.ToArray(), BufferUsageHint.StreamDraw);
            GL.BindBuffer(BufferTarget.ArrayBuffer, crackLight.ID);
            GL.BufferData(BufferTarget.ArrayBuffer, lights.Count * Vector2.SizeInBytes, lights.ToArray(), BufferUsageHint.StreamDraw);

            shader.Bind();
            Matrix4 model = Matrix4.Identity;
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
            globalTextureArray.Bind();
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "isCrack"), 1);

            GL.DrawArrays(PrimitiveType.Triangles, 0, verts.Count);

            crackVAO.Unbind();
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "isCrack"), 0);
        }

        private void AddCrackFace(List<Vector3> v, List<Vector3> uv, float x1, float y1, float z1, float x2, float y2, float z2, float x3, float y3, float z3, float x4, float y4, float z4, int layer)
        {
            v.Add(new Vector3(x1, y1, z1)); uv.Add(new Vector3(0, 0, layer));
            v.Add(new Vector3(x2, y2, z2)); uv.Add(new Vector3(1, 0, layer));
            v.Add(new Vector3(x3, y3, z3)); uv.Add(new Vector3(1, 1, layer));

            v.Add(new Vector3(x3, y3, z3)); uv.Add(new Vector3(1, 1, layer));
            v.Add(new Vector3(x4, y4, z4)); uv.Add(new Vector3(0, 1, layer));
            v.Add(new Vector3(x1, y1, z1)); uv.Add(new Vector3(0, 0, layer));
        }

        private float GetMiningSpeed(BlockType tool, BlockType target)
        {
            // Temporary simple implementation to fix compilation
            return 1.0f;
        }
        private string FitTextToWidth(string text, float maxWidth, float scale)
        {
            if (string.IsNullOrEmpty(text)) return "";

            // Примерная ширина одного символа (зависит от шрифта TextRenderer)
            // У нас моноширинный шрифт, базовая ширина ~14-15 пикселей.
            float charWidth = 15.0f * scale;

            int maxChars = (int)(maxWidth / charWidth);

            if (text.Length <= maxChars) return text;

            // Если текст длиннее, обрезаем и добавляем "..."
            return text.Substring(0, Math.Max(0, maxChars - 3)) + "...";
        }
        private void RenderTomolkaMenu()
        {
            uiRenderer.Prepare();
            float sw = Size.X; float sh = Size.Y;
            float cx = sw / 2; float cy = sh / 2;

            // Затенение фона игры
            uiRenderer.DrawRect(0, 0, sw, sh, new Vector3(0, 0, 0), 0.5f);

            // Окно (Фон земли)
            float winW = 800; float winH = 500;
            float winX = cx - winW / 2; float winY = cy - winH / 2;
            int dirtLayer = EarthBound.World.Blocks.BlocksManager.GetBlock(BlockType.DIRT).GetTextureLayer(Faces.FRONT, 0);

            float[] bgVerts = { winX, winY, 0, winH / 64f, dirtLayer, winX + winW, winY, winW / 64f, winH / 64f, dirtLayer, winX + winW, winY + winH, winW / 64f, 0, dirtLayer, winX, winY + winH, 0, 0, dirtLayer };
            uiRenderer.RenderQuadCustomVertsArray(bgVerts, globalTextureArray, new Vector3(0.5f, 0.4f, 0.3f), 1.0f); // Затемняем землю
            uiRenderer.DrawRect(winX, winY, winW, winH, new Vector3(0.1f), 0.3f); // Рамка

            textRenderer.UpdateText("Mortar and Pestle");
            textRenderer.Render(cx - 150, winY + 20, 0.8f, uiRenderer.GetProjection());

            float bowlY = cy + 100;
            float bowlLeft = cx - 120;
            float bowlRight = cx + 120;

            // Блок-основание (на котором стоит Томолка)
            int baseLayer = EarthBound.World.Blocks.BlocksManager.GetBlock(activeTomolkaBaseBlock).GetTextureLayer(Faces.TOP, 0);
            float bw = 360; float bh = 40;
            float bx = cx - bw / 2; float by = bowlY;
            float[] baseVerts = { bx, by, 0, 1, baseLayer, bx + bw, by, 1, 1, baseLayer, bx + bw, by + bh, 1, 0, baseLayer, bx, by + bh, 0, 0, baseLayer };
            uiRenderer.RenderQuadCustomVertsArray(baseVerts, globalTextureArray, Vector3.One, 1.0f);

            // ЧАША (Толстые стенки в виде U-формы из текстуры томолки)
            int bowlLayer = TextureData.TomolkaLayer;
            // Левая стенка
            float[] lWall = { bowlLeft, bowlY - 120, 0, 1, bowlLayer, bowlLeft + 40, bowlY - 120, 1, 1, bowlLayer, bowlLeft + 40, bowlY, 1, 0, bowlLayer, bowlLeft, bowlY, 0, 0, bowlLayer };
            uiRenderer.RenderQuadCustomVertsArray(lWall, globalTextureArray, Vector3.One, 1.0f);
            // Правая стенка
            float[] rWall = { bowlRight - 40, bowlY - 120, 0, 1, bowlLayer, bowlRight, bowlY - 120, 1, 1, bowlLayer, bowlRight, bowlY, 1, 0, bowlLayer, bowlRight - 40, bowlY, 0, 0, bowlLayer };
            uiRenderer.RenderQuadCustomVertsArray(rWall, globalTextureArray, Vector3.One, 1.0f);
            // Дно
            float[] bWall = { bowlLeft + 40, bowlY - 40, 0, 1, bowlLayer, bowlRight - 40, bowlY - 40, 1, 1, bowlLayer, bowlRight - 40, bowlY, 1, 0, bowlLayer, bowlLeft + 40, bowlY, 0, 0, bowlLayer };
            uiRenderer.RenderQuadCustomVertsArray(bWall, globalTextureArray, Vector3.One, 1.0f);

            // Уровень муки
            if (t_flourGrams > 0)
            {
                float fHeight = Math.Min((t_flourGrams / 1000f) * 100f, 100f);
                uiRenderer.DrawRect(bowlLeft + 40, bowlY - fHeight, (bowlRight - 40) - (bowlLeft + 40), fHeight, new Vector3(0.95f, 0.95f, 0.9f), 0.9f);
            }

            // Семечки
            int seedLayer = EarthBound.World.Blocks.BlocksManager.GetBlock(BlockType.WHEAT_SEED).GetTextureLayer(Faces.FRONT, 0);
            foreach (var s in t_seeds)
            {
                float sSize = 40f * s.Size;
                float[] sVerts = { s.Pos.X - sSize / 2, s.Pos.Y - sSize / 2, 0, 1, seedLayer, s.Pos.X + sSize / 2, s.Pos.Y - sSize / 2, 1, 1, seedLayer, s.Pos.X + sSize / 2, s.Pos.Y + sSize / 2, 1, 0, seedLayer, s.Pos.X - sSize / 2, s.Pos.Y + sSize / 2, 0, 0, seedLayer };
                uiRenderer.RenderQuadCustomVertsArray(sVerts, globalTextureArray, Vector3.One, 1.0f);
            }

            // Партиклы
            int flourLayer = EarthBound.World.Blocks.BlocksManager.GetBlock(BlockType.FLOUR).GetTextureLayer(Faces.FRONT, 0);
            foreach (var p in t_particles)
            {
                float pSize = 15f;
                float[] pVerts = { p.Pos.X - pSize / 2, p.Pos.Y - pSize / 2, 0, 1, flourLayer, p.Pos.X + pSize / 2, p.Pos.Y - pSize / 2, 1, 1, flourLayer, p.Pos.X + pSize / 2, p.Pos.Y + pSize / 2, 1, 0, flourLayer, p.Pos.X - pSize / 2, p.Pos.Y + pSize / 2, 0, 0, flourLayer };
                uiRenderer.RenderQuadCustomVertsArray(pVerts, globalTextureArray, Vector3.One, p.Life);
            }

            // Пестик
            int stickLayer = EarthBound.World.Blocks.BlocksManager.GetBlock(BlockType.LOG).GetTextureLayer(Faces.FRONT, 0);
            float pw = 40; float ph = 160;
            float px = t_pestlePos.X - pw / 2; float py = t_pestlePos.Y - ph / 2;
            float[] pVerts2 = { px, py, 0, 1, stickLayer, px + pw, py, 1, 1, stickLayer, px + pw, py + ph, 1, 0, stickLayer, px, py + ph, 0, 0, stickLayer };
            uiRenderer.RenderQuadCustomVertsArray(pVerts2, globalTextureArray, new Vector3(0.8f), 1.0f);

            // Слоты
            float slotSize = 80;
            float inX = cx - 300; float inY = cy - 50;
            float outX = cx + 220; float outY = cy - 50;

            textRenderer.UpdateText("Input (Seeds)");
            textRenderer.Render(inX - 10, inY - 30, 0.4f, uiRenderer.GetProjection());
            uiRenderer.DrawRect(inX, inY, slotSize, slotSize, new Vector3(0.2f), 1.0f);
            uiRenderer.DrawRect(inX + 5, inY + 5, slotSize - 10, slotSize - 10, new Vector3(0.1f), 1.0f);

            if (tomolkaInput != null)
            {
                uiRenderer.RenderIcon3D(inX + 10, inY + 10, slotSize - 20, tomolkaInput.Type, globalTextureArray);
                textRenderer.UpdateText(tomolkaInput.Count.ToString());
                textRenderer.Render(inX + 5, inY + 5, 0.5f, uiRenderer.GetProjection());
            }

            textRenderer.UpdateText("Output (Flour)");
            textRenderer.Render(outX - 10, outY - 30, 0.4f, uiRenderer.GetProjection());
            uiRenderer.DrawRect(outX, outY, slotSize, slotSize, new Vector3(0.2f), 1.0f);
            uiRenderer.DrawRect(outX + 5, outY + 5, slotSize - 10, slotSize - 10, new Vector3(0.1f), 1.0f);

            if (tomolkaOutput != null)
            {
                uiRenderer.RenderIcon3D(outX + 10, outY + 10, slotSize - 20, tomolkaOutput.Type, globalTextureArray);
                textRenderer.UpdateText(tomolkaOutput.Count.ToString() + "g");
                textRenderer.Render(outX + 5, outY + 5, 0.4f, uiRenderer.GetProjection());
            }

            // ХОТБАР (Строго ПОД окном)
            float scale = 3.0f;
            float hudW = 182 * scale;
            float hudH = 22 * scale;
            float hudX = cx - hudW / 2;
            float hudY = winY + winH + 10; // Отступ 10px вниз от окна!

            // Рисуем рамку хотбара руками (отключив 2D массив)
            uiRenderer.RenderQuadCustomVerts(new float[] {
                hudX, hudY, 0, 1, 0,
                hudX+hudW, hudY, 1, 1, 0,
                hudX+hudW, hudY+hudH, 1, 0, 0,
                hudX, hudY+hudH, 0, 0, 0
            }, uiRenderer.TexHotbar, Vector3.One, 1.0f);

            // Выделение слота
            float selX = hudX + (3 * scale) + (selectedHotbarSlot * 20 * scale);
            float selY = hudY + (3 * scale);
            uiRenderer.DrawRect(selX, selY, 16 * scale, 16 * scale, new Vector3(1, 1, 1), 0.25f);

            // Иконки в хотбаре
            for (int i = 0; i < InventorySystem.HOTBAR_SIZE; i++)
            {
                ItemStack stack = inventory.GetStack(i);
                float ix = hudX + (3 * scale) + (i * 20 * scale);
                float iy = hudY + (3 * scale);
                if (stack != null)
                {
                    uiRenderer.RenderIcon3D(ix, iy, 16 * scale, stack.Type, globalTextureArray);
                    if (stack.Count > 1) { textRenderer.UpdateText(stack.Count.ToString()); textRenderer.Render(ix, iy + (8 * scale), 0.5f, uiRenderer.GetProjection()); }
                }
            }

            if (inventory.DragStack != null)
            {
                uiRenderer.RenderDraggedItem(inventory.DragStack, MouseState.Position.X, MouseState.Position.Y, textRenderer, globalTextureArray);
            }
        }

        private void HandleTomolkaInventoryInput()
        {
            float sw = Size.X; float sh = Size.Y;
            float cx = sw / 2; float cy = sh / 2;
            float winW = 800; float winH = 500;
            float winY = cy - winH / 2;

            float slotSize = 80;
            float inX = cx - 300; float inY = cy - 50;
            float outX = cx + 220; float outY = cy - 50;

            Vector2 m = MouseState.Position;
            int hoveredType = -1;
            int hoveredIndex = -1;

            float scale = 3.0f;
            float hudW = 182 * scale;
            float hudH = 22 * scale;
            float hudX = cx - hudW / 2;
            float hudY = winY + winH + 10; // Под окном

            for (int i = 0; i < 9; i++)
            {
                float sx = hudX + (3 * scale) + (i * 20 * scale);
                if (m.X >= sx && m.X < sx + (16 * scale) && m.Y >= hudY && m.Y < hudY + (16 * scale))
                {
                    hoveredType = 0; hoveredIndex = i;
                }
            }

            if (m.X >= inX && m.X < inX + slotSize && m.Y >= inY && m.Y < inY + slotSize) { hoveredType = 3; hoveredIndex = 0; }
            if (m.X >= outX && m.X < outX + slotSize && m.Y >= outY && m.Y < outY + slotSize) { hoveredType = 4; hoveredIndex = 0; }

            bool leftClick = MouseState.IsButtonPressed(MouseButton.Left);
            bool rightClick = MouseState.IsButtonPressed(MouseButton.Right);

            // КЛИК ПО ИНПУТУ: Закидываем 1 семечку В ЧАШУ
            if (hoveredType == 3 && leftClick && inventory.DragStack == null && tomolkaInput != null && tomolkaInput.Type == BlockType.WHEAT_SEED)
            {
                tomolkaInput.Count--;
                if (tomolkaInput.Count <= 0) tomolkaInput = null;
                // Спавним семечку
                t_seeds.Add(new MortarSeed { Pos = new Vector2(cx, cy - 100), Vel = new Vector2(0, 0), Size = 1.0f, HitsLeft = 3, Rotation = 0 });
                audio.PlayClick();
                return; // Выходим, чтобы предмет не прыгнул в мышку
            }

            lastHoverType = hoveredType;
            lastHoverIdx = hoveredIndex;

            if (leftClick || rightClick)
            {
                if (hoveredType == 0)
                {
                    audio.PlayClick();
                    ProcessSlotClick(inventory.Slots, hoveredIndex, leftClick, rightClick);
                }
                else if (hoveredType == 3)
                {
                    audio.PlayClick();
                    ItemStack[] arr = new ItemStack[] { tomolkaInput };
                    ProcessSlotClick(arr, 0, leftClick, rightClick);
                    tomolkaInput = arr[0];
                }
                else if (hoveredType == 4)
                {
                    audio.PlayClick();
                    ItemStack[] arr = new ItemStack[] { tomolkaOutput };
                    ProcessSlotClick(arr, 0, leftClick, rightClick);
                    tomolkaOutput = arr[0];
                }
            }
        }
    }
}