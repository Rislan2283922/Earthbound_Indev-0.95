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

            // ЛОКАЛЬНАЯ ФУНКЦИЯ ДЛЯ ПРАВИЛЬНОГО МЯГКОГО СВЕТА
            int GetSmoothLight(Vector3i p, int baseL, bool isSun)
            {
                // Фикс треугольников: если соседний чанк еще не прогружен, берем свет текущего блока
                if (!world.IsChunkLoaded(p.X, p.Z)) return baseL;

                Block b = BlocksManager.GetBlock(world.GetBlock(new Vector3(p.X, p.Y, p.Z)));
                // Фикс черных гор: если соседний блок твердый, не берем из него 0 света
                if (b.Opacity == 15) return baseL;

                return isSun ? world.GetSunLight(p.X, p.Y, p.Z) : world.GetBlockLight(p.X, p.Y, p.Z);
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

                Vector3i p0 = new Vector3i(nx, ny, nz);
                Vector3i p1 = new Vector3i(nx + s1x, ny + s1y, nz + s1z);
                Vector3i p2 = new Vector3i(nx + s2x, ny + s2y, nz + s2z);
                Vector3i p3 = new Vector3i(nx + s1x + s2x, ny + s1y + s2y, nz + s1z + s2z);

                // Если чанк не загружен, эти блоки будут считаться воздухом (IsSolid = false)
                Block b1 = BlocksManager.GetBlock(world.GetBlock(new Vector3(p1.X, p1.Y, p1.Z)));
                Block b2 = BlocksManager.GetBlock(world.GetBlock(new Vector3(p2.X, p2.Y, p2.Z)));
                Block b3 = BlocksManager.GetBlock(world.GetBlock(new Vector3(p3.X, p3.Y, p3.Z)));

                bool s1Solid = b1.Opacity > 0 && b1.IsSolid;
                bool s2Solid = b2.Opacity > 0 && b2.IsSolid;
                bool s3Solid = b3.Opacity > 0 && b3.IsSolid;

                int aoLevel;
                if (s1Solid && s2Solid) aoLevel = 3;
                else aoLevel = (s1Solid ? 1 : 0) + (s2Solid ? 1 : 0) + (s3Solid ? 1 : 0);

                // Делаем тени (AO) чуть мягче
                float aoFactor = 1.0f - (aoLevel * 0.18f);
                colors.Add(baseColor * aoFactor);

                int sun1 = GetSmoothLight(p1, sun0, true);
                int sun2 = GetSmoothLight(p2, sun0, true);
                int sun3 = GetSmoothLight(p3, sun0, true);

                int blk1 = GetSmoothLight(p1, blk0, false);
                int blk2 = GetSmoothLight(p2, blk0, false);
                int blk3 = GetSmoothLight(p3, blk0, false);

                if (s1Solid && s2Solid)
                {
                    sun3 = sun0;
                    blk3 = blk0;
                }

                // Усредняем свет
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