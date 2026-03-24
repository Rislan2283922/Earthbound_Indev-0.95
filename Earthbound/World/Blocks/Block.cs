using OpenTK.Mathematics;
using System.Collections.Generic;
using EarthBound.Graphics;

namespace EarthBound.World.Blocks
{
    public abstract class Block
    {
        public int BlockID;
        public virtual bool IsSolid => true;
        public virtual bool IsTransparent => false;
        public virtual int LightEmission => 0;
        public virtual float Hardness => 1.0f;
        public virtual string DisplayName => "Unknown Block";
        public virtual bool IsFlammable => false;
        public virtual bool IsPlant => !IsSolid && !IsItem;
        public virtual string SoundCategory => "stone";
        public virtual string Description => "";
        public virtual bool IsItem => false;
        public virtual int Opacity => IsTransparent ? 0 : 15;

        public virtual bool IsModel => false;
        public virtual void GenerateModelVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, List<uint> indices, uint vertexOffset, WorldClass world) { }

        // --- НАСТРОЙКИ ДЛЯ РЕНДЕРА ПРЕДМЕТОВ ---
        public virtual float DropScale => IsItem || IsPlant ? 0.5f : 0.25f; // Размер на земле
        public virtual float HandScale => 0.85f; // Размер в руке
        public virtual float HandRotationZ => 10.0f; // Наклон в руке (градусы)
        public virtual float UIScale => 1.0f; // Размер в инвентаре


        protected List<AABB> CachedBoundingBoxes = null;
        public virtual void Initialize(TextureArray texArray) { }

        // Генерация для МИРА (Чанков)
        public virtual void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos,
            List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights,
            WorldClass world)
        {
            CheckFace(Faces.FRONT, localPos, worldPos, new Vector3i(0, 0, 1), verts, uvs, colors, lights, chunk, world);
            CheckFace(Faces.BACK, localPos, worldPos, new Vector3i(0, 0, -1), verts, uvs, colors, lights, chunk, world);
            CheckFace(Faces.LEFT, localPos, worldPos, new Vector3i(-1, 0, 0), verts, uvs, colors, lights, chunk, world);
            CheckFace(Faces.RIGHT, localPos, worldPos, new Vector3i(1, 0, 0), verts, uvs, colors, lights, chunk, world);
            CheckFace(Faces.TOP, localPos, worldPos, new Vector3i(0, 1, 0), verts, uvs, colors, lights, chunk, world);
            CheckFace(Faces.BOTTOM, localPos, worldPos, new Vector3i(0, -1, 0), verts, uvs, colors, lights, chunk, world);
        }

        // --- ГЕНЕРАЦИЯ ДЛЯ ПРЕДМЕТА (Рука / Дроп / GUI) ---
        public virtual void GenerateItemVertices(List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors)
        {
            int layer = GetTextureLayer(Faces.FRONT, 0);

            if (IsItem)
            {
                // 1. ИНСТРУМЕНТЫ - ОДНА ПЛОСКОСТЬ
                // Убрали вторую грань, чтобы не было артефактов в UI
                float size = 0.5f;
                AddItemQuad(verts, uvs, colors,
                    new Vector3(-size, -size, 0), new Vector3(size, -size, 0),
                    new Vector3(size, size, 0), new Vector3(-size, size, 0), layer);
            }
            else if (IsPlant)
            {
                // 2. РАСТЕНИЯ - КРЕСТ
                float size = 0.5f;
                AddItemQuad(verts, uvs, colors,
                    new Vector3(-size, -size, -size), new Vector3(size, -size, size),
                    new Vector3(size, size, size), new Vector3(-size, size, -size), layer);
                AddItemQuad(verts, uvs, colors,
                    new Vector3(-size, -size, size), new Vector3(size, -size, -size),
                    new Vector3(size, size, -size), new Vector3(-size, size, size), layer);
            }
            else
            {
                // 3. БЛОКИ - КУБ
                AddItemFace(Faces.TOP, verts, uvs, colors, new Vector3(0, 1, 0));
                AddItemFace(Faces.BOTTOM, verts, uvs, colors, new Vector3(0, -1, 0));
                AddItemFace(Faces.FRONT, verts, uvs, colors, new Vector3(0, 0, 1));
                AddItemFace(Faces.BACK, verts, uvs, colors, new Vector3(0, 0, -1));
                AddItemFace(Faces.LEFT, verts, uvs, colors, new Vector3(-1, 0, 0));
                AddItemFace(Faces.RIGHT, verts, uvs, colors, new Vector3(1, 0, 0));
            }
        }

        // Хелпер: Грань КУБА (с затемнением)
        protected void AddItemFace(Faces face, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, Vector3 normal)
        {
            var rawVertices = FaceDataRaw.rawVertexData[face];
            int layer = GetTextureLayer(face, 0);

            Vector3 color = Vector3.One;
            if (face == Faces.BOTTOM) color *= 0.5f;
            else if (face != Faces.TOP) color *= 0.8f;

            if (this.BlockID == 2 || this.BlockID == 6) color *= new Vector3(0.4f, 0.8f, 0.3f);

            foreach (var v in rawVertices) verts.Add(v);

            uvs.Add(new Vector3(0, 0, layer)); uvs.Add(new Vector3(1, 0, layer));
            uvs.Add(new Vector3(1, 1, layer)); uvs.Add(new Vector3(0, 1, layer));

            for (int i = 0; i < 4; i++) colors.Add(color);
        }

        // Хелпер: ПЛОСКОСТЬ (без затемнения)
        protected void AddItemQuad(List<Vector3> v, List<Vector3> uv, List<Vector3> c, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, int layer)
        {
            v.Add(p1); v.Add(p2); v.Add(p3); v.Add(p4);
            uv.Add(new Vector3(0, 0, layer)); uv.Add(new Vector3(1, 0, layer));
            uv.Add(new Vector3(1, 1, layer)); uv.Add(new Vector3(0, 1, layer));
            for (int i = 0; i < 4; i++) c.Add(Vector3.One);
        }

        // Хелпер: КАСТОМНАЯ ГРАНЬ (если вдруг понадобится для толстых предметов в будущем)
        private void AddItemQuadCustom(List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, Faces face, Vector3 bl, Vector3 br, Vector3 tr, Vector3 tl, int layer)
        {
            verts.Add(bl); verts.Add(br); verts.Add(tr); verts.Add(tl);
            uvs.Add(new Vector3(0, 0, layer)); uvs.Add(new Vector3(1, 0, layer));
            uvs.Add(new Vector3(1, 1, layer)); uvs.Add(new Vector3(0, 1, layer));
            Vector3 col = Vector3.One;
            if (face != Faces.FRONT && face != Faces.BACK) col = new Vector3(0.7f);
            for (int i = 0; i < 4; i++) colors.Add(col);
        }


        // --- НОВАЯ СИСТЕМА КОЛЛИЗИЙ (Список коробок) ---
        public virtual List<AABB> GetBoundingBoxes(byte data)
        {
            if (CachedBoundingBoxes != null) return CachedBoundingBoxes;

            CachedBoundingBoxes = new List<AABB>();
            if (IsSolid)
            {
                CachedBoundingBoxes.Add(new AABB(new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f)));
            }
            return CachedBoundingBoxes;
        }

        public virtual int GetTextureLayer(Faces face, byte data)
        {
            int myIndex = (int)this.GetType().GetField("Index").GetValue(null);
            if (TextureData.BlockLayerIndices.ContainsKey((BlockType)myIndex))
            {
                if (TextureData.BlockLayerIndices[(BlockType)myIndex].ContainsKey(face))
                    return TextureData.BlockLayerIndices[(BlockType)myIndex][face];
            }
            return 0;
        }

        protected void CheckFace(Faces face, Vector3i localPos, Vector3 worldPos, Vector3i neighborOffset,
    List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights,
    Chunk chunk, WorldClass world)
        {
            int nx = localPos.X + neighborOffset.X;
            int ny = localPos.Y + neighborOffset.Y;
            int nz = localPos.Z + neighborOffset.Z;
            Block neighborBlock = null;

            // БЫСТРЫЙ ПОИСК БЕЗ СЛОВАРЕЙ:
            if (ny < 0 || ny >= Chunk.HEIGHT)
            {
                neighborBlock = BlocksManager.GetBlock(BlockType.AIR);
            }
            else if (nx >= 0 && nx < Chunk.SIZE && nz >= 0 && nz < Chunk.SIZE)
            {
                var data = chunk.GetChunkBlockData(nx, ny, nz);
                neighborBlock = BlocksManager.GetBlock(data.Type);
            }
            else
            {
                Chunk target = null;
                if (nx < 0) target = chunk.NeighborXNeg;
                else if (nx >= Chunk.SIZE) target = chunk.NeighborXPos;
                else if (nz < 0) target = chunk.NeighborZNeg;
                else if (nz >= Chunk.SIZE) target = chunk.NeighborZPos;

                if (target != null && target.State >= Chunk.ChunkState.Generated)
                {
                    int nlx = (nx + Chunk.SIZE) % Chunk.SIZE;
                    int nlz = (nz + Chunk.SIZE) % Chunk.SIZE;
                    neighborBlock = BlocksManager.GetBlock(target.GetBlockType(nlx, ny, nlz));
                }
                else
                {
                    // Фолбэк, если чанк еще не успел сгенерироваться
                    int checkX = (int)MathF.Floor(worldPos.X) + neighborOffset.X;
                    int checkZ = (int)MathF.Floor(worldPos.Z) + neighborOffset.Z;
                    if (!world.IsChunkLoaded(checkX, checkZ))
                    {
                        neighborBlock = BlocksManager.GetBlock(BlockType.AIR);
                    }
                    else
                    {
                        Vector3 nWorldPos = worldPos + new Vector3(neighborOffset.X, neighborOffset.Y, neighborOffset.Z);
                        neighborBlock = BlocksManager.GetBlock(world.GetBlock(nWorldPos));
                    }
                }
            }

            if (ShouldDrawFace(neighborBlock))
            {
                AddFaceGeometry(face, worldPos, verts, uvs, colors, lights, chunk, localPos, world, neighborOffset);
            }
        }

        protected virtual bool ShouldDrawFace(Block neighbor)
        {
            // Если мы прозрачные (листва, вода, стекло) 
            // и наш сосед ТОЧНО ТАКОЙ ЖЕ блок, то грань между нами рисовать НЕ НУЖНО
            if (this.IsTransparent && neighbor.BlockID == this.BlockID)
            {
                return false;
            }

            // В остальных случаях рисуем грань, если сосед не твердый или прозрачный
            return !neighbor.IsSolid || neighbor.IsTransparent;
        }

        protected virtual void AddFaceGeometry(Faces face, Vector3 wPos,
            List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights,
            Chunk chunk, Vector3i localPos, WorldClass world, Vector3i nOff)
        {
            var rawVertices = FaceDataRaw.rawVertexData[face];
            int layer = GetTextureLayer(face, 0);

            int wx = (int)MathF.Round(wPos.X);
            int wy = (int)MathF.Round(wPos.Y);
            int wz = (int)MathF.Round(wPos.Z);

            int nx = wx + nOff.X;
            int ny = wy + nOff.Y;
            int nz = wz + nOff.Z;

            Vector3 baseColor = Vector3.One;
            if (face == Faces.BOTTOM) baseColor *= 0.5f;
            else if (face != Faces.TOP) baseColor *= 0.8f;

            int sun0 = world.GetSunLight(nx, ny, nz);
            int blk0 = world.GetBlockLight(nx, ny, nz);

            int cxPos = (int)chunk.Position.X;
            int czPos = (int)chunk.Position.Z;

            bool IsSolidAt(int px, int py, int pz)
            {
                if (py < 0 || py >= Chunk.HEIGHT) return false;
                int lx = px - cxPos;
                int lz = pz - czPos;

                if (lx >= 0 && lx < Chunk.SIZE && lz >= 0 && lz < Chunk.SIZE)
                {
                    Block b = BlocksManager.GetBlock(chunk.GetBlockType(lx, py, lz));
                    return b.Opacity > 0 && b.IsSolid;
                }

                Chunk target = null;
                if (lx < 0 && lz >= 0 && lz < Chunk.SIZE) target = chunk.NeighborXNeg;
                else if (lx >= Chunk.SIZE && lz >= 0 && lz < Chunk.SIZE) target = chunk.NeighborXPos;
                else if (lz < 0 && lx >= 0 && lx < Chunk.SIZE) target = chunk.NeighborZNeg;
                else if (lz >= Chunk.SIZE && lx >= 0 && lx < Chunk.SIZE) target = chunk.NeighborZPos;

                if (target != null && target.State >= Chunk.ChunkState.Generated)
                {
                    int nlx = (lx + Chunk.SIZE) % Chunk.SIZE;
                    int nlz = (lz + Chunk.SIZE) % Chunk.SIZE;
                    Block b = BlocksManager.GetBlock(target.GetBlockType(nlx, py, nlz));
                    return b.Opacity > 0 && b.IsSolid;
                }

                if (!world.IsChunkLoaded(px, pz)) return false;
                Block bw = BlocksManager.GetBlock(world.GetBlock(new Vector3(px, py, pz)));
                return bw.Opacity > 0 && bw.IsSolid;
            }

            int GetSmoothLight(int px, int py, int pz, int baseL, bool isSun)
            {
                if (py < 0 || py >= Chunk.HEIGHT) return baseL;
                int lx = px - cxPos;
                int lz = pz - czPos;

                if (lx >= 0 && lx < Chunk.SIZE && lz >= 0 && lz < Chunk.SIZE)
                {
                    Block b = BlocksManager.GetBlock(chunk.GetBlockType(lx, py, lz));
                    if (b.Opacity == 15) return baseL;
                    return isSun ? chunk.GetSunLight(lx, py, lz) : chunk.GetBlockLight(lx, py, lz);
                }

                Chunk target = null;
                if (lx < 0 && lz >= 0 && lz < Chunk.SIZE) target = chunk.NeighborXNeg;
                else if (lx >= Chunk.SIZE && lz >= 0 && lz < Chunk.SIZE) target = chunk.NeighborXPos;
                else if (lz < 0 && lx >= 0 && lx < Chunk.SIZE) target = chunk.NeighborZNeg;
                else if (lz >= Chunk.SIZE && lx >= 0 && lx < Chunk.SIZE) target = chunk.NeighborZPos;

                if (target != null && target.State >= Chunk.ChunkState.Lit)
                {
                    int nlx = (lx + Chunk.SIZE) % Chunk.SIZE;
                    int nlz = (lz + Chunk.SIZE) % Chunk.SIZE;
                    Block b = BlocksManager.GetBlock(target.GetBlockType(nlx, py, nlz));
                    if (b.Opacity == 15) return baseL;
                    return isSun ? target.GetSunLight(nlx, py, nlz) : target.GetBlockLight(nlx, py, nlz);
                }

                if (!world.IsChunkLoaded(px, pz)) return baseL;
                Block bw = BlocksManager.GetBlock(world.GetBlock(new Vector3(px, py, pz)));
                if (bw.Opacity == 15) return baseL;
                return isSun ? world.GetSunLight(px, py, pz) : world.GetBlockLight(px, py, pz);
            }


            for (int i = 0; i < 4; i++)
            {
                Vector3 vertex = rawVertices[i];
                verts.Add(vertex + wPos);

                int dx = Math.Sign(vertex.X);
                int dy = Math.Sign(vertex.Y);
                int dz = Math.Sign(vertex.Z);

                int s1x = 0, s1y = 0, s1z = 0;
                int s2x = 0, s2y = 0, s2z = 0;

                if (nOff.Y != 0) { s1x = dx; s2z = dz; }
                else if (nOff.Z != 0) { s1x = dx; s2y = dy; }
                else { s1y = dy; s2z = dz; }

                int p1x = nx + s1x, p1y = ny + s1y, p1z = nz + s1z;
                int p2x = nx + s2x, p2y = ny + s2y, p2z = nz + s2z;
                int p3x = nx + s1x + s2x, p3y = ny + s1y + s2y, p3z = nz + s1z + s2z;

                bool s1Solid = IsSolidAt(p1x, p1y, p1z);
                bool s2Solid = IsSolidAt(p2x, p2y, p2z);
                bool s3Solid = IsSolidAt(p3x, p3y, p3z);

                int aoLevel = (s1Solid && s2Solid) ? 3 : ((s1Solid ? 1 : 0) + (s2Solid ? 1 : 0) + (s3Solid ? 1 : 0));
                float aoFactor = 1.0f - (aoLevel * 0.22f);
                colors.Add(baseColor * aoFactor);

                int sun1 = GetSmoothLight(p1x, p1y, p1z, sun0, true);
                int sun2 = GetSmoothLight(p2x, p2y, p2z, sun0, true);
                int sun3 = (s1Solid && s2Solid) ? sun0 : GetSmoothLight(p3x, p3y, p3z, sun0, true);

                int blk1 = GetSmoothLight(p1x, p1y, p1z, blk0, false);
                int blk2 = GetSmoothLight(p2x, p2y, p2z, blk0, false);
                int blk3 = (s1Solid && s2Solid) ? blk0 : GetSmoothLight(p3x, p3y, p3z, blk0, false);

                float avgSun = (sun0 + sun1 + sun2 + sun3) / 4.0f;
                float avgBlk = (blk0 + blk1 + blk2 + blk3) / 4.0f;

                if (LightEmission > 0) avgBlk = 15f;

                lights.Add(new Vector2(avgSun, avgBlk));
            }

            uvs.Add(new Vector3(0, 0, layer)); uvs.Add(new Vector3(1, 0, layer));
            uvs.Add(new Vector3(1, 1, layer)); uvs.Add(new Vector3(0, 1, layer));
        }
    }
}