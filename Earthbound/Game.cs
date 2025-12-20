using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using Minecraft_Clone_Tutorial_Series_videoproj.UI;
using Minecraft_Clone_Tutorial_Series_videoproj.World;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;

namespace Minecraft_Clone_Tutorial_Series_videoproj
{
    // Game States
    enum GameState { Preparing, Generating, BuildingMeshes, Playing }

    internal class Game : GameWindow
    {
        ShaderProgram shader;
        Camera camera;
        WorldClass world;
        UIRenderer uiRenderer;
        TextRenderer textRenderer;

        GameState currentState = GameState.Preparing;
        float loadProgress = 0f;
        int chunksToGenTotal = 0;

        // FPS Counter
        double frameTimeAccumulator = 0;
        int frameCount = 0;
        string fpsText = "FPS: 0";

        public Game(int width, int height)
            : base(GameWindowSettings.Default, new NativeWindowSettings()
            {
                Size = new Vector2i(width, height),
                Title = "Earthbound",
                NumberOfSamples = 0 // Disable MSAA for pixel art look
            })
        {
            CenterWindow(new Vector2i(width, height));
        }

        protected override void OnLoad()
        {
            base.OnLoad();

            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace);
            GL.CullFace(CullFaceMode.Back);
            GL.ClearColor(0.5f, 0.7f, 1f, 1f);

            shader = new ShaderProgram("Default.vert", "Default.frag");
            uiRenderer = new UIRenderer();
            textRenderer = new TextRenderer(Size.X, Size.Y);

            // Initialize World (Empty)
            world = new WorldClass();
            chunksToGenTotal = world.TotalChunks;

            // Spawn player high up in the middle
            float mid = (world.TotalChunksRoot * Chunk.SIZE) / 2f;
            camera = new Camera(Size.X, Size.Y, new Vector3(mid, 100, mid));

            CursorState = CursorState.Grabbed;
        }

        protected override void OnUpdateFrame(FrameEventArgs args)
        {
            base.OnUpdateFrame(args);

            // FPS Calculation
            frameTimeAccumulator += args.Time;
            frameCount++;
            if (frameTimeAccumulator >= 1.0)
            {
                fpsText = $"FPS: {frameCount}";
                frameCount = 0;
                frameTimeAccumulator = 0;
            }

            switch (currentState)
            {
                case GameState.Preparing:
                    // Delay 1 frame to show loading screen start
                    currentState = GameState.Generating;
                    break;

                case GameState.Generating:
                    bool genDone = world.GenerateStep();
                    loadProgress = (float)world.ChunksGenerated / chunksToGenTotal * 0.5f; // First 50%

                    if (genDone)
                    {
                        currentState = GameState.BuildingMeshes;
                        world.ResetGenIndex(); // Reset for mesh pass
                    }
                    break;

                case GameState.BuildingMeshes:
                    bool meshDone = world.BuildMeshStep();
                    loadProgress = 0.5f + ((float)world.ChunksGenerated / chunksToGenTotal * 0.5f); // 50% to 100%

                    if (meshDone)
                    {
                        currentState = GameState.Playing;
                        camera.position.Y = 100; // Reset height to be safe
                    }
                    break;

                case GameState.Playing:
                    camera.Update(KeyboardState, MouseState, args, world); // Pass world for collision
                    break;
            }
        }

        protected override void OnRenderFrame(FrameEventArgs args)
        {
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

            if (currentState != GameState.Playing)
            {
                // LOADING SCREEN
                string status = currentState == GameState.Preparing ? "Preparing..." :
                                currentState == GameState.Generating ? "Generating Terrain..." : "Building Meshes...";

                uiRenderer.RenderLoadingScreen(loadProgress);

                // Render Text
                textRenderer.UpdateText($"{status} {(int)(loadProgress * 100)}%");
                textRenderer.Render(new Vector2(0f, 0f), 1.0f); // Centered text
            }
            else
            {
                // GAME WORLD
                Matrix4 model = Matrix4.Identity;
                Matrix4 view = camera.GetViewMatrix();
                Matrix4 projection = camera.GetProjectionMatrix();

                shader.Bind();
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref view);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref projection);

                world.Render(shader, camera);

                // HUD (FPS & Coords)
                string coordText = $"X: {(int)camera.position.X} Y: {(int)camera.position.Y} Z: {(int)camera.position.Z}";

                // Top Right (Simulated by positioning)
                textRenderer.UpdateText(fpsText);
                textRenderer.Render(new Vector2(0.7f, 0.8f), 0.5f);

                textRenderer.UpdateText(coordText);
                textRenderer.Render(new Vector2(0.6f, 0.7f), 0.4f);
            }

            Context.SwapBuffers();
        }

        protected override void OnResize(ResizeEventArgs e)
        {
            base.OnResize(e);
            GL.Viewport(0, 0, e.Width, e.Height);
            camera.UpdateSize(e.Width, e.Height);
        }
    }
}