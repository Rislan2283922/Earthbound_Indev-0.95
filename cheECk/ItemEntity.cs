using EarthBound.World.Blocks;
using EarthBound.Graphics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System;
using System.Collections.Generic;

namespace EarthBound.World
{
    public class ItemEntity
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public BlockType Type;
        public int Count = 1;
        public int Volume = 0;
        public float Age = 0;
        public bool IsDead = false;
        public float MergeTimer = 0.0f;

        public bool Transformed = false;
        public bool IsHand = false;
        public float LavaDeathTimer = 0.0f;
        public bool IsInLava = false;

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

        public void SetState(BlockType newType, int newVolume = 0, bool isHand = false)
        {
            if (Type != newType || Volume != newVolume || IsHand != isHand)
            {
                Type = newType;
                Volume = newVolume;
                IsHand = isHand;
                Delete();
                BuildMesh();
            }
        }

        private void BuildMesh()
        {
            Delete(); // Очистка старых буферов

            // Получаем блок, чтобы узнать его свойства (плоский или нет)
            Block block = BlocksManager.GetBlock(Type);

            // Если это предмет или не сплошной блок (цветы, факелы), считаем плоским
            isFlatItem = block.IsItem || !block.IsSolid;

            List<Vector3> verts = new List<Vector3>();
            List<Vector3> uvs = new List<Vector3>();
            List<Vector3> colors = new List<Vector3>();
            List<Vector2> lights = new List<Vector2>();
            List<uint> indices = new List<uint>();

            block.GenerateItemVertices(verts, uvs, colors);

            if (verts.Count == 0) return;
            if (IsHand)
            {
                for (int i = 0; i < uvs.Count; i++)
                {
                    // Меняем UV слой на скин для всех вершин куба
                    uvs[i] = new Vector3(uvs[i].X, uvs[i].Y, EarthBound.World.TextureData.SkinLayer);
                }
            }
            // --- ДИНАМИЧЕСКАЯ ТЕКСТУРА МЕШКА ДЛЯ ДРОПА И РУКИ ---
            if (Type == BlockType.LEATHER_SACK && Volume > 0)
            {
                for (int i = 0; i < uvs.Count; i++)
                {
                    uvs[i] = new Vector3(uvs[i].X, uvs[i].Y, EarthBound.World.TextureData.SackFlourLayer);
                }
            }
            for (int i = 0; i < verts.Count; i += 4)
            {
                for (int k = 0; k < 4; k++)
                {
                    lights.Add(new Vector2(15, 15));
                }

                uint idx = (uint)i;
                indices.Add(idx);
                indices.Add(idx + 1);
                indices.Add(idx + 2);
                indices.Add(idx + 2);
                indices.Add(idx + 3);
                indices.Add(idx + 0);
            }

            float scale = block.DropScale;

            for (int i = 0; i < verts.Count; i++)
            {
                verts[i] *= scale;
            }

            indexCount = indices.Count;

            vao = new VAO();
            vao.Bind();

            vboPos = new VBO(verts);
            vao.LinkToVAO(0, 3, vboPos);

            vboUV = new VBO(uvs);
            vao.LinkToVAO(1, 3, vboUV);

            vboColor = new VBO(colors);
            vao.LinkToVAO(2, 3, vboColor);

            vboLight = new VBO(lights);
            vao.LinkToVAO(3, 2, vboLight);

            ibo = new IBO(indices);

            vao.Unbind();
        }

        public void Update(float dt, WorldClass world)
        {
            Age += dt;
            MergeTimer += dt;
            Velocity.Y -= GRAVITY * dt;
            Vector3 nextPos = Position + Velocity * dt;
            if (world.GetBlock(Position) == BlockType.LAVA)
            {
                if (!IsInLava)
                {
                    IsInLava = true;
                    // В ItemEntity нет доступа к AudioSystem напрямую, поэтому мы будем 
                    // воспроизводить звук и партиклы из WorldClass, когда таймер истечет!
                }
                LavaDeathTimer += dt;
                Velocity.Y *= 0.8f; // Тонет в лаве
            }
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
            if (this.Count + other.Count > ItemStack.GetMaxStack(this.Type)) return false;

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
            Matrix4 model = Matrix4.CreateRotationY(rotationY) *
                            Matrix4.CreateTranslation(Position + new Vector3(0, MathF.Sin(Age * 3f) * 0.1f, 0));
            RenderWithModel(shader, model, array);
        }

        public void RenderWithModel(ShaderProgram shader, Matrix4 modelMatrix, TextureArray array)
        {
            if (vao == null) return;
            GL.UniformMatrix4(GL.GetUniformLocation(shader.ID, "model"), true, ref modelMatrix);
            if (isFlatItem) GL.Disable(EnableCap.CullFace);
            vao.Bind();
            ibo.Bind();
            GL.DrawElements(PrimitiveType.Triangles, indexCount, DrawElementsType.UnsignedInt, 0);
            vao.Unbind();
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