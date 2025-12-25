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

        public Block(Vector3 position, BlockType blockType = BlockType.AIR, byte data = 0)
        {
            this.type = blockType;
            this.position = position;
            this.Data = data;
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

            // UVs are now generated in Chunk.cs using TextureArray indices
            // We just return vertices here.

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
                uv = null // Chunk.cs handles this
            };
        }
    }
}