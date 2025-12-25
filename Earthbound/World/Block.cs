using OpenTK.Mathematics;
using System.Collections.Generic;
namespace EarthBound.World
{
    internal class Block
    {
        public Vector3 position;
        public BlockType type;
        // Data: 8 = Source, 7-1 = Flow
        public byte Data;

        // High 4 bits: Sun Light (0-15)
        // Low 4 bits: Block Light (0-15)
        public byte Light;

        public Block(Vector3 position, BlockType blockType = BlockType.AIR, byte data = 0)
        {
            this.type = blockType;
            this.position = position;
            this.Data = data;
            this.Light = 0;
        }

        public void SetSunLight(int val)
        {
            int blockL = Light & 0x0F;
            Light = (byte)((val << 4) | blockL);
        }

        public int GetSunLight()
        {
            return (Light >> 4) & 0x0F;
        }

        public void SetBlockLight(int val)
        {
            int sunL = (Light >> 4) & 0x0F;
            Light = (byte)((sunL << 4) | val);
        }

        public int GetBlockLight()
        {
            return Light & 0x0F;
        }

        public List<Vector3> AddTransformedVertices(List<Vector3> vertices)
        {
            List<Vector3> transformedVertices = new List<Vector3>();
            foreach (var vert in vertices)
            {
                transformedVertices.Add(vert + position);
            }
            return transformedVertices;
        }

        public FaceData GetFace(Faces face)
        {
            if (type == BlockType.AIR) return new FaceData();

            List<Vector3> rawVerts = FaceDataRaw.rawVertexData[face];
            List<Vector3> finalVerts = AddTransformedVertices(rawVerts);

            if (type == BlockType.WATER && Data < 8 && Data > 0)
            {
                float drop = (8 - Data) * 0.12f;

                for (int i = 0; i < finalVerts.Count; i++)
                {
                    if (finalVerts[i].Y > position.Y)
                    {
                        Vector3 v = finalVerts[i];
                        finalVerts[i] = new Vector3(v.X, v.Y - drop, v.Z);
                    }
                }
            }

            return new FaceData
            {
                vertices = finalVerts,
                uv = null
            };
        }
    }
}