using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace EarthBound.Graphics
{
    public class SkyRenderer
    {
        private VAO vao;
        private VBO vbo;
        private ShaderProgram shader; // We will use a simple shader for sky
        private int textureSun, textureMoon, textureStars;

        public SkyRenderer()
        {
            // Create simple shader for unlit textures
            shader = new ShaderProgram("UI.vert", "UI.frag"); // Reuse UI shader as it is simple (pos + tex)

            float[] quad = {
                -100f, -100f, 0, 0,
                 100f, -100f, 1, 0,
                 100f,  100f, 1, 1,
                -100f,  100f, 0, 1
            };

            vao = new VAO();
            vao.Bind();
            vbo = new VBO(new System.Collections.Generic.List<Vector3>());
            // Reuse logic manually or use VBO raw
            int vboID = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ArrayBuffer, vboID);
            GL.BufferData(BufferTarget.ArrayBuffer, quad.Length * sizeof(float), quad, BufferUsageHint.StaticDraw);

            GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 0);
            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 2 * sizeof(float));
            GL.EnableVertexAttribArray(1);
            vao.Unbind();

            textureSun = CreateCircleTexture(255, 255, 200, 255); // Yellowish
            textureMoon = CreateCircleTexture(200, 200, 200, 255); // Grayish
            textureStars = CreateStarTexture();
        }

        public void Render(Camera cam, World.WorldTime time)
        {
            GL.Disable(EnableCap.DepthTest);
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

            shader.Bind();

            // Skybox rotation follows player but ignores translation
            // But here we draw sun/moon as billboards

            Matrix4 view = cam.GetViewMatrix();
            // Remove translation from view to make sky static relative to player pos
            view.Row3 = new Vector4(0, 0, 0, 1);

            Matrix4 proj = cam.GetProjectionMatrix();

            // 1. STARS (Rotate with time)
            if (time.StarAlpha > 0.01f)
            {
                Matrix4 model = Matrix4.CreateRotationZ(time.CurrentTime * 0.005f); // Slowly rotate stars
                Matrix4 final = model * view * proj;

                // Hack: Pass matrix to UI shader logic (UI shader uses 'projection' uniform)
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), false, ref final);
                GL.Uniform3(GL.GetUniformLocation(shader.ID, "colorTint"), Vector3.One);
                GL.Uniform1(GL.GetUniformLocation(shader.ID, "alpha"), time.StarAlpha);

                GL.BindTexture(TextureTarget.Texture2D, textureStars);
                vao.Bind();
                GL.DrawArrays(PrimitiveType.TriangleFan, 0, 4);
            }

            // 2. SUN & MOON
            // Orbit radius
            float radius = 50.0f;

            // Calculate Sun Position based on angle
            // Rotate around Z axis (East-West)
            Vector3 sunPos = new Vector3(
                MathF.Cos(time.SunAngle) * radius,
                MathF.Sin(time.SunAngle) * radius,
                0 // Centered on Z for now, or tilt slightly
            );

            // Draw Sun
            DrawCelestialBody(sunPos, view, proj, textureSun, 15.0f, Vector3.One);

            // Draw Moon (Opposite side)
            DrawCelestialBody(-sunPos, view, proj, textureMoon, 12.0f, Vector3.One);

            vao.Unbind();
            GL.Enable(EnableCap.DepthTest);
        }

        private void DrawCelestialBody(Vector3 pos, Matrix4 view, Matrix4 proj, int texID, float size, Vector3 color)
        {
            // Billboard logic: Face the camera
            // Since we stripped translation from view, camera is at (0,0,0)

            // LookAt from pos to 0,0,0
            Matrix4 billboard = Matrix4.LookAt(pos, Vector3.Zero, Vector3.UnitY).Inverted();

            // Scale and Translate
            Matrix4 model = Matrix4.CreateScale(size) * billboard;

            Matrix4 final = model * view * proj;

            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "projection"), false, ref final);
            GL.Uniform3(GL.GetUniformLocation(shader.ID, "colorTint"), color);
            GL.Uniform1(GL.GetUniformLocation(shader.ID, "alpha"), 1.0f);

            GL.BindTexture(TextureTarget.Texture2D, texID);
            GL.DrawArrays(PrimitiveType.TriangleFan, 0, 4);
        }

        private int CreateCircleTexture(int r, int g, int b, int a)
        {
            int size = 64;
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics gfx = Graphics.FromImage(bmp))
            {
                gfx.Clear(Color.Transparent);
                gfx.FillEllipse(new SolidBrush(Color.FromArgb(a, r, g, b)), 2, 2, size - 4, size - 4);
            }
            return LoadBmp(bmp);
        }

        private int CreateStarTexture()
        {
            int size = 512;
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics gfx = Graphics.FromImage(bmp))
            {
                gfx.Clear(Color.Transparent);
                Random rnd = new Random();
                for (int i = 0; i < 400; i++)
                {
                    int x = rnd.Next(size);
                    int y = rnd.Next(size);
                    int s = rnd.Next(1, 3);
                    gfx.FillRectangle(Brushes.White, x, y, s, s);
                }
            }
            return LoadBmp(bmp);
        }

        private int LoadBmp(Bitmap bmp)
        {
            int id = GL.GenTexture();
            GL.BindTexture(TextureTarget.Texture2D, id);
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, bmp.Width, bmp.Height, 0, OpenTK.Graphics.OpenGL4.PixelFormat.Bgra, PixelType.UnsignedByte, data.Scan0);
            bmp.UnlockBits(data);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
            return id;
        }
    }
}