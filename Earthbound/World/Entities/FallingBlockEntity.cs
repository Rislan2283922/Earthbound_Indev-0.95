using EarthBound.World.Blocks;
using EarthBound.Graphics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World
{
    public class FallingBlockEntity : Entity
    {
        public BlockType Type;
        private VAO vao;
        private VBO vboPos, vboUV, vboColor, vboLight;
        private IBO ibo;
        private int indexCount;

        public FallingBlockEntity(Vector3 pos, BlockType type)
        {
            Position = pos;
            Type = type;
            Velocity = Vector3.Zero;
            BuildMesh();
        }

        private void BuildMesh()
        {
            Block block = BlocksManager.GetBlock(Type);
            List<Vector3> verts = new List<Vector3>();
            List<Vector3> uvs = new List<Vector3>();
            List<Vector3> colors = new List<Vector3>();
            List<Vector2> lights = new List<Vector2>();
            List<uint> indices = new List<uint>();

            block.GenerateItemVertices(verts, uvs, colors);

            for (int i = 0; i < verts.Count; i += 4)
            {
                for (int k = 0; k < 4; k++) lights.Add(new Vector2(15, 15));
                uint idx = (uint)i;
                indices.Add(idx); indices.Add(idx + 1); indices.Add(idx + 2);
                indices.Add(idx + 2); indices.Add(idx + 3); indices.Add(idx + 0);
            }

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
            Velocity.Y -= 20.0f * dt;
            Vector3 nextPos = Position + Velocity * dt;

            if (world.IsBlockSolid(nextPos.X, nextPos.Y - 0.5f, nextPos.Z) ||
                world.GetBlock(new Vector3(nextPos.X, nextPos.Y - 0.5f, nextPos.Z)) != BlockType.AIR)
            {
                // ИСПРАВЛЕНИЕ: Правильное математическое округление для ровного приземления в сетку
                int bx = (int)MathF.Floor(Position.X + 0.5f);
                int by = (int)MathF.Floor(Position.Y + 0.5f);
                int bz = (int)MathF.Floor(Position.Z + 0.5f);

                world.SetBlock(bx, by, bz, Type);
                IsDead = true;
                Delete();
                return;
            }

            Position += Velocity * dt;
        }

        public override void Render(ShaderProgram shader, TextureArray array)
        {
            if (vao == null) return;
            Matrix4 model = Matrix4.CreateTranslation(Position);
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
            vao.Bind(); ibo.Bind();
            GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);
            vao.Unbind();
        }

        public void Delete()
        {
            vao?.Delete(); vboPos?.Delete(); vboUV?.Delete(); vboColor?.Delete(); vboLight?.Delete(); ibo?.Delete();
        }
    }
}