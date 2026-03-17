using EarthBound.Graphics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System.Collections.Generic;
using System;

namespace EarthBound.World
{
    public class PigEntity : Entity
    {
        private VAO vao;
        private VBO vboPos, vboUV, vboColor, vboLight;
        private IBO ibo;
        private int indexCount;
        private const float GRAVITY = 20.0f;

        public PigEntity(Vector3 pos, TextureArray array)
        {
            Position = pos;
            Velocity = Vector3.Zero;

            // Размеры хитбокса свиньи
            Width = 0.8f;
            Height = 0.9f;

            BuildMesh(array);
        }

        private void BuildMesh(TextureArray array)
        {
            // Убедись, что текстура свиньи лежит по этому пути! (Сгенерированная через Python)
            int layer = array.GetOrLoadLayer("textures/entity/pig/pig.png");

            List<Vector3> verts = new List<Vector3>();
            List<Vector3> uvs = new List<Vector3>();
            List<Vector3> colors = new List<Vector3>();
            List<Vector2> lights = new List<Vector2>();
            List<uint> indices = new List<uint>();

            // Метод для создания отдельной части тела (куба)
            void AddPart(Vector3 center, Vector3 size, float tx, float ty, float tw, float th)
            {
                // Переводим пиксели в UV координаты (от 0.0 до 1.0)
                float u1 = tx / 64f;
                float v1 = ty / 64f;
                float u2 = (tx + tw) / 64f;
                float v2 = (ty + th) / 64f;

                Vector3 hw = new Vector3(size.X / 2, 0, 0);
                Vector3 hh = new Vector3(0, size.Y / 2, 0);
                Vector3 hd = new Vector3(0, 0, size.Z / 2);

                Vector3 p0 = center - hw - hh + hd; // Front Bottom Left
                Vector3 p1 = center + hw - hh + hd; // Front Bottom Right
                Vector3 p2 = center + hw + hh + hd; // Front Top Right
                Vector3 p3 = center - hw + hh + hd; // Front Top Left

                Vector3 p4 = center - hw - hh - hd; // Back Bottom Left
                Vector3 p5 = center + hw - hh - hd; // Back Bottom Right
                Vector3 p6 = center + hw + hh - hd; // Back Top Right
                Vector3 p7 = center - hw + hh - hd; // Back Top Left

                // Внутренняя функция для рисования одной грани
                void AddFace(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, float shade)
                {
                    uint start = (uint)verts.Count;
                    verts.Add(p1); verts.Add(p2); verts.Add(p3); verts.Add(p4);

                    uvs.Add(new Vector3(u1, v1, layer)); uvs.Add(new Vector3(u2, v1, layer));
                    uvs.Add(new Vector3(u2, v2, layer)); uvs.Add(new Vector3(u1, v2, layer));

                    for (int i = 0; i < 4; i++)
                    {
                        colors.Add(new Vector3(shade));
                        lights.Add(new Vector2(15, 15)); // Делаем свинью светлой, чтобы было хорошо видно
                    }

                    indices.AddRange(new uint[]
{
    start,
    start + 1,
    start + 2,
    start + 2,
    start + 3,
    start
});

                    // Рисуем 6 граней куба (ВЫЗЫВАЕМ СНАРУЖИ!)
                    AddFace(p0, p1, p2, p3, 1.0f); // Front
                    AddFace(p5, p4, p7, p6, 0.8f); // Back
                    AddFace(p4, p0, p3, p7, 0.9f); // Left
                    AddFace(p1, p5, p6, p2, 0.9f); // Right
                    AddFace(p3, p2, p6, p7, 1.0f); // Top
                    AddFace(p4, p5, p1, p0, 0.5f); // Bottom
                }
            }

            // === ВЫЗЫВАЕМ ПОСТРОЕНИЕ ТЕЛА СВИНЬИ ===
            AddPart(new Vector3(0, 0.5f, 0), new Vector3(0.8f, 0.8f, 1.6f), 28, 16, 20, 16); // Тело
            AddPart(new Vector3(0, 0.9f, 0.8f), new Vector3(0.6f, 0.6f, 0.6f), 0, 0, 16, 16); // Голова
            AddPart(new Vector3(-0.2f, 0.15f, -0.6f), new Vector3(0.3f, 0.3f, 0.3f), 0, 32, 8, 8); // Нога 1
            AddPart(new Vector3(0.2f, 0.15f, -0.6f), new Vector3(0.3f, 0.3f, 0.3f), 0, 32, 8, 8); // Нога 2
            AddPart(new Vector3(-0.2f, 0.15f, 0.6f), new Vector3(0.3f, 0.3f, 0.3f), 0, 32, 8, 8); // Нога 3
            AddPart(new Vector3(0.2f, 0.15f, 0.6f), new Vector3(0.3f, 0.3f, 0.3f), 0, 32, 8, 8); // Нога 4

            // И ТОЛЬКО ТЕПЕРЬ ЗАГРУЖАЕМ В ВИДЕОКАРТУ:
            indexCount = indices.Count;
            vao = new VAO(); vao.Bind();
            vboPos = new VBO(verts); vao.LinkToVAO(0, 3, vboPos);
            vboUV = new VBO(uvs); vao.LinkToVAO(1, 3, vboUV);
            vboColor = new VBO(colors); vao.LinkToVAO(2, 3, vboColor);
            vboLight = new VBO(lights); vao.LinkToVAO(3, 2, vboLight);
            ibo = new IBO(indices);
            vao.Unbind();
        }

        public override void Update(float dt, WorldClass world)
        {
            // Гравитация с ограничителем скорости падения (чтобы не пролетела насквозь)
            Velocity.Y -= GRAVITY * dt;
            if (Velocity.Y < -15.0f) Velocity.Y = -15.0f;

            Vector3 nextPos = Position + Velocity * dt;

            // Коллизия (у свиньи ножки торчат вниз на ~0.6 юнитов)
            if (world.IsBlockSolid(nextPos.X, nextPos.Y - 0.6f, nextPos.Z))
            {
                Velocity.Y = 0;
                // Приземляем ровно на блок
                nextPos.Y = MathF.Floor(nextPos.Y - 0.6f) + 1.6f;
            }

            Position = nextPos;
        }

        public override void Render(ShaderProgram shader, TextureArray array)
        {
            if (vao == null) return;

            Matrix4 model = Matrix4.CreateTranslation(Position);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);

            // ЖЕСТКО ОТКЛЮЧАЕМ ОТСЕЧЕНИЕ ГРАНЕЙ для свиньи (чтобы она не была невидимой с другой стороны)
            GL.Disable(EnableCap.CullFace);

            vao.Bind();
            ibo.Bind();
            GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);
            vao.Unbind();

            // Включаем обратно
            GL.Enable(EnableCap.CullFace);

        }

        public void Delete()
        {
            vao?.Delete(); vboPos?.Delete(); vboUV?.Delete(); vboColor?.Delete(); vboLight?.Delete(); ibo?.Delete();
        }
    }
}