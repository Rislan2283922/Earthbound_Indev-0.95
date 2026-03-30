using EarthBound.Audio; // <-- NEW
using EarthBound.Graphics;
using EarthBound.UI;
using EarthBound.World;
using EarthBound.World.Blocks;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Common.Input;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using StbImageSharp; // Для загрузки картинки
using System;
using System.Collections.Generic;
using System.IO;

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
        private const string GAME_VERSION = "Earthbound Indev 0.95";
        ShaderProgram shader;
        ShaderProgram solidShader;
        Camera camera;
        Camera debugCamera;
        bool isDebugCam = false;
        WorldClass world;
        UIRenderer uiRenderer;
        TextRenderer textRenderer;
        SkyRenderer skyRenderer;
        WorldTime worldTime;
        // particles
        private ParticleEmitter particleEmitter;
        private bool wasInWater = false;
        // WEATHER 
        WeatherRenderer weatherRenderer;
        ShaderProgram weatherShader;
        // OPTIMISM
        public HZBManager hzbManager;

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
        // Debug 
        private bool showDebugInfo = false; // Переключатель F3
        private bool showWireframe = false;
        private bool showChunkBorders = false;

        // VAO для границ чанков
        private VAO chunkBorderVAO;
        private VBO chunkBorderVBO;
        private bool chunkBorderInit = false;

        //нев хуета
        float currentStreamVol = 0f;
        private float rainSoundAccumulator = 0f; // Накопитель "мощности" дождя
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
        // ADVANCED DBUG 
        private bool showPerfOverlay = false;
        // Скользящие средние для перф-оверлея (обновляются каждый кадр)
        private double _perfFrameMs = 0;
        private double _perfUpdateMs = 0;
        private double _perfRenderMs = 0;
        private double _perfChunkUpdateMs = 0;
        private double _perfUploadMs = 0;
        private double _perfCullingMs = 0;
        private double _perfTerrainGenMs = 0;
        private double _perfLightMs = 0;
        private double _perfMeshMs = 0;
        private int _perfChunksReady = 0;
        private int _perfChunksTotal = 0;
        private int _perfChunksInQueue = 0;
        private int _perfActiveGen = 0;
        private int _perfActiveRemesh = 0;
        private int _perfDrawCallsSolid = 0;
        private int _perfDrawCallsWater = 0;

        private int _perfOverlayFrame = 0;
        private (string text, string val, Vector3 col)[] _perfLines = null;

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
        float smoothHandVelocityY = 0.0f; // Для плавного падения
        float handSwayX = 0.0f;           // Инерция поворота (влево-вправо)
        float handSwayY = 0.0f;           // Инерция поворота (вверх-вниз)
        float handLandPunch = 0.0f;
        Vector3 lastCameraRot = Vector3.Zero;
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

        // --- ПЕРЕМЕННЫЕ ЖЕРНОВОВ че блять ---
        private float t_millRotation = 0f;
        private float t_millVelocity = 0f; // Инерция
        private float t_seedsInside = 0f;
        private float t_flourInside = 0f;
        private float t_flourFraction = 0f;
        private bool t_draggingHandle = false;
        private float t_prevAngle = 0f;

        private float t_grindSoundTimer = 0f;
        private float t_powderSoundTimer = 0f;

        // Структура для брызг (декалей) муки
        private class FlourSplat { public Vector2 Pos; public float Size; public float Rotation; public float Amount; }
        private List<FlourSplat> t_splats = new List<FlourSplat>();

        public Game(int width, int height)
    : base(GameWindowSettings.Default, new NativeWindowSettings()
    {
        ClientSize = new Vector2i(width, height),
        Title = "Earthbound",
        NumberOfSamples = 0,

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

        private void RenderPerfOverlay()
        {
            if (world == null) return;

            // Обновляем строки только раз в 10 кадров — рендер каждый кадр, текст нет
            _perfOverlayFrame++;
            bool refresh = (_perfOverlayFrame % 10 == 0);

            float sw = Size.X;
            float panelW = 420f;
            float panelX = sw - panelW - 10f;
            float panelY = 10f;
            float lineH = 34f;
            float textScale = 0.38f;

            var proj = uiRenderer.GetProjection(); // один раз

            int totalLines = 14;
            float totalH = totalLines * lineH + 16f;

            uiRenderer.Prepare();
            uiRenderer.DrawRect(panelX - 8, panelY - 6, panelW + 16, totalH,
                new Vector3(0f, 0f, 0f), 0.72f);

            float curY = panelY + 4f;

            // Заголовок — всегда
            textRenderer.UpdateText("── PERF OVERLAY (F7) ──");
            textRenderer.Render(panelX + 4, curY, 0.40f, proj);
            curY += lineH;

            Vector3 ColorFor(double ms, float g, float y, float r)
            {
                if (ms <= g) return new Vector3(0.2f, 1f, 0.3f);
                if (ms <= y) return new Vector3(1f, 0.85f, 0.1f);
                if (ms <= r) return new Vector3(1f, 0.3f, 0.1f);
                return new Vector3(0.5f, 0.5f, 0.5f);
            }

            // Если надо обновить — пересобираем кэш строк
            if (refresh || _perfLines == null)
            {
                _perfLines = new (string text, string val, Vector3 col)[]
                {
            ("Frame total",  $"{_perfFrameMs:0.00} ms",       ColorFor(_perfFrameMs,       16.6f, 33.3f, 50f)),
            ("Update logic", $"{_perfUpdateMs:0.00} ms",      ColorFor(_perfUpdateMs,      10f,   20f,   33f)),
            ("Chunk update", $"{_perfChunkUpdateMs:0.00} ms", ColorFor(_perfChunkUpdateMs, 3f,    8f,    15f)),
            ("GL Upload",    $"{_perfUploadMs:0.00} ms",      ColorFor(_perfUploadMs,      2f,    5f,    10f)),
            ("Frustum cull", $"{_perfCullingMs:0.00} ms",     ColorFor(_perfCullingMs,     1f,    3f,    6f)),
            ("Terrain gen",  $"{_perfTerrainGenMs:0.00} ms",  ColorFor(_perfTerrainGenMs,  50f,   150f,  300f)),
            ("Lighting",     $"{_perfLightMs:0.00} ms",       ColorFor(_perfLightMs,       30f,   100f,  200f)),
            ("Mesh build",   $"{_perfMeshMs:0.00} ms",        ColorFor(_perfMeshMs,        20f,   80f,   200f)),
            ("Render (CPU)", $"{_perfRenderMs:0.00} ms",      ColorFor(_perfRenderMs,      8f,    16f,   33f)),
            ("---", "", Vector3.Zero),
            ($"FPS: {fps}  Chunks: {world.ActiveChunksList.Count}/{world.Chunks.Count}", "", Vector3.One),
            ($"DrawCalls  solid:{_perfDrawCallsSolid}  water:{_perfDrawCallsWater}", "", Vector3.One),
            ($"Threads  gen:{world.DbgActiveGen}  remesh:{world.DbgActiveRemesh}", "", Vector3.One),
            ($"Upload avg:{world._avgUploadMs:0.00}ms  max/frame:{world._maxUploadsPerFrame}", "", Vector3.One),
                };
            }

            float valX = panelX + panelW - 115f;
            foreach (var (text, val, col) in _perfLines)
            {
                if (text == "---")
                {
                    uiRenderer.DrawRect(panelX, curY + lineH * 0.4f, panelW, 1,
                        new Vector3(0.4f, 0.4f, 0.4f), 0.8f);
                    curY += lineH * 0.6f;
                    continue;
                }

                textRenderer.UpdateText(text);
                textRenderer.Render(panelX + 4, curY, textScale, proj);

                if (val != "")
                {
                    uiRenderer.DrawRect(valX - 16, curY + 3, 10, 16, col, 1f);
                    textRenderer.UpdateText(val);
                    textRenderer.Render(valX, curY, textScale, proj);
                }

                curY += lineH;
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
            uiRenderer.RenderIcon3D(x + 15, y + 25, iconSize, stack, globalTextureArray);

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

            // Render volume for Sacks
            if (stack.Type == BlockType.LEATHER_SACK)
            {
                textRenderer.UpdateText($"Filled: {stack.Volume}g / 5700g");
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
            weatherShader = new ShaderProgram("Weather.vert", "Weather.frag");
            weatherRenderer = new WeatherRenderer();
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
            solidShader = new ShaderProgram("Default.vert", "Solid.frag");

            uiRenderer = new UIRenderer(Size.X, Size.Y);
            textRenderer = new TextRenderer(Size.X, Size.Y);
            // Init Audio
            audio = new AudioSystem();
            notifSystem.InitAudio(audio);
            // Load License Button Icon (Document)
            texBtnDocument = new Texture("UI/Buttons/document.png");
            camera = new Camera(Size.X, Size.Y, new Vector3(0, 100, 0));
            debugCamera = new Camera(Size.X, Size.Y, new Vector3(0, 100, 0));
            inventory = new InventorySystem();
            hzbManager = new HZBManager();

            // Initialize Texture Array and Layers
            globalTextureArray = new TextureArray();
            TextureData.InitLayers(globalTextureArray);
            // --- ПЕРЕДАЕМ ТЕКСТУРНЫЙ МАССИВ В БЛОКИ ПРИ ИНИЦИАЛИЗАЦИИ ---
            EarthBound.World.Blocks.BlocksManager.Initialize(globalTextureArray);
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

            // Apply all window and resolution settings on startup
            ApplySettingsLogic();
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
                // Записываем статистику в advanced_log.txt раз в 5 сек
                EarthBound.Diagnostics.AdvancedProfiler.Update(fps, tps, camera.position);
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
            if (KeyboardState.IsKeyPressed(Keys.F7)) showPerfOverlay = !showPerfOverlay;
            if (KeyboardState.IsKeyPressed(Keys.F4) && Settings.DevModeEnabled)
            {
                camera.position = new Vector3(camera.position.X, 240, camera.position.Z);
                camera.velocity = Vector3.Zero;
                camera.ResetFallState();
                isBurning = false;
                burnTimer = 0;
            }
            if (KeyboardState.IsKeyPressed(Keys.F5) && Settings.DevModeEnabled)
                showWireframe = !showWireframe;
            if (KeyboardState.IsKeyPressed(Keys.F6) && Settings.DevModeEnabled)
                showChunkBorders = !showChunkBorders;
            if (KeyboardState.IsKeyPressed(Keys.F9) && Settings.DevModeEnabled)
            {
                // 1. Перекомпилируем все шейдеры с диска
                shader.Reload("Default.vert", "Default.frag");
                cloudShader.Reload("Clouds.vert", "Clouds.frag");
                weatherShader.Reload("Weather.vert", "Weather.frag");
                solidShader.Reload("Default.vert", "Solid.frag");

                // Сбрасываем кеш локаций в WorldClass
                world?.ResetUniformCache();

                // 2. Ребилдим все меши чанков
                if (world != null)
                {
                    foreach (var c in world.Chunks.Values)
                        world.QueueUpdatePublic(c.Coord);
                }

                notifSystem.Add("Dev", "Shaders recompiled + chunks rebuilt", NotifIcon.Success);
            }
            if (KeyboardState.IsKeyPressed(Keys.F12) && Settings.DevModeEnabled)
            {
                EarthBound.Diagnostics.AdvancedProfiler.Toggle();
                notifSystem.Add("Dev", "Advanced Profiler " + (EarthBound.Diagnostics.AdvancedProfiler.IsRecording ? "STARTED" : "STOPPED"), NotifIcon.Warning);
            }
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

            // 1. Плавное следование за скоростью падения (с лимитом)
            float targetVelY = MathHelper.Clamp(camera.velocity.Y, -25f, 15f);
            smoothHandVelocityY = MathHelper.Lerp(smoothHandVelocityY, targetVelY, dt * 8.0f);

            // 2. Инерция отставания руки при повороте камеры
            float deltaYaw = camera.rawRotation.Y - lastCameraRot.Y;
            float deltaPitch = camera.rawRotation.X - lastCameraRot.X;

            if (deltaYaw > 180) deltaYaw -= 360;
            if (deltaYaw < -180) deltaYaw += 360;

            lastCameraRot = camera.rawRotation;

            handSwayX = MathHelper.Lerp(handSwayX, MathHelper.Clamp(deltaYaw * 0.015f, -0.1f, 0.1f), dt * 12.0f);
            handSwayY = MathHelper.Lerp(handSwayY, MathHelper.Clamp(deltaPitch * 0.015f, -0.1f, 0.1f), dt * 12.0f);

            // Возврат руки в центр
            handSwayX = MathHelper.Lerp(handSwayX, 0, dt * 6.0f);
            handSwayY = MathHelper.Lerp(handSwayY, 0, dt * 6.0f);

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
                        if (tomolkaOutput != null)
                        {
                            var dropped = new ItemEntity(camera.position, tomolkaOutput.Type, tomolkaOutput.Count);
                            dropped.Volume = tomolkaOutput.Volume; // Обязательно сохраняем объем мешка при выходе
                            world.ItemEntities.Add(dropped);
                            tomolkaOutput = null;
                        }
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
                    float millRadius = 160f;
                    float handleRadius = 25f;

                    // 1. АВТО-ЗАГРУЗКА СЕМЯН
                    if (tomolkaInput != null && tomolkaInput.Type == BlockType.WHEAT_SEED)
                    {
                        t_seedsInside += tomolkaInput.Count * 25f;
                        tomolkaInput = null;
                        audio.PlayPlaceSound(BlockType.DIRT, camera.position);
                    }
                    else if (tomolkaInput != null)
                    {
                        world.SpawnItem(camera.position, tomolkaInput.Type, tomolkaInput.Count);
                        tomolkaInput = null;
                    }

                    // 2. ВРАЩЕНИЕ И ИНЕРЦИЯ (УВЕЛИЧЕНО СОПРОТИВЛЕНИЕ)
                    Vector2 handlePos = new Vector2(
                        cx + MathF.Cos(t_millRotation) * (millRadius - 30f),
                        cy + MathF.Sin(t_millRotation) * (millRadius - 30f)
                    );

                    bool hoverHandle = Vector2.Distance(mPos, handlePos) < handleRadius * 1.5f;

                    if (mouse_t.IsButtonPressed(MouseButton.Left) && hoverHandle)
                    {
                        t_draggingHandle = true;
                        t_prevAngle = MathF.Atan2(mPos.Y - cy, mPos.X - cx);
                    }
                    if (mouse_t.IsButtonReleased(MouseButton.Left)) t_draggingHandle = false;

                    if (t_draggingHandle)
                    {
                        float currAngle = MathF.Atan2(mPos.Y - cy, mPos.X - cx);
                        float deltaAngle = currAngle - t_prevAngle;
                        if (deltaAngle > MathF.PI) deltaAngle -= 2 * MathF.PI;
                        if (deltaAngle < -MathF.PI) deltaAngle += 2 * MathF.PI;

                        t_millVelocity = deltaAngle / dt_t;
                        t_prevAngle = currAngle;
                    }

                    // Применяем инерцию и СИЛЬНОЕ трение (0.85f вместо 0.95f)
                    t_millRotation += t_millVelocity * dt_t;
                    t_millVelocity *= 0.85f;

                    float rotationSpeed = MathF.Abs(t_millVelocity);

                    // 3. ПОМОЛ МУКИ
                    if (rotationSpeed > 0.5f && t_seedsInside > 0)
                    {
                        float grindAmount = rotationSpeed * dt_t * 12.0f;
                        grindAmount = Math.Min(grindAmount, t_seedsInside);

                        t_seedsInside -= grindAmount;
                        t_flourInside += grindAmount * 0.4f;
                        float spillAmount = grindAmount * 0.6f;

                        if (spillAmount > 0 && new Random().NextDouble() < 0.4)
                        {
                            float spawnAngle = (float)new Random().NextDouble() * MathF.PI * 2;
                            float spawnDist = millRadius + 5f + (float)new Random().NextDouble() * 50f;

                            t_splats.Add(new FlourSplat
                            {
                                Pos = new Vector2(cx + MathF.Cos(spawnAngle) * spawnDist, cy + MathF.Sin(spawnAngle) * spawnDist),
                                Size = 15f + (float)new Random().NextDouble() * 30f,
                                Rotation = (float)new Random().NextDouble() * MathF.PI * 2f,
                                Amount = spillAmount * 4f
                            });
                        }

                        t_grindSoundTimer -= dt_t;
                        if (t_grindSoundTimer <= 0)
                        {
                            float pitch = Math.Clamp(0.5f + (rotationSpeed / 15f), 0.6f, 1.8f);
                            float volume = Math.Clamp(rotationSpeed / 10f, 0.1f, 1.0f);
                            audio.PlayUISound("assets/audio/footsteps/stone/1.ogg", pitch, volume * 0.6f);
                            t_grindSoundTimer = 0.25f / Math.Max(1f, rotationSpeed * 0.3f);
                        }
                    }

                    // 4. СБОР МУКИ (СТРОГО ТОЛЬКО В МЕШОК)
                    bool isCollecting = mouse_t.IsButtonDown(MouseButton.Left) && !t_draggingHandle;

                    // Жесткая проверка: собираем ТОЛЬКО если есть мешок
                    bool hasSack = tomolkaOutput != null && tomolkaOutput.Type == BlockType.LEATHER_SACK;
                    int spaceLeft = hasSack ? (5700 - tomolkaOutput.Volume) : 0;

                    if (isCollecting && hasSack && spaceLeft > 0)
                    {
                        float mouseSpeed = mouse_t.Delta.Length / dt_t;
                        bool collectedSomething = false;

                        for (int i = t_splats.Count - 1; i >= 0; i--)
                        {
                            var splat = t_splats[i];
                            // Чуть увеличил радиус сбора, чтобы не надо было пиксельхантерством заниматься
                            if (Vector2.Distance(mPos, splat.Pos) < splat.Size + 40f)
                            {
                                float collectRate = 400f * dt_t;
                                float grabbed = Math.Min(collectRate, splat.Amount);
                                grabbed = Math.Min(grabbed, spaceLeft - t_flourFraction);

                                if (grabbed > 0)
                                {
                                    splat.Amount -= grabbed;
                                    splat.Size -= grabbed * 0.15f;
                                    t_flourFraction += grabbed;
                                    collectedSomething = true;
                                }

                                if (splat.Amount <= 0 || splat.Size <= 0) t_splats.RemoveAt(i);
                            }
                        }

                        if (collectedSomething)
                        {
                            int wholeFlour = (int)t_flourFraction;
                            if (wholeFlour > 0)
                            {
                                tomolkaOutput.Volume += wholeFlour;
                                t_flourFraction -= wholeFlour;
                            }

                            t_powderSoundTimer -= dt_t;
                            if (t_powderSoundTimer <= 0)
                            {
                                float pitch = Math.Clamp(0.8f + (mouseSpeed / 2000f), 0.8f, 1.5f);
                                float volume = Math.Clamp(mouseSpeed / 800f, 0.2f, 1.0f);
                                audio.PlayUISound("assets/audio/sfx/garden/powder.ogg", pitch, volume);
                                t_powderSoundTimer = 0.4f;
                            }
                        }
                    }
                    else
                    {
                        t_powderSoundTimer = 0f;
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
                        // --- FREE CAM (F10) ---
                        if (KeyboardState.IsKeyPressed(Keys.F10) && Settings.DevModeEnabled)
                        {
                            isDebugCam = !isDebugCam;
                            if (isDebugCam)
                            {
                                debugCamera.position = camera.position;
                                debugCamera.rawRotation = camera.rawRotation;
                                debugCamera.smoothRotation = camera.smoothRotation;
                                debugCamera.ResetMouse();
                                notifSystem.Add("Dev", "FreeCam: ON", NotifIcon.Custom);
                            }
                            else { camera.ResetMouse(); notifSystem.Add("Dev", "FreeCam: OFF", NotifIcon.Custom); }
                        }

                        // --- SPAWN TEST MOB (Numpad 5) ---
                        if (KeyboardState.IsKeyPressed(Keys.KeyPad5) && Settings.DevModeEnabled)
                        {
                            // Вычисляем X и Z координаты на 2 блока вперед от камеры
                            int sx = (int)(camera.position.X + camera.Front.X * 2.0f);
                            int sz = (int)(camera.position.Z + camera.Front.Z * 2.0f);

                            // Спавним слайма используя ваш новый метод
                            var slime = SlimeEntity.SpawnOnSurface(sx, sz, world, globalTextureArray, camera);
                            world.Entities.Add(slime);
                            notifSystem.Add("Dev", "Spawned Slime!", NotifIcon.Success);
                        }

                        if (isDebugCam)
                        {
                            bool oldNoClip = Settings.NoClip;
                            Settings.NoClip = true; // Форсируем полет (без гравитации)
                            debugCamera.Update(KeyboardState, MouseState, args, null, false);
                            Settings.NoClip = oldNoClip;
                        }
                        else
                        {
                            camera.Update(KeyboardState, MouseState, args, world, false);
                        }

                        // Правильный математический расчет вектора "Макушки" (Up) для 3D эмбиента
                        Vector3 camRight = Vector3.Normalize(Vector3.Cross(camera.Front, Vector3.UnitY));
                        if (camRight.LengthSquared < 0.001f) camRight = Vector3.UnitX; // Защита от NaN, если смотрим строго вниз
                        Vector3 camUp = Vector3.Normalize(Vector3.Cross(camRight, camera.Front));

                        // Поднимаем уши на уровень глаз! (иначе звук ручьев будет казаться выше нас)
                        audio.UpdateListener(camera.GetEyePosition(), camera.Front, camUp);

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

                            // Если зажат пробел, мы УЖЕ подпрыгнули на долю блока. 
                            // Проверяем прямо под ногами (-0.1f), а если там воздух — проверяем ниже (-1.1f)
                            Vector3 checkPos = camera.position - new Vector3(0, 0.1f, 0);
                            BlockType bLand = world.GetBlock(checkPos);

                            if (bLand == BlockType.AIR || bLand == BlockType.WATER || bLand == BlockType.FIRE)
                            {
                                checkPos = camera.position - new Vector3(0, 1.1f, 0);
                                bLand = world.GetBlock(checkPos);
                            }

                            if (bLand != BlockType.AIR && bLand != BlockType.WATER)
                            {
                                string mat = EarthBound.World.Blocks.BlocksManager.GetBlock(bLand).SoundCategory;
                                audio.PlayFootstep(mat, camera.position, 0.5f, 1.2f);
                            }
                        }

                        // 5. FOOTSTEP SOUNDS
                        if (camera.WalkDistance > nextStepDistance)
                        {
                            nextStepDistance = camera.WalkDistance + 1.5f;
                            feetInWater = world.IsWater(camera.position.X, camera.position.Y - 0.5f, camera.position.Z);

                            // Убираем костыль! camera.position — это УЖЕ координаты ног. Если вычесть 1.6, звук играл глубоко под землей.
                            Vector3 feetPos = camera.position;

                            if (feetInWater)
                            {
                                audio.PlayFootstep("water", feetPos, 1.0f);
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
                                    audio.PlayFootstep(mat, feetPos, 1.0f);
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
                        world.UpdateChunksAroundPlayer(camera.position, camera.Front, Settings.RenderDistance);
                        chunkUpdateTimer.Stop();
                        totalChunkUpdateTimeMs += chunkUpdateTimer.Elapsed.TotalMilliseconds;

                        // --- RAIN AMBIENCE LOGIC ---
                        if ((CurrentState == GameState.Playing || CurrentState == GameState.InventoryOpen ||
                             CurrentState == GameState.WorkbenchOpen || CurrentState == GameState.DevMenu ||
                             CurrentState == GameState.TomolkaOpen) && world != null)
                        {
                            if (worldTime.RainIntensity > 0.01f)
                            {
                                int px = (int)MathF.Floor(camera.position.X);
                                int pz = (int)MathF.Floor(camera.position.Z);
                                int py = (int)MathF.Floor(camera.position.Y);
                                float temp = world.Generator.GetTemperature(px, pz);

                                if (temp >= 0.35f)
                                {
                                    // Накапливаем "интенсивность" по числу брызг из WeatherRenderer
                                    // Каждый кадр добавляем немного если дождь идёт, убавляем если нет
                                    int splashesThisTick = weatherRenderer.GetAndResetSplashCount();
                                    float splashRate = splashesThisTick / Math.Max(dt, 0.001f);
                                    // 0 при rate<=20, 1 при rate>=120
                                    float splashNorm = Math.Clamp((splashRate - 20f) / 100f, 0f, 1f);
                                    float lerpUp = dt * 0.8f;
                                    float lerpDown = dt * 0.25f;
                                    rainSoundAccumulator = rainSoundAccumulator < splashNorm
                                        ? Math.Min(rainSoundAccumulator + lerpUp, splashNorm)
                                        : Math.Max(rainSoundAccumulator - lerpDown, splashNorm);

                                    int groundY = world.GetHighestSolidBlockY(px, pz);
                                    bool hasRoof = groundY > py + 1;

                                    // Позиция звука — фиксированная точка над землёй, не двигается с игроком каждый кадр
                                    // Lerp к новой позиции медленно — убирает "бегающий звук"
                                    Vector3 targetSoundPos = hasRoof
                                        ? new Vector3(px, py + 8f, pz)
                                        : new Vector3(px, groundY + 0.5f, pz);

                                    float targetVol = hasRoof
                                        ? 0.15f * rainSoundAccumulator
                                        : rainSoundAccumulator;

                                    audio.UpdateRainAmbience(targetVol, targetSoundPos);
                                }
                                else
                                {
                                    // Снег — плавно сбрасываем аккумулятор
                                    rainSoundAccumulator = Math.Max(rainSoundAccumulator - dt * 0.15f, 0f);
                                    audio.UpdateRainAmbience(0.0f, camera.position);
                                }
                            }
                            else
                            {
                                // Дождь кончился — плавно сбрасываем
                                rainSoundAccumulator = Math.Max(rainSoundAccumulator - dt * 0.1f, 0f);
                                if (rainSoundAccumulator > 0.01f)
                                    audio.UpdateRainAmbience(rainSoundAccumulator * 0.5f, camera.position);
                                else
                                    audio.UpdateRainAmbience(0.0f, camera.position);
                            }
                        }
                        else
                        {
                            // Пауза или меню — глушим
                            audio.UpdateRainAmbience(0.0f, camera.position);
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

                            // === COMBAT: БЬЁМ СУЩНОСТЕЙ ===
                            if (MouseState.IsButtonPressed(MouseButton.Left))
                            {
                                bool entityHit = false;
                                foreach (var ent in world.Entities)
                                {
                                    if (ent is SlimeEntity slime && !slime.IsDead) // Проверяем слайма
                                    {
                                        Vector3 toEnt = slime.Position - camera.position;
                                        float dist = toEnt.Length;
                                        if (dist < 4.0f) // Радиус удара
                                        {
                                            toEnt.Normalize();
                                            float dot = Vector3.Dot(camera.Front, toEnt);
                                            if (dot > 0.85f) // Если смотрим прямо на него
                                            {
                                                if (slime.HurtTimer <= 0)
                                                {
                                                    slime.Health -= 5.0f; // Урон 5 ХП (всего 15)
                                                    slime.HurtTimer = 0.5f; // Отключаем урон на 0.5 сек, заодно триггерим моргание
                                                    // ОТБРАСЫВАНИЕ!
                                                    slime.Velocity = camera.Front * 5.0f + new Vector3(0, 5.0f, 0);

                                                    audio.PlayHitSound("grass", slime.Position); // Шлепающий звук

                                                    entityHit = true;

                                                    if (slime.Health <= 0)
                                                    {
                                                        slime.IsDead = true;
                                                        // Дроп с моба
                                                        world.SpawnItem(slime.Position, BlockType.MUSHROOM_RED, 1);
                                                        world.SpawnItem(slime.Position + new Vector3(0, 0.5f, 0), BlockType.MUSHROOM_BROWN, 1);
                                                    }
                                                }
                                            }
                                        }
                                    }
                                }

                                // Если мы кого-то ударили - мы не ломаем блоки в этот клик
                                if (entityHit) return;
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
                                    if (new Random().NextDouble() < 0.35)
                                    {
                                        int layer = EarthBound.World.Blocks.BlocksManager.GetBlock(targetType).GetTextureLayer(Faces.FRONT, 0);
                                        Vector3 blockColor = Vector3.One;

                                        if (targetType == BlockType.GRASS || targetType == BlockType.LEAVES) blockColor = new Vector3(0.4f, 0.8f, 0.3f);

                                        // ФИКС ЦЕНТРА: Убрали + 0.5f
                                        Vector3 spawnPos = new Vector3(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z)
                                                           + new Vector3(hit.FaceNormal.X, hit.FaceNormal.Y, hit.FaceNormal.Z) * 0.5f;

                                        particleEmitter.EmitDebris(spawnPos, layer, blockColor, 3);
                                    }

                                    hitSoundTimer -= dt;
                                    if (hitSoundTimer <= 0)
                                    {
                                        string mat = EarthBound.World.Blocks.BlocksManager.GetBlock(targetType).SoundCategory;
                                        // ФИКС ЦЕНТРА: Убрали + 0.5f
                                        Vector3 hitPos = new Vector3(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z);
                                        audio.PlayHitSound(mat, hitPos);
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
                                        byte wData = 0;
                                        if (targetType == BlockType.WHEAT_BLOCK) wData = world.GetBlockData(hit.BlockPos);

                                        // --- BLOCK BREAK PARTICLES ---
                                        int layer = EarthBound.World.Blocks.BlocksManager.GetBlock(targetType).GetTextureLayer(Faces.FRONT, 0);
                                        Vector3 blockColor = Vector3.One;
                                        if (targetType == BlockType.GRASS || targetType == BlockType.LEAVES) blockColor = new Vector3(0.4f, 0.8f, 0.3f);

                                        // ФИКС ЦЕНТРА: Передаем точные координаты без смещений
                                        Vector3 exactCenter = new Vector3(hit.BlockPos.X, hit.BlockPos.Y, hit.BlockPos.Z);
                                        particleEmitter.EmitBlockBreak(exactCenter, layer, blockColor);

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
                                        else if (targetType == BlockType.TALL_GRASS || targetType == BlockType.TALL_GRASS_TOP)
                                        {
                                            dropType = BlockType.AIR; // Блок травы никогда не выпадает!
                                            // Даем 10% шанс выбить семена пшеницы
                                            if (new Random().NextDouble() < 0.1)
                                                world.SpawnItem(exactCenter, BlockType.WHEAT_SEED, 1);
                                        }
                                        else if (targetType == BlockType.GRASS || targetType == BlockType.FARMLAND)
                                        {
                                            dropType = BlockType.DIRT;
                                            if (new Random().NextDouble() < 0.1) world.SpawnItem(exactCenter, BlockType.WHEAT_SEED, 1);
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
                                        else if (targetType == BlockType.LEAVES || targetType == BlockType.SPRUCE_LEAVES)
                                        {
                                            if (new Random().NextDouble() < 0.1) dropType = BlockType.STICK;
                                            else dropType = BlockType.AIR;
                                        }
                                        else if (targetType == BlockType.WHEAT_BLOCK)
                                        {
                                            int growth = wData & 0x07;
                                            int visualGrowth = Math.Min(growth, 4);

                                            if (visualGrowth == 4)
                                            {
                                                dropType = BlockType.WHEAT_EAR; dropCount = new Random().Next(6, 13);
                                                world.SpawnItem(exactCenter, BlockType.WHEAT_SEED, new Random().Next(1, 3));
                                            }
                                            else if (visualGrowth == 3)
                                            {
                                                dropType = BlockType.WHEAT_EAR; dropCount = new Random().Next(4, 8);
                                                world.SpawnItem(exactCenter, BlockType.WHEAT_SEED, new Random().Next(1, 3));
                                            }
                                            else { dropType = BlockType.WHEAT_SEED; dropCount = 1; }
                                        }

                                        if (dropType != BlockType.AIR) world.SpawnItem(exactCenter, dropType, dropCount);

                                        string mat = EarthBound.World.Blocks.BlocksManager.GetBlock(targetType).SoundCategory;
                                        audio.PlayBreakSound(mat, exactCenter);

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
                                    t_millRotation = 0f; t_millVelocity = 0f;
                                    t_seedsInside = 0f; t_flourInside = 0f;
                                    t_flourFraction = 0f; t_draggingHandle = false;
                                    t_splats.Clear();

                                    // Берем текстуру блока, на котором стоят жернова
                                    BlockType belowType = world.GetBlock(new Vector3(hit.BlockPos.X, hit.BlockPos.Y - 1, hit.BlockPos.Z));
                                    activeTomolkaBaseBlock = (belowType != BlockType.AIR) ? belowType : BlockType.PLANKS;

                                    // Open the UI menu
                                    CurrentState = GameState.TomolkaOpen;
                                    CursorState = CursorState.Normal;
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
                                                world.SetBlock(placePos.X, placePos.Y, placePos.Z, current.Type);
                                                audio.PlayPlaceSound(current.Type, new Vector3(placePos.X, placePos.Y, placePos.Z));
                                                inventory.ConsumeItem(selectedHotbarSlot, 1);
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    } // <--- уебок

                    break;

                case GameState.WorkbenchOpen:
                    ;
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
            if (showPerfOverlay && world != null)
            {
                const double a = 0.12;
                _perfFrameMs = _perfFrameMs * (1 - a) + frameTimer.Elapsed.TotalMilliseconds * a;
                _perfUpdateMs = _perfUpdateMs * (1 - a) + frameTimer.Elapsed.TotalMilliseconds * a;
                _perfChunkUpdateMs = _perfChunkUpdateMs * (1 - a) + chunkUpdateTimer.Elapsed.TotalMilliseconds * a;
                _perfUploadMs = _perfUploadMs * (1 - a) + EarthBound.Diagnostics.AdvancedProfiler.UploadTimeMs * a;
                _perfCullingMs = _perfCullingMs * (1 - a) + EarthBound.Diagnostics.AdvancedProfiler.CullingTimeMs * a;
                _perfTerrainGenMs = _perfTerrainGenMs * (1 - a) + EarthBound.Diagnostics.AdvancedProfiler.TerrainGenTimeMs * a;
                _perfLightMs = _perfLightMs * (1 - a) + EarthBound.Diagnostics.AdvancedProfiler.LightCalcTimeMs * a;
                _perfMeshMs = _perfMeshMs * (1 - a) + EarthBound.Diagnostics.AdvancedProfiler.MeshGenTimeMs * a;
                _perfDrawCallsSolid = world._drawListSolid.Count;
                _perfDrawCallsWater = world._drawListWater.Count;
            }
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
                    // Ищем безопасное место для спавна - не на горе
                    camera.position = FindSafeSpawn();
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


                // BuildAllMeshes делаем асинхронно через очередь ремеша, не блокируя поток
                foreach (var chunk in world.Chunks.Values)
                    world.QueueUpdatePublic(chunk.Coord);
                isGameLoaded = true;
                CurrentState = GameState.Playing;
                CursorState = CursorState.Grabbed;

                if (selectedWorldIndex >= 0 && selectedWorldIndex < savedWorlds.Count)
                {
                    SaveManager.UpdateWorldData(currentWorldFolder, savedWorlds[selectedWorldIndex].Name, currentSeed, worldTime.CurrentTime, worldTime);
                }
            }
        }

        private void GameTick()
        {
            tickCounter++;
            totalTicks++;

            if ((CurrentState == GameState.Playing || CurrentState == GameState.InventoryOpen || CurrentState == GameState.WorkbenchOpen) && world != null)
            {
                world.TickRandomBlocks((float)TIME_PER_TICK, worldTime.RainIntensity);
                world.TickLiquids((float)TIME_PER_TICK, particleEmitter);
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

            if (showPerfOverlay)
            {
                RenderPerfOverlay();
            }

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

            if (worldTime.RainIntensity > 0.01f && !isUnderwater)
            {
                // Проверяем температуру для цвета тумана
                float temp = world.Generator.GetTemperature(camera.position.X, camera.position.Z);
                Vector3 weatherFog = (temp < 0.35f) ? new Vector3(0.85f, 0.9f, 0.95f) : new Vector3(0.45f, 0.5f, 0.55f);

                finalFogColor = Vector3.Lerp(finalFogColor, weatherFog, worldTime.RainIntensity * 0.9f);
            }

            if (isBurning) finalFogColor = Vector3.Lerp(finalFogColor, new Vector3(0.6f, 0.1f, 0.0f), 0.5f);

            GL.ClearColor(finalFogColor.X, finalFogColor.Y, finalFogColor.Z, 1.0f);

            if (!isUnderwater && world != null)
            {
                skyRenderer.Render(camera, worldTime);
            }

            shader.Bind();

            GL.Uniform1(GL.GetUniformLocation(shader.ID, "time"), (float)TimeSinceStart());
            GL.Uniform3(GL.GetUniformLocation(shader.ID, "fogColor"), finalFogColor);

            float baseFog = isUnderwater ? 0.15f : 0.007f;
            if (!isUnderwater && worldTime.RainIntensity > 0.01f)
            {
                baseFog = MathHelper.Lerp(baseFog, 0.02f, worldTime.RainIntensity);
            }
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "fogDensity"), baseFog);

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

            Camera renderCam = isDebugCam ? debugCamera : camera;

            Matrix4 model = Matrix4.Identity;
            Matrix4 view = renderCam.GetViewMatrix();
            Matrix4 projection = renderCam.GetProjectionMatrix();

            // ЗАМОРОЖЕННАЯ МАТРИЦА ИГРОКА ДЛЯ КУЛЛИНГА
            Matrix4 cullViewProj = camera.GetViewMatrix() * camera.GetProjectionMatrix();

            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref view);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref projection);

            solidShader.Bind();
            GL.UniformMatrix4(GL.GetUniformLocation(solidShader.ID, "model"), true, ref model);
            GL.UniformMatrix4(GL.GetUniformLocation(solidShader.ID, "view"), true, ref view);
            GL.UniformMatrix4(GL.GetUniformLocation(solidShader.ID, "projection"), true, ref projection);

            GL.Uniform3(GL.GetUniformLocation(solidShader.ID, "fogColor"), finalFogColor);
            GL.Uniform1(GL.GetUniformLocation(solidShader.ID, "fogDensity"), baseFog);
            GL.Uniform3(GL.GetUniformLocation(solidShader.ID, "globalLight"), globalLight);
            GL.Uniform1(GL.GetUniformLocation(solidShader.ID, "eyeAdaptation"), eyeAdaptation);
            GL.Uniform4(GL.GetUniformLocation(solidShader.ID, "overlayColor"), new Vector4(1, 0, 0, flash));
            shader.Bind();
            // тут удалено 4 строки хз зач



            {
                Matrix4 viewProj = view * projection;

                GL.Disable(EnableCap.Blend);

                // Рендер сплошных блоков ультра-быстрым шейдером без discard
                solidShader.Bind();
                GL.Uniform1(GL.GetUniformLocation(solidShader.ID, "useSSBO"), 1);
                world.RenderSolid(solidShader, cullViewProj, camera.position, globalTextureArray, hzbManager);

                // Возвращаем старый шейдер для прозрачных блоков (воды), сущностей и UI
                shader.Bind();

                // --- WIREFRAME OVERLAY (F5) ---
                if (showWireframe)
                {
                    GL.Enable(EnableCap.Blend);
                    GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
                    GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Line);
                    GL.LineWidth(1.0f);
                    GL.Enable(EnableCap.PolygonOffsetLine);
                    GL.PolygonOffset(-1.0f, -1.0f);
                    GL.Uniform4(GL.GetUniformLocation(shader.ID, "overlayColor"), new Vector4(0.0f, 1.0f, 0.8f, 0.4f));
                    world.RenderSolid(shader, cullViewProj, renderCam.position, globalTextureArray, hzbManager);
                    GL.Uniform4(GL.GetUniformLocation(shader.ID, "overlayColor"), Vector4.Zero);
                    GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
                    GL.Disable(EnableCap.PolygonOffsetLine);
                    GL.Disable(EnableCap.Blend);
                }

                GL.Enable(EnableCap.Blend);

                // Disable SSBO mode for entities
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "useSSBO"), 0);
                world.RenderEntities(shader, globalTextureArray);

                Matrix4 modelReset = Matrix4.Identity;
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref modelReset);

                // Enable SSBO mode for transparent chunks
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "useSSBO"), 1);
                GL.DepthMask(false);
                // Генерируем карту глубины после рендера сплошных блоков
                hzbManager.GenerateFromDefaultFBO(Size.X, Size.Y);
                world.RenderTransparent(shader, cullViewProj, camera.position, globalTextureArray, hzbManager); // Считаем от ТЕЛА!
                // Рендер частиц (после воды, чтобы они не перекрывались)
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "useSSBO"), 0);
                particleEmitter.UpdateAndRender((float)UpdateTime, world, camera, globalLight);
                // Disable SSBO mode for clouds, outlines and everything else
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "useSSBO"), 0);

                // Сначала погода без облаков (шейдер переключаем ниже)
                shader.Bind();
                weatherRenderer.UpdateMesh(world, camera.position);
                weatherRenderer.Update((float)UpdateTime, world, camera.position, worldTime);
                weatherRenderer.UpdateRainSplashes((float)UpdateTime, world, camera.position, particleEmitter, worldTime);
                weatherRenderer.Render(weatherShader, camera, worldTime, (float)TimeSinceStart());
                shader.Bind();

                RaycastResult hit = Physics.Raycast(camera.GetEyePosition(), camera.Front, 5.0f, world);
                if (hit.Hit)
                {
                    RenderSelectionOutline(hit.BlockPos);
                }
                // --- CHUNK BORDERS (F6) ---
                if (showChunkBorders && Settings.DevModeEnabled)
                {
                    GL.Enable(EnableCap.Blend);
                    GL.Disable(EnableCap.CullFace);
                    GL.Enable(EnableCap.DepthTest);

                    var bv = new List<Vector3>();
                    var bc = new List<Vector3>();

                    int bCx = (int)MathF.Floor(camera.position.X / Chunk.SIZE);
                    int bCz = (int)MathF.Floor(camera.position.Z / Chunk.SIZE);
                    int rad = Math.Min(Settings.RenderDistance, 8);

                    // Цвета: жёлтый для обычных границ, красный для чанка игрока
                    Vector3 colNormal = new Vector3(1f, 0.85f, 0f);
                    Vector3 colPlayer = new Vector3(1f, 0.2f, 0.2f);

                    void AddWallLine(Vector3 a, Vector3 b, Vector3 col)
                    {
                        bv.Add(a); bc.Add(col);
                        bv.Add(b); bc.Add(col);
                    }

                    for (int bx = bCx - rad; bx <= bCx + rad; bx++)
                    {
                        for (int bz = bCz - rad; bz <= bCz + rad; bz++)
                        {
                            var coord = new OpenTK.Mathematics.Vector2i(bx, bz);
                            if (!world.Chunks.ContainsKey(coord)) continue;

                            float wx = bx * Chunk.SIZE;
                            float wz = bz * Chunk.SIZE;
                            float yMin = 0f;
                            float yMax = Chunk.HEIGHT;
                            bool isPlayerChunk = (bx == bCx && bz == bCz);
                            Vector3 col = isPlayerChunk ? colPlayer : colNormal;

                            // Вертикальные линии по углам
                            AddWallLine(new Vector3(wx, yMin, wz), new Vector3(wx, yMax, wz), col);
                            AddWallLine(new Vector3(wx + Chunk.SIZE, yMin, wz), new Vector3(wx + Chunk.SIZE, yMax, wz), col);
                            AddWallLine(new Vector3(wx, yMin, wz + Chunk.SIZE), new Vector3(wx, yMax, wz + Chunk.SIZE), col);
                            AddWallLine(new Vector3(wx + Chunk.SIZE, yMin, wz + Chunk.SIZE), new Vector3(wx + Chunk.SIZE, yMax, wz + Chunk.SIZE), col);

                            // Горизонтальные линии снизу и сверху
                            AddWallLine(new Vector3(wx, yMin, wz), new Vector3(wx + Chunk.SIZE, yMin, wz), col);
                            AddWallLine(new Vector3(wx + Chunk.SIZE, yMin, wz), new Vector3(wx + Chunk.SIZE, yMin, wz + Chunk.SIZE), col);
                            AddWallLine(new Vector3(wx + Chunk.SIZE, yMin, wz + Chunk.SIZE), new Vector3(wx, yMin, wz + Chunk.SIZE), col);
                            AddWallLine(new Vector3(wx, yMin, wz + Chunk.SIZE), new Vector3(wx, yMin, wz), col);

                            AddWallLine(new Vector3(wx, yMax, wz), new Vector3(wx + Chunk.SIZE, yMax, wz), col);
                            AddWallLine(new Vector3(wx + Chunk.SIZE, yMax, wz), new Vector3(wx + Chunk.SIZE, yMax, wz + Chunk.SIZE), col);
                            AddWallLine(new Vector3(wx + Chunk.SIZE, yMax, wz + Chunk.SIZE), new Vector3(wx, yMax, wz + Chunk.SIZE), col);
                            AddWallLine(new Vector3(wx, yMax, wz + Chunk.SIZE), new Vector3(wx, yMax, wz), col);

                            // Горизонтальные линии на уровне камеры для читабельности
                            float cy = MathHelper.Clamp(camera.position.Y, yMin + 1f, yMax - 1f);
                            AddWallLine(new Vector3(wx, cy, wz), new Vector3(wx + Chunk.SIZE, cy, wz), col);
                            AddWallLine(new Vector3(wx + Chunk.SIZE, cy, wz), new Vector3(wx + Chunk.SIZE, cy, wz + Chunk.SIZE), col);
                            AddWallLine(new Vector3(wx + Chunk.SIZE, cy, wz + Chunk.SIZE), new Vector3(wx, cy, wz + Chunk.SIZE), col);
                            AddWallLine(new Vector3(wx, cy, wz + Chunk.SIZE), new Vector3(wx, cy, wz), col);
                        }
                    }

                    if (bv.Count > 0)
                    {
                        if (!chunkBorderInit)
                        {
                            chunkBorderVAO = new VAO(); chunkBorderVAO.Bind();
                            chunkBorderVBO = new VBO(bv);
                            chunkBorderVAO.LinkToVAO(0, 3, chunkBorderVBO);
                            var cVBO = new VBO(bc);
                            chunkBorderVAO.LinkToVAO(2, 3, cVBO); // aColor = slot 2
                            chunkBorderVAO.Unbind();
                            chunkBorderInit = true;
                        }
                        else
                        {
                            chunkBorderVBO.UpdateData(bv);
                        }

                        shader.Bind();
                        GL.Uniform1(GL.GetUniformLocation(shader.ID, "useSSBO"), 0);
                        GL.Uniform4(GL.GetUniformLocation(shader.ID, "overlayColor"), Vector4.Zero);
                        GL.Uniform1(GL.GetUniformLocation(shader.ID, "fogDensity"), 0.0f);
                        GL.Uniform3(GL.GetUniformLocation(shader.ID, "globalLight"), Vector3.One);
                        Matrix4 bm = Matrix4.Identity;
                        GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref bm);
                        GL.LineWidth(1.5f);
                        chunkBorderVAO.Bind();
                        GL.DrawArrays(PrimitiveType.Lines, 0, bv.Count);
                        chunkBorderVAO.Unbind();
                        GL.LineWidth(1.0f);
                        // Восстанавливаем туман и свет
                        GL.Uniform1(GL.GetUniformLocation(shader.ID, "fogDensity"), baseFog);
                        GL.Uniform3(GL.GetUniformLocation(shader.ID, "globalLight"), globalLight);
                    }

                    GL.Enable(EnableCap.CullFace);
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
            // Рисуем облака поверх всего (дождь, снег)
            cloudShader.Bind();
            GL.Uniform3(GL.GetUniformLocation(cloudShader.ID, "fogColor"), finalFogColor);
            GL.Uniform1(GL.GetUniformLocation(cloudShader.ID, "fogDensity"), isUnderwater ? 0.15f : 0.007f);
            GL.Uniform3(GL.GetUniformLocation(cloudShader.ID, "globalLight"), globalLight);
            cloudRenderer.Render(cloudShader, camera);

            shader.Bind();

            // Рендер руки
            ItemStack held = inventory.GetStack(selectedHotbarSlot);
            if (CurrentState == GameState.Playing)
            {
                GL.Clear(ClearBufferMask.DepthBufferBit);

                Matrix4 handProj = Matrix4.CreatePerspectiveFieldOfView(MathHelper.DegreesToRadians(60), Size.X / (float)Size.Y, 0.01f, 100f);
                Matrix4 handView = Matrix4.LookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY);

                float swingAngle = MathF.Sin(handSwing * MathF.PI);

                // 1. Анимация ходьбы ("Восьмерка" + движение в стороны)
                float speedFactor = MathHelper.Clamp(camera.velocity.Length / 6.0f, 0f, 1f);
                float bobX = MathF.Cos(camera.bobTimer * 0.5f) * 0.08f * speedFactor;
                float bobY = MathF.Abs(MathF.Sin(camera.bobTimer)) * 0.05f * speedFactor;

                // Дыхание в покое
                if (speedFactor < 0.05f)
                {
                    bobY += MathF.Sin((float)TimeSinceStart() * 1.5f) * 0.01f;
                    bobX += MathF.Cos((float)TimeSinceStart() * 1.2f) * 0.005f;
                }

                // 2. Нелинейное падение (Используем степень, чтобы замедлялось у предела)
                float fallProgress = MathF.Sign(-smoothHandVelocityY) * MathF.Pow(MathF.Abs(smoothHandVelocityY), 0.65f);
                float fallOffset = MathHelper.Clamp(fallProgress * 0.02f, -0.15f, 0.3f);

                // Итоговое смещение (Восьмерка + Инерция поворота + Падение)
                Vector3 procAnimOffset = new Vector3(bobX + handSwayX, bobY + fallOffset + handSwayY, 0);

                // Наклон предмета от поворотов камеры
                Matrix4 dynamicTilt = Matrix4.CreateRotationZ(-handSwayX * 1.5f) * Matrix4.CreateRotationX(-handSwayY * 1.5f);

                Matrix4 handModel;

                if (held != null)
                {
                    Block b = BlocksManager.GetBlock(held.Type);
                    if (b.IsItem)
                    {
                        handModel = Matrix4.CreateScale(b.HandScale) *
                                    Matrix4.CreateRotationY(MathHelper.DegreesToRadians(180)) *
                                    Matrix4.CreateRotationZ(MathHelper.DegreesToRadians(b.HandRotationZ) + (swingAngle * 0.8f)) *
                                    Matrix4.CreateTranslation(0.5f, -0.5f + (swingAngle * 0.2f), -1.1f - (swingAngle * 0.3f));
                    }
                    else if (b.IsPlant)
                    {
                        handModel = Matrix4.CreateScale(0.85f * b.HandScale) *
                                   Matrix4.CreateRotationY(MathHelper.DegreesToRadians(180)) *
                                   Matrix4.CreateTranslation(0.4f, -0.4f + (swingAngle * 0.2f), -0.9f - (swingAngle * 0.3f));
                    }
                    else
                    {
                        handModel = Matrix4.CreateRotationZ(swingAngle * 0.8f) *
                                    Matrix4.CreateRotationY(MathHelper.DegreesToRadians(45)) *
                                    Matrix4.CreateRotationX(MathHelper.DegreesToRadians(10)) *
                                    Matrix4.CreateTranslation(0.4f - (swingAngle * 0.3f), -0.5f + (swingAngle * 0.2f), -0.9f - (swingAngle * 0.3f));
                    }

                    handModel = handModel * dynamicTilt * Matrix4.CreateTranslation(procAnimOffset);
                    handItemEntity.SetState(held.Type, held.Volume, false);
                }
                else
                {
                    // --- ПУСТАЯ РУКА (Legacy Style) ---
                    // Вытянутая форма (0.25, 0.7, 0.25), позиция справа снизу
                    handModel = Matrix4.CreateScale(0.25f, 0.7f, 0.25f) *
                                Matrix4.CreateRotationZ(MathHelper.DegreesToRadians(-15) + (swingAngle * 1.2f)) *
                                Matrix4.CreateRotationX(MathHelper.DegreesToRadians(-70) + (swingAngle * 0.5f)) *
                                Matrix4.CreateRotationY(MathHelper.DegreesToRadians(-10)) *
                                Matrix4.CreateTranslation(0.6f, -0.6f + (swingAngle * 0.3f), -0.7f - (swingAngle * 0.5f));

                    handModel = handModel * dynamicTilt * Matrix4.CreateTranslation(procAnimOffset);

                    // Используем блок досок как болванку формы, но текстура подменится на кожу!
                    handItemEntity.SetState(BlockType.PLANKS, 0, true);
                }

                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref handProj);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref handView);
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

        private bool DrawCycleButton(string label, string[] options, ref int index, float x, float y, float w, float h)
        {
            string text = $"{label}: {options[index]}";
            bool hover = MouseState.Position.X >= x && MouseState.Position.X <= x + w && MouseState.Position.Y >= y && MouseState.Position.Y <= y + h;

            uiRenderer.DrawRect(x, y, w, h, hover ? new Vector3(0.3f) : new Vector3(0.15f), 1.0f);
            uiRenderer.DrawRect(x - 2, y - 2, w + 4, h + 4, new Vector3(0.3f, 0.2f, 0.1f), 1.0f); // Outline

            textRenderer.UpdateText(text);
            textRenderer.Render(x + 15, y + 15, 0.45f, uiRenderer.GetProjection());

            if (hover && MouseState.IsButtonPressed(MouseButton.Left))
            {
                audio.PlayClick();
                index = (index + 1) % options.Length;
                return true;
            }
            return false;
        }

        private void ApplySettingsLogic()
        {
            // Apply window/resolution
            string[] resOpts = { "800x600", "1280x720", "1600x900", "1920x1080" };
            string[] resParts = resOpts[Settings.ResolutionIndex].Split('x');
            int w = int.Parse(resParts[0]);
            int h = int.Parse(resParts[1]);

            if (Settings.WindowMode == 2) { WindowState = WindowState.Fullscreen; }
            else if (Settings.WindowMode == 1) { WindowState = WindowState.Normal; WindowBorder = WindowBorder.Hidden; ClientSize = new Vector2i(w, h); CenterWindow(); }
            else { WindowState = WindowState.Normal; WindowBorder = WindowBorder.Resizable; ClientSize = new Vector2i(w, h); CenterWindow(); }

            UpdateFrequency = Settings.MaxFPS > 0 ? Settings.MaxFPS : 0;
        }

        private void RenderSettings()
        {
            uiRenderer.Prepare();
            if (previousState == GameState.MainMenu) uiRenderer.DrawTiledBackground(Size.X, Size.Y);
            else uiRenderer.DrawRect(0, 0, Size.X, Size.Y, new Vector3(0), 0.7f);

            float padding = 50f;
            float leftPanelW = 250f;
            float panelH = Size.Y - padding * 2;
            float rightPanelW = Size.X - leftPanelW - padding * 3;
            float rightPanelX = padding * 2 + leftPanelW;

            uiRenderer.DrawRect(padding, padding, leftPanelW, panelH, new Vector3(0.15f), 0.9f);

            textRenderer.UpdateText("SETTINGS");
            textRenderer.Render(padding + 20, padding + 20, 0.8f, uiRenderer.GetProjection());

            float tabY = padding + 80;
            if (DrawTabButton("Graphics", padding + 10, tabY, leftPanelW - 20, 40, activeSettingsTab == 0)) activeSettingsTab = 0; tabY += 45;
            if (DrawTabButton("Window", padding + 10, tabY, leftPanelW - 20, 40, activeSettingsTab == 1)) activeSettingsTab = 1; tabY += 45;
            if (DrawTabButton("Gameplay", padding + 10, tabY, leftPanelW - 20, 40, activeSettingsTab == 2)) activeSettingsTab = 2; tabY += 45;
            if (DrawTabButton("Controls", padding + 10, tabY, leftPanelW - 20, 40, activeSettingsTab == 3)) activeSettingsTab = 3; tabY += 45;
            if (DrawTabButton("Audio", padding + 10, tabY, leftPanelW - 20, 40, activeSettingsTab == 4)) activeSettingsTab = 4; tabY += 45;
            if (DrawTabButton("UI", padding + 10, tabY, leftPanelW - 20, 40, activeSettingsTab == 5)) activeSettingsTab = 5;

            if (DrawButton("Apply", padding + 10, padding + panelH - 120, leftPanelW - 20, 50))
            {
                Settings.Save();
                ApplySettingsLogic();
            }

            if (DrawButton("Back", padding + 10, padding + panelH - 60, leftPanelW - 20, 50))
            {
                Settings.Save();
                ApplySettingsLogic();
                CurrentState = previousState;
            }

            uiRenderer.DrawRect(rightPanelX, padding, rightPanelW, panelH, new Vector3(0.1f), 0.9f);
            float itemY = padding + 10;

            if (activeSettingsTab == 0) // GRAPHICS
            {
                DrawSettingBox("Render Distance", $"View distance: {Settings.RenderDistance} chunks.", rightPanelX + 30, itemY, rightPanelW - 60, 80);
                DrawSettingSlider(Settings.RenderDistance, Settings.MinRenderDistance, Settings.MaxRenderDistance, rightPanelX + rightPanelW - 250, itemY + 15, true, (v) => Settings.RenderDistance = (int)v);
                itemY += 100;

                DrawSettingBox("Clouds Mode", "Select cloud rendering mode", rightPanelX + 30, itemY, rightPanelW - 60, 90);
                float cbX = rightPanelX + 60; float cbY = itemY + 50;
                if (DrawSettingCheckbox("3D Clouds", cbX, cbY, Settings.CloudMode == 2)) Settings.CloudMode = 2;
                if (DrawSettingCheckbox("2D Clouds", cbX + 160, cbY, Settings.CloudMode == 1)) Settings.CloudMode = 1;
                if (DrawSettingCheckbox("Off", cbX + 320, cbY, Settings.CloudMode == 0)) Settings.CloudMode = 0;
                itemY += 110;
            }
            else if (activeSettingsTab == 1) // WINDOW
            {
                string[] winModes = { "Windowed", "Borderless", "Fullscreen" };
                DrawCycleButton("Mode", winModes, ref Settings.WindowMode, rightPanelX + 30, itemY, 400, 50); itemY += 80;

                string[] resModes = { "800x600", "1280x720", "1600x900", "1920x1080" };
                DrawCycleButton("Resolution", resModes, ref Settings.ResolutionIndex, rightPanelX + 30, itemY, 400, 50); itemY += 80;

                DrawSettingBox("Max FPS", $"Current: {(Settings.MaxFPS == 0 ? "Unlimited" : Settings.MaxFPS.ToString())}", rightPanelX + 30, itemY, rightPanelW - 60, 80);
                DrawSettingSlider(Settings.MaxFPS, 0, 240, rightPanelX + rightPanelW - 250, itemY + 15, true, (v) => Settings.MaxFPS = (int)v);
            }
            else if (activeSettingsTab == 2) // GAMEPLAY
            {
                DrawSettingBox("Field of View", $"FOV: {(int)Settings.FOV}", rightPanelX + 30, itemY, rightPanelW - 60, 80);
                DrawSettingSlider(Settings.FOV, 50f, 110f, rightPanelX + rightPanelW - 250, itemY + 15, true, (v) => Settings.FOV = v);
                itemY += 100;

                DrawSettingBox("View Bobbing", "Camera sway while walking", rightPanelX + 30, itemY, rightPanelW - 60, 90);
                if (DrawSettingCheckbox("Enable Bobbing", rightPanelX + 60, itemY + 52, Settings.ViewBobbing)) { Settings.ViewBobbing = !Settings.ViewBobbing; Settings.Save(); }
                itemY += 110;
            }
            else if (activeSettingsTab == 3) // CONTROLS
            {
                DrawSettingBox("Sensitivity", $"Speed: {Settings.Sensitivity:0.0}", rightPanelX + 30, itemY, rightPanelW - 60, 80);
                DrawSettingSlider(Settings.Sensitivity, 0.1f, 2.0f, rightPanelX + rightPanelW - 250, itemY + 15, false, (v) => Settings.Sensitivity = v);
                itemY += 100;

                DrawSettingBox("Invert Mouse", "Change mouse axis directions", rightPanelX + 30, itemY, rightPanelW - 60, 90);
                if (DrawSettingCheckbox("Invert Y", rightPanelX + 60, itemY + 52, Settings.InvertMouseY)) Settings.InvertMouseY = !Settings.InvertMouseY;
                if (DrawSettingCheckbox("Invert X", rightPanelX + 220, itemY + 52, Settings.InvertMouseX)) Settings.InvertMouseX = !Settings.InvertMouseX;
                itemY += 110;
            }
            else if (activeSettingsTab == 4) // AUDIO
            {
                DrawSettingBox("Master Volume", $"{(int)(Settings.MasterVolume * 100)}%", rightPanelX + 30, itemY, rightPanelW - 60, 80);
                DrawSettingSlider(Settings.MasterVolume, 0.0f, 1.0f, rightPanelX + rightPanelW - 250, itemY + 15, false, (v) => Settings.MasterVolume = v); itemY += 100;

                DrawSettingBox("Music Volume", $"{(int)(Settings.MusicVolume * 100)}%", rightPanelX + 30, itemY, rightPanelW - 60, 80);
                DrawSettingSlider(Settings.MusicVolume, 0.0f, 1.0f, rightPanelX + rightPanelW - 250, itemY + 15, false, (v) => Settings.MusicVolume = v); itemY += 100;

                DrawSettingBox("SFX Volume", $"{(int)(Settings.SoundVolume * 100)}%", rightPanelX + 30, itemY, rightPanelW - 60, 80);
                DrawSettingSlider(Settings.SoundVolume, 0.0f, 1.0f, rightPanelX + rightPanelW - 250, itemY + 15, false, (v) => Settings.SoundVolume = v);
            }
            else if (activeSettingsTab == 5) // UI
            {
                string[] uiScales = new string[] { "Small", "Medium", "Big" };
                DrawCycleButton("UI Scale", uiScales, ref Settings.UIScaleIndex, rightPanelX + 30, itemY, 400, 50);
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
            // Загружаем погоду
            var (ri, wt, nwt, ws) = SaveManager.LoadWeatherData(currentWorldFolder);
            worldTime.SetWeatherState(ri, wt, nwt, ws);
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
                world.RenderSolid(shader, viewProj, camera.position, globalTextureArray, hzbManager);
                world.RenderTransparent(shader, viewProj, camera.position, globalTextureArray, hzbManager);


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

                SaveManager.UpdateWorldData(currentWorldFolder, savedWorlds[selectedWorldIndex].Name, currentSeed, worldTime.CurrentTime, worldTime);
            }

            // Глушим дождь при выходе
            rainSoundAccumulator = 0f;
            audio.StopRainImmediate();
            weatherRenderer.ResetParticles();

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

            // Затемнение фона
            uiRenderer.DrawRect(0, 0, sw, sh, new Vector3(0, 0, 0), 0.6f);

            // Размеры основного окна
            float winW = 860; float winH = 540;
            float winX = cx - winW / 2; float winY = cy - winH / 2;

            // Деревянный фон (заменяем menu_bg)
            uiRenderer.RenderQuad(winX, winY, winW, winH, uiRenderer.TexBackground, new Vector3(0.6f), 1.0f, new Vector2(winW / 64f, winH / 64f));

            // Центральная панель-ограничитель
            float panelW = 460; float panelH = 460;
            float panelX = cx - panelW / 2; float panelY = cy - panelH / 2;
            uiRenderer.RenderQuad(panelX, panelY, panelW, panelH, uiRenderer.TexPanelMedium, Vector3.One, 1.0f, new Vector2(1, 1));

            textRenderer.UpdateText("Milstone");
            textRenderer.Render(cx - 70, winY + 25, 0.6f, uiRenderer.GetProjection());

            float slotSize = 80;
            float inX = winX + 70; float inY = cy - slotSize / 2;
            float outX = winX + winW - 70 - slotSize; float outY = cy - slotSize / 2;

            // INPUT
            textRenderer.UpdateText("Input (Seeds)");
            textRenderer.Render(inX - 25, inY - 30, 0.4f, uiRenderer.GetProjection());
            uiRenderer.RenderQuad(inX, inY, slotSize, slotSize, uiRenderer.TexSlot, Vector3.One, 1.0f, new Vector2(1, 1));
            if (tomolkaInput != null)
            {
                uiRenderer.RenderIcon3D(inX + 10, inY + 10, slotSize - 20, tomolkaInput, globalTextureArray);
                textRenderer.UpdateText(tomolkaInput.Count.ToString());
                textRenderer.Render(inX + 5, inY + 5, 0.5f, uiRenderer.GetProjection());
            }

            // OUTPUT (ТЕКСТ ИСПРАВЛЕН)
            textRenderer.UpdateText("Output (Sack)");
            textRenderer.Render(outX - 15, outY - 30, 0.4f, uiRenderer.GetProjection());
            uiRenderer.RenderQuad(outX, outY, slotSize, slotSize, uiRenderer.TexSlot, Vector3.One, 1.0f, new Vector2(1, 1));
            if (tomolkaOutput != null)
            {
                uiRenderer.RenderIcon3D(outX + 10, outY + 10, slotSize - 20, tomolkaOutput, globalTextureArray);
                if (tomolkaOutput.Type == BlockType.LEATHER_SACK)
                {
                    textRenderer.UpdateText($"{tomolkaOutput.Volume}g/5700g");
                    textRenderer.Render(outX - 10, outY + slotSize + 10, 0.35f, uiRenderer.GetProjection());
                }
            }

            // --- MILLSTONE VISUALS ---
            float millRadius = 160f;
            float holeRadius = 35f;

            // 1. Отрисовка блока, на котором стоят жернова (чуть больше самого камня)
            int baseLayer = EarthBound.World.Blocks.BlocksManager.GetBlock(activeTomolkaBaseBlock).GetTextureLayer(Faces.TOP, 0);
            uiRenderer.DrawTexturedCircleArray(cx, cy, millRadius + 15f, globalTextureArray, baseLayer, new Vector3(0.7f), 1.0f);

            // === ЛИМИТ ВЫЛЕТА (ОБРЕЗКА ПИКСЕЛЕЙ) ===
            GL.Enable(EnableCap.ScissorTest);
            int sY = (int)(sh - (panelY + panelH)); // В OpenGL отсчет Y снизу вверх!
            GL.Scissor((int)panelX, sY, (int)panelW, (int)panelH);

            // 2. Брызги муки (пикселями, а не кругами)
            foreach (var splat in t_splats)
            {
                float alpha = Math.Min(1.0f, splat.Amount / 15f);
                int numPixels = (int)splat.Size * 2;

                Random prng = new Random((int)(splat.Pos.X * 1000 + splat.Pos.Y));
                for (int i = 0; i < numPixels; i++)
                {
                    float px = splat.Pos.X + ((float)prng.NextDouble() - 0.5f) * splat.Size;
                    float py = splat.Pos.Y + ((float)prng.NextDouble() - 0.5f) * splat.Size;
                    uiRenderer.DrawRect(px, py, 4f, 4f, new Vector3(0.95f, 0.95f, 0.9f), alpha);
                }
            }
            GL.Disable(EnableCap.ScissorTest); // Отключаем лимит, чтобы рисовать остальное
            // ========================================

            // 3. Millstone Base (shadow)
            uiRenderer.DrawTexturedCircle(cx + 8, cy + 8, millRadius, uiRenderer.TexStone, new Vector3(0.3f), 1.0f, 0f);
            // 4. Millstone Top
            uiRenderer.DrawTexturedCircle(cx, cy, millRadius, uiRenderer.TexStone, Vector3.One, 1.0f, t_millRotation);
            // 5. Center Hole
            uiRenderer.DrawCircle(cx, cy, holeRadius, new Vector3(0.05f), 1.0f);

            if (t_seedsInside > 0)
            {
                float seedRad = Math.Min(holeRadius * 0.9f, (t_seedsInside / 100f) * holeRadius);
                uiRenderer.DrawTexturedCircle(cx, cy, seedRad, uiRenderer.TexSeeds, Vector3.One, 1.0f, t_millRotation * 0.4f);
            }
            if (t_flourInside > 0)
            {
                float flourRad = Math.Min(holeRadius * 0.95f, (t_flourInside / 200f) * holeRadius);
                uiRenderer.DrawTexturedCircle(cx, cy, flourRad, uiRenderer.TexFlour, Vector3.One, 0.9f, -t_millRotation * 0.2f);
            }

            // 6. Handle
            Vector2 handlePos = new Vector2(
                cx + MathF.Cos(t_millRotation) * (millRadius - 30f),
                cy + MathF.Sin(t_millRotation) * (millRadius - 30f)
            );
            uiRenderer.DrawTexturedCircle(handlePos.X + 4, handlePos.Y + 4, 20f, uiRenderer.TexWood, new Vector3(0.3f), 1.0f, t_millRotation);
            uiRenderer.DrawTexturedCircle(handlePos.X, handlePos.Y, 20f, uiRenderer.TexWood, Vector3.One, 1.0f, t_millRotation);

            // --- HUD ---
            float scale = 3.0f;
            float hudW = 182 * scale;
            float hudH = 22 * scale;
            float hudX = cx - hudW / 2;
            float hudY = winY + winH + 10;

            uiRenderer.RenderQuad(hudX, hudY, hudW, hudH, uiRenderer.TexHotbar, Vector3.One, 1.0f, new Vector2(1, 1));
            float selX = hudX + (3 * scale) + (selectedHotbarSlot * 20 * scale);
            float selY = hudY + (3 * scale);
            uiRenderer.DrawRect(selX, selY, 16 * scale, 16 * scale, new Vector3(1, 1, 1), 0.25f);

            for (int i = 0; i < InventorySystem.HOTBAR_SIZE; i++)
            {
                ItemStack stack = inventory.GetStack(i);
                float ix = hudX + (3 * scale) + (i * 20 * scale);
                float iy = hudY + (3 * scale);
                if (stack != null)
                {
                    uiRenderer.RenderIcon3D(ix, iy, 16 * scale, stack, globalTextureArray);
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

            // Новые размеры окна
            float winW = 860; float winH = 540;
            float winX = cx - winW / 2; float winY = cy - winH / 2;

            // Новые позиции слотов
            float slotSize = 80;
            float inX = winX + 70; float inY = cy - slotSize / 2;
            float outX = winX + winW - 70 - slotSize; float outY = cy - slotSize / 2;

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