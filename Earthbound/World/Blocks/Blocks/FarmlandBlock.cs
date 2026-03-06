using OpenTK.Mathematics;
using System.Collections.Generic;

namespace EarthBound.World.Blocks
{
    public class FarmlandBlock : Block
    {
        public const int Index = 43;

        public override bool IsSolid => false;
        public override bool IsTransparent => false;
        public override int Opacity => 0; // ФИКС ЧЕРНЫХ ПОЛОС! Свет теперь проходит.
        public override bool IsPlant => false; // ФИКС ИНВЕНТАРЯ (теперь это куб, а не крест)

        public override string DisplayName => "Farmland";
        public override string SoundCategory => "grass";
        public override float Hardness => 0.5f;

        public override int GetTextureLayer(Faces face, byte data)
        {
            if (data < 5) return BlocksManager.GetBlock(BlockType.DIRT).GetTextureLayer(face, 0);
            return base.GetTextureLayer(face, data);
        }

        public override List<AABB> GetBoundingBoxes(byte data)
        {
            // Жестко фиксируем опускание: на стадиях 1-4 опускаем на 1 пиксель, на 5 стади - на 2 пикселя
            float drop = data >= 5 ? 0.125f : 0.0625f;
            return new List<AABB> { new AABB(new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f - drop, 0.5f)) };
        }

        // Рендер в мире
        public override void GenerateTerrainVertices(Chunk chunk, Vector3i localPos, Vector3 worldPos, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, WorldClass world)
        {
            byte data = chunk.GetBlockData(localPos.X, localPos.Y, localPos.Z);
            float drop = data >= 5 ? 0.125f : 0.0625f; // Синхронизируем визуал с хитбоксом

            CheckCustomFace(Faces.FRONT, localPos, worldPos, new Vector3i(0, 0, 1), verts, uvs, colors, lights, chunk, world, drop);
            CheckCustomFace(Faces.BACK, localPos, worldPos, new Vector3i(0, 0, -1), verts, uvs, colors, lights, chunk, world, drop);
            CheckCustomFace(Faces.LEFT, localPos, worldPos, new Vector3i(-1, 0, 0), verts, uvs, colors, lights, chunk, world, drop);
            CheckCustomFace(Faces.RIGHT, localPos, worldPos, new Vector3i(1, 0, 0), verts, uvs, colors, lights, chunk, world, drop);
            CheckCustomFace(Faces.TOP, localPos, worldPos, new Vector3i(0, 1, 0), verts, uvs, colors, lights, chunk, world, drop);
            CheckCustomFace(Faces.BOTTOM, localPos, worldPos, new Vector3i(0, -1, 0), verts, uvs, colors, lights, chunk, world, 0);
        }

        // Рендер в инвентаре (вынуждаем рисовать как куб)
        public override void GenerateItemVertices(List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors)
        {
            AddItemFace(Faces.TOP, verts, uvs, colors, new Vector3(0, 1, 0));
            AddItemFace(Faces.BOTTOM, verts, uvs, colors, new Vector3(0, -1, 0));
            AddItemFace(Faces.FRONT, verts, uvs, colors, new Vector3(0, 0, 1));
            AddItemFace(Faces.BACK, verts, uvs, colors, new Vector3(0, 0, -1));
            AddItemFace(Faces.LEFT, verts, uvs, colors, new Vector3(-1, 0, 0));
            AddItemFace(Faces.RIGHT, verts, uvs, colors, new Vector3(1, 0, 0));
        }

        private void CheckCustomFace(Faces face, Vector3i localPos, Vector3 worldPos, Vector3i nOff, List<Vector3> verts, List<Vector3> uvs, List<Vector3> colors, List<Vector2> lights, Chunk chunk, WorldClass world, float drop)
        {
            int nx = localPos.X + nOff.X; int ny = localPos.Y + nOff.Y; int nz = localPos.Z + nOff.Z;
            Block neighborBlock;

            if (nx >= 0 && nx < Chunk.SIZE && ny >= 0 && ny < Chunk.HEIGHT && nz >= 0 && nz < Chunk.SIZE)
                neighborBlock = BlocksManager.GetBlock(chunk.GetBlockType(nx, ny, nz));
            else
            {
                int cx = (int)MathHelper.Floor(worldPos.X) + nOff.X; int cz = (int)MathHelper.Floor(worldPos.Z) + nOff.Z;
                if (!world.IsChunkLoaded(cx, cz)) return;
                neighborBlock = BlocksManager.GetBlock(world.GetBlock(worldPos + new Vector3(nOff.X, nOff.Y, nOff.Z)));
            }

            if (!neighborBlock.IsSolid || neighborBlock.IsTransparent)
            {
                byte data = chunk.GetBlockData(localPos.X, localPos.Y, localPos.Z);
                var rawVertices = FaceDataRaw.rawVertexData[face];
                int layer = GetTextureLayer(face, data);

                Vector3 tint = Vector3.One;
                if (face == Faces.BOTTOM) tint *= 0.5f;
                else if (face != Faces.TOP) tint *= 0.8f;

                if (data >= 5)
                {
                    float wetness = (data - 5) / 2.0f;
                    tint *= MathHelper.Lerp(1.0f, 0.6f, wetness);
                }

                int sun = world.GetSunLight(localPos.X + nOff.X, localPos.Y + nOff.Y, localPos.Z + nOff.Z);
                int blk = world.GetBlockLight(localPos.X + nOff.X, localPos.Y + nOff.Y, localPos.Z + nOff.Z);

                for (int i = 0; i < 4; i++)
                {
                    Vector3 v = rawVertices[i];
                    if (v.Y > 0) v.Y -= drop;

                    verts.Add(v + worldPos);
                    colors.Add(tint);
                    lights.Add(new Vector2(sun, blk));
                }
                uvs.Add(new Vector3(0, 0, layer)); uvs.Add(new Vector3(1, 0, layer));
                uvs.Add(new Vector3(1, 1, layer)); uvs.Add(new Vector3(0, 1, layer));
            }
        }
    }
}