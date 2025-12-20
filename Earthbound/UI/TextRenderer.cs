using System.Drawing;
using System.Drawing.Imaging;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;

namespace Minecraft_Clone_Tutorial_Series_videoproj.UI
{
    internal class TextRenderer
    {
        private int textureId;
        private VAO vao;
        private ShaderProgram shader;
        private int screenW, screenH;

        public TextRenderer(int width, int height)
        {
            screenW = width; screenH = height;
            textureId = GL.GenTexture();

            // Quad definition
            float s = 1.0f;
            List<Vector3> verts = new List<Vector3>() {
                new Vector3(0, 0, 0), new Vector3(s, 0, 0), new Vector3(s, s, 0), new Vector3(0, s, 0)
            };
            List<Vector2> uvs = new List<Vector2>() {
                new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0)
            };
            List<uint> inds = new List<uint>() { 0, 1, 2, 2, 3, 0 };

            vao = new VAO(); vao.Bind();
            new VBO(verts); vao.LinkToVAO(0, 3, new VBO(verts));
            new VBO(uvs); vao.LinkToVAO(1, 2, new VBO(uvs));
            new IBO(inds);

            shader = new ShaderProgram("UI.vert", "UI.frag");
        }

        public void UpdateText(string text)
        {
            // Use System.Drawing to create text texture
            using (Bitmap bmp = new Bitmap(512, 128))
            using (System.Drawing.Graphics gfx = System.Drawing.Graphics.FromImage(bmp))
            {
                gfx.Clear(Color.Transparent); // Background must be transparent
                using (Font font = new Font(FontFamily.GenericMonospace, 36, FontStyle.Bold))
                {
                    // Draw Shadow
                    gfx.DrawString(text, font, Brushes.Black, 3, 3);
                    // Draw Text
                    gfx.DrawString(text, font, Brushes.White, 0, 0);
                }

                BitmapData data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);

                GL.BindTexture(TextureTarget.Texture2D, textureId);
                GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, bmp.Width, bmp.Height, 0, OpenTK.Graphics.OpenGL4.PixelFormat.Bgra, PixelType.UnsignedByte, data.Scan0);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);

                bmp.UnlockBits(data);
            }
        }

        public void Render(Vector2 pos, float scale)
        {
            GL.Disable(EnableCap.DepthTest);
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

            shader.Bind();
            vao.Bind();
            GL.BindTexture(TextureTarget.Texture2D, textureId);

            // Convert 0..1 to NDC -1..1
            float x = (pos.X * 2.0f) - 1.0f;
            float y = 1.0f - (pos.Y * 2.0f);

            Matrix4 model = Matrix4.CreateScale(0.5f * scale, 0.2f * scale, 1f) * Matrix4.CreateTranslation(x, y, 0f);

            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
            GL.Uniform2(GL.GetUniformLocation(shader.ID, "tiling"), new Vector2(1, 1));
            GL.Uniform3(GL.GetUniformLocation(shader.ID, "colorTint"), new Vector3(1, 1, 1));

            GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
            GL.Enable(EnableCap.DepthTest);
        }
    }
}