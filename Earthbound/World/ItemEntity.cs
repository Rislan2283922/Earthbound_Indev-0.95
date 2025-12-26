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

        private VAO vao;
        private VBO vboPos, vboUV, vboColor, vboLight;
        private IBO ibo;
        private int indexCount;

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
            Delete(); // Ensure clean state

            isFlatItem = BlockStats.IsItem(Type) ||
                         Type == BlockType.FLOWER_RED || Type == BlockType.FLOWER_YELLOW ||
                         Type == BlockType.MUSHROOM_RED || Type == BlockType.MUSHROOM_BROWN ||
                         Type == BlockType.DEAD_BUSH || Type == BlockType.FIRE;

            List<Vector3> verts = new List<Vector3>();
            List<Vector3> uvs = new List<Vector3>();
            List<Vector3> colors = new List<Vector3>();
            List<Vector2> lights = new List<Vector2>();
            List<uint> indices = new List<uint>();
            uint idx = 0;

            if (isFlatItem)
            {
                // --- FLAT ITEM / CROSS MODEL GENERATION ---
                int layer = 0;
                if (TextureData.BlockLayerIndices.ContainsKey(Type) && TextureData.BlockLayerIndices[Type].ContainsKey(Faces.FRONT))
                    layer = TextureData.BlockLayerIndices[Type][Faces.FRONT];

                bool isPlant = Type == BlockType.FLOWER_RED || Type == BlockType.FLOWER_YELLOW ||
                               Type == BlockType.MUSHROOM_RED || Type == BlockType.MUSHROOM_BROWN ||
                               Type == BlockType.DEAD_BUSH || Type == BlockType.FIRE;

                float size = 0.5f;

                if (isPlant)
                {
                    // Cross Model (Diagonals)
                    // Diagonal 1
                    AddQuad(verts, uvs, colors, lights, indices, ref idx,
                        new Vector3(-size, -size, -size), new Vector3(size, -size, size),
                        new Vector3(size, size, size), new Vector3(-size, size, -size),
                        layer);
                    // Diagonal 2
                    AddQuad(verts, uvs, colors, lights, indices, ref idx,
                        new Vector3(-size, -size, size), new Vector3(size, -size, -size),
                        new Vector3(size, size, -size), new Vector3(-size, size, size),
                        layer);
                }
                else
                {
                    // Flat Item (Double sided plane)
                    // Front
                    AddQuad(verts, uvs, colors, lights, indices, ref idx,
                        new Vector3(-size, -size, 0), new Vector3(size, -size, 0),
                        new Vector3(size, size, 0), new Vector3(-size, size, 0),
                        layer);
                    // Back
                    AddQuad(verts, uvs, colors, lights, indices, ref idx,
                        new Vector3(size, -size, 0), new Vector3(-size, -size, 0),
                        new Vector3(-size, size, 0), new Vector3(size, size, 0),
                        layer);
                }
            }
            else
            {
                // --- CUBE BLOCK GENERATION ---
                float scale = 0.25f; // Scale down blocks for dropped items
                Vector3 baseColor = Vector3.One;
                if (Type == BlockType.LEAVES) baseColor = new Vector3(0.2f, 0.6f, 0.1f);
                if (Type == BlockType.GRASS) baseColor = new Vector3(0.8f, 0.8f, 0.8f);

                foreach (Faces face in Enum.GetValues(typeof(Faces)))
                {
                    var raw = FaceDataRaw.rawVertexData[face];
                    int layer = 0;
                    if (TextureData.BlockLayerIndices.ContainsKey(Type) && TextureData.BlockLayerIndices[Type].ContainsKey(face))
                    {
                        layer = TextureData.BlockLayerIndices[Type][face];
                    }

                    Vector3 faceColor = baseColor;
                    if (Type == BlockType.GRASS && face == Faces.TOP) faceColor = new Vector3(0.35f, 0.85f, 0.25f);

                    // Add 4 vertices for the face
                    foreach (var v in raw) verts.Add(v * scale);

                    uvs.Add(new Vector3(0, 0, layer));
                    uvs.Add(new Vector3(1, 0, layer));
                    uvs.Add(new Vector3(1, 1, layer));
                    uvs.Add(new Vector3(0, 1, layer));

                    for (int i = 0; i < 4; i++)
                    {
                        colors.Add(faceColor);
                        lights.Add(new Vector2(15, 15));
                    }

                    indices.Add(idx); indices.Add(idx + 1); indices.Add(idx + 2);
                    indices.Add(idx + 2); indices.Add(idx + 3); indices.Add(idx + 0);
                    idx += 4;
                }
            }

            indexCount = indices.Count;

            vao = new VAO();
            vao.Bind();
            vboPos = new VBO(verts); vao.LinkToVAO(0, 3, vboPos);
            vboUV = new VBO(uvs); vao.LinkToVAO(1, 3, vboUV);
            vboColor = new VBO(colors); vao.LinkToVAO(2, 3, vboColor);
            vboLight = new VBO(lights); vao.LinkToVAO(3, 2, vboLight);
            ibo = new IBO(indices);
            vao.Unbind();
        }

        private void AddQuad(List<Vector3> v, List<Vector3> uv, List<Vector3> c, List<Vector2> l, List<uint> i, ref uint idx,
            Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, int layer)
        {
            // Scale flat items down slightly so they match block size visual roughly
            float s = 0.5f;
            v.Add(bl * s); v.Add(br * s); v.Add(tr * s); v.Add(tl * s);

            uv.Add(new Vector3(0, 0, layer));
            uv.Add(new Vector3(1, 0, layer));
            uv.Add(new Vector3(1, 1, layer));
            uv.Add(new Vector3(0, 1, layer));

            for (int k = 0; k < 4; k++)
            {
                c.Add(Vector3.One);
                l.Add(new Vector2(15, 15)); // Full brightness
            }

            i.Add(idx); i.Add(idx + 1); i.Add(idx + 2);
            i.Add(idx + 2); i.Add(idx + 3); i.Add(idx + 0);
            idx += 4;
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

        public void Render(ShaderProgram shader, TextureArray array)
        {
            if (vao == null) return;

            Matrix4 model = Matrix4.CreateRotationY(rotationY) * Matrix4.CreateTranslation(Position + new Vector3(0, MathF.Sin(Age * 3f) * 0.1f, 0));

            // Если это плоский предмет, мы уже уменьшили его в BuildMesh, но здесь можно добавить доп. скейл если нужно
            // Для совместимости со старым кодом и размером:
            if (!isFlatItem)
            {
                // Блоки уже уменьшены scale = 0.25 в BuildMesh
            }

            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref model);

            // Отключаем CullFace для плоских предметов, чтобы их было видно с двух сторон
            if (isFlatItem) GL.Disable(EnableCap.CullFace);

            vao.Bind(); ibo.Bind(); GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0); vao.Unbind();

            if (isFlatItem) GL.Enable(EnableCap.CullFace);
        }

        public void RenderWithModel(ShaderProgram shader, Matrix4 modelMatrix, TextureArray array)
        {
            if (vao == null) return;

            // Если это плоский предмет в руке, увеличим его обратно, так как в BuildMesh мы его уменьшили для дропа
            Matrix4 finalModel = modelMatrix;
            if (isFlatItem)
            {
                finalModel = Matrix4.CreateScale(2.0f) * modelMatrix; // Компенсируем scale 0.5f из BuildMesh
            }

            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref finalModel);

            if (isFlatItem) GL.Disable(EnableCap.CullFace);

            vao.Bind(); ibo.Bind(); GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0); vao.Unbind();

            if (isFlatItem) GL.Enable(EnableCap.CullFace);
        }

        public void Delete()
        {
            if (vao != null) { vao.Delete(); vao = null; }
            if (vboPos != null) { vboPos.Delete(); vboPos = null; }
            if (vboUV != null) { vboUV.Delete(); vboUV = null; }
            if (vboColor != null) { vboColor.Delete(); vboColor = null; }
            if (vboLight != null) { vboLight.Delete(); vboLight = null; }
            if (ibo != null) { ibo.Delete(); ibo = null; }
        }
    }
}