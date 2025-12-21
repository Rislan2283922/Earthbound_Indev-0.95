using Minecraft_Clone_Tutorial_Series_videoproj.Graphics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace Minecraft_Clone_Tutorial_Series_videoproj.World
{
    internal class ItemEntity
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public BlockType Type;
        public float Age = 0;
        public bool IsDead = false;

        private float rotationY = 0;
        private const float GRAVITY = 18.0f;

        private VAO vao;
        private VBO vboPos, vboUV, vboColor;
        private IBO ibo;
        private int indexCount;

        public ItemEntity(Vector3 pos, BlockType type)
        {
            Position = pos;
            Type = type;
            Random rnd = new Random();
            float rx = (float)rnd.NextDouble() * 2f - 1f;
            float rz = (float)rnd.NextDouble() * 2f - 1f;
            Velocity = new Vector3(rx * 2.0f, 5.0f, rz * 2.0f);

            BuildMesh();
        }

        // --- НОВЫЙ МЕТОД: Обновление типа для руки ---
        public void SetType(BlockType newType)
        {
            if (Type != newType)
            {
                Type = newType;
                Delete(); // Удаляем старый меш
                BuildMesh(); // Строим новый
            }
        }

        private void BuildMesh()
        {
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<Vector3> colors = new List<Vector3>();
            List<uint> indices = new List<uint>();
            uint idx = 0;

            float scale = 0.25f;

            foreach (Faces face in Enum.GetValues(typeof(Faces)))
            {
                var raw = FaceDataRaw.rawVertexData[face];
                var tex = TextureData.blockTypeUVCoord[Type][face];

                foreach (var v in raw) verts.Add(v * scale);
                uvs.AddRange(tex);
                for (int i = 0; i < 4; i++) colors.Add(Vector3.One);

                indices.Add(idx); indices.Add(idx + 1); indices.Add(idx + 2);
                indices.Add(idx + 2); indices.Add(idx + 3); indices.Add(idx + 0);
                idx += 4;
            }

            indexCount = indices.Count;

            vao = new VAO();
            vao.Bind();
            vboPos = new VBO(verts); vao.LinkToVAO(0, 3, vboPos);
            vboUV = new VBO(uvs); vao.LinkToVAO(1, 2, vboUV);
            vboColor = new VBO(colors); vao.LinkToVAO(2, 3, vboColor);
            ibo = new IBO(indices);
            vao.Unbind();
        }

        public void Update(float dt, WorldClass world)
        {
            Age += dt;
            Velocity.Y -= GRAVITY * dt;

            Vector3 nextPos = Position + Velocity * dt;

            if (world.IsBlockSolid(nextPos.X, nextPos.Y - 0.125f, nextPos.Z))
            {
                Velocity.Y = 0;
                Velocity.X *= 0.8f;
                Velocity.Z *= 0.8f;
                nextPos.Y = MathF.Floor(nextPos.Y) + 0.125f + 0.01f;
            }
            else
            {
                if (world.IsBlockSolid(nextPos.X, Position.Y, Position.Z)) Velocity.X = 0;
                if (world.IsBlockSolid(Position.X, Position.Y, nextPos.Z)) Velocity.Z = 0;
            }

            Position += Velocity * dt;
            rotationY += dt * 2.0f;

            if (Age > 300) IsDead = true;
        }

        public void Render(ShaderProgram shader)
        {
            // Рендер для мира (с физикой)
            Matrix4 model = Matrix4.CreateRotationY(rotationY) * Matrix4.CreateTranslation(Position + new Vector3(0, MathF.Sin(Age * 3f) * 0.1f, 0));
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);

            vao.Bind();
            ibo.Bind();
            GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);
            vao.Unbind();
        }

        // --- НОВЫЙ МЕТОД: Рендер для руки (без физики) ---
        public void RenderWithModel(ShaderProgram shader, Matrix4 modelMatrix)
        {
            // Используем переданную матрицу (HandModel), а не вычисляем свою
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref modelMatrix);

            vao.Bind();
            ibo.Bind();
            GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);
            vao.Unbind();
        }

        public void Delete()
        {
            if (vao != null) vao.Delete();
            if (vboPos != null) vboPos.Delete();
            if (vboUV != null) vboUV.Delete();
            if (vboColor != null) vboColor.Delete();
            if (ibo != null) ibo.Delete();
        }
    }
}