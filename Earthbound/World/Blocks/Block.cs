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
        public virtual string SoundCategory => "stone";
        public virtual string Description => "";
        public virtual bool IsItem => false;
        public virtual int Opacity => IsTransparent ? 0 : 15;

        public virtual void Initialize() { }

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
            else if (!IsSolid)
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
            List<AABB> boxes = new List<AABB>();
            if (IsSolid)
            {
                // Стандартный куб
                boxes.Add(new AABB(new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f)));
            }
            return boxes;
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
            Block neighborBlock;

            if (nx >= 0 && nx < Chunk.SIZE && ny >= 0 && ny < Chunk.HEIGHT && nz >= 0 && nz < Chunk.SIZE)
            {
                var data = chunk.GetChunkBlockData(nx, ny, nz);
                neighborBlock = BlocksManager.GetBlock(data.Type);
            }
            else
            {
                Vector3 nWorldPos = worldPos + new Vector3(neighborOffset.X, neighborOffset.Y, neighborOffset.Z);
                BlockType nt = world.GetBlock(nWorldPos);
                neighborBlock = BlocksManager.GetBlock(nt);
            }

            if (ShouldDrawFace(neighborBlock))
                AddFaceGeometry(face, worldPos, verts, uvs, colors, lights, chunk, localPos, world, neighborOffset);
        }

        protected virtual bool ShouldDrawFace(Block neighbor)
        {
            return !neighbor.IsSolid || neighbor.IsTransparent;
        }

        protected virtual void AddFaceGeometry(Faces face, Vector3 wPos,
    List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights,
    Chunk chunk, Vector3i localPos, WorldClass world, Vector3i nOff)
        {
            var rawVertices = FaceDataRaw.rawVertexData[face];
            int layer = GetTextureLayer(face, 0);

            int sunL = 15, blockL = 0;
            Vector3i nPos = new Vector3i(localPos.X + nOff.X, localPos.Y + nOff.Y, localPos.Z + nOff.Z);

            if (nPos.X >= 0 && nPos.X < Chunk.SIZE && nPos.Y >= 0 && nPos.Y < Chunk.HEIGHT && nPos.Z >= 0 && nPos.Z < Chunk.SIZE)
            {
                sunL = chunk.GetSunLight(nPos.X, nPos.Y, nPos.Z);
                blockL = chunk.GetBlockLight(nPos.X, nPos.Y, nPos.Z);
            }
            else
            {
                Vector3 gw = wPos + new Vector3(nOff.X, nOff.Y, nOff.Z);
                sunL = world.GetSunLight((int)gw.X, (int)gw.Y, (int)gw.Z);
                blockL = world.GetBlockLight((int)gw.X, (int)gw.Y, (int)gw.Z);
            }

            if (LightEmission > 0) blockL = 15;

            Vector3 baseColor = Vector3.One;
            if (face == Faces.BOTTOM) baseColor *= 0.5f;
            else if (face != Faces.TOP) baseColor *= 0.8f;

            // Расчет Voxel AO для каждой вершины (упрощенная, но эффективная версия)
            for (int i = 0; i < 4; i++)
            {
                Vector3 vertex = rawVertices[i];
                verts.Add(vertex + wPos);

                // Определяем соседей для конкретного угла
                Vector3 checkPos = wPos + vertex + (Vector3)nOff * 0.5f;
                int solidCount = 0;

                // Быстрая проверка соседей вокруг вершины (грубая аппроксимация для скорости)
                if (world.IsBlockSolid(checkPos.X + 0.5f, checkPos.Y, checkPos.Z)) solidCount++;
                if (world.IsBlockSolid(checkPos.X - 0.5f, checkPos.Y, checkPos.Z)) solidCount++;
                if (world.IsBlockSolid(checkPos.X, checkPos.Y + 0.5f, checkPos.Z)) solidCount++;
                if (world.IsBlockSolid(checkPos.X, checkPos.Y - 0.5f, checkPos.Z)) solidCount++;
                if (world.IsBlockSolid(checkPos.X, checkPos.Y, checkPos.Z + 0.5f)) solidCount++;
                if (world.IsBlockSolid(checkPos.X, checkPos.Y, checkPos.Z - 0.5f)) solidCount++;

                // Высчитываем фактор затенения (от 1.0 до 0.4)
                float aoFactor = 1.0f - (Math.Min(solidCount, 3) * 0.2f);

                colors.Add(baseColor * aoFactor);
                lights.Add(new Vector2(sunL, blockL));
            }

            uvs.Add(new Vector3(0, 0, layer)); uvs.Add(new Vector3(1, 0, layer));
            uvs.Add(new Vector3(1, 1, layer)); uvs.Add(new Vector3(0, 1, layer));
        }
    }
}