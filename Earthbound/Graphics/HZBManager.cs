using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;

namespace EarthBound.Graphics
{
    public class HZBManager
    {
        private int depthTexture;
        private int hzbFbo;
        private int ssboAABB;
        private int ssboVis;

        private ShaderProgram mipShader;
        private ShaderProgram cullShader;

        private int currentWidth = 0;
        private int currentHeight = 0;
        private int mipLevels = 0;

        // 16 bands * 2000 chunks max = 32000
        public const int MAX_CULL_COUNT = 35000;

        public HZBManager()
        {
            // Теперь используем новый нормальный конструктор для Compute шейдеров!
            mipShader = new ShaderProgram("HZBMip.comp");
            cullShader = new ShaderProgram("HZBCull.comp");

            hzbFbo = GL.GenFramebuffer();

            ssboAABB = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer, ssboAABB);
            GL.BufferData(BufferTarget.ShaderStorageBuffer, MAX_CULL_COUNT * 32, IntPtr.Zero, BufferUsageHint.DynamicDraw); // 32 bytes per AABB (vec4 min, vec4 max)

            ssboVis = GL.GenBuffer();
            GL.BindBuffer(BufferTarget.ShaderStorageBuffer, ssboVis);
            GL.BufferData(BufferTarget.ShaderStorageBuffer, MAX_CULL_COUNT * 4, IntPtr.Zero, BufferUsageHint.DynamicRead); // 4 bytes per uint
        }

        public void Resize(int width, int height)
        {
            if (width == currentWidth && height == currentHeight) return;
            currentWidth = width;
            currentHeight = height;

            if (depthTexture != 0) GL.DeleteTexture(depthTexture);

            mipLevels = (int)Math.Floor(Math.Log2(Math.Max(width, height))) + 1;

            depthTexture = GL.GenTexture();
            GL.BindTexture(TextureTarget.Texture2D, depthTexture);
            GL.TexStorage2D(TextureTarget2d.Texture2D, mipLevels, SizedInternalFormat.DepthComponent32f, width, height);

            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.NearestMipmapNearest);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);

            GL.BindFramebuffer(FramebufferTarget.Framebuffer, hzbFbo);
            GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.DepthAttachment, TextureTarget.Texture2D, depthTexture, 0);
            GL.DrawBuffer(DrawBufferMode.None);
            GL.ReadBuffer(ReadBufferMode.None);
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        }

        public void GenerateFromDefaultFBO(int width, int height)
        {
            Resize(width, height);

            // Copy depth from default FBO
            GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, 0);
            GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, hzbFbo);
            GL.BlitFramebuffer(0, 0, width, height, 0, 0, width, height, ClearBufferMask.DepthBufferBit, BlitFramebufferFilter.Nearest);
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);

            // Generate mips via Compute
            mipShader.Bind();
            int currentW = width;
            int currentH = height;

            for (int i = 1; i < mipLevels; i++)
            {
                int nextW = Math.Max(1, currentW / 2);
                int nextH = Math.Max(1, currentH / 2);

                GL.ActiveTexture(TextureUnit.Texture0);
                GL.BindTexture(TextureTarget.Texture2D, depthTexture);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureBaseLevel, i - 1);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, i - 1);

                GL.BindImageTexture(0, depthTexture, i, false, 0, TextureAccess.WriteOnly, SizedInternalFormat.R32f);

                GL.Uniform2(GL.GetUniformLocation(mipShader.ID, "outSize"), new Vector2(nextW, nextH));

                int groupX = (int)Math.Ceiling(nextW / 16.0f);
                int groupY = (int)Math.Ceiling(nextH / 16.0f);
                GL.DispatchCompute(groupX, groupY, 1);
                GL.MemoryBarrier(MemoryBarrierFlags.ShaderImageAccessBarrierBit);

                currentW = nextW;
                currentH = nextH;
            }

            // Restore texture params
            GL.BindTexture(TextureTarget.Texture2D, depthTexture);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureBaseLevel, 0);
            GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, mipLevels - 1);
            GL.BindTexture(TextureTarget.Texture2D, 0);
        }

        public void BindAABBBuffer() => GL.BindBuffer(BufferTarget.ShaderStorageBuffer, ssboAABB);
        public void BindVisBuffer() => GL.BindBuffer(BufferTarget.ShaderStorageBuffer, ssboVis);

        public void DispatchCull(int count, Matrix4 viewProj)
        {
            if (count == 0) return;

            cullShader.Bind();
            GL.UniformMatrix4(GL.GetUniformLocation(cullShader.ID, "viewProj"), true, ref viewProj);
            GL.Uniform2(GL.GetUniformLocation(cullShader.ID, "resolution"), new Vector2(currentWidth, currentHeight));
            GL.Uniform1(GL.GetUniformLocation(cullShader.ID, "count"), (uint)count);

            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, depthTexture);
            GL.Uniform1(GL.GetUniformLocation(cullShader.ID, "hzb"), 0);

            GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 0, ssboAABB);
            GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, 1, ssboVis);

            int groups = (int)Math.Ceiling(count / 64.0f);
            GL.DispatchCompute(groups, 1, 1);
            GL.MemoryBarrier(MemoryBarrierFlags.ShaderStorageBarrierBit);
        }
    }
}