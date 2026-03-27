using EarthBound.Graphics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System.Collections.Generic;
using System;

namespace EarthBound.World
{
    public class SlimeEntity : Entity
    {
        private VAO vao;
        private VBO vboPos, vboUV, vboColor, vboLight;
        private IBO ibo;
        private int indexCount;
        private const float GRAVITY = 20.0f;

        public float Health = 15.0f;
        public float HurtTimer = 0.0f;
        private float jumpTimer = 2.0f;
        private Random rnd = new Random();

        // Храним ссылку на камеру игрока, чтобы моб знал, куда прыгать
        private Camera targetCam;

        public SlimeEntity(Vector3 pos, TextureArray array, Camera cam)
        {
            Position = pos;
            Velocity = Vector3.Zero;
            Width = 0.8f;
            Height = 0.8f;
            targetCam = cam; // Сохраняем камеру при спавне
            BuildMesh(array);
        }

        private void BuildMesh(TextureArray array)
        {
            int layer = array.GetOrLoadLayer("textures/entity/TestMob/slime.png");

            List<Vector3> verts = new List<Vector3>();
            List<Vector3> uvs = new List<Vector3>();
            List<Vector3> colors = new List<Vector3>();
            List<Vector2> lights = new List<Vector2>();
            List<uint> indices = new List<uint>();

            float s = 0.4f; // Половина размера

            AddFace(verts, uvs, colors, lights, indices, layer, new Vector3(-s, s, s), new Vector3(s, s, s), new Vector3(s, s, -s), new Vector3(-s, s, -s), 16f / 64f, 0f, 32f / 64f, 16f / 64f); // Top
            AddFace(verts, uvs, colors, lights, indices, layer, new Vector3(-s, -s, -s), new Vector3(s, -s, -s), new Vector3(s, -s, s), new Vector3(-s, -s, s), 32f / 64f, 0f, 48f / 64f, 16f / 64f); // Bottom
            AddFace(verts, uvs, colors, lights, indices, layer, new Vector3(-s, -s, s), new Vector3(s, -s, s), new Vector3(s, s, s), new Vector3(-s, s, s), 16f / 64f, 16f / 64f, 32f / 64f, 32f / 64f); // Front
            AddFace(verts, uvs, colors, lights, indices, layer, new Vector3(s, -s, -s), new Vector3(-s, -s, -s), new Vector3(-s, s, -s), new Vector3(s, s, -s), 48f / 64f, 16f / 64f, 64f / 64f, 32f / 64f); // Back
            AddFace(verts, uvs, colors, lights, indices, layer, new Vector3(-s, -s, -s), new Vector3(-s, -s, s), new Vector3(-s, s, s), new Vector3(-s, s, -s), 32f / 64f, 16f / 64f, 48f / 64f, 32f / 64f); // Left
            AddFace(verts, uvs, colors, lights, indices, layer, new Vector3(s, -s, s), new Vector3(s, -s, -s), new Vector3(s, s, -s), new Vector3(s, s, s), 0f, 16f / 64f, 16f / 64f, 32f / 64f); // Right

            indexCount = indices.Count;
            vao = new VAO(); vao.Bind();
            vboPos = new VBO(verts); vao.LinkToVAO(0, 3, vboPos);
            vboUV = new VBO(uvs); vao.LinkToVAO(1, 3, vboUV);
            vboColor = new VBO(colors); vao.LinkToVAO(2, 3, vboColor);
            vboLight = new VBO(lights); vao.LinkToVAO(3, 2, vboLight);
            ibo = new IBO(indices);
            vao.Unbind();
        }

        private void AddFace(List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, List<uint> indices, int layer, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, float u1, float v1, float u2, float v2)
        {
            uint start = (uint)verts.Count;
            verts.Add(p1); verts.Add(p2); verts.Add(p3); verts.Add(p4);
            uvs.Add(new Vector3(u1, v2, layer)); uvs.Add(new Vector3(u2, v2, layer));
            uvs.Add(new Vector3(u2, v1, layer)); uvs.Add(new Vector3(u1, v1, layer));
            for (int i = 0; i < 4; i++) { colors.Add(Vector3.One); lights.Add(new Vector2(15, 15)); }

            // Используем массив с указанным размером, чтобы избежать пустых скобок
            indices.AddRange(new uint[6] { start, start + 1, start + 2, start + 2, start + 3, start });
        }

        // ОБРАТИ ВНИМАНИЕ: Здесь ровно 2 аргумента, как и требует базовый класс Entity!
        public override void Update(float dt, WorldClass world)
        {
            if (HurtTimer > 0) HurtTimer -= dt;

            Velocity.Y -= GRAVITY * dt;
            if (Velocity.Y < -15.0f) Velocity.Y = -15.0f;

            Vector3 nextPos = Position + Velocity * dt;

            bool onGround = world.IsBlockSolid(nextPos.X, nextPos.Y - Height / 2, nextPos.Z);

            if (onGround)
            {
                Velocity.Y = 0;
                Velocity.X *= 0.5f; // Трение по земле
                Velocity.Z *= 0.5f;
                nextPos.Y = MathF.Floor(nextPos.Y - Height / 2) + 1.0f + Height / 2;

                jumpTimer -= dt;
                // Прыгаем, только если мы не в стане от удара и камера существует
                if (jumpTimer <= 0 && HurtTimer <= 0 && targetCam != null)
                {
                    jumpTimer = 1.0f + (float)rnd.NextDouble() * 1.5f;
                    Velocity.Y = 7.0f;

                    // Вычисляем вектор в сторону игрока
                    Vector3 dir = targetCam.position - Position;
                    dir.Y = 0;
                    if (dir.Length > 0)
                    {
                        dir.Normalize();
                        Velocity.X = dir.X * 5.0f;
                        Velocity.Z = dir.Z * 5.0f;
                    }
                }
            }
            else
            {
                // Простая коллизия по бокам
                if (world.IsBlockSolid(nextPos.X, Position.Y, Position.Z)) { Velocity.X = 0; nextPos.X = Position.X; }
                if (world.IsBlockSolid(Position.X, Position.Y, nextPos.Z)) { Velocity.Z = 0; nextPos.Z = Position.Z; }
            }

            Position = nextPos;
        }

        public override void Render(ShaderProgram shader, TextureArray array)
        {
            if (vao == null) return;
            Matrix4 model = Matrix4.CreateTranslation(Position);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);

            // Если получили урон — мигаем красным!
            float flash = HurtTimer > 0 ? 0.6f : 0.0f;
            GL.Uniform4(GL.GetUniformLocation(shader.ID, "overlayColor"), new Vector4(1, 0, 0, flash));

            // Отключаем отсечение граней, чтобы было видно "внутренности" полупрозрачного слайма
            GL.Disable(EnableCap.CullFace);
            vao.Bind(); ibo.Bind();
            GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);
            vao.Unbind();
            GL.Enable(EnableCap.CullFace);

            // Обязательно выключаем мигание, чтобы весь остальной мир не стал красным
            GL.Uniform4(GL.GetUniformLocation(shader.ID, "overlayColor"), Vector4.Zero);
        }
    }
}