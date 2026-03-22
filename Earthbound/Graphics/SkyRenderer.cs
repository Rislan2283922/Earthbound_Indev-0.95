using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

namespace EarthBound.Graphics
{
    public class SkyRenderer
    {
        // --- Sky gradient fullscreen quad ---
        private int skyVao, skyVbo;
        private ShaderProgram skyShader;

        // --- Sun / Moon quad ---
        private VAO vaoQuad;
        private ShaderProgram celestialShader;
        private int textureSun, textureMoon, textureStars;
        private int vboID;

        // --- 2D Clouds ---
        private Texture textureClouds2D;

        public SkyRenderer()
        {
            // ---- 1. Sky fullscreen quad (-1..1 NDC) ----
            float[] skyVerts = {
                -1f, -1f,
                 1f, -1f,
                 1f,  1f,
                -1f,  1f
            };

            skyVao = GL.GenVertexArray();
            GL.BindVertexArray(skyVao);
            skyVbo = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ArrayBuffer, skyVbo);
            GL.BufferData(BufferTarget.ArrayBuffer, skyVerts.Length * sizeof(float), skyVerts, BufferUsageHint.StaticDraw);
            GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 2 * sizeof(float), 0);
            GL.EnableVertexAttribArray(0);
            GL.BindVertexArray(0);

            skyShader = new ShaderProgram("Sky.vert", "Sky.frag");

            // ---- 2. Celestial quad (Sun/Moon/Stars) ----
            float[] quad = {
                -0.5f, -0.5f, 0, 0,
                 0.5f, -0.5f, 1, 0,
                 0.5f,  0.5f, 1, 1,
                -0.5f,  0.5f, 0, 1
            };

            vaoQuad = new VAO();
            vaoQuad.Bind();
            vboID = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ArrayBuffer, vboID);
            GL.BufferData(BufferTarget.ArrayBuffer, quad.Length * sizeof(float), quad, BufferUsageHint.StaticDraw);
            GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 0);
            GL.EnableVertexAttribArray(0);
            GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, 4 * sizeof(float), 2 * sizeof(float));
            GL.EnableVertexAttribArray(1);
            vaoQuad.Unbind();

            celestialShader = new ShaderProgram("UI.vert", "UI.frag");

            // Пробуем загрузить текстуры из файлов, иначе генерируем
            textureSun = TryLoadTexture("assets/textures/environment/sky/sun.png") ?? CreateSunTexture();
            textureMoon = TryLoadTexture("assets/textures/environment/sky/moon.png") ?? CreateMoonTexture();
            textureStars = CreateStarTexture();

            textureClouds2D = new Texture("textures/clouds2d.png");
        }

        public void Render(Camera cam, World.WorldTime time)
        {
            GL.Disable(EnableCap.DepthTest);
            GL.Disable(EnableCap.CullFace);
            GL.Disable(EnableCap.Blend);

            // ======================================================
            // 1. SKY GRADIENT + ATMOSPHERIC SCATTERING
            // ======================================================
            GL.BindVertexArray(skyVao);
            skyShader.Bind();

            // Восстанавливаем направления лучей через inverse(proj * view_noTrans)
            Matrix4 view = cam.GetViewMatrix();
            view.Row3 = new Vector4(0, 0, 0, 1);
            Matrix4 proj = cam.GetProjectionMatrix();
            Matrix4 viewProj = view * proj;
            viewProj.Invert();

            GL.UniformMatrix4(GL.GetUniformLocation(skyShader.ID, "invViewProj"), false, ref viewProj);

            // Цвета зависят от времени суток
            Vector3 zenith, horizon, ground;
            GetSkyColors(time, out zenith, out horizon, out ground);

            GL.Uniform3(GL.GetUniformLocation(skyShader.ID, "skyColorZenith"), zenith);
            GL.Uniform3(GL.GetUniformLocation(skyShader.ID, "skyColorHorizon"), horizon);
            GL.Uniform3(GL.GetUniformLocation(skyShader.ID, "skyColorGround"), ground);

            // Направление к солнцу из угла
            Vector3 sunDir = new Vector3(
                MathF.Cos(time.SunAngle),
                MathF.Sin(time.SunAngle),
                0f
            );
            GL.Uniform3(GL.GetUniformLocation(skyShader.ID, "sunDirection"), sunDir);

            // Цвет свечения солнца: белый днём, оранжево-красный на закате/рассвете
            Vector3 sunGlowColor = GetSunGlowColor(time);
            float sunIntensity = Math.Clamp(MathF.Sin(time.SunAngle), 0f, 1f);
            GL.Uniform3(GL.GetUniformLocation(skyShader.ID, "sunColor"), sunGlowColor);
            GL.Uniform1(GL.GetUniformLocation(skyShader.ID, "sunIntensity"), sunIntensity);
            GL.Uniform1(GL.GetUniformLocation(skyShader.ID, "rainIntensity"), time.RainIntensity);

            GL.DrawArrays(PrimitiveType.TriangleFan, 0, 4);
            GL.BindVertexArray(0);

            // ======================================================
            // 2. STARS
            // ======================================================
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

            if (time.StarAlpha > 0.01f)
            {
                celestialShader.Bind();
                GL.BindTexture(TextureTarget.Texture2D, textureStars);
                vaoQuad.Bind();

                Matrix4[] faces = new Matrix4[]
                {
                    Matrix4.CreateTranslation(0, 0, -0.5f),
                    Matrix4.CreateRotationY(MathHelper.DegreesToRadians(90))  * Matrix4.CreateTranslation(-0.5f, 0, 0),
                    Matrix4.CreateRotationY(MathHelper.DegreesToRadians(180)) * Matrix4.CreateTranslation(0, 0, 0.5f),
                    Matrix4.CreateRotationY(MathHelper.DegreesToRadians(-90)) * Matrix4.CreateTranslation(0.5f, 0, 0),
                    Matrix4.CreateRotationX(MathHelper.DegreesToRadians(90))  * Matrix4.CreateTranslation(0, 0.5f, 0),
                    Matrix4.CreateRotationX(MathHelper.DegreesToRadians(-90)) * Matrix4.CreateTranslation(0, -0.5f, 0),
                };

                Matrix4 skyRot = Matrix4.CreateRotationY(time.CurrentTime * 0.002f);
                Matrix4 scale = Matrix4.CreateScale(300.0f);
                Matrix4 viewStar = cam.GetViewMatrix();
                viewStar.Row3 = new Vector4(0, 0, 0, 1);
                Matrix4 projStar = cam.GetProjectionMatrix();

                GL.Uniform3(GL.GetUniformLocation(celestialShader.ID, "colorTint"), Vector3.One);
                GL.Uniform1(GL.GetUniformLocation(celestialShader.ID, "alpha"), time.StarAlpha);
                GL.Uniform1(GL.GetUniformLocation(celestialShader.ID, "useArray"), 0);

                foreach (var faceMat in faces)
                {
                    Matrix4 model = faceMat * scale * skyRot;
                    Matrix4 final = model * viewStar * projStar;
                    GL.UniformMatrix4(GL.GetUniformLocation(celestialShader.ID, "projection"), false, ref final);
                    GL.DrawArrays(PrimitiveType.TriangleFan, 0, 4);
                }
            }

            // ======================================================
            // 3. 2D CLOUDS
            // ======================================================
            if (Settings.CloudMode == 1 && textureClouds2D != null)
            {
                celestialShader.Bind();
                GL.BindTexture(TextureTarget.Texture2D, textureClouds2D.ID);
                vaoQuad.Bind();
                GL.DepthMask(false);

                Matrix4 cloudScale = Matrix4.CreateScale(2000.0f);
                Matrix4 cloudRot = Matrix4.CreateRotationX(MathHelper.DegreesToRadians(90));
                Matrix4 cloudTrans = Matrix4.CreateTranslation(0, 160.0f, 0);

                Matrix4 viewC = cam.GetViewMatrix();
                viewC.Row3 = new Vector4(0, 0, 0, 1);
                Matrix4 projC = cam.GetProjectionMatrix();

                Matrix4 model = cloudScale * cloudRot * cloudTrans;
                Matrix4 final = model * viewC * projC;
                GL.UniformMatrix4(GL.GetUniformLocation(celestialShader.ID, "projection"), false, ref final);

                Vector3 cloudColor = Vector3.Lerp(time.GlobalLight, time.SkyColor, 0.4f);
                GL.Uniform3(GL.GetUniformLocation(celestialShader.ID, "colorTint"), cloudColor);
                GL.Uniform1(GL.GetUniformLocation(celestialShader.ID, "alpha"), MathHelper.Clamp(time.GlobalLight.X * 1.5f, 0.05f, 0.8f));
                GL.Uniform1(GL.GetUniformLocation(celestialShader.ID, "useArray"), 0);

                double timeOffset = time.CurrentTime * 0.003;
                float uvX = (float)((timeOffset - (cam.position.X / 1000.0 * 1.5)) % 1.0);
                float uvY = (float)((timeOffset - (cam.position.Z / 1000.0 * 1.5)) % 1.0);
                float uvScale = 1.5f;

                float[] scUVs = {
                    uvX,           uvY,
                    uvX + uvScale, uvY,
                    uvX + uvScale, uvY + uvScale,
                    uvX,           uvY + uvScale
                };
                GL.BindBuffer(BufferTarget.ArrayBuffer, vboID);
                GL.BufferSubData(BufferTarget.ArrayBuffer, 8 * sizeof(float), 8 * sizeof(float), scUVs);
                GL.DrawArrays(PrimitiveType.TriangleFan, 0, 4);

                float[] normalUVs = { 0, 0, 1, 0, 1, 1, 0, 1 };
                GL.BufferSubData(BufferTarget.ArrayBuffer, 8 * sizeof(float), 8 * sizeof(float), normalUVs);
                GL.DepthMask(true);
            }

            // ======================================================
            // 4. SUN & MOON
            // ======================================================
            {
                float orbitRadius = 60.0f;
                Matrix4 viewSM = cam.GetViewMatrix();
                viewSM.Row3 = new Vector4(0, 0, 0, 1);
                Matrix4 projSM = cam.GetProjectionMatrix();

                Vector3 sunPos = new Vector3(
                    MathF.Cos(time.SunAngle) * orbitRadius,
                    MathF.Sin(time.SunAngle) * orbitRadius,
                    0f
                );

                // Цвет солнца: белый днём, оранжевый на закате
                Vector3 sunTint = GetSunTint(time);
                DrawCelestialBody(sunPos, viewSM, projSM, textureSun, 15.0f, sunTint);
                DrawCelestialBody(-sunPos, viewSM, projSM, textureMoon, 12.0f, Vector3.One);
            }

            vaoQuad.Unbind();
            GL.Enable(EnableCap.CullFace);
            GL.Enable(EnableCap.DepthTest);
        }

        // ─── Sky color helpers ────────────────────────────────────────────────

        private void GetSkyColors(World.WorldTime time, out Vector3 zenith, out Vector3 horizon, out Vector3 ground)
        {
            // Ночь
            Vector3 zNight = new Vector3(0.02f, 0.02f, 0.08f);
            Vector3 hNight = new Vector3(0.05f, 0.05f, 0.15f);
            // Рассвет / Закат
            Vector3 zDawn = new Vector3(0.20f, 0.28f, 0.60f);
            Vector3 hDawn = new Vector3(0.95f, 0.45f, 0.15f);
            // День
            Vector3 zDay = new Vector3(0.28f, 0.55f, 1.00f);
            Vector3 hDay = new Vector3(0.62f, 0.82f, 1.00f);
            // "Земля" под горизонтом — чуть темнее горизонта
            Vector3 gDay = new Vector3(0.38f, 0.60f, 0.80f);
            Vector3 gNight = new Vector3(0.02f, 0.02f, 0.06f);

            float t = time.CurrentTime;

            if (t < 100f)
            {
                float f = t / 100f;
                zenith = Vector3.Lerp(zNight, zDawn, f);
                horizon = Vector3.Lerp(hNight, hDawn, f);
                ground = Vector3.Lerp(gNight, gDay, f);
            }
            else if (t < 200f)
            {
                float f = (t - 100f) / 100f;
                zenith = Vector3.Lerp(zDawn, zDay, f);
                horizon = Vector3.Lerp(hDawn, hDay, f);
                ground = gDay;
            }
            else if (t < 600f)
            {
                zenith = zDay;
                horizon = hDay;
                ground = gDay;
            }
            else if (t < 700f)
            {
                float f = (t - 600f) / 100f;
                zenith = Vector3.Lerp(zDay, zDawn, f);
                horizon = Vector3.Lerp(hDay, hDawn, f);
                ground = Vector3.Lerp(gDay, gNight, f);
            }
            else if (t < 800f)
            {
                float f = (t - 700f) / 100f;
                zenith = Vector3.Lerp(zDawn, zNight, f);
                horizon = Vector3.Lerp(hDawn, hNight, f);
                ground = Vector3.Lerp(gNight, gNight, f);
            }
            else
            {
                zenith = zNight;
                horizon = hNight;
                ground = gNight;
            }
        }

        private Vector3 GetSunGlowColor(World.WorldTime time)
        {
            float t = time.CurrentTime;
            // Закат / Рассвет — тёплый оранжево-красный
            Vector3 glowDay = new Vector3(1.0f, 0.95f, 0.80f);
            Vector3 glowSunset = new Vector3(1.0f, 0.40f, 0.10f);

            if (t < 100f) return Vector3.Lerp(glowSunset, glowDay, t / 100f);
            if (t < 200f) return glowDay;
            if (t < 600f) return glowDay;
            if (t < 700f) return Vector3.Lerp(glowDay, glowSunset, (t - 600f) / 100f);
            if (t < 800f) return glowSunset;
            return Vector3.Zero; // ночью нет свечения
        }

        private Vector3 GetSunTint(World.WorldTime time)
        {
            float t = time.CurrentTime;
            Vector3 white = new Vector3(1.0f, 0.98f, 0.90f);
            Vector3 orange = new Vector3(1.0f, 0.55f, 0.15f);

            if (t < 100f) return Vector3.Lerp(orange, white, t / 100f);
            if (t < 200f) return white;
            if (t < 600f) return white;
            if (t < 700f) return Vector3.Lerp(white, orange, (t - 600f) / 100f);
            if (t < 800f) return orange;
            return white;
        }

        // ─── Celestial body rendering ─────────────────────────────────────────

        private void DrawCelestialBody(Vector3 pos, Matrix4 view, Matrix4 proj, int texID, float size, Vector3 color)
        {
            Matrix4 billboard;
            if (MathF.Abs(pos.X) < 0.1f && MathF.Abs(pos.Z) < 0.1f)
                billboard = Matrix4.LookAt(pos, Vector3.Zero, Vector3.UnitZ).Inverted();
            else
                billboard = Matrix4.LookAt(pos, Vector3.Zero, Vector3.UnitY).Inverted();

            Matrix4 model = Matrix4.CreateScale(size) * billboard;
            Matrix4 final = model * view * proj;

            celestialShader.Bind();
            GL.UniformMatrix4(GL.GetUniformLocation(celestialShader.ID, "projection"), false, ref final);
            GL.Uniform3(GL.GetUniformLocation(celestialShader.ID, "colorTint"), color);
            GL.Uniform1(GL.GetUniformLocation(celestialShader.ID, "alpha"), 1.0f);
            GL.Uniform1(GL.GetUniformLocation(celestialShader.ID, "useArray"), 0);

            GL.BindTexture(TextureTarget.Texture2D, texID);
            vaoQuad.Bind();
            GL.DrawArrays(PrimitiveType.TriangleFan, 0, 4);
        }

        // ─── Texture loaders ──────────────────────────────────────────────────

        /// <summary>Загружает текстуру из файла. Возвращает null если файл не найден.</summary>
        private int? TryLoadTexture(string path)
        {
            try
            {
                if (!System.IO.File.Exists(path)) return null;
                Bitmap bmp = new Bitmap(path);
                return LoadBmp(bmp);
            }
            catch { return null; }
        }

        private int CreateSunTexture()
        {
            // Мягкое свечение без чёткого края — как настоящее солнце
            int size = 128;
            Bitmap bmp = new Bitmap(size, size);
            using (System.Drawing.Graphics gfx = System.Drawing.Graphics.FromImage(bmp))
            {
                gfx.Clear(Color.Transparent);
                // Радиальный градиент: центр ярко-белый, края прозрачные
                for (int py = 0; py < size; py++)
                    for (int px = 0; px < size; px++)
                    {
                        float dx = (px - size / 2f) / (size / 2f);
                        float dy = (py - size / 2f) / (size / 2f);
                        float dist = MathF.Sqrt(dx * dx + dy * dy);
                        if (dist > 1f) continue;
                        float a = MathF.Pow(1f - dist, 1.8f);
                        int alpha = (int)(a * 255);
                        int r = 255, g = (int)(220 + 35 * (1f - dist)), b = (int)(150 + 80 * (1f - dist));
                        bmp.SetPixel(px, py, Color.FromArgb(alpha, r, Math.Min(g, 255), Math.Min(b, 255)));
                    }
            }
            return LoadBmp(bmp);
        }

        private int CreateMoonTexture()
        {
            int size = 128;
            Bitmap bmp = new Bitmap(size, size);
            using (System.Drawing.Graphics gfx = System.Drawing.Graphics.FromImage(bmp))
            {
                gfx.Clear(Color.Transparent);
                for (int py = 0; py < size; py++)
                    for (int px = 0; px < size; px++)
                    {
                        float dx = (px - size / 2f) / (size / 2f);
                        float dy = (py - size / 2f) / (size / 2f);
                        float dist = MathF.Sqrt(dx * dx + dy * dy);
                        if (dist > 0.9f) continue;
                        float a = MathF.Pow(1f - dist / 0.9f, 0.5f);
                        int alpha = (int)(a * 240);
                        bmp.SetPixel(px, py, Color.FromArgb(alpha, 220, 225, 240));
                    }
            }
            return LoadBmp(bmp);
        }

        private int CreateStarTexture()
        {
            int size = 512;
            Bitmap bmp = new Bitmap(size, size);
            using (System.Drawing.Graphics gfx = System.Drawing.Graphics.FromImage(bmp))
            {
                gfx.Clear(Color.Transparent);
                Random rnd = new Random(42);
                using (SolidBrush brush = new SolidBrush(Color.White))
                {
                    for (int i = 0; i < 400; i++)
                    {
                        int x = rnd.Next(size), y = rnd.Next(size);
                        int s = rnd.Next(1, 3);
                        brush.Color = Color.FromArgb(rnd.Next(150, 255), 255, 255, 255);
                        gfx.FillRectangle(brush, x, y, s, s);
                    }
                }
            }
            return LoadBmp(bmp);
        }

        private int LoadBmp(Bitmap bmp)
        {
            int id = GL.GenTexture();
            GL.BindTexture(TextureTarget.Texture2D, id);
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height),
                ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba,
                bmp.Width, bmp.Height, 0,
                OpenTK.Graphics.OpenGL4.PixelFormat.Bgra, PixelType.UnsignedByte, data.Scan0);
            bmp.UnlockBits(data);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
            return id;
        }
    }
}