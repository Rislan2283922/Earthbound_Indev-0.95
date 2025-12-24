using EarthBound.Graphics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace EarthBound.World
{
    internal class ItemEntity
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public BlockType Type;
        public int Count = 1;
        public float Age = 0;
        public bool IsDead = false;
        public float MergeTimer = 0.0f;

        private float rotationY = 0;
        private const float GRAVITY = 18.0f;

        // Old block render fields
        private VAO vao;
        private VBO vboPos, vboUV, vboColor;
        private IBO ibo;
        private int indexCount;

        // --- NEW: Check if it uses 3D Extrusion ---
        private bool isFlatItem = false;

        public ItemEntity(Vector3 pos, BlockType type, int count = 1)
        {
            Position = pos;
            Type = type;
            Count = count;

            Random rnd = new Random();
            float rx = (float)rnd.NextDouble() * 2f - 1f;
            float rz = (float)rnd.NextDouble() * 2f - 1f;
            Velocity = new Vector3(rx * 1.5f, 4.0f, rz * 1.5f);

            BuildMesh();
        }

        public void SetType(BlockType newType)
        {
            if (Type != newType)
            {
                Type = newType;
                Delete();
                BuildMesh();
            }
        }

        private void BuildMesh()
        {
            // --- Determine Render Mode ---
            isFlatItem = BlockStats.IsItem(Type);

            if (isFlatItem)
            {
                // Initialize the generator (lazy load atlas)
                ItemMeshGenerator.Init();
                // We don't build VAO here, we rely on the static Cache in ItemMeshGenerator
                return;
            }

            // --- OLD CUBE RENDER LOGIC FOR BLOCKS ---
            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<Vector3> colors = new List<Vector3>();
            List<uint> indices = new List<uint>();
            uint idx = 0;

            float scale = 0.25f;

            Vector3 baseColor = Vector3.One;
            if (Type == BlockType.LEAVES) baseColor = new Vector3(0.2f, 0.6f, 0.1f);
            if (Type == BlockType.GRASS) baseColor = new Vector3(0.8f, 0.8f, 0.8f);

            foreach (Faces face in Enum.GetValues(typeof(Faces)))
            {
                var raw = FaceDataRaw.rawVertexData[face];
                var tex = TextureData.blockTypeUVCoord[Type][face];
                Vector3 faceColor = baseColor;
                if (Type == BlockType.GRASS && face == Faces.TOP) faceColor = new Vector3(0.35f, 0.85f, 0.25f);

                foreach (var v in raw) verts.Add(v * scale);
                uvs.AddRange(tex);
                for (int i = 0; i < 4; i++) colors.Add(faceColor);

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
            MergeTimer += dt;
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

        public bool TryMerge(ItemEntity other)
        {
            if (other == this) return false;
            if (other.Type != this.Type) return false;
            if (other.IsDead || this.IsDead) return false;
            if (this.MergeTimer < 1.0f || other.MergeTimer < 1.0f) return false;
            if (this.Count + other.Count > ItemStack.MAX_STACK) return false;

            float dist = Vector3.Distance(this.Position, other.Position);
            if (dist < 1.0f)
            {
                this.Count += other.Count;
                other.IsDead = true;
                this.Velocity.Y = 3.0f;
                return true;
            }
            return false;
        }

        public void Render(ShaderProgram shader)
        {
            Matrix4 model = Matrix4.CreateRotationY(rotationY) * Matrix4.CreateTranslation(Position + new Vector3(0, MathF.Sin(Age * 3f) * 0.1f, 0));

            if (isFlatItem)
            {
                // Render as 3D Extruded Item
                // Scale up slightly as they are smaller pixels
                model = Matrix4.CreateScale(0.5f) * model;
                ItemMeshGenerator.RenderItem(Type, shader, model);
            }
            else
            {
                // Render as Mini-Block
                if (vao == null) return;
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);
                vao.Bind(); ibo.Bind(); GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0); vao.Unbind();
            }
        }

        // Render in Hand (Game.cs calls this)
        public void RenderWithModel(ShaderProgram shader, Matrix4 modelMatrix)
        {
            if (isFlatItem)
            {
                // Apply specific scaling/rotation for hand items to look like Minecraft tools
                // Usually they are rotated 45 degrees or so, but modelMatrix from Game.cs handles main transform

                // Scale flat items differently
                Matrix4 itemScale = Matrix4.CreateScale(0.5f);
                ItemMeshGenerator.RenderItem(Type, shader, itemScale * modelMatrix);
            }
            else
            {
                if (vao == null) return;
                GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref modelMatrix);
                vao.Bind(); ibo.Bind(); GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0); vao.Unbind();
            }
        }

        public void Delete()
        {
            GL.BindVertexArray(0); GL.BindBuffer(BufferTarget.ArrayBuffer, 0); GL.BindBuffer(BufferTarget.ElementArrayBuffer, 0);
            if (vao != null) vao.Delete();
            if (vboPos != null) vboPos.Delete();
            if (vboUV != null) vboUV.Delete();
            if (vboColor != null) vboColor.Delete();
            if (ibo != null) ibo.Delete();
            vao = null;
        }
    }
}