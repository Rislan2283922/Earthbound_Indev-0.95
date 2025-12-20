using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using Minecraft_Clone_Tutorial_Series_videoproj.UI;
using Minecraft_Clone_Tutorial_Series_videoproj.World;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;

namespace Minecraft_Clone_Tutorial_Series_videoproj
{
    internal class Game : GameWindow
    {
        ShaderProgram shader;
        Camera camera;
        WorldClass world;
        UIRenderer uiRenderer;
        TextRenderer textRenderer;

        bool isGameLoaded = false;

        double frameTime = 0;
        int fps = 0;
        int frames = 0;

        public Game(int width, int height)
            : base(GameWindowSettings.Default, new NativeWindowSettings()
            {
                ClientSize = new Vector2i(width, height),
                Title = "Earthbound",
                NumberOfSamples = 0,
            })
        {
            this.VSync = VSyncMode.Off;
            CenterWindow(new Vector2i(width, height));
        }

        protected override void OnLoad()
        {
            base.OnLoad();

            GL.Enable(EnableCap.DepthTest);
            GL.Enable(EnableCap.CullFace);

            // ИСПРАВЛЕНО: TriangleFace вместо CullFaceMode
            GL.CullFace(TriangleFace.Back);

            GL.ClearColor(0.5f, 0.7f, 1f, 1f);

            shader = new ShaderProgram("Default.vert", "Default.frag");
            uiRenderer = new UIRenderer();
            textRenderer = new TextRenderer(Size.X, Size.Y);

            world = new WorldClass();

            camera = new Camera(Size.X, Size.Y, Vector3.Zero);
            CursorState = CursorState.Grabbed;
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

            if (!isGameLoaded)
            {
                bool finished = world.GenerateSpawnArea(8);

                if (finished)
                {
                    Vector3 spawnPos = new Vector3(0, 200, 0);
                    while (world.GetBlock(spawnPos) == BlockType.AIR && spawnPos.Y > 0)
                    {
                        spawnPos.Y -= 1;
                    }
                    spawnPos.Y += 2;
                    camera.position = spawnPos;

                    isGameLoaded = true;
                    world.BuildAllMeshes();
                }
            }
            else
            {
                camera.Update(KeyboardState, MouseState, args, world);
                world.UpdateChunksAroundPlayer(camera.position, 8);
            }
        }

        protected override void OnRenderFrame(FrameEventArgs args)
        {
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

            if (!isGameLoaded)
            {
                float progress = world.GetLoadingProgress();
                uiRenderer.RenderLoadingScreen(progress);
                textRenderer.UpdateText($"Generating World... {(int)(progress * 100)}%");
                textRenderer.Render(new Vector2(0.3f, 0.4f), 1.0f);
            }
            else
            {
                shader.Bind();
                Matrix4 model = Matrix4.Identity;
                Matrix4 view = camera.GetViewMatrix();
                Matrix4 proj = camera.GetProjectionMatrix();

                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "view"), true, ref view);
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), true, ref proj);

                world.Render(shader);

                string stats = $"FPS: {fps} | XYZ: {(int)camera.position.X} {(int)camera.position.Y} {(int)camera.position.Z}";
                textRenderer.UpdateText(stats);
                textRenderer.Render(new Vector2(0.01f, 0.01f), 0.5f);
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